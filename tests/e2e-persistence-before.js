// E2E v1.2：进程重启前的状态快照（接在 e2e-settings-and-management.js 之后）。
// 依赖：5 KB/19 条/2 掌握；1 个主对话「费曼学习法·多模型对比」，4 user + 4 assistant = 8 条消息，
// provider 备用模型/study-model-x，引用 2 个知识库（学习方法、AI 素养）；4 个 provider 全部已配置；
// 当前停留在「我的」页；主题 light / 字体 standard。
const { connect } = require('../tools/e2e-lib');
function assert(cond, msg) { if (!cond) throw new Error('ASSERT: ' + msg); }
(async () => {
  const cdp = await connect();
  const run = async (name, body) => {
    try {
      const r = await cdp.page(body);
      console.log('PASS  ' + name + '  ' + JSON.stringify(r));
      return r;
    } catch (e) { console.log('FAIL  ' + name + '  ' + e.message); throw e; }
  };
  try {
    await run('P1 重启前学习台：5 个知识库 / 19 条 / 2 条已掌握 / 最近对话 1 个（备用模型 · 引用 2 个知识库 · 8 条消息）', `
      await waitFor(() => !!$('.bottom-nav'), 15000, 200);
      await nav('学习台');
      await waitFor(() => $$('.stat-card strong').length === 3 && !!$('.hero-card') && $$('.recent-chat').length === 1, 15000, 200);
      await waitFor(() => JSON.stringify($$('.stat-card strong').map(e => e.innerText.trim())) === JSON.stringify(['5', '19', '2']), 10000, 200);
      const stats = $$('.stat-card strong').map(e => e.innerText.trim());
      const recents = $$('.recent-chat').map(e => ({ title: txt('.recent-chat-top strong', e), snippet: txt('.recent-chat-snippet', e), meta: txt('.recent-chat-meta', e).replace(/\\s+/g, ' ') }));
      return { stats, recents, home: !!$('.hero-card'), h1: txt('h1') };
    `).then(r => {
      assert(JSON.stringify(r.stats) === JSON.stringify(['5', '19', '2']), 'stats mismatch ' + JSON.stringify(r.stats));
      assert(r.home && r.recents.length === 1 && r.recents[0].title === '费曼学习法·多模型对比', 'recent conversation wrong ' + JSON.stringify(r.recents));
      assert(r.recents[0].meta.includes('备用模型') && r.recents[0].meta.includes('引用 2 个知识库') && r.recents[0].meta.includes('8 条消息'), 'recent conversation meta wrong ' + JSON.stringify(r.recents[0].meta));
    });

    await run('P2 从学习台直接打开最近对话：备用模型 / 2 个引用 / 4+4 条消息；最后回复来源默认折叠可展开', `
      $$('.recent-chat')[0].click();
      await waitFor(() => !!$('#chat-input') && !$('.bottom-nav') && $$('.msg-assistant').length === 4 && $$('.msg-user').length === 4, 12000, 200);
      await sleep(300);
      const assistants = $$('.msg-assistant');
      const last = assistants[assistants.length - 1];
      const details = last.querySelector('details.citations');
      const beforeOpen = details ? details.open : null;
      const summaryText = details ? txt('summary.citations-title', details) : null;
      let opened = null;
      let visibleCards = 0;
      if (details) {
        details.querySelector('summary.citations-title').click();
        await waitFor(() => details.open === true, 6000, 100);
        await sleep(200);
        opened = details.open;
        visibleCards = $$('.citation-card', details).filter(c => c.getClientRects().length > 0 && !c.disabled).length;
      }
      return {
        title: txt('.chat-topbar-title strong'), ctx: txt($$('.ctx-chip')[0]).replace(/\\s+/g, ' '),
        refs: $$('.ref-chip').map(e => e.innerText.trim()), userMsgs: $$('.msg-user').length, assistantMsgs: assistants.length,
        header: txt('.assistant-head', last).replace(/\\s+/g, ' '),
        detailsExists: !!details, beforeOpen, summaryText, opened, visibleCards,
        errors: $$('.bubble-error').length, banner: !!$('.key-banner'), nav: !!$('.bottom-nav')
      };
    `).then(r => {
      assert(r.title === '费曼学习法·多模型对比' && r.ctx.includes('备用模型') && !r.banner && !r.nav, 'opened conversation state wrong ' + JSON.stringify({ title: r.title, ctx: r.ctx, banner: r.banner, nav: r.nav }));
      assert(r.refs.length === 2 && r.refs.includes('🧠 学习方法') && r.refs.includes('🤖 AI 素养'), 'refs not persisted ' + JSON.stringify(r.refs));
      assert(r.userMsgs === 4 && r.assistantMsgs === 4, 'message counts unexpected: ' + r.userMsgs + '/' + r.assistantMsgs);
      assert(r.header.includes('备用模型') && r.header.includes('study-model-x') && r.errors === 0, 'last assistant wrong ' + JSON.stringify({ header: r.header, errors: r.errors }));
      assert(r.detailsExists && r.beforeOpen === false, 'last reply citations should be collapsed by default ' + JSON.stringify({ exists: r.detailsExists, open: r.beforeOpen }));
      assert(r.summaryText && r.summaryText.includes('参考来源'), 'citations summary wrong: ' + r.summaryText);
      assert(r.opened === true && r.visibleCards >= 1, 'citation not readable after expand ' + JSON.stringify({ opened: r.opened, visibleCards: r.visibleCards }));
    });

    await run('P3 重启前「我的」：4 个模型全部已配置，且无旧预设 / 我的学习模型 / 知屿导读助手', `
      clickBtn('返回对话列表');
      await waitFor(() => !!$('.conv-card') && !!$('.bottom-nav'), 10000, 200);
      await nav('我的');
      await waitFor(() => $$('.provider-row').length === 4, 12000, 200);
      const names = $$('.provider-row .provider-row-name strong').map(e => e.innerText.trim());
      const rows = $$('.provider-row').map(r => r.innerText.replace(/\\s+/g, ' '));
      const pageText = document.body.innerText;
      return {
        count: rows.length, names, rows,
        allConfigured: rows.every(x => x.includes('已配置')),
        forbidden: ['DeepSeek', '通义千问', '智谱', '自定义模型', '我的学习模型', '知屿导读助手'].filter(t => pageText.includes(t)),
        sheet: !!$('.sheet')
      };
    `).then(r => {
      const expected = ['Mock AI', 'Claude Mock', 'Gemini Mock', '备用模型'];
      assert(r.count === 4 && r.names.length === 4 && expected.every(n => r.names.includes(n)), 'provider list wrong ' + JSON.stringify(r.names));
      assert(r.allConfigured, 'provider states wrong before restart ' + JSON.stringify(r.rows));
      assert(r.forbidden.length === 0, 'legacy provider text present: ' + JSON.stringify(r.forbidden));
      assert(!r.sheet, 'unexpected sheet open');
    });
    console.log('PERSISTENCE_BEFORE_OK');
  } finally { cdp.close(); }
})().catch(e => { console.error(e.stack || e.message); process.exit(1); });
