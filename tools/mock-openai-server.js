// 仅用于本地验收：模拟 OpenAI 兼容 / Claude / Gemini 三种协议的服务（流式 SSE + 非流式）。
// 启动：node tools/mock-openai-server.js
// 环境变量：PORT（默认 8787）、MOCK_LOG（默认 build-logs/mock-ai.log）。
//          MOCK_TRACE_MARKER（可选，非空时启用）：仅在每条请求完成日志末尾追加 marker=1/0，
//          表示该标记是否出现在请求 JSON 文本中；不记录标记值、请求正文或任何 Key。
// DeepSeek 模拟：OpenAI Chat Completions 请求 model 以 deepseek 开头、带 thinking 字段，
//          或 tools 中声明 deepseek_web_search 时启用；其它请求保持原 OpenAI 行为。
//          响应包含 reasoning_content、server_tool_event、server_tool_calls、annotations，
//          完全由本地固定数据生成，不访问外部网络。
// 隐私：日志只记录 protocol/model/stream/refs/test/images/status 等非敏感字段；
// 绝不记录请求体、API Key、Authorization、x-api-key 或带 key 的完整 URL。
'use strict';
const http = require('http');
const fs = require('fs');
const path = require('path');

const DEFAULT_PORT = 8787;
const DEFAULT_LOG = path.join(__dirname, '..', 'build-logs', 'mock-ai.log');
const LOG = process.env.MOCK_LOG || DEFAULT_LOG;
const MAX_BODY_BYTES = 64 * 1024 * 1024;
const TRACE_MARKER = typeof process.env.MOCK_TRACE_MARKER === 'string' ? process.env.MOCK_TRACE_MARKER : '';

function resolvePort(raw) {
  if (raw === undefined || raw === '') return DEFAULT_PORT;
  if (!/^\d+$/.test(raw)) return null;
  const n = Number(raw);
  return Number.isInteger(n) && n >= 1 && n <= 65535 ? n : null;
}

const PORT = resolvePort(process.env.PORT);
if (PORT === null) {
  console.error('[mock-ai] PORT 必须是 1-65535 的整数');
  process.exit(1);
}

// 同一 GET /v1/models 同时服务 OpenAI 与 Claude 的模型列表（data[].id）。
const MODELS = [
  { id: 'zhiyu-mock', object: 'model', created: 1700000000, owned_by: 'zhiyu-mock' },
  { id: 'vision-mock', object: 'model', created: 1700000000, owned_by: 'zhiyu-mock' },
  { id: 'study-model-x', object: 'model', created: 1700000000, owned_by: 'zhiyu-mock' },
  { id: 'deepseek-mock', object: 'model', created: 1700000000, owned_by: 'deepseek-mock' },
  { id: 'claude-mock', object: 'model', created: 1700000000, owned_by: 'anthropic-mock' },
  { id: 'gemini-mock', object: 'model', created: 1700000000, owned_by: 'google-mock' }
];

const GEMINI_MODELS = [
  {
    name: 'models/gemini-mock',
    version: '001',
    displayName: 'Gemini Mock',
    description: 'Local mock Gemini model for ZhiYu verification.',
    inputTokenLimit: 128000,
    outputTokenLimit: 8192,
    supportedGenerationMethods: ['generateContent', 'streamGenerateContent'],
    temperature: 1,
    topP: 0.95,
    topK: 64
  },
  {
    name: 'models/gemini-vision-mock',
    version: '001',
    displayName: 'Gemini Vision Mock',
    description: 'Local mock Gemini vision model for ZhiYu verification.',
    inputTokenLimit: 128000,
    outputTokenLimit: 8192,
    supportedGenerationMethods: ['generateContent', 'streamGenerateContent'],
    temperature: 1,
    topP: 0.95,
    topK: 64
  }
];

function log(line) {
  try { fs.appendFileSync(LOG, `[${new Date().toISOString()}] ${line}\n`); } catch { /* ignore */ }
}

function sanitizeLogValue(value, maxLen = 80) {
  if (typeof value !== 'string') return 'unknown';
  const cleaned = value.replace(/[^A-Za-z0-9._:\/-]/g, '_').slice(0, maxLen);
  return cleaned.length > 0 ? cleaned : 'unknown';
}

// 统一日志行：<status> protocol=... model=... stream=... refs=... test=... images=...[ reason=...][ marker=1|0]
function logRequest(status, protocol, info) {
  const f = info || {};
  const parts = [
    `${status}`,
    `protocol=${protocol}`,
    `model=${sanitizeLogValue(f.model)}`,
    `stream=${f.stream === true}`,
    `refs=${Number.isFinite(f.refs) ? f.refs : 0}`,
    `test=${f.test === true}`,
    `images=${Number.isFinite(f.images) ? f.images : 0}`
  ];
  if (f.reason) parts.push(`reason=${sanitizeLogValue(f.reason, 48)}`);
  // 仅 DeepSeek 模拟请求追加模式开关的布尔结果；不写入思考内容、预设内容或搜索词。
  if (f.deepseek === true) {
    parts.push('mode=deepseek');
    parts.push(`thinking=${f.thinking === true ? 1 : 0}`);
    parts.push(`websearch=${f.websearch === true ? 1 : 0}`);
  }
  // 仅在显式启用时追加布尔结果；不写入标记本身、请求正文或任何密钥。
  if (TRACE_MARKER !== '') parts.push(`marker=${f.marker === true ? 1 : 0}`);
  log(parts.join(' '));
}

function logRouteError(status, reason) {
  log(`${status} status=${status} route=${sanitizeLogValue(reason, 48)}`);
}

function sendJson(res, status, obj, extraHeaders) {
  if (res.writableEnded || res.destroyed) return;
  const body = JSON.stringify(obj);
  try {
    res.writeHead(status, Object.assign({
      'Content-Type': 'application/json; charset=utf-8',
      'Content-Length': Buffer.byteLength(body)
    }, extraHeaders || {}));
    res.end(body);
  } catch { /* ignore */ }
}

function sendOpenAiError(res, status, message, type) {
  sendJson(res, status, {
    error: {
      message,
      type: type || (status === 401 ? 'authentication_error' : status >= 500 ? 'api_error' : 'invalid_request_error')
    }
  });
}

function claudeErrorType(status) {
  if (status === 401) return 'authentication_error';
  if (status === 403) return 'permission_error';
  if (status === 404) return 'not_found_error';
  if (status === 413) return 'request_too_large';
  if (status === 429) return 'rate_limit_error';
  if (status >= 500) return 'api_error';
  return 'invalid_request_error';
}

function sendClaudeError(res, status, message, type) {
  sendJson(res, status, {
    type: 'error',
    error: { type: type || claudeErrorType(status), message }
  });
}

function geminiStatusText(status) {
  if (status === 400 || status === 413) return 'INVALID_ARGUMENT';
  if (status === 401) return 'UNAUTHENTICATED';
  if (status === 403) return 'PERMISSION_DENIED';
  if (status === 404) return 'NOT_FOUND';
  if (status === 405) return 'FAILED_PRECONDITION';
  if (status === 429) return 'RESOURCE_EXHAUSTED';
  if (status >= 500) return 'INTERNAL';
  return 'UNKNOWN';
}

function sendGeminiError(res, status, message, statusText) {
  sendJson(res, status, {
    error: { code: status, message, status: statusText || geminiStatusText(status) }
  });
}

function sendRouteError(res, status, pathname, message) {
  if (pathname.startsWith('/v1beta')) sendGeminiError(res, status, message);
  else sendOpenAiError(res, status, message);
}

function nonEmptyString(value) {
  return typeof value === 'string' && value.trim().length > 0;
}

function bearerToken(req) {
  const raw = String(req.headers.authorization || '').trim();
  const m = /^Bearer\s+(.+)$/i.exec(raw);
  return m && nonEmptyString(m[1]) ? m[1].trim() : '';
}

function headerValue(req, name) {
  const v = req.headers[name];
  if (Array.isArray(v)) return v.join(', ');
  return typeof v === 'string' ? v : '';
}

// 读取并解析 JSON 请求体；失败时通过 onError(status, message) 返回，不记录正文。
function readJsonBody(req, onError, onJson) {
  const chunks = [];
  let size = 0;
  let failed = false;
  req.on('data', (chunk) => {
    if (failed) return;
    size += chunk.length;
    if (size > MAX_BODY_BYTES) {
      failed = true;
      chunks.length = 0;
      onError(413, 'Request body is too large.');
      return;
    }
    chunks.push(chunk);
  });
  req.on('end', () => {
    if (failed) return;
    let parsed;
    let rawText;
    try {
      rawText = Buffer.concat(chunks).toString('utf8');
      parsed = JSON.parse(rawText);
    } catch {
      onError(400, 'Request body is not valid JSON.');
      return;
    }
    if (!parsed || typeof parsed !== 'object' || Array.isArray(parsed)) {
      onError(400, 'Request body must be a JSON object.');
      return;
    }
    onJson(parsed, rawText);
  });
  req.on('error', () => { failed = true; });
}

function contentToText(content) {
  if (typeof content === 'string') return content;
  if (Array.isArray(content)) {
    const parts = [];
    for (const item of content) {
      if (typeof item === 'string') parts.push(item);
      else if (item && typeof item === 'object' && typeof item.text === 'string') parts.push(item.text);
    }
    return parts.join('\n');
  }
  if (content && typeof content === 'object' && typeof content.text === 'string') return content.text;
  return '';
}

function geminiInstructionToText(instruction) {
  if (!instruction) return '';
  if (typeof instruction === 'string') return instruction;
  if (Array.isArray(instruction)) return instruction.map(geminiInstructionToText).filter(Boolean).join('\n');
  if (typeof instruction === 'object') {
    if (Array.isArray(instruction.parts)) {
      return instruction.parts
        .map((p) => (p && typeof p.text === 'string' ? p.text : ''))
        .filter(Boolean)
        .join('\n');
    }
    if (typeof instruction.text === 'string') return instruction.text;
  }
  return '';
}

// OpenAI 兼容：system 取 system 消息文本；图片只统计最后一条 user 消息的 image_url 分块。
function openAiInfo(body) {
  const messages = Array.isArray(body.messages)
    ? body.messages.filter((m) => m && typeof m === 'object')
    : [];
  const system = messages.filter((m) => m.role === 'system').map((m) => contentToText(m.content)).join('\n');
  const lastUser = [...messages].reverse().find((m) => m.role === 'user');
  const raw = lastUser ? lastUser.content : '';
  let question = '';
  let images = 0;
  if (typeof raw === 'string') {
    question = raw;
  } else if (Array.isArray(raw)) {
    question = raw
      .filter((p) => p && p.type === 'text')
      .map((p) => (typeof p.text === 'string' ? p.text : ''))
      .join(' ');
    images = raw.filter((p) => p && p.type === 'image_url').length;
  } else {
    question = contentToText(raw);
  }
  return { system, question, images };
}

// Claude：system 独立字段；图片只统计最后一条 user 消息 content 数组中的 image（base64）分块。
function claudeInfo(body) {
  const system = contentToText(body.system);
  const messages = Array.isArray(body.messages)
    ? body.messages.filter((m) => m && typeof m === 'object')
    : [];
  const lastUser = [...messages].reverse().find((m) => m.role === 'user');
  const raw = lastUser ? lastUser.content : '';
  let question = '';
  let images = 0;
  if (typeof raw === 'string') {
    question = raw;
  } else if (Array.isArray(raw)) {
    const texts = [];
    for (const block of raw) {
      if (!block || typeof block !== 'object') continue;
      if (block.type === 'text' && typeof block.text === 'string') texts.push(block.text);
      else if (block.type === 'image') images++;
    }
    question = texts.join(' ');
  } else {
    question = contentToText(raw);
  }
  return { system, question, images };
}

// Gemini：system_instruction（兼容 systemInstruction）；图片只统计最后一条 user content 的 inline_data 分块。
function geminiInfo(body) {
  const system = geminiInstructionToText(body.system_instruction !== undefined ? body.system_instruction : body.systemInstruction);
  const contents = Array.isArray(body.contents)
    ? body.contents.filter((c) => c && typeof c === 'object')
    : [];
  const lastUser = [...contents].reverse().find((c) => c.role === 'user' || !c.role);
  let question = '';
  let images = 0;
  const parts = lastUser && Array.isArray(lastUser.parts) ? lastUser.parts : [];
  const texts = [];
  for (const part of parts) {
    if (!part || typeof part !== 'object') continue;
    if (typeof part.text === 'string') texts.push(part.text);
    if (part.inline_data && typeof part.inline_data === 'object') images++;
    else if (part.inlineData && typeof part.inlineData === 'object') images++;
  }
  question = texts.join(' ');
  return { system, question, images };
}

function countRefs(systemText) {
  return (String(systemText || '').match(/^\[\d+\] 来源：/gm) || []).length;
}

function isConnectionTest(systemText, userText) {
  return String(systemText || '').includes('连接测试') || String(userText || '').includes('连接测试');
}

// 三种协议共用的回复文本（保持 v1.1 的 OpenAI 回复文案不变）。
function buildReply({ isTest, refs, images, question }) {
  if (isTest) return '连接成功';
  if (refs > 0) {
    return `这是来自本地模拟模型的联网回答。${images > 0 ? `\n\n已收到 **${images} 张图片**，并读取了 **${refs} 段** 参考资料。` : ''}\n\n针对你的问题「${question.slice(0, 32)}」，我整理出以下要点：\n\n- 先明确问题真正要解决什么，再把新知识与已有经验连接起来。[1]\n- 学习后合上资料主动回忆，比反复重读更能发现漏洞。\n- 把复习分散到逐渐拉长的时间间隔里，效果通常更持久。\n\n> 模拟模型提示：这是一条用于验证流式输出、多模型切换与来源引用的测试回复，不代表真实 AI 的回答质量。`;
  }
  return `这是来自本地模拟模型的通用回答（本次没有检索到知识库资料）。${images > 0 ? `\n\n已收到 **${images} 张图片**。` : ''}\n\n你问的是：「${question.slice(0, 48)}」。\n\n我可以进行开放式回答；若希望答案基于你的笔记，请在对话设置中勾选相应知识库后重新提问。`;
}

// ---------- DeepSeek 模拟（Chat Completions 扩展字段：思考 + 联网工具） ----------
// 固定来源与查询词：只用于验证协议结构，不访问网络，也不反映用户真实提问。
const DEEPSEEK_CALL_ID = 'srvtoolu_mock_00_search';
const DEEPSEEK_REASONING_TEXT = '我先检查本地资料与可用的联网来源，再结合知识库内容作答。';
const DEEPSEEK_SEARCH_QUERY = '知屿 Mock 联网搜索';
const DEEPSEEK_SOURCES = [
  {
    type: 'url',
    url: 'https://example.com/zhiyu-search',
    title: '知屿测试联网来源',
    snippet: '知屿 Mock 联网搜索的固定来源，用于验证流式工具事件、来源信息与引用标注。',
    site_name: 'Example'
  },
  {
    type: 'url',
    url: 'https://example.com/zhiyu-search-2',
    title: '知屿测试联网来源 2',
    snippet: '知屿 Mock 联网搜索的第二条固定来源，用于验证多来源与多条引用标注。',
    site_name: 'Example'
  }
];

function deepSeekWebSearchDeclared(body) {
  return Array.isArray(body.tools)
    && body.tools.some((t) => t && typeof t === 'object' && t.type === 'deepseek_web_search');
}

// 仅在明确请求 DeepSeek 能力时启用模拟；普通 zhiyu-mock 请求保持旧行为。
function isDeepSeekRequest(body) {
  return /^deepseek/i.test(String(body.model || '').trim())
    || (body.thinking !== undefined && body.thinking !== null)
    || deepSeekWebSearchDeclared(body);
}

// 思考默认开启（DeepSeek 官方省略 thinking 时默认开启思考）；仅 thinking.type=disabled
// （或未提供 thinking 且 reasoning_effort=none）时关闭。联网工具只看是否声明，与思考开关无关。
function deepSeekFlags(body) {
  const thinking = body.thinking;
  const explicitDisabled = !!(thinking && typeof thinking === 'object' && thinking.type === 'disabled');
  const effortOff = (thinking === undefined || thinking === null)
    && typeof body.reasoning_effort === 'string'
    && body.reasoning_effort.trim().toLowerCase() === 'none';
  return {
    reasoning: !(explicitDisabled || effortOff),
    webSearch: deepSeekWebSearchDeclared(body)
  };
}

function deepSeekSources() {
  return DEEPSEEK_SOURCES.map((s) => Object.assign({}, s));
}

// 调用完成态：与官方 server_tool_calls 中每步 calls[] 的元素一致。
function buildDeepSeekCompletedCall() {
  return {
    index: 0,
    id: DEEPSEEK_CALL_ID,
    type: 'deepseek_web_search',
    kind: 'search',
    action: { type: 'search', queries: [DEEPSEEK_SEARCH_QUERY] },
    status: 'completed',
    sources: deepSeekSources()
  };
}

// 引用标注：指向正文末尾“联网来源：[1][2]”角标所在区间（正文均为 BMP 字符，UTF-16 下标与码点一致）。
function buildDeepSeekAnnotation(reply, source, number) {
  const marker = `[${number}]`;
  let start = reply.lastIndexOf(marker);
  if (start < 0) start = reply.indexOf(marker);
  if (start < 0) start = 0;
  return {
    type: 'url_citation',
    url_citation: {
      url: source.url,
      title: source.title,
      start_index: start,
      end_index: start + marker.length
    }
  };
}

// DeepSeek 模式正文：基础文案不变；声明联网工具时在末尾追加可被 annotations 定位的来源角标。
function buildDeepSeekAnswer(baseReply, flags) {
  if (!flags.webSearch) return baseReply;
  return `${baseReply}\n\n联网来源：${deepSeekSources().map((_, i) => `[${i + 1}]`).join('')}`;
}

// 汇总步级/调用级结构（流式最后一个 chunk 与非流式 message 共用）；未声明联网工具时返回 null。
function buildDeepSeekExtras(reply, flags) {
  if (!flags.webSearch) return null;
  const sources = deepSeekSources();
  const call = buildDeepSeekCompletedCall();
  const annotations = sources.map((source, i) => buildDeepSeekAnnotation(reply, source, i + 1));
  const step = { index: 0 };
  if (flags.reasoning) step.reasoning_content = DEEPSEEK_REASONING_TEXT;
  step.calls = [call];
  return { step, call, annotations };
}

function writeOpenAiStream(res, model, reply) {
  res.writeHead(200, {
    'Content-Type': 'text/event-stream; charset=utf-8',
    'Cache-Control': 'no-cache',
    'Connection': 'keep-alive'
  });
  const chunkSize = 10;
  let i = 0;
  let closed = false;
  let timer = null;
  const stop = () => {
    closed = true;
    if (timer) clearInterval(timer);
    timer = null;
  };
  // 注意：req 的 close 在请求体读完后就会触发；必须监听 res 才能知道客户端是否断开。
  res.on('close', stop);
  res.on('error', stop);
  timer = setInterval(() => {
    if (closed || res.writableEnded || res.destroyed) { stop(); return; }
    if (i >= reply.length) {
      stop();
      try {
        res.write('data: [DONE]\n\n');
        res.end();
      } catch { /* ignore */ }
      return;
    }
    const piece = reply.slice(i, i + chunkSize);
    i += chunkSize;
    const payload = {
      id: 'chatcmpl-mock',
      object: 'chat.completion.chunk',
      created: Math.floor(Date.now() / 1000),
      model,
      choices: [{ index: 0, delta: { content: piece }, finish_reason: null }]
    };
    try {
      res.write(`data: ${JSON.stringify(payload)}\n\n`);
    } catch {
      stop();
    }
  }, 35);
}

// DeepSeek 模式流式：reasoning_content 分片 →（如声明联网工具）choice.server_tool_event
// call_started/call_completed → content 分片 → 带 finish_reason=stop 的最终 chunk（delta 内附
// server_tool_calls/annotations）→ data: [DONE]。所有分片放入队列，保证严格顺序。
function writeOpenAiDeepSeekStream(res, model, reply, flags) {
  res.writeHead(200, {
    'Content-Type': 'text/event-stream; charset=utf-8',
    'Cache-Control': 'no-cache',
    'Connection': 'keep-alive'
  });
  const base = {
    id: 'chatcmpl-mock',
    object: 'chat.completion.chunk',
    created: Math.floor(Date.now() / 1000),
    model
  };
  const extras = buildDeepSeekExtras(reply, flags);
  const queue = [];
  const pushDelta = (delta, choiceExtra) => {
    const choice = Object.assign({ index: 0, delta, finish_reason: null }, choiceExtra || {});
    queue.push(Object.assign({}, base, { choices: [choice] }));
  };

  if (flags.reasoning) {
    for (let i = 0; i < DEEPSEEK_REASONING_TEXT.length; i += 8) {
      pushDelta({ reasoning_content: DEEPSEEK_REASONING_TEXT.slice(i, i + 8) });
    }
  }
  if (extras) {
    // 开始事件只带完整 action 与进行中状态，不提前暴露来源；完成事件带 sources。
    const startedCall = Object.assign({}, extras.call, { status: 'in_progress' });
    delete startedCall.sources;
    pushDelta({}, { server_tool_event: { type: 'call_started', step: 0, call: startedCall } });
    pushDelta({}, { server_tool_event: { type: 'call_completed', step: 0, call: Object.assign({}, extras.call) } });
  }
  for (let i = 0; i < reply.length; i += 12) {
    pushDelta({ content: reply.slice(i, i + 12) });
  }
  const finalDelta = {};
  if (extras) {
    finalDelta.server_tool_calls = [extras.step];
    finalDelta.annotations = extras.annotations;
  }
  queue.push(Object.assign({}, base, {
    choices: [{ index: 0, delta: finalDelta, finish_reason: 'stop' }]
  }));

  let timer = null;
  let closed = false;
  const stop = () => {
    closed = true;
    if (timer) clearInterval(timer);
    timer = null;
  };
  // 注意：req 的 close 在请求体读完后就会触发；必须监听 res 才能知道客户端是否断开。
  res.on('close', stop);
  res.on('error', stop);
  timer = setInterval(() => {
    if (closed || res.writableEnded || res.destroyed) { stop(); return; }
    if (queue.length === 0) {
      stop();
      try {
        res.write('data: [DONE]\n\n');
        res.end();
      } catch { /* ignore */ }
      return;
    }
    const payload = queue.shift();
    try {
      res.write(`data: ${JSON.stringify(payload)}\n\n`);
    } catch {
      stop();
    }
  }, 25);
}

function writeClaudeStream(res, model, reply) {
  res.writeHead(200, {
    'Content-Type': 'text/event-stream; charset=utf-8',
    'Cache-Control': 'no-cache',
    'Connection': 'keep-alive'
  });
  const writeEvent = (event, data) => {
    if (res.writableEnded || res.destroyed) return false;
    try {
      res.write(`event: ${event}\ndata: ${JSON.stringify(data)}\n\n`);
      return true;
    } catch {
      return false;
    }
  };
  const messageId = `msg_mock_${Date.now().toString(36)}`;
  let i = 0;
  let closed = false;
  let timer = null;
  const stop = () => {
    closed = true;
    if (timer) clearInterval(timer);
    timer = null;
  };
  res.on('close', stop);
  res.on('error', stop);

  if (!writeEvent('message_start', {
    type: 'message_start',
    message: {
      id: messageId,
      type: 'message',
      role: 'assistant',
      model,
      content: [],
      stop_reason: null,
      stop_sequence: null,
      usage: { input_tokens: 100, output_tokens: 0 }
    }
  })) { stop(); return; }
  writeEvent('content_block_start', {
    type: 'content_block_start',
    index: 0,
    content_block: { type: 'text', text: '' }
  });

  const chunkSize = 8;
  timer = setInterval(() => {
    if (closed || res.writableEnded || res.destroyed) { stop(); return; }
    if (i >= reply.length) {
      stop();
      writeEvent('content_block_stop', { type: 'content_block_stop', index: 0 });
      writeEvent('message_delta', {
        type: 'message_delta',
        delta: { stop_reason: 'end_turn', stop_sequence: null },
        usage: { output_tokens: 50 }
      });
      writeEvent('message_stop', { type: 'message_stop' });
      try { res.end(); } catch { /* ignore */ }
      return;
    }
    const piece = reply.slice(i, i + chunkSize);
    i += chunkSize;
    writeEvent('content_block_delta', {
      type: 'content_block_delta',
      index: 0,
      delta: { type: 'text_delta', text: piece }
    });
  }, 20);
}

function writeGeminiStream(res, model, reply) {
  res.writeHead(200, {
    'Content-Type': 'text/event-stream; charset=utf-8',
    'Cache-Control': 'no-cache',
    'Connection': 'keep-alive'
  });
  const responseId = `resp_mock_${Date.now().toString(36)}`;
  const chunkSize = 10;
  let i = 0;
  let closed = false;
  let timer = null;
  const stop = () => {
    closed = true;
    if (timer) clearInterval(timer);
    timer = null;
  };
  res.on('close', stop);
  res.on('error', stop);
  timer = setInterval(() => {
    if (closed || res.writableEnded || res.destroyed) { stop(); return; }
    if (i >= reply.length) {
      stop();
      try { res.end(); } catch { /* ignore */ }
      return;
    }
    const piece = reply.slice(i, i + chunkSize);
    i += chunkSize;
    const isLast = i >= reply.length;
    const candidate = { content: { role: 'model', parts: [{ text: piece }] }, index: 0 };
    if (isLast) candidate.finishReason = 'STOP';
    const payload = { candidates: [candidate], modelVersion: model, responseId };
    if (isLast) payload.usageMetadata = { promptTokenCount: 100, candidatesTokenCount: 50, totalTokenCount: 150 };
    try {
      res.write(`data: ${JSON.stringify(payload)}\n\n`);
    } catch {
      stop();
    }
  }, 20);
}

function handleOpenAiChat(req, res) {
  if (!bearerToken(req)) {
    logRequest(401, 'openai', { reason: 'missing_api_key' });
    sendOpenAiError(res, 401, "You didn't provide an API key. You need to provide your API key in an Authorization header using Bearer auth (i.e. Authorization: Bearer YOUR_KEY).");
    return;
  }
  readJsonBody(req, (status, message) => {
    logRequest(status, 'openai', { reason: status === 413 ? 'body_too_large' : 'invalid_json' });
    sendOpenAiError(res, status, message);
  }, (body, rawText) => {
    const marker = TRACE_MARKER !== '' && typeof rawText === 'string' && rawText.includes(TRACE_MARKER);
    try {
      const model = nonEmptyString(body.model) ? body.model : 'zhiyu-mock';
      const stream = !!body.stream;
      const info = openAiInfo(body);
      const isTest = isConnectionTest(info.system, info.question);
      const refs = countRefs(info.system);
      const baseReply = buildReply({ isTest, refs, images: info.images, question: info.question });
      // 仅 DeepSeek 模式追加思考/联网字段；普通 zhiyu-mock 等保持旧响应不变。
      const deepseek = isDeepSeekRequest(body);
      const flags = deepseek ? deepSeekFlags(body) : null;
      const reply = deepseek ? buildDeepSeekAnswer(baseReply, flags) : baseReply;
      const logInfo = { model, stream, refs, test: isTest, images: info.images, marker };
      if (deepseek) {
        logInfo.deepseek = true;
        logInfo.thinking = flags.reasoning;
        logInfo.websearch = flags.webSearch;
      }
      logRequest(200, 'openai', logInfo);
      if (stream) {
        if (deepseek) {
          writeOpenAiDeepSeekStream(res, model, reply, flags);
        } else {
          writeOpenAiStream(res, model, reply);
        }
      } else {
        const message = { role: 'assistant' };
        if (deepseek && flags.reasoning) message.reasoning_content = DEEPSEEK_REASONING_TEXT;
        message.content = reply;
        if (deepseek) {
          const extras = buildDeepSeekExtras(reply, flags);
          if (extras) {
            message.annotations = extras.annotations;
            message.server_tool_calls = [extras.step];
          }
        }
        sendJson(res, 200, {
          id: 'chatcmpl-mock',
          object: 'chat.completion',
          created: Math.floor(Date.now() / 1000),
          model,
          choices: [{ index: 0, message, finish_reason: 'stop' }],
          usage: { prompt_tokens: 100, completion_tokens: 50, total_tokens: 150 }
        });
      }
    } catch {
      logRequest(500, 'openai', { reason: 'internal_error', marker });
      sendOpenAiError(res, 500, 'Mock server internal error.', 'api_error');
    }
  });
}

function handleClaudeMessages(req, res) {
  if (!nonEmptyString(headerValue(req, 'x-api-key'))) {
    logRequest(401, 'claude', { reason: 'missing_x_api_key' });
    sendClaudeError(res, 401, 'x-api-key header is required and must be non-empty.', 'authentication_error');
    return;
  }
  if (!nonEmptyString(headerValue(req, 'anthropic-version'))) {
    logRequest(400, 'claude', { reason: 'missing_anthropic_version' });
    sendClaudeError(res, 400, 'anthropic-version header is required (for example: 2023-06-01).', 'invalid_request_error');
    return;
  }
  readJsonBody(req, (status, message) => {
    logRequest(status, 'claude', { reason: status === 413 ? 'body_too_large' : 'invalid_json' });
    sendClaudeError(res, status, message);
  }, (body, rawText) => {
    const marker = TRACE_MARKER !== '' && typeof rawText === 'string' && rawText.includes(TRACE_MARKER);
    try {
      const stream = body.stream === true;
      if (!nonEmptyString(body.model)) {
        logRequest(400, 'claude', { stream, reason: 'missing_model' });
        sendClaudeError(res, 400, 'model: Field required.', 'invalid_request_error');
        return;
      }
      if (!Array.isArray(body.messages) || body.messages.length === 0) {
        logRequest(400, 'claude', { model: body.model, stream, reason: 'missing_messages' });
        sendClaudeError(res, 400, 'messages: at least one message is required.', 'invalid_request_error');
        return;
      }
      const model = body.model;
      const info = claudeInfo(body);
      const isTest = isConnectionTest(info.system, info.question);
      const refs = countRefs(info.system);
      const reply = buildReply({ isTest, refs, images: info.images, question: info.question });
      logRequest(200, 'claude', { model, stream, refs, test: isTest, images: info.images, marker });
      if (stream) {
        writeClaudeStream(res, model, reply);
      } else {
        sendJson(res, 200, {
          id: `msg_mock_${Date.now().toString(36)}`,
          type: 'message',
          role: 'assistant',
          model,
          content: [{ type: 'text', text: reply }],
          stop_reason: 'end_turn',
          stop_sequence: null,
          usage: { input_tokens: 100, output_tokens: 50 }
        });
      }
    } catch {
      logRequest(500, 'claude', { reason: 'internal_error', marker });
      sendClaudeError(res, 500, 'Mock server internal error.', 'api_error');
    }
  });
}

function handleModels(req, res) {
  const protocol = bearerToken(req) ? 'openai' : 'claude';
  const token = bearerToken(req) || headerValue(req, 'x-api-key').trim();
  if (!nonEmptyString(token)) {
    logRequest(401, protocol, { reason: 'missing_credentials' });
    sendOpenAiError(res, 401, 'Missing API key. Provide Authorization: Bearer <key> or x-api-key.');
    return;
  }
  logRequest(200, protocol, {});
  sendJson(res, 200, { object: 'list', data: MODELS });
}

function handleGeminiModels(req, res, url) {
  if (!nonEmptyString(url.searchParams.get('key') || '')) {
    logRequest(401, 'gemini', { reason: 'missing_key' });
    sendGeminiError(res, 401, 'API key is missing. Pass a non-empty key query parameter.');
    return;
  }
  logRequest(200, 'gemini', {});
  sendJson(res, 200, { models: GEMINI_MODELS });
}

function handleGeminiGenerate(req, res, url, rawModel, action) {
  if (!nonEmptyString(url.searchParams.get('key') || '')) {
    logRequest(401, 'gemini', { reason: 'missing_key' });
    sendGeminiError(res, 401, 'API key is missing. Pass a non-empty key query parameter.');
    return;
  }
  let decodedModel = rawModel;
  try { decodedModel = decodeURIComponent(rawModel); } catch { /* keep raw */ }
  const model = String(decodedModel || '').replace(/^models\//, '');
  if (!nonEmptyString(model)) {
    logRequest(400, 'gemini', { reason: 'missing_model' });
    sendGeminiError(res, 400, 'Model name is required.');
    return;
  }
  readJsonBody(req, (status, message) => {
    logRequest(status, 'gemini', { model, reason: status === 413 ? 'body_too_large' : 'invalid_json' });
    sendGeminiError(res, status, message);
  }, (body, rawText) => {
    const marker = TRACE_MARKER !== '' && typeof rawText === 'string' && rawText.includes(TRACE_MARKER);
    try {
      const stream = action === 'streamGenerateContent';
      const info = geminiInfo(body);
      const isTest = isConnectionTest(info.system, info.question);
      const refs = countRefs(info.system);
      const reply = buildReply({ isTest, refs, images: info.images, question: info.question });
      logRequest(200, 'gemini', { model, stream, refs, test: isTest, images: info.images, marker });
      if (stream) {
        writeGeminiStream(res, model, reply);
      } else {
        sendJson(res, 200, {
          candidates: [{
            content: { role: 'model', parts: [{ text: reply }] },
            finishReason: 'STOP',
            index: 0
          }],
          usageMetadata: { promptTokenCount: 100, candidatesTokenCount: 50, totalTokenCount: 150 },
          modelVersion: model,
          responseId: `resp_mock_${Date.now().toString(36)}`
        });
      }
    } catch {
      logRequest(500, 'gemini', { model, reason: 'internal_error', marker });
      sendGeminiError(res, 500, 'Mock server internal error.');
    }
  });
}

const server = http.createServer((req, res) => {
  try {
    let url;
    try {
      url = new URL(req.url || '/', 'http://127.0.0.1');
    } catch {
      sendOpenAiError(res, 400, 'Invalid request URL.');
      return;
    }
    const pathname = url.pathname.replace(/\/+$/, '') || '/';
    const method = req.method || 'GET';

    if (/^\/(?:v1\/)?models$/.test(pathname)) {
      if (method !== 'GET') { logRouteError(405, 'method_not_allowed'); sendRouteError(res, 405, pathname, 'Method not allowed. Use GET.'); return; }
      // 兼容 Gemini 客户端把 Base URL 写到 /v1 的情况：无 Bearer/x-api-key 但带 ?key= 时按 Gemini 模型列表处理。
      const geminiQueryKey = nonEmptyString(url.searchParams.get('key') || '');
      if (!bearerToken(req) && !nonEmptyString(headerValue(req, 'x-api-key')) && geminiQueryKey) {
        handleGeminiModels(req, res, url);
        return;
      }
      handleModels(req, res);
      return;
    }
    if (/^\/(?:v1\/)?chat\/completions$/.test(pathname)) {
      if (method !== 'POST') { logRouteError(405, 'method_not_allowed'); sendRouteError(res, 405, pathname, 'Method not allowed. Use POST.'); return; }
      handleOpenAiChat(req, res);
      return;
    }
    if (/^\/(?:v1\/)?messages$/.test(pathname)) {
      if (method !== 'POST') { logRouteError(405, 'method_not_allowed'); sendRouteError(res, 405, pathname, 'Method not allowed. Use POST.'); return; }
      handleClaudeMessages(req, res);
      return;
    }
    if (/^\/v1beta\/models$/.test(pathname)) {
      if (method !== 'GET') { logRouteError(405, 'method_not_allowed'); sendRouteError(res, 405, pathname, 'Method not allowed. Use GET.'); return; }
      handleGeminiModels(req, res, url);
      return;
    }
    // 标准路径为 /v1beta/models/...；Base URL 已含 /v1 时客户端可能请求 /v1/models/...，一并兼容。
    const geminiMatch = /^\/(?:v1beta|v1)\/models\/(.+):(generateContent|streamGenerateContent)$/.exec(pathname);
    if (geminiMatch) {
      if (method !== 'POST') { logRouteError(405, 'method_not_allowed'); sendRouteError(res, 405, pathname, 'Method not allowed. Use POST.'); return; }
      handleGeminiGenerate(req, res, url, geminiMatch[1], geminiMatch[2]);
      return;
    }
    logRouteError(404, 'not_found');
    sendRouteError(res, 404, pathname, 'Not found. Supported: POST /v1/chat/completions, GET /v1/models, POST /v1/messages, GET /v1beta/models, POST /v1beta/models/{model}:generateContent|:streamGenerateContent.');
  } catch {
    logRouteError(500, 'internal_error');
    if (!res.headersSent) sendOpenAiError(res, 500, 'Mock server internal error.', 'api_error');
    else { try { res.end(); } catch { /* ignore */ } }
  }
});

server.on('error', (err) => {
  const code = err && typeof err.code === 'string' ? err.code : 'ERROR';
  console.error(`[mock-ai] listen failed: ${code}`);
  log(`listen failed (${sanitizeLogValue(code, 24)})`);
  process.exit(1);
});

try { fs.mkdirSync(path.dirname(LOG), { recursive: true }); } catch { /* ignore */ }

server.listen(PORT, '0.0.0.0', () => {
  log(`listening on ${PORT}`);
  console.log(`Mock OpenAI-compatible server listening on http://0.0.0.0:${PORT}/v1`);
  console.log(`Mock Claude endpoint: POST /v1/messages; Gemini endpoints: GET /v1beta/models, POST /v1beta/models/{model}:generateContent|:streamGenerateContent`);
});
