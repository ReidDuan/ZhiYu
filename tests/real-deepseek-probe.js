#!/usr/bin/env node
'use strict';

// 知屿 v1.1 真实 DeepSeek 验收探测。
// 密钥仅在进程内读取和使用；所有输出经过脱敏，不记录请求/响应正文或鉴权头。
const https = require('https');
const http = require('http');
const fs = require('fs');
const path = require('path');
const os = require('os');
const { spawn } = require('child_process');
const { StringDecoder } = require('string_decoder');

const ROOT = path.resolve(__dirname, '..');
const API_HOST = 'api.deepseek.com';
const DEFAULT_KEY_FILE = path.join(os.homedir(), 'Desktop', 'deepseek-api-key.txt');
const KEY_FILE = process.env.DEEPSEEK_KEY_FILE || DEFAULT_KEY_FILE;
const LOG_FILE = path.join(ROOT, 'build-logs', 'real-deepseek-probe.log');
const FIXTURE_FILE = path.join(ROOT, 'tests', 'fixtures', 'vision-question.png');
const BRIDGE_FILE = path.join(ROOT, 'tools', 'deepseek-bridge.js');
const DEFAULT_BRIDGE_PORT = 8788;

const MODELS_TIMEOUT_MS = 60000;
const CHAT_TIMEOUT_MS = 100000;
const STREAM_TIMEOUT_MS = 120000;
const BRIDGE_TIMEOUT_MS = 60000;
const MAX_JSON_BYTES = 4 * 1024 * 1024;
const MAX_SNIPPET_CHARS = 120;
const RETRY_ATTEMPTS = 3;

let apiKey = '';
let bridgeChild = null;
let stopping = false;

function redact(value) {
  let text = String(value ?? '');
  if (apiKey) text = text.split(apiKey).join('[REDACTED]');
  text = text.replace(/sk-[A-Za-z0-9_\-]{10,}/g, '[REDACTED]');
  text = text.replace(/Bearer\s+[A-Za-z0-9._~+/=\-]+/gi, 'Bearer [REDACTED]');
  text = text.replace(/data:image\/[A-Za-z0-9.+-]+;base64,[A-Za-z0-9+/=]+/gi, 'data:image/...;base64,[REDACTED]');
  return text;
}

function log(line) {
  const safe = redact(line);
  process.stdout.write(safe + '\n');
  try {
    fs.appendFileSync(LOG_FILE, safe + '\n', 'utf8');
  } catch (err) {
    process.stderr.write(`[probe] 日志写入失败（${errorKind(err)}）\n`);
  }
}

function plainSnippet(value, maxChars) {
  const text = String(value ?? '')
    .replace(/[\u0000-\u001f\u007f-\u009f]/g, ' ')
    .replace(/\s+/g, ' ')
    .trim();
  return text.length > maxChars ? text.slice(0, maxChars) + '…' : text;
}

function quote(value, maxChars) {
  return JSON.stringify(plainSnippet(value, maxChars));
}

function roundMs(value) {
  return Math.round(value);
}

function errorKind(err) {
  if (!err) return 'UNKNOWN_ERROR';
  if (typeof err.code === 'string' && /^[A-Z0-9_]+$/.test(err.code)) return err.code;
  if (typeof err.name === 'string' && /^[A-Za-z0-9_]+$/.test(err.name)) return err.name;
  return 'UNKNOWN_ERROR';
}

function codedError(code) {
  return Object.assign(new Error(code), { code });
}

function loadApiKey() {
  const content = fs.readFileSync(KEY_FILE, 'utf8');
  const match = content.match(/sk-[A-Za-z0-9_\-]{10,}/);
  if (!match) throw codedError('KEY_FORMAT');
  return match[0];
}

function sleep(ms) {
  return new Promise((resolve) => setTimeout(resolve, ms));
}

function isRetryableStatus(status) {
  return status === 408 || status === 409 || status === 425 || status === 429 || status >= 500;
}

async function withRetry(fn, options = {}) {
  const attempts = options.attempts || RETRY_ATTEMPTS;
  const shouldRetryResult = options.shouldRetryResult || ((result) => isRetryableStatus(result.status));
  const delayMs = options.delayMs || 800;
  let lastError = null;
  for (let attempt = 1; attempt <= attempts; attempt++) {
    try {
      const result = await fn(attempt);
      if (attempt === attempts || !shouldRetryResult(result)) {
        return Object.assign({}, result, { attempts: attempt });
      }
    } catch (err) {
      lastError = err;
      if (attempt === attempts) throw Object.assign(err, { attempts: attempt });
    }
    await sleep(delayMs * attempt);
  }
  throw lastError || codedError('REQUEST_FAILED');
}

function requestBuffered(options) {
  const {
    transport, hostname, port, path: requestPath, method = 'GET',
    headers = {}, body, timeoutMs = CHAT_TIMEOUT_MS, maxBytes = MAX_JSON_BYTES
  } = options;

  return new Promise((resolve, reject) => {
    const payload = body === undefined ? null
      : Buffer.isBuffer(body) ? body : Buffer.from(JSON.stringify(body), 'utf8');
    const requestHeaders = Object.assign({}, headers, { 'Accept-Encoding': 'identity' });
    if (payload) {
      if (!requestHeaders['Content-Type'] && !requestHeaders['content-type']) {
        requestHeaders['Content-Type'] = 'application/json';
      }
      requestHeaders['Content-Length'] = String(payload.length);
    }

    const started = process.hrtime.bigint();
    let settled = false;
    let timer = null;
    let req = null;
    const finish = (handler, value) => {
      if (settled) return;
      settled = true;
      if (timer) {
        clearTimeout(timer);
        timer = null;
      }
      handler(value);
    };

    try {
      req = transport.request({
        hostname,
        port,
        path: requestPath,
        method,
        headers: requestHeaders,
        agent: false
      }, (res) => {
        const chunks = [];
        let size = 0;
        res.on('data', (chunk) => {
          size += chunk.length;
          if (size > maxBytes) {
            finish(reject, codedError('RESPONSE_TOO_LARGE'));
            res.destroy();
            return;
          }
          chunks.push(chunk);
        });
        res.on('end', () => finish(resolve, {
          status: res.statusCode || 0,
          headers: res.headers,
          body: Buffer.concat(chunks, size),
          durationMs: Number(process.hrtime.bigint() - started) / 1e6,
          bytes: size
        }));
        res.on('aborted', () => finish(reject, codedError('RESPONSE_ABORTED')));
        res.on('error', (err) => finish(reject, err));
      });
    } catch (err) {
      reject(err);
      return;
    }

    timer = setTimeout(() => {
      req.destroy(codedError('ETIMEDOUT'));
    }, timeoutMs);
    req.on('error', (err) => finish(reject, err));
    if (payload) req.write(payload);
    req.end();
  });
}

function requestSse(options) {
  const {
    transport, hostname, port, path: requestPath, headers = {}, body, timeoutMs = STREAM_TIMEOUT_MS
  } = options;

  return new Promise((resolve, reject) => {
    const payload = Buffer.from(JSON.stringify(body), 'utf8');
    const requestHeaders = Object.assign({}, headers, {
      'Content-Type': 'application/json',
      'Content-Length': String(payload.length),
      'Accept-Encoding': 'identity'
    });

    const started = process.hrtime.bigint();
    const elapsed = () => Number(process.hrtime.bigint() - started) / 1e6;
    let settled = false;
    let timer = null;
    let req = null;
    const finish = (handler, value) => {
      if (settled) return;
      settled = true;
      if (timer) {
        clearTimeout(timer);
        timer = null;
      }
      handler(value);
    };
    const fail = (err) => finish(reject, err);

    try {
      req = transport.request({
        hostname,
        port,
        path: requestPath,
        method: 'POST',
        headers: requestHeaders,
        agent: false
      }, (res) => {
        const status = res.statusCode || 0;
        let bytes = 0;

        if (status < 200 || status >= 300) {
          const errorChunks = [];
          let errorBytes = 0;
          res.on('data', (chunk) => {
            bytes += chunk.length;
            if (errorBytes < 256 * 1024) {
              const part = chunk.subarray(0, 256 * 1024 - errorBytes);
              errorChunks.push(part);
              errorBytes += part.length;
            }
          });
          res.on('end', () => finish(resolve, {
            status,
            headers: res.headers,
            errorBody: Buffer.concat(errorChunks, errorBytes),
            deltaCount: 0,
            text: '',
            first: '',
            last: '',
            done: false,
            durationMs: elapsed(),
            bytes,
            parseErrors: 0
          }));
          res.on('aborted', () => fail(codedError('RESPONSE_ABORTED')));
          res.on('error', fail);
          return;
        }

        const decoder = new StringDecoder('utf8');
        const parts = [];
        let buffer = '';
        let eventData = [];
        let done = false;
        let parseErrors = 0;

        const dispatch = () => {
          if (eventData.length === 0) return;
          const data = eventData.join('\n').trim();
          eventData = [];
          if (!data) return;
          if (data === '[DONE]') {
            done = true;
            return;
          }
          let parsed;
          try {
            parsed = JSON.parse(data);
          } catch {
            parseErrors++;
            return;
          }
          const choice = parsed && Array.isArray(parsed.choices) ? parsed.choices[0] : null;
          const delta = choice && choice.delta;
          let text = '';
          if (delta) {
            if (typeof delta.content === 'string') {
              text = delta.content;
            } else if (Array.isArray(delta.content)) {
              for (const part of delta.content) {
                if (part && typeof part.text === 'string') text += part.text;
              }
            }
          }
          if (text.length > 0) parts.push(text);
        };

        const handleLine = (rawLine) => {
          const line = rawLine.endsWith('\r') ? rawLine.slice(0, -1) : rawLine;
          if (line === '') {
            dispatch();
            return;
          }
          if (!line.startsWith('data:')) return;
          let data = line.slice(5);
          if (data.startsWith(' ')) data = data.slice(1);
          eventData.push(data);
        };

        res.on('data', (chunk) => {
          bytes += chunk.length;
          buffer += decoder.write(chunk);
          let idx;
          while ((idx = buffer.indexOf('\n')) !== -1) {
            const line = buffer.slice(0, idx);
            buffer = buffer.slice(idx + 1);
            handleLine(line);
          }
        });
        res.on('end', () => {
          buffer += decoder.end();
          if (buffer.length > 0) {
            for (const line of buffer.split('\n')) handleLine(line);
          }
          dispatch();
          const text = parts.join('');
          finish(resolve, {
            status,
            headers: res.headers,
            errorBody: null,
            deltaCount: parts.length,
            text,
            first: parts[0] || '',
            last: parts[parts.length - 1] || '',
            done,
            durationMs: elapsed(),
            bytes,
            parseErrors
          });
        });
        res.on('aborted', () => fail(codedError('RESPONSE_ABORTED')));
        res.on('error', fail);
      });
    } catch (err) {
      reject(err);
      return;
    }

    timer = setTimeout(() => {
      req.destroy(codedError('ETIMEDOUT'));
    }, timeoutMs);
    req.on('error', (err) => finish(reject, err));
    req.write(payload);
    req.end();
  });
}

function parseJson(buffer) {
  if (!buffer || buffer.length === 0) return null;
  try {
    return JSON.parse(buffer.toString('utf8'));
  } catch {
    return null;
  }
}

function summarizeApiError(buffer) {
  if (!buffer) return '(empty response body)';
  const text = buffer.toString('utf8');
  if (!text.trim()) return '(empty response body)';
  const parsed = parseJson(buffer);
  if (parsed && typeof parsed === 'object') {
    const error = parsed.error;
    if (typeof error === 'string') return plainSnippet(error, 300);
    if (error && typeof error === 'object') {
      const parts = [];
      if (typeof error.message === 'string' && error.message.trim()) parts.push(error.message);
      if (error.type !== undefined) parts.push(`type=${error.type}`);
      if (error.code !== undefined) parts.push(`code=${error.code}`);
      if (parts.length > 0) return plainSnippet(parts.join(' | '), 300);
    }
    if (typeof parsed.message === 'string') return plainSnippet(parsed.message, 300);
  }
  return plainSnippet(text, 300);
}

function extractAssistantText(json) {
  const message = json && Array.isArray(json.choices) && json.choices[0]
    && json.choices[0].message;
  if (!message) return '';
  if (typeof message.content === 'string') return message.content;
  if (Array.isArray(message.content)) {
    return message.content.map((part) => {
      if (typeof part === 'string') return part;
      return part && typeof part.text === 'string' ? part.text : '';
    }).join('');
  }
  return '';
}

function extractModelIds(json) {
  if (!json || !Array.isArray(json.data)) return [];
  return json.data
    .map((item) => item && item.id)
    .filter((id) => typeof id === 'string' && id.length > 0);
}

function pngDimensions(buffer) {
  if (buffer.length < 24) return null;
  const signature = buffer.subarray(0, 8).toString('hex');
  if (signature !== '89504e470d0a1a0a') return null;
  if (buffer.subarray(12, 16).toString('ascii') !== 'IHDR') return null;
  return { width: buffer.readUInt32BE(16), height: buffer.readUInt32BE(20) };
}

function directHeaders() {
  return {
    Authorization: `Bearer ${apiKey}`,
    Accept: 'application/json',
    'User-Agent': 'ZhiYu-Real-DeepSeek-Probe/1.1'
  };
}

function localBridgeHeaders() {
  // 占位值；桥接进程会用密钥文件中的密钥替换它，真实密钥不经过本脚本的本地请求。
  return {
    Authorization: 'Bearer local-only-placeholder',
    Accept: 'application/json',
    'User-Agent': 'ZhiYu-Real-DeepSeek-Probe/1.1'
  };
}

function resolveBridgePort() {
  const raw = process.env.BRIDGE_PORT;
  if (raw === undefined || raw === '') return DEFAULT_BRIDGE_PORT;
  if (!/^\d+$/.test(raw)) throw codedError('BRIDGE_PORT_INVALID');
  const port = Number(raw);
  if (!Number.isInteger(port) || port < 1 || port > 65535) throw codedError('BRIDGE_PORT_INVALID');
  return port;
}

async function startBridge(port) {
  let child;
  try {
    child = spawn(process.execPath, [BRIDGE_FILE], {
      cwd: ROOT,
      env: Object.assign({}, process.env, {
        BRIDGE_PORT: String(port),
        DEEPSEEK_KEY_FILE: KEY_FILE
      }),
      // 不使用管道 stdio：某些受限运行环境禁止 Node 子进程创建命名管道。
      // 就绪状态改为通过本地 HTTP 探测，子进程输出无需进入日志。
      stdio: 'ignore',
      windowsHide: true
    });
  } catch {
    throw codedError('BRIDGE_SPAWN_FAILED');
  }
  bridgeChild = child;

  let spawnError = null;
  child.once('error', () => { spawnError = true; });

  const deadline = Date.now() + 12000;
  while (Date.now() < deadline) {
    if (spawnError) throw codedError('BRIDGE_SPAWN_FAILED');
    if (child.exitCode !== null || child.signalCode !== null) throw codedError('BRIDGE_EXIT');
    try {
      // 任意 HTTP 响应（桥接对未知路径返回 404 JSON）都表示端口已开始监听。
      await requestBuffered({
        transport: http,
        hostname: '127.0.0.1',
        port,
        path: '/__deepseek_bridge_ready__',
        method: 'GET',
        headers: { Accept: 'application/json' },
        timeoutMs: 750,
        maxBytes: 4096
      });
      await sleep(250);
      if (spawnError) throw codedError('BRIDGE_SPAWN_FAILED');
      if (child.exitCode !== null || child.signalCode !== null) throw codedError('BRIDGE_EXIT');
      return child;
    } catch (err) {
      if (err && (err.code === 'BRIDGE_SPAWN_FAILED' || err.code === 'BRIDGE_EXIT')) throw err;
      await sleep(120);
    }
  }
  throw codedError('BRIDGE_START_TIMEOUT');
}

async function stopBridge(child) {
  if (!child || child.exitCode !== null || child.signalCode !== null) return;
  if (!child.pid) return;
  await new Promise((resolve) => {
    let finished = false;
    const finish = () => {
      if (finished) return;
      finished = true;
      clearTimeout(timer);
      resolve();
    };
    const timer = setTimeout(() => {
      try { child.kill('SIGKILL'); } catch { /* ignore */ }
      finish();
    }, 3000);
    child.once('exit', finish);
    try {
      child.kill('SIGTERM');
    } catch {
      finish();
    }
  });
}

function forceKillBridge() {
  if (bridgeChild && bridgeChild.exitCode === null && bridgeChild.signalCode === null) {
    try { bridgeChild.kill('SIGKILL'); } catch { /* ignore */ }
  }
}

async function handleSignal(code) {
  if (stopping) return;
  stopping = true;
  try {
    await stopBridge(bridgeChild);
  } catch {
    forceKillBridge();
  }
  process.exit(code);
}

process.on('exit', forceKillBridge);
process.once('SIGINT', () => { handleSignal(130); });
process.once('SIGTERM', () => { handleSignal(143); });

async function runBridgeCheck() {
  const port = resolveBridgePort();
  const bridgeOrigin = `http://127.0.0.1:${port}`;
  try {
    await startBridge(port);
    log(`[5/5] 桥接子进程已就绪：${bridgeOrigin}/v1`);

    const modelsResult = await withRetry(() => requestBuffered({
      transport: http,
      hostname: '127.0.0.1',
      port,
      path: '/v1/models',
      method: 'GET',
      headers: localBridgeHeaders(),
      timeoutMs: BRIDGE_TIMEOUT_MS
    }), { attempts: 2 });
    if (modelsResult.status !== 200) {
      log(`[5/5] 桥接 GET /v1/models status=${modelsResult.status} attempts=${modelsResult.attempts} error=${quote(summarizeApiError(modelsResult.body), 300)}`);
      throw codedError('BRIDGE_MODELS_FAILED');
    }
    const bridgeModels = extractModelIds(parseJson(modelsResult.body));
    log(`[5/5] 桥接 GET /v1/models status=200 duration_ms=${roundMs(modelsResult.durationMs)} attempts=${modelsResult.attempts} models=${quote(bridgeModels.join(', '), 240)}`);

    const nonStreamResult = await withRetry(() => requestBuffered({
      transport: http,
      hostname: '127.0.0.1',
      port,
      path: '/v1/chat/completions',
      method: 'POST',
      headers: localBridgeHeaders(),
      body: {
        model: 'deepseek-chat',
        messages: [{ role: 'user', content: '请只回复：桥接正常' }],
        stream: false,
        max_tokens: 32
      },
      timeoutMs: BRIDGE_TIMEOUT_MS
    }));
    if (nonStreamResult.status < 200 || nonStreamResult.status >= 300) {
      log(`[5/5] 桥接非流式 deepseek-chat status=${nonStreamResult.status} attempts=${nonStreamResult.attempts} error=${quote(summarizeApiError(nonStreamResult.body), 300)}`);
      throw codedError('BRIDGE_NONSTREAM_FAILED');
    }
    const nonStreamReply = extractAssistantText(parseJson(nonStreamResult.body));
    log(`[5/5] 桥接非流式 deepseek-chat status=${nonStreamResult.status} duration_ms=${roundMs(nonStreamResult.durationMs)} attempts=${nonStreamResult.attempts} reply=${quote(nonStreamReply, MAX_SNIPPET_CHARS)}`);

    const streamResult = await withRetry(() => requestSse({
      transport: http,
      hostname: '127.0.0.1',
      port,
      path: '/v1/chat/completions',
      headers: localBridgeHeaders(),
      body: {
        model: 'deepseek-chat',
        messages: [{ role: 'user', content: '请只回复：桥接正常' }],
        stream: true,
        max_tokens: 32
      },
      timeoutMs: BRIDGE_TIMEOUT_MS
    }), { attempts: 2, shouldRetryResult: (result) => result.deltaCount === 0 && isRetryableStatus(result.status) });
    if (streamResult.status < 200 || streamResult.status >= 300) {
      log(`[5/5] 桥接流式 deepseek-chat status=${streamResult.status} attempts=${streamResult.attempts} error=${quote(summarizeApiError(streamResult.errorBody), 300)}`);
      throw codedError('BRIDGE_STREAM_FAILED');
    }
    log(`[5/5] 桥接流式 deepseek-chat status=${streamResult.status} duration_ms=${roundMs(streamResult.durationMs)} attempts=${streamResult.attempts} delta_count=${streamResult.deltaCount} done=${streamResult.done ? 'yes' : 'no'} first=${quote(streamResult.first, 40)} last=${quote(streamResult.last, 40)} text=${quote(streamResult.text, MAX_SNIPPET_CHARS)}`);
    if (streamResult.deltaCount === 0) throw codedError('BRIDGE_STREAM_EMPTY');
  } finally {
    await stopBridge(bridgeChild);
    bridgeChild = null;
  }
}

async function main() {
  fs.mkdirSync(path.dirname(LOG_FILE), { recursive: true });
  fs.writeFileSync(LOG_FILE, '', 'utf8');

  try {
    apiKey = loadApiKey();
  } catch (err) {
    log(`[初始化] 密钥读取失败：${errorKind(err)}（未发起网络请求，未输出密钥内容）`);
    process.exitCode = 1;
    return;
  }

  let hardFailure = false;
  let keyStatus = 'unknown';
  let modelIds = [];

  log('=== 知屿 v1.1 真实 DeepSeek 探测 ===');
  log('[初始化] 已在进程内读取密钥；日志仅保留状态、耗时、模型名与回复/错误摘要，不输出任何凭据或完整请求内容。');

  // 1) 模型列表
  try {
    const result = await withRetry(() => requestBuffered({
      transport: https,
      hostname: API_HOST,
      port: 443,
      path: '/models',
      method: 'GET',
      headers: directHeaders(),
      timeoutMs: MODELS_TIMEOUT_MS,
      maxBytes: 2 * 1024 * 1024
    }));
    const json = parseJson(result.body);
    modelIds = extractModelIds(json);
    if (result.status === 200) {
      keyStatus = 'valid';
      log(`[1/5] GET /models status=200 duration_ms=${roundMs(result.durationMs)} attempts=${result.attempts} model_count=${modelIds.length} models=${quote(modelIds.join(', '), 400)}`);
      if (!json || !Array.isArray(json.data)) {
        log('[1/5] 模型列表响应格式非预期（缺少 data 数组）。');
      }
    } else {
      if (result.status === 401 || result.status === 403) keyStatus = 'invalid';
      hardFailure = true;
      log(`[1/5] GET /models status=${result.status} duration_ms=${roundMs(result.durationMs)} attempts=${result.attempts} error=${quote(summarizeApiError(result.body), 300)}`);
    }
  } catch (err) {
    hardFailure = true;
    log(`[1/5] GET /models 网络请求失败：${errorKind(err)} attempts=${err.attempts || RETRY_ATTEMPTS}`);
  }

  // 2) 非流式文本
  try {
    const result = await withRetry(() => requestBuffered({
      transport: https,
      hostname: API_HOST,
      port: 443,
      path: '/chat/completions',
      method: 'POST',
      headers: directHeaders(),
      body: {
        model: 'deepseek-chat',
        messages: [{ role: 'user', content: '用两句话说明间隔重复，并说明它属于哪类学习法。' }],
        stream: false,
        max_tokens: 200
      },
      timeoutMs: CHAT_TIMEOUT_MS
    }));
    if (result.status >= 200 && result.status < 300) {
      const json = parseJson(result.body);
      const reply = extractAssistantText(json);
      const hasUsage = !!(json && json.usage && typeof json.usage === 'object');
      log(`[2/5] 非流式 deepseek-chat status=${result.status} duration_ms=${roundMs(result.durationMs)} attempts=${result.attempts} usage=${hasUsage ? 'yes' : 'no'} reply=${quote(reply, MAX_SNIPPET_CHARS)}`);
    } else {
      if (result.status === 401 || result.status === 403) keyStatus = 'invalid';
      log(`[2/5] 非流式 deepseek-chat status=${result.status} duration_ms=${roundMs(result.durationMs)} attempts=${result.attempts} error=${quote(summarizeApiError(result.body), 300)}`);
    }
  } catch (err) {
    hardFailure = true;
    log(`[2/5] 非流式 deepseek-chat 网络请求失败：${errorKind(err)} attempts=${err.attempts || RETRY_ATTEMPTS}`);
  }

  // 3) 流式文本
  try {
    const result = await withRetry(() => requestSse({
      transport: https,
      hostname: API_HOST,
      port: 443,
      path: '/chat/completions',
      headers: directHeaders(),
      body: {
        model: 'deepseek-chat',
        messages: [{ role: 'user', content: '请用一句话解释主动回忆，并举一个学习中的例子。' }],
        stream: true,
        max_tokens: 200
      },
      timeoutMs: STREAM_TIMEOUT_MS
    }), {
      shouldRetryResult: (r) => r.deltaCount === 0 && isRetryableStatus(r.status)
    });
    if (result.status >= 200 && result.status < 300) {
      log(`[3/5] 流式 deepseek-chat status=${result.status} duration_ms=${roundMs(result.durationMs)} attempts=${result.attempts} delta_count=${result.deltaCount} done=${result.done ? 'yes' : 'no'} first=${quote(result.first, 40)} last=${quote(result.last, 40)} parse_errors=${result.parseErrors}`);
    } else {
      if (result.status === 401 || result.status === 403) keyStatus = 'invalid';
      log(`[3/5] 流式 deepseek-chat status=${result.status} duration_ms=${roundMs(result.durationMs)} attempts=${result.attempts} error=${quote(summarizeApiError(result.errorBody), 300)}`);
    }
  } catch (err) {
    hardFailure = true;
    log(`[3/5] 流式 deepseek-chat 网络请求失败：${errorKind(err)} attempts=${err.attempts || RETRY_ATTEMPTS}`);
  }

  // 4) 多模态（OpenAI content 数组 + image_url data URL）
  let visionDataUrl = null;
  try {
    const png = fs.readFileSync(FIXTURE_FILE);
    const dimensions = pngDimensions(png);
    const dimensionText = dimensions ? `${dimensions.width}x${dimensions.height}` : 'unknown';
    visionDataUrl = `data:image/png;base64,${png.toString('base64')}`;
    log(`[4/5] 图片 fixture=tests/fixtures/vision-question.png actual_dimensions=${dimensionText} png_bytes=${png.length} data_url=ready`);
  } catch (err) {
    log(`[4/5] 图片 fixture 读取失败：${errorKind(err)}`);
  }

  if (visionDataUrl) {
    for (const model of ['deepseek-chat', 'deepseek-flash']) {
      try {
        const result = await withRetry(() => requestBuffered({
          transport: https,
          hostname: API_HOST,
          port: 443,
          path: '/chat/completions',
          method: 'POST',
          headers: directHeaders(),
          body: {
            model,
            messages: [{
              role: 'user',
              content: [
                { type: 'text', text: '请读取图片中的算式并给出答案。' },
                { type: 'image_url', image_url: { url: visionDataUrl } }
              ]
            }],
            stream: false,
            max_tokens: 100
          },
          timeoutMs: CHAT_TIMEOUT_MS
        }));
        if (result.status >= 200 && result.status < 300) {
          const reply = extractAssistantText(parseJson(result.body));
          log(`[4/5] 图片 ${model} status=${result.status} duration_ms=${roundMs(result.durationMs)} attempts=${result.attempts} reply=${quote(reply, MAX_SNIPPET_CHARS)}`);
        } else {
          log(`[4/5] 图片 ${model} status=${result.status} duration_ms=${roundMs(result.durationMs)} attempts=${result.attempts} error=${quote(summarizeApiError(result.body), 300)}`);
        }
      } catch (err) {
        log(`[4/5] 图片 ${model} 网络请求失败：${errorKind(err)} attempts=${err.attempts || RETRY_ATTEMPTS}`);
      }
    }
  }

  // 5) 通过真实桥接做一次 models + 非流式 + 流式自测
  try {
    await runBridgeCheck();
  } catch (err) {
    hardFailure = true;
    log(`[5/5] 桥接验证失败：${errorKind(err)}`);
  }

  log(`=== 探测结束；key_status=${keyStatus}；桥接子进程已关闭 ===`);
  if (hardFailure) process.exitCode = 1;
}

main().catch((err) => {
  try {
    log(`[探测异常] ${errorKind(err)}`);
  } catch {
    process.stderr.write(`[probe] 探测异常（${errorKind(err)}）\n`);
  }
  process.exitCode = 1;
}).finally(() => {
  forceKillBridge();
});
