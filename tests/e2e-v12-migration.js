// v1.2/v1.3 升级迁移验收：模拟 v1.1 状态（含离线助手、DeepSeek/通义/智谱/自定义预设、我的学习模型、两个自建模型，
// 以及一条没有 TeacherId 的旧对话），重启后确认预设与“我的学习模型”被清理、用户自建模型保留、协议保持有效，
// schemaVersion 升级到 3、不自动生成老师、旧对话的 TeacherId 为空且消息/书单快照保留，并触发一次保存验证迁移结果已落盘。
// 前置：先 reset-and-wait（0 模型/3 知识库/0 对话），宿主机 adb 已 root（Release 包通过 adb root 读写应用私有状态）。
// 只读写非敏感的状态文件（provider 元数据，不含 API Key），不接触系统安全存储中的任何密钥。
const { connect } = require('../tools/e2e-lib');
const picker = require('../tools/android-picker');
const fs = require('fs');
const path = require('path');

const PKG = 'com.zhiyulabs.zhiyu';
const REL_STATE = 'files/zhiyu-state.json';
const ABS_STATE = `/data/data/${PKG}/${REL_STATE}`;
const LOCAL_STATE = path.resolve('.test-temp/v12-migration-old-state.json');
const sleep = ms => new Promise(r => setTimeout(r, ms));
const assert = (cond, msg) => { if (!cond) throw new Error('ASSERT: ' + msg); };

function readState() {
  try { return picker.adb(['shell', 'run-as', PKG, 'cat', REL_STATE]); }
  catch (e) { return picker.adb(['shell', 'cat', ABS_STATE]); }
}

async function launchAndAttach() {
  picker.adb(['shell', 'monkey', '-p', PKG, '-c', 'android.intent.category.LAUNCHER', '1']);
  const start = Date.now();
  let last = '';
  while (Date.now() - start < 60000) {
    await sleep(1200);
    try {
      const pid = picker.adb(['shell', 'pidof', PKG]).trim().split(/\s+/)[0];
      if (!pid) { last = 'no pid'; continue; }
      picker.adb(['forward', '--remove-all']);
      picker.adb(['forward', 'tcp:9222', `localabstract:webview_devtools_remote_${pid}`]);
      picker.adb(['reverse', 'tcp:8787', 'tcp:8787']);
      picker.adb(['reverse', 'tcp:8788', 'tcp:8788']);
      const cdp = await connect();
      let keep = false;
      try {
        const ready = await cdp.page(`return !$('.boot-screen') && !!$('.hero-card') && $$('.stat-card strong').length === 3;`);
        if (ready) { keep = true; return cdp; }
        last = 'page not ready';
      } finally { if (!keep) cdp.close(); }
    } catch (e) { last = e.message; }
  }
  throw new Error('app did not become ready after migration: ' + last);
}

(async () => {
  const id = picker.adb(['shell', 'id']).trim();
  assert(id.includes('uid=0'), '请先执行 adb root 并等待 adbd 重启（当前: ' + id.slice(0, 80) + '）');
  picker.adb(['reverse', 'tcp:8787', 'tcp:8787']);
  picker.adb(['reverse', 'tcp:8788', 'tcp:8788']);

  // 1) 读取干净状态并构造旧版状态（只改 provider 元数据、schemaVersion 与 lastProviderId）。
  const seed = JSON.parse(readState());
  assert((seed.providers || []).length === 0, '迁移测试需要从 0 个模型开始，请先 reset-and-wait');
  assert((seed.conversations || []).length === 0, '迁移测试需要从 0 个对话开始，请先 reset-and-wait');
  assert((seed.knowledgeBases || []).length === 3, '迁移测试需要 3 个种子知识库，请先 reset-and-wait');

  const provider = (id, name, kind, extra = {}) => ({
    id, name, kind, icon: '🧩', color: '#3A6EA5', baseUrl: '', model: '', description: '', isBuiltIn: false, ...extra
  });
  const legacy = [
    provider('builtin-guide', '知屿导读助手', 'demo', { icon: '🌿', color: '#2B6F63', isBuiltIn: true, description: '离线可用 · 检索整理' }),
    provider('deepseek', 'DeepSeek', 'openai', { icon: '🐋', color: '#2E6685', baseUrl: 'https://api.deepseek.com/v1', model: 'deepseek-flash' }),
    provider('qwen', '通义千问', 'openai', { icon: '☁️', color: '#7A5AA6', baseUrl: 'https://dashscope.aliyuncs.com/compatible-mode/v1', model: 'qwen-plus' }),
    provider('zhipu', '智谱 GLM', 'openai', { icon: '✨', color: '#7A6016', baseUrl: 'https://open.bigmodel.cn/api/paas/v4', model: 'glm-4-flash' }),
    provider('custom', '自定义模型', 'openai', { icon: '🧩', baseUrl: '', model: '' }),
    provider('mine-learn', '我的学习模型', 'openai', { icon: '🦉', baseUrl: 'http://127.0.0.1:8787/v1', model: 'study-model-x' }),
    provider('keep-openai', '保留模型', 'openai', { baseUrl: 'http://127.0.0.1:8787/v1', model: 'study-model-x', description: '升级前自建' }),
    provider('keep-claude', '保留 Claude', 'claude', { baseUrl: 'http://127.0.0.1:8787', model: 'claude-mock' })
  ];
  seed.schemaVersion = 1;
  seed.providers = legacy;
  seed.settings.lastProviderId = 'deepseek';
  // v1.1 旧对话（无 TeacherId）：迁移后应保留消息、引用与书单快照，TeacherId 为空，Teachers 不自动生成。
  const oldKbs = seed.knowledgeBases.slice(0, 2).map(k => k.id);
  const oldEntryKb = seed.knowledgeBases[0];
  const oldEntry = oldEntryKb.entries[0];
  const oldContents = {
    user: '迁移前的问题：费曼学习法是什么？',
    assistant: '迁移前的回答：用简单的话讲给外行听。'
  };
  const oldConv = {
    id: 'mig-conv-legacy',
    title: '迁移前的旧对话',
    providerId: 'keep-openai',
    knowledgeBaseIds: oldKbs,
    messages: [
      {
        id: 'mig-msg-1', role: 'user', content: oldContents.user, images: [], citations: [],
        createdAt: new Date().toISOString(), modelName: '', providerId: 'keep-openai', isError: false
      },
      {
        id: 'mig-msg-2', role: 'assistant', content: oldContents.assistant, images: [],
        citations: [{
          knowledgeBaseId: oldEntryKb.id, knowledgeBaseName: oldEntryKb.name,
          entryId: oldEntry.id, entryTitle: oldEntry.title, snippet: (oldEntry.content || '').slice(0, 60)
        }],
        createdAt: new Date().toISOString(), modelName: 'study-model-x', providerId: 'keep-openai', isError: false
      }
    ],
    createdAt: new Date().toISOString(),
    updatedAt: new Date().toISOString()
  };
  seed.conversations = [oldConv];
  fs.mkdirSync(path.dirname(LOCAL_STATE), { recursive: true });
  fs.writeFileSync(LOCAL_STATE, JSON.stringify(seed, null, 2), 'utf8');

  // 2) 停止应用，先备份新装状态，再写入旧版状态并修正属主。
  picker.adb(['shell', 'am', 'force-stop', PKG]);
  await sleep(500);
  picker.adb(['push', LOCAL_STATE, '/data/local/tmp/v12-migration-old-state.json']);
  picker.adb(['shell', 'cp', '/data/local/tmp/v12-migration-old-state.json', ABS_STATE]);
  const uid = picker.adb(['shell', 'stat', '-c', '%u', `/data/data/${PKG}`]).trim();
  if (uid) picker.adb(['shell', 'chown', `${uid}:${uid}`, ABS_STATE]);
  picker.adb(['shell', 'chmod', '600', ABS_STATE]);

  // 3) 启动，检查内存中迁移后的模型列表。
  let cdp = await launchAndAttach();
  try {
    const result = await cdp.page(`
      await nav('我的');
      await waitFor(() => $$('.provider-row').length > 0, 8000, 200);
      await sleep(500);
      const rows = $$('.provider-row').map(r => r.innerText.replace(/\\s+/g, ' '));
      return {
        rows,
        names: rows.map(r => r.split(' ')[0]),
        hasLegacy: /DeepSeek|通义千问|智谱|自定义模型|我的学习模型|知屿导读助手|离线可用/.test(document.body.innerText),
        hasEmpty: !!$('.provider-empty')
      };
    `);
    console.log('PASS  MIG-1 重启后模型列表  ' + JSON.stringify(result));
    assert(result.rows.length === 2 && !result.hasEmpty && !result.hasLegacy, '迁移后模型列表不对: ' + JSON.stringify(result));
    const all = result.rows.join('\n');
    assert(all.includes('保留模型') && all.includes('study-model-x') && all.includes('OpenAI 兼容') && all.includes('待配置 Key'), '保留的 OpenAI 兼容模型丢失: ' + all);
    assert(all.includes('保留 Claude') && all.includes('claude-mock') && all.includes('Claude') && all.includes('待配置 Key'), '保留的 Claude 模型或协议丢失: ' + all);

    // 4) 切换主题触发一次保存，让规范化后的状态落盘（随后恢复浅色）。
    await cdp.page(`
      clickContains('.segmented.three button', '深色');
      await sleep(650);
      clickContains('.segmented.three button', '浅色');
      await sleep(650);
      return true;
    `);
    const disk = JSON.parse(readState());
    const ids = (disk.providers || []).map(p => p.id).sort();
    const stored = {
      schemaVersion: disk.schemaVersion,
      ids,
      kinds: (disk.providers || []).map(p => p.kind).sort(),
      names: (disk.providers || []).map(p => p.name).sort(),
      lastProviderId: disk.settings?.lastProviderId,
      hasLegacyNames: /DeepSeek|通义千问|智谱|自定义模型|我的学习模型|知屿导读助手/.test(JSON.stringify(disk.providers || [])),
      lastProviderLegacy: ['deepseek', 'qwen', 'zhipu', 'custom', 'builtin-guide', 'mine-learn'].includes(disk.settings?.lastProviderId),
      teachers: (disk.teachers || []).length,
      lastTeacherId: disk.settings?.lastTeacherId,
      conversations: (disk.conversations || []).map(c => ({
        id: c.id,
        teacherId: c.teacherId,
        providerId: c.providerId,
        knowledgeBaseIds: c.knowledgeBaseIds,
        messageCount: (c.messages || []).length,
        messageRoles: (c.messages || []).map(m => m.role),
        messageContents: (c.messages || []).map(m => m.content),
        citationCount: (c.messages || []).reduce((n, m) => n + (m.citations || []).length, 0)
      }))
    };
    console.log('PASS  MIG-2 迁移结果已落盘  ' + JSON.stringify(stored));
    assert(stored.schemaVersion === 3, 'schemaVersion 未升级到 3: ' + stored.schemaVersion);
    assert(JSON.stringify(ids) === JSON.stringify(['keep-claude', 'keep-openai']), '落盘 provider 集合不对: ' + JSON.stringify(ids));
    assert(JSON.stringify(stored.kinds) === JSON.stringify(['claude', 'openai']), '协议未保留: ' + JSON.stringify(stored.kinds));
    assert(!stored.hasLegacyNames && !stored.lastProviderLegacy, '旧预设/我的学习模型仍残留: ' + JSON.stringify(stored));
    assert(stored.teachers === 0 && stored.lastTeacherId === '', '迁移后不应自动生成老师或保留 LastTeacherId: ' + JSON.stringify({ teachers: stored.teachers, lastTeacherId: stored.lastTeacherId }));
    assert(stored.conversations.length === 1, '旧对话数量应保留 1 个: ' + JSON.stringify(stored.conversations));
    const legacyConv = stored.conversations[0];
    assert(legacyConv.id === 'mig-conv-legacy' && legacyConv.providerId === 'keep-openai', '旧对话 Id/ProviderId 未保留: ' + JSON.stringify(legacyConv));
    assert(legacyConv.teacherId === '', '迁移后旧对话 TeacherId 应为空: ' + JSON.stringify(legacyConv.teacherId));
    assert(JSON.stringify(legacyConv.knowledgeBaseIds) === JSON.stringify(oldKbs), '旧对话书单快照未保留: ' + JSON.stringify(legacyConv.knowledgeBaseIds));
    assert(JSON.stringify(legacyConv.messageRoles) === JSON.stringify(['user', 'assistant'])
      && legacyConv.messageContents[0] === oldContents.user
      && legacyConv.messageContents[1] === oldContents.assistant
      && legacyConv.citationCount === 1, '旧对话消息/引用未保留: ' + JSON.stringify({ roles: legacyConv.messageRoles, citationCount: legacyConv.citationCount }));

    // 5) 迁移后的状态可正常“重置全部数据”，回到干净初始态。
    await cdp.page(`
      clickContains('.settings-row', '重置全部数据');
      await waitFor(() => !!$('.confirm-dialog'), 5000, 150);
      clickBtn('重置全部数据', $('.confirm-dialog'));
      await waitFor(() => !$('.confirm-dialog') && !$('.sheet'), 10000, 200);
      await sleep(800);
      const rows = $$('.provider-row').length;
      const empty = txt('.provider-empty');
      await nav('学习台');
      const stats = $$('.stat-card strong').map(e => e.innerText.trim());
      return { rows, empty, stats };
    `).then(r => {
      console.log('PASS  MIG-3 迁移后可重置回干净状态  ' + JSON.stringify(r));
      assert(r.rows === 0 && r.empty && r.empty.includes('还没有 AI 模型') && JSON.stringify(r.stats) === JSON.stringify(['3', '15', '0']), '迁移后重置失败: ' + JSON.stringify(r));
    });
    const finalState = JSON.parse(readState());
    assert((finalState.providers || []).length === 0, '重置后 provider 未清空');
    assert((finalState.conversations || []).length === 0, '重置后对话未清空');
    console.log('V12_MIGRATION_E2E_OK');
  } finally {
    cdp.close();
  }
})().catch(e => { console.error(e.stack || e.message); process.exit(1); });
