// E2E：学习台概览、知识库浏览、掌握标记、搜索、阅读、知识库与条目 CRUD、导出弹层。
const { connect } = require('../tools/e2e-lib');

function assert(cond, msg) { if (!cond) throw new Error('ASSERT: ' + msg); }

async function main() {
  const cdp = await connect();
  const run = async (name, body) => {
    try {
      const r = await cdp.page(body);
      console.log('PASS  ' + name + (r !== undefined ? '  ' + JSON.stringify(r) : ''));
      return r;
    } catch (e) {
      console.log('FAIL  ' + name + '  ' + e.message);
      throw e;
    }
  };
  try {
    await run('W1 学习台初始概览：3 个知识库 / 15 条 / 0 已掌握 / 4 个底部导航', `
      if (!$('.hero-card')) {
        if ($('.chat-topbar')) { clickBtn('返回对话列表'); await sleep(650); }
        if ($('.detail-bar')) { clickBtn('返回知识库列表'); await sleep(650); }
        if ($('.bottom-nav')) { await nav('学习台'); await sleep(700); }
      }
      await waitFor(() => !!$('.hero-card'), 6000, 150);
      const stats = $$('.stat-card strong').map(e => e.innerText.trim());
      const navs = $$('.nav-item').map(b => b.getAttribute('aria-label'));
      return { stats, navs };
    `).then(r => { assert(JSON.stringify(r.stats) === JSON.stringify(['3','15','0']), 'stats mismatch ' + r.stats); assert(r.navs.length === 4 && r.navs.includes('对话'), 'nav mismatch'); });

    await run('K1 进入「学习方法」，5 个条目，掌握 1 条后进度 20%', `
      await nav('知识库');
      await waitFor(() => !!$('.kb-card-main'), 5000, 150);
      for (let i = 0; i < 4 && !$('.kb-hero'); i++) {
        await sleep(400);
        const card = document.querySelector('.kb-card-main');
        if (card) card.click();
        await sleep(700);
      }
      await waitFor(() => !!$('.kb-hero'), 5000, 150);
      await waitFor(() => !!$('.entry-check'), 4000, 150);
      await sleep(250);
      const before = { progress: txt('.kb-hero-progress-head strong'), entries: $$('.entry-card').length, detail: !!$('.kb-hero') };
      $('.entry-check').click();
      await waitFor(() => txt('.kb-hero-progress-head strong') === '20%', 4000, 150).catch(() => {});
      await sleep(250);
      const after = { progress: txt('.kb-hero-progress-head strong'), mastered: $$('.entry-card.mastered').length, label: txt('.entry-card .mastered-label'), aria: $('.entry-check').getAttribute('aria-pressed') };
      return { before, after };
    `).then(r => {
      assert(r.before.detail && r.before.entries === 5 && r.before.progress === '0%', 'detail initial state');
      assert(r.after.progress === '20%' && r.after.mastered === 1 && r.after.label === '已掌握' && r.after.aria === 'true', 'mastery update not reflected');
    });

    await run('K2 「只看未掌握」筛选与条目搜索可叠加、可清除', `
      $('.filter-chip').click();
      await sleep(350);
      const filtered = $$('.entry-card').length;
      await fillBy('.entry-toolbar input', '费曼');
      await sleep(400);
      const searched = { count: $$('.entry-card').length, title: txt('.entry-title') };
      $('.entry-toolbar .search-clear').click();
      await sleep(300);
      $('.filter-chip').click();
      await sleep(350);
      return { filtered, searched, restored: $$('.entry-card').length };
    `).then(r => {
      assert(r.filtered === 4, 'filter should show 4 unmastered');
      assert(r.searched.count === 0, 'mastered 费曼学习法 should be filtered out by 只看未掌握');
      assert(r.restored === 5, 'entries should restore to 5');
    });

    await run('K3 搜索「费曼」精确命中 1 条，清空后恢复 5 条', `
      await fillBy('.entry-toolbar input', '费曼');
      await sleep(450);
      const s = { count: $$('.entry-card').length, title: txt('.entry-title'), extra: $$('.entry-card').map(e => txt('.entry-title')).join(',') };
      $('.entry-toolbar .search-clear').click();
      await sleep(400);
      return { ...s, restored: $$('.entry-card').length };
    `).then(r => {
      assert(r.count === 1 && r.title === '费曼学习法', 'search failed: ' + JSON.stringify(r));
      assert(r.restored === 5, 'search clear failed');
    });

    await run('R1 打开沉浸阅读：标题、Markdown 正文、已掌握状态正确', `
      $$('.entry-main')[0].click();
      await sleep(650);
      const r = {
        reader: !!$('.reader-overlay'),
        title: txt('.reader-title'),
        toggle: txt('.master-toggle'),
        paragraphs: $$('.reader-scroll .markdown-body p').length,
        hasKeySentence: $('.reader-scroll .markdown-body').innerText.includes('费曼学习法是用简单的话'),
        aria: $('.master-toggle').getAttribute('aria-pressed')
      };
      return r;
    `).then(r => {
      assert(r.reader && r.title === '费曼学习法', 'wrong reader title ' + r.title);
      assert(r.toggle === '已掌握' && r.aria === 'true', 'reader mastery state wrong');
      assert(r.paragraphs >= 1 && r.hasKeySentence, 'reader content missing');
    });

    await run('R2 阅读页内取消掌握并重新标记，返回后进度同步', `
      clickBtn('已掌握');
      await sleep(500);
      const afterCancel = { toggle: txt('.master-toggle'), aria: $('.master-toggle').getAttribute('aria-pressed') };
      clickBtn('标记为已掌握');
      await sleep(500);
      const afterMark = { toggle: txt('.master-toggle'), aria: $('.master-toggle').getAttribute('aria-pressed') };
      clickBtn('返回', $('.reader-overlay'));
      await sleep(500);
      return { afterCancel, afterMark, progress: txt('.kb-hero-progress-head strong'), mastered: $$('.entry-card.mastered').length };
    `).then(r => {
      assert(r.afterCancel.toggle === '标记为已掌握' && r.afterCancel.aria === 'false', 'cancel mastery failed');
      assert(r.afterMark.toggle === '已掌握' && r.afterMark.aria === 'true', 're-mark failed');
      assert(r.progress === '20%' && r.mastered === 1, 'list not refreshed after reader close');
    });

    await run('B1 新建知识库「高数复盘」并自动进入详情（0 条目）', `
      clickBtn('返回知识库列表');
      await sleep(500);
      const listBefore = $$('.kb-card').length;
      clickBtn('新建知识库');
      await sleep(500);
      const sheetTitle = txt('.sheet h2');
      await fill($('#kb-name-input'), '高数复盘');
      await fill($('#kb-desc-input'), '微积分与错题整理');
      $$('.icon-choice').find(b => b.textContent.trim() === '🧭').click();
      $$('.color-choice')[1].click();
      await sleep(200);
      await clickBtnReady('创建知识库', $('.sheet'));
      await sleep(800);
      return { listBefore, sheetTitle, heroTitle: txt('.kb-hero h1'), desc: txt('.kb-hero > p'), entries: $$('.entry-card').length, empty: document.body.innerText.includes('这座知识岛还是空的'), nav: !!$('.bottom-nav') };
    `).then(r => {
      assert(r.listBefore === 3 && r.sheetTitle === '新建知识库', 'new KB sheet wrong');
      assert(r.heroTitle === '高数复盘' && r.desc === '微积分与错题整理', 'new KB content wrong');
      assert(r.entries === 0 && r.empty && !r.nav, 'new KB should open empty detail without bottom nav');
    });

    await run('B2 添加条目「定积分换元法」（含 Markdown、标签）并出现在列表', `
      $('.detail-action-bar button').click();
      await sleep(450);
      const sheet = $$('.sheet').pop();
      await fill($('#entry-title-input'), '定积分换元法');
      await fill($('#entry-content-input'), '## 核心思路\\n- 换元要同时换积分限\\n- 记得把 dx 换成 du\\n\\n**例子**：计算 ∫2x cos(x²) dx 时令 u=x²。');
      await fill($('#entry-tags-input'), '微积分，换元法, 错题');
      await waitFor(() => $$('.tag-preview .tag').length === 3, 5000, 150);
      const preview = $$('.tag-preview .tag').map(e => e.innerText.trim());
      await clickBtnReady('添加条目', sheet);
      await sleep(750);
      return { preview, overlay: !!$('.overlay'), entries: $$('.entry-card').length, title: txt('.entry-title'), tags: $$('.entry-card .tag').map(e => e.innerText.trim()) };
    `).then(r => {
      assert(r.preview.length === 3 && r.preview[0] === '# 微积分', 'tag preview wrong ' + JSON.stringify(r.preview));
      assert(!r.overlay && r.entries === 1 && r.title === '定积分换元法', 'entry not added');
    });

    await run('B3 添加第二个条目「分部积分法」，合计 2 条', `
      $('.detail-action-bar button').click();
      await sleep(450);
      const sheet = $$('.sheet').pop();
      await fill($('#entry-title-input'), '分部积分法');
      await fill($('#entry-content-input'), '## 公式\\n∫u dv = uv - ∫v du\\n\\n选择 u 的顺序：对数、反三角、代数、三角、指数。');
      await fill($('#entry-tags-input'), '微积分, 公式');
      await sleep(200);
      await clickBtnReady('添加条目', sheet);
      await sleep(750);
      return { entries: $$('.entry-card').length, titles: $$('.entry-title').map(e => e.innerText.trim()) };
    `).then(r => {
      assert(r.entries === 2 && r.titles[0] === '分部积分法' && r.titles.includes('定积分换元法'), 'second entry wrong');
    });

    await run('B4 编辑条目：首条改为「分部积分法（整理）」', `
      $$('.entry-edit')[0].click();
      await sleep(450);
      const sheet = $$('.sheet').pop();
      await waitFor(() => $('#entry-title-input')?.value === '分部积分法', 5000, 150);
      const original = $('#entry-title-input').value;
      await fill($('#entry-title-input'), '分部积分法（整理）');
      await clickBtnReady('保存修改', sheet);
      await sleep(750);
      return { original, titles: $$('.entry-title').map(e => e.innerText.trim()), overlay: !!$('.overlay'), toasts: $$('.toast.show').map(e => e.innerText.trim()) };
    `).then(r => {
      assert(r.original === '分部积分法', 'editor did not preload title');
      assert(r.titles[0] === '分部积分法（整理）' && !r.overlay, 'edit not saved');
    });

    await run('B5 标记自定义条目掌握：1 / 2，进度 50%', `
      $('.entry-check').click();
      await waitFor(() => txt('.kb-hero-progress-head strong') === '50%', 5000, 150);
      await sleep(200);
      return { progress: txt('.kb-hero-progress-head strong'), nums: txt('.kb-hero-nums').replace(/\\s+/g, ' '), mastered: $$('.entry-card.mastered').length };
    `).then(r => {
      assert(r.progress === '50%' && r.mastered === 1, 'mastery progress wrong ' + JSON.stringify(r));
    });

    await run('B6 阅读自定义条目：Markdown 小标题/列表/加粗正确渲染', `
      $$('.entry-main')[1].click();
      await waitFor(() => !!$('.reader-title'), 5000, 150);
      await sleep(250);
      const r = {
        title: txt('.reader-title'),
        h4: $$('.reader-scroll .markdown-body h4').map(e => e.innerText.trim()),
        li: $$('.reader-scroll .markdown-body li').map(e => e.innerText.trim()),
        strong: $$('.reader-scroll .markdown-body strong').map(e => e.innerText.trim()),
        htmlHasRawHash: $('.reader-scroll .markdown-body').innerText.includes('## 公式')
      };
      clickBtn('返回', $('.reader-overlay'));
      await sleep(450);
      return r;
    `).then(r => {
      assert(r.title === '定积分换元法', 'custom reader title wrong');
      assert(r.h4.includes('核心思路') && r.li.length >= 2 && r.strong.includes('例子') && !r.htmlHasRawHash, 'markdown render wrong ' + JSON.stringify(r));
    });

    await run('B7 删除临时条目：二次确认后保留 2 条', `
      $('.detail-action-bar button').click();
      await sleep(400);
      let sheet = $$('.sheet').pop();
      await fill($('#entry-title-input'), '临时条目');
      await fill($('#entry-content-input'), '用于验证删除流程。');
      await sleep(180);
      await clickBtnReady('添加条目', sheet);
      await sleep(700);
      const afterAdd = $$('.entry-card').length;
      $$('.entry-edit')[0].click();
      await sleep(450);
      sheet = $$('.sheet').pop();
      clickBtn('删除', sheet);
      await sleep(350);
      const confirmText = txt('.confirm-dialog h3');
      const dialog = $('.confirm-dialog');
      clickBtn('删除', dialog);
      await sleep(750);
      return { afterAdd, confirmText, entries: $$('.entry-card').length, titles: $$('.entry-title').map(e => e.innerText.trim()), overlay: !!$('.overlay') };
    `).then(r => {
      assert(r.afterAdd === 3 && r.confirmText === '删除这条内容？', 'delete confirmation missing');
      assert(r.entries === 2 && !r.titles.includes('临时条目') && !r.overlay, 'entry not deleted');
    });

    await run('B8 空表单校验：空白条目不显示保存可用；取消后无新增', `
      $('.detail-action-bar button').click();
      await sleep(400);
      const sheet = $$('.sheet').pop();
      const disabled = findBtn('添加条目', sheet).disabled;
      const chars = $$('.field-count').map(e => e.innerText.trim());
      clickBtn('取消', sheet);
      await sleep(400);
      return { disabled, chars, entries: $$('.entry-card').length, overlay: !!$('.overlay') };
    `).then(r => {
      assert(r.disabled === true, 'save should be disabled for empty entry');
      assert(r.entries === 2 && !r.overlay, 'cancel failed');
    });

    await run('B9 编辑知识库简介并保存', `
      clickBtn('编辑知识库');
      await sleep(450);
      const sheet = $$('.sheet').pop();
      await waitFor(() => { const el = $('#kb-desc-input'); return el && el.value.length > 0; }, 5000, 150);
      const oldDesc = $('#kb-desc-input').value;
      await fill($('#kb-desc-input'), '微积分与错题整理（已更新）');
      await clickBtnReady('保存修改', sheet);
      await sleep(700);
      return { oldDesc, desc: txt('.kb-hero > p'), overlay: !!$('.overlay') };
    `).then(r => {
      assert(r.oldDesc === '微积分与错题整理' && r.desc === '微积分与错题整理（已更新）' && !r.overlay, 'KB edit failed');
    });

    await run('B10 导出当前知识库：JSON 含知识库与条目，不含密钥/对话字段', `
      clickBtn('导出这个知识库');
      await sleep(550);
      const sheet = $$('.sheet').pop();
      const json = sheet.querySelector('textarea').value;
      const meta = $$('.export-meta .pill', sheet).map(e => e.innerText.trim());
      const title = txt('h2', sheet);
      const parsed = JSON.parse(json);
      clickBtn('关闭', sheet);
      await sleep(400);
      return { title, meta, format: parsed.format, kbName: parsed.knowledgeBases[0].name, entries: parsed.knowledgeBases[0].entries.length, hasSecret: /apiKey|api_key|Bearer|messages|providers/i.test(json), overlay: !!$('.overlay') };
    `).then(r => {
      assert(r.title === '导出知识库' && r.format === 'zhiyu-knowledge-bundle', 'export metadata wrong');
      assert(r.kbName === '高数复盘' && r.entries === 2 && !r.hasSecret && !r.overlay, 'export content wrong');
    });

    console.log('KNOWLEDGE_E2E_OK');
  } finally {
    cdp.close();
  }
}

main().catch(e => { console.error(e.stack || e.message); process.exit(1); });
