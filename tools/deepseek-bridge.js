#!/usr/bin/env node
'use strict';

// 本地 OpenAI 兼容测试桥接：把 Android 模拟器的请求转发到真实 DeepSeek。
// 仅在服务端读取密钥文件并注入 Authorization；不记录请求/响应正文或鉴权头。
const http = require('http');
const https = require('https');
const fs = require('fs');
const path = require('path');
const os = require('os');

const HOST = '127.0.0.1';
const UPSTREAM_HOST = 'api.deepseek.com';
const DEFAULT_PORT = 8788;
const DEFAULT_KEY_FILE = path.join(os.homedir(), 'Desktop', 'deepseek-api-key.txt');
const KEY_FILE = process.env.DEEPSEEK_KEY_FILE || DEFAULT_KEY_FILE;
const LOG_FILE = path.join(__dirname, '..', 'build-logs', 'real-deepseek-bridge.log');
const MAX_BODY_BYTES = 32 * 1024 * 1024;
const UPSTREAM_IDLE_TIMEOUT_MS = 120000;

const REQUEST_STRIP_HEADERS = new Set([
  'host', 'connection', 'keep-alive', 'proxy-authenticate', 'proxy-authorization',
  'te', 'trailer', 'transfer-encoding', 'upgrade', 'authorization',
  'content-length', 'accept-encoding', 'expect'
]);
const RESPONSE_STRIP_HEADERS = new Set([
  'connection', 'keep-alive', 'proxy-authenticate', 'proxy-authorization',
  'te', 'trailer', 'transfer-encoding', 'upgrade'
]);

const UPSTREAM_ERROR = {
  error: { message: 'Bridge upstream request failed.', type: 'bridge_upstream_error' }
};

function failStartup(message) {
  console.error(`[deepseek-bridge] ${message}`);
  process.exit(1);
}

function resolvePort(raw) {
  if (raw === undefined || raw === '') return DEFAULT_PORT;
  if (!/^\d+$/.test(raw)) return null;
  const n = Number(raw);
  return Number.isInteger(n) && n >= 1 && n <= 65535 ? n : null;
}

const PORT = resolvePort(process.env.BRIDGE_PORT);
if (PORT === null) failStartup('BRIDGE_PORT 必须是 1-65535 的整数');

function loadKey() {
  const content = fs.readFileSync(KEY_FILE, 'utf8');
  const match = content.match(/sk-[A-Za-z0-9_\-]{10,}/);
  if (!match) throw Object.assign(new Error('KEY_FORMAT'), { code: 'KEY_FORMAT' });
  return match[0];
}

let apiKey;
try {
  apiKey = loadKey();
} catch (err) {
  failStartup(`密钥读取失败（${err && err.code ? err.code : 'ERROR'}）`);
}

try {
  fs.mkdirSync(path.dirname(LOG_FILE), { recursive: true });
} catch {
  // 日志目录不可写时继续代理，仅放弃文件日志。
}

const activeUpstreams = new Set();
let shuttingDown = false;

function normalizeModel(value) {
  if (typeof value !== 'string') return 'unknown';
  const cleaned = value.replace(/[\u0000-\u001f\u007f]/g, '?').slice(0, 80);
  return cleaned.length > 0 ? cleaned : 'unknown';
}

function appendLog(fields) {
  // 只写允许的请求元数据字段；不写正文、密钥或请求/响应头部。
  const line = [
    `method=${fields.method}`,
    `path=${fields.path}`,
    `model=${JSON.stringify(fields.model)}`,
    `stream=${fields.stream ? 'true' : 'false'}`,
    `status=${fields.status}`,
    `duration_ms=${fields.durationMs}`,
    `req_bytes=${fields.reqBytes}`,
    `resp_bytes=${fields.respBytes}`
  ].join(' ') + '\n';
  try {
    fs.appendFileSync(LOG_FILE, line, 'utf8');
  } catch {
    // 日志失败不影响代理。
  }
}

function sendJson(res, status, obj) {
  if (res.destroyed || res.writableEnded || res.headersSent) return 0;
  const payload = Buffer.from(JSON.stringify(obj), 'utf8');
  try {
    res.writeHead(status, {
      'Content-Type': 'application/json; charset=utf-8',
      'Content-Length': String(payload.length),
      'Cache-Control': 'no-store'
    });
    res.end(payload);
    return payload.length;
  } catch {
    return 0;
  }
}

function matchRoute(method, rawUrl) {
  let pathname;
  try {
    pathname = new URL(rawUrl || '/', `http://${HOST}`).pathname;
  } catch {
    return { error: 400 };
  }
  pathname = pathname.replace(/\/+$/, '') || '/';

  if (/^\/(?:v1\/)?chat\/completions$/.test(pathname)) {
    return method === 'POST' ? { upstreamPath: pathname, kind: 'chat' } : { error: 405 };
  }
  if (/^\/(?:v1\/)?models$/.test(pathname)) {
    return method === 'GET' ? { upstreamPath: pathname, kind: 'models' } : { error: 405 };
  }
  return { error: 404 };
}

function proxyRequest(req, res, route, body, meta, started) {
  let upstreamReq = null;
  let upstreamRes = null;
  let finished = false;
  let status = 0;
  let respBytes = 0;

  const finish = (finalStatus) => {
    if (finished) return;
    finished = true;
    const durationMs = Number(process.hrtime.bigint() - started) / 1e6;
    appendLog({
      method: req.method,
      path: route.upstreamPath,
      model: meta.model,
      stream: meta.stream,
      status: finalStatus,
      durationMs: durationMs.toFixed(1),
      reqBytes: body.length,
      respBytes
    });
  };

  const abortUpstream = () => {
    if (upstreamRes) upstreamRes.destroy();
    if (upstreamReq) upstreamReq.destroy();
  };

  // 请求体读完后 req 的 close 是正常事件；客户端断开要看 res 是否已正常结束。
  res.on('close', () => {
    if (!res.writableEnded) abortUpstream();
  });
  res.on('error', abortUpstream);

  const headers = {};
  for (const [name, value] of Object.entries(req.headers)) {
    if (value === undefined) continue;
    if (REQUEST_STRIP_HEADERS.has(name.toLowerCase())) continue;
    headers[name.toLowerCase()] = value;
  }
  headers.authorization = `Bearer ${apiKey}`;
  headers['accept-encoding'] = 'identity';
  if (req.method === 'POST') headers['content-length'] = String(body.length);

  const options = {
    hostname: UPSTREAM_HOST,
    port: 443,
    path: route.upstreamPath,
    method: req.method,
    headers,
    agent: false
  };

  try {
    upstreamReq = https.request(options, (upstream) => {
      upstreamRes = upstream;
      status = upstream.statusCode || 502;

      const responseHeaders = {};
      for (const [name, value] of Object.entries(upstream.headers)) {
        if (value === undefined) continue;
        if (RESPONSE_STRIP_HEADERS.has(name.toLowerCase())) continue;
        responseHeaders[name] = value;
      }

      if (res.destroyed || res.writableEnded) {
        upstream.destroy();
        finish(status);
        return;
      }

      try {
        res.writeHead(status, responseHeaders);
        res.flushHeaders();
      } catch {
        upstream.destroy();
        if (!res.writableEnded && !res.destroyed) res.destroy();
        finish(502);
        return;
      }

      upstream.on('data', (chunk) => {
        if (res.destroyed || res.writableEnded) return;
        respBytes += chunk.length;
        let canContinue = true;
        try {
          canContinue = res.write(chunk);
        } catch {
          canContinue = false;
        }
        if (!canContinue) {
          upstream.pause();
          res.once('drain', () => {
            if (!res.destroyed && !res.writableEnded) upstream.resume();
          });
        }
      });

      upstream.on('end', () => {
        if (!res.writableEnded && !res.destroyed) res.end();
        finish(status);
      });

      upstream.on('aborted', () => {
        if (!res.writableEnded && !res.destroyed) res.destroy();
        finish(status || 502);
      });

      upstream.on('error', () => {
        if (!res.writableEnded && !res.destroyed) res.destroy();
        finish(status || 502);
      });
    });
  } catch {
    respBytes = sendJson(res, 502, UPSTREAM_ERROR);
    finish(502);
    return;
  }

  activeUpstreams.add(upstreamReq);
  upstreamReq.on('close', () => activeUpstreams.delete(upstreamReq));
  upstreamReq.setTimeout(UPSTREAM_IDLE_TIMEOUT_MS, () => {
    upstreamReq.destroy(Object.assign(new Error('UPSTREAM_TIMEOUT'), { code: 'ETIMEDOUT' }));
  });
  upstreamReq.on('error', () => {
    if (!res.headersSent) {
      respBytes = sendJson(res, 502, UPSTREAM_ERROR);
      finish(502);
    } else {
      if (!res.writableEnded && !res.destroyed) res.destroy();
      finish(status || 502);
    }
  });

  if (req.method === 'POST' && body.length > 0) upstreamReq.write(body);
  upstreamReq.end();
}

const server = http.createServer((req, res) => {
  const route = matchRoute(req.method, req.url);
  if (route.error) {
    const message = route.error === 405 ? 'Method not allowed.' : 'Not found.';
    sendJson(res, route.error, { error: { message, type: 'invalid_request_error' } });
    return;
  }

  const started = process.hrtime.bigint();
  const chunks = [];
  let reqBytes = 0;
  let tooLarge = false;
  let clientGone = false;

  req.on('aborted', () => { clientGone = true; });
  req.on('error', () => { clientGone = true; });
  req.on('data', (chunk) => {
    reqBytes += chunk.length;
    if (reqBytes > MAX_BODY_BYTES) {
      tooLarge = true;
      chunks.length = 0;
      return;
    }
    if (!tooLarge) chunks.push(chunk);
  });
  req.on('end', () => {
    if (clientGone || res.destroyed) return;

    const meta = { model: 'unknown', stream: false };

    if (tooLarge) {
      const respBytes = sendJson(res, 413, {
        error: { message: 'Request body too large.', type: 'invalid_request_error' }
      });
      appendLog({
        method: req.method,
        path: route.upstreamPath,
        model: meta.model,
        stream: meta.stream,
        status: 413,
        durationMs: (Number(process.hrtime.bigint() - started) / 1e6).toFixed(1),
        reqBytes,
        respBytes
      });
      return;
    }

    const body = Buffer.concat(chunks);
    if (route.kind === 'chat' && body.length > 0) {
      try {
        const parsed = JSON.parse(body.toString('utf8'));
        if (parsed && typeof parsed === 'object' && !Array.isArray(parsed)) {
          meta.model = normalizeModel(parsed.model);
          meta.stream = parsed.stream === true;
        }
      } catch {
        // 透传非法 JSON，让上游返回它自己的错误；不记录正文。
      }
    }

    try {
      proxyRequest(req, res, route, body, meta, started);
    } catch {
      const respBytes = sendJson(res, 500, {
        error: { message: 'Bridge internal error.', type: 'bridge_error' }
      });
      appendLog({
        method: req.method,
        path: route.upstreamPath,
        model: meta.model,
        stream: meta.stream,
        status: 500,
        durationMs: (Number(process.hrtime.bigint() - started) / 1e6).toFixed(1),
        reqBytes: body.length,
        respBytes
      });
    }
  });
});

server.on('error', (err) => {
  console.error(`[deepseek-bridge] 监听失败（${err && err.code ? err.code : 'ERROR'}）`);
  process.exit(1);
});

server.on('clientError', (_err, socket) => {
  try {
    socket.end('HTTP/1.1 400 Bad Request\r\nConnection: close\r\n\r\n');
  } catch {
    // 忽略已断开的客户端。
  }
});

function shutdown() {
  if (shuttingDown) return;
  shuttingDown = true;
  for (const upstreamReq of activeUpstreams) {
    try { upstreamReq.destroy(); } catch { /* ignore */ }
  }
  if (typeof server.closeAllConnections === 'function') server.closeAllConnections();
  const forceExit = setTimeout(() => process.exit(0), 1500);
  forceExit.unref();
  try {
    server.close(() => process.exit(0));
  } catch {
    process.exit(0);
  }
}

process.on('SIGINT', shutdown);
process.on('SIGTERM', shutdown);

server.listen(PORT, HOST, () => {
  console.log(`[deepseek-bridge] listening on http://${HOST}:${PORT} (OpenAI-compatible; upstream=https://${UPSTREAM_HOST})`);
});
