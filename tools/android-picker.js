const { execFileSync } = require('child_process');
const path = require('path');

const sleep = ms => new Promise(r => setTimeout(r, ms));

function adb(args, opts = {}) {
  try {
    return execFileSync('adb', args, {
      encoding: 'utf8',
      timeout: opts.timeout || 30000,
      stdio: ['ignore', 'pipe', 'pipe']
    });
  } catch (e) {
    const err = (e.stderr ? e.stderr.toString() : '') || e.message;
    throw new Error('adb ' + args.join(' ') + ' failed: ' + err.slice(0, 300));
  }
}

function tap(x, y) {
  adb(['shell', 'input', 'tap', String(Math.round(x)), String(Math.round(y))]);
}

function swipe(x1, y1, x2, y2, duration = 300) {
  adb(['shell', 'input', 'swipe', String(x1), String(y1), String(x2), String(y2), String(duration)]);
}

function currentFocus() {
  try {
    const out = adb(['shell', 'dumpsys', 'window']);
    const line = out.split(/\r?\n/).find(x => x.includes('mCurrentFocus'));
    return line || '';
  } catch (e) {
    return '';
  }
}

async function waitForFocus(fragment, timeoutMs = 8000) {
  const start = Date.now();
  while (Date.now() - start < timeoutMs) {
    const f = currentFocus();
    if (f.includes(fragment)) return f;
    await sleep(250);
  }
  throw new Error('focus timeout waiting for ' + fragment + ', current=' + currentFocus());
}

function decodeXml(s) {
  return s.replace(/&quot;/g, '"').replace(/&apos;/g, "'").replace(/&lt;/g, '<').replace(/&gt;/g, '>').replace(/&amp;/g, '&');
}

function parseNodes(xml) {
  const nodes = [];
  const re = /<node\b[^>]*>/g;
  let m;
  while ((m = re.exec(xml)) !== null) {
    const tag = m[0];
    const textM = tag.match(/\btext="([^"]*)"/);
    const descM = tag.match(/\bcontent-desc="([^"]*)"/);
    const boundsM = tag.match(/\bbounds="\[(\d+),(\d+)\]\[(\d+),(\d+)\]"/);
    if (!boundsM) continue;
    const x1 = Number(boundsM[1]), y1 = Number(boundsM[2]), x2 = Number(boundsM[3]), y2 = Number(boundsM[4]);
    nodes.push({
      text: textM ? decodeXml(textM[1]) : '',
      desc: descM ? decodeXml(descM[1]) : '',
      x1, y1, x2, y2,
      cx: (x1 + x2) / 2,
      cy: (y1 + y2) / 2,
      w: x2 - x1,
      h: y2 - y1
    });
  }
  return nodes;
}

function uiDump() {
  adb(['shell', 'uiautomator', 'dump', '/sdcard/zhiyu-picker.xml'], { timeout: 20000 });
  return adb(['exec-out', 'cat', '/sdcard/zhiyu-picker.xml'], { timeout: 20000 });
}

function pushToDownloads(localPath, remoteName) {
  const name = remoteName || path.basename(localPath);
  adb(['push', localPath, '/sdcard/Download/' + name], { timeout: 60000 });
  // adb push 会保留本机文件的旧修改时间；文件选择器按时间排序时旧夹具可能排到很后面。
  // 这里把远端文件的修改时间更新为当前时间，确保它在 Downloads 顶部可见。
  try { adb(['shell', 'touch', '/sdcard/Download/' + name], { timeout: 15000 }); } catch (e) { /* ignore */ }
  // 触发媒体库重新索引，避免 DocumentsUI 读取旧的 Downloads 排序缓存。
  try {
    adb(['shell', 'am', 'broadcast', '-a', 'android.intent.action.MEDIA_SCANNER_SCAN_FILE', '-d', 'file:///sdcard/Download/' + name], { timeout: 15000 });
    adb(['shell', 'sleep', '1'], { timeout: 5000 });
  } catch (e) { /* ignore */ }
  return name;
}

function removeFromDownloads(remoteName) {
  try { adb(['shell', 'rm', '-f', '/sdcard/Download/' + remoteName], { timeout: 15000 }); } catch (e) { /* ignore */ }
}

async function pickFileViaPicker(fileName, options = {}) {
  await waitForFocus('documentsui', 9000);
  await sleep(650);
  let xml = uiDump();
  let nodes = parseNodes(xml);
  const exact = (ns, t) => ns.filter(n => n.text === t);
  const findFile = ns => ns.filter(n => n.text === fileName || n.desc === fileName || (n.desc && n.desc.startsWith(fileName + ',')));
  let matches = findFile(nodes);
  if (matches.length === 0) {
    tap(80, 190);
    await sleep(750);
    nodes = parseNodes(uiDump());
    const downloads = nodes.filter(n => n.text === '下载' || n.text === 'Downloads' || n.text === 'Download');
    if (downloads.length === 0) throw new Error('picker drawer download item not found');
    downloads.sort((a, b) => b.w - a.w);
    tap(downloads[0].cx, downloads[0].cy);
    await sleep(1500);
    nodes = parseNodes(uiDump());
    matches = findFile(nodes);
  }
  if (matches.length === 0) {
    for (let i = 0; i < 4 && matches.length === 0; i++) {
      swipe(540, 1850, 540, 900, 350);
      await sleep(750);
      nodes = parseNodes(uiDump());
      matches = findFile(nodes);
    }
  }
  if (matches.length === 0) {
    const visible = nodes.map(n => n.text).filter(Boolean).slice(0, 40).join(' | ');
    throw new Error('picker file not visible: ' + fileName + ' ; visible: ' + visible);
  }
  matches.sort((a, b) => (b.w * b.h) - (a.w * a.h));
  tap(matches[0].cx, matches[0].cy);
  await waitForFocus('com.zhiyulabs.zhiyu', 9000);
  await sleep(1100);
}

module.exports = { adb, tap, swipe, sleep, currentFocus, waitForFocus, parseNodes, uiDump, pushToDownloads, removeFromDownloads, pickFileViaPicker };
