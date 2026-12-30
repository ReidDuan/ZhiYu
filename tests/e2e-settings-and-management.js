// E2E v1.2 第二部分：添加自定义 AI「备用模型」（OpenAI 兼容 + 获取模型 + API 测试）、切换模型继续对话、
// 重命名、无知识库的通用对话（不再有离线助手）、清空/删除对话、外观、团队与隐私说明。
// 依赖：e2e-import-and-chat.js 之后（当前在唯一主对话内；3 个 provider；标题「费曼学习法的核心步骤是什么？」；
// 3 user + 3 assistant；活动 provider 为 Gemini Mock；5 KB/19 条/2 掌握；mock 监听 8787）。
// 结束状态：4 个 provider 全部已配置；仅 1 个主对话「费曼学习法·多模型对比」（4+4 = 8 条消息，
// provider 备用模型/study-model-x，引用 2 个知识库）；主题 light / 字体 standard。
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
    await run('E1 添加自定义 AI「备用模型」：默认 OpenAI 兼容 / 获取模型 study-model-x / API 测试成功后保存', `
      if ($('.chat-topbar')) {
        clickBtn('返回对话列表');
        await waitFor(() => !!$('.conv-card') && !!$('.bottom-nav'), 10000, 200);
      }
      await nav('我的');
      await waitFor(() => $$('.provider-row').length === 3 && !!$('.provider-row'), 10000, 150);
      const h1 = txt('h1');
      const rows0 = $$('.provider-row').length;
      clickBtn('添加');
      await waitFor(() => !!$('.sheet') && txt('.sheet h2') === '添加 AI 模型', 10000, 150);
      let sheet = $$('.sheet').pop();
      const title = txt('h2', sheet);
      const protocolEl = $('.protocol-option.selected', sheet);
      const defaultProtocol = protocolEl ? protocolEl.getAttribute('data-protocol') : null;
      await fill($('#provider-name-input'), '备用模型');
      await fill($('#provider-key-input'), 'test-key');
      await fill($('#provider-url-input'), 'http://127.0.0.1:8787/v1');
      await sleep(250);
      clickBtn('获取模型', sheet);
      await waitFor(() => $$('#provider-model-options .model-option').some(o => o.innerText.trim() === 'study-model-x'), 15000, 200);
      const models = $$('#provider-model-options .model-option').map(o => o.innerText.trim());
      $$('#provider-model-options .model-option').find(o => o.innerText.trim() === 'study-model-x').click();
      await waitFor(() => { const m = $('#provider-model-input'); return m && m.value === 'study-model-x'; }, 6000, 150);
      const modelValue = $('#provider-model-input').value;
      clickBtn('API 测试', sheet);
      await waitFor(() => { const el = $('.inline-message.success', sheet); return el && el.innerText.includes('连接成功'); }, 15000, 200);
      const testMsg = txt('.inline-message.success', sheet);
      await waitFor(() => { const b = $('#provider-save-btn'); return b && !b.disabled; }, 6000, 150);
      $('#provider-save-btn').click();
      await waitFor(() => !$('.sheet') && $$('.provider-row').length === 4 && $$('.provider-row').some(r => r.innerText.includes('备用模型') && r.innerText.includes('已配置')), 15000, 200);
      await sleep(250);
      const rows = $$('.provider-row').map(r => r.innerText.replace(/\\s+/g, ' '));
      const custom = rows.find(x => x.includes('备用模型'));
      const pageText = document.body.innerText;
      return {
        h1, rows0, title, defaultProtocol, models, modelValue, testMsg,
        rowCount: rows.length, custom, overlay: !!$('.sheet'),
        forbiddenLegacy: ['我的学习模型', '知屿导读助手'].filter(t => pageText.includes(t))
      };
    `).then(r => {
      assert(r.h1 === '我的' && r.rows0 === 3 && r.title === '添加 AI 模型', 'provider sheet wrong ' + JSON.stringify({ h1: r.h1, rows0: r.rows0, title: r.title }));
      assert(r.defaultProtocol === 'openai', 'default protocol should be openai: ' + r.defaultProtocol);
      assert(r.models.includes('study-model-x') && r.modelValue === 'study-model-x', 'fetch/select model failed ' + JSON.stringify({ models: r.models, modelValue: r.modelValue }));
      assert(r.testMsg && r.testMsg.includes('连接成功') && !r.overlay, 'connection test/save overlay wrong ' + JSON.stringify({ testMsg: r.testMsg, overlay: r.overlay }));
      assert(r.rowCount === 4 && r.custom && r.custom.includes('备用模型') && r.custom.includes('study-model-x') && r.custom.includes('OpenAI 兼容') && r.custom.includes('已配置'), 'custom provider row wrong: ' + r.custom);
      assert(r.forbiddenLegacy.length === 0, 'legacy provider text still shown: ' + JSON.stringify(r.forbiddenLegacy));
    });

    await run('E2 返回对话：切换为「备用模型」并提问「换一个模型，再讲讲费曼学习法」；流式回答与来源正常', `
      await nav('对话');
      await waitFor(() => $$('.conv-card').length === 1 && !!$('.conv-main'), 10000, 150);
      const cardTitle = txt('.conv-top strong');
      $$('.conv-main')[0].click();
      await waitFor(() => !!$('#chat-input') && $$('.msg-assistant').length === 3 && $$('.msg-user').length === 3, 12000, 200);
      await waitFor(() => !$('.key-banner'), 6000, 150);
      await sleep(250);
      const ctxBefore = txt($$('.ctx-chip')[0]).replace(/\\s+/g, ' ');
      const errorsBefore = $$('.bubble-error').length;
      $$('.ctx-chip')[0].click();
      await waitFor(() => !!$('.sheet') && txt('.sheet h2') === '对话设置', 10000, 150);
      const sheet = $$('.sheet').pop();
      const sheetTitle = txt('h2', sheet);
      clickContains('.provider-option', '备用模型', sheet);
      await waitFor(() => (txt('.provider-option.selected .po-name strong', sheet) || '').includes('备用模型'), 6000, 150);
      await clickBtnReady('保存设置', sheet, 8000);
      await waitFor(() => !$('.sheet') && (txt($$('.ctx-chip')[0]) || '').includes('备用模型') && !$('.key-banner'), 12000, 150);
      await sleep(250);
      const ctx = txt($$('.ctx-chip')[0]).replace(/\\s+/g, ' ');
      const banner = !!$('.key-banner');
      const before = $$('.msg-assistant').length;
      await fill($('#chat-input'), '换一个模型，再讲讲费曼学习法');
      await clickBtnReady('发送', document, 8000);
      await waitIdle(30000);
      await waitFor(() => $$('.msg-assistant').length === before + 1 && $$('.msg-user').length === before + 1 && !$('.send-btn.stop') && !$('.streaming-msg') && !$('.typing'), 25000, 150);
      await sleep(300);
      const msgs = $$('.msg-assistant');
      const last = msgs[msgs.length - 1];
      const details = last.querySelector('details.citations');
      return {
        cardTitle, ctxBefore, errorsBefore, sheetTitle, ctx, banner, before,
        after: msgs.length, userCount: $$('.msg-user').length, errors: $$('.bubble-error').length, stop: !!$('.send-btn.stop'),
        header: txt('.assistant-head', last).replace(/\\s+/g, ' '),
        answer: txt('.markdown-body', last),
        detailsExists: !!details,
        detailsOpen: details ? details.open : null,
        citationsSummary: details ? txt('summary.citations-title', details) : null,
        title: txt('.chat-topbar-title strong')
      };
    `).then(r => {
      assert(r.cardTitle === '费曼学习法的核心步骤是什么？' && r.ctxBefore.includes('Gemini Mock') && r.errorsBefore === 0, 'chat reload wrong ' + JSON.stringify({ cardTitle: r.cardTitle, ctxBefore: r.ctxBefore, errorsBefore: r.errorsBefore }));
      assert(r.sheetTitle === '对话设置' && r.ctx.includes('备用模型') && !r.banner, 'model switch wrong ' + JSON.stringify({ sheetTitle: r.sheetTitle, ctx: r.ctx, banner: r.banner }));
      assert(r.after === 4 && r.userCount === 4 && r.before === 3 && r.errors === 0 && !r.stop, 'custom model answer message count wrong ' + JSON.stringify({ before: r.before, after: r.after, user: r.userCount, errors: r.errors }));
      assert(r.answer && r.answer.includes('联网回答') && r.header.includes('备用模型') && r.header.includes('study-model-x'), 'custom answer header/text wrong ' + JSON.stringify({ header: r.header, answer: r.answer }));
      assert(r.detailsExists && r.detailsOpen === false, 'citations details should exist and be collapsed by default: ' + JSON.stringify({ exists: r.detailsExists, open: r.detailsOpen }));
      assert(r.citationsSummary && r.citationsSummary.includes('参考来源'), 'citations summary wrong: ' + r.citationsSummary);
      assert(r.title === '费曼学习法的核心步骤是什么？', 'title changed unexpectedly: ' + r.title);
    });

    await run('E3 重命名对话为「费曼学习法·多模型对比」', `
      clickBtn('对话操作', $('.chat-topbar'));
      await waitFor(() => !!$('.sheet') && txt('.sheet h2') === '对话操作', 8000, 150);
      let sheet = $$('.sheet').pop();
      const menuTitle = txt('h2', sheet);
      const rows = $$('.action-row strong', sheet).map(e => e.innerText.trim());
      clickContains('.action-row', '重命名对话', sheet);
      await waitFor(() => !!$('.sheet') && txt('.sheet h2') === '重命名对话' && !!$('#rename-chat-input'), 8000, 150);
      sheet = $$('.sheet').pop();
      const renameTitle = txt('h2', sheet);
      const oldValue = $('#rename-chat-input').value;
      await fill($('#rename-chat-input'), '费曼学习法·多模型对比');
      await clickBtnReady('保存名称', sheet, 8000);
      await waitFor(() => !$('.sheet') && txt('.chat-topbar-title strong') === '费曼学习法·多模型对比', 10000, 150);
      return { menuTitle, rows, renameTitle, oldValue, topbar: txt('.chat-topbar-title strong'), overlay: !!$('.sheet') };
    `).then(r => {
      assert(r.menuTitle === '对话操作' && r.rows.length === 3 && r.rows.includes('重命名对话'), 'menu wrong ' + JSON.stringify(r.rows));
      assert(r.renameTitle === '重命名对话' && r.oldValue === '费曼学习法的核心步骤是什么？', 'rename prefill wrong ' + JSON.stringify({ renameTitle: r.renameTitle, oldValue: r.oldValue }));
      assert(r.topbar === '费曼学习法·多模型对比' && !r.overlay, 'rename failed');
    });

    await run('E4 返回对话列表：主对话保留并显示新标题 / 备用模型 / 引用 2 个知识库 / 8 条', `
      clickBtn('返回对话列表');
      await waitFor(() => !!$('.conv-card') && !!$('.bottom-nav'), 10000, 150);
      await sleep(250);
      const cards = $$('.conv-card');
      return { count: cards.length, title: txt('.conv-top strong', cards[0]), meta: txt('.conv-meta', cards[0]).replace(/\\s+/g, ' '), nav: !!$('.bottom-nav'), h1: txt('h1') };
    `).then(r => {
      assert(r.count === 1 && r.title === '费曼学习法·多模型对比' && r.meta.includes('备用模型') && r.meta.includes('引用 2 个知识库') && r.meta.includes('8 条') && r.nav && r.h1 === '对话', 'conversation card wrong ' + JSON.stringify(r));
    });

    await run('E5 新建无知识库对话：显式选择备用模型，清空到已选 0 个，问候得到通用回答且无来源', `
      clickBtn('新建对话');
      await waitFor(() => !!$('.sheet') && txt('.sheet h2') === '新建对话' && $$('.sheet .provider-option').length === 4, 10000, 150);
      let sheet = $$('.sheet').pop();
      const selectedOpt = $('.provider-option.selected', sheet);
      const defaultProvider = selectedOpt ? txt('.po-name strong', selectedOpt) : null;
      clickContains('.setup-kb-tools button', '清空', sheet);
      clickContains('.provider-option', '备用模型', sheet);
      await waitFor(() => norm(txt('.setup-kb-count', sheet)) === '已选0个' && (txt('.provider-option.selected .po-name strong', sheet) || '') === '备用模型', 8000, 150);
      const count = txt('.setup-kb-count', sheet).replace(/\\s+/g, '');
      await clickBtnReady('开始对话', sheet, 8000);
      await waitFor(() => !$('.sheet') && !!$('#chat-input') && !$('.key-banner'), 12000, 200);
      await sleep(300);
      const banner = !!$('.key-banner');
      const refs = $$('.ref-chip').length;
      const noteBefore = txt('.composer-note');
      await fill($('#chat-input'), '你好');
      await clickBtnReady('发送', document, 8000);
      await waitIdle(30000);
      await waitFor(() => $$('.msg-assistant').length === 1 && $$('.msg-user').length === 1 && !$('.send-btn.stop') && !$('.streaming-msg') && !$('.typing'), 25000, 150);
      await sleep(300);
      const last = $$('.msg-assistant').pop();
      const bodyText = document.body.innerText;
      return {
        defaultProvider, count, banner, refs, noteBefore,
        answer: txt('.markdown-body', last),
        citations: $$('.citation-card', last).length,
        citationsDetails: !!last.querySelector('details.citations'),
        header: txt('.assistant-head', last).replace(/\\s+/g, ' '),
        ctx: txt($$('.ctx-chip')[0]).replace(/\\s+/g, ' '),
        title: txt('.chat-topbar-title strong'),
        refsAfter: $$('.ref-chip').length,
        errors: $$('.bubble-error').length,
        stop: !!$('.send-btn.stop'),
        hasOffline: bodyText.includes('离线'),
        hasOfflineName: bodyText.includes('知屿的离线导读助手')
      };
    `).then(r => {
      assert(r.count === '已选0个' && r.refs === 0 && r.refsAfter === 0, 'no-KB setup wrong ' + JSON.stringify({ count: r.count, refs: r.refs, refsAfter: r.refsAfter }));
      assert(!r.banner, 'key banner should not appear for configured provider');
      assert(r.answer && r.answer.includes('通用回答') && !r.answer.includes('离线'), 'generic greeting reply wrong: ' + r.answer);
      assert(r.citations === 0 && r.citationsDetails === false, 'no-KB reply should have no citations');
      assert(r.header.includes('备用模型') && r.header.includes('study-model-x'), 'assistant header wrong: ' + r.header);
      assert(r.ctx.includes('备用模型') && r.title === '你好', 'new chat state wrong ' + JSON.stringify({ ctx: r.ctx, title: r.title }));
      assert(r.errors === 0 && !r.stop, 'unexpected error/streaming state');
      assert(!r.hasOffline && !r.hasOfflineName, 'offline/helper text should be gone');
      assert(r.noteBefore && r.noteBefore.includes('将发送给 备用模型') && !r.noteBefore.includes('离线'), 'composer note wrong: ' + r.noteBefore);
    });

    await run('E6 返回列表：共 2 个对话；清空「你好」对话的消息并删除它，只保留主对话', `
      clickBtn('返回对话列表');
      await waitFor(() => $$('.conv-card').length === 2 && !!$('.bottom-nav'), 10000, 150);
      const before = $$('.conv-card').length;
      const helloCard = () => $$('.conv-card').find(c => txt('.conv-top strong', c) === '你好');
      if (!helloCard()) throw new Error('throwaway conversation not found');
      $('.conv-more', helloCard()).click();
      await waitFor(() => !!$('.sheet') && !!$('.action-row'), 8000, 150);
      clickContains('.action-row', '清空对话消息', $('.sheet'));
      await waitFor(() => !!$('.confirm-dialog'), 8000, 150);
      const clearTitle = txt('.confirm-dialog h3');
      clickBtn('清空消息', $('.confirm-dialog'));
      await waitFor(() => !$('.confirm-dialog') && $$('.conv-card').length === 2 && $$('.conv-card').some(c => txt('.conv-top strong', c) === '新对话' && txt('.conv-meta', c).includes('0 条')), 12000, 200);
      const afterClear = $$('.conv-card').map(c => ({ title: txt('.conv-top strong', c), snippet: txt('.conv-snippet', c), meta: txt('.conv-meta', c).replace(/\\s+/g, ' ') }));
      const newCard = () => $$('.conv-card').find(c => txt('.conv-top strong', c) === '新对话');
      if (!newCard()) throw new Error('cleared conversation title is not 新对话: ' + JSON.stringify(afterClear));
      $('.conv-more', newCard()).click();
      await waitFor(() => !!$('.sheet') && !!$('.action-row'), 8000, 150);
      clickContains('.action-row', '删除对话', $('.sheet'));
      await waitFor(() => !!$('.confirm-dialog'), 8000, 150);
      const delTitle = txt('.confirm-dialog h3');
      clickBtn('删除对话', $('.confirm-dialog'));
      await waitFor(() => !$('.confirm-dialog') && $$('.conv-card').length === 1, 10000, 200);
      await sleep(250);
      return { before, clearTitle, afterClear, delTitle, after: $$('.conv-card').map(c => txt('.conv-top strong', c)), nav: !!$('.bottom-nav'), toast: txt('.toast.show') };
    `).then(r => {
      assert(r.before === 2 && r.clearTitle === '清空全部消息？' && r.delTitle === '删除这个对话？', 'clear/delete flow wrong ' + JSON.stringify({ before: r.before, clearTitle: r.clearTitle, delTitle: r.delTitle }));
      assert(r.afterClear.length === 2 && r.afterClear.some(c => c.title === '新对话' && c.meta.includes('0 条') && c.snippet.includes('还没有消息')), 'clear messages result wrong ' + JSON.stringify(r.afterClear));
      assert(r.after.length === 1 && r.after[0] === '费曼学习法·多模型对比' && r.nav, 'delete conversation result wrong ' + JSON.stringify(r.after));
    });

    await run('E7 外观：深色 / 大号生效，再恢复浅色 / 标准；底部关于与团队入口已移除；隐私说明无内置助手说明；无遗留弹窗', `
      await nav('我的');
      await waitFor(() => $$('.provider-row').length === 4, 10000, 150);
      clickContains('.segmented.three button', '深色');
      await waitFor(() => document.documentElement.dataset.theme === 'dark' && document.documentElement.style.colorScheme === 'dark', 6000, 100);
      const dark = { theme: document.documentElement.dataset.theme, scheme: document.documentElement.style.colorScheme, bodyBg: getComputedStyle(document.body).backgroundColor };
      clickContains('.segmented.two button', '大号');
      await waitFor(() => document.documentElement.dataset.font === 'large' && document.documentElement.style.fontSize === '18px', 6000, 100);
      const large = { font: document.documentElement.dataset.font, size: document.documentElement.style.fontSize, appClass: $('.app-frame').className };
      clickContains('.segmented.three button', '浅色');
      await waitFor(() => document.documentElement.dataset.theme === 'light', 6000, 100);
      clickContains('.segmented.two button', '标准');
      await waitFor(() => document.documentElement.dataset.font === 'standard' && document.documentElement.style.fontSize === '16px', 6000, 100);
      const restored = { theme: document.documentElement.dataset.theme, font: document.documentElement.dataset.font, size: document.documentElement.style.fontSize };
      clickContains('.settings-row', 'AI 与隐私说明');
      await waitFor(() => !!$('.sheet') && txt('.sheet h2') === 'AI 与隐私说明', 8000, 150);
      let sheet = $$('.sheet').pop();
      const privacyBody = txt('.privacy-body', sheet);
      const privacy = {
        title: txt('h2', sheet),
        sections: $$('.privacy-body h3', sheet).length,
        hasKeyText: privacyBody.includes('API Key'),
        hasOfflineName: privacyBody.includes('离线导读助手'),
        hasOffline: privacyBody.includes('离线')
      };
      clickBtn('明白了', sheet);
      await waitFor(() => !$('.sheet'), 8000, 150);
      await sleep(250);
      const pageText = document.body.innerText;
      return {
        dark, large, restored, privacy,
        removedAbout: !!$('.about-card') || !!findBtn('认识团队'),
        overlay: !!$('.sheet'), providerRows: $$('.provider-row').length,
        legacyOnPage: ['我的学习模型', '知屿导读助手', '离线'].filter(t => pageText.includes(t))
      };
    `).then(r => {
      assert(r.dark.theme === 'dark' && r.dark.scheme === 'dark', 'dark theme failed ' + JSON.stringify(r.dark));
      assert(r.large.font === 'large' && r.large.size === '18px', 'large font failed ' + JSON.stringify(r.large));
      assert(r.restored.theme === 'light' && r.restored.font === 'standard' && r.restored.size === '16px', 'appearance restore failed ' + JSON.stringify(r.restored));
      assert(r.privacy.title === 'AI 与隐私说明' && r.privacy.sections >= 6 && r.privacy.hasKeyText, 'privacy sheet wrong ' + JSON.stringify(r.privacy));
      assert(!r.privacy.hasOfflineName && !r.privacy.hasOffline, 'privacy should not mention the offline assistant: ' + JSON.stringify(r.privacy));
      assert(!r.removedAbout, 'the About/team section should be removed: ' + JSON.stringify({ removedAbout: r.removedAbout }));
      assert(!r.overlay && r.providerRows === 4 && r.legacyOnPage.length === 0, 'sheet not closed or legacy text present ' + JSON.stringify({ overlay: r.overlay, providerRows: r.providerRows, legacy: r.legacyOnPage }));
    });

    console.log('SETTINGS_MANAGEMENT_E2E_OK');
  } finally {
    cdp.close();
  }
}

main().catch(e => { console.error(e.stack || e.message); process.exit(1); });
