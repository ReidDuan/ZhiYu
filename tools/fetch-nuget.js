// 离线构建辅助：从 nuget.org 下载 Blazor Hybrid 所需的 NuGet 包到 local-feed。
// 仅使用 Node.js 自带 https（在本机 shell 的 schannel 受限时仍可工作）。
const https = require('https');
const fs = require('fs');
const path = require('path');

const root = path.resolve(__dirname, '..');
const feed = path.join(root, 'local-feed');
const cache = process.env.NUGET_PACKAGES || 'E:\\APP\\Coding WORK\\Data\\packages';
const libraryPacks = 'E:\\APP\\Coding WORK\\Toolchains\\dotnet\\library-packs';
fs.mkdirSync(feed, { recursive: true });

function sleep(ms) { return new Promise(r => setTimeout(r, ms)); }

function request(url, binary) {
  return new Promise((resolve, reject) => {
    const req = https.get(url, { timeout: 45000, headers: { 'User-Agent': 'ZhiYu-build/1.0' } }, res => {
      if (res.statusCode >= 300 && res.statusCode < 400 && res.headers.location) {
        res.resume();
        resolve(request(res.headers.location, binary));
        return;
      }
      if (res.statusCode !== 200) {
        res.resume();
        reject(new Error('HTTP ' + res.statusCode + ' for ' + url));
        return;
      }
      const chunks = [];
      res.on('data', c => chunks.push(c));
      res.on('end', () => {
        const buf = Buffer.concat(chunks);
        resolve(binary ? buf : buf.toString('utf8'));
      });
    });
    req.on('error', reject);
    req.on('timeout', () => { req.destroy(); reject(new Error('timeout ' + url)); });
  });
}

function normalizeVersion(v) {
  return v.replace(/^\[/, '').replace(/\]$/, '').replace(/\(.*$/, '').split(',')[0].trim();
}

function chooseGroup(nuspec) {
  const groups = [];
  const groupRe = /<group\s+targetFramework="([^"]+)"\s*>([\s\S]*?)<\/group>/g;
  let m;
  while ((m = groupRe.exec(nuspec)) !== null) {
    const deps = [];
    const depRe = /<dependency\s+id="([^"]+)"\s+version="([^"]+)"[^>]*\/>/g;
    let d;
    while ((d = depRe.exec(m[2])) !== null) deps.push({ id: d[1], version: normalizeVersion(d[2]) });
    groups.push({ tfm: m[1].toLowerCase(), deps });
  }
  if (groups.length === 0) {
    const deps = [];
    const depRe = /<dependency\s+id="([^"]+)"\s+version="([^"]+)"[^>]*\/>/g;
    let d;
    while ((d = depRe.exec(nuspec)) !== null) deps.push({ id: d[1], version: normalizeVersion(d[2]) });
    return deps;
  }
  const prefs = ['net11.0-android37.0', 'net11.0-android', 'net11.0', 'net10.0', 'net9.0', 'net8.0', 'netstandard2.0', 'netstandard2.1'];
  for (const p of prefs) {
    const g = groups.find(x => x.tfm === p);
    if (g) return g.deps;
  }
  const g = groups.find(x => x.tfm.startsWith('.netstandard')) || groups.find(x => x.tfm.startsWith('net')) || groups[0];
  return g.deps;
}

function installedInCache(id, version) {
  const dir = path.join(cache, id.toLowerCase(), version.toLowerCase());
  return fs.existsSync(dir) && fs.existsSync(path.join(dir, id.toLowerCase() + '.nuspec'));
}

const visited = new Set();
const downloaded = [];
const skipped = [];
const failures = [];

async function ensure(id, version) {
  const key = id.toLowerCase() + '/' + version.toLowerCase();
  if (visited.has(key)) return;
  visited.add(key);
  const fileName = id.toLowerCase() + '.' + version.toLowerCase() + '.nupkg';
  const dest = path.join(feed, fileName);
  if (installedInCache(id, version)) { skipped.push(key + ' (cache)'); return; }
  if (fs.existsSync(path.join(libraryPacks, fileName))) {
    fs.copyFileSync(path.join(libraryPacks, fileName), dest);
    skipped.push(key + ' (library-packs)');
  } else if (!fs.existsSync(dest)) {
    const url = `https://api.nuget.org/v3-flatcontainer/${id.toLowerCase()}/${version.toLowerCase()}/${fileName}`;
    let ok = false;
    for (let i = 0; i < 4 && !ok; i++) {
      try {
        const buf = await request(url, true);
        fs.writeFileSync(dest, buf);
        downloaded.push(key + ' (' + buf.length + ' bytes)');
        ok = true;
      } catch (e) {
        if (i === 3) { failures.push(key + ': ' + e.message); return; }
        await sleep(800 * (i + 1));
      }
    }
    if (!ok) return;
  } else {
    skipped.push(key + ' (local-feed)');
  }
  // 已缓存的包其依赖此前已恢复过；仍对 local-feed 新包读取 nuspec 解析依赖。
  let nuspecPath = path.join(feed, fileName.replace(/\.nupkg$/, '.nuspec'));
  let nuspec;
  if (fs.existsSync(nuspecPath)) {
    nuspec = fs.readFileSync(nuspecPath, 'utf8');
  } else {
    try {
      nuspec = await request(`https://api.nuget.org/v3-flatcontainer/${id.toLowerCase()}/${version.toLowerCase()}/${id.toLowerCase()}.nuspec`, false);
      fs.writeFileSync(nuspecPath, nuspec, 'utf8');
    } catch (e) {
      failures.push(key + ' nuspec: ' + e.message);
      return;
    }
  }
  const deps = chooseGroup(nuspec);
  for (const dep of deps) {
    if (!dep.version) continue;
    await ensure(dep.id, dep.version);
  }
}

(async () => {
  // 复制所有 .NET SDK 随附的 MAUI 包到本地源，避免访问网络源。
  for (const f of fs.readdirSync(libraryPacks)) {
    if (f.endsWith('.nupkg') && !fs.existsSync(path.join(feed, f))) {
      fs.copyFileSync(path.join(libraryPacks, f), path.join(feed, f));
    }
  }
  const seeds = [
    ['Microsoft.AspNetCore.Components.WebView.Maui', '11.0.0'],
    ['Microsoft.AspNetCore.Components.WebView', '11.0.0'],
    ['Microsoft.JSInterop', '11.0.0'],
    ['Microsoft.AspNetCore.Authorization', '11.0.0'],
    ['PdfPig', '0.1.16']
  ];
  for (const [id, version] of seeds) await ensure(id, version);
  console.log('Downloaded:\n' + downloaded.join('\n'));
  console.log('\nSkipped/copied:\n' + skipped.join('\n'));
  if (failures.length) console.log('\nFAILURES:\n' + failures.join('\n'));
  console.log('\nFeed: ' + feed + ' (' + fs.readdirSync(feed).filter(f => f.endsWith('.nupkg')).length + ' nupkgs)');
  process.exit(failures.length ? 1 : 0);
})();
