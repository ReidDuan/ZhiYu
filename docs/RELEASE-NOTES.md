# 知屿 ZhiYu v1.4.0 发布说明

- **发布日期**：2026-12-30
- **平台**：Android（`net11.0-android`）
- **应用名称**：知屿
- **包名**：`com.zhiyulabs.zhiyu`
- **版本**：v1.4.0（versionCode 6）
- **安装包**：[ZhiYu-v1.4.0-android.apk](https://github.com/ReidDuan/ZhiYu/releases/download/v1.4.0/ZhiYu-v1.4.0-android.apk)
- **大小**：34,034,403 字节（约 32.5 MB）
- **SHA-256**：`763B0BEF3D3A59A908609BF25B45E98BD18949F8790D31439EF7534CF33BF9ED`
- **签名**：沿用 Android Debug 证书（`CN=Android Debug, O=Android, C=US`）的验收签名方式；只适合安装验收，**不应直接上架应用商店**。
- **系统要求**：Android 7.0 及以上（minSdk 24，targetSdk 37）；ABI 为 `arm64-v8a`、`x86_64`
- **源码包**：[ZhiYu-v1.4.0-source.zip](https://github.com/ReidDuan/ZhiYu/releases/download/v1.4.0/ZhiYu-v1.4.0-source.zip)（由最终发布流程生成；大小与 SHA-256 以 `deliverables/SHA256SUMS.txt` 为准）
- **数据格式**：`schemaVersion=3`（与 v1.3.1 相同）

v1.4.0 的主题是「更细的导入与更深的 DeepSeek 对话」。在保留 v1.3.1 长书修复的基础上，本轮把 PDF 从「每页一条」改为「每页上/中/下三带」，为 TXT / Markdown / EPUB / MOBI / AZW / AZW3 增加可选导入粒度，将单本上限提高到 20,000 条，并在模型配置中增加「服务商」与「开放 API 预设」，在 DeepSeek（OpenAI 兼容）对话中增加「深度思考」「智能搜索」以及独立的「联网来源」。最终 Release 还完成了多轮 UI 清理（主页、对话页、我的页、模型弹窗）、主页页脚贴底、恢复全部对话平铺（撤销按书分组）、浅色 / 护眼 / 深色三主题、开放 API 预设的 JSON 对象与普通文本两种模式，以及最终应用图标（用户确认的 v3 + `Reid Duan` 签名、浅暖白 `#FFFDF2` 底）、启动页与 Android 启动器资源更新（自定义无 monochrome 自适应图标 + 全幅 PNG 回退）。真实服务验证只覆盖 DeepSeek（经本机 bridge）；Claude / Gemini 仍仅本地协议与 Mock。

## 本轮新增与改进

1. **PDF 每页上/中/下三带**
   - 每个有文字的非空页按正文垂直范围分为上/中/下三带，标题为「第 N 页（上）」「第 N 页（中）」「第 N 页（下）」。
   - 任一带为空或词序不一致时，回退为整页正文按顺序分 3 段；每页至少 3 条（有效文字不足 3 字的极端页保留 1 条，空白页跳过）。
   - 单带超过 8,000 字继续拆块并加「（i/n）」；扫描/纯图片 PDF 仍不支持 OCR；PDF 忽略导入粒度选项，固定每页三带。
2. **导入粒度可选**
   - TXT / Markdown / EPUB / MOBI / AZW / AZW3 的正文（无论有无章节）按粒度切块：**细 300–800 字/条（默认）、中 800–1600、粗 2200–3000、自定义 100–8000（最小≤最大）**。
   - 较大章节不再因为「≤8000 字」就整章一条；达到单本上限时仍可能截断。
3. **单本上限 20,000 条**
   - 文档解析、导入层与 JSON 备份/恢复的单知识库上限统一为 **20,000 条**；单文件仍 40 MB，JSON 仍 64 MB / 每库 20,000 条，单条存储 20,000 字、解析阶段单条约 12,000 字。
   - **旧库不会自动重切**，需要重新导入；20,000 条是上限而非完整导入保证。
4. **DeepSeek 深度思考 / 智能搜索**
   - 模型被识别为 DeepSeek 且为 OpenAI 兼容协议时，对话页显示「深度思考」「智能搜索」两个对话级开关并持久化。
   - 开启深度思考发送 `thinking:{"type":"enabled"}`，关闭显式发送 `thinking:{"type":"disabled"}`；开启智能搜索发送 `tools:[{"type":"deepseek_web_search"}]`，关闭时移除预设里的该工具；深度思考 + 搜索即「深度思考搜索」。
   - 服务端工具由 DeepSeek 执行，客户端不执行搜索，模型自行判断是否搜索；解析 `reasoning_content`、`server_tool_calls` / `server_tool_event`、`annotations`，对话中显示可折叠「深度思考过程」与独立「联网来源 · N」，与本地书的「参考来源」分开。
   - 同一对话追问时，历史 `reasoning_content` 随助手消息回传，`tools` 声明在多轮中继续可用；界面联网来源按轮次去重显示。
   - 非 DeepSeek / 非 OpenAI 兼容不显示也不发送这些字段；仅支持 OpenAI 兼容协议，不自动更换模型，联网工具要求 `deepseek-flash`，不支持模型由 API 400 提示；未实现 `deepseek_read_url` 的 signature 多轮回传，若在预设中自行开启 `read_url`，不能保证多轮网页上下文。联网来源是公网内容，不是本地书；开启会带来额外耗时与 Token 费用。
5. **API 预设（两种模式）**
   - 模型配置新增「服务商」（自动识别 / DeepSeek / 通用）和「开放 API 预设」文本框。
   - **JSON 对象**（trim 后以 `{` 开头且能解析）：合并进每次对话请求体（Chat API 无状态，不存在独立的先配置会话请求）；顶层 `api_key` / `apiKey` / `key` / `authorization` / `headers` 禁止；重复字段被拒；基础字段 `model` / `messages` / `stream`（Claude 还有 `max_tokens`；Gemini 有 `contents` / `system_instruction`）不可被覆盖；DeepSeek 的 `thinking` / `tools` 再由对话开关权威覆盖；OpenAI / Claude / Gemini 都支持顶层合并（Gemini `generationConfig` 递归合并）。
   - **普通文本**（其他文本，包括自然语言、多行、数组文本等）：作为额外系统指令注入 system 消息（OpenAI `messages` system、Claude `system`、Gemini `system_instruction`），位于对话前；不执行代码、不解析 URL、不写请求体、不读取密钥；文本里出现 API Key 字样不拦截。
   - 空 / 纯空白无效，上限 8,000 字符；以 `{` 开头的坏 JSON 仍被拒绝，错误提示普通文本不要以 `{` 开头。API 测试三协议也注入普通文本预设。预设是本机应用数据，不是密钥，请勿写入真实密钥或敏感信息。
6. **测试工具补齐**
   - `tests/AiCoreProbe` 从 23 项扩展到 **36 项**（正式日志 `ai-core-probe-v140-textpreset.log`，新增普通文本 / 三协议 / 坏 JSON / 8,000 限制 / DeepSeek 组合等）；`tools/mock-openai-server.js` 支持 DeepSeek Mock 模式（仅 `deepseek*` 模型或带 `thinking` / `deepseek_web_search` 时启用，旧 `zhiyu-mock` 行为不变）；`tests/mock-protocols-probe.js` 扩展为 28 项。
7. **最终 Release UI 清理**
   - **主页**：删除「今日一读」整段、「开始今日一读」按钮及 Daily 逻辑，并删除顶部 `.hero-card`（「今天，想弄懂什么？」/「问问 AI」/插画）与「继续学习」整个 section（标题、全部知识库链接、知识库横滑卡、新建知识库卡 / 空状态）；保留 header、统计卡、最近对话与页脚，并把页脚固定到页面最底部（底部导航上方，内容不足一屏时也被推到底；`.home-scroll` 改为 flex 列、`.home-foot { margin-top:auto }`）。
   - **对话页**：删除顶部 `.chat-intro-card`（「选一位老师，让 TA 用你的书来讲课」、步骤、发起对话按钮）、「我的老师」section 的 `.teacher-empty`（还没有老师 / 创建第一位老师）与残余引导文案；保留页头「对话」、新建对话＋按钮、「我的老师」标题、新建老师按钮，以及有老师时的老师卡片 / 新对话 / 编辑功能。现在没有老师时，该 section 只有「我的老师」标题与「新建老师」按钮。
   - **我的**：删除底部「关于」整段、认识团队按钮、团队弹窗 / `TeamMembers` 与页面最底部公司页脚；页面以「数据与隐私」收尾，h2 只有 AI 模型 / 外观 / 数据与隐私。
   - **模型配置弹窗**：模型 ID 独占一行，下方右对齐同一行「获取模型 → API 测试」（API 测试在获取模型右侧），删除原 test-row；压缩 / 删除 URL、模型 ID、已保存密钥、服务商的长提示，最终预设提示为「可填 JSON 对象（合并进请求体）或普通文本（作为额外系统指令）；勿写 API Key/Header。」，placeholder 同时给 JSON 与普通文本示例；删除弹窗底部「API Key 仅保存在本机安全存储」页脚。所有字段、id、预设校验、API 测试结果与删除模型按钮保留；相关一次性 / 多余 CSS 已删除。
   - **测试同步**：`e2e-import-and-chat`、`e2e-v11-images`、`e2e-v12-models` 改用「新建对话」按钮；`e2e-v13-teachers` 的 T1 改为断言老师空态 / 创建第一位老师按钮已移除；`e2e-settings-and-management.js` 的 E7 断言 About / 团队入口已移除。
8. **全部对话恢复平铺（撤销按书分组）**
   - 最终 Release 使用单个 `.conversation-list` 平铺全部对话，按 `UpdatedAt` 倒序；顶部文案「共 N 个对话 · 按最近更新排序」。卡片的消息、来源、老师标签、引用数量与消息数保留。
   - 此前中间构建曾按对话冻结的 `KnowledgeBaseIds` 快照知识库名称分组（单本为书名、多本名称排序用「、」、无书为「未引用书籍」），**最终 Release 已撤销**，`conv-group` / `ConversationGroups` 已删除；`09-chat-groups.png` 只是已撤销的历史截图。
9. **主题：浅色 / 护眼 / 深色**
   - 移除「跟随系统」，默认浅色；旧 `system` 迁移为 `light`。护眼（`eye`）是暖米黄纸底 + 淡绿墨色的完整 CSS 主题；设置页按钮为浅色 / 护眼（叶子图标）/ 深色，小字「浅色纸页、护眼暖纸或深色夜间」；`app.js` 不再跟随系统，护眼使用 `colorScheme light`。
   - AppShell 在 `Initialize` 完成后补一次 `ApplyAppearance`，修复已保存护眼 / 深色在冷启动被默认浅色覆盖；最终 Release-11 的 smoke 记录 `theme=eye`、`scheme=light`、按钮三项，并在启动后核对 `BrandMark` 背景 `#FFFDF2`（`v140-release-11-smoke.log`、`v140-release-11-final-audit.log`）；`v140-release-09-coldstart-theme.log` 仍作为较早同代码路径的 coldstart smoke 保留；release-06 的冷启动 E2E 结果仍有效。
10. **最终应用图标与启动页（用户最后确认的 v3 + 签名，浅暖白底）**
    - 图标白色部分统一为浅暖白 `#FFFDF2`（RGB 255,253,242，白色略一点黄，不是旧米黄 `#F4E9CC`）；细线线稿翻开的书，右侧书脊；一张独立书页从右页沿书脊向左翻起，左侧自由边向下垂 / 内卷并带平滑曲线，页面比例已收短；太阳是一条连续卷线螺旋，整体累计顺时针旋转 115°（70°+45°）；右下角签名 `Reid Duan`。书本 / 书脊 / 掀页为深绿系 `#23453D`，右页短横线 `#75978C`，太阳为 `#D89A3F` 左右（以 SVG 实际值为准）。主界面其他 CSS 白色未改，不是整个 UI 变暖白。
    - 签名由 Windows 字体 Segoe UI Semibold 转为矢量轮廓 path（`build-logs/signature-path-utf8.txt`），因为 MAUI / SkiaSharp 对 SVG `<text>` 会报 MAUI 异常（`System.MissingMethodException`：当前 SkiaSharp 中找不到 `SKTextBlobBuilder.AddPositionedRun` 所需的签名）；最终图标 SVG 中没有 `<text>`。`Resources/AppIcon/appicon.svg` 背景 `#FFFDF2`，`appiconfg.svg` 为图形 + 签名；`Resources/Splash/splash.svg` 同步为同款图形 + 签名；`Components/Shared/BrandMark.razor` 为同款图形但不带签名（小尺寸）；上述图标资源中原纯白填充均已改为浅暖白 `#FFFDF2`，主界面其他 CSS 白色未改；`MauiIcon Color` 与 `MauiSplashScreen Color` 均为 `#FFFDF2`，`MauiIcon` 设 `ForegroundScale="0.64"`，`MauiSplashScreen` 仍 `BaseSize="160,160"`；`previews/icon-preview-v3.png` 及 `-rounded` / `-circle` / `-square` 已同步新底色。
    - **Android 启动器**：最终采用自定义无 monochrome 自适应图标 + 全幅 PNG 回退。`AndroidManifest.xml` 的 `android:icon` 与 `android:roundIcon` 仍指向 `@mipmap/appicon_plain`；`app/ZhiYu/Platforms/Android/Resources/mipmap-anydpi-v26/appicon_plain.xml` 只含 background + foreground，没有 `<monochrome>`；`app/ZhiYu/Platforms/Android/Resources/mipmap-xxxhdpi/appicon_plain.png` 是 432 px 全幅浅暖白回退图（含签名，来自 `previews/icon-preview-v3-square.png`，不再是透明圆角方图）。最终 APK 的 application icon 为 `res/mipmap-anydpi-v26/appicon_plain.xml`，同时打包 `res/mipmap-xxxhdpi-v4/appicon_plain.png` 回退；APK 中仍有 MAUI 自动生成的 `appicon` / `appicon_round` 等资源，但未被 manifest 引用。旧式 PNG-only / 透明圆角方案只是中间迭代。[最终审计日志](../build-logs/v140-release-11-final-audit.log) 记录 `CUSTOM_ADAPTIVE_XML_HAS_MONOCHROME=False`、`FOREGROUND_SCALE=0.64`、`ICON_BACKGROUND_COLOR=#FFFDF2`、`BACKGROUND_CORNER=(255,253,242,255)`、`FALLBACK_CORNER=(255,253,242,255)`、`SVG_TEXT_ELEMENTS=0`、`SIGNATURE_VECTOR_PATH_PRESENT=True`、`BRANDMARK_BACKGROUND=#FFFDF2` 与安装版本 1.4.0 / 6。
    - **验证**：最终 Release-11 已安装到模拟器（1.4.0 / 6）。`ForegroundScale=0.64` 使书本、太阳和签名落入圆形自适应图标安全区，不再裁切；模拟器清空启动器数据后实测应用抽屉显示整块浅暖白圆形底、无主题色 / 蓝环，书 / 太阳 / 签名完整。应用抽屉图标见截图 17（`zhiyu-v140-17-icon-final.png`）与 780×780 近景截图 18（`zhiyu-v140-18-icon-final-closeup.png`，可见右下角 `Reid Duan` 签名）；最终 Release 护眼主题主页见截图 19（`zhiyu-v140-19-home-final.png`：页头 / 页脚为不带签名的最终品牌图形、BrandMark 背景 `#FFFDF2`，3 个知识库 / 15 条 / 0 已完成，最近对话空态）。截图 15 是旧图标中间态（米黄 `#F4E9CC`、实心暖橙圆太阳、翻开书），截图 16 是旧 Release-07 主页（旧品牌图形），均为历史，不是当前最终图标 / 主页。
    - 最终 Release-11 构建使用强制 Rebuild 的 Debug（`build-v140-debug-20.log`，0 警告 / 0 错误）与清理旧 obj 后全新 publish 的 Release（`build-v140-release-11.log`，退出 0，日志无警告/错误条目）。`build-v140-debug-17.log` / `build-v140-release-09.log` 是上一版纯白 + 旧式 PNG 的中间迭代；`build-v140-debug-18.log`（暖白但旧式 PNG）、`build-v140-debug-19.log`（自适应未缩放，内容被裁切）、`build-v140-release-10.log`（旧式 PNG 暖白）及更早的 `build-v140-debug-11.log` / `build-v140-release-07.log` 均为中间构建。最终 Release-11 未重跑 DeepSeek / Mock / 预设 API 测试 / 长书导入 / 16 对话平铺 E2E；release-06 的主题 / 平铺 / 预设 / 冷启动 E2E、release-04 的 UI 删除与页脚贴底、release-03 的 DeepSeek / Mock 核心回归结果仍有效。

## 验证摘要（Release v1.4.0）

- **被测对象**：最终 Release-11 APK，`versionName=1.4.0`、`versionCode=6`、`com.zhiyulabs.zhiyu`；大小与 SHA-256 见文首；`adb install -r` 成功，安装后显示 1.4.0 / 6。
- **构建**：Debug 构建强制 Rebuild，**0 警告 / 0 错误**（[build-v140-debug-20.log](../build-logs/build-v140-debug-20.log)，对应 `ForegroundScale=0.64` 的最终自适应图标）；Release 在清理旧 obj 后全新 publish 成功，退出 0，日志无警告/错误条目（[build-v140-release-11.log](../build-logs/build-v140-release-11.log)）。[最终审计日志](../build-logs/v140-release-11-final-audit.log) 记录最终 APK 大小 / SHA-256、application icon 为 `res/mipmap-anydpi-v26/appicon_plain.xml`、自定义 XML 只有 background + foreground、`CUSTOM_ADAPTIVE_XML_HAS_MONOCHROME=False`、`FOREGROUND_SCALE=0.64`、`ICON_BACKGROUND_COLOR=#FFFDF2`、`BRANDMARK_BACKGROUND=#FFFDF2` 与安装版本。
- **验证口径**：最终 Release-11 已安装到模拟器并完成主题 / 主页结构 / 页脚 / 空态对话的 smokes 与图标验证；未重跑全部 E2E。最终 Release-11 smoke 记录主页 `hasHero=false`、`hasDaily=false`、`hasContinue=false`，页脚「知屿 · 让学习有迹可循」与 `footerBottom=802`、`scrollBottom=828`、`gap=26`、`scrollHeight=clientHeight=779`；对话空态 `conversationLists=0` / `flatCards=0`、`groupSections=0`、`groupTitles=0`、`groups=0`、`intro=false`、`teacherEmpty=false`、`emptyState=true`、`sortText=false`，不能把空态当作分组；统计仍为 3 个知识库 / 15 条 / 0 已完成。启动后核对 `theme=eye`、`BrandMark` 背景 `#FFFDF2`。较早同代码路径的 [v140-release-09-coldstart-theme.log](../build-logs/v140-release-09-coldstart-theme.log) / [v140-release-09-state.log](../build-logs/v140-release-09-state.log) 仍可引用；刚 ready 的 `v140-release-09-coldstart.log` 只是瞬时 `theme=light`，不作为最终主题结果。release-06 复验的主题、全部对话平铺（16 张卡、0 分组）与普通文本预设（API 测试成功 205 ms 并保存）结果仍有效；四块 UI 删除与页脚贴底在 release-04 验证并保持有效。DeepSeek Mock / 真实 DeepSeek 核心回归在 release-03 同版本构建（后续只改主题、预设文本、平铺、AppShell 外观与图标品牌资源，未改 DeepSeek 解析或请求选项）上完成；AiCoreProbe **36 / 36** 覆盖三协议普通文本预设。核心探针、文档导入 / 粒度、长 PDF 与早期 JSON 预设校验在早期 v1.4.0 构建上完成。更早的 release-02 2.155 / 1.533 秒 Mock、18.826 / 19.191 秒真实 DeepSeek、release-01 的 18.007 / 14.825 秒、Debug 26.405 秒 / 15 条仅作补充。
- **最终图标与 Android 启动器验证（v3 + 签名，浅暖白 #FFFDF2）**：[zhiyu-v140-17-icon-final.png](../deliverables/screenshots/zhiyu-v140-17-icon-final.png) 为最终 Release-11 安装后 Android 应用抽屉截图（整块浅暖白 `#FFFDF2` 圆形底、无蓝环 / 主题色外环，线稿翻书、卷线太阳、极小 `Reid Duan` 签名可见）；[zhiyu-v140-18-icon-final-closeup.png](../deliverables/screenshots/zhiyu-v140-18-icon-final-closeup.png) 为 780×780 近景（浅暖白圆底，图形与签名完整在安全区）；[zhiyu-v140-19-home-final.png](../deliverables/screenshots/zhiyu-v140-19-home-final.png) 为最终 Release-11 护眼主题主页（页头 / 页脚 BrandMark 背景 `#FFFDF2`、不带签名的最终品牌图形，3 个知识库 / 15 条 / 0 已完成，最近对话空态）。`appicon.svg` / `appiconfg.svg` / `splash.svg` / `BrandMark.razor` 中所有原纯白填充均已改为浅暖白 `#FFFDF2`，主界面其他 CSS 白色未改；`appiconfg.svg` 为图形 + 签名，`splash.svg` 同步为同款图形 + 签名，`BrandMark.razor` 为同款图形但不带签名；`MauiIcon Color` 与 `MauiSplashScreen Color` 均为 `#FFFDF2`，`MauiIcon ForegroundScale="0.64"`，`MauiSplashScreen BaseSize="160,160"`。`AndroidManifest.xml` 的 `android:icon` / `android:roundIcon` 均为 `@mipmap/appicon_plain`；`mipmap-anydpi-v26/appicon_plain.xml` 自定义自适应图标只有 background + foreground、无 `<monochrome>`；`mipmap-xxxhdpi/appicon_plain.png` 为 432 px 全幅浅暖白回退图（含签名，来自 `previews/icon-preview-v3-square.png`，不再是透明圆角方图）；最终 APK 的 application icon 为 `res/mipmap-anydpi-v26/appicon_plain.xml`，同时打包回退 PNG；APK 中其余自动生成的 `appicon` / `appicon_round` 资源未被 manifest 引用。截图 15 / 16 为旧图标中间态 / 旧 Release-07 主页历史，不是当前最终图。
- **release-06 主题 / 平铺 / 普通文本预设 E2E（最终 Release 之前一轮；结果仍有效）**：[v140-release-06-flat-theme-preset.log](../build-logs/v140-release-06-flat-theme-preset.log) 验证主题按钮仅「浅色 / 护眼 / 深色」、护眼 `theme=eye`、`scheme=light`、`bg=rgb(237, 234, 217)`；对话 `groupSections=0`、`groupTitles=0`、`conversationLists=1`、`flatCards=16`、`listText=true`、`intro=false`、`teacherEmpty=false`；预设 hint 含 JSON 对象 + 普通文本；普通文本「请只依据所选书籍回答；如果没有资料就明确说明。」API 测试成功（205 ms）并保存成功。[v140-release-06-coldstart-theme.log](../build-logs/v140-release-06-coldstart-theme.log) 复验冷启动 `theme=eye`、按钮仍三项；[v140-release-06-flat-chat.log](../build-logs/v140-release-06-flat-chat.log) 复验 16 张卡、0 分组、文案「共 16 个对话 · 按最近更新排序」。该轮 E2E 时的测试快照为 9 个知识库 / 7,675 条、3 个模型、16 个对话 / 32 条消息、主题 `eye`；这只是当时测试数据，与最终 Release 当前验证快照（3 / 15 / 0 对话 / 0 模型）不同。
- **页脚贴底与四块 UI 删除（保持有效）**：[v140-release-04-footer-check.log](../build-logs/v140-release-04-footer-check.log) 记录 `.home-foot` 文本「知屿 · 让学习有迹可循」、`footerBottom=802`、`home-scroll bottom=828`、`gap=26`（底部 padding，视觉贴底）、`scrollHeight=clientHeight=779`（内容少时页脚也被推到最下面）。[v140-release-04-ui-removals.log](../build-logs/v140-release-04-ui-removals.log) 验证主页 hero / 今日一读 / 问问 AI / 继续学习均不存在、统计卡与最近对话保留，对话页引导卡 / 老师空态 / 引导文案 / 创建第一位老师均不存在，「我的老师」与「新建老师」保留。**该日志中的按书分组断言已在最终 Release 撤销**（`v140-groups-finish.log` 与 09 截图仅为历史；release-06 E2E 为 0 分组、平铺 16 张卡，最终 Release-11 的空态为 0 个对话）。
- **上一轮 UI 清理（我的页仍有效；旧预设提示已被 14 取代）**：「我的」页 `aboutCard=false`、`teamButton=false`、h2 只有 AI 模型 / 外观 / 数据与隐私、footer 为空；获取模型 / API 测试同排布局保留，但旧「JSON 对象」预设提示已被最终两种模式提示替换（[日志](../build-logs/v140-release-ui-cleanup.log)）。
- **核心探针**：`DocParserProbe` **38 / 38**（[日志](../build-logs/docparser-probe-v140.log)）；`AiCoreProbe` **36 / 36**（[日志](../build-logs/ai-core-probe-v140-textpreset.log)，新增普通文本 / 三协议 / 坏 JSON / 8,000 限制 / DeepSeek 组合；旧 23 项日志为历史）；`TeacherCoreProbe` **23 / 23**（[日志](../build-logs/teacher-core-probe-v140.log)）；Mock 协议探针 **28 / 28**（[日志](../build-logs/mock-protocols-probe-v140.log)）。
- **Release 文档导入 E2E**（早期 v1.4.0 构建）：2 页样例 PDF → 6 条；57 页真实 PDF → 171 条；同一 31,075 字节 TXT 按细 / 粗 / 自定义 200–400 → **14 / 4 / 28 条**（细默认 300–800；粗实际块长 1960–2986，尾块可低于 2200）（[日志](../build-logs/v140-doc-import.log)）。
- **Release 真实长 PDF E2E**（早期 v1.4.0 构建）：2,480 页中 2,479 个非空页，每页恰好 3 条，共 **7,437 条**，导入约 **42.809 秒**；未触发 20,000 条上限；随后 `zhiyu-state.json` 8,299,386 字节（当时 9 个知识库 / 7,675 条，含其他样例，不代表日常占用）（[日志](../build-logs/v140-longpdf-import.log)）。
- **同版本构建 DeepSeek Mock UI E2E（release-03；后续未改 DeepSeek 解析/请求选项）**：DeepSeek Mock 两个开关从 false→true；耗时 **2.087 秒、0 错误**；显示思考 28 字、2 条联网来源；普通 Mock 不显示按钮、不出现思考 / 联网来源，耗时 1.667 秒（[日志](../build-logs/v140-release-03-deepseek-chat.log)）。开关持久化已在早期构建核对：DeepSeek Mock 会话 thinking/search=true、reasoning=28 字、webSources=2；普通 Mock false/0/0（[日志](../build-logs/v140-release-deepseek-chat.log)）。
- **同版本构建真实 DeepSeek（经本机 bridge，release-03）**：首轮 **18.182 秒、0 错误**；显示完整「深度思考过程」、**24 条**联网来源，回答引用官方文档并说明 `tools:[{"type":"deepseek_web_search"}]`、thinking disabled/enabled 对应联网搜索/深度思考搜索（[日志](../build-logs/v140-release-03-real-deepseek.log)）。
- **同版本构建真实 DeepSeek 同一对话第二轮追问（release-03）**：**30.984 秒、0 错误**；助手消息从 1 条增到 2 条，显示思考过程与 **19 条去重后的联网来源**，回答继续依据官方文档解释 `tool_choice` 不能强制指定 `deepseek_web_search`，验证历史 `reasoning_content` 回传 + tools 多轮可用（[日志](../build-logs/v140-release-03-real-followup.log)）。
- **上一轮 / 更早中间构建补充验证**：上一轮 release-02 为 Mock 2.155 / 1.533 秒、真实 DeepSeek 18.826 秒 / 16 条与 19.191 秒 / 11 条；更早 release-01 为 18.007 秒 / 13 条与 14.825 秒 / 16 条；Debug 26.405 秒 / 15 条（未去重）。均仅作补充，不作最终 Release 主数字。
- **Release 预设校验与普通文本预设**：release-06（最终 Release 之前一轮）在 [v140-release-06-flat-theme-preset.log](../build-logs/v140-release-06-flat-theme-preset.log) 中保存普通文本「请只依据所选书籍回答；如果没有资料就明确说明。」并 API 测试成功（205 ms）；AiCoreProbe **36 / 36** 覆盖 JSON / 普通文本 / 三协议 / 坏 JSON / 8,000 限制 / DeepSeek 组合。早期 [v140-preset-validation.log](../build-logs/v140-preset-validation.log) 的 `{bad` 拒绝仅作历史 JSON 校验记录。最终 Release-11 没有模型配置，未重跑预设 API 测试。
- **最终设备状态（Release-11 当前验证快照）**：[v140-release-11-smoke.log](../build-logs/v140-release-11-smoke.log) 复验 3 个知识库 / 15 条 / 0 已完成、0 个对话空态与 `theme=eye`；较早同代码路径的 [v140-release-09-state.log](../build-logs/v140-release-09-state.log) 记录 0 个模型（没有可用模型配置，因此最终 Release 没有重跑预设 API 测试），主题初始 `light`、本机 smokes 后为 `eye`。这是最终安装验收所用模拟器当前的测试数据快照，不是产品数据丢失或用户数据丢失。**release-06 E2E 时的测试快照（历史证据）** 为 9 个知识库 / 7,675 条、3 个模型、16 个对话 / 32 条消息、主题 `eye`、全部对话平铺（0 分组），真实 DeepSeek 最新会话 4 条消息（两轮问答）；最终 Release-11 已安装 versionName 1.4.0 / versionCode 6。
- **测试同步**：`e2e-import-and-chat`、`e2e-v11-images`、`e2e-v12-models` 改用「新建对话」按钮；`e2e-v13-teachers` 的 T1 改为断言老师空态 / 创建第一位老师按钮已移除；`e2e-settings-and-management` 的 E7 断言关于 / 团队入口已移除。
- **真实 Key 扫描**：**0 命中**：最终源码包 **585** 个文件、APK 解包 **1,103** 个文件、交付目录 **62** 个文件；真实 Key 只在 bridge 进程内使用。
- **未做真实测试的服务**：Claude 与 Gemini 仍只用本地协议 / Mock；真实 DeepSeek 的结果也不构成对其他模型或服务的保证。真实 Key 只由 bridge 进程读取本机密钥文件，App 内只保存占位值。

## 截图

- [真实 DeepSeek 回答、两个开启的按钮、思考折叠（早期构建）](../deliverables/screenshots/zhiyu-v140-01-real-answer.png)
- [展开首轮 13 条联网来源（早期构建）](../deliverables/screenshots/zhiyu-v140-02-web-sources.png)
- [服务商 + 开放 API 预设（上一轮弹窗、旧预设提示；历史）](../deliverables/screenshots/zhiyu-v140-03-api-preset.png)
- [导入粒度：细 / 中 / 粗 / 自定义（导入页面）](../deliverables/screenshots/zhiyu-v140-04-import-granularity.png)
- [7,437 条 PDF、第 2 页上/中/下条目](../deliverables/screenshots/zhiyu-v140-05-pdf-three-bands.png)
- [精简后的模型弹窗：获取模型 → API 测试同一行（上一轮；旧预设提示，当前见 14）](../deliverables/screenshots/zhiyu-v140-06-api-cleanup.png)
- [我的页面：已无关于 / 团队 / 页脚（上一轮 UI 清理后，清理结果仍有效）](../deliverables/screenshots/zhiyu-v140-07-my-clean.png)
- [主页：上一轮 UI 清理后（当时仍有 hero 与继续学习，非当前最终主页）](../deliverables/screenshots/zhiyu-v140-08-home-clean.png)
- [全部对话按书籍分组（**已撤销，历史截图**；最终 Release 恢复平铺）](../deliverables/screenshots/zhiyu-v140-09-chat-groups.png)
- [主页：仅统计 + 最近对话（页脚尚未贴底）](../deliverables/screenshots/zhiyu-v140-10-home-minimal.png)
- [release-06 E2E 时的测试快照（历史证据，仍然有效）：主页统计 + 最近对话 + 页脚贴底](../deliverables/screenshots/zhiyu-v140-11-home-footer-bottom.png)
- [release-06 E2E 时的测试快照（历史证据，仍然有效）：护眼主题 + 浅色 / 护眼 / 深色三项按钮](../deliverables/screenshots/zhiyu-v140-12-eye-theme.png)
- [release-06 E2E 时的测试快照（历史证据，仍然有效）：全部对话平铺，共 16 个 · 按最近更新排序](../deliverables/screenshots/zhiyu-v140-13-flat-chat-list.png)
- [release-06 E2E 时的测试快照（历史证据，仍然有效）：普通文本预设，作为额外系统指令](../deliverables/screenshots/zhiyu-v140-14-plain-preset.png)
- [旧图标中间态（历史，非当前最终图标）：米黄底、实心暖橙圆太阳](../deliverables/screenshots/zhiyu-v140-15-icon-new.png)
- [旧 Release-07 主页（历史，非当前最终主页）：旧品牌图形与 9 个知识库 / 7,675 条](../deliverables/screenshots/zhiyu-v140-16-home-new-icon.png)
- [最终 Release-11 应用抽屉图标（当前最终）：整块浅暖白 `#FFFDF2` 圆形底、无蓝环 / 主题色外环，书、卷线太阳与极小 `Reid Duan` 签名可见](../deliverables/screenshots/zhiyu-v140-17-icon-final.png)
- [最终 Release-11 图标 780×780 近景：浅暖白圆底，图形与签名完整在安全区（当前最终）](../deliverables/screenshots/zhiyu-v140-18-icon-final-closeup.png)
- [最终 Release-11 护眼主题主页（当前最终）：BrandMark 背景 `#FFFDF2`、3 个知识库 / 15 条 / 0 已完成、最近对话空态](../deliverables/screenshots/zhiyu-v140-19-home-final.png)

> v1.4.0 共 **19 张编号截图**（01–19），均不含 API Key；[deliverables/screenshots](../deliverables/screenshots) 目录共 51 个文件，含历史版本截图，另有一张历史命名的 `zhiyu-v140-showcase-home.png`，不计入这 19 张编号。「DeepSeek 真实测试」为经本机 bridge 的真实 DeepSeek，「DeepSeek Mock 测试」「普通 Mock 测试」为本地模拟模型。**当前最终 Release-11 截图为 17（最终应用抽屉图标：整块浅暖白 `#FFFDF2` 圆形底、无蓝环 / 主题色外环）、18（图标 780×780 近景：浅暖白圆底，图形与 `Reid Duan` 签名完整在安全区）、19（最终 Release 护眼主题主页：BrandMark 背景 `#FFFDF2`、3 个知识库 / 15 条 / 0 已完成、最近对话空态）**；**11–14 是 release-06 E2E 快照，仍然有效，但不是最终 Release-11 安装验收的设备当前状态**：11 主页页脚贴底、12 护眼主题与三项按钮、13 平铺全部对话（16 个对话）、14 普通文本预设；15 是旧图标中间态（米黄 `#F4E9CC` 底、实心暖橙圆太阳），16 是旧 Release-07 主页，均为历史，不是当前最终图标 / 主页。01/02 来自早期构建（聊天消息界面未改）；03/06 为旧弹窗与旧预设提示；07 为上一轮「我的」页清理（清理结果仍有效）；04/05 为导入页面；08/10 为更早的主页中间态；**09 为已撤销的按书籍分组界面（历史，非当前功能）**。`launcher-current.png` 是旧图标对照。测试书与长 PDF 只用于本机验收，不随包分发。

## 升级注意

```powershell
adb install -r deliverables\ZhiYu-v1.4.0-android.apk
```

- **覆盖安装**：请使用相同签名。`schemaVersion=3` 不变，沿用既有升级路径；旧知识库、对话、老师、模型与外观设置不会因升级被清空。
- **界面变化（最终 Release）**：学习页只保留统计卡与最近对话（以及页头、页脚），不再显示「今日一读」、顶部 hero（含「问问 AI」）与「继续学习」；页脚固定在页面最底部、底部导航上方（内容少时也推到最下面）；对话页不再显示顶部引导卡与老师空态，使用右上角「＋（新建对话）」或「新建老师」；全部对话恢复单个列表平铺，顶部文案「共 N 个对话 · 按最近更新排序」，曾实现的按书分组已撤销；「我的」页不再提供「关于」与认识团队入口，以「数据与隐私」收尾；模型弹窗中「获取模型」与「API 测试」位于模型 ID 下方同一行（测试在右），预设提示更新为 JSON 对象 / 普通文本两种模式；主题改为浅色 / 护眼 / 深色（默认浅色，移除跟随系统；旧 system 迁移为 light）。
- **图标与启动页（v3 + 签名，浅暖白 #FFFDF2）**：桌面图标改为浅暖白 `#FFFDF2` 圆底（白色略一点黄，不是旧米黄 `#F4E9CC`）+ 细线线稿翻书（右侧书脊、沿书脊向左翻起的独立书页）+ 连续卷线螺旋太阳（累计顺时针 115°）+ 右下角 `Reid Duan` 签名；启动页与应用内品牌图形同步更新，小尺寸 `BrandMark` 不带签名；主界面其他 CSS 白色未改。Android 启动器由 manifest 指向 `@mipmap/appicon_plain`，最终使用自定义无 monochrome 自适应图标（`mipmap-anydpi-v26/appicon_plain.xml`，只有 background + foreground）+ `mipmap-xxxhdpi/appicon_plain.png` 432 px 全幅浅暖白回退图（含签名，来自 `previews/icon-preview-v3-square.png`）；`MauiIcon ForegroundScale="0.64"` 使图形与签名落入圆形安全区，不再裁切。`launcher-current.png` 是旧图标对照；当前图标以 `zhiyu-v140-17-icon-final.png`（及近景 `zhiyu-v140-18-icon-final-closeup.png`）为准，当前主页以 `zhiyu-v140-19-home-final.png` 为准。
- **旧库要重新导入才能用新能力**：v1.3.1 及更早版本导入的知识库不会自动重切。要使用 PDF 三带、新导入粒度或 20,000 条上限，请删除旧知识库（会从老师书单与对话快照移除）或新建知识库后重新导入原文件。v1.3.1 中按 6,000 条上限截断的书不会自动补全。
- **PDF 结构变化**：新导入的 PDF 每页最多 3 条（空白页跳过）；依赖「一页一条」的旧对话来源、老师书单不会自动变更，新导入后来源标题会显示「第 N 页（上）/（中）/（下）」。
- **DeepSeek 开关**：需模型被识别为 DeepSeek 且协议为 OpenAI 兼容；可在模型配置中显式选择服务商。开启「智能搜索」需要 `deepseek-flash`，知屿不会自动更换模型；联网搜索会增加耗时与 Token 费用，搜索是否发生由模型决定。未实现 `deepseek_read_url` 的 signature 多轮回传，若在预设中自行开启 `read_url`，不保证多轮网页上下文。
- **开放 API 预设**：JSON 对象（trim 后以 `{` 开头且能解析）合并进每次请求体，不要写入 `api_key` / `apiKey` / `key` / `authorization` / `headers` 或重复字段；普通文本（其他文本）作为额外系统指令注入 system 消息，不执行代码、不解析 URL、不写请求体、不读取密钥。空 / 纯空白无效，上限 8,000 字符；以 `{` 开头的坏 JSON 会被拒绝（提示普通文本不要以 `{` 开头）。普通文本仍只是提示词约束，不是硬安全边界；API 测试三协议也会注入。预设不是密钥。
- **数据与备份**：知识库 JSON 导出/导入仍只带走知识库；老师、对话、模型配置、服务商、开放 API 预设、Key 与图片不随导出迁移。单个 JSON 文件/文本上限 64 MB、每库 20,000 条。
- **测试书不分发**：v1.4.0 的长 PDF 与粒度测试文件仅本机 `.test-books/` / `.test-temp/` 使用，不进入 APK、源码包或 `deliverables/`。v1.3.1 的 APK 与源码包保留为历史交付。

## 已知限制（v1.4.0）

1. **真实模型覆盖**：真实服务只验证 DeepSeek（OpenAI 兼容，经本机 bridge，用户现有 Key）；与最终 Release 同一版本、主题/预设文本/平铺/图标调整前的 release-03 构建完成真实调用：DeepSeek 深度思考 + 智能搜索的同一对话两轮问答（首轮 18.182 秒、0 错误、24 条联网来源；第二轮追问 30.984 秒、0 错误、19 条去重后的联网来源）；后续只改主题、预设文本、平铺、AppShell 外观与图标品牌资源，未改 DeepSeek 解析/请求选项；AiCoreProbe **36 / 36** 覆盖三协议普通文本预设。最终 Release-11 完成安装、最终图标与启动器验证及主题 / 主页结构 smoke，未重跑 DeepSeek / Mock / 预设 API 测试 / 长书导入 / 16 对话平铺 E2E；这些结果来自 release-06 / release-04 / release-03 等较早且仍有效的构建。更早的 release-02 为 18.826 秒 / 16 条与 19.191 秒 / 11 条，release-01 为 18.007 秒 / 13 条与 14.825 秒 / 16 条，均仅作补充。DeepSeek Mock、普通 Mock、预设校验与协议探针为本地验证。Claude 与 Gemini 未使用真实 Anthropic / Google Key。
2. **设备覆盖**：仅在 Android 17（API 37）x86_64 模拟器 `CSharp_API37` 验证；未覆盖 Android 7–16、arm64 真机、平板、折叠屏、不同厂商 WebView 或 TalkBack。
3. **签名**：当前 APK 使用 Android Debug 证书，适合验收与内部使用；正式上架需使用自有发布密钥重新签名并完成合规流程。
4. **电子书与存储**：不支持 DRM/加密电子书（不进行解密或绕过）；扫描件或纯图片 PDF 无 OCR；EPUB 纯图片无正文会报错；PDF 中文空格清理存在小限制。长期保存的是已解析正文与引用（`KbEntry` 文本），不是原始电子书文件字节副本。当前限制为单文件 40 MB、单本最多 **20,000 条**、JSON 64 MB / 每库 20,000 条、解析阶段单条约 12,000 字截断、单条存储 20,000 字；**达到任一上限仍可能截断，不保证所有书都能完整导入**。早期 v1.4.0 构建上 2,480 页 PDF 导入 7,437 条约 42.8 秒，状态文件 8,299,386 字节（当时 7,675 条，含其他样例）；旧库需重新导入才能重切。
5. **书单老师边界**：每位老师最多 8 本书；删除书后老师可能为 0 本，需编辑补书；删除老师会将旧对话转为普通对话；没有跨对话 learner 长期记忆，没有本地模型 / embedding / OCR；老师设定只是提示词约束，不是硬安全边界，模型可能答错、忽略设定或引用不当。多书按书轮转配额在候选充足时两书各 3 条，候选不足或预算耗尽时由其他书补位；每个命中块连同前后各一块共最多约 3 块、老师资料总计约 12,000 字，不保证整本书进入上下文；引用摘录指向命中块。
6. **模型必须有 Key**：AI 对话、老师对话、图片对话、获取模型与 API 测试需要联网并使用用户自备模型；离线仅覆盖非 AI 的知识库、阅读、检索、编辑、导入导出、老师管理与本地数据功能；图片对话要求模型支持视觉输入。开放 API 预设的普通文本是额外系统指令，不执行代码、不解析 URL、不读取密钥，但仍只是提示词层面的约束，不是硬安全边界。
7. **仅本机存储**：没有云同步；换机请导出/导入知识库 JSON，老师、对话、模型、服务商、开放 API 预设、Key 与图片不随导出迁移。
8. **DeepSeek 联网搜索边界**：仅 OpenAI 兼容协议；联网工具要求 `deepseek-flash`；不自动更换模型，不支持模型由 API 400 提示；`deepseek_read_url` 的 signature 多轮回传未实现；搜索由模型自主决定，客户端不执行搜索；搜索结果、来源与费用不由知屿控制。UI 提示不是硬安全边界，模型仍可能出错或忽略指令。
9. **迁移验证边界**：v1.4.0 未改 schema（仍为 3）；本轮测试记录未包含迁移套件重跑，迁移路径沿用 v1.3.1 的 Release 验收；测试未直接读取系统安全存储核对旧 Key 的后台清理。Debug 本轮验证了构建并有一次 Debug DeepSeek 补充运行，但未重跑完整 Debug E2E。
10. **测试书版权与未覆盖项**：真实书与长 PDF 验收只覆盖本轮外部测试文件，不是对所有电子书的兼容性承诺；测试文件仅本机使用，来源仓库未见 LICENSE，不随包分发。未覆盖：真实 Claude / Gemini；Android 7–16 与 arm64 真机；TalkBack / 输入法；8 本大书同时进入老师书单的最坏延迟。

完整环境、方法、数据与复现命令见 [测试与验收报告](TEST-REPORT.md) 与 [长文测试报告](LONG-BOOK-TEST.md) 的 v1.4.0 章节。

---

# 历史发布说明：知屿 ZhiYu v1.3.1（归档）

> 以下为 v1.3.1 发布说明原文，保留作为历史记录。其中单本 6,000 条、PDF 每页一条、DocParser 32/32、TeacherCoreProbe 23/23、Mock 探针 21/21、真实 Key 扫描等均为 v1.3.1 当时结果，**不是 v1.4.0 当前结果**；v1.4.0 当前内容见文首。

- **发布日期**：2026-12-30
- **平台**：Android（`net11.0-android`）
- **应用名称**：知屿
- **包名**：`com.zhiyulabs.zhiyu`
- **版本**：v1.3.1（versionCode 5）
- **安装包**：[ZhiYu-v1.3.1-android.apk](../deliverables/ZhiYu-v1.3.1-android.apk)
- **大小**：33,944,121 字节（约 32.4 MB）
- **SHA-256**：`14AFE03C740B21184DD2F276114E89298B508CC8804BF95B4FF0392D1414EB4C`
- **签名**：APK Signature Scheme v2 / v3 验证通过；证书 `CN=Android Debug`（`O=Android, C=US`）。只适合安装验收，**不应直接上架应用商店**。
- **系统要求**：Android 7.0 及以上（minSdk 24，targetSdk 37）；ABI 为 `arm64-v8a`、`x86_64`
- **源码包**：[ZhiYu-v1.3.1-source.zip](../deliverables/ZhiYu-v1.3.1-source.zip)（大小与 SHA-256 以 `deliverables/SHA256SUMS.txt` 为准）
- **数据格式**：`schemaVersion=3`（与 v1.3.0 相同，无须新增迁移）

v1.3.1 的主题是「长书修复与真实书测试」。我们用从外部仓库本机下载的 7 个真实文件（TXT / EPUB / MOBI / PDF 四种《毛泽东选集》与《实践论、矛盾论》《毛泽东早期文稿》《毛泽东诗词》）做验收，发现并修复了 400 条截断、MOBI 哈希书名、老师只拿到 560 字命中块导致上下文不完整、多书检索名额被一本书挤占等问题；同时补齐了配套的 JSON 导入上限与测试工具。**真实测试书仅在本机 `.test-books/` 用于验收，不随 APK、源码包或交付包分发；来源仓库未见 LICENSE，本项目未获得再分发授权。**

## 本轮修复与改进

1. **长书全量导入：400 → 6,000 条**
   - 文档解析器、导入层与 JSON 备份的知识库单库上限统一为 **6,000 条**；TXT / EPUB / MOBI / PDF 在限制内完整导入，不再在 400 条处截断。
   - AppStore 文档导入上限从 500 条提高到 **6,000 条**。
   - 旧 v1.3.0 实测 TXT / EPUB / MOBI / PDF 均只导入前 400 条并提示省略；v1.3.1 中 589 / 673 / 557 / 2,479 条全部导入。
2. **JSON 导入上限配套放宽**
   - 单个 JSON 文件与粘贴文本上限从 3 MB 提高到 **64 MB**（文本约 6,400 万字符）。
   - 每个知识库的导入上限从 300 条提高到 **6,000 条**；单次最多 50 个知识库不变。
   - 单条正文仍为 **20,000 字**；文档单文件仍为 **40 MB**；解析阶段单条仍约 **12,000 字**截断。上限是边界，不是「所有书都能完整导入」的承诺。
   - JSON 超限提示同步改为「上限约 64 MB」，不再显示旧的 3 MB 文案；该修复已包含在最终 APK 中。
3. **MOBI 32 位哈希 / GUID 书名修复**
   - 不再把 `54d361e073144016b8585f2488b1b04c` 这类哈希 / GUID 当作书名；此类书名回退到上传文件名。
   - 真实 MOBI 文件现在显示《毛泽东选集·MOBI》，卡片与对话书单正确。
   - `DocParserProbe` 新增「MOBI：32 位哈希 / GUID 书名识别与文件名回退」，共 32 / 32 通过。
4. **老师检索补足上下文：相邻块扩展 + 12,000 字预算**
   - 每个命中块连同同条目的前后相邻块（共最多约 3 块）送给模型，引用摘录仍取命中块本身；老师资料预算从 6,000 字提高到 **12,000 字**。
   - 通用对话保持 topK 5 / 约 4,200 字，不扩展邻块。
   - 修复前真实模型只能看到 560 字的命中块，回答「《沁园春·雪》只有标题和时间，没有词句」并拒绝编造；启用相邻块与 12,000 字预算后，同一问题能逐句引用「北国风光，千里冰封，万里雪飘」「望长城内外，惟余莽莽」「大河上下，顿失滔滔」「山舞银蛇，原驰蜡象」「须晴日，看红装素裹」等词句，并给出 3 条来源。
   - `TeacherCoreProbe` 新增 A11「邻块扩展加入上下文、引用摘录仍取命中块」，最终含 A12 共 **23 / 23** 通过。
5. **多书检索改为按书轮转配额**
   - 检索的补位阶段不再按全局归一化分数直接补齐，而是**按书轮流取命中**：每轮每本书各取一条，书内仍按归一化得分、原始分与扫描顺序排序；候选不足或预算耗尽的书让出的名额由其他书继续补位。
   - 两本书 `topK=6` 且候选充足时各取 **3 条**，不再出现一本书拿 5 条、另一本只拿 1 条。真实两论老师最终引用为《实践论、矛盾论》**3 条** +《毛泽东早期文稿》**3 条**，并取到《实践论、矛盾论》第 **3、18、32** 页。
   - `TeacherCoreProbe` 新增 A12「两书轮转配额各 3 条」，最终 **23 / 23** 通过；通用对话仍为全局 topK 5，不按书配额。
6. **测试工具修复（不影响 App）**
   - `tools/android-picker.js` 兼容英文系统 Downloads、推送后 `touch` 与媒体扫描、旧排序缓存；`tools/restart-and-wait.js` 等待 `.bottom-nav` 就绪后再断言；仅用于测试验收。
7. **验收补齐**
   - Release 12 个 E2E 日志共 **101 PASS / 0 FAIL**；探针 **32 / 23 / 21**；真实 DeepSeek 读图套件 **9 条 PASS**（I1–I6、I9，含 I2b / I4b；2 + 2 = 4）与书单老师真实两问完成；长书 7 个文件导入与六位老师 Mock 提问完成。

## 长书导入：旧版 400 条与新版完整导入

| 文件 | 格式 | v1.3.0 对照 | v1.3.1 条数 |
| --- | --- | --- | --- |
| 实践论、矛盾论.pdf | PDF | 57 条 | **57 条** |
| 毛泽东早期文稿.txt | TXT | 98 条 | **98 条** |
| 毛泽东诗词.txt | TXT | 6 条 | **6 条** |
| 毛泽东选集·TXT.txt | TXT | 400 条，提示截断 | **589 条** |
| 毛泽东选集·EPUB.epub | EPUB | 400 条，提示截断 | **673 条** |
| 毛泽东选集·MOBI.mobi | MOBI | 400 条，且标题为哈希 | **557 条**，标题正确 |
| 毛泽东选集·PDF.pdf（2,480 页） | PDF | 400 条，只到第 401 页附近 | **2,479 条**，读到第 2,480 页版本信息 |

- 7 个文件共导入 **4,459 条**；加 3 个示例知识库 15 条后，最终 **10 个知识库 / 4,474 条**。所有导入 Toast 均无「已仅导入 / 截断」提示。
- 导入后状态为 `zhiyu-state.json` **25,104,516 字节（约 25.1 MB）**，6 位老师、2 个模型（Mock + DeepSeek 真实测试）、8 个对话。这是 4 种《选集》副本同时导入的**极端副本测试**，不代表日常占用。
- 「实践论、矛盾论.pdf」全文解析为 57 条；早期轮次两论老师只能看到第 3 页的一小段，最终按书轮转配额后取到第 **3、18、32** 页，能依据 [4] 等正文引用「实践—认识—再实践—再认识」等论述。最终回答仍说明比较只就所选材料而言、区分早期文稿的修身箴言与《实践论》的系统认识论，不把所选材料当作全文，也不把第 3 页编者文字冒充《实践论》原文。这是「诚实引用、不伪造」的正例。
- PDF 2,480 页在模拟器上首次导入约 **41 秒**（最终日志 41.223 秒）；其余文件约 0.8–1.5 秒，实践论、矛盾论 PDF 约 3.3 秒。首次导入长书请保持应用在前台。

## 真实书实测摘要（Release v1.3.1）

### 六位书单老师（本地 Mock，验证检索、书单与 UI）

| 老师 | 书单 | 问题 | 引用 | 耗时 | 错误 |
| --- | --- | --- | --- | --- | --- |
| 诗词老师 | 《毛泽东诗词》 | 《沁园春·雪》里写了哪些景物和人物？ | 5 条 | 2.587 秒 | 0 |
| 两论老师 | 《实践论、矛盾论》《毛泽东早期文稿》 | 比较两书在学习和实践问题上的看法 | 6 条（两书各 3） | 2.595 秒 | 0 |
| 选集·EPUB老师 | 《毛泽东选集》EPUB | 《论持久战》的主要观点是什么？ | 6 条 | 2.348 秒 | 0 |
| 选集·PDF老师 | 《毛泽东选集》PDF | 《论持久战》的主要观点是什么？ | 6 条 | 2.248 秒 | 0 |
| 选集·MOBI老师 | 《毛泽东选集·MOBI》 | 《论持久战》的主要观点是什么？ | 6 条 | 2.101 秒 | 0 |
| 选集·TXT老师 | 《毛泽东选集·TXT》 | 《论持久战》的主要观点是什么？ | 6 条 | 2.156 秒 | 0 |

- 6 位老师各新建独立对话，显式选择「书籍测试 Mock」模型（受控 Mock 统计），菜单、标题、教师 chip、书单引用正常，全部 0 错误，耗时约 2.1–2.6 秒。
- PDF 老师的来源出现在第 **368、369、386、442、505、798** 页等靠后页码，证明检索覆盖了 2,479 条导入结果而不只是前 400 条。
- Mock 回答文本是模板，仅用于验证检索、引用与界面；不代表真实内容质量。

### 真实 DeepSeek 两问（经本机 bridge）

- 环境：本机 `tools/deepseek-bridge.js`（OpenAI 兼容，端口 8788，模型 `deepseek-flash`）；App 内模型名「DeepSeek 真实测试」，只保存 `bridge-dummy-key` 占位值；真实 Key 只由 bridge 进程从本机密钥文件读取，不打印、不写入文档/日志/截图。
- **诗词老师**：「请根据书中的原文回答：《沁园春·雪》里写了哪些景物和人物？引用时请标出来源编号。」——**7.663 秒**，0 错误，3 条来源，逐句引用词句并解释注释，结尾按老师教学方式提出思考题。日志 [v131-mao-real-api.log](../build-logs/v131-mao-real-api.log)。
- **两论老师**：「请比较《实践论》和《毛泽东早期文稿》在学习和实践问题上的看法，说明两本书各自的侧重点，并标出来源编号。」——**15.844 秒**，0 错误，6 条来源（两书各 3）；引用《实践论、矛盾论》第 **3、18、32** 页，能依据 [4] 等正文讨论「实践—认识—再实践—再认识」。最终回答仍声明比较只就所选材料而言、区分早期文稿的修身箴言与《实践论》的系统认识论，不冒充全文。日志同上。
- **修复前对照**：邻块扩展前的真实模型回答「只出现了标题和写作时间，并没有收录这首词的词句」，拒绝编造（[mao-books-real-api.log](../build-logs/mao-books-real-api.log)）。同一问题在修复后可逐句引用，说明相邻块 + 12,000 字预算对真实模型有效。
- **补充证据**：最终 APK 上六位老师全部改用真实 DeepSeek 再跑一遍（[v131-mao-real-six-teachers.log](../build-logs/v131-mao-real-six-teachers.log)），全部 0 错误、引用 5/6/6/6/6/6、两论 3+3；该日志作为补充，不改变上表的受控 Mock 统计。
- 最终 8 个对话 = 6 个 Mock 真实书问题 + 2 个真实 DeepSeek 问题；每个对话 2 条消息，教师与书单快照正确。

### 截图

- [10 个知识库 / 4,474 条](../deliverables/screenshots/zhiyu-v131-01-books.png)
- [我的老师（六位真实书老师）与 8 个对话](../deliverables/screenshots/zhiyu-v131-02-teachers.png)
- [真实 DeepSeek 逐句引用《沁园春·雪》](../deliverables/screenshots/zhiyu-v131-03-real-answer.png)
- [展开真实回答的 3 条《毛泽东诗词》来源](../deliverables/screenshots/zhiyu-v131-04-real-sources.png)
- [PDF 老师《论持久战》来源第 369 / 386 / 442 / 505 / 798 页等](../deliverables/screenshots/zhiyu-v131-05-pdf-citations.png)

### 测试书来源与合规

- 来源仓库：`https://github.com/M0rtzz/Selected-Works-of-MaoTseTung`。本轮下载 7 个代表文件到本机 `.test-books/`，仅用于本机验收。
- 该仓库**未见 LICENSE**；本项目未获得其再分发授权。书文件不在 APK、源码包、`deliverables/` 或任何交付物中，文档只记录来源 URL、文件清单、字节数、哈希与本机测试结果。
- 报告仅引用极短词句作为功能证据，不整段复制书稿。

## 验收摘要

- **被测对象**：Release APK，`versionName=1.3.1`、`versionCode=5`、`com.zhiyulabs.zhiyu`；大小与 SHA-256 见文首。
- **Release E2E**：**12 个日志、101 条 PASS / 0 条 FAIL**。书单老师新功能 `e2e-v13-teachers` 14 条；11 个回归套件 87 条：模型 9、知识库 16、导入与对话 11、设置 7、持久化 3 + 5、文档导入 14、真实 DeepSeek 图片 9、图片持久化 10（前 3 + 后 7）、迁移 3。
- **真实 DeepSeek**：`v11-images` 9 PASS / 0 FAIL，读图回答 2 + 2 = 4，纯文本追问与来源折叠正常；`v11-persist` 前 3 / 后 7 PASS，只核对 `v11-images` 留下并保存的真实对话状态，不再请求模型；App 内只保存占位 Key。
- **探针**：`DocParserProbe` **32 / 32**（新增 MOBI 哈希/GUID 书名回退；超限用例更新为 6,000 条）；`TeacherCoreProbe` **23 / 23**（新增 A11 邻块扩展、A12 两书轮转各 3 条）；`mock-protocols-probe.js` **21 / 21**。
- **构建**：最终代码 Debug 构建 **0 警告 / 0 错误**（`build-v131-debug-02.log`）；最终 Release publish 成功并产出 APK（`build-v131-release-03.log`；`build-v131-release-01.log` / `02.log` 为中间构建，不作为最终证据）；APK v2 / v3 签名通过。
- **真实 Key 扫描**：最终源码包 413 个文件、APK 解包 1,101 个文件、交付目录 39 个文件均为 **0 命中**。
- **长书**：7 个文件 4,459 条，加示例 4,474 条；状态 25.1 MB；六位老师 Mock 提问 6 问全部 0 错误；真实 DeepSeek 两问 0 错误。
- **迁移**：`schemaVersion=3` 不变；Release 迁移套件 3 PASS / 0 FAIL；旧 v1/v2 状态升级、旧对话转通用、模型保留与重置均通过。
- **未做真实测试的服务**：Claude 与 Gemini 仍只用本地协议 Mock；真实 DeepSeek 的结果也不构成对其他模型/服务的保证。

完整环境、方法、T1–T14、回归、长书、真实 Key 安全与复现命令见 [测试与验收报告](TEST-REPORT.md)；逐文件数据、六位老师与两问全文证据见 [真实书籍长文测试报告](LONG-BOOK-TEST.md)。

## 升级注意

```powershell
adb install -r deliverables\ZhiYu-v1.3.1-android.apk
```

- **覆盖安装**：请使用相同签名。`schemaVersion=3` 不变；知识库、条目、学习进度、对话、老师与书单快照、用户自建模型、外观设置均保留，无需迁移。
- **重要：重新导入被截断的书**。v1.3.0 中已按 400 条导入的知识库只保存了前 400 条，升级不会自动补全；请删除旧知识库（注意会从老师书单与对话快照移除）或新建知识库后重新导入原文件。v1.3.0 中按 JSON 300 条 / 3 MB 限制被拒绝或截断的数据同理。
- **升级后新导入**：单个文档最多 6,000 条、40 MB；JSON 文件/文本 64 MB、每库 6,000 条；达到上限仍会提示截断。
- **老师会话行为变化**：多书检索按书轮转配额，两本书 topK=6 时各取 3 条（候选不足时其他书补位）；同一问题会带给模型命中块前后邻块，资料预算提高到 12,000 字；回答可能更长、更贴近上下文，也可能消耗更多上下文/费用。来源摘录仍取命中块；通用对话不变。
- **删除老师**：不删除对话，其旧对话保留为通用对话；老师从所有引用处消失，不可恢复。
- **修改老师书单**：只影响之后新建的对话；已有对话继续使用创建时的书单快照；切换 AI 不改变快照。
- **删除知识库**：会从老师书单与对话书单快照中移除；老师可能变成 0 本，需要编辑补书。
- **重置全部数据**：恢复 3 个示例知识库（15 条），清空学习进度、对话、图片、老师、书单快照、模型配置与所有已保存 Key；不可恢复。
- **备份**：知识库 JSON 导出/导入只带走知识库；老师、对话、模型配置、Key 与图片不在导出中。长书使 JSON 更大，导出/导入能力配套提高到 6,000 条 / 64 MB。
- 旧 v1.3.0 / v1.2.0 / v1.0.0 交付仍保留在 `deliverables/` 与 [archive-v1.0](../deliverables/archive-v1.0)，不作为当前下载入口。

## 已知限制

1. **真实模型覆盖**：v1.3.1 通过本机 bridge 使用用户现有 DeepSeek Key 完成真实读图与书单老师两问；Claude 与 Gemini 仅用本地协议 Mock 验证，未使用真实 Anthropic / Google Key。真实模型输出不保证稳定、完整或正确。
2. **设备覆盖**：仅在 Android 17（API 37）x86_64 模拟器 `CSharp_API37` 验证；未覆盖 Android 7–16、arm64 真机、平板、折叠屏、不同厂商 WebView 或 TalkBack。
3. **签名**：当前 APK 使用 Android Debug 证书，适合验收与内部使用；正式上架需使用自有发布密钥重新签名并完成合规流程。
4. **电子书与存储**：不支持 DRM/加密电子书（不进行解密或绕过）；扫描件或纯图片 PDF 无 OCR；EPUB 纯图片无正文会报错；PDF 中文空格清理存在小限制。长期保存的是**已解析正文与引用**（`KbEntry` 文本），**不是原始电子书文件字节副本**。限制为单文件 40 MB、单次最多 6,000 条、解析阶段单条约 12,000 字截断、单条存储 20,000 字 / 每库 6,000 条；**达到任一上限仍可能截断，不保证所有书都能完整导入**。长书首次导入可能耗时数十秒（本轮 2,480 页 PDF 约 41 秒），状态文件也会明显增大。
5. **书单老师边界**：每位老师最多 8 本书；删除书后老师可能为 0 本，需编辑补书；删除老师会将旧对话转为普通对话；没有跨对话 learner 长期记忆，没有本地模型 / embedding / OCR；老师设定只是提示词约束，不是硬安全边界，模型可能答错、忽略设定或引用不当。多书按书轮转配额在候选充足时两书各 3 条，但候选不足或预算耗尽时仍会由其他书补位；每个命中块连同前后各一块共最多约 3 块、老师资料总计约 12,000 字，不保证整本书进入上下文；引用摘录指向命中块。
6. **模型必须有 Key**：AI 对话、老师对话、图片对话、获取模型与 API 测试需要联网并使用用户自备模型；离线仅覆盖非 AI 的知识库、阅读、检索、编辑、导入导出、老师管理与本地数据功能；图片对话要求模型支持视觉输入。
7. **仅本机存储**：没有云同步；换机请导出/导入知识库 JSON，老师、对话、模型、Key 与图片不随导出迁移。
8. **迁移验证边界**：迁移测试验证状态清理与保留，未直接读取系统安全存储核对旧 Key 的后台清理；迁移验收只在 Release 运行并留存日志。Debug 本轮只验证构建，未单独运行 Debug E2E。
9. **测试书版权与分发**：真实书验收只覆盖 7 个外部文件，不是对所有电子书的兼容性承诺；`.test-books/` 仅本机使用，仓库未见 LICENSE，本项目不随包分发、不声称获得再分发授权。
10. **未覆盖项**：真实 Claude / Gemini；Android 7–16 与 arm64 真机；TalkBack / 输入法；8 本大书同时进入老师书单的最坏延迟。更细的未覆盖项见测试报告。

## v1.3.0 历史摘要

> 以下为 v1.3.0（versionCode 4）的历史内容摘要，不是 v1.3.1 的新亮点；当时当前版本为 v1.3.1。

- 主题「书单老师」：创建老师、绑定 1–8 本书、填写教学方式，从老师卡片开始独立新对话；对话级书单快照；每轮只带当前对话历史。
- 多书公平检索 `RetrieveScoped`：每个所选知识库独立切块与打分，有候选的书至少先得 1 条，再允许任何书拿第 2 条（v1.3.1 已把补位阶段改为按书轮转配额）；泛化问题对零命中但有内容的书保留代表片段；作用域严格限定在书单快照。
- 老师提示词分层：基础规则（依据原文、诚实说明、引用、防提示注入）在前，老师身份、书单、教学方式追加在后；教学方式不覆盖引用/诚实规则。
- 状态升级到 `schemaVersion=3`；旧 v1/v2 状态自动迁移；旧对话 `teacherId` 为空并按通用对话处理，不自动创建老师。
- 三步新建对话、老师卡片、编辑弹窗、老师/AI/书单 chip、快照差异提示、学习台老师会话元信息；0 个模型仍可管理老师。
- v1.3.0 验收：Release 9 个 E2E 日志 82 PASS / 0 FAIL（书单老师 14 + 回归 68）；TeacherCoreProbe 21 / 21；Mock 三协议探针 21 / 21；v1.2 的文档解析探针 31 / 31 当时未单独重跑。
- v1.3.0 界面截图中的「V13 Mock」为本地模拟模型，仅展示界面流程。

**更早版本**：v1.2 引入用户自建模型（OpenAI 兼容 / Claude / Gemini）、参考来源默认折叠、图片对话、EPUB 格式更正与 `schemaVersion=2`；v1.1 及以前为内置助手阶段，v1.0 已归档。细节见仓库历史文档与 `build-logs/`。

## 许可证与第三方

- 项目整体许可证：**GPL-3.0-only**；根目录 [LICENSE](../LICENSE) 为 GPLv3 全文。
- 第三方与开源说明：[THIRD-PARTY-NOTICES.md](../THIRD-PARTY-NOTICES.md)，包括 KindleUnpack（GPLv3，MOBI/AZW/AZW3 解析代码为其改写）、PdfPig 0.1.16（Apache-2.0）、.NET / MAUI 等组件、测试样例来源，以及书单老师的「设计参考说明」（Bowerbird MIT、ReadAny GPL-3.0-or-later，仅研究设计，不复制代码/提示词/资产，无隶属或背书关系）。
- 源码中保留第三方公告并随源码包提供：[app/ZhiYu/Services/Documents/THIRD-PARTY-NOTICES.md](../app/ZhiYu/Services/Documents/THIRD-PARTY-NOTICES.md)。
- **外部测试书不适用本项目许可**：来源仓库未见 LICENSE，本项目未获得再分发授权；书文件仅在本机 `.test-books/`，不随 APK、源码包或交付物分发。
- 本版本同时提供可安装 APK 与完整源码包；再分发或修改请遵守 GPLv3 与第三方许可证义务。

## 相关文档

- [README](../README.md)
- [用户指南](USER-GUIDE.md)
- [测试与验收报告](TEST-REPORT.md)
- [真实书籍长文测试报告](LONG-BOOK-TEST.md)
- [公司档案](../company/README.md)
- [截图目录](../deliverables/screenshots)

---

知屿科技（虚构）· 2026-12-30
