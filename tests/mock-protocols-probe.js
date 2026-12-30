#!/usr/bin/env node
'use strict';

// 知屿 mock 三协议（OpenAI 兼容 / Claude / Gemini）自检，并覆盖 OpenAI 兼容上的 DeepSeek 模拟
// （thinking 开关驱动 reasoning_content、deepseek_web_search 驱动 server_tool_event/server_tool_calls/annotations）。
// 自动在临时端口启动 tools/mock-openai-server.js（PORT + MOCK_LOG 环境变量），
// 不读取真实 Key，不触碰/重启正在监听 8787 的 mock 进程；探测结束后关闭自己启动的子进程。
const http = require('http');
const fs = require('fs');
const path = require('path');
const net = require('net');
const { spawn } = require('child_process');

const ROOT = path.resolve(__dirname, '..');
const MOCK_FILE = path.join(ROOT, 'tools', 'mock-openai-server.js');
const SERVER_LOG = path.join(ROOT, 'build-logs', 'mock-protocols-probe.server.log');
const FORBIDDEN_PORT = 8787;
const READY_TIMEOUT_MS = 12000;
const REQUEST_TIMEOUT_MS = 15000;

// 仅本探测使用的假凭据，用于验证“任意非空 Key 可用”以及“日志绝不出现 Key”。
const OPENAI_KEY = 'probe-openai-key-7f3a';
const CLAUDE_KEY = 'probe-claude-key-9c1d';
const GEMINI_KEY = 'probe-gemini-key-4b2e';
const IMAGE_DATA = 'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==';
const QUESTION_MARKER = 'probe-question-marker-91c7';
const DEEPSEEK_QUESTION_MARKER = 'probe-deepseek-question-marker-52a9';
const REFS_SYSTEM = [
  '你是学习助手。',
  '[1] 来源：《测试知识库》 / 《条目一》',
  '第一段参考资料。',
  '[2] 来源：《测试知识库》 / 《条目二》',
  '第二段参考资料。'
].join('\n');
const ANTHROPIC_VERSION = '2023-06-01';

let PORT = 0;
let child = null;
let spawnFailed = false;
let passes = 0;
let failures = 0;

function sleep(ms) {
  return new Promise((resolve) => setTimeout(resolve, ms));
}

function safeError(err) {
  if (!err) return 'UNKNOWN_ERROR';
  const code = err.code ? `${err.code} ` : '';
  return (code + String(err.message || '')).replace(/\s+/g, ' ').slice(0, 240) || 'UNKNOWN_ERROR';
}

function assert(cond, msg) {
  if (!cond) throw new Error(msg || 'ASSERT');
}

async function check(name, fn) {
  try {
    const detail = await fn();
    passes++;
    console.log(`PASS  ${name}${detail ? '  ' + detail : ''}`);
  } catch (err) {
    failures++;
    console.log(`FAIL  ${name}  ${safeError(err)}`);
  }
}

function freePort() {
  return new Promise((resolve, reject) => {
    const srv = net.createServer();
    srv.unref();
    srv.once('error', reject);
    srv.listen(0, '127.0.0.1', () => {
      const address = srv.address();
      const port = address && typeof address === 'object' ? address.port : 0;
      srv.close(() => resolve(port));
    });
  });
}

async function resolvePort() {
  const raw = process.env.MOCK_PROBE_PORT;
  let port;
  if (raw === undefined || raw === '') {
    port = await freePort();
  } else {
    if (!/^\d+$/.test(raw)) throw new Error('MOCK_PROBE_PORT 必须是 1-65535 的整数');
    port = Number(raw);
    if (!Number.isInteger(port) || port < 1 || port > 65535) throw new Error('MOCK_PROBE_PORT 必须是 1-65535 的整数');
  }
  if (!Number.isInteger(port) || port < 1 || port > 65535) throw new Error('未能获取临时端口');
  if (port === FORBIDDEN_PORT) throw new Error('探测端口不能是 8787（禁止干扰现有 mock 进程）');
  return port;
}

function startMock(port) {
  try {
    fs.mkdirSync(path.dirname(SERVER_LOG), { recursive: true });
    fs.writeFileSync(SERVER_LOG, '', 'utf8');
  } catch { /* 日志文件不可写不影响探测 */ }
  // 不使用管道 stdio：某些受限运行环境禁止 Node 子进程创建命名管道。
  const proc = spawn(process.execPath, [MOCK_FILE], {
    cwd: ROOT,
    env: Object.assign({}, process.env, { PORT: String(port), MOCK_LOG: SERVER_LOG }),
    stdio: 'ignore',
    windowsHide: true
  });
  proc.once('error', () => { spawnFailed = true; });
  return proc;
}

function request(options) {
  const { method = 'GET', reqPath, headers = {}, body, timeoutMs = REQUEST_TIMEOUT_MS } = options;
  return new Promise((resolve, reject) => {
    const payload = body === undefined ? null : Buffer.from(typeof body === 'string' ? body : JSON.stringify(body), 'utf8');
    const reqHeaders = Object.assign({ Accept: 'application/json', 'Accept-Encoding': 'identity' }, headers);
    if (payload) {
      if (!reqHeaders['Content-Type'] && !reqHeaders['content-type']) reqHeaders['Content-Type'] = 'application/json';
      reqHeaders['Content-Length'] = String(payload.length);
    }
    const req = http.request({
      hostname: '127.0.0.1',
      port: PORT,
      path: reqPath,
      method,
      headers: reqHeaders,
      agent: false
    }, (res) => {
      const chunks = [];
      res.on('data', (chunk) => chunks.push(chunk));
      res.on('end', () => {
        const text = Buffer.concat(chunks).toString('utf8');
        let json = null;
        try { json = JSON.parse(text); } catch { /* 可能是 SSE 文本 */ }
        resolve({ status: res.statusCode || 0, headers: res.headers, text, json });
      });
      res.on('error', reject);
    });
    req.setTimeout(timeoutMs, () => req.destroy(Object.assign(new Error('ETIMEDOUT'), { code: 'ETIMEDOUT' })));
    req.on('error', reject);
    if (payload) req.write(payload);
    req.end();
  });
}

async function waitReady() {
  const deadline = Date.now() + READY_TIMEOUT_MS;
  let last = 'no-response';
  while (Date.now() < deadline) {
    if (spawnFailed) throw new Error('MOCK_SPAWN_FAILED');
    if (child && (child.exitCode !== null || child.signalCode !== null)) throw new Error('MOCK_EXIT_EARLY');
    try {
      const r = await request({
        method: 'GET',
        reqPath: '/v1/models',
        headers: { Authorization: `Bearer ${OPENAI_KEY}` },
        timeoutMs: 800
      });
      if (r.status === 200) return;
      last = `status=${r.status}`;
    } catch (err) {
      last = err && err.code ? err.code : 'REQUEST_ERROR';
    }
    await sleep(120);
  }
  throw new Error(`MOCK_START_TIMEOUT last=${last}`);
}

async function stopMock() {
  const proc = child;
  child = null;
  if (!proc || proc.exitCode !== null || proc.signalCode !== null) return;
  await new Promise((resolve) => {
    let finished = false;
    const finish = () => {
      if (finished) return;
      finished = true;
      clearTimeout(timer);
      resolve();
    };
    const timer = setTimeout(() => {
      try { proc.kill('SIGKILL'); } catch { /* ignore */ }
      finish();
    }, 3000);
    proc.once('exit', finish);
    try { proc.kill('SIGTERM'); } catch { finish(); }
  });
}

function forceKillMock() {
  if (child && child.exitCode === null && child.signalCode === null) {
    try { child.kill('SIGKILL'); } catch { /* ignore */ }
  }
}

process.on('exit', forceKillMock);
process.once('SIGINT', () => { forceKillMock(); process.exit(130); });
process.once('SIGTERM', () => { forceKillMock(); process.exit(143); });

// 解析 SSE 文本为 { event, data } 列表（data 保留原始字符串）。
function parseSse(text) {
  const events = [];
  let eventName = '';
  let dataLines = [];
  const dispatch = () => {
    if (dataLines.length > 0) {
      events.push({ event: eventName, data: dataLines.join('\n').trim() });
    }
    eventName = '';
    dataLines = [];
  };
  for (const rawLine of String(text).split(/\r?\n/)) {
    if (rawLine === '') { dispatch(); continue; }
    if (rawLine.startsWith('event:')) { eventName = rawLine.slice(6).trim(); continue; }
    if (rawLine.startsWith('data:')) {
      let data = rawLine.slice(5);
      if (data.startsWith(' ')) data = data.slice(1);
      dataLines.push(data);
    }
  }
  dispatch();
  return events;
}

function hasErrorMessage(json) {
  return !!(json && json.error && typeof json.error.message === 'string' && json.error.message.trim().length > 0);
}

function isSse(r) {
  return /text\/event-stream/i.test(String(r.headers['content-type'] || ''));
}

function openAiText(json) {
  const message = json && Array.isArray(json.choices) && json.choices[0] && json.choices[0].message;
  return message && typeof message.content === 'string' ? message.content : '';
}

function claudeText(json) {
  const blocks = json && Array.isArray(json.content) ? json.content : [];
  return blocks.filter((b) => b && b.type === 'text' && typeof b.text === 'string').map((b) => b.text).join('');
}

function geminiText(json) {
  const candidate = json && Array.isArray(json.candidates) ? json.candidates[0] : null;
  const parts = candidate && candidate.content && Array.isArray(candidate.content.parts) ? candidate.content.parts : [];
  return parts.filter((p) => p && typeof p.text === 'string').map((p) => p.text).join('');
}

// 解析 OpenAI 兼容 SSE：断言每个 data 都是 JSON 或 [DONE]，且 [DONE] 只在最后出现。
function parseOpenAiChunks(r) {
  const events = parseSse(r.text);
  const chunks = [];
  let done = false;
  let doneIndex = -1;
  for (let i = 0; i < events.length; i++) {
    const e = events[i];
    if (e.data === '[DONE]') {
      assert(!done, 'SSE 出现多个 [DONE]');
      done = true;
      doneIndex = i;
      continue;
    }
    let json;
    try { json = JSON.parse(e.data); } catch { throw new Error(`SSE data 不是合法 JSON：${e.data.slice(0, 40)}`); }
    assert(json && json.object === 'chat.completion.chunk', 'chunk.object 非 chat.completion.chunk');
    assert(Array.isArray(json.choices) && json.choices[0], 'chunk 缺少 choices[0]');
    chunks.push({ index: i, json });
  }
  return { events, chunks, done, doneIndex };
}

// 汇总 OpenAI 兼容流式 chunk：reasoning/content 文本、分片数、事件顺序下标与最终扩展字段。
function collectOpenAiStream(chunks) {
  const s = {
    reasoning: '', content: '', reasoningChunks: 0, contentChunks: 0,
    firstReasoningIndex: -1, lastReasoningIndex: -1, firstContentIndex: -1, lastContentIndex: -1,
    toolEvents: [], serverToolCalls: null, annotations: null, finish: null
  };
  for (const { index, json } of chunks) {
    const choice = json.choices[0];
    const delta = choice.delta && typeof choice.delta === 'object' ? choice.delta : {};
    if (typeof delta.reasoning_content === 'string' && delta.reasoning_content.length > 0) {
      s.reasoning += delta.reasoning_content;
      s.reasoningChunks++;
      if (s.firstReasoningIndex < 0) s.firstReasoningIndex = index;
      s.lastReasoningIndex = index;
    }
    if (typeof delta.content === 'string' && delta.content.length > 0) {
      s.content += delta.content;
      s.contentChunks++;
      if (s.firstContentIndex < 0) s.firstContentIndex = index;
      s.lastContentIndex = index;
    }
    if (choice.server_tool_event) s.toolEvents.push({ index, event: choice.server_tool_event });
    if (choice.finish_reason) s.finish = { index, choice, json };
    if (Array.isArray(delta.server_tool_calls)) s.serverToolCalls = { index, value: delta.server_tool_calls };
    if (Array.isArray(delta.annotations)) s.annotations = { index, value: delta.annotations };
  }
  return s;
}

function isHttpsUrl(value) {
  return typeof value === 'string' && /^https:\/\/[^\s]+$/.test(value);
}

// 断言一次 DeepSeek 联网搜索调用（call_started / call_completed / 最终 server_tool_calls 共用）。
function assertSearchCall(call, label, expectSources) {
  assert(call && typeof call === 'object', `${label} 缺少 call`);
  assert(call.index === 0, `${label} call.index 非 0`);
  assert(typeof call.id === 'string' && call.id.length > 0, `${label} call.id 缺失`);
  assert(call.type === 'deepseek_web_search', `${label} call.type 非 deepseek_web_search`);
  assert(call.kind === 'search', `${label} call.kind 非 search`);
  assert(call.action && call.action.type === 'search', `${label} action.type 非 search`);
  assert(Array.isArray(call.action.queries) && call.action.queries.length > 0
    && call.action.queries.every((q) => typeof q === 'string' && q.length > 0), `${label} action.queries 缺失`);
  if (expectSources) {
    assert(Array.isArray(call.sources) && call.sources.length >= 2, `${label} sources 少于 2 条`);
    for (const src of call.sources) {
      assert(src && src.type === 'url', `${label} source.type 非 url`);
      assert(isHttpsUrl(src.url), `${label} source.url 非 https`);
      assert(typeof src.title === 'string' && src.title.length > 0, `${label} source.title 缺失`);
      assert(typeof src.snippet === 'string' && src.snippet.length > 0, `${label} source.snippet 缺失`);
      assert(typeof src.site_name === 'string' && src.site_name.length > 0, `${label} source.site_name 缺失`);
    }
    assert(call.sources.some((src) => src.url === 'https://example.com/zhiyu-search' && src.title === '知屿测试联网来源'), `${label} 缺少固定来源 1`);
    assert(call.sources.some((src) => src.url === 'https://example.com/zhiyu-search-2'), `${label} 缺少固定来源 2`);
  }
}

// 断言 annotations：类型/URL/标题/区间合法，且区间切片正好是正文中的 [1]、[2] 角标。
function assertCitations(annotations, content) {
  assert(Array.isArray(annotations) && annotations.length >= 2, 'annotations 少于 2 条');
  annotations.forEach((a, i) => {
    assert(a && a.type === 'url_citation', 'annotation.type 非 url_citation');
    const c = a.url_citation;
    assert(c && isHttpsUrl(c.url), 'url_citation.url 非 https');
    assert(typeof c.title === 'string' && c.title.length > 0, 'url_citation.title 缺失');
    assert(Number.isInteger(c.start_index) && Number.isInteger(c.end_index), 'start_index/end_index 非整数');
    assert(c.start_index >= 0 && c.end_index > c.start_index && c.end_index <= content.length, '引用区间越界');
    assert(content.slice(c.start_index, c.end_index) === `[${i + 1}]`, `引用区间文本非 [${i + 1}]`);
  });
  const urls = annotations.map((a) => a.url_citation.url);
  assert(urls.includes('https://example.com/zhiyu-search'), 'annotations 缺少固定来源 1');
  assert(urls.includes('https://example.com/zhiyu-search-2'), 'annotations 缺少固定来源 2');
}

function claudeHeaders(extra) {
  return Object.assign({ 'x-api-key': CLAUDE_KEY, 'anthropic-version': ANTHROPIC_VERSION }, extra || {});
}

function claudeImage() {
  return { type: 'image', source: { type: 'base64', media_type: 'image/png', data: IMAGE_DATA } };
}

function geminiImage() {
  return { inline_data: { mime_type: 'image/png', data: IMAGE_DATA } };
}

async function runChecks() {
  // ---------------- OpenAI 兼容 ----------------
  await check('OpenAI GET /v1/models 返回 data[].id（zhiyu-mock/vision-mock/study-model-x/deepseek-mock/claude-mock/gemini-mock）', async () => {
    const r = await request({ reqPath: '/v1/models', headers: { Authorization: `Bearer ${OPENAI_KEY}` } });
    assert(r.status === 200, `status=${r.status}`);
    const json = r.json;
    assert(json && json.object === 'list' && Array.isArray(json.data), '缺少 object=list 或 data 数组');
    const ids = json.data.map((m) => m && m.id);
    for (const need of ['zhiyu-mock', 'vision-mock', 'study-model-x', 'deepseek-mock', 'claude-mock', 'gemini-mock']) {
      assert(ids.includes(need), `缺少模型 ${need}`);
    }
    assert(json.data.every((m) => m && typeof m.id === 'string' && m.object === 'model'), '模型项缺少 id/object=model');
    return `models=${ids.join(',')}`;
  });

  await check('OpenAI POST /v1/chat/completions 非流式（测试连接）', async () => {
    const r = await request({
      method: 'POST',
      reqPath: '/v1/chat/completions',
      headers: { Authorization: `Bearer ${OPENAI_KEY}` },
      body: {
        model: 'zhiyu-mock',
        stream: false,
        messages: [
          { role: 'system', content: '你是一个连接测试助手，只回复：连接成功' },
          { role: 'user', content: '请只回复：连接成功' }
        ]
      }
    });
    assert(r.status === 200, `status=${r.status}`);
    assert(r.json && r.json.object === 'chat.completion', 'object 非 chat.completion');
    assert(openAiText(r.json) === '连接成功', `reply=${JSON.stringify(openAiText(r.json).slice(0, 40))}`);
    assert(r.json.choices[0].finish_reason === 'stop', 'finish_reason 非 stop');
    return 'text=连接成功';
  });

  await check('OpenAI 非流式（参考来源 + 2 张图片）', async () => {
    const imageUrl = { url: `data:image/png;base64,${IMAGE_DATA}` };
    const r = await request({
      method: 'POST',
      reqPath: '/v1/chat/completions',
      headers: { Authorization: `Bearer ${OPENAI_KEY}` },
      body: {
        model: 'vision-mock',
        stream: false,
        messages: [
          { role: 'system', content: REFS_SYSTEM },
          {
            role: 'user',
            content: [
              { type: 'text', text: `${QUESTION_MARKER} 请看这两张图片` },
              { type: 'image_url', image_url: imageUrl },
              { type: 'image_url', image_url: imageUrl }
            ]
          }
        ]
      }
    });
    assert(r.status === 200, `status=${r.status}`);
    const text = openAiText(r.json);
    assert(text.includes('本地模拟模型的联网回答'), '缺少“本地模拟模型的联网回答”');
    assert(text.includes('已收到 **2 张图片**，并读取了 **2 段** 参考资料'), '图片/参考来源计数不符');
    return 'text=联网回答；images=2；refs=2';
  });

  await check('OpenAI 非流式（无资料来源）', async () => {
    const r = await request({
      method: 'POST',
      reqPath: '/v1/chat/completions',
      headers: { Authorization: `Bearer ${OPENAI_KEY}` },
      body: { model: 'zhiyu-mock', stream: false, messages: [{ role: 'user', content: '普通问题' }] }
    });
    assert(r.status === 200, `status=${r.status}`);
    const text = openAiText(r.json);
    assert(text.includes('这是来自本地模拟模型的通用回答（本次没有检索到知识库资料）。'), '通用回答文案变化');
    assert(!text.includes('已收到 **'), '无图时不应出现图片计数');
    return 'text=通用回答；images=0';
  });

  await check('OpenAI POST /v1/chat/completions 流式 SSE（参考来源 + 1 张图片）', async () => {
    const r = await request({
      method: 'POST',
      reqPath: '/v1/chat/completions',
      headers: { Authorization: `Bearer ${OPENAI_KEY}` },
      body: {
        model: 'zhiyu-mock',
        stream: true,
        messages: [
          { role: 'system', content: REFS_SYSTEM },
          {
            role: 'user',
            content: [
              { type: 'text', text: '流式图片问题' },
              { type: 'image_url', image_url: { url: `data:image/png;base64,${IMAGE_DATA}` } }
            ]
          }
        ]
      }
    });
    assert(r.status === 200, `status=${r.status}`);
    assert(isSse(r), 'Content-Type 不是 text/event-stream');
    const events = parseSse(r.text);
    assert(events.some((e) => e.data === '[DONE]'), '缺少 data: [DONE]');
    let text = '';
    let chunks = 0;
    for (const event of events) {
      if (event.data === '[DONE]') continue;
      const json = JSON.parse(event.data);
      const delta = json && json.choices && json.choices[0] && json.choices[0].delta;
      if (delta && typeof delta.content === 'string' && delta.content.length > 0) {
        text += delta.content;
        chunks++;
      }
    }
    assert(chunks >= 2, `SSE 文本分片过少 chunks=${chunks}`);
    assert(text.includes('本地模拟模型的联网回答'), '缺少“本地模拟模型的联网回答”');
    assert(text.includes('已收到 **1 张图片**，并读取了 **2 段** 参考资料'), '图片/参考来源计数不符');
    return `chunks=${chunks} done=yes images=1 refs=2`;
  });

  await check('OpenAI 缺少 Authorization：chat 与 models 返回 401 JSON error.message', async () => {
    const chat = await request({
      method: 'POST',
      reqPath: '/v1/chat/completions',
      headers: { 'Content-Type': 'application/json' },
      body: { model: 'zhiyu-mock', messages: [{ role: 'user', content: 'hi' }] }
    });
    const models = await request({ reqPath: '/v1/models' });
    assert(chat.status === 401, `chat status=${chat.status}`);
    assert(models.status === 401, `models status=${models.status}`);
    assert(hasErrorMessage(chat.json), 'chat 错误缺少 error.message');
    assert(hasErrorMessage(models.json), 'models 错误缺少 error.message');
    return 'chat=401 models=401 error.message=present';
  });

  // ---------------- DeepSeek 模拟（模型思考 + 联网工具） ----------------
  await check('DeepSeek 流式（deepseek-mock + thinking enabled + deepseek_web_search）返回 reasoning → 搜索事件 → content → 最终 server_tool_calls/annotations', async () => {
    const r = await request({
      method: 'POST',
      reqPath: '/v1/chat/completions',
      headers: { Authorization: `Bearer ${OPENAI_KEY}` },
      body: {
        model: 'deepseek-mock',
        stream: true,
        thinking: { type: 'enabled' },
        tools: [{ type: 'deepseek_web_search' }],
        messages: [{ role: 'user', content: `${DEEPSEEK_QUESTION_MARKER} 介绍一下间隔重复` }]
      }
    });
    assert(r.status === 200, `status=${r.status}`);
    assert(isSse(r), 'Content-Type 不是 text/event-stream');
    const parsed = parseOpenAiChunks(r);
    assert(parsed.done, '缺少 data: [DONE]');
    assert(parsed.doneIndex === parsed.events.length - 1, '[DONE] 之后仍有事件');
    assert(parsed.chunks.length >= 5, `chunk 过少 chunks=${parsed.chunks.length}`);
    const s = collectOpenAiStream(parsed.chunks);
    assert(s.reasoningChunks >= 2, `reasoning_content 分片过少 chunks=${s.reasoningChunks}`);
    assert(s.reasoning.includes('联网来源'), `reasoning_content 内容不符：${s.reasoning.slice(0, 40)}`);
    assert(s.contentChunks >= 2, `content 分片过少 chunks=${s.contentChunks}`);
    assert(s.content.includes('本地模拟模型的通用回答'), '正文缺少基础回复模板');
    assert(s.content.includes('联网来源：[1][2]'), '正文缺少联网引用角标');
    // 顺序：reasoning_content → call_started → call_completed → content
    assert(s.toolEvents.length === 2, `server_tool_event 应恰好 2 个，实际 ${s.toolEvents.length}`);
    const started = s.toolEvents[0];
    const completed = s.toolEvents[1];
    assert(started.event.type === 'call_started', `第 1 个事件类型=${started.event.type}`);
    assert(completed.event.type === 'call_completed', `第 2 个事件类型=${completed.event.type}`);
    assert(started.index > s.lastReasoningIndex, 'call_started 应位于 reasoning_content 之后');
    assert(completed.index > started.index, 'call_completed 应位于 call_started 之后');
    assert(s.firstContentIndex > completed.index, 'content 应位于 server_tool_event 之后');
    for (const te of [started, completed]) {
      assert(te.event.step === 0, 'server_tool_event.step 非 0');
      assert(te.event.call && typeof te.event.call === 'object', 'server_tool_event 缺少 call');
      assert(te.event.call.id === started.event.call.id, 'call_started/call_completed 的 call.id 不一致');
    }
    assertSearchCall(started.event.call, 'call_started', false);
    assert(typeof started.event.call.status === 'string' && started.event.call.status.length > 0
      && started.event.call.status !== 'completed', `call_started.call.status=${started.event.call.status}`);
    assert(!('sources' in started.event.call), 'call_started 不应提前携带 sources');
    assertSearchCall(completed.event.call, 'call_completed', true);
    assert(completed.event.call.status === 'completed', 'call_completed.call.status 非 completed');
    // 最终 chunk：finish_reason=stop，delta 带 server_tool_calls 与 annotations
    assert(s.finish && s.finish.choice.finish_reason === 'stop', '缺少 finish_reason=stop 的最终 chunk');
    assert(s.finish.index === parsed.chunks[parsed.chunks.length - 1].index, 'finish chunk 不是最后一个 chunk');
    assert(s.serverToolCalls && s.serverToolCalls.index === s.finish.index, 'server_tool_calls 未在最后一个 chunk 的 delta 中');
    assert(s.annotations && s.annotations.index === s.finish.index, 'annotations 未在最后一个 chunk 的 delta 中');
    const steps = s.serverToolCalls.value;
    assert(Array.isArray(steps) && steps.length === 1, 'server_tool_calls 应恰好一步');
    assert(steps[0].index === 0, 'server_tool_calls[0].index 非 0');
    assert(steps[0].reasoning_content === s.reasoning, '步级 reasoning_content 与流式 reasoning 不一致');
    assert(Array.isArray(steps[0].calls) && steps[0].calls.length === 1, '步内 calls 应恰好一个');
    assertSearchCall(steps[0].calls[0], 'server_tool_calls[0].calls[0]', true);
    assert(steps[0].calls[0].status === 'completed', '最终 call.status 非 completed');
    assertCitations(s.annotations.value, s.content);
    return `chunks=${parsed.chunks.length} reasoning=${s.reasoningChunks} content=${s.contentChunks} events=${s.toolEvents.length} sources=${steps[0].calls[0].sources.length} annotations=${s.annotations.value.length} done=yes`;
  });

  await check('DeepSeek 流式（thinking disabled + deepseek_web_search）不返回 reasoning，仍返回搜索事件与引用', async () => {
    const r = await request({
      method: 'POST',
      reqPath: '/v1/chat/completions',
      headers: { Authorization: `Bearer ${OPENAI_KEY}` },
      body: {
        model: 'deepseek-mock',
        stream: true,
        thinking: { type: 'disabled' },
        tools: [{ type: 'deepseek_web_search' }],
        messages: [{ role: 'user', content: `${DEEPSEEK_QUESTION_MARKER} 搜索一下` }]
      }
    });
    assert(r.status === 200, `status=${r.status}`);
    assert(isSse(r), 'Content-Type 不是 text/event-stream');
    assert(!r.text.includes('reasoning_content'), 'thinking disabled 时响应仍出现 reasoning_content');
    const parsed = parseOpenAiChunks(r);
    assert(parsed.done, '缺少 data: [DONE]');
    const s = collectOpenAiStream(parsed.chunks);
    assert(s.reasoningChunks === 0 && s.reasoning === '', 'thinking disabled 时不应产出 reasoning');
    assert(s.contentChunks >= 2, `content 分片过少 chunks=${s.contentChunks}`);
    assert(s.content.includes('联网来源：[1][2]'), '正文缺少联网引用角标');
    assert(s.toolEvents.length === 2, `server_tool_event 应恰好 2 个，实际 ${s.toolEvents.length}`);
    assert(s.toolEvents[0].event.type === 'call_started', '缺少 call_started');
    assert(s.toolEvents[1].event.type === 'call_completed', '缺少 call_completed');
    assertSearchCall(s.toolEvents[1].event.call, 'call_completed', true);
    assert(s.finish && s.finish.choice.finish_reason === 'stop', '缺少 finish_reason=stop');
    assert(s.serverToolCalls && s.annotations, '最终 chunk 缺少 server_tool_calls 或 annotations');
    const step = s.serverToolCalls.value[0];
    assert(step && Array.isArray(step.calls) && step.calls.length === 1, '最终步骤缺少 calls');
    assert(!('reasoning_content' in step), 'thinking disabled 时步骤不应带 reasoning_content');
    assertSearchCall(step.calls[0], '最终 call', true);
    assertCitations(s.annotations.value, s.content);
    return `reasoning=0 content=${s.contentChunks} events=2 sources=${step.calls[0].sources.length} annotations=${s.annotations.value.length}`;
  });

  await check('DeepSeek 流式（thinking disabled 且未声明搜索）仅返回 content，无 reasoning/工具/来源', async () => {
    const r = await request({
      method: 'POST',
      reqPath: '/v1/chat/completions',
      headers: { Authorization: `Bearer ${OPENAI_KEY}` },
      body: {
        model: 'deepseek-mock',
        stream: true,
        thinking: { type: 'disabled' },
        messages: [{ role: 'user', content: `${DEEPSEEK_QUESTION_MARKER} 不联网回答` }]
      }
    });
    assert(r.status === 200, `status=${r.status}`);
    assert(isSse(r), 'Content-Type 不是 text/event-stream');
    for (const bad of ['reasoning_content', 'server_tool_event', 'server_tool_calls', 'annotations', 'deepseek_web_search', 'example.com']) {
      assert(!r.text.includes(bad), `未开启思考/搜索时响应出现 ${bad}`);
    }
    const parsed = parseOpenAiChunks(r);
    assert(parsed.done, '缺少 data: [DONE]');
    const s = collectOpenAiStream(parsed.chunks);
    assert(s.reasoningChunks === 0, '不应有 reasoning_content');
    assert(s.toolEvents.length === 0, '不应有 server_tool_event');
    assert(s.serverToolCalls === null && s.annotations === null, '不应有 server_tool_calls/annotations');
    assert(s.finish && s.finish.choice.finish_reason === 'stop', '缺少 finish_reason=stop');
    assert(s.contentChunks >= 2, `content 分片过少 chunks=${s.contentChunks}`);
    assert(s.content.includes('本地模拟模型的通用回答（本次没有检索到知识库资料）。'), '正文基础回复模板变化');
    return `reasoning=0 toolEvents=0 content=${s.contentChunks} finish=stop done=yes`;
  });

  await check('DeepSeek 流式（thinking enabled 但未声明 deepseek_web_search）有 reasoning、无工具事件/来源', async () => {
    const r = await request({
      method: 'POST',
      reqPath: '/v1/chat/completions',
      headers: { Authorization: `Bearer ${OPENAI_KEY}` },
      body: {
        model: 'deepseek-mock',
        stream: true,
        thinking: { type: 'enabled' },
        messages: [{ role: 'user', content: `${DEEPSEEK_QUESTION_MARKER} 只思考不联网` }]
      }
    });
    assert(r.status === 200, `status=${r.status}`);
    const parsed = parseOpenAiChunks(r);
    assert(parsed.done, '缺少 data: [DONE]');
    const s = collectOpenAiStream(parsed.chunks);
    assert(s.reasoningChunks >= 2, `reasoning_content 分片过少 chunks=${s.reasoningChunks}`);
    assert(s.contentChunks >= 2, `content 分片过少 chunks=${s.contentChunks}`);
    assert(s.content.includes('本地模拟模型的通用回答'), '正文缺少基础回复模板');
    for (const bad of ['server_tool_event', 'server_tool_calls', 'annotations', 'deepseek_web_search', 'example.com']) {
      assert(!r.text.includes(bad), `未声明搜索时响应出现 ${bad}`);
    }
    assert(s.toolEvents.length === 0, '未声明搜索时不应有 server_tool_event');
    assert(s.serverToolCalls === null && s.annotations === null, '未声明搜索时不应有 server_tool_calls/annotations');
    assert(s.finish && s.finish.choice.finish_reason === 'stop', '缺少 finish_reason=stop');
    return `reasoning=${s.reasoningChunks} content=${s.contentChunks} toolEvents=0 annotations=0`;
  });

  await check('DeepSeek 非流式（thinking enabled + deepseek_web_search）message 含 reasoning_content/server_tool_calls/annotations', async () => {
    const r = await request({
      method: 'POST',
      reqPath: '/v1/chat/completions',
      headers: { Authorization: `Bearer ${OPENAI_KEY}` },
      body: {
        model: 'deepseek-mock',
        stream: false,
        thinking: { type: 'enabled' },
        tools: [{ type: 'deepseek_web_search' }],
        messages: [{ role: 'user', content: `${DEEPSEEK_QUESTION_MARKER} 非流式联网回答` }]
      }
    });
    assert(r.status === 200, `status=${r.status}`);
    const json = r.json;
    assert(json && json.object === 'chat.completion', 'object 非 chat.completion');
    assert(json.model === 'deepseek-mock', 'model 未回显');
    const choice = json.choices && json.choices[0];
    assert(choice && choice.finish_reason === 'stop', 'finish_reason 非 stop');
    const message = choice.message;
    assert(message && message.role === 'assistant', 'message.role 非 assistant');
    assert(typeof message.reasoning_content === 'string' && message.reasoning_content.includes('联网来源'), 'message.reasoning_content 缺失或内容不符');
    assert(typeof message.content === 'string' && message.content.includes('本地模拟模型的通用回答'), 'message.content 缺少基础回复模板');
    assert(message.content.includes('联网来源：[1][2]'), 'message.content 缺少联网引用角标');
    assert(Array.isArray(message.server_tool_calls) && message.server_tool_calls.length === 1, 'message.server_tool_calls 应恰好一步');
    const step = message.server_tool_calls[0];
    assert(step.index === 0 && step.reasoning_content === message.reasoning_content, '步级 index/reasoning_content 不符');
    assert(Array.isArray(step.calls) && step.calls.length === 1, '步内 calls 应恰好一个');
    assertSearchCall(step.calls[0], 'message.server_tool_calls[0].calls[0]', true);
    assert(step.calls[0].status === 'completed', 'call.status 非 completed');
    assertCitations(message.annotations, message.content);
    return `reasoning=yes content=yes steps=1 sources=${step.calls[0].sources.length} annotations=${message.annotations.length}`;
  });

  await check('非 DeepSeek 模型 zhiyu-mock 未带 thinking/tools 时不返回 reasoning/工具/来源（旧行为不变）', async () => {
    const body = { model: 'zhiyu-mock', messages: [{ role: 'user', content: '普通问题' }] };
    const nonStream = await request({
      method: 'POST', reqPath: '/v1/chat/completions',
      headers: { Authorization: `Bearer ${OPENAI_KEY}` },
      body: Object.assign({}, body, { stream: false })
    });
    assert(nonStream.status === 200, `非流式 status=${nonStream.status}`);
    const message = nonStream.json.choices[0].message;
    for (const bad of ['reasoning_content', 'server_tool_calls', 'annotations']) {
      assert(!(bad in message), `zhiyu-mock 非流式 message 出现 ${bad}`);
    }
    assert(nonStream.json.choices[0].finish_reason === 'stop', 'zhiyu-mock 非流式 finish_reason 非 stop');
    assert(openAiText(nonStream.json).includes('这是来自本地模拟模型的通用回答（本次没有检索到知识库资料）。'), 'zhiyu-mock 非流式正文模板变化');
    const stream = await request({
      method: 'POST', reqPath: '/v1/chat/completions',
      headers: { Authorization: `Bearer ${OPENAI_KEY}` },
      body: Object.assign({}, body, { stream: true })
    });
    assert(stream.status === 200, `流式 status=${stream.status}`);
    assert(isSse(stream), 'zhiyu-mock 流式 Content-Type 不是 text/event-stream');
    for (const bad of ['reasoning_content', 'server_tool_event', 'server_tool_calls', 'annotations', 'deepseek_web_search', 'example.com']) {
      assert(!stream.text.includes(bad), `zhiyu-mock 流式出现 ${bad}`);
    }
    const parsed = parseOpenAiChunks(stream);
    assert(parsed.done, 'zhiyu-mock 流式缺少 data: [DONE]');
    const s = collectOpenAiStream(parsed.chunks);
    assert(s.reasoningChunks === 0 && s.toolEvents.length === 0, 'zhiyu-mock 流式出现 reasoning/server_tool_event');
    assert(s.content === openAiText(nonStream.json), 'zhiyu-mock 流式正文与非流式不一致');
    return `nonStreamKeys=role,content streamReasoning=0 streamTools=0 contentChars=${s.content.length}`;
  });

  await check('DeepSeek 模式触发条件：zhiyu-mock 带 thinking 或 tools 时启用，行为由请求驱动', async () => {
    const base = { model: 'zhiyu-mock', stream: false, messages: [{ role: 'user', content: `${DEEPSEEK_QUESTION_MARKER} 触发条件` }] };
    const thinkingOnly = await request({
      method: 'POST', reqPath: '/v1/chat/completions',
      headers: { Authorization: `Bearer ${OPENAI_KEY}` },
      body: Object.assign({}, base, { thinking: { type: 'enabled' } })
    });
    assert(thinkingOnly.status === 200, `thinkingOnly status=${thinkingOnly.status}`);
    const m1 = thinkingOnly.json.choices[0].message;
    assert(typeof m1.reasoning_content === 'string' && m1.reasoning_content.length > 0, '带 thinking 的 zhiyu-mock 未启用 reasoning_content');
    assert(!('server_tool_calls' in m1) && !('annotations' in m1), '未声明 tools 时不应返回联网字段');
    assert(!m1.content.includes('联网来源'), '未声明 tools 时正文不应出现联网来源');

    const toolsOnly = await request({
      method: 'POST', reqPath: '/v1/chat/completions',
      headers: { Authorization: `Bearer ${OPENAI_KEY}` },
      body: Object.assign({}, base, { tools: [{ type: 'deepseek_web_search' }] })
    });
    assert(toolsOnly.status === 200, `toolsOnly status=${toolsOnly.status}`);
    const m2 = toolsOnly.json.choices[0].message;
    assert(typeof m2.reasoning_content === 'string' && m2.reasoning_content.length > 0, '仅有 tools 时未按默认开启思考返回 reasoning_content');
    assert(Array.isArray(m2.server_tool_calls) && m2.server_tool_calls.length === 1, '带 tools 的 zhiyu-mock 未启用 server_tool_calls');
    assert(Array.isArray(m2.annotations) && m2.annotations.length >= 2, '带 tools 的 zhiyu-mock 未启用 annotations');
    assert(m2.content.includes('联网来源：[1][2]'), '带 tools 的 zhiyu-mock 正文缺少联网引用角标');
    assertSearchCall(m2.server_tool_calls[0].calls[0], 'toolsOnly call', true);

    const toolsDisabledThinking = await request({
      method: 'POST', reqPath: '/v1/chat/completions',
      headers: { Authorization: `Bearer ${OPENAI_KEY}` },
      body: Object.assign({}, base, { thinking: { type: 'disabled' }, tools: [{ type: 'deepseek_web_search' }] })
    });
    assert(toolsDisabledThinking.status === 200, `toolsDisabledThinking status=${toolsDisabledThinking.status}`);
    const m3 = toolsDisabledThinking.json.choices[0].message;
    assert(!('reasoning_content' in m3), 'thinking disabled 时不应返回 reasoning_content');
    assert(Array.isArray(m3.server_tool_calls) && m3.server_tool_calls.length === 1, 'thinking disabled + tools 时仍应返回 server_tool_calls');
    assert(!('reasoning_content' in m3.server_tool_calls[0]), 'thinking disabled 时步骤不应带 reasoning_content');
    return 'thinkingOnly=reasoning; toolsOnly=reasoning+search; disabled+tools=searchOnly';
  });

  // ---------------- Claude ----------------
  await check('Claude POST /v1/messages 非流式（测试连接）', async () => {
    const r = await request({
      method: 'POST',
      reqPath: '/v1/messages',
      headers: claudeHeaders(),
      body: {
        model: 'claude-mock',
        max_tokens: 64,
        system: '你是一个连接测试助手，只回复：连接成功',
        messages: [{ role: 'user', content: '请只回复：连接成功' }]
      }
    });
    assert(r.status === 200, `status=${r.status}`);
    assert(r.json && r.json.type === 'message' && r.json.role === 'assistant', '缺少 type=message/role=assistant');
    assert(r.json.model === 'claude-mock', 'model 未回显');
    assert(Array.isArray(r.json.content) && r.json.content[0] && r.json.content[0].type === 'text', 'content[0].type 非 text');
    assert(claudeText(r.json) === '连接成功', `reply=${JSON.stringify(claudeText(r.json).slice(0, 40))}`);
    assert(r.json.stop_reason === 'end_turn', 'stop_reason 非 end_turn');
    assert(r.json.usage && typeof r.json.usage.output_tokens === 'number', 'usage 缺失');
    return 'text=连接成功 stop_reason=end_turn';
  });

  await check('Claude 非流式（用户消息含“连接测试”）', async () => {
    const r = await request({
      method: 'POST',
      reqPath: '/v1/messages',
      headers: claudeHeaders(),
      body: {
        model: 'claude-mock',
        max_tokens: 64,
        messages: [{ role: 'user', content: '请做一次连接测试' }]
      }
    });
    assert(r.status === 200, `status=${r.status}`);
    assert(claudeText(r.json) === '连接成功', `reply=${JSON.stringify(claudeText(r.json).slice(0, 40))}`);
    return 'text=连接成功';
  });

  await check('Claude 非流式（参考来源 + 2 张 base64 图片）', async () => {
    const r = await request({
      method: 'POST',
      reqPath: '/v1/messages',
      headers: claudeHeaders(),
      body: {
        model: 'claude-mock',
        max_tokens: 256,
        system: REFS_SYSTEM,
        messages: [{
          role: 'user',
          content: [
            { type: 'text', text: `${QUESTION_MARKER} 请看这两张图片` },
            claudeImage(),
            claudeImage()
          ]
        }]
      }
    });
    assert(r.status === 200, `status=${r.status}`);
    const text = claudeText(r.json);
    assert(text.includes('本地模拟模型的联网回答'), '缺少“本地模拟模型的联网回答”');
    assert(text.includes('已收到 **2 张图片**，并读取了 **2 段** 参考资料'), '图片/参考来源计数不符');
    return 'text=联网回答；images=2；refs=2';
  });

  await check('Claude POST /v1/messages 流式 SSE（参考来源 + 1 张图片）', async () => {
    const r = await request({
      method: 'POST',
      reqPath: '/v1/messages',
      headers: claudeHeaders(),
      body: {
        model: 'claude-mock',
        max_tokens: 256,
        stream: true,
        system: REFS_SYSTEM,
        messages: [{
          role: 'user',
          content: [
            { type: 'text', text: '流式图片问题' },
            claudeImage()
          ]
        }]
      }
    });
    assert(r.status === 200, `status=${r.status}`);
    assert(isSse(r), 'Content-Type 不是 text/event-stream');
    const events = parseSse(r.text).filter((e) => e.data);
    const parsed = events.map((e) => {
      let json = null;
      try { json = JSON.parse(e.data); } catch { json = null; }
      return { event: e.event, json };
    });
    assert(parsed.length > 0 && parsed.every((p) => p.json && typeof p.json.type === 'string'), 'SSE data 不是合法 JSON 事件');
    const names = parsed.map((p) => p.event || p.json.type);
    for (const need of ['message_start', 'content_block_start', 'content_block_delta', 'content_block_stop', 'message_delta', 'message_stop']) {
      assert(names.includes(need), `缺少 ${need} 事件`);
    }
    let text = '';
    let deltas = 0;
    for (const p of parsed) {
      if (p.json.type !== 'content_block_delta') continue;
      const delta = p.json.delta;
      if (delta && delta.type === 'text_delta' && typeof delta.text === 'string') {
        text += delta.text;
        deltas++;
      }
    }
    assert(deltas >= 2, `content_block_delta 过少 deltas=${deltas}`);
    assert(text.includes('本地模拟模型的联网回答'), '缺少“本地模拟模型的联网回答”');
    assert(text.includes('已收到 **1 张图片**，并读取了 **2 段** 参考资料'), '图片/参考来源计数不符');
    return `deltas=${deltas} events=${names.length} images=1 refs=2`;
  });

  await check('Claude GET /v1/models（x-api-key + anthropic-version）返回 data[].id', async () => {
    const r = await request({ reqPath: '/v1/models', headers: claudeHeaders() });
    assert(r.status === 200, `status=${r.status}`);
    const data = r.json && Array.isArray(r.json.data) ? r.json.data : [];
    const ids = data.map((m) => m && m.id);
    assert(ids.includes('claude-mock'), '缺少 claude-mock');
    assert(ids.includes('zhiyu-mock'), '缺少 zhiyu-mock');
    return `models=${ids.join(',')}`;
  });

  await check('Claude 空/缺少 x-api-key 返回 401 JSON error.message', async () => {
    const missing = await request({
      method: 'POST',
      reqPath: '/v1/messages',
      headers: { 'anthropic-version': ANTHROPIC_VERSION },
      body: { model: 'claude-mock', max_tokens: 16, messages: [{ role: 'user', content: 'hi' }] }
    });
    const empty = await request({
      method: 'POST',
      reqPath: '/v1/messages',
      headers: { 'x-api-key': '   ', 'anthropic-version': ANTHROPIC_VERSION },
      body: { model: 'claude-mock', max_tokens: 16, messages: [{ role: 'user', content: 'hi' }] }
    });
    assert(missing.status === 401, `missing status=${missing.status}`);
    assert(empty.status === 401, `empty status=${empty.status}`);
    assert(hasErrorMessage(missing.json) && hasErrorMessage(empty.json), '错误响应缺少 error.message');
    return 'missing=401 empty=401 error.message=present';
  });

  await check('Claude 缺少 anthropic-version 返回 400 JSON error.message', async () => {
    const r = await request({
      method: 'POST',
      reqPath: '/v1/messages',
      headers: { 'x-api-key': CLAUDE_KEY },
      body: { model: 'claude-mock', max_tokens: 16, messages: [{ role: 'user', content: 'hi' }] }
    });
    assert(r.status === 400, `status=${r.status}`);
    assert(hasErrorMessage(r.json), '错误响应缺少 error.message');
    return 'status=400 error.message=present';
  });

  // ---------------- Gemini ----------------
  await check('Gemini GET /v1beta/models?key=... 返回 models[].name 与 supportedGenerationMethods', async () => {
    const r = await request({ reqPath: `/v1beta/models?key=${encodeURIComponent(GEMINI_KEY)}` });
    assert(r.status === 200, `status=${r.status}`);
    const models = r.json && Array.isArray(r.json.models) ? r.json.models : [];
    assert(models.length >= 1, '缺少 models 数组');
    const names = models.map((m) => m && m.name);
    assert(names.includes('models/gemini-mock'), '缺少 models/gemini-mock');
    assert(names.every((n) => typeof n === 'string' && n.startsWith('models/')), '存在不带 models/ 前缀的 name');
    const main = models.find((m) => m && m.name === 'models/gemini-mock');
    const methods = main && Array.isArray(main.supportedGenerationMethods) ? main.supportedGenerationMethods : [];
    assert(methods.includes('generateContent'), '缺少 generateContent');
    assert(methods.includes('streamGenerateContent'), '缺少 streamGenerateContent');
    return `models=${names.join(',')}`;
  });

  await check('Gemini :generateContent 非流式（测试连接）', async () => {
    const r = await request({
      method: 'POST',
      reqPath: `/v1beta/models/gemini-mock:generateContent?key=${encodeURIComponent(GEMINI_KEY)}`,
      body: {
        system_instruction: { parts: [{ text: '你是一个连接测试助手，只回复：连接成功' }] },
        contents: [{ role: 'user', parts: [{ text: '请只回复：连接成功' }] }]
      }
    });
    assert(r.status === 200, `status=${r.status}`);
    const candidate = r.json && r.json.candidates && r.json.candidates[0];
    assert(candidate && candidate.content && candidate.content.role === 'model', 'candidates[0].content.role 非 model');
    assert(geminiText(r.json) === '连接成功', `reply=${JSON.stringify(geminiText(r.json).slice(0, 40))}`);
    assert(candidate.finishReason === 'STOP', 'finishReason 非 STOP');
    assert(candidate.content.parts[0].type === undefined || candidate.content.parts[0].type === 'text', 'parts[0] 非文本分块');
    return 'text=连接成功 finishReason=STOP';
  });

  await check('Gemini :generateContent 非流式（用户消息含“连接测试”）', async () => {
    const r = await request({
      method: 'POST',
      reqPath: `/v1beta/models/gemini-mock:generateContent?key=${encodeURIComponent(GEMINI_KEY)}`,
      body: { contents: [{ role: 'user', parts: [{ text: '请做一次连接测试' }] }] }
    });
    assert(r.status === 200, `status=${r.status}`);
    assert(geminiText(r.json) === '连接成功', `reply=${JSON.stringify(geminiText(r.json).slice(0, 40))}`);
    return 'text=连接成功';
  });

  await check('Gemini :generateContent 非流式（参考来源 + 2 张 inline_data 图片）', async () => {
    const r = await request({
      method: 'POST',
      reqPath: `/v1beta/models/gemini-mock:generateContent?key=${encodeURIComponent(GEMINI_KEY)}`,
      body: {
        system_instruction: { parts: [{ text: REFS_SYSTEM }] },
        contents: [{
          role: 'user',
          parts: [
            { text: `${QUESTION_MARKER} 请看这两张图片` },
            geminiImage(),
            geminiImage()
          ]
        }]
      }
    });
    assert(r.status === 200, `status=${r.status}`);
    const text = geminiText(r.json);
    assert(text.includes('本地模拟模型的联网回答'), '缺少“本地模拟模型的联网回答”');
    assert(text.includes('已收到 **2 张图片**，并读取了 **2 段** 参考资料'), '图片/参考来源计数不符');
    return 'text=联网回答；images=2；refs=2';
  });

  await check('Gemini :streamGenerateContent?alt=sse 流式（参考来源 + 1 张图片）', async () => {
    const r = await request({
      method: 'POST',
      reqPath: `/v1beta/models/gemini-mock:streamGenerateContent?alt=sse&key=${encodeURIComponent(GEMINI_KEY)}`,
      body: {
        system_instruction: { parts: [{ text: REFS_SYSTEM }] },
        contents: [{
          role: 'user',
          parts: [
            { text: '流式图片问题' },
            geminiImage()
          ]
        }]
      }
    });
    assert(r.status === 200, `status=${r.status}`);
    assert(isSse(r), 'Content-Type 不是 text/event-stream');
    const events = parseSse(r.text).filter((e) => e.data && e.data !== '[DONE]');
    let text = '';
    let chunks = 0;
    let finishReason = '';
    for (const event of events) {
      const json = JSON.parse(event.data);
      const candidate = json && json.candidates && json.candidates[0];
      assert(candidate && candidate.content && Array.isArray(candidate.content.parts), 'SSE 事件缺少 candidates[0].content.parts');
      for (const part of candidate.content.parts) {
        if (part && typeof part.text === 'string' && part.text.length > 0) {
          text += part.text;
          chunks++;
        }
      }
      if (candidate.finishReason) finishReason = candidate.finishReason;
    }
    assert(chunks >= 2, `SSE 文本分片过少 chunks=${chunks}`);
    assert(finishReason === 'STOP', `最后 finishReason=${finishReason || '(none)'}`);
    assert(text.includes('本地模拟模型的联网回答'), '缺少“本地模拟模型的联网回答”');
    assert(text.includes('已收到 **1 张图片**，并读取了 **2 段** 参考资料'), '图片/参考来源计数不符');
    return `chunks=${chunks} finishReason=STOP images=1 refs=2`;
  });

  await check('Gemini 缺少/空 key 返回 401 JSON error.message', async () => {
    const models = await request({ reqPath: '/v1beta/models' });
    const emptyModels = await request({ reqPath: '/v1beta/models?key=' });
    const generate = await request({
      method: 'POST',
      reqPath: '/v1beta/models/gemini-mock:generateContent?key=',
      body: { contents: [{ role: 'user', parts: [{ text: 'hi' }] }] }
    });
    assert(models.status === 401, `models status=${models.status}`);
    assert(emptyModels.status === 401, `empty models status=${emptyModels.status}`);
    assert(generate.status === 401, `generate status=${generate.status}`);
    assert(hasErrorMessage(models.json) && hasErrorMessage(emptyModels.json) && hasErrorMessage(generate.json), '错误响应缺少 error.message');
    return 'models=401 empty_models=401 generate=401 error.message=present';
  });

  await check('Gemini 兼容 Base URL 以 /v1 结尾（GET /v1/models?key= 与 POST /v1/models/{model}:generateContent）', async () => {
    const models = await request({ reqPath: `/v1/models?key=${encodeURIComponent(GEMINI_KEY)}` });
    assert(models.status === 200, `models status=${models.status}`);
    const names = (models.json && Array.isArray(models.json.models) ? models.json.models : []).map((m) => m && m.name);
    assert(names.includes('models/gemini-mock'), 'models 缺少 models/gemini-mock');
    const gen = await request({
      method: 'POST',
      reqPath: `/v1/models/gemini-mock:generateContent?key=${encodeURIComponent(GEMINI_KEY)}`,
      body: {
        system_instruction: { parts: [{ text: '你是一个连接测试助手，只回复：连接成功' }] },
        contents: [{ role: 'user', parts: [{ text: '请只回复：连接成功' }] }]
      }
    });
    assert(gen.status === 200, `generate status=${gen.status}`);
    assert(geminiText(gen.json) === '连接成功', `reply=${JSON.stringify(geminiText(gen.json).slice(0, 40))}`);
    return 'models=200 generate=200 text=连接成功';
  });

  // ---------------- 日志隐私 ----------------
  await check('日志仅含非敏感字段（protocol/stream/images/status 等），无 Key/鉴权头/请求体', async () => {
    let logText = '';
    try { logText = fs.readFileSync(SERVER_LOG, 'utf8'); } catch { logText = ''; }
    assert(logText.length > 0, 'mock 日志为空');
    for (const secret of [OPENAI_KEY, CLAUDE_KEY, GEMINI_KEY, IMAGE_DATA, QUESTION_MARKER, DEEPSEEK_QUESTION_MARKER]) {
      assert(!logText.includes(secret), '日志出现 Key/图片/请求体敏感值');
    }
    for (const bad of ['Bearer', 'bearer', 'Authorization', 'authorization', 'x-api-key', 'X-Api-Key', 'data:image', 'alt=sse', 'key=', 'X-Goog']) {
      assert(!logText.includes(bad), `日志出现敏感标记 ${bad}`);
    }
    for (const leaked of ['我先检查本地资料', 'example.com', '联网来源', '知屿 Mock 联网搜索', 'deepseek_web_search', 'deepseek_read_url', 'thinking":{"type"', 'server_tool_']) {
      assert(!logText.includes(leaked), `日志出现 DeepSeek 响应/请求内容 ${leaked}`);
    }
    for (const marker of ['protocol=openai', 'protocol=claude', 'protocol=gemini']) {
      assert(logText.includes(marker), `日志缺少 ${marker}`);
    }
    assert(logText.includes('mode=deepseek'), '日志缺少 DeepSeek 模式标记');
    for (const flag of ['thinking=1 websearch=1', 'thinking=1 websearch=0', 'thinking=0 websearch=1', 'thinking=0 websearch=0']) {
      assert(logText.includes(flag), `日志缺少 DeepSeek 布尔标记 ${flag}`);
    }
    const lines = logText.split(/\r?\n/)
      .map((l) => l.replace(/^\[[^\]]+\]\s*/, ''))
      .filter((l) => /^\d{3} protocol=/.test(l));
    assert(lines.length >= 18, `日志请求行过少 lines=${lines.length}`);
    for (const line of lines) {
      assert(/\bmodel=\S+/.test(line), '日志行缺少 model');
      assert(/\bstream=(true|false)\b/.test(line), '日志行缺少 stream');
      assert(/\bimages=\d+\b/.test(line), '日志行缺少 images');
      assert(/\btest=(true|false)\b/.test(line), '日志行缺少 test');
    }
    return `protocol_markers=3 request_lines=${lines.length} deepseek_flags=4 secrets=0`;
  });
}

async function main() {
  PORT = await resolvePort();
  child = startMock(PORT);
  await waitReady();
  console.log(`# 临时 mock 已就绪：127.0.0.1:${PORT}（未触碰 8787，日志=${path.relative(ROOT, SERVER_LOG)}）`);
  await runChecks();
}

main()
  .catch((err) => {
    failures++;
    console.log(`FAIL  探测运行（启动/收尾）  ${safeError(err)}`);
  })
  .then(async () => {
    await stopMock();
    console.log(`# 共 ${passes} 项 PASS，${failures} 项 FAIL`);
    if (failures === 0 && passes > 0) {
      console.log('MOCK_PROTOCOLS_PROBE_OK');
      process.exitCode = 0;
    } else {
      console.log(`MOCK_PROTOCOLS_PROBE_FAILED failures=${failures}`);
      process.exitCode = 1;
    }
  });
