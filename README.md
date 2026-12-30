# 知屿 ZhiYu · 学习与知识库 Android App

> 先建一家公司，再和员工一起把软件做出来。  
> 本项目由虚构公司「知屿科技」的六位 AI 协作者角色完成产品、设计、工程、AI 安全、内容与测试工作，最终交付一个可安装的安卓学习 App。

![知屿 · DeepSeek 深度思考与智能搜索](deliverables/screenshots/zhiyu-v140-01-real-answer.png)

## 立即安装

- **应用名称**：知屿（label）
- **版本**：v1.4.0（versionCode 6）
- **包名**：`com.zhiyulabs.zhiyu`
- **安装包**：[ZhiYu-v1.4.0-android.apk](https://github.com/ReidDuan/ZhiYu/releases/download/v1.4.0/ZhiYu-v1.4.0-android.apk)
- **大小**：34,034,403 字节（约 32.5 MB）
- **SHA-256**：`763B0BEF3D3A59A908609BF25B45E98BD18949F8790D31439EF7534CF33BF9ED`
- **签名**：使用 Android Debug 证书（`CN=Android Debug`，`O=Android, C=US`）的验收签名（与 v1.3.1 相同的验收签名方式）。适合直接安装验收，**不应直接上架应用商店**；正式发布请使用自有发布密钥重新签名。
- **系统要求**：Android 7.0 及以上（minSdk 24，targetSdk 37）；原生库 ABI 为 `arm64-v8a`、`x86_64`。
- **源码包**：[ZhiYu-v1.4.0-source.zip](https://github.com/ReidDuan/ZhiYu/releases/download/v1.4.0/ZhiYu-v1.4.0-source.zip)（v1.4.0 源码包由最终发布流程生成；大小与 SHA-256 以 [deliverables/SHA256SUMS.txt](deliverables/SHA256SUMS.txt) 为准）
- **数据格式**：`schemaVersion=3`（与 v1.3.1 相同）
- **模型与 Key**：知屿继续**不内置任何模型**、不附带 API Key；AI 对话仍需你自建模型服务并填写自己的 API Key。

把 APK 发送到手机后允许「安装未知应用」并安装，或连接已开启 USB 调试的设备执行：

```powershell
adb install -r ZhiYu-v1.4.0-android.apk
```

> v1.4.0 的 APK 与源码包见 [GitHub Releases](https://github.com/ReidDuan/ZhiYu/releases/latest)；大小与 SHA-256 以仓库内 [deliverables/SHA256SUMS.txt](deliverables/SHA256SUMS.txt) 为准。历史版本的 APK 与源码包不在本仓库中分发；测试书只用于本机验收，不随仓库或源码包提供。

## 首次使用

- **无需账号**：知屿没有注册、登录或云端同步。
- **本地功能离线可用**：阅读、检索、知识库与条目的新建/编辑/删除、掌握标记、导入导出、书单老师的新建/编辑/删除、主题与字体设置都不依赖网络。
- **AI 对话必须自建模型**：知屿继续**不提供任何内置或推荐模型**，也不附带 API Key。首次使用需在「我的 → AI 模型 → 添加」或对话页的「添加模型」中配置自己的模型并填写 API Key。
- **没有可用模型时**：对话页显示「还没有 AI 模型」提示，输入框、图片附件和发送按钮禁用；「我的老师」仍可查看、新建、编辑和删除，但开始老师对话需要先添加可用模型。没有 Key 的模型显示「待配置 Key」，同样不能发送消息。
- 首次启动载入 3 个内置示例知识库（学习方法、AI 素养、表达与写作），共 15 条学习笔记，可自由编辑、删除或导出。

## v1.4.0 更新：PDF 三带、导入粒度、DeepSeek 深度思考与搜索、API 预设、UI 清理、护眼主题与最终应用图标

v1.4.0（versionCode 6）在 v1.3.1 的长书导入基础上新增：

1. **PDF 每页上/中/下三带**：每个有文字的非空页按正文垂直范围分为上/中/下三带，标题为「第 N 页（上）」「第 N 页（中）」「第 N 页（下）」；任一带为空或词序不一致时回退为整页正文按顺序分 3 段；每页至少 3 条（有效文字不足 3 字的极端页保留 1 条，空白页跳过，扫描/纯图片 PDF 仍不支持 OCR）；单带超过 8,000 字继续拆块并加「（i/n）」。PDF 忽略粒度选项，固定每页三带。
2. **导入粒度可选**：TXT / Markdown / EPUB / MOBI / AZW / AZW3 的正文（无论有无章节）都按粒度切块：**细 300–800 字/条（默认）、中 800–1600、粗 2200–3000、自定义 100–8000（最小≤最大）**。较大章节不再因为「≤8000 字」就整章一条；PDF 固定每页三带。
3. **单本上限 20,000 条**：文档解析、导入层与 JSON 备份/恢复的单知识库上限统一提高到 **20,000 条**。单文件仍 40 MB，JSON 仍 64 MB / 每库 20,000 条，单条存储 20,000 字、解析阶段单条约 12,000 字；达到上限仍可能截断。旧库不会自动重切，需要重新导入。
4. **DeepSeek 深度思考 / 智能搜索**：模型被识别为 DeepSeek 且使用 OpenAI 兼容协议时，对话页显示「深度思考」「智能搜索」两个对话级开关并持久化。开启后发送 `thinking:{"type":"enabled"}` 与 `tools:[{"type":"deepseek_web_search"}]`（关闭深度思考显式发送 `thinking:{"type":"disabled"}`，关闭搜索时移除预设中的该工具），并解析 `reasoning_content`、`server_tool_calls` / `server_tool_event`、`annotations`，分别显示可折叠的「深度思考过程」与独立「联网来源 · N」。搜索由 DeepSeek 服务端执行，客户端不执行搜索，模型自行判断是否搜索；同一对话追问时历史 `reasoning_content` 随助手消息回传，`tools` 声明在多轮中继续可用；仅支持 OpenAI 兼容协议，不自动更换模型，联网工具要求 `deepseek-flash`。
5. **开放 API 预设（最终 Release 支持两种模式）**：模型配置新增「服务商」（自动识别 / DeepSeek / 通用）与「开放 API 预设」文本框。① **JSON 对象**（trim 后以 `{` 开头且能解析）：合并进每次对话请求体（Chat API 无状态，不存在独立的先配置会话请求）；顶层 `api_key` / `apiKey` / `key` / `authorization` / `headers` 禁止；重复字段被拒；基础字段 `model` / `messages` / `stream`（Claude 另有 `max_tokens`；Gemini 有 `contents` / `system_instruction`）不可被覆盖；DeepSeek 的 `thinking` / `tools` 再由对话开关权威覆盖；OpenAI / Claude / Gemini 三种协议都支持顶层预设合并（Gemini `generationConfig` 递归合并）。② **普通文本**（其他文本，包括自然语言、多行、数组文本等）：作为额外系统指令注入 system 消息（OpenAI `messages` 的 system、Claude `system`、Gemini `system_instruction`），位于对话前；不执行代码、不解析 URL、不写请求体、不读取密钥；文本中出现 API Key 字样不拦截。空 / 纯空白无效，上限 8,000 字符；以 `{` 开头但坏 JSON 仍被拒绝，错误提示普通文本不要以 `{` 开头。预设不是可执行代码，也不是密钥；TestConnection 三协议也注入。
6. **测试补齐**：`tests/AiCoreProbe` 从 23 项扩展到 **36 项**（新增普通文本三协议注入、坏 JSON、8,000 字符限制、普通文本含密钥字样不拦截、DeepSeek 组合等，正式日志 `build-logs/ai-core-probe-v140-textpreset.log`）；`tools/mock-openai-server.js` 支持 DeepSeek Mock 模式（仅 `deepseek*` 模型或带 `thinking` / `deepseek_web_search` 时启用，旧 `zhiyu-mock` 行为不变）；`tests/mock-protocols-probe.js` 28 项。
7. **最终 Release UI 清理（多轮）**：主页删除「今日一读」整段与「开始今日一读」按钮、顶部 `.hero-card` 大横幅（「今天，想弄懂什么？」/「问问 AI」/插画）以及「继续学习」整个 section（标题、全部知识库链接、知识库横滑卡、新建知识库卡 / 空状态）；保留 header、统计卡、最近对话与页脚，并把页脚固定到页面最底部（底部导航上方，内容不足一屏时也推到底；`.home-scroll` flex 列 + `.home-foot { margin-top:auto }`）。「对话」页删除顶部 `.chat-intro-card`（「选一位老师，让 TA 用你的书来讲课」、步骤、发起对话按钮）、「我的老师」section 的 `.teacher-empty`（还没有老师 / 创建第一位老师）与相关残余引导文案；保留页头「对话」、新建对话＋按钮、「我的老师」标题、新建老师按钮，以及有老师时的老师卡片 / 新对话 / 编辑功能。「我的」页删除底部「关于」整段、认识团队按钮、团队弹窗 / `TeamMembers` 与页面最底部公司页脚，页面以「数据与隐私」收尾（h2 只有 AI 模型 / 外观 / 数据与隐私）；模型配置弹窗删除原 test-row，改为模型 ID 独占一行、下方右对齐同一行「获取模型 → API 测试」（测试在获取模型右侧），压缩/删除 URL、模型 ID、已保存密钥、服务商的冗长提示，最终预设提示为「可填 JSON 对象（合并进请求体）或普通文本（作为额外系统指令）；勿写 API Key/Header。」，并删除弹窗底部「API Key 仅保存在本机安全存储」页脚；所有字段、id、预设校验、API 测试结果与删除模型按钮保留。相关一次性 / 多余 CSS 已删除。
8. **全部对话恢复平铺（撤销按书籍分组）**：最终 Release 使用单个 `.conversation-list` 平铺全部对话，顶部文案「共 N 个对话 · 按最近更新排序」；按 `UpdatedAt` 倒序。此前中间构建曾实现按冻结的 `KnowledgeBaseIds` 快照知识库名称分组，**最终 Release 已撤销**，`conv-group` / `ConversationGroups` 已删除；`09-chat-groups.png` 仅作为已撤销的历史截图保留，不是当前功能。卡片功能、老师标签、引用数量与消息数保留。
9. **主题：浅色 / 护眼 / 深色**：移除「跟随系统」，默认浅色；旧 `system` 迁移为 `light`。护眼（`eye`）是暖米黄纸底 + 淡绿墨色的完整 CSS 主题，设置页按钮为浅色 / 护眼（叶子图标）/ 深色，小字「浅色纸页、护眼暖纸或深色夜间」；`app.js` 不再跟随系统，`eye` 使用 `colorScheme light`；AppShell 在 `Initialize` 完成后补一次 `ApplyAppearance`，修复已保存护眼 / 深色在冷启动被默认浅色覆盖的问题。最终 Release-11 的 smoke 记录 `theme=eye`、`scheme=light`、按钮三项，并在启动后核对 `BrandMark` 背景为 `#FFFDF2`（`v140-release-11-smoke.log`、`v140-release-11-final-audit.log`）；release-09 的 coldstart-theme 仍作为较早同代码路径的 smoke 保留，release-06 的同项 E2E 结果仍有效。
10. **最终应用图标与启动页（用户最后确认的 v3 + 签名，浅暖白底）**：图标白色部分统一为浅暖白 `#FFFDF2`（RGB 255,253,242，白色略一点黄，不是旧米黄 `#F4E9CC`）；细线线稿翻开的书，右侧书脊；一张独立书页从右页沿书脊向左翻起，左侧自由边向下垂 / 内卷并带平滑曲线，页面比例已收短；太阳是一条连续卷线螺旋，整体累计顺时针旋转 115°（70°+45°）；右下角签名 `Reid Duan`。书本 / 书脊 / 掀页为深绿系 `#23453D`，右页短横线 `#75978C`，太阳为 `#D89A3F` 左右（以 SVG 实际值为准）。主界面其他 CSS 白色没有改，不是整个 UI 变暖白。签名由 Windows 字体 Segoe UI Semibold 转为矢量轮廓 path（`build-logs/signature-path-utf8.txt`），因为 MAUI / SkiaSharp 对 SVG `<text>` 会报 MAUI 异常（`System.MissingMethodException`：当前 SkiaSharp 中找不到 `SKTextBlobBuilder.AddPositionedRun` 所需的签名）；最终图标 SVG 中没有 `<text>`。`Resources/AppIcon/appicon.svg` 背景 `#FFFDF2`，`appiconfg.svg` 为图形 + 签名；`Resources/Splash/splash.svg` 同步为同款图形 + 签名；`Components/Shared/BrandMark.razor` 为同款图形但不带签名（用于小尺寸）；`MauiIcon Color` 与 `MauiSplashScreen Color` 均为 `#FFFDF2`，`MauiIcon` 设 `ForegroundScale="0.64"`，`MauiSplashScreen` 仍 `BaseSize="160,160"`；`previews/icon-preview-v3.png` 及 `-rounded` / `-circle` / `-square` 已同步新底色。Android 启动器最终采用自定义无 monochrome 自适应图标 + 全幅 PNG 回退：`AndroidManifest.xml` 的 `android:icon` 与 `android:roundIcon` 仍指向 `@mipmap/appicon_plain`；`app/ZhiYu/Platforms/Android/Resources/mipmap-anydpi-v26/appicon_plain.xml` 只含 background + foreground，没有 `<monochrome>`；`app/ZhiYu/Platforms/Android/Resources/mipmap-xxxhdpi/appicon_plain.png` 是 432 px 全幅浅暖白回退图（含签名，来自 `previews/icon-preview-v3-square.png`，不再是透明圆角方图）。最终 APK 的 application icon 为 `res/mipmap-anydpi-v26/appicon_plain.xml`，同时打包 `res/mipmap-xxxhdpi-v4/appicon_plain.png` 回退；APK 中仍有 MAUI 自动生成的 `appicon` / `appicon_round` 等资源，但未被 manifest 引用。旧式 PNG-only / 透明圆角方案只是中间迭代。`ForegroundScale=0.64` 使书本、太阳和签名落入圆形自适应安全区，不再裁切；模拟器清空启动器数据后实测应用抽屉显示整块浅暖白圆形底、无主题色 / 蓝环，书 / 太阳 / 签名完整。最终 Release-11 已安装（1.4.0 / 6），应用抽屉图标见截图 17 / 18，最终护眼主题主页见截图 19；截图 15 / 16 是旧图标中间态与旧 Release-07 主页，均为历史，不是当前最终图标 / 主页。

**Release v1.4.0 实测**：长 PDF 2,480 页中 2,479 个非空页，每页 3 条共 **7,437 条**，导入约 42.8 秒（未触发 20,000 条上限；导入与长 PDF 在早期 v1.4.0 构建上验证）。最终 Release-11 的 Debug 构建强制 Rebuild，**0 警告 / 0 错误**（`build-v140-debug-20.log`）；Release 在删除旧 obj 后全新 publish 成功，退出 0，日志无警告/错误条目（`build-v140-release-11.log`）。最终 APK 已安装为 1.4.0 / 6，最终 smoke 复验了护眼主题（`theme=eye`、`scheme=light`、`bg=rgb(237, 234, 217)`）、主页结构 / 页脚与空态对话，启动后核对 `BrandMark` 背景为 `#FFFDF2`；最终 Release 当前验证快照为 3 个知识库 / 15 条 / 0 个对话 / 0 个模型。此前 release-06 的主题 / 平铺（16 张卡、0 分组）/ 普通文本预设 E2E、release-04 的四块 UI 删除与页脚贴底、release-03 的 DeepSeek / Mock 核心回归结果仍有效；最终 Release 未重跑这些 16 对话平铺 E2E、DeepSeek / Mock / 预设 API 测试与长书导入。DeepSeek 与 Mock 核心回归在 release-03 同版本构建上完成（后续只改主题 / 预设文本 / 平铺 / AppShell 外观 / 图标品牌资源，未改 DeepSeek 解析与请求选项；AiCoreProbe **36 / 36** 覆盖三协议普通文本预设）：真实 DeepSeek（OpenAI 兼容，经本机 bridge）首轮 **18.182 秒、0 错误、24 条联网来源**，同一对话第二轮 **30.984 秒、0 错误、19 条去重后的联网来源**（助手消息 1→2）；DeepSeek Mock UI E2E **2.087 秒、0 错误**，普通 Mock 1.667 秒。详见 [v1.4.0 测试与验收报告](docs/TEST-REPORT.md)、[长文测试报告](docs/LONG-BOOK-TEST.md) 与 [发布说明](docs/RELEASE-NOTES.md)。

## 历史更新：v1.3.1 长书修复与真实书测试

v1.3.1 是针对真实书籍验收发现的问题发布的修复版，`schemaVersion` 仍为 3、`versionCode` 为 5：

1. **长书全量导入**：文档解析、导入层与 JSON 备份的知识库单库上限统一从 400 条提高到 **6,000 条**；TXT / EPUB / MOBI / PDF 在限制内完整导入，不再在 400 条处截断。AppStore 文档导入上限从 500 条提高到 6,000 条。
2. **JSON 导入配套放宽**：单个 JSON 文件或粘贴文本上限从 3 MB 提高到 **64 MB**，每个知识库从 300 条提高到 **6,000 条**；单条正文仍为 20,000 字，文档单文件仍为 40 MB，解析阶段单条仍约 12,000 字截断。
3. **MOBI 书名修复**：不再把 32 位哈希 / GUID 当作书名；此类书名回退到上传文件名，真实测试文件显示为《毛泽东选集·MOBI》。
4. **老师会话补足上下文**：书单老师检索时，每个命中块连同同条目的前后各一块（共最多约 3 块）送给模型，引用摘录仍取命中块本身；老师资料预算从 6,000 字提高到 **12,000 字**。通用对话保持 topK 5 / 4,200 字，不扩展邻块。此改动解决了真实模型只看到 560 字命中块、误以为《沁园春·雪》没有词句的问题。
5. **多书检索按书轮转配额**：多书公平检索的补位阶段改为按书轮流取命中，不再让一本书凭全局归一化分数拿走大部分名额。两本书 `topK=6` 且候选充足时各取 **3 条**；真实两论老师最终引用为《实践论、矛盾论》**3 条** +《毛泽东早期文稿》**3 条**，并取到《实践论、矛盾论》第 **3、18、32** 页。`TeacherCoreProbe` 新增 A12，最终 **23 / 23**。
6. **测试工具修复**：`tools/android-picker.js` 兼容英文系统 Downloads、推送后 `touch` 与媒体扫描、旧排序缓存；`tools/restart-and-wait.js` 等待 `.bottom-nav` 就绪后再断言。仅影响测试工具，不改 App 行为。

**真实书实测（Release v1.3.1）**：从外部仓库本机下载 7 个代表文件，覆盖 TXT / EPUB / MOBI / PDF 四种《毛泽东选集》与《实践论、矛盾论》《毛泽东早期文稿》《毛泽东诗词》。7 个文件共导入 **4,459 条**（加 3 个示例知识库 15 条，最终 10 个知识库 / **4,474 条**），全部 Toast 无「已仅导入 / 截断」提示；四本长书在 v1.3.0 对照中均于 400 条处截断。六位书单老师用本地 Mock 提问全部 0 错误、引用 5–6 条；真实 DeepSeek 经本机 bridge 回答两问，均 0 错误：诗词老师 7.7 秒、3 条来源并逐句引用《沁园春·雪》；两论老师 15.8 秒、6 条来源（两书各 3）、引用第 3、18、32 页。详见 [真实书籍长文测试报告（历史章节）](docs/LONG-BOOK-TEST.md)、[测试与验收报告（历史章节）](docs/TEST-REPORT.md) 与 [发布说明（归档）](docs/RELEASE-NOTES.md)。

> **测试书不随包分发**：上述书籍来自外部仓库 `https://github.com/M0rtzz/Selected-Works-of-MaoTseTung`，仅下载到本机 `.test-books/` 用于验收。该仓库未见 LICENSE，本项目未获得再分发授权；书文件不在 APK、源码包或交付包中，文档只记录来源、下载文件清单与本机测试结果。

## 功能清单

### 1. 书单老师（v1.3 新增）

- **对话首页「我的老师」**：显示老师卡片（图标、姓名、简介或书单本数、最多 2 个书名 chip 与「等 N 本」）、开始新对话、编辑；没有老师时该 section 只有「我的老师」标题与「新建老师」按钮（v1.4.0 最终 Release 已移除空态引导卡）。0 个 AI 模型时仍可管理老师。
- **老师编辑 BottomSheet**：名称（必填，最多 24 字）、简介（最多 80 字）、教学方式（UI 中最多 1,200 字）、书单多选（1–8 本，可全选/清空）、图标（默认 🎓）与轮换颜色；提供中文校验，编辑模式删除老师需要二次确认。
- **删除老师**：老师从所有引用处消失；其旧对话保留为普通对话，不删除消息与书单快照，之后可像通用对话一样改选 AI 与知识库。
- **新建对话三步**：1 选择老师（含「通用对话」）→ 2 选择 AI → 3 老师会话只读展示书单，通用对话可多选知识库。从老师卡片进入会预选该老师；从对话页右上角的「＋（新建对话）」进入会优先继承上次选择的老师，选「通用对话」后不再沿用老师。v1.4.0 最终 Release 已删除顶部引导卡与「发起对话」按钮。
- **对话级书单快照**：老师会话创建时把老师当前书单冻结到 `Conversation.KnowledgeBaseIds`。修改老师书单只影响以后新建的对话；已有对话切换 AI 不改变书单快照；老师书单删除或修改不会回写旧对话。
- **激活老师会话**：显示当前老师 chip、当前 AI chip 和快照书单 ref-chip；快照与老师当前书单不一致时提示「本对话使用创建时的书单；老师的新书单在新对话生效」。欢迎态显示「「老师名」老师准备好了」。消息、来源、图片、停止、重试等能力保持；assistant 气泡仍显示实际模型与 Provider，不伪装成老师。
- **老师提示词分层**：基础规则（依据原文、诚实说明不足、引用、防提示注入）在前；老师身份、固定书单与默认教学节奏追加在后；老师自定义「教学方式」只影响讲解风格，系统提示明确其不能覆盖引用与诚实规则，也不能声称记得其他对话。每轮只带当前 `Conversation` 的历史；不新增跨对话 learner 长期记忆。
- **老师检索上下文（v1.3.1）**：多书按书轮转配额，两本书 `topK=6` 时各取 3 条；每个命中块会连同同条目的前后相邻块（共最多约 3 块）供模型理解上下文，引用摘录仍取命中块本身；老师资料预算上限为 12,000 字。通用对话不扩展邻块，保持 topK 5 / 约 4,200 字。
- **老师设定是提示词约束**：它引导模型以某位老师的风格讲解，不是硬安全边界，也不代表模型真的拥有教师人格、记忆或专业资质；关键结论请以来源原文为准。

### 2. 自建 AI 模型与三协议

- 新增 OMATE 风格的「添加 AI 模型」弹窗：字段依次为 **名称 → 协议 → API Key → URL → 模型 ID**，**右上角保存**。
- 支持 **OpenAI 兼容 / Claude / Gemini** 三种协议；按服务商要求选择正确协议。
- 新模型必须填写 API Key（密码框，可显示/隐藏）；编辑时留空表示保留已存 Key，也可显式移除或替换。
- 支持「获取模型」：从服务端列出模型供选择（最多 200 个），也可手动输入模型 ID；支持「API 测试」。
- 成功与错误均以内联提示显示；获取模型、测试连接和保存都不把 API Key 写入状态 JSON、导出文件或日志。
- **服务商与开放 API 预设（v1.4.0）**：新增「服务商」（自动识别 / DeepSeek / 通用）。识别为 DeepSeek 且使用 OpenAI 兼容协议时，对话页显示「深度思考」「智能搜索」；第三方兼容服务可显式选「通用」关闭这些专属开关。新增「开放 API 预设」（JSON 对象或普通文本）：JSON 对象合并进每次对话请求体，普通文本作为额外系统指令注入 system 消息（OpenAI/Claude/Gemini）；都不是可执行代码。空 / 纯空白无效，上限 8,000 字符；以 `{` 开头的坏 JSON、JSON 重复字段会被拒绝；JSON 模式顶层 `api_key` / `apiKey` / `key` / `authorization` / `headers` 禁止，基础字段 `model` / `messages` / `stream` 等不可覆盖。普通文本不执行代码、不解析 URL、不写请求体、不读取密钥；文本里出现 API Key 字样不拦截。预设是本机应用数据，不是密钥，请勿写入真实敏感信息。

### 3. 回答与参考来源

- AI 回答下方的参考来源默认折叠为原生 `<details>`，摘要显示「参考来源 · N / 点击展开」。
- 点击摘要才展开来源卡片；展开后点击来源可回到对应知识库条目的阅读层，返回后仍在原对话。
- 来源由本地检索产生：通用对话最多 1–5 条，老师会话最多 8 条（具体条数由书单本数与检索结果决定）；回答内容由你所选服务商的模型生成，重要结论请以来源原文为准。
- **深度思考与联网来源（v1.4.0）**：DeepSeek（OpenAI 兼容）开启「深度思考」后，回答上方显示可折叠的「深度思考过程」；开启「智能搜索」后，另行显示独立的「联网来源 · N」。联网来源是 DeepSeek 服务端搜索返回的公网内容，**不是本地书**，与本地检索产生的「参考来源」分开显示；本地书仍由知屿本地检索。开启后会带来额外耗时与 Token 费用。

### 4. 图片对话

- 使用真实 Android 图片选择器；图片在本地压缩为 JPEG 待发送缩略图，最多 3 张，单张不超过 12 MB。
- 待发送图片可预览、移除；可以**只发图片不发文字**。仅图片消息不检索知识库。
- 图片单独落盘到应用私有 `chat-images` 目录，状态 JSON 只保存图片元数据；历史中最多最近 2 条带图消息、合计 4 张图片进入上下文。
- 需要所选模型支持图片理解；图片会随请求发送给该服务商。

### 5. 文档导入与 EPUB

- 电子书格式标注已**更正为 EPUB**（此前误标）；支持导入 `.txt`、`.text`、`.md`、`.pdf`、`.epub`、`.mobi`、`.azw`、`.azw3`。
- 文件选择器的 `accept` 为 `*/*`，选择后由扩展名校验；不是受支持扩展名会明确拒绝。
- 支持 EPUB、MOBI、AZW、AZW3 与 TXT/Markdown/PDF；按章节、页面或段落拆成学习条目并建立新知识库。单文件上限 40 MB，单本最多 **20,000 条**，解析阶段单条约 12,000 字截断；达到上限时仍会明确提示。
- **导入粒度（v1.4.0）**：TXT / Markdown / EPUB / MOBI / AZW / AZW3 可选细（300–800 字/条，默认）、中（800–1600）、粗（2200–3000）、自定义（100–8000，最小≤最大）；有章节与无章节的正文都按粒度切块。PDF 忽略粒度选项，固定每页上/中/下三带（标题「第 N 页（上）/（中）/（下）」）；任一带为空或词序不一致时回退为整页正文按顺序分 3 段；每页至少 3 条（有效文字不足 3 字的极端页保留 1 条，空白页跳过）。旧库不会自动重切，需重新导入。
- 导入后长期保存的是**已解析正文文本**（`zhiyu-state.json` 中的 `KbEntry`），不是原始文件字节副本；原始电子书文件的上传/备份、OCR 与 DRM 解密均不在本版本范围内。
- 不支持 DRM/加密电子书，也不进行任何解密或绕过；扫描件或纯图片 PDF 没有文字层，暂不支持 OCR。

### 6. 知识库与学习

- 多知识库、学习条目、安全 Markdown 子集、标签、字数统计、搜索、只看未掌握、掌握进度与沉浸阅读。
- 3 个内置示例知识库，共 15 条学习笔记；学习台当前只保留统计卡、「最近对话」与贴底页脚（以及 header）。v1.4.0 最终 Release 已移除「今日一读」、顶部 hero 大横幅（含「问问 AI」）与「继续学习」整个 section；页脚「知屿 · 让学习有迹可循」固定在页面最底部、底部导航上方，内容少时也被推到最下面。
- 老师会话出现在最近对话时，学习台显示「🎓 老师名 · Provider · 书单 N 本 · X 条消息」；无老师会话保持原有文案。
- JSON 导入导出：单个知识库或全部知识库；导入只读取知识库字段，导出不包含 API Key、对话记录、老师或模型配置。

### 7. 本地数据与安全

- 知识库（含解析正文）、对话、老师与书单快照、模型配置与外观设置保存为应用私有目录中的 `zhiyu-state.json`；图片保存在同目录的 `chat-images`。状态文件不含 API Key。
- API Key 保存在 Android 系统安全存储（Keystore 支持的加密存储）；系统安全存储不可用时只在本次运行内有效，并会提示。
- 「服务商」与「开放 API 预设」保存在本机应用数据中，会随对话请求发送给你选择的模型服务商；它们不是密钥，API Key 仍只保存在系统安全存储。请勿在预设里填写 API Key、Header 等敏感内容。
- 不申请通讯录、位置、相册、短信权限；不集成广告或行为统计 SDK；应用关闭 Android 自动备份。
- 自定义接口允许 `http://` 以便连接本机或可信内网服务；公共网络请使用 `https://`，并只使用你信任的服务。

### 8. 全部对话平铺与主题（v1.4.0 最终 Release）

- **平铺列表**：最终 Release 使用单个 `.conversation-list` 平铺全部对话，顶部文案「共 N 个对话 · 按最近更新排序」，按 `UpdatedAt` 倒序；卡片的消息、来源、老师标签、引用数量与消息数保留。此前中间构建曾实现按冻结 `KnowledgeBaseIds` 快照的知识库名称分组，**最终 Release 已撤销**（删除 `conv-group` / `ConversationGroups`）；`09-chat-groups.png` 只是已撤销的历史截图。
- **主题**：可选浅色 / 护眼 / 深色（默认浅色；移除「跟随系统」，旧 `system` 迁移为 `light`）。护眼为暖米黄纸底 + 淡绿墨色的完整 CSS 主题；设置页主题按钮含叶子图标，小字「浅色纸页、护眼暖纸或深色夜间」。`app.js` 不再跟随系统，护眼使用 `colorScheme light`；AppShell 冷启动后补一次 `ApplyAppearance`，已保存的护眼 / 深色不会被默认浅色覆盖。最终 Release-11 以 `v140-release-11-smoke.log` 复验护眼（`theme=eye`、`scheme=light`、`bg=rgb(237, 234, 217)`）并在启动后核对 `BrandMark` 背景 `#FFFDF2`；`v140-release-09-coldstart-theme.log` 仅作为较早同代码路径的冷启动 smoke 保留；release-06 的同项 E2E 结果仍有效。

### 9. 最终应用图标与启动页（v1.4.0 最终 Release，用户确认的 v3 + 签名）

- **最终图标（v3 + 签名）**：图标白色部分统一为浅暖白 `#FFFDF2`（RGB 255,253,242，白色略一点黄，不是旧米黄 `#F4E9CC`）；细线线稿翻开的书，右侧书脊；一张独立书页从右页沿书脊向左翻起，左侧自由边向下垂 / 内卷并带平滑曲线，页面比例已收短；太阳是一条连续卷线螺旋，整体累计顺时针旋转 115°（70°+45°）；右下角签名 `Reid Duan`。书本 / 书脊 / 掀页为深绿系 `#23453D`，右页短横线 `#75978C`，太阳为 `#D89A3F` 左右（以 SVG 实际值为准）。主界面其他 CSS 白色未改。
- **签名与资源**：签名用 Windows 字体 Segoe UI Semibold 转为矢量轮廓 path（`build-logs/signature-path-utf8.txt`），原因是 MAUI / SkiaSharp 对 SVG `<text>` 会报 MAUI 异常（`System.MissingMethodException`：当前 SkiaSharp 中找不到 `SKTextBlobBuilder.AddPositionedRun` 所需的签名）；最终图标 SVG 中没有 `<text>`。`Resources/AppIcon/appicon.svg` 背景 `#FFFDF2`，`appiconfg.svg` 为图形 + 签名；`Resources/Splash/splash.svg` 同步为同款图形 + 签名；`Components/Shared/BrandMark.razor` 为同款图形但不带签名（小尺寸）；上述图标资源中原纯白填充均已改为浅暖白 `#FFFDF2`，主界面其他 CSS 白色未改；`MauiIcon Color` 与 `MauiSplashScreen Color` 均为 `#FFFDF2`，`MauiIcon` 设 `ForegroundScale="0.64"`，`MauiSplashScreen` 仍 `BaseSize="160,160"`；`previews/icon-preview-v3.png` 及 `-rounded` / `-circle` / `-square` 已同步新底色。
- **Android 启动器**：最终采用自定义无 monochrome 自适应图标 + 全幅 PNG 回退。`AndroidManifest.xml` 的 `android:icon` 与 `android:roundIcon` 仍指向 `@mipmap/appicon_plain`；`app/ZhiYu/Platforms/Android/Resources/mipmap-anydpi-v26/appicon_plain.xml` 只含 background + foreground，没有 `<monochrome>`；`app/ZhiYu/Platforms/Android/Resources/mipmap-xxxhdpi/appicon_plain.png` 是 432 px 全幅浅暖白回退图（含签名，来自 `previews/icon-preview-v3-square.png`，不再是透明圆角方图）。最终 APK 的 application icon 为 `res/mipmap-anydpi-v26/appicon_plain.xml`，同时打包 `res/mipmap-xxxhdpi-v4/appicon_plain.png` 回退；APK 中仍有 MAUI 自动生成的 `appicon` / `appicon_round` 等资源，但未被 manifest 引用。旧式 PNG-only / 透明圆角方案只是中间迭代。以上由 [最终审计日志](build-logs/v140-release-11-final-audit.log) 核对（`CUSTOM_ADAPTIVE_XML_HAS_MONOCHROME=False`、`FOREGROUND_SCALE=0.64`、`ICON_BACKGROUND_COLOR=#FFFDF2`、`BACKGROUND_CORNER=(255,253,242,255)`、`FALLBACK_CORNER=(255,253,242,255)`、`SVG_TEXT_ELEMENTS=0`、`SIGNATURE_VECTOR_PATH_PRESENT=True`、`BRANDMARK_BACKGROUND=#FFFDF2`）。
- **验证**：最终 Release-11 已安装（1.4.0 / 6）。`ForegroundScale=0.64` 使书本、太阳和签名落入圆形自适应图标安全区，不再裁切；模拟器清空启动器数据后实测应用抽屉显示整块浅暖白圆形底、无主题色 / 蓝环，书 / 太阳 / 签名完整。应用抽屉图标见 [截图 17](deliverables/screenshots/zhiyu-v140-17-icon-final.png) 与 780×780 近景 [截图 18](deliverables/screenshots/zhiyu-v140-18-icon-final-closeup.png)（浅暖白 `#FFFDF2` 圆底、线稿翻书、卷线太阳、右下角 Reid Duan 签名）；最终 Release 护眼主题主页见 [截图 19](deliverables/screenshots/zhiyu-v140-19-home-final.png)（页头 / 页脚为不带签名的最终品牌图形，BrandMark 背景 `#FFFDF2`；3 个知识库 / 15 条 / 0 已完成，最近对话为空态）。[截图 15](deliverables/screenshots/zhiyu-v140-15-icon-new.png) 是旧图标中间态（米黄底、实心暖橙圆太阳），[截图 16](deliverables/screenshots/zhiyu-v140-16-home-new-icon.png) 是旧 Release-07 主页，均为历史，不是当前最终图标 / 主页。
- **构建口径**：最终 Release-11 在 release-06 之后继续修复图标（浅暖白底 + 无 monochrome 自适应图标 + 缩放）与 Android 启动器资源，并重跑主题、主页结构等最终 smoke；release-06 的主题 / 平铺 / 预设与 release-03 的 DeepSeek / Mock 结果仍有效，但最终 Release 未重跑全部 E2E。

## 界面预览

### v1.4.0 真实 DeepSeek、API 预设、导入粒度与最终 UI 清理

> v1.4.0 共 **19 张编号截图**（01–19），均不含 API Key；[deliverables/screenshots](deliverables/screenshots) 目录共 51 个文件，含历史版本截图，另有一张历史命名的 `zhiyu-v140-showcase-home.png`，不计入这 19 张编号。「DeepSeek 真实测试」是经本机 bridge 连接的真实 DeepSeek（App 内只保存 `bridge-dummy-key` 占位值，真实 Key 只由 bridge 进程读取本机密钥文件）；「DeepSeek Mock 测试」「普通 Mock 测试」是本地模拟模型。测试书与长 PDF 只用于本机验收，不随包分发。**当前最终 Release-11 截图：17（最终 Release 应用抽屉图标：整块浅暖白 `#FFFDF2` 圆形底、无蓝环 / 主题色外环，书、卷线太阳与极小 `Reid Duan` 签名可见）、18（图标 780×780 近景，浅暖白圆底，图形与签名完整在安全区）、19（最终 Release 护眼主题主页：页头 / 页脚 BrandMark 背景 `#FFFDF2`、3 个知识库 / 15 条 / 0 已完成、最近对话空态）**。**11–14 是 release-06 E2E 快照，仍然有效，但不是最终 Release-11 安装验收的设备当前状态**：11 主页页脚贴底、12 护眼主题 + 三项按钮、13 平铺全部对话（16 个对话）、14 普通文本预设。15 是旧图标中间态（米黄 `#F4E9CC` 底、实心暖橙圆太阳），16 是旧 Release-07 主页，均为历史，不是当前最终图标 / 主页。01/02 为早期聊天界面（消息区未改）；03/06 为旧弹窗与旧预设提示（当前主题 / 预设见 12/14）；07 为上一轮「我的」页清理（清理结果仍有效）；04/05 为导入页面；08/10 为更早的主页中间态；**09 为已撤销的按书籍分组界面（历史，非当前功能）**。`launcher-current.png` 是旧图标对照。

| 真实 DeepSeek 回答、两个已开启的按钮与思考折叠（UI 清理前构建） | 展开首轮 13 条联网来源（UI 清理前构建） |
| --- | --- |
| ![真实 DeepSeek 回答](deliverables/screenshots/zhiyu-v140-01-real-answer.png) | ![联网来源](deliverables/screenshots/zhiyu-v140-02-web-sources.png) |

| 上一轮模型弹窗与旧预设提示（历史；当前见 12/14） | 上一轮精简后的模型弹窗（旧预设提示；当前见 14） |
| --- | --- |
| ![上一轮预设弹窗](deliverables/screenshots/zhiyu-v140-03-api-preset.png) | ![上一轮精简弹窗](deliverables/screenshots/zhiyu-v140-06-api-cleanup.png) |

| 上一轮「我的」页（清理结果仍有效） | 已撤销的按书籍分组界面（历史，非当前） |
| --- | --- |
| ![我的页面](deliverables/screenshots/zhiyu-v140-07-my-clean.png) | ![已撤销的按书分组](deliverables/screenshots/zhiyu-v140-09-chat-groups.png) |

| 导入粒度：细 / 中 / 粗 / 自定义 | PDF 每页上/中/下三带（7,437 条） |
| --- | --- |
| ![导入粒度](deliverables/screenshots/zhiyu-v140-04-import-granularity.png) | ![PDF 三带](deliverables/screenshots/zhiyu-v140-05-pdf-three-bands.png) |

| 主页：更早中间状态（仍有 hero 与继续学习） | 主页：仅统计 + 最近对话（页脚尚未贴底） |
| --- | --- |
| ![主页更早中间态](deliverables/screenshots/zhiyu-v140-08-home-clean.png) | ![主页页脚未贴底](deliverables/screenshots/zhiyu-v140-10-home-minimal.png) |

| release-06 E2E 主页：统计 + 最近对话 + 页脚贴底 | release-06 E2E 护眼主题 + 浅色 / 护眼 / 深色三项按钮 |
| --- | --- |
| ![主页页脚贴底](deliverables/screenshots/zhiyu-v140-11-home-footer-bottom.png) | ![护眼主题](deliverables/screenshots/zhiyu-v140-12-eye-theme.png) |

| release-06 E2E 平铺全部对话（共 16 个 · 按最近更新排序） | release-06 E2E 普通文本预设（作为额外系统指令） |
| --- | --- |
| ![平铺对话列表](deliverables/screenshots/zhiyu-v140-13-flat-chat-list.png) | ![普通文本预设](deliverables/screenshots/zhiyu-v140-14-plain-preset.png) |

| 旧图标中间态（历史，非当前最终图标）：米黄底、实心暖橙圆太阳 |
| --- |
| ![旧图标中间态](deliverables/screenshots/zhiyu-v140-15-icon-new.png) |

| 旧 Release-07 主页（历史，非当前最终主页）：旧品牌图形与 9 个知识库 / 7,675 条 |
| --- |
| ![旧 Release-07 主页](deliverables/screenshots/zhiyu-v140-16-home-new-icon.png) |

| 最终 Release-11 应用抽屉图标（当前最终）：浅暖白 `#FFFDF2` 圆底、无蓝环 | 最终 Release-11 图标 780×780 近景：浅暖白圆底，图形与签名在安全区 |
| --- | --- |
| ![最终应用抽屉图标](deliverables/screenshots/zhiyu-v140-17-icon-final.png) | ![最终图标近景](deliverables/screenshots/zhiyu-v140-18-icon-final-closeup.png) |

| 最终 Release-11 护眼主题主页（当前最终）：BrandMark 背景 `#FFFDF2`、3 个知识库 / 15 条 / 0 已完成、最近对话空态 |
| --- |
| ![最终 Release 护眼主题主页](deliverables/screenshots/zhiyu-v140-19-home-final.png) |

### 历史截图：v1.3.1 真实书测试

> v1.3.1 截图中的「书籍测试 Mock」是**本地模拟模型**，用于验证导入、检索与引用流程；「DeepSeek 真实测试」是经本机 bridge 连接的真实 DeepSeek（App 内只保存 `bridge-dummy-key` 占位值，真实 Key 只由 bridge 进程读取本机密钥文件）。截图不包含 Key。测试书仅用于本机验收，不随包分发。

| 10 个知识库 / 4,474 条（长书完整导入） | 我的老师（六位真实书老师，可横向滑动）与 8 个对话 |
| --- | --- |
| ![长书导入结果](deliverables/screenshots/zhiyu-v131-01-books.png) | ![六位书单老师](deliverables/screenshots/zhiyu-v131-02-teachers.png) |

| 真实 DeepSeek 逐句引用《沁园春·雪》 | 展开真实回答的 3 条来源 |
| --- | --- |
| ![真实回答](deliverables/screenshots/zhiyu-v131-03-real-answer.png) | ![真实回答来源](deliverables/screenshots/zhiyu-v131-04-real-sources.png) |

PDF 老师《论持久战》的来源（第 368–798 页）：

![PDF 老师来源](deliverables/screenshots/zhiyu-v131-05-pdf-citations.png)

### 历史截图（v1.3.0 书单老师 / v1.2 模型与图片）

> 以下为 v1.3.0 发布时的界面截图。截图中的「V13 Mock」是**本地模拟模型**，用于展示界面与引用流程，**不是真实模型或真实 API 效果**；这些截图没有使用真实 API Key。知屿不附带任何模型或密钥。

| 我的老师（横向滑动） | 双书老师卡片 |
| --- | --- |
| ![我的老师](deliverables/screenshots/zhiyu-v13-01-teachers.png) | ![双书老师卡片](deliverables/screenshots/zhiyu-v13-02-teachers-two-books.png) |

| 双书老师编辑（书单与表单） | 编辑费曼老师（教学方式） |
| --- | --- |
| ![新建老师](deliverables/screenshots/zhiyu-v13-03-teacher-editor.png) | ![编辑费曼老师](deliverables/screenshots/zhiyu-v13-04-teacher-editor-filled.png) |

| 双书老师对话 | 展开 6 条来源（含两本书） |
| --- | --- |
| ![双书老师对话](deliverables/screenshots/zhiyu-v13-05-two-book-chat.png) | ![双书来源](deliverables/screenshots/zhiyu-v13-06-two-book-citations.png) |

| 新建对话：选择老师、只读书单 | 学习台最近对话显示老师 |
| --- | --- |
| ![新建对话设置](deliverables/screenshots/zhiyu-v13-07-new-chat-setup.png) | ![学习台最近对话](deliverables/screenshots/zhiyu-v13-09-home-recent.png) |

| 学习台 | 没有可用模型时的对话页 |
| --- | --- |
| ![学习台](deliverables/screenshots/zhiyu-v13-08-home.png) | ![没有模型时的对话页](deliverables/screenshots/zhiyu-v12-00-no-model.png) |

| 添加 AI 模型（上部） | 添加 AI 模型（获取模型与 API 测试） |
| --- | --- |
| ![添加模型弹窗](deliverables/screenshots/zhiyu-v12-01-model-dialog.png) | ![添加模型弹窗底部](deliverables/screenshots/zhiyu-v12-01b-model-dialog-bottom.png) |

| 我的：模型列表 | 回答下方来源默认折叠 |
| --- | --- |
| ![模型列表](deliverables/screenshots/zhiyu-v12-02-models.png) | ![来源默认折叠](deliverables/screenshots/zhiyu-v12-03-chat-collapsed.png) |

| 展开来源并点击回原文 | 图片提问 |
| --- | --- |
| ![展开来源](deliverables/screenshots/zhiyu-v12-04-chat-expanded.png) | ![图片提问](deliverables/screenshots/zhiyu-v12-06-chat-image.png) |

| 导入文档/电子书 | 知识库 |
| --- | --- |
| ![导入 EPUB](deliverables/screenshots/zhiyu-v12-07-import-epub.png) | ![知识库](deliverables/screenshots/zhiyu-02-knowledge.png) |

| 沉浸阅读 | 深色主题 |
| --- | --- |
| ![沉浸阅读](deliverables/screenshots/zhiyu-04-reader.png) | ![深色主题](deliverables/screenshots/zhiyu-12-home-dark.png) |

全部截图位于 [deliverables/screenshots](deliverables/screenshots)。

## 快速上手

1. 打开知屿，在「学习」查看统计与最近对话（顶部 hero、今日一读与继续学习已移除）；进入「对话」点右上角「＋（新建对话）」开始提问。
2. 添加自己的 AI 模型：`我的 → AI 模型 → 添加`，填写名称、协议、API Key、URL、模型 ID；按需选择「服务商」并填写「开放 API 预设」，点右上角「保存」。
3. 可选：模型 ID 下方同一行是「获取模型」与「API 测试」（测试在右侧）；点「获取模型」从服务端读取模型列表（最多 200 个）并选择，或点「API 测试」验证 URL、Key 与模型 ID。
4. **准备书单并创建老师**：在「知识库」导入文档/电子书（按内容选择导入粒度；PDF 固定每页上/中/下三带），或直接使用已有书；进入「对话」→「我的老师」→「新建老师」，选择 1 本或 2 本书、填写名称与教学方式（例如「先给结论，再用书里的例子解释」），保存。
5. **从老师卡开始对话**：点老师卡片的「开始新对话」，设置页第 1 步已预选该老师，第 2 步选择 AI，第 3 步只读确认老师当前书单，点「开始对话」。0 个 AI 模型时请先添加模型；老师书单为空时需先编辑老师补书。
6. **验证独立会话**：在同一对话里追问，会带上本对话的上下文；回到「我的老师」再点同一位老师的「开始新对话」，新对话消息为空，不继承上一个对话的历史。
7. 通用对话仍可选知识库：新建对话时选「通用对话」，再选择 AI，在「引用知识库」中勾选任意知识库（可多选、全选/清空，也可一个都不选）。
8. 提问后等待流式回答。回答下方的来源默认折叠；点「参考来源 · N / 点击展开」，再点来源卡片即可进入原文阅读层。
9. 若模型为 DeepSeek 且使用 OpenAI 兼容协议，对话页会显示「深度思考」「智能搜索」开关；开启后回答上方显示可折叠的「深度思考过程」，联网结果单独显示为「联网来源 · N」，与本地书的「参考来源」分开。
10. 点输入框左侧图片按钮插入图片：最多 3 张、单张不超过 12 MB，可预览、移除或仅发图片。
11. 在知识库页导入文档或 JSON；在「我的」中切换主题/字体、导出知识库、清空全部对话或重置全部数据。

更完整的操作步骤见 [用户指南](docs/USER-GUIDE.md)。

## 配置 AI 模型的文字教程

### 1. 打开添加弹窗

从「我的 → AI 模型」点右上角「添加」，或在没有模型时从对话空状态点「添加模型」。弹窗保留以下字段与顺序；**模型 ID 独占一行**，其下右对齐同一行是「获取模型 → API 测试」（API 测试在获取模型右侧）：

| 字段 | 怎么填 |
| --- | --- |
| 名称 | 任意便于识别的名称，最多 24 字，例如「我的日常问答」。这个名称只在本机使用，不会成为服务商配置。 |
| 协议 | 按服务商接口选择 OpenAI 兼容、Claude 或 Gemini；协议选错通常会导致 404 或鉴权失败。 |
| API Key | 新模型必填，密码框可切换显示/隐藏；编辑已有模型时留空表示不修改。 |
| URL | 服务根地址或带版本路径的基础地址，必须为 `http://` 或 `https://`；知屿按协议补全请求路径。 |
| 模型 ID | 必须与服务商文档中的模型 ID 完全一致，区分大小写；可手动输入，也可用「获取模型」选择。 |
| 服务商（v1.4.0） | 自动识别 / DeepSeek / 通用。识别为 DeepSeek 且使用 OpenAI 兼容协议时，对话页显示「深度思考」「智能搜索」；第三方兼容服务可显式选「通用」关闭。 |
| 开放 API 预设（v1.4.0，可选） | 两种模式：**JSON 对象**（trim 后以 `{` 开头且能解析），例如 `{"reasoning_effort":"high"}`，合并进每次对话请求体；**普通文本**（其他文本，包括自然语言/多行/数组文本），作为额外系统指令注入 system 消息（OpenAI messages system、Claude system、Gemini system_instruction），位于对话前。空/纯空白无效，上限 8,000 字符；以 `{` 开头但坏 JSON 被拒绝并提示普通文本不要以 `{` 开头。JSON 模式顶层 `api_key` / `apiKey` / `key` / `authorization` / `headers` 禁止，重复字段被拒，基础字段不可覆盖。普通文本不执行代码、不解析 URL、不写请求体、不读取密钥，文本里出现 API Key 字样不拦截。 |

> 最终 Release 的预设提示为「可填 JSON 对象（合并进请求体）或普通文本（作为额外系统指令）；勿写 API Key/Header。」，placeholder 同时给出 JSON 与普通文本示例；URL、模型 ID、服务商的冗长说明与底部「API Key 仅保存在本机安全存储」页脚已移除。旧 `06` 截图中的旧提示仅作历史；所有字段、id、预设校验、API 测试结果与删除模型按钮保留。

### 2. URL 填写规则

- **OpenAI 兼容**：填服务根地址，可带或不带 `/v1`。知屿会补全 `/chat/completions` 与 `/models`；路径以 `/v1`、`/v2`、`/v3`、`/v4` 结尾时只追加接口名，其他路径按 `/v1` 处理。示例：`https://api.openai.com/v1`。
- **Claude**：默认 `https://api.anthropic.com`；知屿会补全 `/v1/messages` 与 `/v1/models`，地址已含 `/v1` 时不会重复。示例：`https://api.anthropic.com`。
- **Gemini**：默认 `https://generativelanguage.googleapis.com/v1beta`；也可只填 `https://generativelanguage.googleapis.com`，知屿会自动补全 `/v1beta`。示例：`https://generativelanguage.googleapis.com/v1beta`。

> 以上是协议地址示例，不是知屿内置的模型或服务。知屿不附带模型、额度或密钥。本机/可信内网可使用 `http://`；公共网络请使用 `https://`，并自行确认服务商的数据与计费规则。

### 3. 获取模型与测试

- 「获取模型」与「API 测试」位于模型 ID 下方同一行，测试按钮在右侧：点「获取模型」会使用当前填写的 Key（编辑时若留空则使用已保存的 Key）请求服务端模型列表，最多展示 200 个；若服务不提供模型列表，可手动输入模型 ID。
- 点同一行的「API 测试」会向当前协议的服务发送一条很短的测试消息，可能产生极少量调用费用；成功显示耗时与模型回复，失败以内联错误显示。
- 三协议的「API 测试」也会注入普通文本预设；JSON 对象预设同样合并进测试请求（AI 核心探针 B9/B10 覆盖）。
- 获取模型与 API 测试都不会替你保存配置；确认无误后点**右上角「保存」**。仍有字段为空或新模型没有 Key 时，保存按钮不可用。

### 4. 编辑、移除 Key 与删除模型

- 编辑已有模型时，API Key 输入框为空且不显示原 Key；下方仍有「移除已保存的密钥」操作，已保存的 Key 不会回显。
- **留空保存**：保留旧 Key；**输入新 Key 保存**：替换旧 Key；**点「移除已保存的密钥」再保存**：移除 Key，列表显示「待配置 Key」。
- 删除模型：进入编辑弹窗，点底部「删除模型」并二次确认；接口配置与已保存的 Key 一并删除，引用它的对话需要重新选择 AI。老师与老师书单不受影响。
- 每个模型的 Key 独立保存；Key 不会出现在状态 JSON、导出文件、回答、日志或诊断信息中。

### 5. 服务商、开放 API 预设与 DeepSeek 开关（v1.4.0）

- **服务商**：可选「自动识别」「DeepSeek」「通用」。自动识别会根据官方域名（`deepseek.com`）、`deepseek` 模型名或名称判断；识别为 DeepSeek 且使用 OpenAI 兼容协议时，对话页才显示「深度思考」「智能搜索」；选「通用」可显式关闭这些专属开关。
- **开放 API 预设（两种模式）**：**JSON 对象**（trim 后以 `{` 开头且能解析）会**合并进每次对话请求体**；**普通文本**（其他文本，包括自然语言、多行、数组文本等）作为**额外系统指令**注入 system 消息（OpenAI `messages` 的 system、Claude `system`、Gemini `system_instruction`），位于对话前。Chat API 无状态，不存在独立的「先配置会话」请求；预设不是可执行代码。
- **校验与边界**：空 / 纯空白无效；上限 8,000 字符。JSON 对象模式下，重复字段、非对象、以 `{` 开头的坏 JSON 被拒绝（错误提示普通文本不要以 `{` 开头）；顶层 `api_key` / `apiKey` / `key` / `authorization` / `headers` 被禁止（忽略大小写）。普通文本不执行代码、不解析 URL、不写请求体、不读取密钥；文本里出现 API Key 字样不拦截（但仍请勿把真实密钥写进预设）。
- **合并顺序（JSON 模式）**：预设先合并进请求体，基础字段 `model` / `messages` / `stream` 优先且不可被覆盖（Claude 还有 `max_tokens`，Gemini 有 `contents` / `system_instruction`）；DeepSeek 的 `thinking` / `tools` 再由对话页开关权威覆盖。OpenAI / Claude / Gemini 三种协议都支持顶层预设合并（Gemini 的 `generationConfig` 递归合并）。
- **普通文本注入**：三协议都合并进第一条 system 消息并保留原系统提示；没有 system 时在开头新建；不进入请求体顶层、不修改调用方消息。对 DeepSeek 对话开关与普通文本预设组合，system 注入生效，thinking / tools 仍由开关决定。API 测试三协议也会注入（AiCoreProbe B7–B12、A18–A24 覆盖）。
- **DeepSeek 开关**：开启深度思考时发送 `thinking:{"type":"enabled"}`，关闭时显式发送 `{"type":"disabled"}`；开启智能搜索时发送 `tools:[{"type":"deepseek_web_search"}]`，关闭时移除预设里的该工具。两个开关是对话级并持久化；服务端工具由 DeepSeek 执行，客户端不执行搜索，模型自行判断是否搜索。深度思考 + 搜索即「深度思考搜索」。
- **嵌套参数示例**：Gemini 可写 `{"generationConfig":{"temperature":0.2}}`，会与基础 `generationConfig` 递归合并；其他顶层参数按原 JSON 类型（数字/布尔/null/数组/对象）保留。
- **边界**：预设保存在本机应用数据，JSON 对象会随请求体发送、普通文本会作为系统指令发送给该服务商；它不是密钥。普通文本仍只是提示词层面的约束，模型可能忽略；不执行代码、不解析 URL、不读取密钥，也不保证服务商一定遵循，请自行核对服务商文档与费用。

### 6. 常见失败检查

- **401**：Key 错误、过期或多了空格；检查协议是否选对，并重新填写 Key。
- **404**：URL 路径或模型 ID 不对；核对协议与 URL 规则，尝试「获取模型」，或按服务商文档手动填写模型 ID。
- **API 测试成功但对话失败**：测试是非流式的短请求；对话使用流式与上下文，可能还带图片。检查模型是否支持流式、上下文长度与图片输入，以及额度是否足够。
- **获取模型为空**：服务可能不提供模型列表接口，或账号无权限；可改为手动输入模型 ID。

## 检索增强与来源

- 本地知识库检索全部在本地完成：按知识库、条目与段落切块，使用中文分词、英文/数字词、标题与标签加权和稳定排序；**不引入本地 embedding、本地 LLM 或 OCR**，也不会上传整本书。DeepSeek「智能搜索」是服务端公网检索，与本地检索分开，详见本节末尾的联网来源说明。
- **通用对话**保持 v1.2 行为：从所选知识库检索，topK 为 5，资料预算约 4,200 字符；可随时增减所选知识库。
- **老师会话**使用 `RetrieveScoped` 多书公平检索：
  - 只检索对话创建时冻结的书单快照，作用域严格限定为快照中现存的书，不检索书单外的知识库，也不会在快照为空时回退到老师当前书单或全部知识库。
  - 每个所选知识库独立切块与打分；先为最多 `topK` 本书各取最佳命中，再进入**按书轮转配额**的补位阶段：每轮每本书各取一条，书内按归一化得分、原始分与扫描顺序排序；某本书候选不足或预算耗尽时由其他书继续补位。两本书 `topK=6`、候选充足时各取 **3 条**，不再出现一本 5 条、另一本 1 条。
  - 总结、对比、梳理等泛化问题，对关键词零命中但仍有内容的其他书也保留代表性片段；无匹配的具体问题不会为了凑数硬塞书。
  - 老师会话 topK = `clamp(2 × 书数, 6, 8)`，资料预算上限 **12,000 字符**；预算不足时停止加入，不截断半个片段。
  - 每个命中块会连同同条目的前后相邻块（共最多约 3 块）一起送给模型，用于理解跨块的诗句、论证或上下文；**引用摘录仍取命中块本身**，不会把相邻块当作引用来源。此扩展只用于老师会话。
  - 追问最多按「上一问 + 当前问 → 当前问 → 上一问」的顺序尝试，只使用当前对话内的上一轮用户问题。
- 每次回答最多展示：通用对话 1–5 条来源，老师会话 1–8 条（受书单本数、检索结果与预算影响）。来源默认折叠，展开后点击卡片可回到原文阅读层；返回时保留对话上下文。
- **DeepSeek 深度思考与联网来源（v1.4.0）**：仅当模型被识别为 DeepSeek 且协议为 OpenAI 兼容时，对话页显示「深度思考」「智能搜索」。开启后，回答上方显示可折叠「深度思考过程」；开启智能搜索时，联网结果单独显示为「联网来源 · N」，与本地书检索的「参考来源」分开。联网来源是 DeepSeek 服务端搜索返回的公网内容，**不是本地书**；本地书仍由知屿本地检索。开启会带来额外耗时与 Token 费用；不自动更换模型，联网工具要求 `deepseek-flash`，不支持模型由 API 400 提示。未实现 `deepseek_read_url` 的 signature 多轮回传，若在预设中自行开启 `read_url`，不保证多轮网页上下文。
- 通用对话保持 v1.2 的 topK 5 / 约 4,200 字符预算，不扩展邻块；仅图片消息不检索知识库。
- 通用对话未选择知识库时，模型按通用问答回答，不附来源；选择了知识库但没有命中时，提示模型说明资料不足，再视情况给出通用解释。老师会话书单为空或没有命中时不编造来源。
- 仅图片消息不检索知识库。回答中的 `[1]`、`[2]` 等标注与来源卡片由模型配合本地检索生成，**AI 可能引用不当或生成错误内容**，请回到原文核对。

## 图片对话

- 从输入框左侧图片按钮进入真实 Android 图片选择器；支持 JPG、PNG、WebP、GIF，单张不超过 12 MB，每条消息最多 3 张。
- 图片在本地压缩为 JPEG 待发送缩略图（最长边 1400 px、质量 0.84，透明背景填白）；待发送缩略图可点击预览、可移除。
- 可以只发图片，也可以图文一起发；仅图片消息不检索知识库。
- 图片随请求发送给你选择的模型；请使用支持图片理解的模型。模型不支持图片时会返回错误，可在错误提示后换模型或移除图片。
- 图片文件保存在应用私有 `chat-images` 目录，状态 JSON 仅保存文件名、尺寸、类型等元数据；历史中最多最近 2 条带图消息、合计 4 张图片进入上下文。清空/删除对话、清空全部对话或重置全部数据时，对应图片文件会被删除。
- 图片能力对通用对话与老师会话一致；在老师会话中发送图文消息时，仍会按当前对话书单快照检索（仅图片消息除外）。

## 导入格式与限制

### 文档 / 电子书

- 入口：知识库页「导入」或「我的 → 导入知识库」，选择「文档 / 电子书」页签。
- 支持 `.txt`、`.text`、`.md`、`.pdf`、`.epub`、`.mobi`、`.azw`、`.azw3`；文件选择器的 `accept` 为 `*/*`，选择后按扩展名校验。
- 单文件上限约 40 MB；单次最多导入 **20,000 条**学习条目；解析阶段单条正文最多约 12,000 字，超出会截断。内容过多时在导入结果中提示已截断。**达到任一上限仍会截断，不保证所有书都能完整导入。**
- **导入粒度（v1.4.0）**：TXT / Markdown / EPUB / MOBI / AZW / AZW3 可选细（300–800 字/条，默认）、中（800–1600）、粗（2200–3000）、自定义（100–8000，最小≤最大）；有章节与无章节的正文都按粒度切块。PDF 忽略粒度选项，固定每页上/中/下三带。
- TXT/Markdown 自动识别 UTF-8、UTF-16、GBK/GB18030，识别章节后按所选粒度切块；PDF 按页提取并按正文垂直范围分上/中/下三带（标题「第 N 页（上）/（中）/（下）」；任一带为空或词序不一致时回退为整页正文按顺序分 3 段；单带超过 8,000 字继续拆块并加「（i/n）」）；EPUB/MOBI/AZW/AZW3 按章节/片段提取后按粒度切块。每页至少 3 条（有效文字不足 3 字的极端页保留 1 条，空白页跳过）。
- 导入后的**已解析正文与引用**长期保存在本机 `zhiyu-state.json` 的 `KbEntry` 文本中，不是原始文件字节副本；知识库另有单条正文 20,000 字、每库最多 **20,000 条**的存储上限，超限内容不会完整保留。
- **旧库与旧版本**：v1.3.1 及更早版本的单本历史上限为 6,000 条、PDF 每页一条；升级不会自动重切已有知识库，想使用新粒度或三带结构需重新导入。v1.4.0 的 20,000 条是上限而非完整导入保证。
- 受 DRM 或加密保护的电子书只报错、不导入、不解密；PDF 扫描件或纯图片没有文字层，暂不支持 OCR；不做备份或还原原始电子书文件。
- PDF 文本清理有一个已知小限制：中文字符之间的空格可能被去除，例如「第一章 海风」会变成「第一章海风」；导入后可在条目标题/正文中手动修改。
- 此前误标的电子书格式不再支持；请使用 EPUB 或其他已列出的导入格式。

### JSON 知识库

- 入口同上，选择「JSON 知识库」页签；可粘贴 JSON 或选择 JSON 文件（文件上限 **64 MB**，粘贴文本上限约 6,400 万字符）。
- 支持知屿导出整包、单个知识库对象、知识库对象数组；导入会创建新知识库并重新生成 ID。
- 只读取名称、简介、图标、颜色、条目标题、正文、标签、已掌握标记；未知字段忽略，密钥类字段不会被读取或写入。
- 上限：单次最多 50 个知识库、每个知识库最多 **20,000 条**；名称最长 40 字、简介最长 120 字、单条正文最长 20,000 字。JSON 文件与粘贴文本仍为 64 MB / 约 6,400 万字符。

### 导出

- 单个知识库详情页或列表卡片可导出当前知识库；知识库列表底部或「我的」可导出全部知识库。
- 导出为 JSON，可复制或调用 Android 系统分享；不包含 API Key、对话记录、老师配置、模型配置或图片文件。

## 隐私与 API Key

- **没有知屿云端**：知识库（含解析正文）、学习进度、对话、老师与书单快照、模型配置与外观设置仅保存在本机应用私有目录；换机请用 JSON 导出/导入知识库（老师、对话、模型配置与 Key 不随导出迁移）。
- **Key 存储**：API Key 写入 Android 系统安全存储；状态 JSON、导出、日志、对话记录与保存后的界面展示都不包含明文 Key。再次编辑时只显示是否已有 Key，不回显原值。
- **Key 清理**：删除模型会删除其已保存 Key；重置全部数据会清空所有模型与 Key；启动时会在后台清理被移除旧模型的系统安全存储 Key。
- **联网请求发往哪里**：只有你主动选择模型并发起对话、获取模型或 API 测试时，才向该模型服务商发请求。普通对话请求包含当前问题、当前对话的最近几轮历史、所选模型、所选知识库中检索到的相关片段，以及你主动附加的图片。老师会话还会发送你填写的**老师名称、教学方式**、当前对话的书单范围，以及命中段落前后相邻块（最多约 12,000 字）；请求只携带**当前对话**的历史，不包含其他对话。知屿自身不接收、不中转、不保存这些内容。
- **开放 API 预设**：预设保存在本机应用数据中，会随每次对话请求发送给你选择的模型服务商；它不是密钥。JSON 对象合并进请求体；普通文本作为额外系统指令注入 system 消息（OpenAI / Claude / Gemini）。JSON 模式顶层 `api_key` / `apiKey` / `key` / `authorization` / `headers` 会被拒绝；普通文本不解析 URL、不执行代码、不读取密钥，出现 API Key 字样不拦截，但仍请勿把真实密钥写进预设或任何敏感信息。
- **DeepSeek 联网搜索**：开启「智能搜索」后，请求会声明 `deepseek_web_search` 工具，由 DeepSeek 服务端执行搜索并返回公网来源；知屿客户端不执行搜索、不中转、不保存联网结果。搜索是否发生、返回哪些来源及产生多少费用由 DeepSeek 控制，可能带来额外耗时与 Token 费用。联网来源是公网内容，不是本地书。
- **图片**：图片文件只在本机 `chat-images` 目录；发送时随请求交给所选模型服务商。导出知识库不包含图片。
- **权限与统计**：只申请联网与网络状态权限；不读取通讯录、位置、相册或短信，不集成广告、行为统计或崩溃上报 SDK。
- **风险提示**：模型生成内容可能不准确；老师设定只是提示词约束，不能替代来源核对，也不是安全边界。请勿在不可信服务中发送敏感内容。使用前请阅读所选服务商的隐私政策、计费规则与数据处理条款。

## 开源许可

- 本项目整体按 **GPL-3.0-only** 发布，根目录 [LICENSE](LICENSE) 为自由软件基金会 GPLv3 全文（未经修改）。
- [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) 说明第三方代码与组件，包括：KindleUnpack（GPLv3）改写形成的 MOBI/AZW/AZW3 解析代码、PdfPig 0.1.16（Apache-2.0）、.NET/MAUI 等依赖，以及测试样例来源；并新增 **设计参考说明**：书单老师仅借鉴 Bowerbird（MIT）与 ReadAny（GPL-3.0-or-later）公开分析报告中的设计思路，不复制其代码、提示词或资产，与两者无隶属、合作或背书关系；老师提示词为知屿原创中文。
- 源码中保留 [第三方公告](app/ZhiYu/Services/Documents/THIRD-PARTY-NOTICES.md)，其内容与仓库根目录公告相对应，并随源码包一并提供。
- 本交付同时提供 [APK](https://github.com/ReidDuan/ZhiYu/releases/download/v1.4.0/ZhiYu-v1.4.0-android.apk) 与 [完整源码包](https://github.com/ReidDuan/ZhiYu/releases/download/v1.4.0/ZhiYu-v1.4.0-source.zip)。再分发或修改时请遵守 GPLv3 及第三方许可证的义务；如有歧义，以 [LICENSE](LICENSE) 原文为准。测试书不在源码包内。
- **外部测试书不适用本项目许可**：v1.3.1 与 v1.4.0 的真实书验收从外部仓库下载测试文件到本机 `.test-books/`，仅用于本机验收。该仓库未见 LICENSE，本项目未获得其再分发授权；书文件未放入源码包、APK 或交付目录，也不随本项目再分发。文档只记录来源 URL、文件清单和测试结果。

## 从源码构建

环境要求：.NET SDK 11（含 `android` / `maui-android` 工作负载）、JDK 21、Android SDK Platform 37、Build-Tools 37.0.0、Android Emulator（可选）。

在普通 PowerShell 或终端中运行（受限沙箱内可能无法调用 Android 的 `aapt2.exe` 与 MSBuild 命名管道）：

```powershell
# 可选：将 NuGet 全局包目录指向工作区，避免写入只读工具链目录
$env:NUGET_PACKAGES = Join-Path (Get-Location) '.nuget-packages'

# Release（交付包）
dotnet publish app\ZhiYu\ZhiYu.csproj -f net11.0-android -c Release `
  -p:TargetFrameworks=net11.0-android -p:AndroidPackageFormat=apk -p:AndroidKeyStore=false

# Debug（可调试，包含更大的程序集）
dotnet build app\ZhiYu\ZhiYu.csproj -f net11.0-android -c Debug `
  -p:EmbedAssembliesIntoApk=true -p:TargetFrameworks=net11.0-android
```

- 项目内的 [NuGet.config](app/ZhiYu/NuGet.config) 将包源限制为本地 `local-feed`，并以工具链缓存作为 fallback；离线还原所需包也可通过 `node tools/fetch-nuget.js` 补拉。
- `-p:AndroidKeyStore=false` 生成的 Release 包仍由 Android Debug 证书签名，只适合验收；正式发布请配置自己的发布密钥签名，并完成应用商店合规流程。
- 构建使用 .NET 11 / MAUI 11.0.0 的 Android 单目标工程；应用配置为 minSdk 24、targetSdk 37，ABI 为 `arm64-v8a` 与 `x86_64`。
- v1.4.0 最终 Release 构建日志见 [build-v140-release-11.log](build-logs/build-v140-release-11.log)（清理旧 obj 后全新 publish 成功，退出 0，日志无警告/错误条目）；最终代码的 Debug 构建日志见 [build-v140-debug-20.log](build-logs/build-v140-debug-20.log)（强制 Rebuild，**0 警告 / 0 错误**），对应 `ForegroundScale="0.64"` 的最终自适应图标。上一版纯白 + 旧式 PNG 的 `build-v140-debug-17.log` / `build-v140-release-09.log` 现仅为中间图标迭代；`build-v140-debug-18.log`（暖白但旧式 PNG）、`build-v140-debug-19.log`（自适应未缩放，内容被裁切）、`build-v140-release-10.log`（旧式 PNG 暖白）同样为中间构建；更早的 `build-v140-debug-11.log` / `build-v140-release-07.log` 也是旧图标中间构建，均不作为最终证据。`build-v140-release-06.log` / `build-v140-debug-10.log` 是主题 / 普通文本预设 / 平铺撤销后的构建（其 E2E 结果仍有效）；`build-v140-release-04.log` / `build-v140-debug-08.log` 是页脚贴底修复后、主题/预设/平铺调整前的构建；`build-v140-release-03.log` / `build-v140-debug-07.log` 是页脚修复前的分组版构建（DeepSeek / Mock 核心回归使用）；`build-v140-release-02.log` / `build-v140-debug-04.log` 是上一轮 UI 清理的中间构建；`build-v140-release-01.log` / `build-v140-debug-02.log` 是更早的 UI 清理前构建记录。
- v1.3.1 的构建日志 [build-v131-release-03.log](build-logs/build-v131-release-03.log) 与 [build-v131-debug-02.log](build-logs/build-v131-debug-02.log) 保留为历史记录；v1.3.0 的构建日志同样保留在 `build-logs/` 供对照。

## 测试与验收

v1.4.0 的最终 Release APK（versionName 1.4.0 / versionCode 6）在 Android 17（API 37）x86_64 模拟器 `CSharp_API37` 上完成了验收（2026-12-31）。**构建与验证口径**：最终 Release-11 在清理旧 obj 后全新 publish，Release 日志退出 0、无警告/错误条目（`build-v140-release-11.log`）；Debug 强制 Rebuild，日志明确 **0 警告 / 0 错误**（`build-v140-debug-20.log`）。最终图标为用户最后确认的 v3 + `Reid Duan` 签名、浅暖白 `#FFFDF2` 底，Android 启动器为自定义无 monochrome 自适应图标 + 全幅 PNG 回退（manifest 仍指向 `@mipmap/appicon_plain`）。最终 APK 已 `adb install -r` 成功并安装为 1.4.0 / 6，最终 Release-11 smoke 复验主题、主页结构、页脚与空态对话，并核对 BrandMark 背景 `#FFFDF2`；最终 Release 未重跑 DeepSeek / Mock / 预设 API 测试 / 长书导入 / 16 对话平铺 E2E。release-06 的主题 / 平铺 / 普通文本预设、release-04 的四块 UI 删除与页脚贴底、release-03 的 DeepSeek / Mock 核心回归结果仍有效；AiCoreProbe **36 / 36** 覆盖三协议普通文本预设。核心探针、文档导入 / 粒度、长 PDF 与早期 JSON 预设校验日志来自早期 v1.4.0 构建（同一功能代码）。更早的 release-02 2.155 / 1.533 秒 Mock 与 18.826 / 19.191 秒真实 DeepSeek、release-01 的 18.007 / 14.825 秒结果、Debug 26.405 秒 / 15 条均仅作补充。

- **构建与安装**：Debug 强制 Rebuild **0 警告 / 0 错误**（[build-v140-debug-20.log](build-logs/build-v140-debug-20.log)）；Release 在清理旧 obj 后全新 publish 成功，退出 0，日志无警告/错误条目（[build-v140-release-11.log](build-logs/build-v140-release-11.log)）；最终 APK 34,034,403 字节、SHA-256 与文首一致，`adb install -r` 成功，安装为 1.4.0 / 6（[最终审计日志](build-logs/v140-release-11-final-audit.log) 记录大小 / SHA-256、application icon 为 `res/mipmap-anydpi-v26/appicon_plain.xml`、`ForegroundScale=0.64`、`ICON_BACKGROUND_COLOR=#FFFDF2` 与安装版本）。
- **最终 Release-11 安装后 smoke**：[v140-release-11-smoke.log](build-logs/v140-release-11-smoke.log) 记录主题按钮仅「浅色 / 护眼 / 深色」，护眼 `theme=eye`、`scheme=light`、`bg=rgb(237, 234, 217)`；对话空态 `groupSections=0`、`groupTitles=0`、`groups=0`、`conversationLists=0`、`flatCards=0`、`intro=false`、`teacherEmpty=false`、`emptyState=true`、`sortText=false`，不是分组；页脚「知屿 · 让学习有迹可循」，`footerBottom=802`、`scrollBottom=828`、`gap=26`、`scrollHeight=clientHeight=779`；主页 `hasHero=false`、`hasDaily=false`、`hasContinue=false`，统计 3 个知识库 / 15 条 / 0 已完成。启动后核对 `theme=eye`、`BrandMark` 背景 `#FFFDF2`（`BRANDMARK_BACKGROUND=#FFFDF2`）。较早同代码路径的 [v140-release-09-app-ready.log](build-logs/v140-release-09-app-ready.log)、[v140-release-09-coldstart-theme.log](build-logs/v140-release-09-coldstart-theme.log)、[v140-release-09-state.log](build-logs/v140-release-09-state.log) 仍可引用：state 记录 3 个知识库 / 15 条知识笔记 / 0 已完成、0 个对话、0 个模型（没有可用模型配置，因此最终 Release-11 没有重跑预设 API 测试），主题初始 `light`、本机 smokes 后为 `eye`；`v140-release-09-coldstart.log` 是刚 ready 的瞬时状态（`theme=light`），不作为主题验证。
- **最终图标与 Android 启动器（v3 + 签名，浅暖白 #FFFDF2）**：图标白色部分 `#FFFDF2`（RGB 255,253,242，白色略一点黄，不是旧米黄 `#F4E9CC`），线稿翻书、沿书脊向左翻起的独立书页、连续卷线螺旋太阳（累计顺时针 115°）与右下角 `Reid Duan` 签名；`appiconfg.svg` 为图形 + 签名，`splash.svg` 同步为同款图形 + 签名，`BrandMark.razor` 为同款图形但不带签名；`MauiIcon Color` / `MauiSplashScreen Color` 均为 `#FFFDF2`，`MauiIcon ForegroundScale="0.64"`。`AndroidManifest.xml` 的 `android:icon` / `android:roundIcon` 均为 `@mipmap/appicon_plain`；`mipmap-anydpi-v26/appicon_plain.xml` 自定义自适应图标只有 background + foreground、无 `<monochrome>`；`mipmap-xxxhdpi/appicon_plain.png` 现为 432 px 全幅浅暖白回退图（含签名，来自 `previews/icon-preview-v3-square.png`，不再是透明圆角方图）。最终 APK 的 application icon 为 `res/mipmap-anydpi-v26/appicon_plain.xml`，同时打包 `res/mipmap-xxxhdpi-v4/appicon_plain.png` 回退；APK 中仍是 MAUI 自动生成的 `appicon` / `appicon_round` 等资源未被 manifest 引用。模拟器清空启动器数据后实测应用抽屉为整块浅暖白圆形底、无主题色 / 蓝环，书 / 太阳 / 签名完整。应用抽屉截图 [17](deliverables/screenshots/zhiyu-v140-17-icon-final.png)、[18](deliverables/screenshots/zhiyu-v140-18-icon-final-closeup.png) 与护眼主题主页 [19](deliverables/screenshots/zhiyu-v140-19-home-final.png) 均来自最终 Release-11 安装后；截图 15 / 16 是旧图标 / 旧主页历史，不是当前最终图。
- **release-06 主题 / 平铺 / 普通文本预设 E2E（最终 Release 之前一轮；结果仍有效）**：[v140-release-06-flat-theme-preset.log](build-logs/v140-release-06-flat-theme-preset.log) 验证主题按钮仅「浅色 / 护眼 / 深色」、护眼 `theme=eye`、`scheme=light`、`bg=rgb(237, 234, 217)`；对话 `groupSections=0`、`groupTitles=0`、`conversationLists=1`、`flatCards=16`、`listText=true`、`intro=false`、`teacherEmpty=false`；预设 hint 含「JSON 对象 + 普通文本」；普通文本「请只依据所选书籍回答；如果没有资料就明确说明。」API 测试成功（205 ms）并保存成功。冷启动 [v140-release-06-coldstart-theme.log](build-logs/v140-release-06-coldstart-theme.log) 复验 `theme=eye`、按钮仍三项；[v140-release-06-flat-chat.log](build-logs/v140-release-06-flat-chat.log) 验证 16 张卡、0 分组、文案「共 16 个对话 · 按最近更新排序」。该轮 E2E 时的测试快照为 9 个知识库 / 7,675 条、3 个模型、16 个对话 / 32 条消息、主题 `eye`；这只是当时测试数据，与最终 Release 当前验证快照（3 / 15 / 0 对话 / 0 模型）不同。
- **页脚贴底与四块 UI 删除（保持有效）**：[v140-release-04-footer-check.log](build-logs/v140-release-04-footer-check.log) 记录 `.home-foot` 文本「知屿 · 让学习有迹可循」、`footerBottom=802`、`home-scroll bottom=828`、`gap=26`、`scrollHeight=clientHeight=779`；[v140-release-04-ui-removals.log](build-logs/v140-release-04-ui-removals.log) 验证主页 hero / 今日一读 / 问问 AI / 继续学习均不存在、统计卡与最近对话保留，对话页引导卡 / 老师空态 / 引导文案 / 创建第一位老师均不存在，我的老师与新建老师保留。**该日志中的按书分组断言已在最终 Release 撤销**（`v140-groups-finish.log` 与 09 截图仅为历史；release-06 E2E 为 0 分组、平铺 16 张卡，最终 Release-11 的空态为 0 个对话）。
- **上一轮 UI 清理（我的页，仍有效；旧预设提示已被 14 取代）**：「我的」页 `aboutCard=false`、`teamButton=false`、h2 只有 AI 模型 / 外观 / 数据与隐私、footer 为空；模型弹窗的获取模型 / API 测试同排布局保留，但旧「JSON 对象」提示已被最终 Release 的两种模式提示替换。[日志](build-logs/v140-release-ui-cleanup.log)（历史；08 主页为该轮中间状态）
- **核心探针**：`DocParserProbe` **38 / 38**（[日志](build-logs/docparser-probe-v140.log)）；`AiCoreProbe` **36 / 36**（[日志](build-logs/ai-core-probe-v140-textpreset.log)，新增普通文本 / 三协议 / 坏 JSON / 8,000 限制 / DeepSeek 组合；旧 23 项日志为历史）；`TeacherCoreProbe` **23 / 23**（[日志](build-logs/teacher-core-probe-v140.log)）；Mock 协议探针 **28 / 28**（[日志](build-logs/mock-protocols-probe-v140.log)）。
- **Release 文档导入 E2E**（UI 清理前 v1.4.0 构建）：2 页样例 PDF → **6 条**；57 页真实 PDF → **171 条**；同一 31,075 字节 TXT 按细 / 粗 / 自定义 200–400 → **14 / 4 / 28 条**（细默认 300–800；粗实际块长 1960–2986，尾块可低于 2200）。[日志](build-logs/v140-doc-import.log)
- **Release 长 PDF E2E**（UI 清理前 v1.4.0 构建）：2,480 页中 2,479 个非空页，每页恰好 3 条，共 **7,437 条**，导入约 **42.809 秒**，未触发 20,000 条上限；随后 `zhiyu-state.json` 为 8,299,386 字节（当时 9 个知识库 / 7,675 条，含其他样例，不代表日常占用）。[日志](build-logs/v140-longpdf-import.log)
- **同版本构建 DeepSeek Mock UI E2E（release-03；后续未改 DeepSeek 解析/请求选项）**：DeepSeek Mock 两个开关从 false→true，耗时 **2.087 秒、0 错误**，显示思考 28 字、2 条联网来源；普通 Mock 不显示按钮、不出现思考/联网来源，耗时 1.667 秒。[日志](build-logs/v140-release-03-deepseek-chat.log) 开关持久化核对见早期日志（[v140-release-deepseek-chat.log](build-logs/v140-release-deepseek-chat.log)：thinking/search=true、reasoning=28 字、webSources=2；普通 Mock false/0/0）。
- **同版本构建真实 DeepSeek（经本机 bridge，release-03）**：首轮 **18.182 秒、0 错误**，显示完整「深度思考过程」、**24 条**联网来源，回答引用官方文档并说明 `tools:[{"type":"deepseek_web_search"}]`、thinking disabled/enabled 对应联网搜索/深度思考搜索（[日志](build-logs/v140-release-03-real-deepseek.log)）；同一对话第二轮追问 **30.984 秒、0 错误**，助手消息 1→2 条，显示思考过程与 **19 条去重后的联网来源**，回答继续依据官方文档解释 `tool_choice` 不能强制指定 `deepseek_web_search`，验证历史 `reasoning_content` 回传 + tools 多轮可用（[日志](build-logs/v140-release-03-real-followup.log)）。对话数不因第二轮增加。
- **上一轮 / 更早中间构建补充（不作主数字）**：上一轮 release-02 为 Mock 2.155 / 1.533 秒、真实 DeepSeek 18.826 秒 / 16 条与 19.191 秒 / 11 条；更早 release-01 为 18.007 秒 / 13 条与 14.825 秒 / 16 条；Debug 26.405 秒 / 15 条（未去重）。
- **Release 预设校验与普通文本预设**：release-06（最终 Release 之前一轮）在 [v140-release-06-flat-theme-preset.log](build-logs/v140-release-06-flat-theme-preset.log) 中保存普通文本「请只依据所选书籍回答；如果没有资料就明确说明。」，API 测试成功（205 ms）；`AiCoreProbe` **36 / 36** 覆盖 JSON / 普通文本 / 三协议 / 坏 JSON / 8,000 限制 / DeepSeek 组合。早期 [v140-preset-validation.log](build-logs/v140-preset-validation.log) 的 `{bad` 拒绝仅作历史 JSON 校验记录。最终 Release-11 没有模型配置，未重跑预设 API 测试。
- **最终设备状态（Release-11 当前验证快照）**：[v140-release-11-smoke.log](build-logs/v140-release-11-smoke.log) 复验 3 个知识库 / 15 条 / 0 已完成、0 个对话空态与 `theme=eye`；较早同代码路径的 [v140-release-09-state.log](build-logs/v140-release-09-state.log) 记录 0 个模型（没有可用模型配置，因此未重跑预设 API 测试），主题初始 `light`、本机 smokes 后 `eye`。这是最终安装验收所用模拟器当前的测试数据快照，不是产品数据丢失或用户数据丢失。**release-06 E2E 时的测试快照（历史证据）** 为 9 个知识库 / 7,675 条、3 个模型、16 个对话 / 32 条消息、主题 `eye`、全部对话平铺（0 分组），真实 DeepSeek 最新会话 4 条消息（两轮问答）；它只说明当时 E2E 的测试数据。最终 Release-11 已安装 1.4.0 / 6。
- **测试同步**：`e2e-import-and-chat`、`e2e-v11-images`、`e2e-v12-models` 改用「新建对话」按钮；`e2e-v13-teachers` 的 T1 改为断言老师空态 / 创建第一位老师按钮已移除；`e2e-settings-and-management` 的 E7 断言关于 / 团队入口已移除。
- **真实 Key 扫描**：**0 命中**：最终源码包 **585** 个文件、APK 解包 **1,103** 个文件、交付目录 **62** 个文件；真实 Key 只在 bridge 进程内使用，App、状态、日志、截图和交付物均不包含。
- **未覆盖**：真实服务只验证 DeepSeek（OpenAI 兼容）；Claude / Gemini 仍仅本地协议 Mock；仅 Android API 37 x86_64 模拟器；未验证 arm64 真机、Android 7–16、TalkBack、8 本大书最坏延迟。详见 [测试与验收报告](docs/TEST-REPORT.md) 与 [长文测试报告](docs/LONG-BOOK-TEST.md)。

<details>
<summary>v1.3.1 历史测试记录（归档，非 v1.4.0 结果）</summary>

v1.3.1 的 Release APK 在 Android 17（API 37）x86_64 模拟器 `CSharp_API37` 上完成了回归、真实书验收与发布检查（2026-12-30）：

- **Release E2E**：12 个日志、**101 条 PASS / 0 条 FAIL**。其中书单老师新功能 `e2e-v13-teachers` 14 条，其余 11 个回归套件共 **87 条**：模型 9、知识库 16、导入与对话 11、设置 7、持久化 3 + 5、文档导入 14、真实 DeepSeek 图片 9、图片持久化 10（前 3 + 后 7）、迁移 3。
- **核心探针**：`tests/DocParserProbe` **32 / 32**（新增 MOBI 哈希/GUID 书名识别与文件名回退；超限用例更新为 6,000 条）；`tests/TeacherCoreProbe` **23 / 23**（新增 A11 邻块扩展、A12 两书轮转各 3 条）；Mock 三协议探针 **21 / 21**。
- **真实 DeepSeek（经本机 bridge）**：`e2e-v11-images` **9 PASS / 0 FAIL**，读图回答 **2 + 2 = 4**，纯文本追问与来源折叠正常；书单老师真实两问均 0 错误（诗词老师 7.663 秒、3 条来源；两论老师 15.844 秒、6 条来源，两书各 3、取到第 3/18/32 页）。App 内只保存 `bridge-dummy-key`，真实 Key 仅由 bridge 进程读取本机密钥文件，未写入文档、日志或截图。
- **长书实测**：7 个测试文件全部导入（57 / 98 / 6 / 589 / 673 / 557 / 2,479 条），加示例共 10 个知识库 / 4,474 条；PDF 2,480 页约 41 秒；六位老师 Mock 提问全部 0 错误。四本长书在 v1.3.0 对照中均于 400 条处截断。
- **构建**：最终代码 Debug 构建 **0 警告 / 0 错误**；Release publish 成功并产出 APK；APK 的 v2 / v3 签名均通过。
- **真实 Key 字面值扫描**：最终源码包 413 个文件、APK 解包 1,101 个文件、交付目录 39 个文件均为 **0 命中**；真实 Key 只在 bridge 进程内使用，App、状态、日志、截图和交付物均不包含。
- **代码/环境限制**：真实模型仅验证 DeepSeek（用户现有 Key）；Claude 与 Gemini 仍只用本地协议 Mock。详见当时日志与 [测试与验收报告](docs/TEST-REPORT.md) 的历史章节、[真实书籍长文测试报告](docs/LONG-BOOK-TEST.md) 的历史章节。

</details>

入口：

- [v1.4.0 测试与验收报告](docs/TEST-REPORT.md) · [v1.4.0 长文测试报告](docs/LONG-BOOK-TEST.md)
- v1.4.0 最终 Release-11 证据：[Debug 构建](build-logs/build-v140-debug-20.log) · [Release 构建](build-logs/build-v140-release-11.log) · [最终 smoke](build-logs/v140-release-11-smoke.log) · [最终审计](build-logs/v140-release-11-final-audit.log) · [应用抽屉图标](deliverables/screenshots/zhiyu-v140-17-icon-final.png) · [图标近景](deliverables/screenshots/zhiyu-v140-18-icon-final-closeup.png) · [最终 Release 主页](deliverables/screenshots/zhiyu-v140-19-home-final.png)；较早同代码路径 smoke：[启动就绪](build-logs/v140-release-09-app-ready.log) · [冷启动主题](build-logs/v140-release-09-coldstart-theme.log) · [测试快照](build-logs/v140-release-09-state.log)
- v1.4.0 release-06 主题 / 平铺 / 普通文本预设 E2E（最终 Release 之前一轮；结果仍有效）：[主题 / 平铺 / 普通文本预设 E2E](build-logs/v140-release-06-flat-theme-preset.log) · [冷启动主题](build-logs/v140-release-06-coldstart-theme.log) · [平铺对话](build-logs/v140-release-06-flat-chat.log) · [AiCoreProbe 36/36](build-logs/ai-core-probe-v140-textpreset.log)
- v1.4.0 保持有效的页脚 / UI 删除验证：[页脚贴底校验](build-logs/v140-release-04-footer-check.log) · [UI 删除 E2E（release-04；分组断言已撤销）](build-logs/v140-release-04-ui-removals.log)
- v1.4.0 同版本 DeepSeek / Mock 核心回归（release-03；后续只改主题/预设文本/平铺/AppShell 外观）：[DeepSeek Mock](build-logs/v140-release-03-deepseek-chat.log) · [真实 DeepSeek 首轮](build-logs/v140-release-03-real-deepseek.log) · [第二轮追问](build-logs/v140-release-03-real-followup.log)
- v1.4.0 已撤销的按书分组历史：[分组 E2E（release-03）](build-logs/v140-release-03-ui-removals.log) · [单书分组核对](build-logs/v140-groups-finish.log) · [09 截图（历史）](deliverables/screenshots/zhiyu-v140-09-chat-groups.png)
- v1.4.0 更早构建补充：[UI 清理 E2E（我的/弹窗）](build-logs/v140-release-ui-cleanup.log) · [DeepSeek Mock（release-02）](build-logs/v140-release-02-deepseek-chat.log) · [真实 DeepSeek（release-02）](build-logs/v140-release-02-real-deepseek.log) · [追问（release-02）](build-logs/v140-release-02-real-followup.log) · [真实 DeepSeek（release-01）](build-logs/v140-release-real-deepseek.log) · [追问（release-01）](build-logs/v140-release-real-followup.log)
- v1.4.0 早期功能验证：[DocParserProbe 38/38](build-logs/docparser-probe-v140.log) · [AiCoreProbe 旧 23/23（历史）](build-logs/ai-core-probe-v140.log) · [TeacherCoreProbe 23/23](build-logs/teacher-core-probe-v140.log) · [Mock 协议探针 28/28](build-logs/mock-protocols-probe-v140.log) · [文档导入与粒度](build-logs/v140-doc-import.log) · [2,480 页长 PDF](build-logs/v140-longpdf-import.log) · [早期 JSON 预设校验](build-logs/v140-preset-validation.log)
- [tests](tests)（端到端脚本与探针）
- [build-logs](build-logs)（原始构建与测试日志）
- v1.3.1 历史证据：[书单老师套件](build-logs/v131-release-e2e-teachers.log) · [模型回归](build-logs/v131-release-v12-models.log) · [文档导入回归](build-logs/v131-release-docs.log) · [图片套件（真实 DeepSeek）](build-logs/v131-release-images.log) · [迁移回归](build-logs/v131-release-migration.log)
- v1.3.1 历史长书：[长书导入日志](build-logs/v131-mao-import.log) · [六位老师 Mock 提问](build-logs/v131-mao-chat-ui.log) · [真实 DeepSeek 两问](build-logs/v131-mao-real-api.log) · [修复前对照（真实模型）](build-logs/mao-books-real-api.log)
- v1.3.1 历史探针：[文档解析探针日志](build-logs/docparser-probe-v131.log) · [核心探针日志](build-logs/teacher-core-probe-v131.log) · [Mock 三协议探针日志](build-logs/mock-protocols-probe-v131.log)
- v1.3.1 历史构建与 bridge：[真实 DeepSeek bridge 日志](build-logs/real-deepseek-bridge.log) · [最终 Release 构建](build-logs/build-v131-release-03.log) · [Debug 构建](build-logs/build-v131-debug-02.log)

## 已知限制（v1.4.0）

1. **真实模型覆盖**：v1.4.0 真实服务只覆盖 DeepSeek（OpenAI 兼容，经本机 bridge 使用用户现有 Key）：与最终 Release 同一版本的 release-03 构建（之后仅改主题、预设文本、平铺、AppShell 外观与图标品牌资源，未改 DeepSeek 解析/请求选项）完成真实 DeepSeek 同一对话**两轮问答**——首轮 **18.182 秒、0 错误、24 条联网来源**，第二轮追问 **30.984 秒、0 错误、19 条去重后的联网来源**（历史 `reasoning_content` 回传 + tools 多轮可用）。release-06（最终 Release 之前一轮）复验主题 / 平铺 / 普通文本预设；最终 Release-11 完成安装、最终图标与启动器验证及主题 / 主页结构 smoke，但未重跑 DeepSeek / Mock / 预设 API / 长书导入 / 16 对话平铺 E2E；AiCoreProbe **36 / 36** 覆盖三协议普通文本预设。更早的 release-02 为 18.826 秒 / 16 条与 19.191 秒 / 11 条，release-01 为 18.007 秒 / 13 条与 14.825 秒 / 16 条，均仅作补充。DeepSeek Mock 的开关/思考/联网来源展示、预设校验与协议探针均为本地验证。Claude 与 Gemini 仍只用本地协议 / Mock，未使用真实 Anthropic / Google Key。深度思考与智能搜索只在模型被识别为 DeepSeek 且使用 OpenAI 兼容协议时显示；联网工具要求 `deepseek-flash`，不支持模型由 API 400 提示；不自动更换模型。未实现 `deepseek_read_url` 的 signature 多轮回传，若在预设中自行开启 `read_url`，不能保证多轮网页上下文。联网搜索由 DeepSeek 服务端执行，搜索结果与费用不由知屿控制；开启会带来额外耗时与 Token 费用，模型仍可能答错或忽略指令。
2. **设备覆盖**：只在 Android 17（API 37）x86_64 模拟器 `CSharp_API37` 上验证；未覆盖 Android 7–16、arm64 真机、平板、折叠屏、不同厂商 WebView 或 TalkBack 矩阵；8 本大书同时进入老师书单的最坏延迟也未验证。
3. **签名**：当前 APK 为 Android Debug 证书签名，适合验收，不应直接上架应用商店。
4. **电子书与本地存储**：不支持 DRM/加密电子书，不进行解密或绕过；扫描件或纯图片 PDF 没有 OCR；EPUB 纯图片无文字层会报错。导入后长期保存的是已解析正文与引用（`zhiyu-state.json` 的 `KbEntry` 文本），**不是原始文件字节**。当前限制为单文件 40 MB、单本最多 **20,000 条**、存储单条 20,000 字、解析阶段单条约 12,000 字截断；JSON 仍 64 MB / 每库 20,000 条。**达到任一上限仍会截断，不保证所有书都能完整导入**；长书首次导入可能耗时数十秒（本轮 2,480 页 PDF 约 42.8 秒，模拟器环境），且会明显增大状态文件（本轮测试状态 8,299,386 字节，当时 9 个知识库 / 7,675 条，含其他样例，不代表日常占用）。v1.3.1 及更早版本按旧上限或旧结构导入的知识库不会自动重切，需重新导入。PDF 中文空格清理存在「第一章 海风」变「第一章海风」这类小限制。
5. **书单老师边界**：一位老师最多 8 本书；删除知识库会同时从老师书单与老师对话书单快照中移除该书，老师可能变成 0 本，此时需编辑老师补书，界面会阻止新建老师对话。删除老师会将其旧对话保留为通用对话。没有跨对话的 learner 长期记忆，没有本地模型 / embedding / OCR；「老师设定」只是提示词约束，只影响讲解风格，不是硬安全边界，模型仍可能答错或忽略设定。老师会话多书按书轮转配额（两书 topK=6 且候选充足时各 3 条，候选不足时其他书补位），并带命中块连同前后各一块（共最多约 3 块）与最多 12,000 字资料；模型仍可能忽略部分资料，引用摘录以命中块为准，重要结论请核对原文。
6. **AI 与 Key 必须自备**：离线仅限非 AI 的知识库、阅读、检索、编辑、导入导出、老师管理与本地数据功能；AI 对话必须联网；图片对话还要求所选模型支持视觉输入。API Key 仍保存在 Android 系统安全存储；「服务商」与「开放 API 预设」是本机应用数据、不是密钥，会随请求发往所选服务商（JSON 对象进请求体，普通文本作为额外系统指令进 system）。普通文本不执行代码、不解析 URL、不读取密钥，但仍是提示词层面的约束，模型可能忽略；请勿写入真实密钥或敏感信息。
7. **仅本机存储**：没有云同步或多端同步；知识库备份只能通过 JSON 导出/导入，老师、对话、模型配置、开放 API 预设与 Key 不随知识库导出迁移。
8. **迁移覆盖**：旧 v1 / v2 状态升级到 `schemaVersion=3`；v1.4.0 未改 schema（仍为 3），旧对话 `teacherId` 为空并按通用对话处理，不自动创建老师。v1.4.0 本轮测试记录未包含迁移套件重跑，迁移路径沿用 v1.3.1 的 Release 验收（见历史章节）；测试未直接读取系统安全存储核对后台旧 Key 清理。Debug 本轮验证了构建并有一次 Debug DeepSeek 补充运行，但未重跑完整 Debug E2E。
9. **长书与测试边界**：真实书与长 PDF 验收只覆盖本轮的几个外部测试文件，不是对所有电子书的兼容性承诺；`.test-books/` 文件仅本机使用，不随包分发。20,000 条是上限而非目标，超过上限仍会明确截断；旧版本按旧上限 / 旧结构导入的知识库不会自动补全或重切，需重新导入原文件。
10. **截图与提示边界**：v1.4.0 共 **19 张编号截图**（01–19），图中的「DeepSeek 真实测试」为经本机 bridge 的真实 DeepSeek，「DeepSeek Mock 测试」「普通 Mock 测试」为本地模拟模型，截图不含 Key；[deliverables/screenshots](deliverables/screenshots) 目录共 51 个文件，含历史版本截图，另有一张历史命名的 `zhiyu-v140-showcase-home.png`，不计入 19 张编号。当前最终 Release-11 截图为 **17（最终应用抽屉图标：整块浅暖白 `#FFFDF2` 圆形底、无蓝环 / 主题色外环，书、卷线太阳与极小 `Reid Duan` 签名可见）、18（图标 780×780 近景，浅暖白圆底，图形与签名完整在安全区）、19（最终 Release 护眼主题主页：BrandMark 背景 `#FFFDF2`、3 个知识库 / 15 条 / 0 已完成、最近对话空态）**；**11–14 是 release-06 E2E 快照（仍然有效，不是最终 Release-11 安装验收的设备当前状态）**：11 主页统计 + 最近对话 + 贴底页脚、12 护眼主题与三项按钮、13 平铺全部对话（16 个对话）、14 普通文本预设；15 是旧图标中间态（米黄 `#F4E9CC` 底、实心暖橙圆太阳），16 是旧 Release-07 主页，均为历史，不是当前最终图标 / 主页。01/02 来自早期构建（聊天消息界面未改），03/06 为旧弹窗与旧预设提示，07 为上一轮「我的」页清理，04/05 为导入页面，08/10 为更早的主页中间态，**09 为已撤销的按书籍分组界面（历史，非当前）**；`launcher-current.png` 是旧图标对照。v1.3.1 / v1.3.0 历史截图中的 Mock 模型同样是本地模拟模型。界面提示（如预设限制、DeepSeek 开关说明）只是防误用与说明，不是硬安全边界，模型仍可能出错、忽略指令或产生不当引用。「我的」页的「关于」与认识团队入口已移除，团队信息仅在项目文档中展示。

<details>
<summary>v1.3.1 历史已知限制（归档；其中单本 6,000 条、每页一条 PDF 等为历史事实，非 v1.4.0 当前限制）</summary>

1. **真实模型覆盖**：v1.3.1 本轮通过本机 bridge 使用用户现有 DeepSeek Key 完成了真实读图（2 + 2 = 4）与书单老师两问；Claude 与 Gemini 仍只用本地协议 Mock 验证，未使用真实 Anthropic / Google Key。真实 Key 只由 bridge 进程读取本机密钥文件，App 内为占位值；测试不构成对服务商稳定性、价格或内容质量的保证。首次使用真实服务前，请用自己的账号做「API 测试」。
2. **设备覆盖**：只在 Android 17（API 37）x86_64 模拟器 `CSharp_API37` 上验证；未覆盖 Android 7–16、arm64 真机、平板、折叠屏、不同厂商 WebView 或 TalkBack 矩阵。
3. **签名**：当前 APK 为 Android Debug 证书签名，适合验收，不应直接上架应用商店。
4. **电子书与本地存储**：不支持 DRM/加密电子书，不进行解密或绕过；扫描件或纯图片 PDF 没有 OCR；EPUB 纯图片无文字层会报错。导入后长期保存的是已解析正文与引用（`zhiyu-state.json` 的 `KbEntry` 文本），**不是原始文件字节**；限制为单文件 40 MB、单次最多 6,000 条、AppStore 单条 20,000 字 / 每库最多 6,000 条、解析阶段单条约 12,000 字截断。**达到任一上限仍会截断，不保证所有书都能完整导入**；长书首次导入可能耗时数十秒（本轮 PDF 2,480 页约 41 秒，模拟器环境），且会明显增大状态文件。PDF 中文空格清理存在「第一章 海风」变「第一章海风」这类小限制。
5. **书单老师边界**：一位老师最多 8 本书；删除知识库会同时从老师书单与老师对话书单快照中移除该书，老师可能变成 0 本，此时需编辑老师补书，界面会阻止新建老师对话。删除老师会将其旧对话保留为通用对话。没有跨对话的 learner 长期记忆，没有本地模型 / embedding / OCR；「老师设定」只是提示词约束，只影响讲解风格，不是硬安全边界，模型仍可能答错或忽略设定。v1.3.1 的老师会话多书按书轮转配额（两书 topK=6 且候选充足时各 3 条，候选不足时其他书补位），并带命中块连同前后各一块（共最多约 3 块）与最多 12,000 字资料；模型仍可能忽略部分资料，引用摘录以命中块为准，重要结论请核对原文。
6. **AI 与 Key 必须自备**：离线仅限非 AI 的知识库、阅读、检索、编辑、导入导出、老师管理与本地数据功能；AI 对话必须联网；图片对话还要求所选模型支持视觉输入。
7. **仅本机存储**：没有云同步或多端同步；知识库备份只能通过 JSON 导出/导入，老师、对话、模型配置与 Key 不随知识库导出迁移。
8. **迁移覆盖**：旧 v1 / v2 状态升级到 `schemaVersion=3`；旧对话 `teacherId` 为空并按通用对话处理，不自动创建老师。v1.3.1 未改 schema，迁移回归只在 Release 留存日志；测试未直接读取系统安全存储来核对后台旧 Key 清理。Debug 本轮仅验证构建，未单独运行 Debug E2E。
9. **长书与测试边界**：真实书验收只覆盖 7 个外部文件，不是对所有电子书的兼容性承诺；`.test-books/` 文件仅本机使用。v1.3.0 中被 400 条上限截断的知识库不会自动补全，升级后需重新导入原文件。6,000 条是上限而非目标，超过上限仍会明确截断。
10. **截图说明**：v1.3.1 截图中的「书籍测试 Mock」是本地模拟模型，不代表真实模型效果；「DeepSeek 真实测试」为本机 bridge 连接的真实 DeepSeek，截图不含 Key。v1.3.0 历史截图中的「V13 Mock」同样是本地模拟模型。

</details>

## 项目与团队

公司档案与团队信息见 [company/README.md](company/README.md)。

- **公司**：知屿科技（虚构）· ZhiYu Labs，2026-12-30 成立
- **使命**：让每个人拥有一座自己的知识岛屿，并用 AI 真正读懂它、用起来
- **产品**：知屿 ZhiYu —— 面向中文学习者的 Android 学习与知识库应用

| 协作者 | 角色 | 负责范围 |
| --- | --- | --- |
| 林知夏 | 产品负责人 | 用户旅程、版本范围与验收口径 |
| 周予安 | 体验与视觉设计师 | 「屿印」品牌、纸页色板与移动端界面规范 |
| 沈砚 | 客户端工程师 | Android 客户端、三协议接入、文档解析、本地存储与书单老师 |
| 顾一舟 | AI 平台与安全工程师 | 检索增强、密钥保管与隐私边界 |
| 苏禾 | 学习内容策划 | 3 个示例知识库、15 条学习内容与导入夹具 |
| 陈一诺 | 测试工程师 | 端到端回归、协议探针与发布检查 |

公司、员工与协作角色均为项目设定，均为 AI 协作者角色，不代表真实自然人、投资关系或商业主体。App 的「我的」页在 v1.4.0 最终 Release 已移除「关于」与认识团队入口，团队信息仅在项目文档中展示。

## 文档索引

- [用户指南](docs/USER-GUIDE.md)
- [发布说明](docs/RELEASE-NOTES.md)
- [测试与验收报告](docs/TEST-REPORT.md)
- [真实书籍长文测试报告](docs/LONG-BOOK-TEST.md)
- [公司档案](company/README.md)
- [内置学习内容](company/content/STARTER-KNOWLEDGE.md)
- [开源许可证](LICENSE)
- [第三方声明](THIRD-PARTY-NOTICES.md)
- [APK 内第三方公告](app/ZhiYu/Services/Documents/THIRD-PARTY-NOTICES.md)

---

知屿科技（虚构）· 让学习有迹可循。
