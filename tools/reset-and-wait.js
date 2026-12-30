const picker = require('./android-picker');
const { connect } = require('./e2e-lib');
const PKG = 'com.zhiyulabs.zhiyu';

const sleep = ms => new Promise(r => setTimeout(r, ms));

(async () => {
  picker.adb(['reverse', 'tcp:8787', 'tcp:8787']);
  picker.adb(['reverse', 'tcp:8788', 'tcp:8788']);
  picker.adb(['shell', 'pm', 'clear', PKG]);
  picker.adb(['shell', 'monkey', '-p', PKG, '-c', 'android.intent.category.LAUNCHER', '1']);
  const start = Date.now();
  let last = '';
  while (Date.now() - start < 60000) {
    await sleep(1500);
    try {
      const pid = picker.adb(['shell', 'pidof', PKG]).trim().split(/\s+/)[0];
      if (!pid) { last = 'no pid'; continue; }
      picker.adb(['forward', '--remove-all']);
      picker.adb(['forward', 'tcp:9222', 'localabstract:webview_devtools_remote_' + pid]);
      picker.adb(['reverse', 'tcp:8787', 'tcp:8787']);
      picker.adb(['reverse', 'tcp:8788', 'tcp:8788']);
      const cdp = await connect();
      try {
        const state = await cdp.page(`return { ready: !$('.boot-screen') && $$('.stat-card strong').length === 3, stats: $$('.stat-card strong').map(e => e.innerText.trim()), home: !!$('.hero-card') };`);
        if (state.ready && state.home) {
          console.log('APP_READY pid=' + pid + ' stats=' + JSON.stringify(state.stats) + ' waitMs=' + (Date.now() - start));
          process.exit(0);
        }
        last = JSON.stringify(state);
      } finally {
        cdp.close();
      }
    } catch (e) {
      last = e.message;
    }
  }
  throw new Error('app did not become ready: ' + last);
})().catch(e => { console.error(e.stack || e.message); process.exit(1); });
