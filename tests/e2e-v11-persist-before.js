// v1.2 重启前状态快照（真实 DeepSeek 图片对话 + 桥接模型配置），写入 .test-temp/v11-persist-snapshot.json。
// 不读取、不保存任何 API Key；只保存 DOM 可见元数据与图片 base64 前缀。
const { connect } = require('../tools/e2e-lib');
const fs = require('fs');
function assert(cond, msg) { if (!cond) throw new Error('ASSERT: ' + msg); }
const compact = s => (s || '').replace(/\s+/g, '');
const SNAP = '.test-temp/v11-persist-snapshot.json';

(async () => {
  const cdp = await connect();
  const run = async (name, body) => {
    try { const r = await cdp.page(body); console.log('PASS  ' + name + '  ' + JSON.stringify(r)); return r; }
    catch (e) { console.log('FAIL  ' + name + '  ' + e.message); throw e; }
  };
  try {
    // 回到主导航（前序图片测试结束时停在对话内）。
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

    const base = await run('V11-P1 重启前学习台统计、最近对话与对话列表快照', `
      await nav('学习台');
      await waitFor(() => !!$('.hero-card') && $$('.stat-card strong').length === 3, 8000, 150);
      const stats = $$('.stat-card strong').map(e => e.innerText.trim());
      const recents = $$('.recent-chat').map(e => ({
        title: txt('.recent-chat-top strong', e),
        meta: txt('.recent-chat-meta', e).replace(/\\s+/g, ' ')
      }));
      await nav('对话');
      await waitFor(() => $$('.conv-card').length >= 1, 8000, 150);
      const cards = $$('.conv-card').map(c => ({
        title: txt('.conv-top strong', c),
        meta: txt('.conv-meta', c).replace(/\\s+/g, ' ')
      }));
      return { stats, recents, cards };
    `);
    assert(JSON.stringify(base.stats) === JSON.stringify(['12', '125', '0']), 'stats should be 12/125/0 after docs+images suite, got ' + JSON.stringify(base.stats));
    assert(base.recents.length === 1 && base.recents[0].title === '图片提问', 'recent chat should be 图片提问: ' + JSON.stringify(base.recents));
    assert(base.recents[0].meta.includes('DeepSeek 实测') && base.recents[0].meta.includes('引用 3 个知识库') && base.recents[0].meta.includes('4 条消息'), 'recent chat meta wrong: ' + base.recents[0].meta);
    assert(base.cards.length === 1 && base.cards[0].title === '图片提问', 'conversation list should contain exactly 图片提问: ' + JSON.stringify(base.cards));

    const chat = await run('V11-P2 打开「图片提问」：2 user/2 assistant、1 图、无错误、真实答案含 2+2/4、来源默认折叠', `
      const card = $$('.conv-card').find(c => txt('.conv-top strong', c) === '图片提问');
      if (!card) throw new Error('图片提问 conversation missing');
      card.querySelector('.conv-main').click();
      await waitFor(() => !!$('#chat-input') && $$('.msg-assistant').length === 2, 10000, 150);
      await waitFor(() => { const im = $('.msg-user .msg-image-btn img'); return im && im.naturalWidth > 0; }, 10000, 200);
      await sleep(400);
      const assistantEls = $$('.msg-assistant');
      const first = assistantEls[0];
      const last = assistantEls[assistantEls.length - 1];
      const imgs = $$('.msg-user .msg-image-btn img').map(i => ({ w: i.naturalWidth, h: i.naturalHeight, prefix: i.src.slice(0, 30) }));
      const details = $('details.citations', last);
      const summaryBefore = details ? txt('summary.citations-title', details) : null;
      const collapsedBefore = details ? !details.open : false;
      if (!details) throw new Error('last assistant citations details missing');
      if (details.open) throw new Error('last assistant citations details should be collapsed by default');
      details.querySelector('summary').click();
      await waitFor(() => details.open, 4000, 100);
      await sleep(250);
      const cards = $$('.citation-card', details).filter(c => c.getBoundingClientRect().height > 0);
      const out = {
        title: txt('.chat-topbar-title strong'),
        users: $$('.msg-user').length,
        assistants: assistantEls.length,
        errors: $$('.bubble-error').length,
        hasError: assistantEls.some(a => a.classList.contains('has-error')),
        imgs,
        firstAnswer: txt('.markdown-body', first),
        headers: assistantEls.map(a => txt('.assistant-head', a).replace(/\\s+/g, ' ')),
        ctx: txt($$('.ctx-chip')[0]).replace(/\\s+/g, ' '),
        refs: $$('.ref-chip').map(e => e.innerText.trim()),
      userTexts: $$('.msg-user').map(e => (e.querySelector('.msg-text')?.innerText || e.querySelector('.bubble-user:not(.has-images)')?.innerText || '').trim()).filter(t => t.length > 0),
        lastCitationsCollapsedByDefault: collapsedBefore,
        lastCitationsSummary: summaryBefore,
        lastCitationsCount: cards.length,
        lastCitationTitles: cards.map(c => txt('.citation-title', c)),
        keyBanner: !!$('.key-banner'),
        requiredBanner: !!$('.provider-required-banner')
      };
      clickBtn('返回对话列表');
      await waitFor(() => !!$('.conv-card') && !$('#chat-input'), 10000, 150);
      return out;
    `);
    assert(chat.title === '图片提问' && chat.users === 2 && chat.assistants === 2 && chat.errors === 0 && !chat.hasError, 'chat snapshot counts/errors wrong ' + JSON.stringify({ title: chat.title, users: chat.users, assistants: chat.assistants, errors: chat.errors, hasError: chat.hasError }));
    assert(chat.imgs.length === 1 && chat.imgs[0].w > 0 && chat.imgs[0].h > 0 && chat.imgs[0].prefix.startsWith('data:image/jpeg;base64,'), 'chat image not restored: ' + JSON.stringify(chat.imgs));
    assert(compact(chat.firstAnswer).includes('2+2') && compact(chat.firstAnswer).includes('4'), 'first assistant answer should contain 2+2/4: ' + chat.firstAnswer);
    assert(chat.headers.length === 2 && chat.headers.every(h => h.includes('DeepSeek 实测') && h.includes('deepseek-flash')), 'assistant headers wrong: ' + JSON.stringify(chat.headers));
    assert(chat.userTexts.length === 1 && chat.userTexts[0] === '间隔重复是什么？', 'user texts wrong: ' + JSON.stringify(chat.userTexts));
    assert(chat.ctx.includes('DeepSeek 实测') && chat.refs.length === 3, 'ctx/refs wrong: ' + JSON.stringify({ ctx: chat.ctx, refs: chat.refs }));
    assert(chat.lastCitationsCollapsedByDefault && chat.lastCitationsSummary.includes('参考来源') && chat.lastCitationsCount >= 1, 'citations collapsed/expanded snapshot wrong ' + JSON.stringify({ collapsed: chat.lastCitationsCollapsedByDefault, summary: chat.lastCitationsSummary, count: chat.lastCitationsCount }));
    assert(!chat.keyBanner && !chat.requiredBanner, 'key/provider banner should not be present before restart');

    const mine = await run('V11-P3 我的：仅 1 个已配置模型 DeepSeek 实测 / deepseek-flash，无旧预设与内置助手', `
      await nav('我的');
      await waitFor(() => $$('.provider-row').length === 1 && txt('.provider-row').includes('已配置'), 10000, 150);
      const rows = $$('.provider-row').map(r => r.innerText.replace(/\\s+/g, ' '));
      const pageText = txt('.settings-page') || '';
      const forbidden = ['知屿导读助手', '我的学习模型', '通义千问', '智谱', '自定义模型'].filter(w => pageText.includes(w));
      return { rows, forbidden, providerEmpty: !!$('.provider-empty') };
    `);
    assert(mine.rows.length === 1 && mine.rows[0].includes('DeepSeek 实测') && mine.rows[0].includes('deepseek-flash') && mine.rows[0].includes('OpenAI 兼容') && mine.rows[0].includes('已配置'), 'provider row wrong: ' + JSON.stringify(mine.rows));
    assert(mine.forbidden.length === 0 && !mine.providerEmpty, 'old presets/builtin still visible: ' + JSON.stringify(mine.forbidden));

    const snapshot = {
      stats: base.stats,
      recents: base.recents,
      cards: base.cards,
      chat: {
        title: chat.title,
        users: chat.users,
        assistants: chat.assistants,
        errors: chat.errors,
        imageCount: chat.imgs.length,
        image: chat.imgs[0],
        firstAnswerHas2plus2: compact(chat.firstAnswer).includes('2+2'),
        firstAnswerHas4: compact(chat.firstAnswer).includes('4'),
        headers: chat.headers,
        ctx: chat.ctx,
        refs: chat.refs,
        userTexts: chat.userTexts,
        lastCitationsCollapsedByDefault: chat.lastCitationsCollapsedByDefault,
        lastCitationsCount: chat.lastCitationsCount,
        lastCitationTitles: chat.lastCitationTitles
      },
      provider: {
        count: mine.rows.length,
        rowText: mine.rows[0],
        name: 'DeepSeek 实测',
        model: 'deepseek-flash',
        protocol: 'OpenAI 兼容',
        configured: true
      }
    };
    fs.writeFileSync(SNAP, JSON.stringify(snapshot, null, 2), 'utf8');
    console.log('V11_PERSIST_BEFORE_OK');
  } finally { cdp.close(); }
})().catch(e => { console.error(e.stack || e.message); process.exit(1); });
