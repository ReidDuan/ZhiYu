// 在知屿页面上下文中执行带测试助手的 JS 片段：node tools/run-page.js path/to/body.js
const { connect } = require('./e2e-lib');
const fs = require('fs');
(async () => {
  const body = fs.readFileSync(process.argv[2], 'utf8');
  const cdp = await connect();
  try {
    const r = await cdp.page(body);
    console.log(typeof r === 'string' ? r : JSON.stringify(r, null, 2));
  } finally {
    cdp.close();
  }
})().catch(e => { console.error(e.stack || e.message); process.exit(1); });
