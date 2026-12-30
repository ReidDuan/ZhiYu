// v1.2 E2E：真实 Android 图片选择器 + 真实 DeepSeek（经本机 8788 桥接）的图片/文字对话，
// 以及通过真实界面添加桥接模型、来源默认折叠、待发送图片移除与设置页检查。
// 前置：在 e2e-v11-docs.js 之后（12 个知识库 / 125 条 / 0 掌握、0 provider、0 对话）；
// 8788 桥接已启动（真实 Key 只由桥接进程读取），app 内只填 bridge-dummy-key。
const { connect } = require('../tools/e2e-lib');
const picker = require('../tools/android-picker');
const path = require('path');

const SEED_KBS = ['学习方法', 'AI 素养', '表达与写作'];
const PROVIDER_NAME = 'DeepSeek 实测';
const MODEL = 'deepseek-flash';
const BRIDGE_URL = 'http://127.0.0.1:8788/v1';

function assert(cond, msg) { if (!cond) throw new Error('ASSERT: ' + msg); }
const compact = s => (s || '').replace(/\s+/g, '');

async function main() {
  const cdp = await connect();
  const run = async (name, body) => {
    try {
      const r = await cdp.page(body);
      console.log('PASS  ' + name + (r !== undefined ? '  ' + JSON.stringify(r) : ''));
      return r;
    } catch (e) { console.log('FAIL  ' + name + '  ' + e.message); throw e; }
  };

  const pickChatImage = async (fileName = 'vision-question.png') => {
    const name = picker.pushToDownloads(path.resolve('tests/fixtures', fileName));
    await cdp.page(`
      await waitFor(() => { const f = $('#chat-image-input'); return f && !f.disabled; }, 8000, 150);
      document.querySelector('#chat-image-input').click();
      return true;
    `);
    await picker.pickFileViaPicker(name);
    await cdp.page(`
      await waitFor(() => $$('.composer-pending .pending-preview img').length >= 1 && !$('.pending-loading'), 20000, 200);
      await sleep(300);
      return true;
    `);
  };

  // 等待真实 DeepSeek 回复完成：先等停止按钮消失，再等目标 assistant 渲染完成且无 typing 气泡。
  const waitReply = async (expectedAssistants) => {
    try {
      await cdp.page(`
        await waitIdle(90000);
        await waitFor(() => $$('.msg-assistant').length >= ${expectedAssistants} && !$('.typing') && !$('.send-btn.stop'), 15000, 150);
        await sleep(400);
        return true;
      `);
    } catch (e) {
      throw new Error('等待真实 DeepSeek 回复失败/超时（expectedAssistants=' + expectedAssistants + '）: ' + e.message);
    }
  };

  try {
    // 回到对话列表（前续文档测试可能停在知识库页/详情页）。
    await cdp.page(`
      if ($('.sheet')) { const b = $('.sheet-head button[aria-label="关闭"]'); if (b) b.click(); await sleep(300); }
      if ($('.chat-topbar')) { clickBtn('返回对话列表'); await sleep(500); }
      if ($('.detail-bar')) { clickBtn('返回知识库列表'); await sleep(500); }
      return true;
    `);
    const atNav = await cdp.page(`return { nav: !!$('.bottom-nav'), overlay: !!$('.overlay') || !!$('.sheet') };`);
    if (!atNav.nav || atNav.overlay) {
      try { await cdp.evaluate('location.reload(); true'); } catch (e) { /* 导航可能销毁上下文 */ }
      await new Promise(r => setTimeout(r, 2000));
      await cdp.page(`await waitFor(() => !$('.boot-screen') && !!$('.bottom-nav'), 15000, 200); return true;`);
    }

    // I1：无模型聊天空状态 → 从 .no-provider-banner 点“添加模型”进入设置弹窗，保存桥接 DeepSeek。
    const i1 = await run('I1 无模型聊天空状态，通过真实界面添加桥接 DeepSeek（真实 /models 获取模型 + API 测试 + 保存）', `
      await nav('对话');
      await waitFor(() => !!$('.no-provider-banner'), 8000, 150);
      const banner = { text: txt('.no-provider-banner').replace(/\\s+/g, ' '), hasAdd: !!findBtn('添加模型', $('.no-provider-banner')), rows0: $$('.provider-row').length };
      clickBtn('添加模型', $('.no-provider-banner'));
      await waitFor(() => !!$('.sheet') && txt('.sheet-head h2') === '添加 AI 模型', 10000, 150);
      const form0 = { title: txt('.sheet-head h2'), protocol: $('.protocol-option.selected')?.getAttribute('data-protocol'), keyType: $('#provider-key-input')?.type };
      await fill($('#provider-name-input'), ${JSON.stringify(PROVIDER_NAME)});
      await fill($('#provider-key-input'), 'bridge-dummy-key');
      await fill($('#provider-url-input'), ${JSON.stringify(BRIDGE_URL)});
      const form = { ...form0, keyIsDummy: $('#provider-key-input').value === 'bridge-dummy-key', name: $('#provider-name-input').value, url: $('#provider-url-input').value };
      await waitFor(() => (txt('.field-count') || '').replace(/\\s+/g, '') === '${PROVIDER_NAME.length}/24', 5000, 100);
      await sleep(400);
      await waitFor(() => { const b = $('#provider-fetch-models-btn'); return b && !b.disabled; }, 6000, 120);
      $('#provider-fetch-models-btn').click();
      await waitFor(() => !!$('#provider-model-options .model-option') || !!$('.sheet .inline-message.error[role="alert"]'), 32000, 250);
      const models = $$('#provider-model-options .model-option').map(e => e.innerText.trim());
      const opt = $$('#provider-model-options .model-option').find(e => e.innerText.trim() === ${JSON.stringify(MODEL)});
      if (!opt) throw new Error('获取模型失败或真实 /models 列表缺少 ${MODEL}: ' + (txt('.sheet .inline-message.error') || ('models=' + models.slice(0, 20).join(','))));
      opt.click();
      await waitFor(() => { const o = $$('#provider-model-options .model-option').find(e => e.innerText.trim() === ${JSON.stringify(MODEL)}); return o && o.classList.contains('selected'); }, 5000, 120);
      await waitFor(() => { const b = $('#provider-test-btn'); return b && !b.disabled; }, 5000, 120);
      $('#provider-test-btn').click();
      await waitFor(() => !!$('.sheet .inline-message.success') || !!$('.sheet .inline-message.error'), 45000, 300);
      const testMsg = txt('.sheet .inline-message.success') || txt('.sheet .inline-message.error');
      if (!$('.sheet .inline-message.success')) throw new Error('桥接 API 测试失败: ' + testMsg);
      await waitFor(() => { const b = $('#provider-save-btn'); return b && !b.disabled; }, 5000, 120);
      const seenToasts = [];
      const t0 = Date.now();
      let rowText = null;
      $('#provider-save-btn').click();
      while (Date.now() - t0 < 20000) {
        const t = txt('.toast');
        if (t && !seenToasts.includes(t)) seenToasts.push(t);
        const row = $$('.provider-row').find(r => r.innerText.includes(${JSON.stringify(PROVIDER_NAME)}));
        if (row && !$('.sheet')) {
          rowText = row.innerText.replace(/\\s+/g, ' ');
          if (rowText.includes('已配置') && seenToasts.some(x => x.includes('已保存'))) break;
        }
        await sleep(120);
      }
      if (!rowText) throw new Error('保存后未出现模型行或弹窗未关闭; toasts=' + seenToasts.join(' | '));
      return { banner, form, models, testMsg, row: rowText, sheetGone: !$('.sheet'), toasts: seenToasts };
    `);
    assert(i1.banner.text.includes('还没有 AI 模型') && i1.banner.hasAdd && i1.banner.rows0 === 0, 'no-provider chat empty state wrong ' + JSON.stringify(i1.banner));
    assert(i1.form.title === '添加 AI 模型' && i1.form.protocol === 'openai' && i1.form.keyType === 'password' && i1.form.keyIsDummy, 'add-model form defaults wrong ' + JSON.stringify(i1.form));
    assert(i1.form.name === PROVIDER_NAME && i1.form.url === BRIDGE_URL, 'add-model form values not bound');
    assert(i1.models.includes(MODEL), 'bridge /models did not list ' + MODEL + ': ' + i1.models.slice(0, 20).join(','));
    assert(i1.testMsg.includes('连接成功'), 'bridge connection test did not succeed: ' + i1.testMsg);
    assert(i1.sheetGone && i1.row.includes(PROVIDER_NAME) && i1.row.includes(MODEL) && i1.row.includes('OpenAI 兼容') && i1.row.includes('已配置'), 'saved provider row wrong: ' + i1.row);
    assert(i1.toasts.some(t => t.includes('已保存')), 'save toast missing: ' + JSON.stringify(i1.toasts));

    // I2：发起对话，选中桥接模型，默认引用 3 个种子知识库，真实选择器选图进入待发送。
    const i2 = await run('I2 发起对话：选中 DeepSeek 实测，默认引用 3 个种子知识库', `
      await nav('对话');
      await waitFor(() => !!$('button[aria-label="新建对话"]') && !$('.no-provider-banner'), 8000, 150);
      $('button[aria-label="新建对话"]').click();
      await waitFor(() => !!$('.sheet') && txt('.sheet-head h2') === '新建对话', 10000, 150);
      const providerOptions = $$('.provider-option').map(e => e.innerText.replace(/\\s+/g, ' '));
      clickContains('.provider-option', ${JSON.stringify(PROVIDER_NAME)}, $('.sheet'));
      await waitFor(() => txt('.provider-option.selected strong', $('.sheet')) === ${JSON.stringify(PROVIDER_NAME)}, 5000, 120);
      const selectedKbs = $$('.kb-option.selected .kb-option-body strong', $('.sheet')).map(e => e.innerText.trim());
      const selectedProvider = txt('.provider-option.selected .po-name strong', $('.sheet'));
      const selectedProviderSub = txt('.provider-option.selected small', $('.sheet'));
      clickBtn('开始对话', $('.sheet'));
      await waitFor(() => !!$('#chat-input') && !$('#chat-input').disabled && !!$('#chat-image-input') && !$('#chat-image-input').disabled && !$('.sheet'), 10000, 150);
      await sleep(500);
      return { providerOptions, selectedProvider, selectedProviderSub, selectedKbs, title: txt('.chat-topbar-title strong') };
    `);
    assert(i2.providerOptions.length === 1 && i2.selectedProvider === PROVIDER_NAME && i2.selectedProviderSub.includes(MODEL), 'chat setup provider wrong ' + JSON.stringify(i2));
    assert(i2.selectedKbs.length === 3 && JSON.stringify([...i2.selectedKbs].sort()) === JSON.stringify([...SEED_KBS].sort()), 'default seed KB refs wrong: ' + JSON.stringify(i2.selectedKbs));

    await pickChatImage();
    const i2b = await run('I2b 待发送缩略图：JPEG data URL、提示将发送给 DeepSeek 实测、仅图片可发送', `
      return {
        thumbs: $$('.composer-pending .pending-preview img').map(i => ({ prefix: i.src.slice(0, 30), w: i.naturalWidth, h: i.naturalHeight })),
        note: txt('.composer-pending .pending-note'),
        draftEmpty: $('#chat-input').value === '',
        sendDisabled: $('.send-btn[aria-label="发送"]')?.disabled
      };
    `);
    assert(i2b.thumbs.length === 1 && i2b.thumbs[0].prefix.startsWith('data:image/jpeg;base64,') && i2b.thumbs[0].w > 0, 'pending thumbnail wrong ' + JSON.stringify(i2b.thumbs));
    assert(i2b.note.includes('将发送给 ' + PROVIDER_NAME), 'pending note wrong: ' + i2b.note);
    assert(i2b.draftEmpty && i2b.sendDisabled === false, 'image-only message should be sendable with empty draft ' + JSON.stringify(i2b));

    // I3：仅图片发送真实 DeepSeek，回答需读出 2+2=4，且无来源、无错误。
    await cdp.page(`const b = $('.send-btn[aria-label="发送"]'); if (!b || b.disabled) throw new Error('send button unavailable'); b.click(); return true;`);
    await waitReply(1);
    const i3 = await run('I3 仅图片发送真实 DeepSeek：读图回答含 2+2 与 4、标题「图片提问」、无来源、无错误', `
      await waitFor(() => { const im = $('.msg-user .msg-image-btn img'); return im && im.naturalWidth > 0; }, 10000, 150);
      const users = $$('.msg-user');
      const lastUser = users[users.length - 1];
      const last = $$('.msg-assistant').pop();
      const img = lastUser.querySelector('.msg-image-btn img');
      return {
        title: txt('.chat-topbar-title strong'), users: users.length, assistants: $$('.msg-assistant').length,
        userImg: img ? { prefix: img.src.slice(0, 30), w: img.naturalWidth } : null,
        hasUserText: !!lastUser.querySelector('.msg-text'),
        answer: txt('.markdown-body', last),
        citationsDetails: $$('details.citations', last).length, citationCards: $$('.citation-card', last).length,
        header: txt('.assistant-head', last).replace(/\\s+/g, ' '),
        pendingLeft: $$('.composer-pending').length, errors: $$('.bubble-error').length, hasError: last.classList.contains('has-error')
      };
    `);
    assert(i3.title === '图片提问' && i3.userImg && i3.userImg.prefix.startsWith('data:image/jpeg;base64,') && i3.userImg.w > 0 && !i3.hasUserText, 'image-only message/title wrong ' + JSON.stringify(i3));
    assert(i3.users === 1 && i3.assistants === 1 && !i3.hasError && i3.errors === 0, 'image-only reply has error or wrong counts ' + JSON.stringify({ users: i3.users, assistants: i3.assistants, errors: i3.errors, hasError: i3.hasError }));
    assert(compact(i3.answer).includes('2+2') && compact(i3.answer).includes('4'), 'real DeepSeek did not answer 2+2=4: ' + i3.answer);
    assert(i3.citationsDetails === 0 && i3.citationCards === 0 && i3.pendingLeft === 0, 'image-only reply should have no citations/pending ' + JSON.stringify(i3));
    assert(i3.header.includes(PROVIDER_NAME) && i3.header.includes(MODEL), 'assistant header missing provider/model: ' + i3.header);

    // I4：图片预览开关；随后纯文本追问真实 RAG，来源默认折叠、展开后引用卡片可见。
    const i4 = await run('I4 点击消息图片打开预览并关闭；输入「间隔重复是什么？」发送', `
      $$('.msg-user .msg-image-btn')[0].click();
      await waitFor(() => !!$('.image-preview-overlay img'), 5000, 100);
      const preview = { open: !!$('.image-preview-overlay'), src: $('.image-preview-overlay img')?.src.slice(0, 30), alt: $('.image-preview-overlay img')?.alt };
      $('.image-preview-overlay').click();
      await waitFor(() => !$('.image-preview-overlay'), 5000, 100);
      await fill($('#chat-input'), '间隔重复是什么？');
      await waitFor(() => { const b = $('.send-btn[aria-label="发送"]'); return b && !b.disabled; }, 5000, 100);
      const send = $('.send-btn[aria-label="发送"]');
      if (!send || send.disabled) throw new Error('send button disabled before text follow-up');
      send.click();
      return { preview, closed: !$('.image-preview-overlay') };
    `);
    await waitReply(2);
    const i4b = await run('I4b 纯文本追问真实回答：无错误、来源 details 默认折叠，summary 含「参考来源」，展开后引用卡片可见', `
      const last = $$('.msg-assistant').pop();
      const details = $('details.citations', last);
      const before = details ? { exists: true, open: details.open, summary: txt('summary.citations-title', details) } : { exists: false };
      if (!details) throw new Error('follow-up answer has no citations details');
      if (details.open) throw new Error('citations details should be collapsed by default');
      details.querySelector('summary').click();
      await waitFor(() => details.open, 4000, 100);
      await sleep(250);
      const cards = $$('.citation-card', details).filter(c => c.getBoundingClientRect().height > 0);
      const answer = txt('.markdown-body', last);
      return {
        answer, mentionsInterval: answer.replace(/\\s+/g, '').includes('间隔重复'), hasError: last.classList.contains('has-error'),
        errors: $$('.bubble-error').length, before, detailsOpen: details.open, summaryText: txt('summary.citations-title', details),
        cards: cards.length, cardTitles: cards.map(c => txt('.citation-title', c)),
        users: $$('.msg-user').length, assistants: $$('.msg-assistant').length
      };
    `);
    assert(i4.preview.open && i4.preview.src.startsWith('data:image/jpeg;base64,') && i4.preview.alt === '图片预览' && i4.closed, 'image preview overlay wrong ' + JSON.stringify(i4.preview));
    assert(i4b.users === 2 && i4b.assistants === 2 && !i4b.hasError && i4b.errors === 0 && i4b.answer.length > 20, 'text follow-up answer failed ' + JSON.stringify({ users: i4b.users, assistants: i4b.assistants, hasError: i4b.hasError, errors: i4b.errors, answer: i4b.answer.slice(0, 200) }));
    assert(i4b.before.exists && i4b.before.open === false && i4b.before.summary.includes('参考来源'), 'citations not collapsed by default: ' + JSON.stringify(i4b.before));
    assert(i4b.detailsOpen && i4b.summaryText.includes('参考来源') && i4b.cards >= 1, 'citation cards not visible after expanding: ' + JSON.stringify({ cards: i4b.cards, summary: i4b.summaryText }));

    // I5：再次选图后移除待发送图片；空文本时发送按钮禁用。
    await pickChatImage();
    const i5 = await run('I5 待发送图片移除：pending 消失，空文本时发送按钮禁用', `
      const before = $$('.composer-pending .pending-preview img').length;
      clickBtn('移除待发送图片', $('.composer-pending'));
      await waitFor(() => $$('.composer-pending .pending-preview img').length === 0 && !$('.composer-pending'), 8000, 150);
      const b = $('.send-btn[aria-label="发送"]');
      return { before, pendingLeft: $$('.composer-pending').length, draft: $('#chat-input').value, sendFound: !!b, sendDisabled: b ? b.disabled : null };
    `);
    assert(i5.before === 1 && i5.pendingLeft === 0 && i5.draft === '' && i5.sendFound && i5.sendDisabled === true, 'pending remove/send disable wrong ' + JSON.stringify(i5));

    // I6：返回列表 → 我的：只 1 个模型；编辑弹窗不回显 Key，仅关闭不保存。
    const i6 = await run('I6 设置页仅 1 个已配置模型；编辑弹窗显示已存密钥提示、Key 不回显，关闭不保存', `
      clickBtn('返回对话列表');
      await waitFor(() => !$('#chat-input') && $$('.conv-card').length === 1, 10000, 150);
      await nav('我的');
      await waitFor(() => $$('.provider-row').length === 1 && txt('.provider-row').includes('已配置'), 10000, 150);
      const rows = $$('.provider-row').map(r => r.innerText.replace(/\\s+/g, ' '));
      const pageText = txt('.settings-page') || '';
      const forbidden = ['知屿导读助手', '我的学习模型', '通义千问', '智谱', '自定义模型'].filter(w => pageText.includes(w));
      $$('.provider-row')[0].click();
      await waitFor(() => !!$('.sheet') && txt('.sheet-head h2') === '编辑 AI 模型', 10000, 150);
      await sleep(300);
      const key = $('#provider-key-input');
      const edit = {
        title: txt('.sheet-head h2'), keyType: key?.type, keyValue: key?.value, placeholder: key?.getAttribute('placeholder'),
        savedHint: txt('.key-saved-hint'),
        name: $('#provider-name-input')?.value, url: $('#provider-url-input')?.value, model: $('#provider-model-input')?.value,
        protocol: $('.protocol-option.selected')?.getAttribute('data-protocol')
      };
      $('.sheet-head button[aria-label="关闭"]').click();
      await waitFor(() => !$('.sheet'), 8000, 120);
      const rowsAfter = $$('.provider-row').map(r => r.innerText.replace(/\\s+/g, ' '));
      return { rows, rowsAfter, forbidden, edit, sheetGone: !$('.sheet') };
    `);
    assert(i6.rows.length === 1 && i6.rows[0].includes(PROVIDER_NAME) && i6.rows[0].includes(MODEL) && i6.rows[0].includes('OpenAI 兼容') && i6.rows[0].includes('已配置'), 'provider list wrong: ' + JSON.stringify(i6.rows));
    assert(i6.forbidden.length === 0, 'old presets/assistant still visible: ' + JSON.stringify(i6.forbidden));
    assert(i6.edit.title === '编辑 AI 模型' && i6.edit.keyType === 'password' && i6.edit.keyValue === '' && i6.edit.placeholder.includes('已保存'), 'edit modal key field wrong ' + JSON.stringify(i6.edit));
    assert(i6.edit.savedHint && i6.edit.savedHint.includes('已有密钥保存在系统安全存储中'), 'saved-key hint missing: ' + i6.edit.savedHint);
    assert(i6.edit.name === PROVIDER_NAME && i6.edit.url === BRIDGE_URL && i6.edit.model === MODEL && i6.edit.protocol === 'openai', 'edit modal metadata wrong');
    assert(i6.sheetGone && i6.rowsAfter.length === 1 && i6.rowsAfter[0].includes('已配置'), 'provider changed after closing edit without saving');

    // I9：最终状态：对话列表 1 个「图片提问」，重新打开后 2 user / 2 assistant / 0 错误 / 1 图 / 3 引用。
    const i9 = await run('I9 最终状态：对话列表 1 个「图片提问」；2 user/2 assistant/0 错误/1 图，当前 AI 与 3 个引用正确', `
      await nav('对话');
      await waitFor(() => $$('.conv-card').length === 1, 10000, 150);
      const cards = $$('.conv-card').map(c => ({ title: txt('.conv-top strong', c), meta: txt('.conv-meta', c).replace(/\\s+/g, ' ') }));
      $$('.conv-card')[0].querySelector('.conv-main').click();
      await waitFor(() => !!$('#chat-input') && $$('.msg-assistant').length === 2, 12000, 150);
      await waitFor(() => { const im = $('.msg-user .msg-image-btn img'); return im && im.naturalWidth > 0; }, 12000, 200);
      await sleep(400);
      const lastDetails = $$('.msg-assistant').pop().querySelector('details.citations');
      return {
        cards, title: txt('.chat-topbar-title strong'), users: $$('.msg-user').length, assistants: $$('.msg-assistant').length,
        errors: $$('.bubble-error').length, imageMessages: $$('.msg-user .msg-image-btn').length,
        ctx: txt($$('.ctx-chip')[0]).replace(/\\s+/g, ' '), refs: $$('.ref-chip').map(e => e.innerText.trim()),
        lastDetailsCollapsed: lastDetails ? !lastDetails.open : null
      };
    `);
    assert(i9.cards.length === 1 && i9.cards[0].title === '图片提问', 'conversation list wrong: ' + JSON.stringify(i9.cards));
    assert(i9.title === '图片提问' && i9.users === 2 && i9.assistants === 2 && i9.errors === 0 && i9.imageMessages === 1, 'final chat state wrong ' + JSON.stringify(i9));
    assert(i9.ctx.includes(PROVIDER_NAME) && i9.refs.length === 3, 'final ctx/refs wrong: ' + JSON.stringify({ ctx: i9.ctx, refs: i9.refs }));
    console.log('V11_IMAGES_E2E_OK');
  } finally { cdp.close(); }
}

main().catch(e => { console.error(e.stack || e.message); process.exit(1); });
