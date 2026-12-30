// 供 E2E 脚本使用的 WebView DevTools 连接与页面内测试助手。
const http = require('http');

const HELPERS = `
const sleep = ms => new Promise(r => setTimeout(r, ms));
const $ = (s, r = document) => r.querySelector(s);
const $$ = (s, r = document) => [...r.querySelectorAll(s)];
const txt = (s, r = document) => { const e = typeof s === 'string' ? $(s, r) : s; return e ? e.innerText.trim() : null; };
const norm = s => (s || '').replace(/\\s+/g, '');
const clickEl = el => { if (!el) throw new Error('click target missing'); el.click(); };
const buttonLabel = b => (b.getAttribute('aria-label') || '') + '|' + (b.innerText || '').trim();
const findBtn = (label, root = document) => $$('button', root).find(b => b.getAttribute('aria-label') === label || (b.innerText || '').trim() === label);
const clickBtn = (label, root = document) => {
  const b = findBtn(label, root);
  if (!b) throw new Error('button not found: ' + label + ' | candidates: ' + $$('button', root).map(buttonLabel).join(' ; ').slice(0, 900));
  if (b.disabled) throw new Error('button disabled: ' + label);
  b.click();
};
const clickBtnReady = async (label, root = document, timeout = 6000) => {
  const start = Date.now();
  let b = null;
  while (Date.now() - start < timeout) {
    b = findBtn(label, root);
    if (b && !b.disabled) { b.click(); return; }
    await sleep(100);
  }
  if (b && b.disabled) throw new Error('button still disabled: ' + label);
  throw new Error('button not found: ' + label);
};
const clickContains = (selector, text, root = document) => {
  const el = $$(selector, root).find(e => (e.innerText || '').includes(text));
  if (!el) throw new Error('element not found: ' + selector + ' ~ ' + text + ' | have: ' + $$(selector, root).map(e => (e.innerText || '').trim().slice(0, 40)).join(' ; ').slice(0, 600));
  if (el.disabled) throw new Error('element disabled: ' + selector + ' ~ ' + text);
  el.click();
};
const fill = async (el, value) => {
  if (!el) throw new Error('fill target missing');
  const proto = el.tagName === 'TEXTAREA' ? HTMLTextAreaElement.prototype : HTMLInputElement.prototype;
  const setter = Object.getOwnPropertyDescriptor(proto, 'value').set;
  setter.call(el, value);
  el.dispatchEvent(new Event('input', { bubbles: true }));
  el.dispatchEvent(new Event('change', { bubbles: true }));
  await sleep(160);
};
const fillBy = async (selector, value, idx = 0) => { const el = $$(selector)[idx]; if (!el) throw new Error('no field for ' + selector + ' #' + idx); await fill(el, value); };
const waitFor = async (fn, timeout = 12000, interval = 150) => {
  const start = Date.now();
  while (Date.now() - start < timeout) {
    let v;
    try { v = await fn(); } catch (e) { v = false; }
    if (v) return v;
    await sleep(interval);
  }
  throw new Error('waitFor timeout (' + timeout + 'ms)');
};
const nav = async (label) => {
  const b = $$('.nav-item').find(x => x.getAttribute('aria-label') === label);
  if (!b) throw new Error('nav not found: ' + label + ' | visible buttons: ' + $$('.bottom-nav button').map(buttonLabel).join(' ; '));
  b.click();
  await sleep(900);
  await waitFor(() => !$('.boot-screen'), 4000, 120);
};
const waitIdle = async (timeout = 30000) => {
  try { await waitFor(() => !!$('.send-btn.stop'), 2500, 80); } catch (e) { /* 可能很快结束或未开始 */ }
  await waitFor(() => !$('.send-btn.stop'), timeout, 120);
  await sleep(300);
};
const sendChat = async (text) => {
  const ta = $('#chat-input');
  if (!ta) throw new Error('no chat input');
  await fill(ta, text);
  await sleep(200);
  const b = $('.send-btn:not(.stop)');
  if (!b || b.disabled) throw new Error('send button unavailable');
  b.click();
  await waitIdle();
  const assistants = $$('.msg-assistant');
  return assistants[assistants.length - 1] || null;
};
`;

function getTargets() {
  return new Promise((resolve, reject) => {
    http.get('http://127.0.0.1:9222/json', res => {
      let data = '';
      res.on('data', c => data += c);
      res.on('end', () => { try { resolve(JSON.parse(data)); } catch (e) { reject(e); } });
    }).on('error', reject);
  });
}

async function connect() {
  const targets = await getTargets();
  const target = targets.find(t => t.type === 'page');
  if (!target) throw new Error('未找到 WebView 页面目标');
  const ws = new WebSocket(target.webSocketDebuggerUrl);
  let nextId = 1;
  const pending = new Map();
  ws.addEventListener('message', ev => {
    const msg = JSON.parse(ev.data);
    if (msg.id && pending.has(msg.id)) {
      const { resolve, reject } = pending.get(msg.id);
      pending.delete(msg.id);
      if (msg.error) reject(new Error(JSON.stringify(msg.error)));
      else resolve(msg.result);
    }
  });
  await new Promise((resolve, reject) => { ws.addEventListener('open', resolve); ws.addEventListener('error', reject); });
  const send = (method, params = {}) => new Promise((resolve, reject) => {
    const id = nextId++;
    pending.set(id, { resolve, reject });
    ws.send(JSON.stringify({ id, method, params }));
  });
  const evaluate = async (expression) => {
    const res = await send('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true, userGesture: true });
    if (res.exceptionDetails) {
      const d = res.exceptionDetails.exception?.description || res.exceptionDetails.text || 'JS exception';
      throw new Error(d);
    }
    return res.result.value;
  };
  const page = async (body) => evaluate(`(async () => { ${HELPERS}\n${body}\n})()`);
  const setFiles = async (selector, files) => {
    const doc = await send('DOM.getDocument', { depth: 1, pierce: false });
    const found = await send('DOM.querySelector', { nodeId: doc.root.nodeId, selector });
    if (!found.nodeId) throw new Error('file input not found: ' + selector);
    await send('DOM.setFileInputFiles', { nodeId: found.nodeId, files });
  };
  const close = () => ws.close();
  return { evaluate, page, close, send, setFiles };
}

module.exports = { connect, HELPERS };
