// v1.1 E2E：通过真实 Android 文件选择器导入 TXT / PDF / EPUB / MOBI / HUFF MOBI / AZW / KF8 AZW3 / 真实 AZW3，并验证错误提示。
// 需以具备 adb 子进程权限的普通终端运行：node tests/e2e-v11-docs.js
const { connect } = require('../tools/e2e-lib');
const picker = require('../tools/android-picker');
const path = require('path');

function assert(cond, msg) { if (!cond) throw new Error('ASSERT: ' + msg); }

async function main() {
  const cdp = await connect();
  const run = async (name, body) => {
    try {
      const r = await cdp.page(body);
      console.log('PASS  ' + name + (r !== undefined ? '  ' + JSON.stringify(r) : ''));
      return r;
    } catch (e) { console.log('FAIL  ' + name + '  ' + e.message); throw e; }
  };

  const openImportDialog = async () => {
    await cdp.page(`
      if ($('.chat-topbar')) { clickBtn('返回对话列表'); await sleep(600); }
      if ($('.bottom-nav')) { await nav('知识库'); await sleep(900); }
      if ($('.detail-bar')) { clickBtn('返回知识库列表'); await sleep(700); }
      for (let i = 0; i < 3 && !$('.sheet'); i++) {
        clickContains('.transfer-actions button', '导入');
        await sleep(800);
      }
      await waitFor(() => !!$('.sheet'), 4000, 150);
      const tab = $$('.import-tabs button').find(b => b.innerText.includes('文档 / 电子书'));
      if (tab && !tab.classList.contains('active')) { tab.click(); await sleep(350); }
      return true;
    `);
  };

  const startPicker = async (fileName) => {
    const name = picker.pushToDownloads(path.resolve('tests/fixtures/docs', fileName));
    await cdp.page(`document.querySelector('.doc-pick-card input[type=file]').click(); return true;`);
    await picker.pickFileViaPicker(name);
    await cdp.page(`await waitFor(() => { const s = $('.doc-selected'); return s && s.innerText.includes(${JSON.stringify(fileName)}); }, 6000, 150); return true;`);
    return name;
  };

  const importSuccess = async (fileName, expectedTitle, expectedCount) => {
    await openImportDialog();
    await startPicker(fileName);
    const selected = await cdp.page(`return { sel: txt('.doc-selected').replace(/\\s+/g,' '), btn: findBtn('导入文件', $('.sheet'))?.innerText.trim(), disabled: findBtn('导入文件', $('.sheet'))?.disabled };`);
    assert(selected.sel.includes(fileName) && selected.btn === '导入文件' && selected.disabled === false, 'file not ready: ' + JSON.stringify(selected));
    const t0 = Date.now();
    await cdp.page(`clickBtn('导入文件', $('.sheet')); return true;`);
    const done = await cdp.page(`
      let outcome = ''; const t = Date.now();
      while (Date.now() - t < 90000) {
        if (!$('.sheet')) { outcome = 'closed'; break; }
        if ($('.sheet .inline-message.error')) { outcome = 'error'; break; }
        await sleep(250);
      }
      await sleep(700);
      return { outcome, error: txt('.sheet .inline-message.error'), toast: txt('.toast.show'), cards: $$('.kb-card').map(c => ({ title: txt('.kb-card-title-row strong', c), count: txt('.kb-count', c) })) };
    `);
    const elapsed = Date.now() - t0;
    assert(done.outcome === 'closed', fileName + ' import error: ' + done.error);
    const card = done.cards.find(c => c.title === expectedTitle);
    assert(card && card.count === expectedCount + ' 条', fileName + ' card mismatch: ' + JSON.stringify(done.cards.map(c => c.title + ':' + c.count)));
    return { fileName, title: expectedTitle, count: expectedCount, ms: elapsed, cards: done.cards.length };
  };

  const importFailure = async (fileName, expectedPart) => {
    await openImportDialog();
    await startPicker(fileName);
    await cdp.page(`clickBtn('导入文件', $('.sheet')); return true;`);
    await cdp.page(`
      const t = Date.now();
      while (Date.now() - t < 90000) {
        if (!$('.sheet')) break;
        if ($('.sheet .inline-message.error')) break;
        await sleep(250);
      }
      return true;
    `);
    const res = await cdp.page(`return { error: txt('.sheet .inline-message.error'), sheet: !!$('.sheet'), footer: $$('.sheet-footer button').map(b => ({ t: b.innerText.trim(), d: b.disabled })) };`);
    assert(res.sheet && res.error && res.error.includes(expectedPart), fileName + ' expected error containing [' + expectedPart + '] got: ' + JSON.stringify(res));
    await cdp.page(`if ($('.sheet')) { clickBtn('取消', $('.sheet')); await sleep(600); } return true;`);
    return { fileName, error: res.error };
  };

  try {
    await openImportDialog();
    await run('V1 导入面板 UI：两个页签、格式标识（TXT / PDF / EPUB / MOBI / AZW·AZW3）、默认「导入文件」禁用', `
      return {
        title: txt('.sheet h2'),
        tabs: $$('.import-tabs button').map(b => b.innerText.trim()),
        activeTab: txt('.import-tabs button.active'),
        chips: $$('.doc-format-chip').map(b => b.innerText.trim()),
        footer: $$('.sheet-footer button').map(b => ({ t: b.innerText.trim(), d: b.disabled })),
        hasFileInput: !!$('.doc-pick-card input[type=file]'),
        accept: $('.doc-pick-card input[type=file]')?.getAttribute('accept'),
        selected: !!$('.doc-selected')
      };
    `).then(r => {
      assert(r.title === '导入知识库' && r.tabs.length === 2 && r.tabs[0] === '文档 / 电子书' && r.tabs[1] === 'JSON 知识库', 'tabs wrong ' + JSON.stringify(r.tabs));
      assert(r.activeTab.includes('文档 / 电子书') && r.chips.join('|') === 'TXT|PDF|EPUB|MOBI|AZW / AZW3', 'chips wrong ' + JSON.stringify(r.chips));
      assert(r.footer[0].t === '取消' && r.footer[1].t === '导入文件' && r.footer[1].d === true, 'footer disabled state wrong');
      assert(r.hasFileInput && r.accept === '*/*' && !r.selected, 'file input unexpected ' + JSON.stringify(r));
    });

    const imports = [
      ['sample-zh.txt', 'sample-zh', 3],
      ['sample-gbk.txt', 'sample-gbk', 5],
      ['sample.pdf', '知屿测试 PDF', 2],
      ['sample.epub', '岛屿手记', 3],
      ['sample.mobi', '知屿测试 MOBI', 2],
      ['sample-huff.mobi', '知屿测试 HUFF MOBI', 2],
      ['sample.azw', '知屿测试 AZW', 2],
      ['sample-kf8.azw3', '知屿测试 AZW3', 3],
      ['real-a-study-in-scarlet.azw3', 'A Study in Scarlet', 88]
    ];
    const results = [];
    for (const [file, title, count] of imports) {
      try {
        const r = await importSuccess(file, title, count);
        results.push(r);
        console.log('PASS  V2 导入 ' + file + ' → 《' + title + '》' + count + ' 条  ' + JSON.stringify({ ms: r.ms, cards: r.cards }));
      } catch (e) {
        console.log('FAIL  V2 导入 ' + file + '  ' + e.message);
        throw e;
      }
    }

    await run('V3 导入后知识库列表：12 个知识库 / 125 条学习笔记 / 已掌握 0', `
      await sleep(700);
      return { cards: $$('.kb-card').map(c => ({ title: txt('.kb-card-title-row strong', c), count: txt('.kb-count', c) })), summary: txt('.summary-line').replace(/\\s+/g, ' '), toast: txt('.toast.show') };
    `).then(r => {
      assert(r.cards.length === 12, 'should have 12 KBs, got ' + r.cards.length);
      assert(r.summary.includes('12 座知识岛') && r.summary.includes('125 条学习笔记') && r.summary.includes('已掌握 0'), 'summary wrong: ' + r.summary);
    });

    await run('V4 阅读导入结果：PDF 按页拆分、含中英文正文；KF8 AZW3 与真实 AZW3 可通过搜索命中', `
      const openCard = async (title) => { const c = $$('.kb-card-main').find(e => e.innerText.includes(title)); if (!c) throw new Error('card not found ' + title); c.click(); await waitFor(() => !!$('.kb-hero'), 6000, 200); await sleep(500); };
      const back = async () => { clickBtn('返回知识库列表'); await sleep(700); };
      await openCard('知屿测试 PDF');
      const pdf = { title: txt('.kb-hero h1'), entries: $$('.entry-card').length, titles: $$('.entry-title').map(e => e.innerText.trim()), body: $$('.entry-excerpt').map(e => e.innerText.trim()).join(' ') };
      await back();
      await openCard('知屿测试 AZW3');
      await fillBy('.entry-toolbar input', 'KF8');
      await sleep(450);
      const kf8 = { titles: $$('.entry-title').map(e => e.innerText.trim()), matches: $$('.entry-card').length };
      await back();
      await openCard('A Study in Scarlet');
      const as = { entriesBefore: $$('.entry-card').length };
      await fillBy('.entry-toolbar input', 'Sherlock');
      await sleep(550);
      as.matches = $$('.entry-card').length;
      as.firstTitle = txt('.entry-title');
      await back();
      return { pdf, kf8, as };
    `).then(r => {
      assert(r.pdf.title === '知屿测试 PDF' && r.pdf.entries === 2 && r.pdf.titles[0] === '第 1 页' && r.pdf.body.includes('The quick') && r.pdf.body.includes('海风'), 'PDF content wrong ' + JSON.stringify(r.pdf));
      assert(r.kf8.matches === 1 && r.kf8.titles[0] === '第一章 雾港', 'KF8 content wrong ' + JSON.stringify(r.kf8));
      assert(r.as.entriesBefore === 88 && r.as.matches >= 1, 'real AZW3 search wrong ' + JSON.stringify(r.as));
    });

    for (const [file, part] of [['sample-drm.mobi', 'DRM'], ['sample-corrupt.pdf', '损坏']]) {
      try {
        const r = await importFailure(file, part);
        console.log('PASS  V5 错误提示 ' + file + '  ' + JSON.stringify(r));
      } catch (e) {
        console.log('FAIL  V5 错误提示 ' + file + '  ' + e.message);
        throw e;
      }
    }
    console.log('V11_DOCS_E2E_OK');
  } finally {
    cdp.close();
  }
}

main().catch(e => { console.error(e.stack || e.message); process.exit(1); });
