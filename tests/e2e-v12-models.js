// v1.2 E2E：AI 模型管理（从 reset 后状态开始：0 provider、3 知识库/15 条、0 对话）。
// 前置：mock 监听 8787（OpenAI/Claude/Gemini 三协议）；不运行 reset、不发送聊天、不改知识库。
const { connect } = require('../tools/e2e-lib');

function assert(cond, msg) { if (!cond) throw new Error('ASSERT: ' + msg); }

// 文件内本地页面 helper（不改 tools/e2e-lib.js）；所有 waitFor 失败都带实际 DOM 数据。
const V12_HELPERS = `
const FORBIDDEN = ['DeepSeek', '通义千问', '智谱', '自定义模型', '我的学习模型', '知屿导读助手', '离线导读'];
const v12Rows = () => $$('.provider-row').map(r => ({
  name: ((r.querySelector('.provider-row-name strong') || {}).innerText || '').trim(),
  sub: ((r.querySelector('.provider-row-body small') || {}).innerText || '').trim(),
  right: ((r.querySelector('.provider-row-right') || {}).innerText || '').trim(),
  text: (r.innerText || '').replace(/\\s+/g, ' ').trim()
}));
const v12Row = name => $$('.provider-row').find(r => ((r.querySelector('.provider-row-name strong') || {}).innerText || '').trim() === name) || null;
const v12RowData = name => v12Rows().find(r => r.name === name) || null;
const v12Sheet = () => $$('.sheet').pop() || null;
const v12Forbidden = root => { const t = (root || document.body).innerText || ''; return FORBIDDEN.filter(w => t.includes(w)); };
const v12Wait = async (fn, timeout, label, detail) => {
  const start = Date.now();
  let last = 'not ready';
  while (Date.now() - start < timeout) {
    try { const v = await fn(); if (v) return v; last = 'condition returned ' + String(v); }
    catch (e) { last = 'error: ' + ((e && e.message) || String(e)); }
    await sleep(120);
  }
  let extra = '';
  try { if (detail) extra = ' | actual: ' + JSON.stringify(await detail()); } catch (e) { extra = ' | detail error: ' + ((e && e.message) || String(e)); }
  throw new Error('waitFor timeout after ' + timeout + 'ms [' + label + '] last=' + last + extra);
};
const v12CloseSheet = async () => {
  const s = v12Sheet();
  if (!s) throw new Error('关闭弹窗失败：当前没有 .sheet');
  const close = s.querySelector('.sheet-head button[aria-label="关闭"]');
  if (!close) throw new Error('关闭弹窗失败：.sheet-head 中找不到关闭按钮');
  close.click();
  await v12Wait(() => !$('.sheet'), 10000, '弹窗未关闭', () => ({ sheets: $$('.sheet').map(x => txt('h2', x)) }));
};
const v12OpenAdd = async () => {
  clickBtn('添加');
  await v12Wait(() => { const s = v12Sheet(); return s && txt('h2', s) === '添加 AI 模型' ? s : false; }, 12000, '点击添加后弹窗未出现', () => ({ h1: txt('h1'), sheets: $$('.sheet').map(s => txt('h2', s)), buttons: $$('button').map(b => (b.innerText || '').trim()).filter(Boolean).slice(0, 30) }));
  return v12Sheet();
};
const v12OpenEdit = async name => {
  const row = v12Row(name);
  if (!row) throw new Error('找不到模型行 ' + name + ' | 实际=' + JSON.stringify(v12Rows()));
  row.click();
  await v12Wait(() => { const s = v12Sheet(); return s && txt('h2', s) === '编辑 AI 模型' ? s : false; }, 12000, '点击模型行后编辑弹窗未出现', () => ({ h1: txt('h1'), rows: v12Rows(), sheets: $$('.sheet').map(s => txt('h2', s)) }));
  return v12Sheet();
};
const v12Save = async (name, expect) => {
  const btn = await v12Wait(() => { const b = $('#provider-save-btn'); return b && !b.disabled ? b : false; }, 10000, '保存按钮不可用', () => ({ save: !!$('#provider-save-btn'), disabled: $('#provider-save-btn') ? $('#provider-save-btn').disabled : null, error: txt('.inline-message.error'), name: $('#provider-name-input') ? $('#provider-name-input').value : null, url: $('#provider-url-input') ? $('#provider-url-input').value : null, model: $('#provider-model-input') ? $('#provider-model-input').value : null, keyEmpty: ($('#provider-key-input') ? $('#provider-key-input').value : '').length === 0 }));
  btn.click();
  let toast = null;
  await v12Wait(() => { const t = $('.toast.show'); const s = t ? (t.innerText || '').trim() : ''; if (s.includes('已保存')) { toast = s; return true; } return false; }, 15000, '保存后未出现含「已保存」的 toast', () => ({ toast: txt('.toast.show'), sheet: !!$('.sheet'), error: txt('.inline-message.error'), save: txt('#provider-save-btn'), saveDisabled: $('#provider-save-btn') ? $('#provider-save-btn').disabled : null, rows: v12Rows() }));
  await v12Wait(() => !$('.sheet') && !!v12Row(name), 15000, '保存后弹窗未关闭或模型行未出现', () => ({ sheet: !!$('.sheet'), rows: v12Rows(), error: txt('.inline-message.error'), toast: txt('.toast.show') }));
  if (expect) await v12Wait(() => { const r = v12RowData(name); return r && r.text.includes(expect); }, 10000, '模型行未包含 ' + expect, () => ({ row: v12RowData(name), rows: v12Rows() }));
  return { toast, row: v12RowData(name), rows: v12Rows(), sheetClosed: !$('.sheet') };
};
const v12AddProvider = async (name, protocol, url, key, model) => {
  const sheet0 = await v12OpenAdd();
  const title = txt('h2', sheet0);
  const firstSel = sheet0.querySelector('.protocol-option.selected');
  const defaultProtocol = firstSel ? firstSel.getAttribute('data-protocol') : '';
  const op = sheet0.querySelector('.protocol-option[data-protocol="' + protocol + '"]');
  if (!op) throw new Error('协议按钮缺失 ' + protocol + ' | 实际=' + JSON.stringify($$('.protocol-option', sheet0).map(b => b.getAttribute('data-protocol'))));
  if (!op.classList.contains('selected')) {
    op.click();
    await v12Wait(() => !!$('.protocol-option[data-protocol="' + protocol + '"].selected'), 8000, '协议未选中 ' + protocol, () => $$('.protocol-option.selected').map(b => b.getAttribute('data-protocol')));
  }
  await fill($('#provider-name-input'), name);
  await fill($('#provider-key-input'), key);
  await fill($('#provider-url-input'), url);
  await sleep(350);
  const fetchBtn = await v12Wait(() => { const b = $('#provider-fetch-models-btn'); return b && !b.disabled ? b : false; }, 8000, '获取模型按钮不可用', () => ({ exists: !!$('#provider-fetch-models-btn'), disabled: $('#provider-fetch-models-btn') ? $('#provider-fetch-models-btn').disabled : null, text: txt('#provider-fetch-models-btn') }));
  fetchBtn.click();
  let fetchErr = false;
  await v12Wait(() => {
    if ($$('#provider-model-options .model-option').length > 0) return true;
    const err = $('.inline-message.error');
    const b = $('#provider-fetch-models-btn');
    if (err && b && !b.disabled && (b.innerText || '').trim() === '获取模型') { fetchErr = true; return true; }
    return false;
  }, 15000, '获取模型未返回选项', () => ({ error: txt('.inline-message.error'), fetchText: txt('#provider-fetch-models-btn'), options: $$('#provider-model-options .model-option').length }));
  if (fetchErr) throw new Error('获取模型失败 protocol=' + protocol + ' url=' + url + ' | error=' + JSON.stringify(txt('.inline-message.error')));
  const optionEls = $$('#provider-model-options .model-option');
  const options = optionEls.map(b => (b.innerText || '').trim());
  const wanted = optionEls.find(b => (b.innerText || '').trim() === model);
  if (!wanted) throw new Error('模型列表缺少 ' + model + ' | 实际=' + JSON.stringify(options));
  wanted.click();
  await v12Wait(() => { const input = $('#provider-model-input'); const sel = $$('#provider-model-options .model-option').find(b => (b.innerText || '').trim() === model); return input && input.value === model && sel && sel.classList.contains('selected'); }, 8000, '选择模型后输入框/选中态未更新 ' + model, () => ({ inputValue: $('#provider-model-input') ? $('#provider-model-input').value : null, selected: $$('#provider-model-options .model-option.selected').map(b => (b.innerText || '').trim()) }));
  const testBtn = await v12Wait(() => { const b = $('#provider-test-btn'); return b && !b.disabled ? b : false; }, 8000, 'API 测试按钮不可用', () => ({ exists: !!$('#provider-test-btn'), disabled: $('#provider-test-btn') ? $('#provider-test-btn').disabled : null, text: txt('#provider-test-btn') }));
  testBtn.click();
  let testErr = false;
  await v12Wait(() => {
    const ok = $('.inline-message.success');
    if (ok && (ok.innerText || '').includes('连接成功')) return true;
    const err = $('.inline-message.error');
    const b = $('#provider-test-btn');
    if (err && b && !b.disabled && (b.innerText || '').trim() === 'API 测试') { testErr = true; return true; }
    return false;
  }, 15000, 'API 测试未出现成功提示', () => ({ success: txt('.inline-message.success'), error: txt('.inline-message.error'), testText: txt('#provider-test-btn') }));
  if (testErr) throw new Error('API 测试失败 protocol=' + protocol + ' | error=' + JSON.stringify(txt('.inline-message.error')));
  const testMsg = txt('.inline-message.success');
  const sel = $('.protocol-option.selected');
  const saveBtn = $('#provider-save-btn');
  const saveMeta = saveBtn ? { inHead: !!saveBtn.closest('.sheet-head'), inFooter: !!saveBtn.closest('.sheet-footer'), text: (saveBtn.innerText || '').trim() } : null;
  const footerButtons = $$('.sheet-footer button').map(b => (b.innerText || '').trim());
  const footerHasSave = footerButtons.some(t => t.includes('保存'));
  const modelValue = $('#provider-model-input') ? $('#provider-model-input').value : null;
  const saved = await v12Save(name, '已配置');
  return { title, defaultProtocol, selectedProtocol: sel ? sel.getAttribute('data-protocol') : null, options, model: modelValue, testMsg, saveMeta, footerButtons, footerHasSave, saved };
};
`;

function assertRow(rows, name, model, label) {
  const row = (rows || []).find(x => x.name === name);
  assert(!!row, name + ' 行不存在，实际行=' + JSON.stringify(rows));
  assert(row.sub.includes(model) && row.sub.includes(label), name + ' 行副标题不符（期望 ' + model + ' · ' + label + '），实际=' + JSON.stringify(row));
  assert(row.right.includes('已配置') && !row.right.includes('待配置 Key') && row.text.includes(name), name + ' 行状态/内容不符，实际=' + JSON.stringify(row));
  return row;
}

function assertAdded(r, name, protocol, model, label, expectedCount) {
  assert(r.title === '添加 AI 模型', '添加弹窗标题不对，实际=' + JSON.stringify(r.title));
  assert(r.selectedProtocol === protocol, '协议未选中 ' + protocol + '，实际=' + JSON.stringify(r.selectedProtocol));
  assert(r.options.includes(model), '获取模型列表缺少 ' + model + '，实际=' + JSON.stringify(r.options));
  assert(r.model === model, '选中模型未写入输入框，期望=' + model + '，实际=' + JSON.stringify(r.model));
  assert((r.testMsg || '').includes('连接成功'), 'API 测试未显示连接成功，实际=' + JSON.stringify(r.testMsg));
  assert(r.saveMeta && r.saveMeta.inHead === true && r.saveMeta.inFooter === false && r.saveMeta.text === '保存', '保存按钮不在右上角 .sheet-head 或文字不对，实际=' + JSON.stringify(r.saveMeta));
  assert(r.footerHasSave === false && r.footerButtons.length === 0, '弹窗 footer 不应有保存/按钮，实际=' + JSON.stringify(r.footerButtons));
  assert((r.saved.toast || '').includes('已保存'), '保存 toast 未含已保存，实际=' + JSON.stringify(r.saved.toast));
  assert(r.saved.sheetClosed === true, '保存后弹窗未关闭，实际=' + JSON.stringify(r.saved));
  assertRow(r.saved.rows, name, model, label);
  if (expectedCount !== undefined) assert(r.saved.rows.length === expectedCount, '保存后模型行数应为 ' + expectedCount + '，实际=' + JSON.stringify(r.saved.rows));
}

async function main() {
  const cdp = await connect();
  const run = async (name, body) => {
    try {
      const r = await cdp.page(V12_HELPERS + '\n' + body);
      console.log('PASS  ' + name + (r !== undefined ? '  ' + JSON.stringify(r) : ''));
      return r;
    } catch (e) {
      console.log('FAIL  ' + name + '  ' + e.message);
      throw e;
    }
  };
  try {
    await run('M1 初始：设置 0 模型且无旧预设/离线文案，对话空状态「添加模型」经 sentinel 打开添加弹窗', `
      await nav('我的');
      await v12Wait(() => txt('h1') === '我的' && $$('.provider-row').length === 0 && !!$('.provider-empty'), 12000, '设置页初始空状态未出现', () => ({ h1: txt('h1'), rows: v12Rows(), empty: !!$('.provider-empty'), body: (document.body.innerText || '').slice(0, 500) }));
      const emptyEl = $('.provider-empty');
      const settings = {
        h1: txt('h1'), rows: v12Rows(), empty: !!emptyEl, emptyVisible: !!emptyEl && emptyEl.getBoundingClientRect().height > 0,
        emptyText: txt('.provider-empty'), forbidden: v12Forbidden(document.body), addBtn: !!findBtn('添加')
      };
      await nav('对话');
      await v12Wait(() => txt('h1') === '对话' && !!$('.no-provider-banner'), 12000, '对话列表无模型 banner 未出现', () => ({ h1: txt('h1'), cards: $$('.conv-card').length, banner: !!$('.no-provider-banner'), body: (document.body.innerText || '').slice(0, 600) }));
      const bannerEl = $('.no-provider-banner');
      const chat = {
        h1: txt('h1'), cards: $$('.conv-card').length, banner: !!bannerEl, bannerVisible: !!bannerEl && bannerEl.getBoundingClientRect().height > 0,
        alias: !!$('.chat-no-provider-banner'), bannerText: (txt('.no-provider-banner') || '').replace(/\\s+/g, ' '),
        addBtn: !!findBtn('添加模型', bannerEl), forbidden: v12Forbidden(document.body)
      };
      clickBtn('添加模型', bannerEl);
      await v12Wait(() => txt('h1') === '我的' && !!$('.sheet') && txt('.sheet h2') === '添加 AI 模型', 12000, '点击添加模型后未进入设置并自动打开添加弹窗', () => ({ h1: txt('h1'), sheets: $$('.sheet').map(s => txt('h2', s)), body: (document.body.innerText || '').slice(0, 400) }));
      const sheet = v12Sheet();
      const save = $('#provider-save-btn');
      const modal = {
        h1: txt('h1'), title: txt('h2', sheet),
        saveInHead: !!save && !!save.closest('.sheet-head'), saveInFooter: !!save && !!save.closest('.sheet-footer'),
        footerButtons: $$('.sheet-footer button', sheet).map(b => (b.innerText || '').trim()),
        footerHasSave: $$('.sheet-footer button', sheet).some(b => (b.innerText || '').includes('保存')),
        protocols: $$('.protocol-option', sheet).map(b => ({ protocol: b.getAttribute('data-protocol'), text: (b.innerText || '').trim(), selected: b.classList.contains('selected'), checked: b.getAttribute('aria-checked') })),
        inputs: ['#provider-name-input', '#provider-key-input', '#provider-url-input', '#provider-model-input'].map(sel => { const el = $(sel, sheet); return { selector: sel, exists: !!el, type: el ? el.getAttribute('type') : null }; }),
        fetchBtn: !!$('#provider-fetch-models-btn', sheet), testBtn: !!$('#provider-test-btn', sheet),
        saveText: save ? (save.innerText || '').trim() : null
      };
      await v12CloseSheet();
      await v12Wait(() => !$('.sheet') && $$('.provider-row').length === 0 && !!$('.provider-empty'), 10000, '关闭弹窗后模型列表应为空', () => ({ sheet: !!$('.sheet'), rows: v12Rows(), empty: !!$('.provider-empty') }));
      return { settings, chat, modal, afterClose: { rows: v12Rows(), empty: !!$('.provider-empty'), emptyText: txt('.provider-empty'), sheet: !!$('.sheet') } };
    `).then(r => {
      assert(r.settings.h1 === '我的' && r.settings.rows.length === 0 && r.settings.empty && r.settings.emptyVisible, 'M1 设置页应为 0 个模型并显示空状态，实际=' + JSON.stringify(r.settings));
      assert((r.settings.emptyText || '').includes('还没有 AI 模型'), 'M1 .provider-empty 缺「还没有 AI 模型」，实际=' + JSON.stringify(r.settings.emptyText));
      assert(r.settings.forbidden.length === 0, 'M1 设置页出现旧预设/离线助手文字，实际命中=' + JSON.stringify(r.settings.forbidden));
      assert(r.chat.h1 === '对话' && r.chat.cards === 0 && r.chat.banner && r.chat.bannerVisible && r.chat.alias, 'M1 对话空状态错误，实际=' + JSON.stringify(r.chat));
      assert((r.chat.bannerText || '').includes('还没有 AI 模型') && r.chat.addBtn, 'M1 无模型 banner 文案或「添加模型」按钮缺失，实际=' + JSON.stringify(r.chat));
      assert(r.chat.forbidden.length === 0, 'M1 对话页出现旧预设/离线助手文字，实际命中=' + JSON.stringify(r.chat.forbidden));
      const m = r.modal;
      assert(m.h1 === '我的' && m.title === '添加 AI 模型', 'M1 未跳转到设置或弹窗标题错误，实际=' + JSON.stringify({ h1: m.h1, title: m.title }));
      assert(m.saveInHead === true && m.saveInFooter === false && m.saveText === '保存', 'M1 保存按钮应在 .sheet-head 内，实际=' + JSON.stringify({ inHead: m.saveInHead, inFooter: m.saveInFooter, text: m.saveText }));
      assert(m.footerHasSave === false && m.footerButtons.length === 0, 'M1 添加弹窗 footer 不应有保存按钮，实际=' + JSON.stringify(m.footerButtons));
      assert(m.protocols.length === 3 && ['openai', 'claude', 'gemini'].every(k => m.protocols.some(x => x.protocol === k)), 'M1 协议按钮应恰为三种，实际=' + JSON.stringify(m.protocols));
      assert(m.protocols.some(x => x.protocol === 'openai' && x.text === 'OpenAI 兼容' && x.selected && x.checked === 'true')
        && m.protocols.some(x => x.protocol === 'claude' && x.text === 'Claude') && m.protocols.some(x => x.protocol === 'gemini' && x.text === 'Gemini'), 'M1 协议文案/默认选中不对，实际=' + JSON.stringify(m.protocols));
      assert(m.inputs.length === 4 && m.inputs.every(x => x.exists), 'M1 应有名称/Key/URL/模型四个输入框，实际=' + JSON.stringify(m.inputs));
      assert((m.inputs.find(x => x.selector === '#provider-key-input') || {}).type === 'password', 'M1 API Key 输入框应为 password，实际=' + JSON.stringify(m.inputs));
      assert(m.fetchBtn && m.testBtn, 'M1 缺少「获取模型」或「API 测试」按钮，实际=' + JSON.stringify({ fetch: m.fetchBtn, test: m.testBtn }));
      assert(r.afterClose.rows.length === 0 && r.afterClose.empty && !r.afterClose.sheet && (r.afterClose.emptyText || '').includes('还没有 AI 模型'), 'M1 关闭弹窗后应仍为 0 模型，实际=' + JSON.stringify(r.afterClose));
    });

    await run('M1b 初始：对话列表点「新建对话」同样跳到设置并自动打开添加弹窗', `
      await nav('对话');
      await v12Wait(() => txt('h1') === '对话' && !!$('button[aria-label="新建对话"]'), 12000, '对话列表未加载', () => ({ h1: txt('h1'), buttons: $$('button').map(b => (b.innerText || '').trim()).filter(Boolean).slice(0, 30) }));
      $('button[aria-label="新建对话"]').click();
      await v12Wait(() => txt('h1') === '我的' && !!$('.sheet') && txt('.sheet h2') === '添加 AI 模型', 12000, '点击新建对话后未进入设置并打开添加弹窗', () => ({ h1: txt('h1'), sheets: $$('.sheet').map(s => txt('h2', s)), buttons: $$('button').map(b => (b.innerText || '').trim()).filter(Boolean).slice(0, 30) }));
      const result = { h1: txt('h1'), title: txt('.sheet h2'), rows: v12Rows(), sheet: !!$('.sheet') };
      await v12CloseSheet();
      await v12Wait(() => !$('.sheet') && $$('.provider-row').length === 0 && !!$('.provider-empty'), 10000, '关闭弹窗后应为 0 模型', () => ({ sheet: !!$('.sheet'), rows: v12Rows(), empty: !!$('.provider-empty') }));
      return { ...result, rowsAfterClose: v12Rows(), emptyAfterClose: !!$('.provider-empty') };
    `).then(r => {
      assert(r.h1 === '我的' && r.title === '添加 AI 模型' && r.sheet === true, 'M1b 新建对话未经 sentinel 打开添加弹窗，实际=' + JSON.stringify(r));
      assert(r.rows.length === 0 && r.rowsAfterClose.length === 0 && r.emptyAfterClose === true, 'M1b 关闭弹窗后应仍为 0 模型，实际=' + JSON.stringify(r));
    });

    await run('M2 添加 Mock AI（OpenAI 兼容）：获取模型列表、选 zhiyu-mock、API 测试、右上角保存', `
      if (txt('h1') !== '我的') await nav('我的');
      return await v12AddProvider('Mock AI', 'openai', 'http://127.0.0.1:8787/v1', 'test-key', 'zhiyu-mock');
    `).then(r => {
      const need = ['zhiyu-mock', 'vision-mock', 'study-model-x', 'claude-mock', 'gemini-mock'];
      assert(r.defaultProtocol === 'openai', 'M2 默认协议应为 openai，实际=' + JSON.stringify(r.defaultProtocol));
      assert(need.every(m => r.options.includes(m)), 'M2 获取模型列表缺少期望模型，实际=' + JSON.stringify(r.options));
      assertAdded(r, 'Mock AI', 'openai', 'zhiyu-mock', 'OpenAI 兼容', 1);
    });

    await run('M3 添加 Claude Mock：协议 claude、URL 不含 /v1、选 claude-mock、API 测试、保存', `
      if (txt('h1') !== '我的') await nav('我的');
      return await v12AddProvider('Claude Mock', 'claude', 'http://127.0.0.1:8787', 'test-claude-key', 'claude-mock');
    `).then(r => {
      assertAdded(r, 'Claude Mock', 'claude', 'claude-mock', 'Claude', 2);
    });

    await run('M4 添加 Gemini Mock：协议 gemini、URL /v1beta、选 gemini-mock、API 测试、保存', `
      if (txt('h1') !== '我的') await nav('我的');
      return await v12AddProvider('Gemini Mock', 'gemini', 'http://127.0.0.1:8787/v1beta', 'test-gemini-key', 'gemini-mock');
    `).then(r => {
      assertAdded(r, 'Gemini Mock', 'gemini', 'gemini-mock', 'Gemini', 3);
    });

    await run('M5a 编辑 Claude Mock：密钥不回显、placeholder/提示存在，不填 Key 保存后仍已配置', `
      const sheet = await v12OpenEdit('Claude Mock');
      const key = $('#provider-key-input');
      const sel = sheet.querySelector('.protocol-option.selected');
      const meta = {
        title: txt('h2', sheet), protocol: sel ? sel.getAttribute('data-protocol') : null,
        keyType: key ? key.getAttribute('type') : null, keyValue: key ? key.value : null,
        placeholder: key ? key.getAttribute('placeholder') : null, hint: !!$('.sheet .key-saved-hint'), hintText: txt('.sheet .key-saved-hint')
      };
      const saved = await v12Save('Claude Mock', '已配置');
      return { ...meta, saved };
    `).then(r => {
      assert(r.title === '编辑 AI 模型' && r.protocol === 'claude', 'M5a 编辑弹窗标题/协议错误，实际=' + JSON.stringify(r));
      assert(r.keyType === 'password', 'M5a API Key 输入框应为 password，实际=' + JSON.stringify(r.keyType));
      assert(r.keyValue === '', 'M5a 编辑时 Key 输入框应为空，实际=' + JSON.stringify(r.keyValue));
      assert((r.placeholder || '').includes('已保存'), 'M5a Key placeholder 应含「已保存」，实际=' + JSON.stringify(r.placeholder));
      assert(r.hint === true && (r.hintText || '').includes('已有密钥保存在系统安全存储中'), 'M5a .key-saved-hint 缺失或文案不符，实际=' + JSON.stringify(r.hintText));
      assert(r.saved.sheetClosed === true && r.saved.row && r.saved.row.right.includes('已配置') && !r.saved.row.right.includes('待配置 Key'), 'M5a 不填 Key 保存后应仍为已配置，实际=' + JSON.stringify(r.saved));
    });

    await run('M5b 再次编辑点「移除已保存的密钥」并保存：行变为「待配置 Key」', `
      const sheet = await v12OpenEdit('Claude Mock');
      const key = $('#provider-key-input');
      const before = { placeholder: key ? key.getAttribute('placeholder') : null, hint: !!$('.sheet .key-saved-hint') };
      const removeBtn = await v12Wait(() => { const b = $$('.sheet button').find(x => (x.innerText || '').trim() === '移除已保存的密钥'); return b && !b.disabled ? b : false; }, 8000, '编辑弹窗中未找到「移除已保存的密钥」', () => ({ buttons: $$('.sheet button').map(b => (b.innerText || '').trim()).filter(Boolean), hint: !!$('.sheet .key-saved-hint') }));
      removeBtn.click();
      await v12Wait(() => { const w = $('.sheet .key-saved-hint.warning'); return w && (w.innerText || '').includes('保存后将移除已保存的密钥'); }, 8000, '点击移除后未出现警告提示', () => ({ hint: txt('.sheet .key-saved-hint'), warning: !!$('.sheet .key-saved-hint.warning'), buttons: $$('.sheet button').map(b => (b.innerText || '').trim()).filter(Boolean) }));
      const warning = txt('.sheet .key-saved-hint.warning');
      const saved = await v12Save('Claude Mock', '待配置 Key');
      return { before, warning, saved };
    `).then(r => {
      assert(r.before.hint === true && (r.before.placeholder || '').includes('已保存'), 'M5b 移除前应显示已保存提示/placeholder，实际=' + JSON.stringify(r.before));
      assert((r.warning || '').includes('保存后将移除已保存的密钥'), 'M5b 移除警告文案不符，实际=' + JSON.stringify(r.warning));
      assert(r.saved.sheetClosed === true && r.saved.row && r.saved.row.right.includes('待配置 Key') && !r.saved.row.right.includes('已配置'), 'M5b 移除密钥保存后应为待配置 Key，实际=' + JSON.stringify(r.saved));
    });

    await run('M5c 再次编辑 Claude Mock 填入 test-claude-key 保存：必须恢复「已配置」', `
      const sheet = await v12OpenEdit('Claude Mock');
      const key = $('#provider-key-input');
      const before = {
        hint: !!$('.sheet .key-saved-hint'), hintText: txt('.sheet .key-saved-hint'),
        keyType: key ? key.getAttribute('type') : null, keyValue: key ? key.value : null,
        placeholder: key ? key.getAttribute('placeholder') : null
      };
      await fill($('#provider-key-input'), 'test-claude-key');
      const saved = await v12Save('Claude Mock', '已配置');
      return { before, saved };
    `).then(r => {
      assert(r.before.hint === false && r.before.keyValue === '' && !(r.before.placeholder || '').includes('已保存') && r.before.keyType === 'password', 'M5c 移除后编辑状态不应再显示已保存密钥，实际=' + JSON.stringify(r.before));
      assert(r.saved.sheetClosed === true && r.saved.row && r.saved.row.right.includes('已配置') && !r.saved.row.right.includes('待配置 Key'), 'M5c 填入 Key 保存后必须恢复已配置，实际=' + JSON.stringify(r.saved));
    });

    await run('M6 最终：仅 3 个模型且均可用、无预设/内置助手；学习台 3/15/0；对话 0 条', `
      if (txt('h1') !== '我的') await nav('我的');
      await v12Wait(() => txt('h1') === '我的' && $$('.provider-row').length === 3, 12000, '最终设置页应有 3 个模型行', () => ({ h1: txt('h1'), rows: v12Rows(), sheet: !!$('.sheet') }));
      const settings = { h1: txt('h1'), empty: !!$('.provider-empty'), rows: v12Rows(), forbidden: v12Forbidden(document.body), sheet: !!$('.sheet') };
      await nav('学习台');
      await v12Wait(() => !!$('.hero-card') && $$('.stat-card strong').length === 3, 12000, '学习台统计未加载', () => ({ h1: txt('h1'), stats: $$('.stat-card strong').map(e => e.innerText.trim()), body: (document.body.innerText || '').slice(0, 400) }));
      const home = { stats: $$('.stat-card strong').map(e => e.innerText.trim()), forbidden: v12Forbidden(document.body), recents: $$('.recent-chat').length };
      await nav('对话');
      await v12Wait(() => txt('h1') === '对话', 12000, '对话页未加载', () => ({ h1: txt('h1'), body: (document.body.innerText || '').slice(0, 400) }));
      await sleep(300);
      const chat = { h1: txt('h1'), cards: $$('.conv-card').length, forbidden: v12Forbidden(document.body), banner: !!$('.no-provider-banner'), composer: !!$('#chat-input') };
      return { settings, home, chat };
    `).then(r => {
      const expected = ['Claude Mock', 'Gemini Mock', 'Mock AI'];
      assert(r.settings.h1 === '我的' && r.settings.sheet === false && r.settings.rows.length === 3, 'M6 设置页应恰有 3 个模型行，实际=' + JSON.stringify(r.settings));
      const names = r.settings.rows.map(x => x.name).sort();
      assert(JSON.stringify(names) === JSON.stringify(expected), 'M6 模型名称集合不符，实际=' + JSON.stringify(names));
      assert(r.settings.empty === false && r.settings.forbidden.length === 0, 'M6 设置页仍有空状态或旧文案，实际=' + JSON.stringify(r.settings));
      const byName = {};
      r.settings.rows.forEach(x => { byName[x.name] = x; });
      assertRow(r.settings.rows, 'Mock AI', 'zhiyu-mock', 'OpenAI 兼容');
      assertRow(r.settings.rows, 'Claude Mock', 'claude-mock', 'Claude');
      assertRow(r.settings.rows, 'Gemini Mock', 'gemini-mock', 'Gemini');
      assert(byName['Claude Mock'] && byName['Claude Mock'].right.includes('已配置'), 'M6 Claude Mock 必须恢复为已配置，实际=' + JSON.stringify(r.settings.rows));
      assert(JSON.stringify(r.home.stats) === JSON.stringify(['3', '15', '0']) && r.home.forbidden.length === 0 && r.home.recents === 0, 'M6 学习台统计/最近对话不符，实际=' + JSON.stringify(r.home));
      assert(r.chat.h1 === '对话' && r.chat.cards === 0 && r.chat.forbidden.length === 0, 'M6 对话页应为 0 条且无旧预设文案，实际=' + JSON.stringify(r.chat));
    });

    console.log('V12_MODELS_E2E_OK');
  } finally {
    cdp.close();
  }
}

main().catch(e => { console.error(e.stack || e.message); process.exit(1); });
