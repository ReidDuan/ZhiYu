// E2E v1.2 第一部分：知识库导入/导出与安全、搜索；多模型对话（Mock AI → Claude Mock → Gemini Mock）、
// 参考来源默认折叠与展开阅读、对话内切换模型、最终状态校验。
// 依赖（见 .test-temp/v12-e2e-plan.md）：
//   1) e2e-v12-models 后：3 个 provider（Mock AI/openai/zhiyu-mock、Claude Mock/claude/claude-mock、
//      Gemini Mock/gemini/gemini-mock），3 KB/15 条/0 掌握，0 个对话，LastProviderId 为空；
//   2) e2e-knowledge 后：4 KB/17 条/2 掌握，当前在「高数复盘」详情页，未创建对话；
//   3) mock 服务监听 127.0.0.1:8787（OpenAI/Claude/Gemini 三协议），任意非空 Key 通过。
// 结束状态：5 KB/19 条/2 掌握；主对话标题「费曼学习法的核心步骤是什么？」，3 user + 3 assistant = 6 条消息，
// 活动 provider 为 Gemini Mock，引用 2 个知识库（学习方法、AI 素养）。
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
    // ---------- 导入 / 导出 / 安全 / 搜索 ----------
    await run('C1 返回知识库列表：4 个知识库 / 17 条', `
      if ($('.detail-bar')) {
        clickBtn('返回知识库列表');
        await waitFor(() => !$('.detail-bar') && !!$('.bottom-nav') && $$('.kb-card').length === 4, 12000, 200);
      }
      await waitFor(() => !!$('.summary-line') && txt('.summary-line').includes('4 座知识岛'), 8000, 150);
      return { cards: $$('.kb-card').length, summary: txt('.summary-line').replace(/\\s+/g, ' '), nav: !!$('.bottom-nav') };
    `).then(r => {
      assert(r.cards === 4 && r.summary.includes('4 座知识岛') && r.summary.includes('17 条学习笔记') && r.nav, 'knowledge list state wrong ' + JSON.stringify(r));
    });

    await run('C2 粘贴导入 JSON 知识库「英语词根」：出现第 5 个知识库与 2 个条目', `
      clickContains('.transfer-actions button', '导入');
      await waitFor(() => !!$('.sheet') && $$('.import-tabs button').length >= 2, 10000, 150);
      let sheet = $$('.sheet').pop();
      clickContains('.import-tabs button', 'JSON', sheet);
      await waitFor(() => !!$('.sheet textarea'), 8000, 150);
      const payload = JSON.stringify({
        format: 'zhiyu-knowledge-bundle', version: 1,
        knowledgeBases: [{
          name: '英语词根', description: '常见拉丁词根速记', icon: '🔤', color: '#7A6016',
          entries: [
            { title: '词根 spect = 看', content: 'spect 表示“看”。inspect 是向里看（检查），respect 是反复看（尊重），spectator 是看的人（观众）。', tags: ['词根', '英语'] },
            { title: '词根 port = 拿 / 运', content: 'port 表示“拿、运、带”。import 是运进来（进口），export 是运出去（出口），portable 是能带的（便携的）。', tags: ['词根', '英语'] }
          ]
        }]
      });
      await fill($('.sheet textarea'), payload);
      await clickBtnReady('导入 JSON', $('.sheet'), 8000);
      await waitFor(() => !$('.sheet') && $$('.kb-card').length === 5, 12000, 200);
      await waitFor(() => txt('.summary-line').includes('5 座知识岛'), 8000, 150);
      const cards = $$('.kb-card');
      const target = cards.find(c => c.innerText.includes('英语词根'));
      return { cardCount: cards.length, summary: txt('.summary-line').replace(/\\s+/g, ' '), hasTarget: !!target, targetText: target ? target.innerText.replace(/\\s+/g, ' ').slice(0, 90) : null, overlay: !!$('.overlay') };
    `).then(r => {
      assert(r.cardCount === 5 && r.hasTarget && r.summary.includes('5 座知识岛') && r.summary.includes('19 条学习笔记') && !r.overlay, 'import failed ' + JSON.stringify(r));
    });

    await run('C3 导入非法 JSON：显示清晰的中文错误且不关闭面板', `
      clickContains('.transfer-actions button', '导入');
      await waitFor(() => !!$('.sheet') && $$('.import-tabs button').length >= 2, 10000, 150);
      let sheet = $$('.sheet').pop();
      clickContains('.import-tabs button', 'JSON', sheet);
      await waitFor(() => !!$('.sheet textarea'), 8000, 150);
      await fill($('.sheet textarea'), '这不是合法的 JSON');
      await clickBtnReady('导入 JSON', $('.sheet'), 8000);
      await waitFor(() => { const s = $$('.sheet').pop(); return s && txt('.inline-message.error', s); }, 10000, 150);
      sheet = $$('.sheet').pop();
      const err = txt('.inline-message.error', sheet);
      clickBtn('取消', sheet);
      await waitFor(() => !$('.sheet'), 8000, 150);
      await sleep(200);
      return { err, cards: $$('.kb-card').length, overlay: !!$('.overlay') };
    `).then(r => {
      assert(r.err && r.err.includes('JSON 解析失败'), 'invalid JSON error missing: ' + r.err);
      assert(r.cards === 5 && !r.overlay, 'invalid import changed list');
    });

    await run('C4 导入带 apiKey 字段的 JSON：忽略多余字段，不产生密钥数据；导出全部后删除测试库', `
      clickContains('.transfer-actions button', '导入');
      await waitFor(() => !!$('.sheet') && $$('.import-tabs button').length >= 2, 10000, 150);
      let sheet = $$('.sheet').pop();
      clickContains('.import-tabs button', 'JSON', sheet);
      await waitFor(() => !!$('.sheet textarea'), 8000, 150);
      const payload = JSON.stringify({ apiKey: 'sk-leak-123', knowledgeBases: [{ name: '越权测试', description: '只应保留知识库字段', icon: '🧪', apiKey: 'sk-should-not-import', entries: [] }] });
      await fill($('.sheet textarea'), payload);
      await clickBtnReady('导入 JSON', $('.sheet'), 8000);
      await waitFor(() => !$('.sheet') && $$('.kb-card').length === 6, 12000, 200);
      const afterImport = $$('.kb-card').length;
      clickContains('.transfer-actions button', '导出全部');
      await waitFor(() => !!$('.sheet textarea'), 10000, 150);
      sheet = $$('.sheet').pop();
      const json = sheet.querySelector('textarea').value;
      const exported = JSON.parse(json);
      const leaks = /sk-leak-123|sk-should-not-import|apiKey/i.test(json);
      const exportNames = exported.knowledgeBases.map(k => k.name);
      clickBtn('关闭', sheet);
      await waitFor(() => !$('.sheet'), 8000, 150);
      await sleep(250);
      const targetMain = $$('.kb-card-main').find(e => e.innerText.includes('越权测试'));
      if (!targetMain) throw new Error('test KB card not found');
      targetMain.click();
      await waitFor(() => txt('.kb-hero h1') === '越权测试', 10000, 200);
      await waitFor(() => !!$('.detail-bar'), 6000, 150);
      await sleep(200);
      const entryCount = $$('.entry-card').length;
      const hero = txt('.kb-hero h1');
      clickBtn('删除知识库');
      await waitFor(() => !!$('.confirm-dialog'), 8000, 150);
      const confirmTitle = txt('.confirm-dialog h3');
      clickBtn('删除知识库', $('.confirm-dialog'));
      await waitFor(() => !$('.confirm-dialog') && $$('.kb-card').length === 5 && !!$('.bottom-nav'), 12000, 200);
      await sleep(250);
      return { afterImport, leaks, exportNames, hero, entryCount, confirmTitle, cards: $$('.kb-card').length, nav: !!$('.bottom-nav') };
    `).then(r => {
      assert(r.afterImport === 6, 'test KB not imported');
      assert(!r.leaks && r.exportNames.includes('越权测试') && r.exportNames.includes('高数复盘') && r.exportNames.includes('英语词根'), 'export leak or missing: ' + JSON.stringify(r));
      assert(r.hero === '越权测试' && r.entryCount === 0 && r.confirmTitle === '删除这座知识岛？' && r.cards === 5 && r.nav, 'cleanup/delete failed ' + JSON.stringify(r));
    });

    await run('C5 知识库搜索：「词根」命中 1 个，无结果时显示空状态并可清空', `
      await fillBy('.search-field input', '词根');
      await waitFor(() => $$('.kb-card').length === 1 && txt('.kb-card-title-row strong') === '英语词根', 10000, 150);
      const one = { count: $$('.kb-card').length, title: txt('.kb-card-title-row strong') };
      $('.search-clear').click();
      await waitFor(() => $$('.kb-card').length === 5, 10000, 150);
      await fillBy('.search-field input', 'zzzz-no-result');
      await waitFor(() => $$('.kb-card').length === 0 && document.body.innerText.includes('没有找到'), 10000, 150);
      const none = { count: $$('.kb-card').length, hasEmpty: document.body.innerText.includes('没有找到') };
      clickBtn('清空搜索');
      await waitFor(() => $$('.kb-card').length === 5, 10000, 150);
      return { one, none, restored: $$('.kb-card').length };
    `).then(r => {
      assert(r.one.count === 1 && r.one.title === '英语词根', 'KB search failed ' + JSON.stringify(r.one));
      assert(r.none.count === 0 && r.none.hasEmpty && r.restored === 5, 'KB empty search failed');
    });

    // ---------- 联网多模型对话（v1.2，不再有离线/DeepSeek 预设） ----------
    await run('D1 新建对话：3 个模型默认 Mock AI，5 个知识库；取消「表达与写作」后已选 2 个', `
      await nav('对话');
      await waitFor(() => txt('h1') === '对话' && $$('.conv-card').length === 0 && !!$('button[aria-label="新建对话"]'), 10000, 150);
      const listState = { h1: txt('h1'), intro: !!$('.chat-intro-card'), newChatBtn: !!$('button[aria-label="新建对话"]'), convs: $$('.conv-card').length, empty: document.body.innerText.includes('还没有对话记录') };
      $('button[aria-label="新建对话"]').click();
      await waitFor(() => !!$('.sheet') && $$('.sheet .provider-option').length === 3 && $$('.sheet .kb-option').length === 5, 10000, 150);
      const sheet = $$('.sheet').pop();
      const providerInfo = $$('.provider-option', sheet).map(p => ({ name: txt('.po-name strong', p), selected: p.classList.contains('selected') }));
      const kbCount = $$('.kb-option', sheet).length;
      const writing = $$('.kb-option', sheet).find(k => k.innerText.includes('表达与写作'));
      if (!writing) throw new Error('KB 表达与写作 missing');
      if (!writing.classList.contains('selected')) throw new Error('表达与写作 should be selected by default: ' + writing.className);
      writing.click();
      await waitFor(() => norm(txt('.setup-kb-count', sheet)) === '已选2个', 8000, 150);
      const countText = txt('.setup-kb-count', sheet).replace(/\\s+/g, '');
      const selectedKbs = $$('.kb-option.selected', sheet).map(k => txt('strong', k));
      await clickBtnReady('开始对话', sheet, 8000);
      await waitFor(() => !$('.sheet') && !!$('#chat-input'), 12000, 200);
      await sleep(350);
      return {
        listState, providerInfo, kbCount, countText, selectedKbs,
        input: !!$('#chat-input'), kbBanner: !!$('.key-banner'), topTitle: txt('.chat-topbar-title strong'),
        refs: $$('.ref-chip').map(e => e.innerText.trim()), composerNote: txt('.composer-note'),
        nav: !!$('.bottom-nav'), errors: $$('.bubble-error').length, stop: !!$('.send-btn.stop')
      };
    `).then(r => {
      assert(r.listState.h1 === '对话' && r.listState.convs === 0 && !r.listState.intro && r.listState.newChatBtn && r.listState.empty, 'chat list initial wrong ' + JSON.stringify(r.listState));
      assert(r.providerInfo.length === 3 && JSON.stringify(r.providerInfo.map(p => p.name)) === JSON.stringify(['Mock AI', 'Claude Mock', 'Gemini Mock']), 'provider list wrong ' + JSON.stringify(r.providerInfo));
      assert(r.providerInfo.filter(p => p.selected).length === 1 && r.providerInfo[0].selected, 'default provider should be Mock AI ' + JSON.stringify(r.providerInfo));
      assert(r.kbCount === 5 && r.countText.includes('已选2个'), 'kb selection wrong ' + r.countText + ' selected=' + JSON.stringify(r.selectedKbs));
      assert(r.selectedKbs.length === 2 && r.selectedKbs.some(x => x.includes('学习方法')) && r.selectedKbs.some(x => x.includes('AI 素养')) && !r.selectedKbs.some(x => x.includes('表达与写作')), 'selected KBs wrong ' + JSON.stringify(r.selectedKbs));
      assert(r.input && !r.kbBanner && !r.nav && r.topTitle === '新对话', 'chat session UI wrong ' + JSON.stringify(r));
      assert(r.refs.length === 2 && r.refs.includes('🧠 学习方法') && r.refs.includes('🤖 AI 素养') && !r.refs.some(x => x.includes('表达与写作')), 'refs wrong ' + JSON.stringify(r.refs));
      assert(r.errors === 0 && !r.stop, 'unexpected error/streaming state in fresh chat');
    });

    await run('D2 用 Mock AI 提问「费曼学习法的核心步骤是什么？」：流式完成，回答、来源、标题与提示正确', `
      await fill($('#chat-input'), '费曼学习法的核心步骤是什么？');
      const t0 = performance.now();
      await clickBtnReady('发送', document, 8000);
      await waitIdle(30000);
      await waitFor(() => $$('.msg-assistant').length === 1 && $$('.msg-user').length === 1 && !$('.send-btn.stop') && !$('.streaming-msg') && !$('.typing'), 25000, 150);
      await sleep(300);
      const ms = Math.round(performance.now() - t0);
      const msgs = $$('.msg-assistant');
      const last = msgs[msgs.length - 1];
      return {
        ms, assistantCount: msgs.length, userCount: $$('.msg-user').length,
        header: txt('.assistant-head', last).replace(/\\s+/g, ' '),
        answer: txt('.markdown-body', last),
        title: txt('.chat-topbar-title strong'),
        composerNote: txt('.composer-note'),
        errors: $$('.bubble-error').length,
        stop: !!$('.send-btn.stop'),
        citationsTitle: txt('details.citations summary.citations-title', last)
      };
    `).then(r => {
      assert(r.assistantCount === 1 && r.userCount === 1, 'message counts wrong ' + r.assistantCount + '/' + r.userCount);
      assert(!r.stop, 'streaming not finished');
      assert(r.answer && r.answer.includes('本地模拟模型的联网回答') && r.answer.includes('费曼学习法'), 'mock answer wrong: ' + r.answer);
      assert(r.header.includes('Mock AI') && r.header.includes('zhiyu-mock'), 'assistant header wrong: ' + r.header);
      assert(r.title === '费曼学习法的核心步骤是什么？', 'title wrong: ' + r.title);
      assert(r.composerNote && r.composerNote.includes('将发送给 Mock AI') && !r.composerNote.includes('离线'), 'composer note wrong: ' + r.composerNote);
      assert(r.errors === 0, 'unexpected error bubble');
      assert(r.citationsTitle && r.citationsTitle.includes('参考来源'), 'citations summary missing: ' + r.citationsTitle);
    });

    await run('D3 参考来源默认折叠：展开后点击首个来源打开阅读层，返回仍在原对话', `
      const first = $$('.msg-assistant')[0];
      const details = first.querySelector('details.citations');
      if (!details) throw new Error('citations details missing');
      const before = {
        open: details.open,
        hasOpenAttr: details.hasAttribute('open'),
        summary: txt('summary.citations-title', details),
        cards: $$('.citation-card', details).length
      };
      const summary = details.querySelector('summary.citations-title');
      if (!summary) throw new Error('citations summary missing');
      summary.click();
      await waitFor(() => details.open === true, 6000, 100);
      await sleep(200);
      const opened = {
        open: details.open,
        summary: txt('summary.citations-title', details),
        cards: $$('.citation-card', details).filter(c => c.getClientRects().length > 0).length
      };
      const card = details.querySelector('.citation-card');
      if (!card) throw new Error('no citation card after expand');
      if (card.disabled) throw new Error('citation card disabled');
      card.click();
      await waitFor(() => !!$('.reader-title') && !!$('.reader-overlay'), 10000, 200);
      await sleep(250);
      const reader = { open: !!$('.reader-overlay'), title: txt('.reader-title') };
      clickBtn('返回', $('.reader-overlay'));
      await waitFor(() => !$('.reader-overlay'), 8000, 150);
      await sleep(250);
      return {
        before, opened, reader, chat: !!$('#chat-input'), title: txt('.chat-topbar-title strong'),
        messages: $$('.msg-assistant').length, errors: $$('.bubble-error').length
      };
    `).then(r => {
      assert(r.before.open === false && r.before.hasOpenAttr === false, 'citations should be collapsed by default');
      assert(r.before.summary && r.before.summary.includes('参考来源'), 'summary text wrong: ' + r.before.summary);
      assert(r.opened.open === true && r.opened.cards >= 1, 'citation cards not visible after expand ' + JSON.stringify(r.opened));
      assert(r.reader.open && r.reader.title === '费曼学习法', 'reader title wrong: ' + JSON.stringify(r.reader));
      assert(r.chat && r.title === '费曼学习法的核心步骤是什么？' && r.messages === 1 && r.errors === 0, 'not back in original conversation ' + JSON.stringify({ chat: r.chat, title: r.title, messages: r.messages, errors: r.errors }));
    });

    await run('D4 切换 Claude Mock 并追问「它常见的误区有哪些？」：流式完成，新回复来源默认折叠', `
      $$('.ctx-chip')[0].click();
      await waitFor(() => !!$('.sheet') && txt('.sheet h2') === '对话设置' && $$('.sheet .provider-option').length === 3, 10000, 150);
      let sheet = $$('.sheet').pop();
      const sheetTitle = txt('h2', sheet);
      clickContains('.provider-option', 'Claude Mock', sheet);
      await waitFor(() => (txt('.provider-option.selected .po-name strong', sheet) || '').includes('Claude Mock'), 6000, 150);
      await clickBtnReady('保存设置', sheet, 8000);
      await waitFor(() => !$('.sheet') && (txt($$('.ctx-chip')[0]) || '').includes('Claude Mock'), 12000, 150);
      await sleep(250);
      const ctx = txt($$('.ctx-chip')[0]).replace(/\\s+/g, ' ');
      const banner = !!$('.key-banner');
      const before = $$('.msg-assistant').length;
      await fill($('#chat-input'), '它常见的误区有哪些？');
      await clickBtnReady('发送', document, 8000);
      await waitIdle(30000);
      await waitFor(() => $$('.msg-assistant').length === 2 && $$('.msg-user').length === 2 && !$('.send-btn.stop') && !$('.streaming-msg') && !$('.typing'), 25000, 150);
      await sleep(300);
      const msgs = $$('.msg-assistant');
      const last = msgs[msgs.length - 1];
      const details = last.querySelector('details.citations');
      return {
        sheetTitle, ctx, banner, before, assistantCount: msgs.length, userCount: $$('.msg-user').length,
        header: txt('.assistant-head', last).replace(/\\s+/g, ' '),
        answer: txt('.markdown-body', last),
        errors: $$('.bubble-error').length,
        stop: !!$('.send-btn.stop'),
        detailsExists: !!details,
        detailsOpen: details ? details.open : null,
        citationsSummary: details ? txt('summary.citations-title', details) : null,
        title: txt('.chat-topbar-title strong')
      };
    `).then(r => {
      assert(r.sheetTitle === '对话设置' && r.ctx.includes('Claude Mock') && !r.banner, 'switch to Claude Mock failed: ' + JSON.stringify({ ctx: r.ctx, banner: r.banner }));
      assert(r.assistantCount === 2 && r.userCount === 2 && r.before === 1, 'message counts wrong ' + JSON.stringify({ before: r.before, assistant: r.assistantCount, user: r.userCount }));
      assert(r.header.includes('Claude Mock') && r.header.includes('claude-mock'), 'assistant header wrong: ' + r.header);
      assert(r.answer && r.answer.includes('联网回答'), 'mock answer wrong: ' + r.answer);
      assert(r.errors === 0 && !r.stop, 'error/streaming state wrong');
      assert(r.detailsExists && r.detailsOpen === false, 'follow-up citations should exist and be collapsed: ' + JSON.stringify({ detailsExists: r.detailsExists, detailsOpen: r.detailsOpen }));
      assert(r.citationsSummary && r.citationsSummary.includes('参考来源'), 'citations summary wrong: ' + r.citationsSummary);
      assert(r.title === '费曼学习法的核心步骤是什么？', 'title changed unexpectedly: ' + r.title);
    });

    await run('D5 切换 Gemini Mock 并问「帮我梳理所选知识库的核心脉络」：流式完成，来源默认折叠', `
      $$('.ctx-chip')[0].click();
      await waitFor(() => !!$('.sheet') && txt('.sheet h2') === '对话设置', 10000, 150);
      let sheet = $$('.sheet').pop();
      clickContains('.provider-option', 'Gemini Mock', sheet);
      await waitFor(() => (txt('.provider-option.selected .po-name strong', sheet) || '').includes('Gemini Mock'), 6000, 150);
      await clickBtnReady('保存设置', sheet, 8000);
      await waitFor(() => !$('.sheet') && (txt($$('.ctx-chip')[0]) || '').includes('Gemini Mock') && !$('.key-banner'), 12000, 150);
      await sleep(250);
      const banner = !!$('.key-banner');
      await fill($('#chat-input'), '帮我梳理所选知识库的核心脉络');
      await clickBtnReady('发送', document, 8000);
      await waitIdle(30000);
      await waitFor(() => $$('.msg-assistant').length === 3 && $$('.msg-user').length === 3 && !$('.send-btn.stop') && !$('.streaming-msg') && !$('.typing'), 25000, 150);
      await sleep(300);
      const msgs = $$('.msg-assistant');
      const last = msgs[msgs.length - 1];
      const details = last.querySelector('details.citations');
      return {
        banner, assistantCount: msgs.length, userCount: $$('.msg-user').length,
        header: txt('.assistant-head', last).replace(/\\s+/g, ' '),
        answer: txt('.markdown-body', last),
        errors: $$('.bubble-error').length,
        stop: !!$('.send-btn.stop'),
        detailsExists: !!details,
        detailsOpen: details ? details.open : null,
        ctx: txt($$('.ctx-chip')[0]).replace(/\\s+/g, ' '),
        title: txt('.chat-topbar-title strong')
      };
    `).then(r => {
      assert(!r.banner && r.ctx.includes('Gemini Mock'), 'switch to Gemini Mock failed: ' + JSON.stringify({ ctx: r.ctx, banner: r.banner }));
      assert(r.assistantCount === 3 && r.userCount === 3, 'message counts wrong ' + r.assistantCount + '/' + r.userCount);
      assert(r.header.includes('Gemini Mock') && r.header.includes('gemini-mock'), 'assistant header wrong: ' + r.header);
      assert(r.answer && r.answer.includes('联网回答'), 'mock answer wrong: ' + r.answer);
      assert(r.errors === 0 && !r.stop, 'error/streaming state wrong');
      assert(r.detailsExists && r.detailsOpen === false, 'citations should exist and be collapsed: ' + JSON.stringify({ detailsExists: r.detailsExists, detailsOpen: r.detailsOpen }));
      assert(r.title === '费曼学习法的核心步骤是什么？', 'title changed unexpectedly: ' + r.title);
    });

    await run('D6 最终状态：标题不变，3 问 3 答，0 错误，ctx Gemini Mock，引用 2 个知识库', `
      return {
        title: txt('.chat-topbar-title strong'),
        userCount: $$('.msg-user').length,
        assistantCount: $$('.msg-assistant').length,
        errors: $$('.bubble-error').length,
        stop: !!$('.send-btn.stop'),
        banner: !!$('.key-banner'),
        ctx: txt($$('.ctx-chip')[0]).replace(/\\s+/g, ' '),
        refs: $$('.ref-chip').map(e => e.innerText.trim()),
        headers: $$('.assistant-head').map(e => e.innerText.replace(/\\s+/g, ' '))
      };
    `).then(r => {
      assert(r.title === '费曼学习法的核心步骤是什么？', 'final title wrong: ' + r.title);
      assert(r.userCount === 3 && r.assistantCount === 3, 'final message counts wrong: ' + r.userCount + '/' + r.assistantCount);
      assert(r.errors === 0 && !r.stop, 'final error/streaming state wrong');
      assert(!r.banner, 'key banner should not appear');
      assert(r.ctx.includes('Gemini Mock'), 'final provider ctx wrong: ' + r.ctx);
      assert(r.refs.length === 2 && r.refs.includes('🧠 学习方法') && r.refs.includes('🤖 AI 素养') && !r.refs.some(x => x.includes('表达与写作')), 'final refs wrong: ' + JSON.stringify(r.refs));
      assert(r.headers.length === 3 && r.headers[0].includes('Mock AI') && r.headers[1].includes('Claude Mock') && r.headers[2].includes('Gemini Mock'), 'assistant headers wrong: ' + JSON.stringify(r.headers));
    });

    console.log('IMPORT_CHAT_PART1_OK');
  } finally {
    cdp.close();
  }
}

main().catch(e => { console.error(e.stack || e.message); process.exit(1); });
