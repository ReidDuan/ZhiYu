// E2E v1.2：重启后持久化验证 + 重置全部数据验证（在 force-stop 并重新启动应用后运行）。
// 依赖：restart-and-wait 后应用位于学习台；5 KB/19 条/2 掌握；1 个主对话「费曼学习法·多模型对比」
// （4 user + 4 assistant = 8 条消息，provider 备用模型/study-model-x，引用 2 个知识库）；
// 4 个 provider 全部已配置；主题 light / 字体 standard。
// 结束状态（重置后）：3 个内置知识库 / 15 条 / 0 掌握 / 0 对话 / 0 个 provider（空状态「还没有 AI 模型」）。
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
    await run('P4 进程重启后学习台：统计 5/19/2、最近对话 1 个、主题浅色 / 标准字体均保留', `
      await waitFor(() => !!$('.hero-card') && $$('.stat-card strong').length === 3 && !!document.documentElement.dataset.theme && !!document.documentElement.dataset.font, 15000, 200);
      await waitFor(() => JSON.stringify($$('.stat-card strong').map(e => e.innerText.trim())) === JSON.stringify(['5', '19', '2']) && $$('.recent-chat').length === 1, 12000, 200);
      const stats = $$('.stat-card strong').map(e => e.innerText.trim());
      const recents = $$('.recent-chat').map(e => txt('.recent-chat-top strong', e));
      return { stats, recents, theme: document.documentElement.dataset.theme, font: document.documentElement.dataset.font };
    `).then(r => {
      assert(JSON.stringify(r.stats) === JSON.stringify(['5', '19', '2']), 'stats not persisted ' + JSON.stringify(r.stats));
      assert(r.recents.length === 1 && r.recents[0] === '费曼学习法·多模型对比', 'recent conversation lost ' + JSON.stringify(r.recents));
      assert(r.theme === 'light' && r.font === 'standard', 'appearance not persisted ' + JSON.stringify({ theme: r.theme, font: r.font }));
    });

    await run('P5 重启后知识库：5 个，含「高数复盘」与「英语词根」；高数复盘 2 条 / 掌握 1 条 / 50%', `
      await nav('知识库');
      await waitFor(() => $$('.kb-card').length === 5, 12000, 200);
      const cards = $$('.kb-card').map(c => txt('.kb-card-title-row strong', c));
      const summary = txt('.summary-line').replace(/\\s+/g, ' ');
      const masteredCard = $$('.kb-card-main').find(e => e.innerText.includes('高数复盘'));
      if (!masteredCard) throw new Error('高数复盘 card missing');
      masteredCard.click();
      await waitFor(() => txt('.kb-hero h1') === '高数复盘' && $$('.entry-card').length === 2, 10000, 200);
      await sleep(250);
      const detail = { title: txt('.kb-hero h1'), entries: $$('.entry-card').length, mastered: $$('.entry-card.mastered').length, progress: txt('.kb-hero-progress-head strong'), titles: $$('.entry-title').map(e => e.innerText.trim()) };
      clickBtn('返回知识库列表');
      await waitFor(() => !$('.detail-bar') && $$('.kb-card').length === 5 && !!$('.bottom-nav'), 10000, 200);
      return { cards, summary, detail };
    `).then(r => {
      assert(r.cards.length === 5 && r.cards.includes('高数复盘') && r.cards.includes('英语词根') && r.cards.includes('学习方法') && r.summary.includes('19 条学习笔记'), 'knowledge bases not persisted ' + JSON.stringify({ cards: r.cards, summary: r.summary }));
      assert(r.detail.title === '高数复盘' && r.detail.entries === 2 && r.detail.mastered === 1 && r.detail.progress === '50%' && r.detail.titles.includes('分部积分法（整理）'), 'custom KB content not persisted ' + JSON.stringify(r.detail));
    });

    await run('P6 重启后对话：列表 1 个 / 8 条；打开后 4+4 条、2 个引用、无密钥提示、0 错误；展开最后来源可读', `
      await nav('对话');
      await waitFor(() => $$('.conv-card').length === 1, 12000, 200);
      const cards = $$('.conv-card').map(c => ({ title: txt('.conv-top strong', c), meta: txt('.conv-meta', c).replace(/\\s+/g, ' ') }));
      $$('.conv-main')[0].click();
      await waitFor(() => !!$('#chat-input') && $$('.msg-assistant').length === 4 && $$('.msg-user').length === 4, 12000, 200);
      await waitFor(() => !$('.key-banner'), 6000, 150);
      await sleep(300);
      const last = $$('.msg-assistant').pop();
      const errors = $$('.bubble-error').length;
      const header = txt('.assistant-head', last).replace(/\\s+/g, ' ');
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
        cards, title: txt('.chat-topbar-title strong'), userMsgs: $$('.msg-user').length, assistantMsgs: $$('.msg-assistant').length,
        ctx: txt($$('.ctx-chip')[0]).replace(/\\s+/g, ' '), refs: $$('.ref-chip').map(e => e.innerText.trim()),
        banner: !!$('.key-banner'), header, errors,
        detailsExists: !!details, beforeOpen, summaryText, opened, visibleCards
      };
    `).then(r => {
      assert(r.cards.length === 1 && r.cards[0].title === '费曼学习法·多模型对比' && r.cards[0].meta.includes('8 条') && r.cards[0].meta.includes('备用模型'), 'conversation list not persisted ' + JSON.stringify(r.cards));
      assert(r.title === '费曼学习法·多模型对比' && r.userMsgs === 4 && r.assistantMsgs === 4, 'conversation messages not persisted ' + JSON.stringify({ title: r.title, user: r.userMsgs, assistant: r.assistantMsgs }));
      assert(r.ctx.includes('备用模型') && r.refs.length === 2 && r.refs.includes('🧠 学习方法') && r.refs.includes('🤖 AI 素养') && !r.banner && r.errors === 0, 'conversation settings or key not persisted ' + JSON.stringify({ ctx: r.ctx, refs: r.refs, banner: r.banner, errors: r.errors }));
      assert(r.header.includes('备用模型') && r.header.includes('study-model-x'), 'final assistant header wrong: ' + r.header);
      assert(r.detailsExists && r.beforeOpen === false, 'last citations should be collapsed by default ' + JSON.stringify({ exists: r.detailsExists, open: r.beforeOpen }));
      assert(r.summaryText && r.summaryText.includes('参考来源'), 'citations summary wrong: ' + r.summaryText);
      assert(r.opened === true && r.visibleCards >= 1, 'citations not readable after expand ' + JSON.stringify({ opened: r.opened, visibleCards: r.visibleCards }));
    });

    await run('P7 重启后「我的」：4 个模型仍已配置；打开备用模型显示「编辑 AI 模型」与已存密钥提示（密码框为空），关闭不修改', `
      clickBtn('返回对话列表');
      await waitFor(() => !!$('.conv-card') && !!$('.bottom-nav'), 10000, 200);
      await nav('我的');
      await waitFor(() => $$('.provider-row').length === 4 && $$('.provider-row').every(r => r.innerText.includes('已配置')), 12000, 200);
      const rows = $$('.provider-row').map(r => r.innerText.replace(/\\s+/g, ' '));
      clickContains('.provider-row', '备用模型');
      await waitFor(() => !!$('.sheet') && txt('.sheet h2') === '编辑 AI 模型' && !!$('#provider-key-input'), 10000, 150);
      const sheet = $$('.sheet').pop();
      const opened = { title: txt('h2', sheet), keyHint: txt('.key-saved-hint', sheet), keyType: $('#provider-key-input').type, keyValue: $('#provider-key-input').value, hasStored: !!$('.key-saved-hint', sheet) };
      const closeBtn = $('.sheet-head button[aria-label="关闭"]', sheet);
      if (!closeBtn) throw new Error('provider sheet close button missing');
      closeBtn.click();
      await waitFor(() => !$('.sheet'), 8000, 150);
      await sleep(200);
      return { count: rows.length, allConfigured: rows.every(x => x.includes('已配置')), backup: rows.find(x => x.includes('备用模型')), opened, overlay: !!$('.sheet'), rowsAfter: $$('.provider-row').length };
    `).then(r => {
      assert(r.count === 4 && r.allConfigured && r.backup && r.backup.includes('study-model-x') && r.backup.includes('已配置'), 'provider config lost after restart ' + JSON.stringify({ count: r.count, backup: r.backup }));
      assert(r.opened.title === '编辑 AI 模型' && r.opened.hasStored && r.opened.keyHint.includes('已有密钥保存在系统安全存储中') && r.opened.keyType === 'password' && r.opened.keyValue === '' && !r.overlay && r.rowsAfter === 4, 'stored-key hint UI wrong ' + JSON.stringify(r.opened));
    });

    await run('P8 重置全部数据：确认后 3 座知识岛 / 15 条 / 0 对话 / 0 模型（空状态「还没有 AI 模型」），主题字体恢复', `
      clickContains('.settings-row', '重置全部数据');
      await waitFor(() => !!$('.confirm-dialog'), 8000, 150);
      const confirmTitle = txt('.confirm-dialog h3');
      clickBtn('重置全部数据', $('.confirm-dialog'));
      await waitFor(() => !$('.confirm-dialog') && txt('.profile-copy span').includes('3 座知识岛') && $$('.provider-row').length === 0 && !!$('.provider-empty'), 15000, 200);
      await sleep(300);
      const profile = txt('.profile-copy span');
      const rows = $$('.provider-row').length;
      const emptyEl = $('.provider-empty');
      const providerEmpty = { exists: !!emptyEl, text: emptyEl ? emptyEl.innerText.replace(/\\s+/g, ' ') : null, visible: emptyEl ? emptyEl.getClientRects().length > 0 : false };
      const theme = document.documentElement.dataset.theme, font = document.documentElement.dataset.font;
      await nav('学习台');
      await waitFor(() => JSON.stringify($$('.stat-card strong').map(e => e.innerText.trim())) === JSON.stringify(['3', '15', '0']), 12000, 200);
      const stats = $$('.stat-card strong').map(e => e.innerText.trim());
      const askCard = !!$('.ask-card');
      const recents = $$('.recent-chat').length;
      await nav('知识库');
      await waitFor(() => $$('.kb-card').length === 3, 12000, 200);
      const kbCards = $$('.kb-card').map(c => ({ title: txt('.kb-card-title-row strong', c), count: txt('.kb-count', c) }));
      const summary = txt('.summary-line').replace(/\\s+/g, ' ');
      await nav('对话');
      await waitFor(() => $$('.conv-card').length === 0 && !!$('.bottom-nav'), 12000, 200);
      const convCards = $$('.conv-card').length;
      const emptyChat = document.body.innerText.includes('还没有对话记录');
      await nav('我的');
      await waitFor(() => !!$('.provider-empty') && $$('.provider-row').length === 0, 12000, 200);
      const rowsAfter = $$('.provider-row').length;
      const emptyAfterEl = $('.provider-empty');
      const emptyAfter = !!emptyAfterEl && emptyAfterEl.innerText.includes('还没有 AI 模型');
      const sheet = !!$('.sheet');
      return { confirmTitle, profile, rows, providerEmpty, theme, font, stats, askCard, recents, kbCards, summary, convCards, emptyChat, rowsAfter, emptyAfter, sheet };
    `).then(r => {
      assert(r.confirmTitle === '重置全部数据？', 'reset confirm missing: ' + r.confirmTitle);
      assert(r.profile.includes('3 座知识岛') && r.profile.includes('15 条笔记') && r.profile.includes('0 个对话') && r.rows === 0, 'reset state wrong ' + JSON.stringify({ profile: r.profile, rows: r.rows }));
      assert(r.providerEmpty.exists && r.providerEmpty.visible && r.providerEmpty.text.includes('还没有 AI 模型'), 'provider empty state wrong ' + JSON.stringify(r.providerEmpty));
      assert(r.theme === 'light' && r.font === 'standard', 'appearance not reset ' + JSON.stringify({ theme: r.theme, font: r.font }));
      assert(JSON.stringify(r.stats) === JSON.stringify(['3', '15', '0']) && r.askCard && r.recents === 0, 'home after reset wrong ' + JSON.stringify({ stats: r.stats, askCard: r.askCard, recents: r.recents }));
      assert(r.kbCards.length === 3 && r.kbCards.every(c => c.count === '5 条') && r.summary.includes('15 条学习笔记') && r.summary.includes('已掌握 0'), 'knowledge bases after reset wrong ' + JSON.stringify({ kbCards: r.kbCards, summary: r.summary }));
      assert(r.convCards === 0 && r.emptyChat, 'conversations not cleared');
      assert(r.rowsAfter === 0 && r.emptyAfter && !r.sheet, 'provider rows/empty state after reset wrong ' + JSON.stringify({ rowsAfter: r.rowsAfter, emptyAfter: r.emptyAfter, sheet: r.sheet }));
    });
    console.log('PERSISTENCE_AFTER_AND_RESET_OK');
  } finally { cdp.close(); }
})().catch(e => { console.error(e.stack || e.message); process.exit(1); });
