// v1.2 重启后持久化验证（图片/真实 DeepSeek 对话/模型配置）+ 落盘安全检查 + 重置全部数据。
// 快照来自 .test-temp/v11-persist-snapshot.json；脚本不读取、不打印任何真实 API Key。
const { connect } = require('../tools/e2e-lib');
const picker = require('../tools/android-picker');
const fs = require('fs');

function assert(cond, msg) { if (!cond) throw new Error('ASSERT: ' + msg); }
const compact = s => (s || '').replace(/\s+/g, '');
const sleep = ms => new Promise(r => setTimeout(r, ms));
const SNAP = '.test-temp/v11-persist-snapshot.json';
const STATE = 'files/zhiyu-state.json';
const IMG_DIR = 'files/chat-images';
const PKG = 'com.zhiyulabs.zhiyu';

function listImages() {
  const commands = [
    ['shell', 'run-as', PKG, 'ls', IMG_DIR],
    ['shell', 'ls', `/data/data/${PKG}/${IMG_DIR}`]
  ];
  for (const args of commands) {
    try {
      const out = picker.adb(args).trim();
      return out.split(/\s+/).filter(x => /\.(jpg|jpeg|png|webp|gif)$/i.test(x));
    } catch (e) {
      // Debug 包用 run-as，Release 包在 adb root 下直接读应用私有目录；目录不存在视为 0 张。
    }
  }
  return [];
}
function readState() {
  try {
    return picker.adb(['shell', 'run-as', PKG, 'cat', STATE]);
  } catch (e) {
    return picker.adb(['shell', 'cat', `/data/data/${PKG}/${STATE}`]);
  }
}

(async () => {
  const snapshot = JSON.parse(fs.readFileSync(SNAP, 'utf8'));
  const cdp = await connect();
  const run = async (name, body) => {
    try { const r = await cdp.page(body); console.log('PASS  ' + name + '  ' + JSON.stringify(r)); return r; }
    catch (e) { console.log('FAIL  ' + name + '  ' + e.message); throw e; }
  };
  try {
    // P4：进程重启后学习台统计与最近对话。
    const p4 = await run('V11-P4 重启后学习台统计与最近对话保持', `
      await waitFor(() => !$('.boot-screen') && (!!$('.hero-card') || !!$('.bottom-nav')), 15000, 200);
      if (!$('.hero-card')) { await waitFor(() => !!$('.bottom-nav'), 8000, 200); await nav('学习台'); }
      await waitFor(() => !!$('.hero-card') && $$('.stat-card strong').length === 3, 8000, 150);
      const stats = $$('.stat-card strong').map(e => e.innerText.trim());
      const recents = $$('.recent-chat').map(e => ({
        title: txt('.recent-chat-top strong', e),
        meta: txt('.recent-chat-meta', e).replace(/\\s+/g, ' ')
      }));
      return { stats, recents };
    `);
    assert(JSON.stringify(p4.stats) === JSON.stringify(snapshot.stats), 'stats changed after restart: ' + JSON.stringify(p4.stats) + ' vs ' + JSON.stringify(snapshot.stats));
    assert(JSON.stringify(p4.recents) === JSON.stringify(snapshot.recents), 'recent conversations changed after restart: ' + JSON.stringify(p4.recents) + ' vs ' + JSON.stringify(snapshot.recents));

    // P5：重启后对话列表与图片对话内容保持。
    const p5 = await run('V11-P5 重启后对话列表 1 个、标题/meta 保持；打开对话校验消息、图片、真实答案、模型、引用与来源', `
      await nav('对话');
      await waitFor(() => $$('.conv-card').length === 1, 10000, 150);
      const cards = $$('.conv-card').map(c => ({ title: txt('.conv-top strong', c), meta: txt('.conv-meta', c).replace(/\\s+/g, ' ') }));
      $$('.conv-card')[0].querySelector('.conv-main').click();
      await waitFor(() => !!$('#chat-input') && $$('.msg-assistant').length === 2, 12000, 150);
      await waitFor(() => { const im = $('.msg-user .msg-image-btn img'); return im && im.naturalWidth > 0; }, 12000, 200);
      await sleep(400);
      const assistantEls = $$('.msg-assistant');
      const first = assistantEls[0];
      const last = assistantEls[assistantEls.length - 1];
      const details = $('details.citations', last);
      const detailsBefore = details ? { exists: true, open: details.open, summary: txt('summary.citations-title', details) } : { exists: false };
      let citationCount = 0;
      if (details) {
        if (!details.open) details.querySelector('summary').click();
        await waitFor(() => details.open, 4000, 100);
        await sleep(250);
        citationCount = $$('.citation-card', details).filter(c => c.getBoundingClientRect().height > 0).length;
      }
      const chat = {
        title: txt('.chat-topbar-title strong'),
        users: $$('.msg-user').length,
        assistants: assistantEls.length,
        errors: $$('.bubble-error').length,
        hasError: assistantEls.some(a => a.classList.contains('has-error')),
        imgs: $$('.msg-user .msg-image-btn img').map(i => ({ w: i.naturalWidth, h: i.naturalHeight, prefix: i.src.slice(0, 30) })),
        firstAnswer: txt('.markdown-body', first),
        lastHeader: txt('.assistant-head', last).replace(/\\s+/g, ' '),
        ctx: txt($$('.ctx-chip')[0]).replace(/\\s+/g, ' '),
        refs: $$('.ref-chip').map(e => e.innerText.trim()),
      userTexts: $$('.msg-user').map(e => (e.querySelector('.msg-text')?.innerText || e.querySelector('.bubble-user:not(.has-images)')?.innerText || '').trim()).filter(t => t.length > 0),
        detailsBefore,
        citationCount,
        keyBanner: !!$('.key-banner'),
        requiredBanner: !!$('.provider-required-banner')
      };
      clickBtn('返回对话列表');
      await waitFor(() => !!$('.conv-card') && !$('#chat-input'), 10000, 150);
      return { cards, chat };
    `);
    const c = p5.chat;
    assert(JSON.stringify(p5.cards) === JSON.stringify(snapshot.cards), 'conversation list changed after restart: ' + JSON.stringify(p5.cards) + ' vs ' + JSON.stringify(snapshot.cards));
    assert(c.title === snapshot.chat.title && c.users === snapshot.chat.users && c.assistants === snapshot.chat.assistants && c.errors === 0 && !c.hasError, 'chat counts/errors changed after restart: ' + JSON.stringify({ title: c.title, users: c.users, assistants: c.assistants, errors: c.errors, hasError: c.hasError }));
    assert(c.imgs.length === snapshot.chat.imageCount && c.imgs.length === 1 && c.imgs[0].w > 0 && c.imgs[0].h > 0 && c.imgs[0].prefix.startsWith('data:image/jpeg;base64,'), 'image not restored after restart: ' + JSON.stringify(c.imgs));
    assert(compact(c.firstAnswer).includes('2+2') && compact(c.firstAnswer).includes('4'), 'first assistant answer lost 2+2/4 after restart: ' + c.firstAnswer);
    assert(c.lastHeader.includes('DeepSeek 实测') && c.lastHeader.includes('deepseek-flash'), 'last assistant header wrong after restart: ' + c.lastHeader);
    assert(c.ctx === snapshot.chat.ctx && JSON.stringify(c.refs) === JSON.stringify(snapshot.chat.refs), 'ctx/refs changed after restart: ' + JSON.stringify({ ctx: c.ctx, refs: c.refs }));
    assert(JSON.stringify(c.userTexts) === JSON.stringify(snapshot.chat.userTexts), 'user texts changed after restart: ' + JSON.stringify(c.userTexts));
    assert(c.detailsBefore.exists && c.detailsBefore.open === false && c.detailsBefore.summary.includes('参考来源'), 'last citations should be collapsed with 参考来源 summary: ' + JSON.stringify(c.detailsBefore));
    assert(c.citationCount === snapshot.chat.lastCitationsCount && c.citationCount >= 1, 'citation count changed after restart: ' + c.citationCount + ' vs ' + snapshot.chat.lastCitationsCount);
    assert(!c.keyBanner && !c.requiredBanner, 'key/provider banner should not appear after restart');

    // P6：我的：1 个已配置模型；打开编辑只看已存密钥提示，关闭且不保存。
    const p6 = await run('V11-P6 我的：1 个已配置模型 DeepSeek 实测；编辑弹窗显示已存密钥提示且不回显 Key，关闭不保存', `
      await nav('我的');
      await waitFor(() => $$('.provider-row').length === 1 && txt('.provider-row').includes('已配置'), 10000, 150);
      const rows = $$('.provider-row').map(r => r.innerText.replace(/\\s+/g, ' '));
      $$('.provider-row')[0].click();
      await waitFor(() => !!$('.sheet') && txt('.sheet-head h2') === '编辑 AI 模型', 10000, 150);
      await sleep(300);
      const key = $('#provider-key-input');
      const edit = {
        title: txt('.sheet-head h2'),
        keyType: key?.type,
        keyValue: key?.value,
        placeholder: key?.getAttribute('placeholder'),
        savedHint: txt('.key-saved-hint'),
        name: $('#provider-name-input')?.value,
        model: $('#provider-model-input')?.value
      };
      $('.sheet-head button[aria-label="关闭"]').click();
      await waitFor(() => !$('.sheet'), 8000, 120);
      const rowsAfter = $$('.provider-row').map(r => r.innerText.replace(/\\s+/g, ' '));
      return { rows, rowsAfter, edit, sheetGone: !$('.sheet') };
    `);
    assert(p6.rows.length === 1 && p6.rows[0].includes('DeepSeek 实测') && p6.rows[0].includes('deepseek-flash') && p6.rows[0].includes('OpenAI 兼容') && p6.rows[0].includes('已配置'), 'provider row wrong after restart: ' + JSON.stringify(p6.rows));
    assert(p6.edit.title === '编辑 AI 模型' && p6.edit.keyType === 'password' && p6.edit.keyValue === '' && p6.edit.placeholder.includes('已保存'), 'edit modal key field wrong after restart ' + JSON.stringify(p6.edit));
    assert(p6.edit.savedHint && p6.edit.savedHint.includes('已有密钥保存在系统安全存储中'), 'saved-key hint missing after restart: ' + p6.edit.savedHint);
    assert(p6.edit.name === 'DeepSeek 实测' && p6.edit.model === 'deepseek-flash', 'provider metadata changed in edit modal');
    assert(p6.sheetGone && JSON.stringify(p6.rowsAfter) === JSON.stringify(p6.rows), 'provider row changed after closing edit without saving');

    // P7：落盘安全：图片文件数、state JSON 有效、无图片 base64 / 占位 Key、provider 元数据存在。
    const beforeImages = listImages();
    const stateText = readState();
    let state;
    try { state = JSON.parse(stateText); } catch (e) { throw new Error('state JSON invalid before reset: ' + e.message); }
    const providers = Array.isArray(state.providers) ? state.providers : [];
    const messageImageArrays = (state.conversations || []).reduce((n, conv) => n + (conv.messages || []).filter(m => Array.isArray(m.images) && m.images.length > 0).length, 0);
    const providerMeta = providers.length === 1 ? providers[0] : null;
    const sec = {
      imageFiles: beforeImages.length,
      jsonValid: true,
      hasImagesField: stateText.includes('"images"'),
      messageImageArrays,
      hasDataImage: stateText.includes('data:image'),
      hasJpegBase64Fragment: stateText.includes('/9j/'),
      hasDummyKey: stateText.includes('bridge-dummy-key'),
      providerHasKeyField: providers.some(p => Object.keys(p).some(k => /key|secret/i.test(k))),
      providers: providers.length,
      provider: providerMeta ? { name: providerMeta.name, model: providerMeta.model, kind: providerMeta.kind, baseUrl: providerMeta.baseUrl } : null,
      stateBytes: stateText.length
    };
    console.log('PASS  V11-P7a 落盘检查  ' + JSON.stringify(sec));
    assert(sec.imageFiles === 1, 'expected exactly 1 chat image file (this suite sent 1 image), got ' + sec.imageFiles + ' [' + beforeImages.join(', ') + ']');
    assert(sec.jsonValid && sec.hasImagesField && sec.messageImageArrays >= 1 && !sec.hasDataImage && !sec.hasJpegBase64Fragment && !sec.hasDummyKey, 'state JSON image/key safety check failed ' + JSON.stringify(sec));
    assert(sec.providerHasKeyField === false, 'state JSON contains a key-like provider field: ' + JSON.stringify(sec));
    assert(sec.providers === 1 && providerMeta && providerMeta.name === 'DeepSeek 实测' && providerMeta.model === 'deepseek-flash' && providerMeta.kind === 'openai' && providerMeta.baseUrl === 'http://127.0.0.1:8788/v1', 'provider metadata not persisted correctly: ' + JSON.stringify(providerMeta));

    // P8：重置全部数据，检查 UI 与 state JSON（只做非敏感字段断言）。
    const p8 = await run('V11-P8 重置全部数据：3 座知识岛/15 条/0 对话/0 模型，空状态与外观恢复', `
      clickContains('.settings-row', '重置全部数据');
      await waitFor(() => !!$('.confirm-dialog'), 6000, 120);
      const confirm = txt('.confirm-dialog h3');
      clickBtn('重置全部数据', $('.confirm-dialog'));
      await waitFor(() => {
        const p = $('.profile-copy span');
        return p && p.innerText.includes('3 座知识岛') && p.innerText.includes('15 条笔记') && p.innerText.includes('0 个对话')
          && $$('.provider-row').length === 0 && !!$('.provider-empty');
      }, 20000, 200);
      await waitFor(() => document.documentElement.dataset.font === 'standard', 8000, 150);
      await sleep(400);
      const profile = txt('.profile-copy span').replace(/\\s+/g, ' ');
      const providerEmpty = txt('.provider-empty');
      const sheetGone = !$('.sheet') && !$('.confirm-dialog');
      const theme = document.documentElement.dataset.theme;
      const font = document.documentElement.dataset.font;
      await nav('学习台');
      await waitFor(() => $$('.stat-card strong').length === 3, 8000, 150);
      const stats = $$('.stat-card strong').map(e => e.innerText.trim());
      await nav('知识库');
      await waitFor(() => $$('.kb-card').length === 3, 8000, 150);
      const kbCards = $$('.kb-card').map(c => ({ title: txt('.kb-card-title-row strong', c), count: txt('.kb-count', c) }));
      await nav('对话');
      await waitFor(() => $$('.conv-card').length === 0 && !!$('.chat-list-empty'), 8000, 150);
      const convs = $$('.conv-card').length;
      const emptyState = txt('.chat-list-empty');
      await nav('我的');
      await waitFor(() => $$('.provider-row').length === 0 && !!$('.provider-empty'), 8000, 150);
      return { confirm, profile, providerEmpty, sheetGone, theme, font, stats, kbCards, convs, emptyState, rowsAfter: $$('.provider-row').length, emptyAfter: txt('.provider-empty'), sheetAfter: !!$('.sheet') };
    `);
    assert(p8.confirm === '重置全部数据？', 'reset confirm title wrong: ' + p8.confirm);
    assert(p8.profile.includes('3 座知识岛') && p8.profile.includes('15 条笔记') && p8.profile.includes('0 个对话'), 'reset profile wrong: ' + p8.profile);
    assert(p8.rowsAfter === 0 && p8.sheetAfter === false && p8.sheetGone, 'providers not reset or sheet still open');
    assert(p8.providerEmpty.includes('还没有 AI 模型') && p8.emptyAfter.includes('还没有 AI 模型'), 'provider empty state wrong: ' + p8.emptyAfter);
    assert(p8.theme === 'light' && p8.font === 'standard', 'appearance after reset wrong: theme=' + p8.theme + ' font=' + p8.font);
    assert(JSON.stringify(p8.stats) === JSON.stringify(['3', '15', '0']), 'study stats after reset wrong: ' + JSON.stringify(p8.stats));
    assert(p8.kbCards.length === 3 && p8.kbCards.every(k => k.count === '5 条'), 'knowledge bases not reset to 3 x 5: ' + JSON.stringify(p8.kbCards));
    assert(p8.convs === 0 && p8.emptyState && p8.emptyState.includes('还没有对话记录'), 'conversation list not reset: ' + JSON.stringify({ convs: p8.convs, empty: p8.emptyState }));

    let afterState = null;
    for (let i = 0; i < 15 && !afterState; i++) {
      try {
        const text = readState();
        const parsed = JSON.parse(text);
        if ((parsed.providers || []).length === 0 && (parsed.conversations || []).length === 0 && (parsed.knowledgeBases || []).length === 3) {
          afterState = { text, parsed };
        }
      } catch (e) { /* 等待重置落盘 */ }
      if (!afterState) await sleep(300);
    }
    assert(afterState, 'post-reset state JSON not valid/persisted as expected');
    const afterSec = {
      jsonValid: true,
      providers: afterState.parsed.providers?.length,
      conversations: afterState.parsed.conversations?.length,
      knowledgeBases: afterState.parsed.knowledgeBases?.length,
      hasDummyKey: afterState.text.includes('bridge-dummy-key'),
      hasDataImage: afterState.text.includes('data:image')
    };
    console.log('PASS  V11-P8b 重置后 state JSON  ' + JSON.stringify(afterSec));
    assert(afterSec.providers === 0 && afterSec.conversations === 0 && afterSec.knowledgeBases === 3 && !afterSec.hasDummyKey && !afterSec.hasDataImage, 'post-reset state JSON wrong: ' + JSON.stringify(afterSec));

    // P9：重置后图片目录清空。
    const afterImages = listImages();
    console.log('PASS  V11-P9 重置后 chat-images 图片数=' + afterImages.length + '（期望 0）');
    assert(afterImages.length === 0, 'chat-images not cleaned after reset: [' + afterImages.join(', ') + ']');
    console.log('V11_PERSIST_AFTER_AND_RESET_OK');
  } finally { cdp.close(); }
})().catch(e => { console.error(e.stack || e.message); process.exit(1); });
