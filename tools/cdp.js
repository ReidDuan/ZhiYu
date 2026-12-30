// 通过 WebView DevTools 协议在知屿调试版中执行 JavaScript。
// 用法: node tools/cdp.js "<js>"   或   node tools/cdp.js --file path/to/script.js
const http = require('http');
const fs = require('fs');

function getTargets() {
  return new Promise((resolve, reject) => {
    http.get('http://127.0.0.1:9222/json', res => {
      let data = '';
      res.on('data', c => data += c);
      res.on('end', () => { try { resolve(JSON.parse(data)); } catch (e) { reject(e); } });
    }).on('error', reject);
  });
}

async function main() {
  const args = process.argv.slice(2);
  let expression;
  if (args[0] === '--file') expression = fs.readFileSync(args[1], 'utf8');
  else expression = args.join(' ');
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
  try {
    const res = await send('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true, userGesture: true });
    if (res.exceptionDetails) {
      console.error(JSON.stringify(res.exceptionDetails, null, 2));
      process.exitCode = 1;
    } else {
      const v = res.result.value;
      console.log(typeof v === 'string' ? v : JSON.stringify(v, null, 2));
    }
  } finally {
    ws.close();
  }
}

main().catch(e => { console.error(e.stack || e.message); process.exit(1); });
