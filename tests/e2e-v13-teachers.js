// v1.3 书单老师 E2E 验收（真实 WebView UI + 应用状态文件 + Mock 请求日志）。
// 覆盖 T1–T14：老师创建/校验/双书/单书、模型接入、老师对话独立历史与书单快照、编辑书单、删除老师级联、重启持久化。
// 前置：emulator-5556 可用；脚本自行启动 8787 mock（MOCK_LOG=build-logs/v13-mock-ai.log，
//       MOCK_TRACE_MARKER=ALPHA-7），并执行 tools/reset-and-wait.js 回到 0 老师/0 模型/0 对话/3 知识库。
// 只读非敏感状态字段，只使用 dummy key，不在日志输出状态全文/请求正文/任何 Key。
'use strict';
process.env.ANDROID_SERIAL = process.env.ANDROID_SERIAL || 'emulator-5556';

const { connect } = require('../tools/e2e-lib');
// 必须在 require android-picker / 启动 reset/restart 工具之前加载：受限环境下把管道捕获改为临时文件。
require('./v13-child-process-shim');
const picker = require('../tools/android-picker');
const { spawn, execFileSync } = require('child_process');
const crypto = require('crypto');
const fs = require('fs');
const http = require('http');
const net = require('net');
const path = require('path');

const ROOT = path.resolve(__dirname, '..');
const PKG = 'com.zhiyulabs.zhiyu';
const REL_STATE = 'files/zhiyu-state.json';
const LOG_DIR = path.join(ROOT, 'build-logs');
const E2E_LOG = path.join(LOG_DIR, 'v13-e2e-teachers.log');
const MOCK_LOG_REL = 'build-logs/v13-mock-ai.log';
const MOCK_LOG = path.join(ROOT, MOCK_LOG_REL);
const MOCK_OUT = path.join(LOG_DIR, 'v13-mock-server.out.log');
const MARKER = 'ALPHA-7';
const DUMMY_KEY = 'v13-dummy-key'; // 仅测试用 dummy key，不是真实密钥
const MOCK_PORT = 8787;
const SHIM_PATH = path.join(__dirname, 'v13-child-process-shim.js');

const TEACHER_A = '费曼老师';
const TEACHER_B = '双书老师';
const BOOK_LEARN = '学习方法';
const BOOK_AI = 'AI 素养';
const BOOK_WRITE = '表达与写作';

const sleep = ms => new Promise(r => setTimeout(r, ms));
const assert = (cond, msg) => { if (!cond) throw new Error('ASSERT: ' + msg); };

let pass = 0;
let fail = 0;
let mock = null;
let mockFd = null;
let cdp = null;
let captureSeq = 0;

function log(line) {
  try { fs.appendFileSync(E2E_LOG, line + '\n'); } catch { /* ignore */ }
  console.log(line);
}

function tailLog() {
  try {
    const lines = fs.readFileSync(MOCK_LOG, 'utf8').split(/\r?\n/).filter(Boolean);
    return lines.slice(-4).join(' || ').slice(0, 600);
  } catch (e) { return 'log unreadable: ' + e.message; }
}

// 在当前受限环境下，Node 用管道捕获子进程输出会 EPERM；这里把 stdout/stderr 重定向到文件再读取。
function execCapture(cmd, args, timeout = 20000) {
  fs.mkdirSync(LOG_DIR, { recursive: true });
  const outFile = path.join(LOG_DIR, 'v13-capture-' + process.pid + '-' + (captureSeq++) + '.tmp');
  const fd = fs.openSync(outFile, 'w');
  let status = 0;
  try {
    execFileSync(cmd, args, { stdio: ['ignore', fd, fd], timeout, cwd: ROOT, env: process.env });
  } catch (e) {
    status = typeof e.status === 'number' ? e.status : 1;
  } finally {
    try { fs.closeSync(fd); } catch { /* ignore */ }
  }
  let out = '';
  try { out = fs.readFileSync(outFile, 'utf8'); } catch { /* ignore */ }
  try { fs.unlinkSync(outFile); } catch { /* ignore */ }
  return { status, out };
}

function runNodeTool(rel, label) {
  const outFile = path.join(LOG_DIR, 'v13-' + label + '.out.log');
  const fd = fs.openSync(outFile, 'w');
  let status = 0;
  try {
    const prevOptions = process.env.NODE_OPTIONS || '';
    const shimOption = '--require "' + SHIM_PATH.replace(/\\/g, '/') + '"';
    const env = Object.assign({}, process.env, { NODE_OPTIONS: (prevOptions ? prevOptions + ' ' : '') + shimOption });
    execFileSync(process.execPath, [path.join(ROOT, rel)], { cwd: ROOT, env, stdio: ['ignore', fd, fd], timeout: 120000 });
  } catch (e) {
    status = typeof e.status === 'number' ? e.status : 1;
  } finally {
    try { fs.closeSync(fd); } catch { /* ignore */ }
  }
  let out = '';
  try { out = fs.readFileSync(outFile, 'utf8'); } catch { /* ignore */ }
  if (status !== 0) throw new Error(rel + ' 退出码=' + status + ' 输出=' + out.trim().slice(0, 800));
  return out;
}

// ---------- Mock 进程管理（只管理本脚本启动的 mock；不触碰其他 Node 进程） ----------

function isPortOpen(port) {
  return new Promise(resolve => {
    const sock = net.connect({ host: '127.0.0.1', port });
    const done = v => { try { sock.destroy(); } catch { /* ignore */ } resolve(v); };
    sock.setTimeout(900, () => done(false));
    sock.once('connect', () => done(true));
    sock.once('error', () => done(false));
  });
}

function httpGetJson(urlPath) {
  return new Promise(resolve => {
    const req = http.get({ host: '127.0.0.1', port: MOCK_PORT, path: urlPath, timeout: 1500, headers: { Authorization: 'Bearer ' + DUMMY_KEY } }, res => {
      let body = '';
      res.on('data', c => body += c);
      res.on('end', () => { let json = null; try { json = JSON.parse(body); } catch { /* ignore */ } resolve({ status: res.statusCode, json, body }); });
    });
    req.on('error', () => resolve({ status: 0, json: null, body: '' }));
    req.on('timeout', () => { req.destroy(); resolve({ status: 0, json: null, body: '' }); });
  });
}

function findListenerPid() {
  if (process.platform === 'win32') {
    const ps = execCapture('powershell', ['-NoProfile', '-Command', '(Get-NetTCPConnection -LocalPort ' + MOCK_PORT + ' -State Listen -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty OwningProcess)']);
    if (/^\d+$/.test(ps.out.trim())) return Number(ps.out.trim());
    const ns = execCapture('netstat', ['-ano']);
    if (ns.out) {
      for (const line of ns.out.split(/\r?\n/)) {
        if (!/LISTENING/i.test(line)) continue;
        const cols = line.trim().split(/\s+/);
        if (cols.length < 5) continue;
        if (!new RegExp(':' + MOCK_PORT + '$').test(cols[1])) continue;
        if (/^\d+$/.test(cols[cols.length - 1])) return Number(cols[cols.length - 1]);
      }
    }
  }
  return null;
}

function processName(pid) {
  if (process.platform === 'win32') {
    return execCapture('powershell', ['-NoProfile', '-Command', '(Get-Process -Id ' + pid + ' -ErrorAction Stop).ProcessName']).out.trim().toLowerCase();
  }
  return '';
}

async function ensureMock() {
  if (await isPortOpen(MOCK_PORT)) {
    const probe = await httpGetJson('/__v13_probe__');
    const sig = probe.body || '';
    const pid = findListenerPid();
    const pname = pid ? processName(pid) : '';
    // 404 路由文案是 mock 服务独有行为，用来确认占用者是旧 mock 而不是其他进程。
    const isMock = probe.status === 404 && sig.includes('Supported: POST /v1/chat/completions') && sig.includes('POST /v1/messages');
    if (!pid || pname !== 'node' || !isMock) {
      throw new Error('端口 ' + MOCK_PORT + ' 被未知进程占用（pid=' + pid + ' name=' + pname + ' probeStatus=' + probe.status + '），为安全起见不停止它，请先手动处理');
    }
    log('[mock] 端口 ' + MOCK_PORT + ' 被旧 mock 占用（pid=' + pid + '），安全停止后重新启动');
    try { process.kill(pid); } catch (e) { throw new Error('停止旧 mock pid=' + pid + ' 失败: ' + e.message); }
    const start = Date.now();
    while (await isPortOpen(MOCK_PORT)) {
      if (Date.now() - start > 6000) throw new Error('旧 mock pid=' + pid + ' 停止后端口仍未释放');
      await sleep(120);
    }
  }
  fs.mkdirSync(LOG_DIR, { recursive: true });
  fs.writeFileSync(MOCK_LOG, '', 'utf8');
  mockFd = fs.openSync(MOCK_OUT, 'w');
  mock = spawn(process.execPath, [path.join(ROOT, 'tools', 'mock-openai-server.js')], {
    cwd: ROOT,
    env: Object.assign({}, process.env, { PORT: String(MOCK_PORT), MOCK_LOG: MOCK_LOG_REL, MOCK_TRACE_MARKER: MARKER }),
    stdio: ['ignore', mockFd, mockFd],
    windowsHide: true
  });
  const start = Date.now();
  while (Date.now() - start < 12000) {
    if (mock.exitCode !== null) throw new Error('mock 提前退出 code=' + mock.exitCode + ' log=' + tailLog());
    const r = await httpGetJson('/v1/models');
    if (r.status === 200 && r.json && Array.isArray(r.json.data) && r.json.data.some(m => m.id === 'zhiyu-mock')) {
      log('[mock] started pid=' + mock.pid + ' port=' + MOCK_PORT + ' log=' + MOCK_LOG_REL + ' MOCK_TRACE_MARKER enabled');
      return;
    }
    await sleep(150);
  }
  throw new Error('mock 在 ' + MOCK_PORT + ' 未就绪 log=' + tailLog());
}

async function stopMock() {
  const child = mock;
  mock = null;
  if (child) {
    let exited = false;
    child.once('exit', () => { exited = true; });
    try { child.kill(); } catch { /* ignore */ }
    const start = Date.now();
    while (!exited && child.exitCode === null && Date.now() - start < 4000) await sleep(100);
    if (!exited && child.exitCode === null) {
      try { execFileSync('taskkill', ['/PID', String(child.pid), '/T', '/F'], { stdio: 'ignore', timeout: 10000 }); } catch { /* ignore */ }
    }
    const t0 = Date.now();
    while (await isPortOpen(MOCK_PORT)) {
      if (Date.now() - t0 > 5000) { log('[mock] 停止超时：端口 ' + MOCK_PORT + ' 仍被占用'); break; }
      await sleep(120);
    }
    log('[mock] stopped pid=' + child.pid + ' portFree=' + !(await isPortOpen(MOCK_PORT)));
  }
  if (mockFd !== null) { try { fs.closeSync(mockFd); } catch { /* ignore */ } mockFd = null; }
}

// ---------- Mock 日志解析（只读取 marker/refs 布尔与计数，不输出请求正文） ----------

function mockChatLines() {
  let text = '';
  try { text = fs.readFileSync(MOCK_LOG, 'utf8'); } catch { return []; }
  return text.split(/\r?\n/)
    .map(l => l.replace(/^\[[^\]]+\]\s*/, ''))
    .filter(l => /^\d{3} protocol=openai\b/.test(l))
    .filter(l => /\bmodel=zhiyu-mock\b/.test(l) && /\bstream=true\b/.test(l) && /\btest=false\b/.test(l) && !/\breason=/.test(l))
    .map(line => {
      const mm = /(?:^|\s)marker=([01])\b/.exec(line);
      const rm = /\brefs=(\d+)\b/.exec(line);
      return { line, marker: mm ? Number(mm[1]) : null, refs: rm ? Number(rm[1]) : -1 };
    });
}

async function waitNewChatLine(beforeCount, label, timeout = 8000) {
  const start = Date.now();
  while (Date.now() - start < timeout) {
    const lines = mockChatLines();
    if (lines.length > beforeCount) return lines.slice(beforeCount);
    await sleep(100);
  }
  throw new Error('等待 mock 聊天请求日志出现超时(' + timeout + 'ms) [' + label + '] 当前聊天请求数=' + mockChatLines().length + ' 期望>' + beforeCount + ' | 日志尾=' + tailLog());
}

// ---------- 状态文件读取与等待 ----------

function readStateRaw() {
  try {
    return String(picker.adb(['shell', 'run-as', PKG, 'cat', REL_STATE]));
  } catch (e) {
    // Release 包不可 run-as；在已 root / userdebug 模拟器上直接用 adb 读非敏感状态文件。
    return String(picker.adb(['shell', 'cat', `/data/data/${PKG}/${REL_STATE}`]));
  }
}

function readState() {
  return JSON.parse(readStateRaw().replace(/^\uFEFF/, ''));
}

function summarizeState(s) {
  return {
    schemaVersion: s.schemaVersion,
    providers: (s.providers || []).map(p => ({ name: p.name, kind: p.kind, model: p.model })),
    teachers: (s.teachers || []).map(t => ({ id: t.id, name: t.name, kbs: t.knowledgeBaseIds })),
    conversations: (s.conversations || []).map(c => ({
      id: c.id, title: c.title, teacherId: c.teacherId, kbs: c.knowledgeBaseIds,
      msgs: (c.messages || []).length, roles: (c.messages || []).map(m => m.role),
      citations: (c.messages || []).flatMap(m => (m.citations || []).map(x => x.knowledgeBaseName))
    })),
    settings: { lastProviderId: s.settings && s.settings.lastProviderId, lastTeacherId: s.settings && s.settings.lastTeacherId, lastKbIds: s.settings && s.settings.lastKbIds }
  };
}

async function waitState(pred, label, timeout = 12000) {
  const start = Date.now();
  let last = 'no read';
  while (Date.now() - start < timeout) {
    try {
      const s = readState();
      if (pred(s)) return s;
      last = JSON.stringify(summarizeState(s));
    } catch (e) { last = 'read error: ' + e.message; }
    await sleep(150);
  }
  throw new Error('等待应用状态超时(' + timeout + 'ms) [' + label + '] 最后状态=' + last);
}

function msgHash(messages) {
  const material = (messages || []).map(m => ({
    role: m.role, content: m.content, isError: !!m.isError,
    citations: (m.citations || []).map(c => ({ kb: c.knowledgeBaseId, name: c.knowledgeBaseName, entry: c.entryId, snippet: c.snippet }))
  }));
  return crypto.createHash('sha256').update(JSON.stringify(material)).digest('hex').slice(0, 16);
}

function msgBrief(messages) {
  return (messages || []).map(m => ({ role: m.role, len: (m.content || '').length, citations: (m.citations || []).length }));
}

function findSuspiciousKeys(value, prefix = '', out = []) {
  if (Array.isArray(value)) value.forEach((v, i) => findSuspiciousKeys(v, prefix + '[' + i + ']', out));
  else if (value && typeof value === 'object') {
    for (const k of Object.keys(value)) {
      if (/(api[-_]?key|secret|token|password|authorization|bearer)/i.test(k)) out.push(prefix + k);
      findSuspiciousKeys(value[k], prefix + k + '.', out);
    }
  }
  return out;
}

// ---------- 页面内测试助手（只在本测试内定义，不改 tools/e2e-lib.js） ----------

const V13_HELPERS = `
const v13Sheet = () => $$('.sheet').pop() || null;
const v13SheetTitle = () => { const s = v13Sheet(); return s ? txt('h2', s) : null; };
const v13Dom = () => ({
  h1: txt('h1'),
  sheetTitle: v13SheetTitle(),
  sheets: $$('.sheet').map(s => txt('h2', s)),
  toast: txt('.toast.show'),
  chatInput: !!$('#chat-input'),
  teacherChip: !!$('#chat-teacher-chip'),
  errors: $$('.bubble-error').length,
  buttons: $$('button').map(b => (b.getAttribute('aria-label') || (b.innerText || '').trim())).filter(Boolean).slice(0, 24)
});
const v13Wait = async (fn, timeout, label, detail) => {
  const start = Date.now();
  let last = 'not ready';
  while (Date.now() - start < timeout) {
    try { const v = await fn(); if (v) return v; last = 'condition returned ' + String(v); }
    catch (e) { last = 'error: ' + ((e && e.message) || String(e)); }
    await sleep(120);
  }
  let extra = '';
  try { if (detail) extra = ' | actual: ' + JSON.stringify(await detail()); } catch (e) { extra = ' | detail error: ' + ((e && e.message) || String(e)); }
  throw new Error('waitFor timeout after ' + timeout + 'ms [' + label + '] last=' + last + extra);
};
const v13TeacherCard = name => $$('#teachers-section .teacher-card').find(c => ((c.querySelector('.teacher-card-title strong') || {}).innerText || '').trim() === name) || null;
const v13WaitHome = async () => {
  await v13Wait(() => !!$('#teachers-section') && txt('#teachers-title') === '我的老师' && !!$('#teacher-new-btn') && !$('#chat-input'), 12000, '对话首页/老师区未出现', () => ({ ...v13Dom(), body: (document.body.innerText || '').slice(0, 260) }));
};
const v13OpenNewTeacher = async () => {
  const b = $('#teacher-new-btn');
  if (!b) throw new Error('缺少 #teacher-new-btn | ' + JSON.stringify(v13Dom()));
  if (b.disabled) throw new Error('#teacher-new-btn 不可用');
  b.click();
  await v13Wait(() => v13Sheet() && v13SheetTitle() === '新建老师', 10000, '新建老师弹层未出现', v13Dom);
  return v13Sheet();
};
const v13BookOption = name => $$('#teacher-form-books .teacher-book-option').find(b => ((b.querySelector('strong') || {}).innerText || '').trim() === name) || null;
const v13SelectedBooks = () => $$('#teacher-form-books .teacher-book-option.selected').map(b => ((b.querySelector('strong') || {}).innerText || '').trim());
const v13FormSnap = () => ({
  title: v13SheetTitle(),
  name: $('#teacher-form-name') ? $('#teacher-form-name').value : null,
  desc: $('#teacher-form-desc') ? $('#teacher-form-desc').value : null,
  instructions: $('#teacher-form-instructions') ? $('#teacher-form-instructions').value : null,
  selected: v13SelectedBooks(),
  error: txt('.teacher-form-error'),
  saveDisabled: $('#teacher-form-save') ? $('#teacher-form-save').disabled : null
});
const v13ClickSaveTeacher = async () => {
  const b = $('#teacher-form-save');
  if (!b) throw new Error('缺少 #teacher-form-save | ' + JSON.stringify(v13Dom()));
  if (b.disabled) throw new Error('#teacher-form-save 不可用');
  b.click();
};
const v13SaveTeacherAndWaitClosed = async () => {
  await v13ClickSaveTeacher();
  await v13Wait(() => !$('.sheet'), 15000, '保存老师后弹层未关闭', () => ({ ...v13Dom(), error: txt('.teacher-form-error'), form: v13FormSnap() }));
  return txt('.toast.show');
};
const v13TeacherCardData = name => {
  const c = v13TeacherCard(name);
  if (!c) return null;
  return {
    id: c.id,
    name: ((c.querySelector('.teacher-card-title strong') || {}).innerText || '').trim(),
    sub: ((c.querySelector('.teacher-card-title small') || {}).innerText || '').trim(),
    chips: $$('.teacher-book-chip', c).map(e => (e.innerText || '').trim()),
    text: (c.innerText || '').replace(/\\s+/g, ' ').trim(),
    startLabel: c.querySelector('.teacher-start-btn') ? c.querySelector('.teacher-start-btn').getAttribute('aria-label') : null,
    editLabel: c.querySelector('.teacher-edit-btn') ? c.querySelector('.teacher-edit-btn').getAttribute('aria-label') : null,
    startDisabled: c.querySelector('.teacher-start-btn') ? c.querySelector('.teacher-start-btn').disabled : null
  };
};
const v13OpenNewChatForTeacher = async name => {
  const card = v13TeacherCard(name);
  if (!card) throw new Error('找不到老师卡片 ' + name + ' | 现有=' + JSON.stringify($$('#teachers-section .teacher-card .teacher-card-title strong').map(e => e.innerText.trim())));
  const b = card.querySelector('button.teacher-start-btn');
  if (!b) throw new Error('老师卡片缺少开始新对话按钮');
  if (b.disabled) throw new Error('老师 ' + name + ' 的开始新对话按钮不可用');
  const label = b.getAttribute('aria-label');
  b.click();
  await v13Wait(() => v13Sheet() && v13SheetTitle() === '新建对话', 10000, '点击老师卡片开始新对话后未出现新建对话弹层', v13Dom);
  return { label, sheet: v13Sheet() };
};
const v13SetupSnap = () => {
  const s = v13Sheet();
  if (!s) return { sheet: false };
  return {
    title: v13SheetTitle(),
    selectedTeachers: $$('.teacher-option.selected', s).map(o => o.id),
    teacherOptions: $$('.teacher-option', s).map(o => ({ id: o.id, selected: o.classList.contains('selected'), checked: o.getAttribute('aria-checked'), disabled: o.disabled, text: (o.innerText || '').replace(/\\s+/g, ' ').trim() })),
    kbOptionCount: $$('.kb-option', s).length,
    readonlyLabels: $$('.book-list-readonly .book-row-readonly strong', s).map(e => (e.innerText || '').trim()),
    readonlyRows: $$('.book-list-readonly .book-row-readonly', s).map(e => (e.innerText || '').replace(/\\s+/g, ' ').trim()),
    providerOptions: $$('.provider-option', s).map(p => ({ text: (p.innerText || '').replace(/\\s+/g, ' ').trim(), selected: p.classList.contains('selected'), checked: p.getAttribute('aria-checked') })),
    note: txt('.setup-note', s),
    startLabel: $('.sheet-footer button[aria-label="开始对话"]') ? $('.sheet-footer button[aria-label="开始对话"]').getAttribute('aria-label') : null,
    startDisabled: $('.sheet-footer button[aria-label="开始对话"]') ? $('.sheet-footer button[aria-label="开始对话"]').disabled : null,
    error: txt('.sheet .inline-message.error')
  };
};
const v13CreateChatFromSetup = async () => {
  const b = await v13Wait(() => { const x = $('.sheet-footer button[aria-label="开始对话"]'); return x && !x.disabled ? x : false; }, 10000, '开始对话按钮不可用', () => ({ ...v13Dom(), setup: v13SetupSnap() }));
  b.click();
  await v13Wait(() => !$('.sheet') && !!$('#chat-input') && !$('.boot-screen'), 15000, '开始对话后未进入对话界面', () => ({ ...v13Dom(), setup: v13SetupSnap() }));
  await v13Wait(() => !$('.send-btn.stop'), 10000, '开始对话后仍处于停止状态', v13Dom);
};
const v13ChatMeta = () => ({
  title: txt('.chat-topbar-title strong'),
  teacherChip: txt('#chat-teacher-chip'),
  teacherChipLabel: $('#chat-teacher-chip') ? $('#chat-teacher-chip').getAttribute('aria-label') : null,
  aiChip: txt('#chat-ai-chip'),
  refs: $$('.ref-strip .ref-chip').map(e => (e.innerText || '').trim()),
  hints: $$('.snapshot-hint').map(e => (e.innerText || '').trim()),
  welcome: txt('.chat-welcome h2'),
  welcomeCopy: txt('.chat-welcome p'),
  users: $$('.msg-user').length,
  assistants: $$('.msg-assistant').length,
  errors: $$('.bubble-error').length,
  stop: !!$('.send-btn.stop'),
  streaming: !!$('.streaming-msg') || !!$('.typing'),
  chips: $$('.ctx-chip').map(c => ({ label: c.getAttribute('aria-label'), text: (c.innerText || '').replace(/\\s+/g, ' ').trim() })),
  inputDisabled: $('#chat-input') ? $('#chat-input').disabled : null
});
const v13BackToList = async () => {
  const b = await v13Wait(() => { const x = $('button[aria-label="返回对话列表"]'); return x && !x.disabled ? x : false; }, 10000, '返回对话列表按钮不可用', v13Dom);
  b.click();
  await v13Wait(() => !!$('#teachers-section') && !$('#chat-input'), 12000, '未返回对话首页', () => ({ ...v13Dom(), body: (document.body.innerText || '').slice(0, 260) }));
  await v13WaitHome();
};
const v13ConversationCards = () => $$('.conv-card').map(c => ({
  title: ((c.querySelector('.conv-top strong') || {}).innerText || '').trim(),
  text: (c.innerText || '').replace(/\\s+/g, ' ').trim(),
  count: ((c.querySelector('.conv-msg-count') || {}).innerText || '').trim(),
  aria: c.querySelector('.conv-main') ? c.querySelector('.conv-main').getAttribute('aria-label') : null
}));
const v13OpenConversationByTitle = async title => {
  const b = await v13Wait(() => $$('button.conv-main').find(x => x.getAttribute('aria-label') === '打开对话 ' + title) || null, 10000, '找不到对话卡片 ' + title, () => ({ cards: v13ConversationCards() }));
  b.click();
  await v13Wait(() => !!$('#chat-input') && txt('.chat-topbar-title strong') === title && !$('.boot-screen'), 10000, '打开对话失败 ' + title, () => ({ ...v13Dom(), title: txt('.chat-topbar-title strong') }));
};
const v13SendAndWait = async (text, userN, assistN) => {
  const ta = $('#chat-input');
  if (!ta) throw new Error('缺少 #chat-input | ' + JSON.stringify(v13ChatMeta()));
  if (ta.disabled) throw new Error('#chat-input 被禁用 | ' + JSON.stringify(v13ChatMeta()));
  await fill(ta, text);
  const b = await v13Wait(() => { const x = $('.send-btn:not(.stop)'); return x && !x.disabled ? x : false; }, 8000, '发送按钮不可用', () => ({ ...v13ChatMeta(), draft: $('#chat-input') ? $('#chat-input').value : null }));
  b.click();
  try { await v13Wait(() => !!$('.send-btn.stop'), 2500, '发送后进入流式状态', v13Dom); } catch (e) { /* 可能很快结束 */ }
  await v13Wait(() => !$('.send-btn.stop'), 30000, '流式回复未结束', v13ChatMeta);
  await v13Wait(() => $$('.msg-user').length === userN && $$('.msg-assistant').length === assistN && !$('.streaming-msg') && !$('.typing'), 25000, '消息数量未达到 ' + userN + ' 问 ' + assistN + ' 答', v13ChatMeta);
};
`;

// ---------- 单个验收步骤包装：PASS/FAIL 计数 ----------

async function run(id, fn) {
  try {
    const r = await fn();
    pass++;
    log('PASS  ' + id + (r !== undefined ? '  ' + JSON.stringify(r) : ''));
    return r;
  } catch (e) {
    fail++;
    log('FAIL  ' + id + '  ' + (e && e.stack ? e.stack : e));
    throw e;
  }
}

async function main() {
  fs.mkdirSync(LOG_DIR, { recursive: true });
  fs.writeFileSync(E2E_LOG, '', 'utf8');
  log('START ' + new Date().toISOString() + ' device=' + process.env.ANDROID_SERIAL + ' mockLog=' + MOCK_LOG_REL);

  await ensureMock();
  try {
    // 重新连接 mock 后执行 reset：保证 0 老师/0 模型/0 对话/3 知识库。
    const out = runNodeTool('tools/reset-and-wait.js', 'reset');
    const ready = String(out).trim().split(/\r?\n/).filter(Boolean).slice(-1)[0] || '';
    log('[reset] ' + ready.slice(0, 200));
    assert(ready.includes('APP_READY'), 'reset-and-wait 未输出 APP_READY: ' + ready.slice(0, 200));
    picker.adb(['reverse', 'tcp:8787', 'tcp:8787']);

    const init = await waitState(s => (s.providers || []).length === 0 && (s.teachers || []).length === 0 && (s.conversations || []).length === 0 && (s.knowledgeBases || []).length === 3, 'reset 后初始状态');
    assert(init.schemaVersion === 3, '初始 schemaVersion 应为 3，实际=' + init.schemaVersion);
    const kbLearn = init.knowledgeBases.find(k => k.name === BOOK_LEARN);
    const kbAi = init.knowledgeBases.find(k => k.name === BOOK_AI);
    const kbWrite = init.knowledgeBases.find(k => k.name === BOOK_WRITE);
    assert(!!kbLearn && !!kbAi && !!kbWrite, '种子知识库缺少 学习方法/AI 素养/表达与写作，实际=' + JSON.stringify(init.knowledgeBases.map(k => k.name)));
    const kbLearnId = kbLearn.id, kbAiId = kbAi.id, kbWriteId = kbWrite.id;
    log('[state] reset 初始: providers=0 teachers=0 conversations=0 knowledgeBases=3 schema=' + init.schemaVersion);

    cdp = await connect();
    let teacherAId = '', teacherBId = '';
    let a1Id = '', a2Id = '', b1Id = '', b2Id = '';
    let a1Hash = '', a2Hash = '', b1Hash = '';

    // ---------- T1 ----------
    await run('T1 初始 0 模型：对话首页可见我的老师/新建老师/空态，创建老师表单可打开', async () => {
      const r = await cdp.page(V13_HELPERS + `
        await nav('对话');
        await v13WaitHome();
        const list = {
          h1: txt('h1'),
          noProviderBanner: !!$('.no-provider-banner'),
          noProviderText: (txt('.no-provider-banner') || '').replace(/\\s+/g, ' '),
          teachersSection: !!$('#teachers-section'),
          title: txt('#teachers-title'),
          newBtn: !!$('#teacher-new-btn'),
          newBtnLabel: $('#teacher-new-btn') ? $('#teacher-new-btn').getAttribute('aria-label') : null,
          emptyText: (txt('.teacher-empty') || '').replace(/\\s+/g, ' '),
          cards: $$('#teachers-section .teacher-card').length,
          hasFirstTeacherBtn: !!findBtn('创建第一位老师', $('#teachers-section') || document),
          listEmpty: (txt('.chat-list-empty') || '').replace(/\\s+/g, ' '),
          convCards: $$('.conv-card').length
        };
        $('#teacher-new-btn').click();
        await v13Wait(() => v13Sheet() && v13SheetTitle() === '新建老师', 10000, '点击新建老师后未出现弹层', v13Dom);
        const form = {
          title: v13SheetTitle(),
          name: !!$('#teacher-form-name'), desc: !!$('#teacher-form-desc'), instructions: !!$('#teacher-form-instructions'),
          save: !!$('#teacher-form-save'), hasDelete: !!$('#teacher-form-delete'),
          bookOptions: $$('#teacher-form-books .teacher-book-option').length,
          bookNames: $$('#teacher-form-books .teacher-book-option strong').map(e => e.innerText.trim()),
          snap: v13FormSnap()
        };
        return { list, form };
      `);
      assert(r.list.h1 === '对话' && r.list.teachersSection && r.list.title === '我的老师', 'T1 对话首页缺少「我的老师」区，实际=' + JSON.stringify(r.list));
      assert(r.list.newBtn && r.list.newBtnLabel === '新建老师', 'T1 缺少 aria-label=新建老师 的按钮，实际=' + JSON.stringify(r.list));
      assert(r.list.cards === 0 && !r.list.emptyText && !r.list.hasFirstTeacherBtn, 'T1 老师空态应已移除，实际=' + JSON.stringify(r.list));
      assert(r.list.noProviderBanner && r.list.noProviderText.includes('还没有 AI 模型'), 'T1 0 模型 banner 未显示，实际=' + JSON.stringify(r.list));
      assert(r.form.title === '新建老师' && r.form.name && r.form.desc && r.form.instructions && r.form.save && r.form.bookOptions === 3, 'T1 创建老师表单不完整，实际=' + JSON.stringify(r.form));
      assert(r.form.hasDelete === false, 'T1 新建老师表单不应出现删除按钮');
      assert(JSON.stringify(r.form.bookNames) === JSON.stringify([BOOK_LEARN, BOOK_AI, BOOK_WRITE]), 'T1 书单选项应为 3 本种子书，实际=' + JSON.stringify(r.form.bookNames));
      const st = readState();
      assert((st.teachers || []).length === 0 && (st.providers || []).length === 0 && (st.conversations || []).length === 0 && (st.knowledgeBases || []).length === 3, 'T1 打开表单不应产生脏数据，实际=' + JSON.stringify(summarizeState(st)));
      return { teachersSection: r.list.title, newButton: r.list.newBtnLabel, emptyCards: r.list.cards, noProvider: true, formOpened: r.form.title, bookOptions: r.form.bookOptions };
    });

    // ---------- T2 ----------
    await run('T2 表单校验：空名称/未选书中文内联错误；取消后重开无脏数据', async () => {
      const r = await cdp.page(V13_HELPERS + `
        await v13Wait(() => v13Sheet() && v13SheetTitle() === '新建老师', 5000, 'T2 开始时新建老师弹层未打开', v13Dom);
        const save1 = $('#teacher-form-save');
        if (!save1) throw new Error('缺少保存按钮');
        save1.click();
        await v13Wait(() => { const e = txt('.teacher-form-error'); return e && e.includes('请填写老师名称'); }, 6000, '空名称保存未出现中文内联错误', () => ({ error: txt('.teacher-form-error'), form: v13FormSnap() }));
        const emptyNameError = txt('.teacher-form-error');
        await fill($('#teacher-form-name'), '临时老师不保存');
        await fill($('#teacher-form-desc'), '只填在表单里，取消后不应留下');
        const save2 = $('#teacher-form-save');
        save2.click();
        await v13Wait(() => { const e = txt('.teacher-form-error'); return e && e.includes('至少选择一本书'); }, 6000, '只填名称不选书保存未出现「至少选择一本书」错误', () => ({ error: txt('.teacher-form-error'), form: v13FormSnap() }));
        const noBooksError = txt('.teacher-form-error');
        const dirty = v13FormSnap();
        const cancel = [...v13Sheet().querySelectorAll('.sheet-footer button')].find(b => (b.innerText || '').trim() === '取消');
        if (!cancel) throw new Error('新建老师弹层缺少取消按钮');
        cancel.click();
        await v13Wait(() => !$('.sheet'), 8000, '取消后弹层未关闭', v13Dom);
        $('#teacher-new-btn').click();
        await v13Wait(() => v13Sheet() && v13SheetTitle() === '新建老师', 8000, '取消后重新打开新建老师弹层失败', v13Dom);
        const fresh = v13FormSnap();
        const close = v13Sheet().querySelector('.sheet-head button[aria-label="关闭"]');
        if (!close) throw new Error('新建老师弹层缺少关闭按钮');
        close.click();
        await v13Wait(() => !$('.sheet'), 8000, '关闭按钮未关闭弹层', v13Dom);
        return { emptyNameError, noBooksError, dirty, fresh, sheetOpen: !!$('.sheet') };
      `);
      assert(r.emptyNameError.includes('请填写老师名称'), 'T2 空名称错误文案不符: ' + r.emptyNameError);
      assert(r.noBooksError.includes('至少选择一本书'), 'T2 未选书错误文案不符: ' + r.noBooksError);
      assert(r.dirty.name === '临时老师不保存' && r.dirty.selected.length === 0, 'T2 脏数据快照不符: ' + JSON.stringify(r.dirty));
      assert(r.fresh.name === '' && r.fresh.desc === '' && r.fresh.instructions === '' && r.fresh.selected.length === 0 && !r.fresh.error, 'T2 取消后重开表单仍有脏数据: ' + JSON.stringify(r.fresh));
      assert(r.sheetOpen === false, 'T2 关闭后弹层仍打开');
      const st = await waitState(s => (s.teachers || []).length === 0 && (s.conversations || []).length === 0, 'T2 取消后老师/对话仍为 0');
      return { emptyNameError: r.emptyNameError, noBooksError: r.noBooksError, fresh: { name: r.fresh.name, selected: r.fresh.selected, error: r.fresh.error }, teachers: st.teachers.length };
    });

    // ---------- T3 ----------
    await run('T3 创建老师 A 费曼老师：简介/教学方式/仅《学习方法》入库', async () => {
      const r = await cdp.page(V13_HELPERS + `
        await v13OpenNewTeacher();
        await fill($('#teacher-form-name'), ${JSON.stringify(TEACHER_A)});
        await fill($('#teacher-form-desc'), '用费曼技巧把书讲透');
        await fill($('#teacher-form-instructions'), '先给结论，再用书里的例子解释；每次讲完提一个问题检查理解。');
        await v13Wait(() => { const b = v13BookOption(${JSON.stringify(BOOK_LEARN)}); return b && !b.disabled ? b : false; }, 8000, '书单选项缺少学习方法', () => ({ books: $$('#teacher-form-books .teacher-book-option strong').map(e => e.innerText.trim()) }));
        v13BookOption(${JSON.stringify(BOOK_LEARN)}).click();
        await v13Wait(() => v13BookOption(${JSON.stringify(BOOK_LEARN)}).classList.contains('selected') && JSON.stringify(v13SelectedBooks()) === JSON.stringify([${JSON.stringify(BOOK_LEARN)}]), 6000, '仅选中学习方法失败', () => ({ selected: v13SelectedBooks() }));
        const before = v13FormSnap();
        const toast = await v13SaveTeacherAndWaitClosed();
        await v13Wait(() => !!v13TeacherCard(${JSON.stringify(TEACHER_A)}), 12000, '保存后老师 A 卡片未出现', () => ({ cards: $$('#teachers-section .teacher-card').map(c => (c.innerText || '').replace(/\\s+/g, ' ').trim()), toast: txt('.toast.show') }));
        const card = v13TeacherCardData(${JSON.stringify(TEACHER_A)});
        return { before, toast, card, cards: $$('#teachers-section .teacher-card').length };
      `);
      assert(r.before.name === TEACHER_A && r.before.desc === '用费曼技巧把书讲透' && r.before.instructions.includes('先给结论') && JSON.stringify(r.before.selected) === JSON.stringify([BOOK_LEARN]), 'T3 表单填写值不符: ' + JSON.stringify(r.before));
      assert(r.card.name === TEACHER_A && r.card.chips.length === 1 && r.card.chips[0].includes(BOOK_LEARN), 'T3 老师 A 卡片名称/书单 chip 不符: ' + JSON.stringify(r.card));
      const st = await waitState(s => (s.teachers || []).length === 1 && s.teachers.some(t => t.name === TEACHER_A && t.knowledgeBaseIds.length === 1), 'T3 状态出现老师 A');
      const a = st.teachers.find(t => t.name === TEACHER_A);
      teacherAId = a.id;
      assert(JSON.stringify(a.knowledgeBaseIds) === JSON.stringify([kbLearnId]), 'T3 老师 A knowledgeBaseIds 应仅为学习方法，实际=' + JSON.stringify(a.knowledgeBaseIds));
      assert(a.description === '用费曼技巧把书讲透' && a.instructions.includes('先给结论'), 'T3 老师 A 简介/教学方式未保存，实际=' + JSON.stringify({ desc: a.description, instructionsLen: a.instructions.length }));
      assert(r.card.startLabel === '用 ' + TEACHER_A + ' 开始新对话' && r.card.editLabel === '编辑老师 ' + TEACHER_A, 'T3 老师 A 卡片按钮 aria-label 不符: ' + JSON.stringify({ start: r.card.startLabel, edit: r.card.editLabel }));
      // 说明：卡片副标题在填写简介时显示简介（规格 E.1），「1 本书」计数由状态与 T6 新建对话弹层「书单 1 本」断言。
      return { teacherId: a.id, teacherCount: st.teachers.length, kbIds: a.knowledgeBaseIds.length, cardSub: r.card.sub, cardChips: r.card.chips, descriptionSaved: true, instructionsSaved: true };
    });

    // ---------- T4 ----------
    await run('T4 创建老师 B 双书老师：无简介时卡片显示 2 本书与两个书名', async () => {
      const r = await cdp.page(V13_HELPERS + `
        await v13OpenNewTeacher();
        await fill($('#teacher-form-name'), ${JSON.stringify(TEACHER_B)});
        for (const name of [${JSON.stringify(BOOK_AI)}, ${JSON.stringify(BOOK_WRITE)}]) {
          const b = await v13Wait(() => { const x = v13BookOption(name); return x && !x.disabled ? x : false; }, 8000, '书单选项缺少 ' + name, () => ({ books: $$('#teacher-form-books .teacher-book-option strong').map(e => e.innerText.trim()) }));
          b.click();
          await v13Wait(() => v13BookOption(name).classList.contains('selected'), 6000, name + ' 未选中', () => ({ selected: v13SelectedBooks() }));
        }
        await v13Wait(() => JSON.stringify(v13SelectedBooks()) === JSON.stringify([${JSON.stringify(BOOK_AI)}, ${JSON.stringify(BOOK_WRITE)}]), 6000, '老师 B 书单选择应为 AI 素养+表达与写作', () => ({ selected: v13SelectedBooks() }));
        const before = v13FormSnap();
        const toast = await v13SaveTeacherAndWaitClosed();
        await v13Wait(() => !!v13TeacherCard(${JSON.stringify(TEACHER_B)}), 12000, '保存后老师 B 卡片未出现', () => ({ cards: $$('#teachers-section .teacher-card').map(c => (c.innerText || '').replace(/\\s+/g, ' ').trim()) }));
        return { before, toast, card: v13TeacherCardData(${JSON.stringify(TEACHER_B)}), cards: $$('#teachers-section .teacher-card').length };
      `);
      assert(JSON.stringify(r.before.selected) === JSON.stringify([BOOK_AI, BOOK_WRITE]), 'T4 表单书单选择不符: ' + JSON.stringify(r.before.selected));
      assert(r.card.name === TEACHER_B && r.card.sub === '2 本书', 'T4 老师 B 卡片应显示 2 本书，实际=' + JSON.stringify({ name: r.card.name, sub: r.card.sub, text: r.card.text }));
      assert(r.card.chips.length === 2 && r.card.chips.some(c => c.includes(BOOK_AI)) && r.card.chips.some(c => c.includes(BOOK_WRITE)), 'T4 老师 B 卡片应显示两个书名，实际=' + JSON.stringify(r.card.chips));
      assert(r.cards === 2, 'T4 应共有 2 位老师，实际=' + r.cards);
      const st = await waitState(s => (s.teachers || []).length === 2 && s.teachers.some(t => t.name === TEACHER_B && t.knowledgeBaseIds.length === 2), 'T4 状态出现老师 B');
      const b = st.teachers.find(t => t.name === TEACHER_B);
      const a = st.teachers.find(t => t.name === TEACHER_A);
      teacherBId = b.id;
      assert(JSON.stringify(b.knowledgeBaseIds) === JSON.stringify([kbAiId, kbWriteId]), 'T4 老师 B knowledgeBaseIds 应含两本书，实际=' + JSON.stringify(b.knowledgeBaseIds));
      assert(JSON.stringify(a.knowledgeBaseIds) === JSON.stringify([kbLearnId]), 'T4 老师 A 书单不应被改动，实际=' + JSON.stringify(a.knowledgeBaseIds));
      return { teacherId: b.id, teacherCount: st.teachers.length, kbIds: b.knowledgeBaseIds.length, cardSub: r.card.sub, cardChips: r.card.chips };
    });

    // ---------- T5 ----------
    await run('T5 用 UI 添加 V13 Mock（OpenAI 兼容，获取模型/API 测试/保存）', async () => {
      const r = await cdp.page(V13_HELPERS + `
        await nav('我的');
        await v13Wait(() => txt('h1') === '我的' && !!findBtn('添加'), 12000, '设置页未加载', v13Dom);
        clickBtn('添加');
        await v13Wait(() => v13Sheet() && v13SheetTitle() === '添加 AI 模型', 12000, '添加模型弹层未出现', v13Dom);
        await fill($('#provider-name-input'), 'V13 Mock');
        await fill($('#provider-key-input'), ${JSON.stringify(DUMMY_KEY)});
        await fill($('#provider-url-input'), 'http://127.0.0.1:8787/v1');
        const fetchBtn = await v13Wait(() => { const b = $('#provider-fetch-models-btn'); return b && !b.disabled ? b : false; }, 10000, '获取模型按钮不可用', () => ({ name: $('#provider-name-input') ? $('#provider-name-input').value : null, url: $('#provider-url-input') ? $('#provider-url-input').value : null, fetchDisabled: $('#provider-fetch-models-btn') ? $('#provider-fetch-models-btn').disabled : null, error: txt('.inline-message.error') }));
        fetchBtn.click();
        let fetchErr = false;
        await v13Wait(() => {
          if ($$('#provider-model-options .model-option').length > 0) return true;
          const err = $('.inline-message.error');
          const b = $('#provider-fetch-models-btn');
          if (err && b && !b.disabled && (b.innerText || '').trim() === '获取模型') { fetchErr = true; return true; }
          return false;
        }, 15000, '获取模型未返回选项', () => ({ error: txt('.inline-message.error'), options: $$('#provider-model-options .model-option').map(b => (b.innerText || '').trim()) }));
        if (fetchErr) throw new Error('获取模型失败 error=' + JSON.stringify(txt('.inline-message.error')));
        const options = $$('#provider-model-options .model-option').map(b => (b.innerText || '').trim());
        const wanted = $$('#provider-model-options .model-option').find(b => (b.innerText || '').trim() === 'zhiyu-mock');
        if (!wanted) throw new Error('模型列表缺少 zhiyu-mock | 实际=' + JSON.stringify(options));
        wanted.click();
        await v13Wait(() => { const input = $('#provider-model-input'); const sel = $$('#provider-model-options .model-option').find(b => (b.innerText || '').trim() === 'zhiyu-mock'); return input && input.value === 'zhiyu-mock' && sel && sel.classList.contains('selected'); }, 8000, '选择模型后输入框/选中态未更新', () => ({ value: $('#provider-model-input') ? $('#provider-model-input').value : null, selected: $$('#provider-model-options .model-option.selected').map(b => (b.innerText || '').trim()) }));
        const testBtn = await v13Wait(() => { const b = $('#provider-test-btn'); return b && !b.disabled ? b : false; }, 8000, 'API 测试按钮不可用', () => ({ disabled: $('#provider-test-btn') ? $('#provider-test-btn').disabled : null, text: txt('#provider-test-btn') }));
        testBtn.click();
        let testErr = false;
        await v13Wait(() => {
          const ok = $('.inline-message.success');
          if (ok && (ok.innerText || '').includes('连接成功')) return true;
          const err = $('.inline-message.error');
          const b = $('#provider-test-btn');
          if (err && b && !b.disabled && (b.innerText || '').trim() === 'API 测试') { testErr = true; return true; }
          return false;
        }, 15000, 'API 测试未出现成功提示', () => ({ success: txt('.inline-message.success'), error: txt('.inline-message.error'), testText: txt('#provider-test-btn') }));
        if (testErr) throw new Error('API 测试失败 error=' + JSON.stringify(txt('.inline-message.error')));
        const testMsg = txt('.inline-message.success');
        const saveBtn = await v13Wait(() => { const b = $('#provider-save-btn'); return b && !b.disabled ? b : false; }, 8000, '保存按钮不可用', () => ({ disabled: $('#provider-save-btn') ? $('#provider-save-btn').disabled : null, error: txt('.inline-message.error') }));
        saveBtn.click();
        await v13Wait(() => { const t = $('.toast.show'); return t && (t.innerText || '').includes('已保存'); }, 15000, '保存模型后未出现已保存 toast', () => ({ toast: txt('.toast.show'), error: txt('.inline-message.error'), sheet: !!$('.sheet') }));
        await v13Wait(() => !$('.sheet') && $$('.provider-row').length === 1, 12000, '保存后模型行未出现', () => ({ sheet: !!$('.sheet'), rows: $$('.provider-row').map(r => (r.innerText || '').replace(/\\s+/g, ' ').trim()), error: txt('.inline-message.error') }));
        return { testMsg, toast: txt('.toast.show'), rows: $$('.provider-row').map(r => (r.innerText || '').replace(/\\s+/g, ' ').trim()) };
      `);
      assert((r.testMsg || '').includes('连接成功'), 'T5 API 测试未显示连接成功: ' + JSON.stringify(r.testMsg));
      assert((r.toast || '').includes('已保存'), 'T5 保存 toast 不符: ' + JSON.stringify(r.toast));
      assert(r.rows.length === 1 && r.rows[0].includes('V13 Mock') && r.rows[0].includes('zhiyu-mock') && r.rows[0].includes('已配置'), 'T5 模型行内容不符: ' + JSON.stringify(r.rows));
      const st = await waitState(s => (s.providers || []).length === 1 && s.providers.some(p => p.name === 'V13 Mock' && p.kind === 'openai' && p.baseUrl === 'http://127.0.0.1:8787/v1' && p.model === 'zhiyu-mock'), 'T5 状态出现 V13 Mock');
      assert(!JSON.stringify(st).includes(DUMMY_KEY), 'T5 状态文件不应包含 dummy key');
      return { testMsg: r.testMsg, toast: r.toast, row: r.rows[0].slice(0, 120), providerCount: st.providers.length, dummyKeyInState: false };
    });

    // ---------- T6 ----------
    await run('T6 从老师 A 卡片进入新建对话：预选 A、只读书单 1 本且无 .kb-option、欢迎语正确', async () => {
      const r = await cdp.page(V13_HELPERS + `
        await nav('对话');
        await v13WaitHome();
        await v13Wait(() => !!v13TeacherCard(${JSON.stringify(TEACHER_A)}), 10000, '老师 A 卡片未出现', () => ({ cards: $$('#teachers-section .teacher-card').map(c => (c.innerText || '').replace(/\\s+/g, ' ').trim()) }));
        const opened = await v13OpenNewChatForTeacher(${JSON.stringify(TEACHER_A)});
        const setup = v13SetupSnap();
        await v13CreateChatFromSetup();
        const chat = v13ChatMeta();
        return { startLabel: opened.label, setup, chat };
      `);
      const s = r.setup, c = r.chat;
      assert(r.startLabel === '用 ' + TEACHER_A + ' 开始新对话', 'T6 卡片开始按钮 aria-label 不符: ' + JSON.stringify(r.startLabel));
      assert(s.title === '新建对话' && s.selectedTeachers.includes('setup-teacher-' + teacherAId) && !s.selectedTeachers.includes('setup-teacher-none'), 'T6 新建对话弹层未预选老师 A，实际=' + JSON.stringify(s.selectedTeachers));
      assert(s.kbOptionCount === 0, 'T6 预选老师时不应出现 .kb-option，实际=' + s.kbOptionCount);
      assert(JSON.stringify(s.readonlyLabels) === JSON.stringify([BOOK_LEARN]), 'T6 只读书单应仅为学习方法，实际=' + JSON.stringify(s.readonlyLabels));
      assert(s.teacherOptions.some(o => o.id === 'setup-teacher-' + teacherAId && o.text.includes('费曼老师') && o.text.includes('书单 1 本')), 'T6 老师 A 选项应显示「书单 1 本」，实际=' + JSON.stringify(s.teacherOptions));
      assert(s.providerOptions.length === 1 && s.providerOptions[0].selected && s.providerOptions[0].text.includes('V13 Mock'), 'T6 AI 选项应为已选中的 V13 Mock，实际=' + JSON.stringify(s.providerOptions));
      assert(s.startLabel === '开始对话' && s.startDisabled === false, 'T6 开始对话按钮状态不符: ' + JSON.stringify({ label: s.startLabel, disabled: s.startDisabled }));
      assert(c.teacherChip && c.teacherChip.includes(TEACHER_A), 'T6 激活对话缺少 #chat-teacher-chip「费曼老师」，实际=' + JSON.stringify(c.teacherChip));
      assert(c.aiChip && c.aiChip.includes('V13 Mock'), 'T6 激活对话 #chat-ai-chip 不符，实际=' + JSON.stringify(c.aiChip));
      assert(c.refs.length === 1 && c.refs[0].includes(BOOK_LEARN) && !c.refs.some(x => x.includes(BOOK_AI) || x.includes(BOOK_WRITE)), 'T6 ref-chip 应仅学习方法，实际=' + JSON.stringify(c.refs));
      assert(c.welcome === '「' + TEACHER_A + '」老师准备好了', 'T6 欢迎语不符，实际=' + JSON.stringify(c.welcome));
      assert((c.welcomeCopy || '').includes('《' + BOOK_LEARN + '》'), 'T6 欢迎语书单说明不符，实际=' + JSON.stringify(c.welcomeCopy));
      assert(c.errors === 0 && !c.stop && c.inputDisabled === false, 'T6 新对话出现错误/不可输入，实际=' + JSON.stringify({ errors: c.errors, stop: c.stop, inputDisabled: c.inputDisabled }));
      const st = await waitState(st2 => st2.conversations.some(cv => cv.teacherId === teacherAId && cv.messages.length === 0 && String(cv.id) !== a1Id), 'T6 状态出现 A 的新对话');
      const a1 = st.conversations.find(cv => cv.teacherId === teacherAId && cv.messages.length === 0);
      assert(!!a1 && JSON.stringify(a1.knowledgeBaseIds) === JSON.stringify([kbLearnId]) && a1.messages.length === 0, 'T6 新对话状态不符: ' + JSON.stringify(a1 ? { id: a1.id, teacherId: a1.teacherId, kbs: a1.knowledgeBaseIds, msgs: a1.messages.length } : null));
      a1Id = a1.id;
      return { selectedTeacher: s.selectedTeachers[0], readonly: s.readonlyLabels, kbOptionCount: s.kbOptionCount, teacherOption: s.teacherOptions.find(o => o.selected).text, chatTeacher: c.teacherChip.replace(/\\s+/g, ' '), chatAi: c.aiChip.replace(/\\s+/g, ' '), refs: c.refs, welcome: c.welcome, convId: a1Id };
    });

    // ---------- T7 ----------
    await run('T7 老师 A 首次对话发送暗号：状态/引用仅学习方法，mock 首次聊天 marker=1', async () => {
      const before = mockChatLines().length;
      const r = await cdp.page(V13_HELPERS + `
        if (!$('#chat-input')) throw new Error('T7 开始时不在对话界面 | ' + JSON.stringify(v13Dom()));
        await v13SendAndWait('请记住暗号 ${MARKER}，只回复：收到', 1, 1);
        const last = $$('.msg-assistant').pop();
        return { chat: v13ChatMeta(), answer: txt('.markdown-body', last), citationSummary: last && last.querySelector('details.citations') ? txt('summary.citations-title', last.querySelector('details.citations')) : null };
      `);
      const newLines = await waitNewChatLine(before, 'T7 首次聊天请求');
      assert(newLines.length === 1, 'T7 应只新增 1 条聊天请求日志，实际=' + newLines.length);
      const line = newLines[0];
      assert(line.marker === 1, 'T7 首次聊天请求 marker 应为 1（当前问题含 ' + MARKER + '），实际=' + JSON.stringify(line.marker) + ' line=' + line.line);
      assert(r.chat.users === 1 && r.chat.assistants === 1 && r.chat.errors === 0 && !r.chat.stop && !r.chat.streaming, 'T7 UI 消息/状态不符: ' + JSON.stringify({ users: r.chat.users, assistants: r.chat.assistants, errors: r.chat.errors, stop: r.chat.stop, streaming: r.chat.streaming }));
      assert((r.answer || '').includes('本地模拟模型'), 'T7 回答不是 mock 正常回答: ' + JSON.stringify((r.answer || '').slice(0, 80)));
      const st = await waitState(s => { const c = s.conversations.find(x => x.id === a1Id); return c && c.messages.length === 2; }, 'T7 A1 消息 2 条');
      const conv = st.conversations.find(x => x.id === a1Id);
      assert(conv.teacherId === teacherAId && JSON.stringify(conv.knowledgeBaseIds) === JSON.stringify([kbLearnId]), 'T7 A1 归属/快照不符: ' + JSON.stringify({ teacherId: conv.teacherId, kbs: conv.knowledgeBaseIds }));
      assert(conv.messages[0].role === 'user' && conv.messages[0].content === '请记住暗号 ' + MARKER + '，只回复：收到', 'T7 用户消息内容不符');
      assert(conv.messages[1].role === 'assistant' && !conv.messages[1].isError, 'T7 assistant 消息异常');
      const cits = conv.messages[1].citations || [];
      const names = [...new Set(cits.map(c => c.knowledgeBaseName))];
      assert(cits.length >= 1, 'T7 应至少产生一条引用（问题命中学习方法书单），实际=0');
      assert(cits.every(c => c.knowledgeBaseId === kbLearnId && c.knowledgeBaseName === BOOK_LEARN), 'T7 引用应只来自学习方法，实际=' + JSON.stringify(names));
      assert((conv.messages[1].content || '').includes('本地模拟模型'), 'T7 落盘回答内容不是 mock 回答');
      a1Hash = msgHash(conv.messages);
      return { marker: line.marker, refs: line.refs, messages: conv.messages.length, citationCount: cits.length, citationBooks: names, answerPreview: (r.answer || '').slice(0, 36), messageHash: a1Hash };
    });

    // ---------- T8 ----------
    await run('T8 同一对话追问「请只回复：好的」：历史随请求发送 marker=1，引用仍只来自学习方法', async () => {
      const before = mockChatLines().length;
      const r = await cdp.page(V13_HELPERS + `
        await v13SendAndWait('请只回复：好的', 2, 2);
        const last = $$('.msg-assistant').pop();
        return { chat: v13ChatMeta(), answer: txt('.markdown-body', last), citationCards: last ? $$('details.citations .citation-card', last).map(c => (c.textContent || '').replace(/\\s+/g, ' ').trim()) : [] };
      `);
      const newLines = await waitNewChatLine(before, 'T8 追问聊天请求');
      assert(newLines.length === 1, 'T8 应只新增 1 条聊天请求日志，实际=' + newLines.length);
      const line = newLines[0];
      assert(line.marker === 1, 'T8 同对话追问请求 marker 应为 1（本对话历史含 ' + MARKER + '），实际=' + JSON.stringify(line.marker) + ' line=' + line.line);
      assert(r.chat.users === 2 && r.chat.assistants === 2 && r.chat.errors === 0 && !r.chat.stop && !r.chat.streaming, 'T8 UI 消息/状态不符: ' + JSON.stringify({ users: r.chat.users, assistants: r.chat.assistants, errors: r.chat.errors, stop: r.chat.stop, streaming: r.chat.streaming }));
      assert((r.answer || '').includes('本地模拟模型'), 'T8 回答不是 mock 正常回答: ' + JSON.stringify((r.answer || '').slice(0, 80)));
      assert(r.citationCards.length >= 1 && r.citationCards.every(t => t.includes(BOOK_LEARN) && !t.includes(BOOK_AI) && !t.includes(BOOK_WRITE)), 'T8 UI 引用卡片应只来自学习方法，实际=' + JSON.stringify(r.citationCards.slice(0, 3)));
      const st = await waitState(s => { const c = s.conversations.find(x => x.id === a1Id); return c && c.messages.length === 4; }, 'T8 A1 消息 4 条');
      const conv = st.conversations.find(x => x.id === a1Id);
      assert(conv.messages[2].role === 'user' && conv.messages[2].content === '请只回复：好的', 'T8 第二条用户消息不符: ' + JSON.stringify({ role: conv.messages[2].role, len: conv.messages[2].content.length }));
      assert(conv.messages[3].role === 'assistant' && !conv.messages[3].isError, 'T8 第二条 assistant 消息异常');
      const cits = conv.messages[3].citations || [];
      assert(cits.length >= 1 && cits.every(c => c.knowledgeBaseName === BOOK_LEARN && c.knowledgeBaseId === kbLearnId), 'T8 引用应仍只来自学习方法，实际=' + JSON.stringify(cits.map(c => c.knowledgeBaseName)));
      assert(conv.teacherId === teacherAId && JSON.stringify(conv.knowledgeBaseIds) === JSON.stringify([kbLearnId]), 'T8 A1 归属/快照被改动');
      a1Hash = msgHash(conv.messages);
      return { marker: line.marker, refs: line.refs, messages: conv.messages.length, citationCount: cits.length, citationBooks: [...new Set(cits.map(c => c.knowledgeBaseName))], messageHash: a1Hash };
    });

    // ---------- T9 ----------
    await run('T9 老师 A 再开新对话：旧对话不变、新对话 0 消息、首次请求 marker=0（不继承历史）', async () => {
      const r = await cdp.page(V13_HELPERS + `
        await v13BackToList();
        await v13Wait(() => !!v13TeacherCard(${JSON.stringify(TEACHER_A)}), 8000, '返回列表后老师 A 卡片未出现', v13Dom);
        await v13OpenNewChatForTeacher(${JSON.stringify(TEACHER_A)});
        const setup = v13SetupSnap();
        await v13CreateChatFromSetup();
        return { setup, chat: v13ChatMeta() };
      `);
      assert(r.setup.selectedTeachers.includes('setup-teacher-' + teacherAId) && r.setup.kbOptionCount === 0 && JSON.stringify(r.setup.readonlyLabels) === JSON.stringify([BOOK_LEARN]), 'T9 第二次新建对话设置不符: ' + JSON.stringify(r.setup));
      assert(r.chat.welcome === '「' + TEACHER_A + '」老师准备好了', 'T9 新对话欢迎语不符: ' + JSON.stringify(r.chat.welcome));
      const stBefore = await waitState(s => s.conversations.length === 2 && s.conversations.some(c => c.teacherId === teacherAId && c.messages.length === 0 && c.id !== a1Id), 'T9 创建 A 的第二个对话');
      const a2 = stBefore.conversations.find(c => c.teacherId === teacherAId && c.messages.length === 0 && c.id !== a1Id);
      a2Id = a2.id;
      assert(a2.id !== a1Id, 'T9 新对话 id 应与旧对话不同');
      assert(a2.teacherId === teacherAId && JSON.stringify(a2.knowledgeBaseIds) === JSON.stringify([kbLearnId]) && a2.messages.length === 0, 'T9 新对话初始状态不符: ' + JSON.stringify({ teacherId: a2.teacherId, kbs: a2.knowledgeBaseIds, msgs: a2.messages.length }));
      const a1Before = stBefore.conversations.find(c => c.id === a1Id);
      assert(a1Before.messages.length === 4 && msgHash(a1Before.messages) === a1Hash, 'T9 发送前旧对话 A1 应保持 4 条且内容不变，实际=' + JSON.stringify({ msgs: a1Before.messages.length, hash: msgHash(a1Before.messages) }));
      const before = mockChatLines().length;
      const r2 = await cdp.page(V13_HELPERS + `
        await v13SendAndWait('请只回复：好的', 1, 1);
        const last = $$('.msg-assistant').pop();
        return { chat: v13ChatMeta(), answer: txt('.markdown-body', last) };
      `);
      const newLines = await waitNewChatLine(before, 'T9 新对话首次请求');
      assert(newLines.length === 1, 'T9 应只新增 1 条聊天请求日志，实际=' + newLines.length);
      const line = newLines[0];
      assert(line.marker === 0, 'T9 新对话首次请求 marker 应为 0（不得继承 A1 的 ' + MARKER + ' 历史），实际=' + JSON.stringify(line.marker) + ' line=' + line.line);
      assert(r2.chat.users === 1 && r2.chat.assistants === 1 && r2.chat.errors === 0 && !r2.chat.stop && !r2.chat.streaming, 'T9 UI 消息/状态不符: ' + JSON.stringify({ users: r2.chat.users, assistants: r2.chat.assistants, errors: r2.chat.errors, stop: r2.chat.stop, streaming: r2.chat.streaming }));
      assert((r2.answer || '').includes('本地模拟模型'), 'T9 回答不是 mock 正常回答: ' + JSON.stringify((r2.answer || '').slice(0, 80)));
      const st = await waitState(s => { const c = s.conversations.find(x => x.id === a2Id); return c && c.messages.length === 2; }, 'T9 A2 消息 2 条');
      const a2After = st.conversations.find(c => c.id === a2Id);
      const a1After = st.conversations.find(c => c.id === a1Id);
      assert(a2After.teacherId === teacherAId && JSON.stringify(a2After.knowledgeBaseIds) === JSON.stringify([kbLearnId]) && a2After.messages.length === 2, 'T9 A2 归属/快照/消息数不符: ' + JSON.stringify({ teacherId: a2After.teacherId, kbs: a2After.knowledgeBaseIds, msgs: a2After.messages.length }));
      const cits = a2After.messages[1].citations || [];
      assert(cits.every(c => c.knowledgeBaseName === BOOK_LEARN), 'T9 新对话引用应只来自学习方法，实际=' + JSON.stringify(cits.map(c => c.knowledgeBaseName)));
      assert(a1After.messages.length === 4 && msgHash(a1After.messages) === a1Hash, 'T9 旧对话 A1 消息被改写或丢失，实际=' + JSON.stringify({ msgs: a1After.messages.length, hash: msgHash(a1After.messages), before: a1Hash }));
      a2Hash = msgHash(a2After.messages);
      return { marker: line.marker, refs: line.refs, newConvIdDiffers: a2Id !== a1Id, newMessages: a2After.messages.length, oldMessages: a1After.messages.length, oldUnchanged: true, newCitationCount: cits.length, newCitationBooks: [...new Set(cits.map(c => c.knowledgeBaseName))] };
    });

    // ---------- T10 ----------
    await run('T10 老师 B 新对话：双书只读书单、解答引用两本书、marker=0（无老师 A 暗号历史）', async () => {
      const r = await cdp.page(V13_HELPERS + `
        await v13BackToList();
        await v13Wait(() => !!v13TeacherCard(${JSON.stringify(TEACHER_B)}), 8000, '老师 B 卡片未出现', v13Dom);
        await v13OpenNewChatForTeacher(${JSON.stringify(TEACHER_B)});
        const setup = v13SetupSnap();
        await v13CreateChatFromSetup();
        return { setup, chat: v13ChatMeta() };
      `);
      const s = r.setup;
      assert(s.selectedTeachers.includes('setup-teacher-' + teacherBId) && !s.selectedTeachers.includes('setup-teacher-' + teacherAId), 'T10 新建对话未预选老师 B，实际=' + JSON.stringify(s.selectedTeachers));
      assert(s.kbOptionCount === 0, 'T10 预选老师 B 时不应出现 .kb-option，实际=' + s.kbOptionCount);
      assert(JSON.stringify(s.readonlyLabels) === JSON.stringify([BOOK_AI, BOOK_WRITE]), 'T10 只读书单应为 AI 素养+表达与写作，实际=' + JSON.stringify(s.readonlyLabels));
      assert(r.chat.welcome === '「' + TEACHER_B + '」老师准备好了' && r.chat.teacherChip.includes(TEACHER_B) && r.chat.refs.length === 2, 'T10 B 新对话界面不符: ' + JSON.stringify({ welcome: r.chat.welcome, teacher: r.chat.teacherChip, refs: r.chat.refs }));
      const stBefore = await waitState(st2 => st2.conversations.length === 3 && st2.conversations.some(c => c.teacherId === teacherBId && c.messages.length === 0), 'T10 创建 B 的对话');
      const b1 = stBefore.conversations.find(c => c.teacherId === teacherBId && c.messages.length === 0);
      b1Id = b1.id;
      assert(JSON.stringify(b1.knowledgeBaseIds) === JSON.stringify([kbAiId, kbWriteId]) && b1.messages.length === 0, 'T10 B1 初始快照不符: ' + JSON.stringify(b1.knowledgeBaseIds));
      const before = mockChatLines().length;
      const r2 = await cdp.page(V13_HELPERS + `
        await v13SendAndWait('请比较这两本书的核心观点', 1, 1);
        const last = $$('.msg-assistant').pop();
        const detail = last ? last.querySelector('details.citations') : null;
        return { chat: v13ChatMeta(), answer: txt('.markdown-body', last), citationSummary: detail ? txt('summary.citations-title', detail) : null, citationCards: detail ? $$('.citation-card', detail).map(c => (c.textContent || '').replace(/\\s+/g, ' ').trim()) : [] };
      `);
      const newLines = await waitNewChatLine(before, 'T10 比较问题聊天请求');
      assert(newLines.length === 1, 'T10 应只新增 1 条聊天请求日志，实际=' + newLines.length);
      const line = newLines[0];
      assert(line.marker === 0, 'T10 老师 B 新对话请求 marker 应为 0（不得含老师 A 的 ' + MARKER + '），实际=' + JSON.stringify(line.marker) + ' line=' + line.line);
      assert(line.refs >= 2, 'T10 双书请求 refs 应至少为 2，实际=' + line.refs + ' line=' + line.line);
      assert(r2.chat.users === 1 && r2.chat.assistants === 1 && r2.chat.errors === 0 && !r2.chat.stop && !r2.chat.streaming, 'T10 UI 消息/状态不符: ' + JSON.stringify({ users: r2.chat.users, assistants: r2.chat.assistants, errors: r2.chat.errors, stop: r2.chat.stop, streaming: r2.chat.streaming }));
      assert((r2.answer || '').includes('本地模拟模型'), 'T10 回答不是 mock 正常回答: ' + JSON.stringify((r2.answer || '').slice(0, 80)));
      assert(r2.citationCards.length >= 2 && r2.citationCards.some(t => t.includes(BOOK_AI)) && r2.citationCards.some(t => t.includes(BOOK_WRITE)) && !r2.citationCards.some(t => t.includes(BOOK_LEARN)), 'T10 UI 来源卡片应同时来自两本书且无学习方法，实际=' + JSON.stringify(r2.citationCards));
      const st = await waitState(st2 => { const c = st2.conversations.find(x => x.id === b1Id); return c && c.messages.length === 2; }, 'T10 B1 消息 2 条');
      const b1After = st.conversations.find(c => c.id === b1Id);
      assert(b1After.teacherId === teacherBId && JSON.stringify(b1After.knowledgeBaseIds) === JSON.stringify([kbAiId, kbWriteId]), 'T10 B1 归属/快照不符: ' + JSON.stringify({ teacherId: b1After.teacherId, kbs: b1After.knowledgeBaseIds }));
      const cits = b1After.messages[1].citations || [];
      const names = [...new Set(cits.map(c => c.knowledgeBaseName))];
      assert(names.includes(BOOK_AI) && names.includes(BOOK_WRITE), 'T10 回答 citations.knowledgeBaseName 应同时包含 AI 素养 与 表达与写作，实际=' + JSON.stringify(names));
      assert(cits.every(c => c.knowledgeBaseId === kbAiId || c.knowledgeBaseId === kbWriteId), 'T10 citations 出现了书单外来源，实际=' + JSON.stringify(cits.map(c => c.knowledgeBaseName)));
      assert((b1After.messages[0].content || '') === '请比较这两本书的核心观点' && b1After.messages[1].role === 'assistant' && !b1After.messages[1].isError, 'T10 B1 消息内容/角色不符');
      b1Hash = msgHash(b1After.messages);
      return { marker: line.marker, refs: line.refs, citationBooks: names, citationCount: cits.length, uiCitationCards: r2.citationCards.length, messages: b1After.messages.length };
    });

    // ---------- T11 ----------
    await run('T11 编辑老师 B 只留《AI 素养》：旧对话仍 2 本快照+提示，新对话 1 本，旧对话未改', async () => {
      const r = await cdp.page(V13_HELPERS + `
        // 当前在老师 B 旧对话（b1）中：通过 #chat-teacher-chip 打开编辑老师。
        await v13Wait(() => !!$('#chat-teacher-chip') && txt('#chat-teacher-chip').includes(${JSON.stringify(TEACHER_B)}), 8000, 'T11 应在老师 B 旧对话中', () => v13ChatMeta());
        const chipLabel = $('#chat-teacher-chip').getAttribute('aria-label');
        $('#chat-teacher-chip').click();
        await v13Wait(() => v13Sheet() && v13SheetTitle() === '编辑老师', 10000, '点击老师 chip 未打开编辑老师', v13Dom);
        const before = v13FormSnap();
        const writeOpt = v13BookOption(${JSON.stringify(BOOK_WRITE)});
        if (!writeOpt) throw new Error('编辑老师 B 表单缺少 表达与写作');
        if (!writeOpt.classList.contains('selected')) throw new Error('表达与写作原本应为已选，实际=' + JSON.stringify(v13SelectedBooks()));
        writeOpt.click();
        await v13Wait(() => !v13BookOption(${JSON.stringify(BOOK_WRITE)}).classList.contains('selected') && JSON.stringify(v13SelectedBooks()) === JSON.stringify([${JSON.stringify(BOOK_AI)}]), 6000, '取消表达与写作后选择不符', () => ({ selected: v13SelectedBooks() }));
        const editSnap = v13FormSnap();
        const toast = await v13SaveTeacherAndWaitClosed();
        await v13Wait(() => { const h = txt('.snapshot-hint'); return h && h.includes('老师的新书单在新对话生效'); }, 10000, '旧 B 对话未显示快照提示', () => ({ chat: v13ChatMeta(), body: (document.body.innerText || '').slice(0, 300) }));
        const oldChat = v13ChatMeta();
        await v13BackToList();
        const cardAfter = v13TeacherCardData(${JSON.stringify(TEACHER_B)});
        await v13OpenNewChatForTeacher(${JSON.stringify(TEACHER_B)});
        const setup = v13SetupSnap();
        await v13CreateChatFromSetup();
        return { chipLabel, before, editSnap, toast, oldChat, cardAfter, setup, newChat: v13ChatMeta() };
      `);
      assert(r.chipLabel === '编辑老师 ' + TEACHER_B, 'T11 老师 chip aria-label 不符: ' + JSON.stringify(r.chipLabel));
      assert(r.before.name === TEACHER_B && JSON.stringify(r.before.selected) === JSON.stringify([BOOK_AI, BOOK_WRITE]), 'T11 编辑表单初始值不符: ' + JSON.stringify({ name: r.before.name, selected: r.before.selected }));
      assert(JSON.stringify(r.editSnap.selected) === JSON.stringify([BOOK_AI]), 'T11 取消表达与写作后应只剩 AI 素养，实际=' + JSON.stringify(r.editSnap.selected));
      assert(r.oldChat.hints.some(h => h.includes('本对话使用创建时的书单；老师的新书单在新对话生效')), 'T11 旧 B 对话快照提示文案不符: ' + JSON.stringify(r.oldChat.hints));
      assert(r.oldChat.teacherChip.includes(TEACHER_B) && r.oldChat.refs.length === 2 && r.oldChat.refs.some(x => x.includes(BOOK_AI)) && r.oldChat.refs.some(x => x.includes(BOOK_WRITE)), 'T11 旧 B 对话界面仍应显示老师和 2 本快照，实际=' + JSON.stringify({ teacher: r.oldChat.teacherChip, refs: r.oldChat.refs }));
      assert(r.oldChat.users === 1 && r.oldChat.assistants === 1, 'T11 旧 B 对话 UI 消息数应保持 2，实际=' + JSON.stringify({ users: r.oldChat.users, assistants: r.oldChat.assistants }));
      assert(r.cardAfter && r.cardAfter.sub === '1 本书' && r.cardAfter.chips.length === 1 && r.cardAfter.chips[0].includes(BOOK_AI), 'T11 老师 B 卡片应显示 1 本书且仅 AI 素养，实际=' + JSON.stringify(r.cardAfter));
      assert(r.setup.selectedTeachers.includes('setup-teacher-' + teacherBId) && r.setup.kbOptionCount === 0 && JSON.stringify(r.setup.readonlyLabels) === JSON.stringify([BOOK_AI]), 'T11 老师 B 新对话设置应只读仅 AI 素养，实际=' + JSON.stringify(r.setup));
      assert(r.newChat.welcome === '「' + TEACHER_B + '」老师准备好了' && r.newChat.refs.length === 1 && r.newChat.refs[0].includes(BOOK_AI), 'T11 老师 B 新对话界面不符: ' + JSON.stringify({ welcome: r.newChat.welcome, refs: r.newChat.refs }));
      const st = await waitState(s => { const t = (s.teachers || []).find(x => x.id === teacherBId); return t && JSON.stringify(t.knowledgeBaseIds) === JSON.stringify([kbAiId]) && s.conversations.length === 4; }, 'T11 老师 B 只保留 AI 素养且新对话已创建');
      const tB = st.teachers.find(t => t.id === teacherBId);
      assert(st.teachers.length === 2 && tB.name === TEACHER_B && JSON.stringify(tB.knowledgeBaseIds) === JSON.stringify([kbAiId]), 'T11 老师 B 状态书单不符: ' + JSON.stringify({ count: st.teachers.length, kbs: tB && tB.knowledgeBaseIds }));
      const oldB1 = st.conversations.find(c => c.id === b1Id);
      assert(oldB1 && oldB1.teacherId === teacherBId && JSON.stringify(oldB1.knowledgeBaseIds) === JSON.stringify([kbAiId, kbWriteId]) && oldB1.messages.length === 2, 'T11 旧 B 对话应仍为老师 B / 2 本快照 / 2 条消息，实际=' + JSON.stringify({ teacherId: oldB1 && oldB1.teacherId, kbs: oldB1 && oldB1.knowledgeBaseIds, msgs: oldB1 && oldB1.messages.length }));
      assert(msgHash(oldB1.messages) === b1Hash, 'T11 旧 B 对话消息内容被改写');
      const b2 = st.conversations.find(c => c.teacherId === teacherBId && c.id !== b1Id && c.messages.length === 0);
      assert(!!b2, 'T11 未找到老师 B 的新对话（0 消息）');
      b2Id = b2.id;
      assert(JSON.stringify(b2.knowledgeBaseIds) === JSON.stringify([kbAiId]), 'T11 老师 B 新对话快照应仅 AI 素养，实际=' + JSON.stringify(b2.knowledgeBaseIds));
      assert(b2.id !== b1Id && b2.messages.length === 0, 'T11 新对话应 id 不同且 0 消息');
      return { teacherCurrentBooks: tB.knowledgeBaseIds.length, oldSnapshotBooks: oldB1.knowledgeBaseIds.length, newSnapshotBooks: b2.knowledgeBaseIds.length, oldMessages: oldB1.messages.length, snapshotHintShown: true, oldHashUnchanged: true, newConvId: b2.id };
    });

    // ---------- T12 ----------
    await run('T12 删除老师 A：卡片/状态移除，两个旧对话转通用且保留消息与书单快照', async () => {
      const r = await cdp.page(V13_HELPERS + `
        await v13BackToList();
        await v13Wait(() => !!v13TeacherCard(${JSON.stringify(TEACHER_A)}), 8000, '返回列表后老师 A 卡片未出现', v13Dom);
        const card = v13TeacherCard(${JSON.stringify(TEACHER_A)});
        const edit = card.querySelector('button.teacher-edit-btn');
        if (!edit) throw new Error('老师 A 卡片缺少编辑按钮');
        if (edit.getAttribute('aria-label') !== '编辑老师 ' + ${JSON.stringify(TEACHER_A)}) throw new Error('老师 A 编辑按钮 aria-label 不符: ' + edit.getAttribute('aria-label'));
        edit.click();
        await v13Wait(() => v13Sheet() && v13SheetTitle() === '编辑老师', 10000, '老师 A 编辑弹层未出现', v13Dom);
        const editSnap = v13FormSnap();
        const del = $('#teacher-form-delete');
        if (!del) throw new Error('编辑老师 A 缺少 #teacher-form-delete');
        if (del.disabled) throw new Error('#teacher-form-delete 不可用');
        del.click();
        await v13Wait(() => !!$('.confirm-dialog'), 8000, '点击删除老师未出现确认框', v13Dom);
        const confirm = $('.confirm-dialog');
        const confirmData = { title: txt('h3', confirm), message: (txt('p', confirm) || '').replace(/\\s+/g, ' '), buttons: $$('button', confirm).map(b => (b.innerText || '').trim()) };
        const ok = $$('button', confirm).find(b => (b.innerText || '').trim() === '确认删除');
        if (!ok) throw new Error('删除确认框缺少「确认删除」按钮，实际=' + JSON.stringify(confirmData.buttons));
        ok.click();
        await v13Wait(() => !$('.confirm-dialog') && !$('.sheet') && !v13TeacherCard(${JSON.stringify(TEACHER_A)}), 15000, '确认删除后老师 A 卡片/弹层未消失', () => ({ ...v13Dom(), cards: $$('#teachers-section .teacher-card').map(c => (c.innerText || '').replace(/\\s+/g, ' ').trim()) }));
        const remainingTeachers = $$('#teachers-section .teacher-card .teacher-card-title strong').map(e => e.innerText.trim());
        return { editSnap, confirmData, remainingTeachers, toast: txt('.toast.show') };
      `);
      assert(r.editSnap.name === TEACHER_A && JSON.stringify(r.editSnap.selected) === JSON.stringify([BOOK_LEARN]), 'T12 删除前编辑表单不符: ' + JSON.stringify({ name: r.editSnap.name, selected: r.editSnap.selected }));
      assert(r.confirmData.title.includes(TEACHER_A) && r.confirmData.message.includes('普通对话') && r.confirmData.buttons.includes('确认删除'), 'T12 删除确认框文案/按钮不符: ' + JSON.stringify(r.confirmData));
      assert(JSON.stringify(r.remainingTeachers) === JSON.stringify([TEACHER_B]), 'T12 删除后卡片应只剩老师 B，实际=' + JSON.stringify(r.remainingTeachers));
      const st = await waitState(s => (s.teachers || []).length === 1 && !s.teachers.some(t => t.id === teacherAId) && s.conversations.filter(c => c.id === a1Id || c.id === a2Id).every(c => c.teacherId === ''), 'T12 删除老师 A 后状态');
      assert(st.teachers.length === 1 && st.teachers[0].id === teacherBId && st.teachers[0].name === TEACHER_B && JSON.stringify(st.teachers[0].knowledgeBaseIds) === JSON.stringify([kbAiId]), 'T12 剩余老师应为 B（仅 AI 素养），实际=' + JSON.stringify(st.teachers.map(t => ({ id: t.id, name: t.name, kbs: t.knowledgeBaseIds }))));
      const a1 = st.conversations.find(c => c.id === a1Id), a2 = st.conversations.find(c => c.id === a2Id);
      assert(!!a1 && !!a2, 'T12 老师 A 的两个旧对话不应被删除');
      assert(a1.teacherId === '' && a2.teacherId === '', 'T12 老师 A 旧对话 teacherId 应置空，实际=' + JSON.stringify({ a1: a1.teacherId, a2: a2.teacherId }));
      assert(a1.messages.length === 4 && a2.messages.length === 2, 'T12 老师 A 旧对话消息数应保持 4/2，实际=' + JSON.stringify({ a1: a1.messages.length, a2: a2.messages.length }));
      assert(JSON.stringify(a1.knowledgeBaseIds) === JSON.stringify([kbLearnId]) && JSON.stringify(a2.knowledgeBaseIds) === JSON.stringify([kbLearnId]), 'T12 老师 A 旧对话书单快照应保留，实际=' + JSON.stringify({ a1: a1.knowledgeBaseIds, a2: a2.knowledgeBaseIds }));
      assert(msgHash(a1.messages) === a1Hash && msgHash(a2.messages) === a2Hash, 'T12 老师 A 旧对话消息内容被改写');
      assert(st.settings.lastTeacherId !== teacherAId, 'T12 LastTeacherId 不应再指向已删除的老师 A');
      const b1 = st.conversations.find(c => c.id === b1Id), b2 = st.conversations.find(c => c.id === b2Id);
      assert(b1.teacherId === teacherBId && b2.teacherId === teacherBId, 'T12 老师 B 对话归属不应受影响');
      // 打开老师 A 的旧对话 A1（4 条消息），应显示通用对话形态。
      const a1Title = a1.title;
      const r2 = await cdp.page(V13_HELPERS + `
        await v13OpenConversationByTitle(${JSON.stringify(a1Title)});
        await v13Wait(() => $$('.msg-assistant').length === 2 && $$('.msg-user').length === 2 && !$('.boot-screen'), 10000, '旧 A 对话消息未渲染', () => v13ChatMeta());
        const m = v13ChatMeta();
        m.convCards = v13ConversationCards();
        return m;
      `);
      assert(!r2.teacherChip && !r2.teacherChipLabel, 'T12 老师 A 旧对话不应再有 #chat-teacher-chip，实际=' + JSON.stringify(r2.teacherChip));
      const kbChip = r2.chips.find(c => c.label === '选择引用的知识库');
      assert(!!kbChip && kbChip.text.includes('知识库引用'), 'T12 旧 A 对话应显示通用「知识库引用」chip，实际=' + JSON.stringify(r2.chips));
      assert(r2.chips.some(c => c.label === '更换 AI 模型'), 'T12 旧 A 对话应保留 AI chip，实际=' + JSON.stringify(r2.chips));
      assert(r2.refs.length === 1 && r2.refs[0].includes(BOOK_LEARN), 'T12 旧 A 对话应仍显示书单快照 学习方法，实际=' + JSON.stringify(r2.refs));
      assert(r2.users === 2 && r2.assistants === 2 && r2.errors === 0, 'T12 旧 A 对话 UI 消息/错误不符: ' + JSON.stringify({ users: r2.users, assistants: r2.assistants, errors: r2.errors }));
      assert(r2.hints.length === 0, 'T12 通用化后的旧 A 对话不应显示老师快照提示，实际=' + JSON.stringify(r2.hints));
      return { removed: true, remainingTeachers: r.remainingTeachers, teacherCount: st.teachers.length, aConversations: 2, aGeneral: 2, a1Messages: a1.messages.length, a2Messages: a2.messages.length, a1SnapshotBooks: a1.knowledgeBaseIds.length, a2SnapshotBooks: a2.knowledgeBaseIds.length, a1HashUnchanged: true, uiNoTeacherChip: true, uiGeneralKbChip: !!kbChip, uiMessages: { users: r2.users, assistants: r2.assistants }, lastTeacherIdCleared: st.settings.lastTeacherId !== teacherAId };
    });

    // ---------- T13：强制停止并重启，重新连接 ----------
    await run('T13 强制停止并重启：老师 B、旧/新快照、删除 A 后的普通对话与状态无 key/secret 均保持', async () => {
      if (cdp) { cdp.close(); cdp = null; }
      const out = runNodeTool('tools/restart-and-wait.js', 'restart');
      const ready = String(out).trim().split(/\r?\n/).filter(Boolean).slice(-1)[0] || '';
      log('[restart] ' + ready.slice(0, 200));
      assert(ready.includes('APP_READY'), 'T13 restart-and-wait 未输出 APP_READY: ' + ready.slice(0, 200));
      // 重启后等待应用完成读取/规范化并落盘。
      const st = await waitState(s => (s.teachers || []).length === 1 && (s.conversations || []).length === 4 && (s.providers || []).length === 1, 'T13 重启后状态恢复');
      assert(st.schemaVersion === 3, 'T13 schemaVersion 应为 3，实际=' + st.schemaVersion);
      const tB = st.teachers[0];
      assert(tB.id === teacherBId && tB.name === TEACHER_B && JSON.stringify(tB.knowledgeBaseIds) === JSON.stringify([kbAiId]), 'T13 老师 B 未正确恢复: ' + JSON.stringify({ id: tB.id, name: tB.name, kbs: tB.knowledgeBaseIds }));
      assert(!st.teachers.some(t => t.id === teacherAId || t.name === TEACHER_A), 'T13 已删除的老师 A 重启后不应复活');
      const conv = id => st.conversations.find(c => c.id === id) || null;
      const a1 = conv(a1Id), a2 = conv(a2Id), b1 = conv(b1Id), b2 = conv(b2Id);
      assert(!!a1 && !!a2 && !!b1 && !!b2, 'T13 重启后对话丢失: ' + JSON.stringify(st.conversations.map(c => ({ id: c.id, title: c.title }))));
      assert(a1.teacherId === '' && a2.teacherId === '' && a1.knowledgeBaseIds.length === 1 && a2.knowledgeBaseIds.length === 1, 'T13 老师 A 旧对话应为普通对话且保留 1 本书快照，实际=' + JSON.stringify({ a1: { teacherId: a1.teacherId, kbs: a1.knowledgeBaseIds }, a2: { teacherId: a2.teacherId, kbs: a2.knowledgeBaseIds } }));
      assert(JSON.stringify(a1.knowledgeBaseIds) === JSON.stringify([kbLearnId]) && JSON.stringify(a2.knowledgeBaseIds) === JSON.stringify([kbLearnId]), 'T13 A 旧对话快照应保留学习方法');
      assert(a1.messages.length === 4 && a2.messages.length === 2, 'T13 A 旧对话消息数应保持 4/2，实际=' + JSON.stringify({ a1: a1.messages.length, a2: a2.messages.length }));
      assert(msgHash(a1.messages) === a1Hash && msgHash(a2.messages) === a2Hash, 'T13 A 旧对话消息内容未保持');
      assert(b1.teacherId === teacherBId && JSON.stringify(b1.knowledgeBaseIds) === JSON.stringify([kbAiId, kbWriteId]) && b1.messages.length === 2, 'T13 B 旧对话应保持老师 B/2 本快照/2 条消息，实际=' + JSON.stringify({ teacherId: b1.teacherId, kbs: b1.knowledgeBaseIds, msgs: b1.messages.length }));
      assert(b2.teacherId === teacherBId && JSON.stringify(b2.knowledgeBaseIds) === JSON.stringify([kbAiId]) && b2.messages.length === 0, 'T13 B 新对话应保持老师 B/1 本快照/0 条消息，实际=' + JSON.stringify({ teacherId: b2.teacherId, kbs: b2.knowledgeBaseIds, msgs: b2.messages.length }));
      assert(msgHash(b1.messages) === b1Hash, 'T13 B 旧对话消息内容未保持');
      assert(st.providers.length === 1 && st.providers[0].name === 'V13 Mock' && st.knowledgeBases.length === 3, 'T13 模型或知识库丢失');
      assert(st.settings.lastTeacherId !== teacherAId, 'T13 LastTeacherId 不应指向已删除的老师 A');
      // 状态文件不包含 key/secret 字段或 dummy key。
      const raw = readStateRaw();
      const suspicious = findSuspiciousKeys(st);
      assert(suspicious.length === 0, 'T13 状态文件出现 key/secret 类字段: ' + JSON.stringify(suspicious));
      assert(!String(raw).includes(DUMMY_KEY), 'T13 状态文件不应出现 dummy key');
      // 重启后的真实 UI：老师卡片、对话列表形态、旧 B 快照提示、旧 A 通用对话。
      cdp = await connect();
      const ui = await cdp.page(V13_HELPERS + `
        await nav('对话');
        await v13WaitHome();
        await v13Wait(() => $$('#teachers-section .teacher-card').length === 1 && $$('.conv-card').length === 4, 12000, '重启后老师/对话列表未加载', () => ({ cards: $$('#teachers-section .teacher-card').map(c => (c.innerText || '').replace(/\\s+/g, ' ').trim()), convs: v13ConversationCards() }));
        const cards = $$('#teachers-section .teacher-card').map(c => ({ id: c.id, name: ((c.querySelector('.teacher-card-title strong') || {}).innerText || '').trim(), text: (c.innerText || '').replace(/\\s+/g, ' ').trim() }));
        const convs = v13ConversationCards();
        return { cards, convs };
      `);
      assert(ui.cards.length === 1 && ui.cards[0].name === TEACHER_B && ui.cards[0].id === 'teacher-card-' + teacherBId, 'T13 重启后老师区应仅剩双书老师，实际=' + JSON.stringify(ui.cards));
      assert(ui.convs.length === 4, 'T13 重启后对话列表应有 4 个，实际=' + ui.convs.length);
      const cardByTitle = title => ui.convs.find(c => c.title === title);
      const cA1 = cardByTitle(a1.title), cA2 = cardByTitle(a2.title), cB1 = cardByTitle(b1.title), cB2 = cardByTitle(b2.title);
      assert(!!cA1 && !!cA2 && !!cB1 && !!cB2, 'T13 重启后对话列表缺少预期对话: ' + JSON.stringify(ui.convs.map(c => ({ title: c.title, text: c.text }))));
      assert(cA1.text.includes('引用 1 个知识库') && cA1.count === '4 条' && !cA1.text.includes(TEACHER_A) && !cA1.text.includes(TEACHER_B), 'T13 重启后旧 A1 卡片应为普通对话（引用 1 个知识库、4 条），实际=' + JSON.stringify(cA1));
      assert(cA2.text.includes('引用 1 个知识库') && cA2.count === '2 条' && !cA2.text.includes(TEACHER_A) && !cA2.text.includes(TEACHER_B), 'T13 重启后旧 A2 卡片应为普通对话，实际=' + JSON.stringify(cA2));
      assert(cB1.text.includes(TEACHER_B) && cB1.text.includes('书单 2 本') && cB1.count === '2 条', 'T13 重启后 B 旧对话卡片应显示老师/书单 2 本/2 条，实际=' + JSON.stringify(cB1));
      assert(cB2.text.includes(TEACHER_B) && cB2.text.includes('书单 1 本') && cB2.count === '0 条', 'T13 重启后 B 新对话卡片应显示老师/书单 1 本/0 条，实际=' + JSON.stringify(cB2));
      const ui2 = await cdp.page(V13_HELPERS + `
        await v13OpenConversationByTitle(${JSON.stringify(b1.title)});
        await v13Wait(() => !!$('#chat-teacher-chip') && !!$('.snapshot-hint'), 10000, '重启后旧 B 对话未显示老师/快照提示', () => v13ChatMeta());
        const bOld = v13ChatMeta();
        await v13BackToList();
        await v13OpenConversationByTitle(${JSON.stringify(a1.title)});
        await v13Wait(() => !$('#chat-teacher-chip') && $$('.msg-assistant').length === 2 && $$('.msg-user').length === 2, 10000, '重启后旧 A 对话未以通用形态显示消息', () => v13ChatMeta());
        const aOld = v13ChatMeta();
        await v13BackToList();
        return { bOld, aOld };
      `);
      assert(ui2.bOld.teacherChip.includes(TEACHER_B) && ui2.bOld.hints.some(h => h.includes('老师的新书单在新对话生效')), 'T13 重启后旧 B 对话界面老师/快照提示不符: ' + JSON.stringify({ teacher: ui2.bOld.teacherChip, hints: ui2.bOld.hints }));
      assert(ui2.bOld.refs.length === 2 && ui2.bOld.refs.some(x => x.includes(BOOK_AI)) && ui2.bOld.refs.some(x => x.includes(BOOK_WRITE)) && ui2.bOld.users === 1 && ui2.bOld.assistants === 1, 'T13 重启后旧 B 对话应保持 2 本快照/2 条消息，实际=' + JSON.stringify({ refs: ui2.bOld.refs, users: ui2.bOld.users, assistants: ui2.bOld.assistants }));
      assert(!ui2.aOld.teacherChip && ui2.aOld.chips.some(c => c.label === '选择引用的知识库') && ui2.aOld.refs.length === 1 && ui2.aOld.refs[0].includes(BOOK_LEARN), 'T13 重启后旧 A 对话应为通用形态且保留书单引用，实际=' + JSON.stringify({ teacher: ui2.aOld.teacherChip, chips: ui2.aOld.chips, refs: ui2.aOld.refs }));
      assert(ui2.aOld.users === 2 && ui2.aOld.assistants === 2 && ui2.aOld.errors === 0, 'T13 重启后旧 A 对话消息不符: ' + JSON.stringify({ users: ui2.aOld.users, assistants: ui2.aOld.assistants, errors: ui2.aOld.errors }));
      return { restarted: true, teachers: st.teachers.length, teacher: tB.name, conversations: st.conversations.length, aDeleted: true, aGeneralConversations: 2, bOldSnapshotBooks: b1.knowledgeBaseIds.length, bNewSnapshotBooks: b2.knowledgeBaseIds.length, suspiciousStateKeys: suspicious.length, dummyKeyInState: false, listCards: { bOld: '书单 2 本/2 条', bNew: '书单 1 本/0 条', aOld: '引用 1 个知识库/4 条' } };
    });

    // ---------- T14 ----------
    await run('T14 最终状态计数与落盘校验', async () => {
      const st = await waitState(s => (s.teachers || []).length === 1 && (s.conversations || []).length === 4 && (s.schemaVersion === 3), 'T14 最终状态');
      const conv = id => st.conversations.find(c => c.id === id) || {};
      const a1 = conv(a1Id), a2 = conv(a2Id), b1 = conv(b1Id), b2 = conv(b2Id);
      const aConvs = [a1, a2];
      assert(st.schemaVersion === 3, 'T14 schemaVersion 应为 3，实际=' + st.schemaVersion);
      assert(st.teachers.length === 1 && st.teachers[0].id === teacherBId && st.teachers[0].name === TEACHER_B, 'T14 老师应仅剩 B，实际=' + JSON.stringify(st.teachers.map(t => ({ id: t.id, name: t.name }))));
      assert(JSON.stringify(st.teachers[0].knowledgeBaseIds) === JSON.stringify([kbAiId]), 'T14 老师 B 书单应为 1 本 AI 素养，实际=' + JSON.stringify(st.teachers[0].knowledgeBaseIds));
      assert(st.providers.length === 1 && st.providers[0].name === 'V13 Mock' && st.providers[0].kind === 'openai' && st.providers[0].model === 'zhiyu-mock', 'T14 模型状态不符: ' + JSON.stringify(st.providers));
      assert(st.knowledgeBases.length === 3, 'T14 知识库应仍为 3，实际=' + st.knowledgeBases.length);
      assert(st.conversations.length === 4, 'T14 对话应恰为 4 个，实际=' + st.conversations.length);
      assert(aConvs.every(c => c.teacherId === ''), 'T14 老师 A 的两个对话应转为通用对话（teacherId 为空）');
      assert(a1.messages.length === 4 && a2.messages.length === 2, 'T14 A 对话消息数应为 4/2，实际=' + JSON.stringify({ a1: a1.messages.length, a2: a2.messages.length }));
      assert(aConvs.every(c => JSON.stringify(c.knowledgeBaseIds) === JSON.stringify([kbLearnId])), 'T14 A 对话应保留 1 本书单快照');
      assert(a1.messages.map(m => m.role).join(',') === 'user,assistant,user,assistant' && a2.messages.map(m => m.role).join(',') === 'user,assistant', 'T14 A 对话消息角色序列不符');
      assert(msgHash(a1.messages) === a1Hash && msgHash(a2.messages) === a2Hash, 'T14 A 对话消息内容未保持');
      assert(b1.teacherId === teacherBId && JSON.stringify(b1.knowledgeBaseIds) === JSON.stringify([kbAiId, kbWriteId]) && b1.messages.length === 2, 'T14 B 旧对话状态不符: ' + JSON.stringify({ teacherId: b1.teacherId, kbs: b1.knowledgeBaseIds, msgs: b1.messages.length }));
      assert(b2.teacherId === teacherBId && JSON.stringify(b2.knowledgeBaseIds) === JSON.stringify([kbAiId]) && b2.messages.length === 0, 'T14 B 新对话状态不符: ' + JSON.stringify({ teacherId: b2.teacherId, kbs: b2.knowledgeBaseIds, msgs: b2.messages.length }));
      assert(msgHash(b1.messages) === b1Hash, 'T14 B 旧对话消息内容未保持');
      assert(st.settings.lastTeacherId === teacherBId, 'T14 LastTeacherId 应指向仍存在的老师 B，实际=' + JSON.stringify(st.settings.lastTeacherId));
      const raw = readStateRaw();
      const suspicious = findSuspiciousKeys(st);
      assert(suspicious.length === 0 && !String(raw).includes(DUMMY_KEY), 'T14 状态文件不应有 key/secret 字段或 dummy key');
      const summary = {
        schemaVersion: st.schemaVersion,
        teachers: st.teachers.length,
        teacherBooks: st.teachers[0].knowledgeBaseIds.length,
        providers: st.providers.length,
        knowledgeBases: st.knowledgeBases.length,
        conversations: st.conversations.length,
        aGeneralConversations: aConvs.filter(c => c.teacherId === '').length,
        a1Messages: a1.messages.length,
        a2Messages: a2.messages.length,
        bOldTeacherId: b1.teacherId === teacherBId,
        bOldSnapshotBooks: b1.knowledgeBaseIds.length,
        bOldMessages: b1.messages.length,
        bNewTeacherId: b2.teacherId === teacherBId,
        bNewSnapshotBooks: b2.knowledgeBaseIds.length,
        bNewMessages: b2.messages.length,
        messagesTotal: st.conversations.reduce((n, c) => n + (c.messages || []).length, 0),
        suspiciousStateKeys: suspicious.length,
        dummyKeyInState: false,
        chatRequestsObserved: mockChatLines().length,
        chatMarkers: mockChatLines().map(l => l.marker)
      };
      log('FINAL_STATE ' + JSON.stringify(summary));
      return summary;
    });

    log('V13_TEACHERS_E2E_OK');
  } catch (e) {
    if (fail === 0) { fail++; log('FAIL  setup/aborted  ' + (e && e.stack ? e.stack : e)); }
    else log('ABORTED  ' + (e && e.stack ? e.stack : e));
  } finally {
    if (cdp) { try { cdp.close(); } catch { /* ignore */ } cdp = null; }
    await stopMock();
    log('RESULT PASS=' + pass + ' FAIL=' + fail);
  }
  process.exit(fail > 0 ? 1 : 0);
}

main().catch(async e => {
  log('FATAL ' + (e && e.stack ? e.stack : e));
  await stopMock();
  process.exit(1);
});
