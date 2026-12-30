# 知屿 ZhiYu v1.4.0 测试与验收报告

- **报告日期 / 最终登记日期**：2026-12-31
- **被测对象**：Release APK，versionName `1.4.0`，versionCode `6`，包名 `com.zhiyulabs.zhiyu`
- **被测文件**：[ZhiYu-v1.4.0-android.apk](https://github.com/ReidDuan/ZhiYu/releases/download/v1.4.0/ZhiYu-v1.4.0-android.apk)
- **文件大小**：34,034,403 字节（约 32.5 MB）
- **SHA-256**：`763B0BEF3D3A59A908609BF25B45E98BD18949F8790D31439EF7534CF33BF9ED`
- **源码包**：[ZhiYu-v1.4.0-source.zip](https://github.com/ReidDuan/ZhiYu/releases/download/v1.4.0/ZhiYu-v1.4.0-source.zip)（由最终发布流程生成；大小与 SHA-256 以 `deliverables/SHA256SUMS.txt` 为准）
- **数据格式**：`schemaVersion=3`（与 v1.3.1 相同）
- **结论**：最终 Release-11 的 Debug 构建强制 Rebuild，**0 警告 / 0 错误**（`build-v140-debug-20.log`），Release 在清理旧 obj 后全新 publish 成功、退出 0、日志无警告/错误条目（`build-v140-release-11.log`），最终 APK 34,034,403 字节、SHA-256 与文首一致，`adb install -r` 成功并安装为 1.4.0 / 6。[最终审计日志](../build-logs/v140-release-11-final-audit.log) 记录 APK 大小 / SHA-256、application icon 为 `res/mipmap-anydpi-v26/appicon_plain.xml`、自定义 XML 只有 background + foreground 且无 monochrome、`FOREGROUND_SCALE=0.64`、`ICON_BACKGROUND_COLOR=#FFFDF2`、`BRANDMARK_BACKGROUND=#FFFDF2` 与安装版本。最终图标为用户最后确认的 v3 + `Reid Duan` 签名（浅暖白 `#FFFDF2` 底，白色略一点黄、不是旧米黄 `#F4E9CC`；细线线稿翻书、沿书脊向左翻起的独立书页、累计顺时针 115° 的连续卷线螺旋太阳）；应用抽屉截图 17 / 18 与护眼主题主页截图 19 均来自最终 Release-11。最终 Release-11 的 smoke 与启动后核对：主题按钮仅「浅色 / 护眼 / 深色」，护眼 `theme=eye`、`scheme=light`、`bg=rgb(237, 234, 217)`，启动后核对 `BrandMark` 背景 `#FFFDF2`；主页 `hasHero=false`、`hasDaily=false`、`hasContinue=false`，页脚「知屿 · 让学习有迹可循」、`footerBottom=802`、`scrollBottom=828`、`gap=26`、`scrollHeight=clientHeight=779`；当前测试快照对话为空态（0 个对话、0 个模型），`conversationLists=0` / `flatCards=0` 是空态而非分组，`groupSections=0`、`groupTitles=0`、`groups=0`、`emptyState=true`。最终 Release-11 当前验证快照为 3 个知识库 / 15 条 / 0 已完成 / 0 个对话 / 0 个模型，没有可用的模型配置，因此未重跑预设 API 测试。最终 Release-11 未重跑 DeepSeek / Mock / 长书导入 / 16 对话平铺 E2E；release-06 的主题、平铺（16 张卡、0 分组）与普通文本预设 E2E 结果仍有效：主题按钮三项、护眼 `theme=eye`、`scheme=light`、`bg=rgb(237, 234, 217)`，冷启动仍为 `eye`；对话 `groupSections=0`、`groupTitles=0`、`conversationLists=1`、`flatCards=16`、`listText=true`、`intro=false`、`teacherEmpty=false`，文案「共 16 个对话 · 按最近更新排序」；普通文本预设「请只依据所选书籍回答；如果没有资料就明确说明。」API 测试成功（205 ms）并保存。四块 UI 删除与页脚贴底在 release-04 验证并保持有效。与最终 Release 同一版本的 release-03 构建（之后仅改主题、预设文本、平铺、AppShell 外观与图标品牌资源，未改 DeepSeek 解析/请求选项）完成 DeepSeek / Mock 核心回归：Mock **2.087 秒、0 错误**（思考 28 字、2 条联网来源；普通 Mock 1.667 秒）；真实 DeepSeek 首轮 **18.182 秒、0 错误、24 条联网来源**，同对话第二轮 **30.984 秒、0 错误、19 条去重后的联网来源**（助手消息 1→2）。核心探针 `DocParserProbe` **38 / 38**、`AiCoreProbe` **36 / 36**（正式日志 `ai-core-probe-v140-textpreset.log`）、`TeacherCoreProbe` **23 / 23**、Mock 协议探针 **28 / 28**；文档导入 / 粒度、长 PDF 与早期 JSON 预设校验在早期 v1.4.0 构建上验证：2 页样例 PDF → 6 条、57 页真实 PDF → 171 条、同一 31,075 字节 TXT 按细 / 粗 / 自定义 200–400 → 14 / 4 / 28 条，长 PDF 2,480 页中 2,479 个非空页、每页恰好 3 条，共 **7,437 条**、约 **42.809 秒**，未触发 20,000 条上限。最终真实 Key 扫描为 **0 命中**：源码包 **585** 个文件、APK 解包 **1,103** 个文件、交付目录 **62** 个文件。

> **证据范围与构建口径**：本报告只把 v1.4.0 本轮实际生成、以通过或成功标记结束的日志计为当前证据，统一使用 `v140-*`、`build-v140-*` 与 `*-probe-v140.log`。最终 Release-11 由 `build-v140-release-11.log`（清理旧 obj 后全新 publish，退出 0，日志无警告/错误条目）与 `build-v140-debug-20.log`（强制 Rebuild，0 警告 / 0 错误）构建，最终 APK 34,034,403 字节、SHA-256 `763B0BEF…F9ED`；已安装到模拟器并完成主题、主页结构、页脚与空态对话 smokes、应用抽屉 / 主页截图（17 / 18 / 19）及图标审计（`v140-release-11-final-audit.log`），未重跑全部 E2E。`build-v140-debug-17.log` / `build-v140-release-09.log` 是上一版纯白 + 旧式 PNG 的中间迭代；`build-v140-debug-18.log`（暖白但旧式 PNG）、`build-v140-debug-19.log`（自适应未缩放，内容被裁切）、`build-v140-release-10.log`（旧式 PNG 暖白），以及更早的 `build-v140-debug-11.log` / `build-v140-release-07.log` 也只是旧图标中间构建。主题 / 平铺 / 普通文本预设 E2E 在 release-06（`build-v140-release-06.log`、34,038,329 字节、SHA-256 `DDEF8D18…070C`）上完成，结果仍有效；四块 UI 删除与页脚贴底由 `build-v140-release-04.log`（SHA-256 `1E1EE585…0FC5`）验证并保持有效。DeepSeek Mock / 真实 DeepSeek 核心回归日志来自 `build-v140-release-03.log`（SHA-256 `D5F52BFA…4E53`，之后只改主题、预设文本、平铺、AppShell 外观与图标品牌资源，未改 DeepSeek 解析/请求选项；AiCoreProbe 36/36 覆盖预设文本）。探针、文档导入 / 粒度、长 PDF 与早期 JSON 预设日志来自早期 v1.4.0 构建（`build-v140-release-01.log` 等，同一功能代码）。更早的 `release-02`（SHA-256 `1D76927B…C3514`）的 2.155 / 1.533 秒 Mock、18.826 / 19.191 秒真实 DeepSeek，以及 `release-01` 的 18.007 / 14.825 秒结果均仅作补充。`v131-*`、`v13-release-*`、`v12-*`、`v11-*` 等旧前缀日志属于 v1.3.1 / v1.3.0 / v1.2 历史记录，不充作 v1.4.0 结果；v1.3.1 的原文完整保留在文末历史附录。本轮不沿用旧版的通过数字。

## 1. 测试环境

| 项目 | 值 |
| --- | --- |
| 构建机 | Windows 本地工作区，普通终端权限 |
| .NET SDK | 11.0.101 |
| .NET MAUI | 11.0.0（`net11.0-android`） |
| JDK | Microsoft OpenJDK 21.0.13.1 |
| Android SDK | Platform 37.0 / Build-Tools 37.0.0 / Platform-Tools 37.0.1 |
| 模拟器 | `CSharp_API37`，Pixel 6，Android 17（API 37），x86_64，1080×2400，420 dpi |
| 应用配置 | label 知屿；minSdk 24，targetSdk 37；ABI `arm64-v8a`、`x86_64` |
| 运行环境 | Node.js（E2E、Mock、bridge）；.NET SDK 11（探针）；ADB |
| 测试方式 | WebView DevTools 协议（CDP）驱动真实页面 UI + 断言；ADB 启动/停止/重启应用；本机 Mock 8787；本机 DeepSeek bridge 8788；Release 用已 root 模拟器只读检查应用私有数据 |
| 真实模型 / 真实 Key | 仅 DeepSeek（OpenAI 兼容）：通过本机 bridge 使用用户现有 DeepSeek Key，模型 `deepseek-flash`。与最终 Release 同一版本、主题/预设文本/平铺/图标调整前的 release-03 构建完成真实调用：DeepSeek 深度思考 + 智能搜索的同一对话两轮问答（首轮 18.182 秒 / 24 条，第二轮追问 30.984 秒 / 19 条去重后的联网来源）；后续未改 DeepSeek 解析/请求选项，AiCoreProbe 36/36 覆盖预设文本。上一轮 release-02 为 18.826 秒 / 16 条与 19.191 秒 / 11 条，更早为 18.007 秒 / 13 条与 14.825 秒 / 16 条，均仅作补充。App 内只保存 `bridge-dummy-key` 占位值，真实 Key 只由 bridge 进程从本机密钥文件读取。更早的 Debug 真实 DeepSeek 运行（26.405 秒 / 15 条来源，未去重）仅作补充，不作为主数字 |
| 外部测试文件 | v1.4.0 的 57 页真实 PDF 与 2,480 页长 PDF 等来自外部测试书仓库，下载到本机 `.test-books/` / `.test-temp/` 仅用于验收；不随包分发，来源仓库未见 LICENSE |

> 构建、安装与 E2E 在普通终端权限下完成；受限沙箱无法调用 Android AAPT2 / MSBuild 命名管道。真实 Key 从未写入本报告、日志、截图或仓库；行文只记录 Key 的处理方式。

## 2. 构建与安装包检查

| 检查项 | 结果 | 证据 |
| --- | --- | --- |
| Debug 构建（最终代码，强制 Rebuild，`ForegroundScale=0.64` 最终自适应图标） | 通过，日志明确汇总 **0 警告 / 0 错误** | [build-v140-debug-20.log](../build-logs/build-v140-debug-20.log) |
| Release 构建（最终，清理旧 obj 后全新 publish） | publish 成功，退出 0；日志无警告/错误条目 | [build-v140-release-11.log](../build-logs/build-v140-release-11.log) |
| 图标中间迭代构建 | 不作最终构建证据：`debug-17` / `release-09` 为上一版纯白 + 旧式 PNG；`debug-18` 暖白但旧式 PNG；`debug-19` 自适应未缩放、内容被裁切；`release-10` 旧式 PNG 暖白；`debug-11` / `release-07` 为更早旧图标 | [debug-17](../build-logs/build-v140-debug-17.log) · [release-09](../build-logs/build-v140-release-09.log) · [debug-18](../build-logs/build-v140-debug-18.log) · [debug-19](../build-logs/build-v140-debug-19.log) · [release-10](../build-logs/build-v140-release-10.log) · [debug-11](../build-logs/build-v140-debug-11.log) · [release-07](../build-logs/build-v140-release-07.log) |
| 图标更新前一轮构建（主题 / 平铺 / 预设后） | 中间构建；release-06 主题 / 平铺 / 预设 E2E 结果仍有效 | [build-v140-debug-10.log](../build-logs/build-v140-debug-10.log) · [build-v140-release-06.log](../build-logs/build-v140-release-06.log) |
| 页脚贴底后、主题/平铺/预设调整前构建 | 中间构建；页脚与 UI 删除验证仍有效 | [build-v140-debug-08.log](../build-logs/build-v140-debug-08.log) · [build-v140-release-04.log](../build-logs/build-v140-release-04.log) |
| 分组版构建（页脚修复前） | 中间构建；DeepSeek / Mock 核心回归使用；按书分组已撤销 | [build-v140-debug-07.log](../build-logs/build-v140-debug-07.log) · [build-v140-release-03.log](../build-logs/build-v140-release-03.log) |
| 上一轮 UI 清理中间构建 | 中间构建，不作最终证据 | [build-v140-debug-04.log](../build-logs/build-v140-debug-04.log) · [build-v140-release-02.log](../build-logs/build-v140-release-02.log) |
| 更早 UI 清理前构建 | 中间构建；长 PDF / 文档导入 / 预设校验日志来自该构建 | [build-v140-debug-02.log](../build-logs/build-v140-debug-02.log) · [build-v140-release-01.log](../build-logs/build-v140-release-01.log) |
| 包名 / 版本 | `com.zhiyulabs.zhiyu`；安装后显示 versionName `1.4.0`、versionCode `6` | 安装与 E2E 记录 |
| 文件大小 / 哈希 | 34,034,403 字节；SHA-256 与文首一致 | 文件属性 / `Get-FileHash`；[最终审计日志](../build-logs/v140-release-11-final-audit.log) |
| 安装与启动 | `adb install -r` 成功；最终 Release-11 安装为 1.4.0 / 6；smoke 与图标验证在最终安装后完成 | 安装、[smoke](../build-logs/v140-release-11-smoke.log)、[最终审计](../build-logs/v140-release-11-final-audit.log) 与截图记录 |
| 最终应用图标 | 用户确认的 v3 + 签名 + 浅暖白 `#FFFDF2` 底：细线线稿翻书、沿书脊向左翻起的独立书页、累计顺时针 115° 的连续卷线螺旋太阳、右下角 `Reid Duan` 签名；应用抽屉截图 17 / 18 来自最终 Release-11 | [截图 17](../deliverables/screenshots/zhiyu-v140-17-icon-final.png) · [截图 18](../deliverables/screenshots/zhiyu-v140-18-icon-final-closeup.png) |
| 最终主页（Release-11） | 护眼主题；页头 / 页脚为不带签名的最终品牌图形、BrandMark 背景 `#FFFDF2`；3 个知识库 / 15 条 / 0 已完成，最近对话空态 | [截图 19](../deliverables/screenshots/zhiyu-v140-19-home-final.png) · [最终 smoke](../build-logs/v140-release-11-smoke.log) |
| 启动器资源审计 | manifest 的 `android:icon` / `android:roundIcon` 指向 `@mipmap/appicon_plain`；APK application icon 为 `res/mipmap-anydpi-v26/appicon_plain.xml`，同时打包 `res/mipmap-xxxhdpi-v4/appicon_plain.png` 回退；自定义 XML 只有 background + foreground，`CUSTOM_ADAPTIVE_XML_HAS_MONOCHROME=False`、`FOREGROUND_SCALE=0.64`、`ICON_BACKGROUND_COLOR=#FFFDF2`、`BACKGROUND_CORNER=(255,253,242,255)`、`FALLBACK_CORNER=(255,253,242,255)`、`SVG_TEXT_ELEMENTS=0`、`SIGNATURE_VECTOR_PATH_PRESENT=True`、`BRANDMARK_BACKGROUND=#FFFDF2` | [最终审计日志](../build-logs/v140-release-11-final-audit.log) |
| 签名 | 沿用 Android Debug 证书（`-p:AndroidKeyStore=false` 的验收签名方式） | 交付包与既有构建配置 |

> Release 包由 Android Debug 证书签名；该包适合验收，**不应直接上架应用商店**。正式发布请配置自有发布密钥重新签名并完成商店合规流程。v1.3.1 的签名验证记录作为历史保留在附录。

## 3. 本轮测试工具与脚本改动

- [tests/AiCoreProbe](../tests/AiCoreProbe)：由 **23 项扩展到 36 项**（正式日志 `ai-core-probe-v140-textpreset.log`），覆盖请求体基础字段、DeepSeek `thinking` / `tools` 开关、JSON 预设合并与不可覆盖字段 / 顶层密钥 Header 拒绝 / 重复键 / 8,000 限制、普通文本预设作为额外系统指令（OpenAI / Claude / Gemini、TestConnection、坏 JSON、含 API Key 字样不拦截、DeepSeek 组合）、非 DeepSeek 与旧签名兼容、多模态消息共存，以及 Mock SSE / 非流式回退解析。结果 **36 / 36**。
- [tools/mock-openai-server.js](../tools/mock-openai-server.js)：支持 DeepSeek Mock 模式。仅当模型为 `deepseek*`，或请求带 `thinking` / `deepseek_web_search` 时启用；旧 `zhiyu-mock` 行为不变。日志仍只记录 protocol / model / stream / refs / test / images / status / DeepSeek mode 等非敏感字段。
- [tests/mock-protocols-probe.js](../tests/mock-protocols-probe.js)：扩展为 **28 项**，新增 DeepSeek 流式/非流式、纯思考、纯搜索、搜索关闭、触发条件、非 DeepSeek 旧行为不变、日志脱敏等用例；Claude / Gemini 原有协议用例保留。结果 28 / 28。
- [tests/DocParserProbe](../tests/DocParserProbe)：**38 / 38**，新增 PDF 每页上/中/下三带、英文词间距、1–2 字页单条、单带 >8,000 字续拆、导入粒度预设/自定义校验、TXT fine/medium/coarse/custom 切块对比、EPUB/MOBI 章节按粒度拆分等用例；原有格式、错误、DRM、损坏文件与真实样例用例保留。
- **v1.4.0 UI E2E 脚本**：文档导入、长 PDF 导入、UI 清理 / 删除、页脚贴底校验、主题 / 平铺 / 普通文本预设、DeepSeek Mock/真实对话由本机 `.test-temp/` 下的临时脚本驱动（`import-v140-docs.js`、`import-v140-longpdf.js`、`v140-ui-cleanup.js`、`v140-ui-removals.js`、`v140-footer-check.js`、`v140-deepseek-chat.js`、`v140-real-deepseek.js`、`v140-real-followup.js`、`v140-preset-validation.js` 等；`v140-groups.js` / `v140-groups-finish.js` 仅用于已撤销的分组中间构建），**不随源码包**；原始日志保留在 `build-logs/`，本报告据日志登记。
- **release-06（最终 Release 之前一轮；结果仍有效）主题 / 平铺 / 普通文本预设验证**：`v140-release-06-flat-theme-preset.log` 断言主题按钮仅「浅色 / 护眼 / 深色」、护眼 `theme=eye`、`scheme=light`、`bg=rgb(237, 234, 217)`；对话 `groupSections=0`、`groupTitles=0`、`conversationLists=1`、`flatCards=16`、`listText=true`、`intro=false`、`teacherEmpty=false`；预设 hint 含 JSON 对象 + 普通文本；普通文本「请只依据所选书籍回答；如果没有资料就明确说明。」API 测试成功（205 ms）并保存。`v140-release-06-coldstart-theme.log` 复验冷启动 `theme=eye`，按钮仍三项；`v140-release-06-flat-chat.log` 复验 16 张卡、0 分组、文案「共 16 个对话 · 按最近更新排序」。该轮 E2E 时的测试快照为 9 个知识库 / 7,675 条、3 个模型、16 个对话 / 32 条消息、主题 `eye`，只作历史证据，与最终 Release 当前验证快照（3 / 15 / 0 对话 / 0 模型）不同。
- **最终 Release-11 安装后 smoke 与图标 / 启动器验证（v3 + 签名，浅暖白底）**：[v140-release-11-smoke.log](../build-logs/v140-release-11-smoke.log) 记录主题按钮仅「浅色 / 护眼 / 深色」、护眼 `theme=eye`、`scheme=light`、`bg=rgb(237, 234, 217)`，对话 `groupSections=0`、`groupTitles=0`、`groups=0`、`intro=false`、`teacherEmpty=false`、`emptyState=true`、`conversationLists=0` / `flatCards=0` 是当前测试快照无对话记录的空态、不是分组，页脚「知屿 · 让学习有迹可循」、`footerBottom=802`、`scrollBottom=828`、`gap=26`、`scrollHeight=clientHeight=779`，主页 `hasHero=false`、`hasDaily=false`、`hasContinue=false`，统计 3 个知识库 / 15 条 / 0 已完成；启动后核对 `theme=eye`、`BrandMark` 背景 `#FFFDF2`。较早同代码路径的 [v140-release-09-app-ready.log](../build-logs/v140-release-09-app-ready.log)、[v140-release-09-coldstart-theme.log](../build-logs/v140-release-09-coldstart-theme.log)、[v140-release-09-state.log](../build-logs/v140-release-09-state.log) 仍可引用：app-ready 记录首次启动 ready / home footer / nav，coldstart-theme 记录重启后 `theme=eye`、按钮三项，state 记录 3 个知识库 / 15 条 / 0 已完成、0 个对话、0 个模型，主题初始 `light`、smokes 后 `eye`（刚 ready 的 `v140-release-09-coldstart.log` 只是瞬时 `theme=light`，不作主题验证）。图标为用户确认的 v3 + `Reid Duan` 签名：图标白色部分 `#FFFDF2`（RGB 255,253,242，白色略一点黄，不是旧米黄 `#F4E9CC`）、细线线稿翻书、从右页沿书脊向左翻起且自由边下垂 / 内卷的独立书页、连续卷线螺旋太阳（累计顺时针 115°）；签名由 Segoe UI Semibold 转矢量轮廓 path（`build-logs/signature-path-utf8.txt`），图标 SVG 无 `<text>`。`AndroidManifest.xml` 的 `android:icon` / `android:roundIcon` 均为 `@mipmap/appicon_plain`；最终采用自定义无 monochrome 自适应图标：`mipmap-anydpi-v26/appicon_plain.xml` 只有 background + foreground、没有 `<monochrome>`，`mipmap-xxxhdpi/appicon_plain.png` 为 432 px 全幅浅暖白回退图（含签名，来自 `previews/icon-preview-v3-square.png`，不再是透明圆角方图）；最终 APK 的 application icon 为 `res/mipmap-anydpi-v26/appicon_plain.xml`，同时打包 `res/mipmap-xxxhdpi-v4/appicon_plain.png` 回退，APK 中仍有 MAUI 自动生成的 `appicon` / `appicon_round` 等资源但未被 manifest 引用；`MauiIcon ForegroundScale="0.64"` 使内容落入安全区；见 [最终审计日志](../build-logs/v140-release-11-final-audit.log)。[截图 17](../deliverables/screenshots/zhiyu-v140-17-icon-final.png) / [18](../deliverables/screenshots/zhiyu-v140-18-icon-final-closeup.png) 为最终 Release-11 应用抽屉图标（整块浅暖白圆底、无蓝环）与 780×780 近景，[截图 19](../deliverables/screenshots/zhiyu-v140-19-home-final.png) 为最终 Release-11 护眼主题主页（BrandMark 背景 `#FFFDF2`）。[截图 15](../deliverables/screenshots/zhiyu-v140-15-icon-new.png) 是旧图标中间态（米黄 `#F4E9CC`、实心暖橙圆太阳），[截图 16](../deliverables/screenshots/zhiyu-v140-16-home-new-icon.png) 是旧 Release-07 主页，均为历史。最终 Release-11 未重跑主题 / 平铺 / 预设 / 冷启动 E2E（UI smoke 除外）/ DeepSeek / Mock / 长书导入；release-06 / release-03 的完整结果仍有效。
- **四块 UI 删除与页脚贴底（保持有效）**：`v140-release-04-ui-removals.log` 断言主页 hero / 今日一读 / 问问 AI hero / 继续学习均不存在、统计卡与最近对话仍在；对话页引导卡 / 老师空态 / 引导文案 / 创建第一位老师按钮均不存在，「我的老师」与「新建老师」仍在。**该日志中的按书分组断言已在最终 Release 撤销**（`v140-groups-finish.log`、`09-chat-groups.png` 仅为已撤销的历史）。`v140-release-04-footer-check.log` 记录 `.home-foot` 文本「知屿 · 让学习有迹可循」、`footerBottom=802`、`home-scroll bottom=828`、`gap=26`、`scrollHeight=clientHeight=779`。测试已同步：`e2e-import-and-chat`、`e2e-v11-images`、`e2e-v12-models` 改用「新建对话」按钮；`e2e-v13-teachers` 的 T1 改为断言老师空态 / 创建第一位老师按钮已移除；`e2e-settings-and-management.js` 的 E7 断言 About / 团队入口已移除。上一轮 UI 清理（我的页）由 `v140-release-ui-cleanup.log` 记录；旧预设提示已被最终 Release 的两种模式提示替换。

## 4. 核心探针结果（v1.4.0；早期构建上的功能验证）

| 探针 | 结果 | 日志 | 覆盖要点 |
| --- | --- | --- | --- |
| `DocParserProbe` | **38 / 38** | [docparser-probe-v140.log](../build-logs/docparser-probe-v140.log) | PDF 上/中/下三带、空页/短页/超长带、导入粒度、TXT/EPUB/MOBI 切块、旧格式与错误矩阵 |
| `AiCoreProbe` | **36 / 36** | [ai-core-probe-v140-textpreset.log](../build-logs/ai-core-probe-v140-textpreset.log) | JSON 预设在三协议的合并/校验/拒绝、普通文本作为额外系统指令（含 TestConnection、坏 JSON、8,000 限制、DeepSeek 组合）、旧签名兼容、SSE 解析；旧 23 项日志为历史 |
| `TeacherCoreProbe` | **23 / 23** | [teacher-core-probe-v140.log](../build-logs/teacher-core-probe-v140.log) | 多书检索、邻块扩展、轮转配额、老师提示词与状态 |
| Mock 协议探针 | **28 / 28** | [mock-protocols-probe-v140.log](../build-logs/mock-protocols-probe-v140.log) | OpenAI / Claude / Gemini 三协议 + DeepSeek Mock 模式与日志脱敏 |

> `TeacherCoreProbe` 在 v1.4.0 未新增用例，本轮重新运行 23 / 23，确认无回归。`AiCoreProbe` 的 **36 项**（正式日志 `ai-core-probe-v140-textpreset.log`；旧 23 项日志仅作历史）与 `mock-protocols-probe` 的 28 项是本地协议/Mock 验证，不调用真实模型，不代表真实厂商服务行为。

## 5. Release 文档导入与导入粒度 E2E（早期 v1.4.0 构建）

日志：[v140-doc-import.log](../build-logs/v140-doc-import.log)，结束标记 `V140_DOC_IMPORT_OK count=5`。

| 文件 | 选择粒度 | 结果 | 耗时 | 说明 |
| --- | --- | ---: | ---: | --- |
| v140-pdf-sample.pdf（2 页样例） | 固定（PDF） | **6 条** | 1.758 秒 | 每页上/中/下各 1 条 |
| v140-pdf-real.pdf（57 页真实 PDF） | 固定（PDF） | **171 条** | 2.340 秒 | 57 × 3；PDF 忽略粒度选项 |
| 同一 31,075 字节 TXT | 细（默认 300–800） | **14 条** | 0.841 秒 | 默认粒度 |
| 同一 31,075 字节 TXT | 粗（2200–3000） | **4 条** | 0.853 秒 | 实际块长 1960–2986，尾块可低于 2200 |
| 同一 31,075 字节 TXT | 自定义 200–400 | **28 条** | 0.830 秒 | 自定义范围生效 |

- 5 个文件均 PASS，Toast 只显示实际导入条数，无「已仅导入 / 截断」提示；`COUNTS` 行与卡片条数一致（`v140-pdf-real.pdf` 的计数在 `COUNTS` 行为 null，但 Toast 与卡片均为 171 条，汇总计数含 171）。
- 日志中即使 UI 仍选中「细 300–800 字/条」，两个 PDF 也分别得到 6 条与 171 条，直接证明 **PDF 忽略导入粒度、固定每页三带**。
- 粒度为预设映射：细 → 300–800、中 → 800–1600、粗 → 2200–3000、自定义 100–8000（最小≤最大）；粗粒度按段落/句读尽量贴近目标长度，尾块可低于 2200，因此不能说每条都落在 2200–3000 区间。

## 6. Release 真实长 PDF E2E（早期 v1.4.0 构建）

日志：[v140-longpdf-import.log](../build-logs/v140-longpdf-import.log)。

| 指标 | 结果 |
| --- | --- |
| 文件 | 2,480 页真实 PDF（《毛泽东选集》PDF 测试文件，仅本机验收） |
| 非空页 | 2,479 页（第 1 页无正文） |
| 条目 | 每页恰好 3 条，共 **7,437 条** |
| 耗时 | **42.809 秒**（日志 `elapsed=42809` ms） |
| 上限 | 未触发 20,000 条上限 |
| 导入后状态 | `zhiyu-state.json` **8,299,386 字节**（当时 9 个知识库 / 7,675 条，含其他样例；不代表日常占用） |

- 导入 Toast：「已从 PDF 文档 导入《毛泽东选集》：7437 条学习笔记」。
- 条目标题与顺序证据：[v140-current3.log](../build-logs/v140-current3.log) 显示知识库共 7,437 条，前几条为「第 2 页（上）全世界无产者」「第 2 页（中），联合起来！」「第 2 页（下）2/2480」「第 3 页（上）3/」；与 [截图](../deliverables/screenshots/zhiyu-v140-05-pdf-three-bands.png) 一致。第 1 页无正文被跳过，符合「空白页跳过」。
- 状态文件在导入长 PDF 后明显增大；8,299,386 字节是当时含多个样例知识库的测试状态，不是日常占用基准，也不是 v1.3.1 的 25.1 MB 极端副本状态。

## 7. release-06 主题、平铺与普通文本预设 E2E（含 DeepSeek Mock 与 UI / 页脚验证）

### 7.1 release-06 主题 / 平铺 / 普通文本预设 E2E（最终 Release 之前一轮；结果仍有效）

日志：[v140-release-06-flat-theme-preset.log](../build-logs/v140-release-06-flat-theme-preset.log)、[v140-release-06-coldstart-theme.log](../build-logs/v140-release-06-coldstart-theme.log)、[v140-release-06-flat-chat.log](../build-logs/v140-release-06-flat-chat.log)。

> 最终 Release 在 release-06 之后继续修复图标 / 启动页 / Android 启动器资源，不改主题、对话列表、预设逻辑或 AppShell；本节 E2E 结果仍有效，但最终 Release 本身未重跑这些 E2E，只重跑了最终 smokes。

| 对象 | 断言与结果 |
| --- | --- |
| 主题 | 按钮仅「浅色」「护眼」「深色」；护眼 `theme=eye`、`scheme=light`、`bg=rgb(237, 234, 217)`；强制停止后冷启动仍 `theme=eye`、按钮仍三项 |
| 对话列表 | `groupSections=0`、`groupTitles=0`、`conversationLists=1`、`flatCards=16`、`listText=true`、`intro=false`、`teacherEmpty=false`；[v140-release-06-flat-chat.log](../build-logs/v140-release-06-flat-chat.log) 复验 `cards=16`、`groups=0`、正文「共 16 个对话 · 按最近更新排序」 |
| 开放 API 预设 | hint「可填 JSON 对象（合并进请求体）或普通文本（作为额外系统指令）；勿写 API Key/Header。」；普通文本「请只依据所选书籍回答；如果没有资料就明确说明。」API 测试成功（205 ms）、保存成功 |

- 主题实现：`app.css` 新增 `:root[data-theme="eye"]` 整套变量（暖米黄纸底 + 淡绿墨色）；`app.js` 不再跟随系统，`eye` 使用 `colorScheme light`；AppShell 在 `Initialize` 后补 `ApplyAppearance`，修复冷启动覆盖已保存主题。移除「跟随系统」，默认浅色，旧 `system` 迁移为 `light`。
- 预设实现：JSON 对象（trim 以 `{` 开头且能解析）继续合并请求体，保留核心字段保护、DeepSeek `thinking` / `tools` 覆盖、顶层密钥 / Header 禁止与重复键拒绝；普通文本作为额外系统指令注入 system（OpenAI / Claude / Gemini），位于对话前，不执行代码、不解析 URL、不写请求体、不读取密钥；空 / 纯空白无效、上限 8,000 字符；以 `{` 开头的坏 JSON 仍拒绝并提示普通文本不要以 `{` 开头。TestConnection 三协议同样注入。
- **按书籍分组已在最终 Release 撤销**：最终 Release 的功能为单个 `.conversation-list` 平铺全部对话，`conv-group` / `ConversationGroups` 删除；release-06 E2E 时为 0 分组、16 张卡，最终 Release 当前测试快照为空态 0 个对话。`09-chat-groups.png`、`v140-groups-finish.log` 仅作已撤销的历史记录。

### 7.2 同版本构建 DeepSeek Mock UI E2E（release-03）

日志：[v140-release-03-deepseek-chat.log](../build-logs/v140-release-03-deepseek-chat.log)（之后仅改主题、预设文本、平铺、AppShell 外观与图标品牌资源，未改 DeepSeek 解析 / 请求选项）。

| 对象 | 结果 |
| --- | --- |
| DeepSeek Mock 测试 | 两个开关从 false→true；耗时 **2.087 秒**；0 错误；显示思考 **28 字**、**2 条**联网来源 |
| 普通 Mock 测试 | 不显示两个按钮；不出现思考 / 联网来源；耗时 1.667 秒；0 错误 |

- 两个开关标签为「深度思考」「智能搜索」；联网来源与本地「参考来源」分开渲染。Mock 回答为模板，仅验证开关、请求字段、解析与界面，不代表真实联网内容质量。

### 7.3 页脚贴底与四块 UI 删除验证（release-04；分组断言已撤销）

日志：[v140-release-04-ui-removals.log](../build-logs/v140-release-04-ui-removals.log)、[v140-release-04-footer-check.log](../build-logs/v140-release-04-footer-check.log)。

| 页面 / 对象 | 断言与结果 |
| --- | --- |
| 主页 | `h1=null`；`hero=false`、`daily=false`、`askAiHero=false`、`continueLearning=false`、`continueSub=false`；`statRow=true`、`recent=true`（页头、统计卡、最近对话、页脚保留） |
| 对话页 | `introCard=false`、`teacherEmpty=false`、`introPhrase=false`、`createFirstTeacher=false`；`teacherSection=true`、`newTeacherButton=true` |
| 页脚贴底 | `.home-foot` 文本「知屿 · 让学习有迹可循」；`footerBottom=802`、`home-scroll bottom=828`、`gap=26`（底部 padding，视觉贴底）；`scrollHeight=clientHeight=779`（内容少时页脚也被推到最下面） |

- 删除项仍保持：主页 `.hero-card` 与「继续学习」section；对话页 `.chat-intro-card`、`.teacher-empty` 与残余引导。保留 header、统计卡、最近对话、页脚；对话页头、新建对话＋、「我的老师」、新建老师、有老师时的老师卡片 / 新对话 / 编辑。
- 该 release-04 日志中的按书分组断言（`v140-pdf-real` 5 / 合并 11）是中间构建结果，**已被最终 Release 撤销**；不把分组当作当前功能。

### 7.4 上一轮 / 更早中间构建补充（不作主数字）

- **上一轮 UI 清理（release-02）**：[v140-release-ui-cleanup.log](../build-logs/v140-release-ui-cleanup.log) 验证「我的」页 `aboutCard=false`、`teamButton=false`、h2 只有 AI 模型 / 外观 / 数据与隐私、footer 为空；当时的模型弹窗 `testRightOfFetch=true`、`sameRow=true`、`oldTestRowPresent=false`，提示为旧「JSON 对象」文案（已被最终两种模式提示替换）。该轮主页仍保留 hero 与继续学习（`08` 截图），后续删除。
- **上一轮 DeepSeek Mock（release-02）**：[v140-release-02-deepseek-chat.log](../build-logs/v140-release-02-deepseek-chat.log) 为 DeepSeek Mock 2.155 秒 / 普通 Mock 1.533 秒；更早 [v140-release-deepseek-chat.log](../build-logs/v140-release-deepseek-chat.log) 为 2.538 秒 / 1.617 秒，并核对状态持久化：DeepSeek Mock 会话 `thinking=true`、`search=true`、`reasoning=28 字`、`webSources=2`；普通 Mock 会话 `false / 0 / 0`。

### 7.5 最终 Release-11 应用图标、Android 启动器与安装验证（v3 + 签名，浅暖白底）

- **最终图标（用户最后确认的 v3 + 签名）**：图标白色部分统一为浅暖白 `#FFFDF2`（RGB 255,253,242，白色略一点黄，不是旧米黄 `#F4E9CC`）；细线线稿翻开的书，右侧书脊；一张独立书页从右页沿书脊向左翻起，左侧自由边向下垂 / 内卷并带平滑曲线，页面比例已收短；太阳是一条连续卷线螺旋，整体累计顺时针旋转 115°（70°+45°）；右下角签名 `Reid Duan`。书本 / 书脊 / 掀页为深绿系 `#23453D`，右页短横线 `#75978C`，太阳为 `#D89A3F` 左右（以 SVG 实际值为准）。主界面其他 CSS 白色未改。
- **签名与资源**：签名用 Windows 字体 Segoe UI Semibold 转为矢量轮廓 path（[signature-path-utf8.txt](../build-logs/signature-path-utf8.txt)），因为 MAUI / SkiaSharp 对 SVG `<text>` 会报 MAUI 异常（`System.MissingMethodException`：当前 SkiaSharp 中找不到 `SKTextBlobBuilder.AddPositionedRun` 所需的签名）；最终图标 SVG 中没有 `<text>`。`Resources/AppIcon/appicon.svg` 背景 `#FFFDF2`，`appiconfg.svg` 为图形 + 签名；`Resources/Splash/splash.svg` 同步为同款图形 + 签名；`Components/Shared/BrandMark.razor` 为同款图形但不带签名（小尺寸）；上述图标资源中原纯白填充均已改为浅暖白 `#FFFDF2`，主界面其他 CSS 白色未改；`MauiIcon Color` 与 `MauiSplashScreen Color` 均为 `#FFFDF2`，`MauiIcon` 设 `ForegroundScale="0.64"`，`MauiSplashScreen` 仍 `BaseSize="160,160"`；`previews/icon-preview-v3.png` 及 `-rounded` / `-circle` / `-square` 已同步新底色。
- **Android 启动器**：最终采用自定义无 monochrome 自适应图标 + 全幅 PNG 回退。`AndroidManifest.xml` 的 `android:icon` 与 `android:roundIcon` 仍指向 `@mipmap/appicon_plain`；`app/ZhiYu/Platforms/Android/Resources/mipmap-anydpi-v26/appicon_plain.xml` 只含 background + foreground，没有 `<monochrome>`；`app/ZhiYu/Platforms/Android/Resources/mipmap-xxxhdpi/appicon_plain.png` 是 432 px 全幅浅暖白回退图（含签名，来自 `previews/icon-preview-v3-square.png`，不再是透明圆角方图）。最终 APK 的 application icon 为 `res/mipmap-anydpi-v26/appicon_plain.xml`，同时打包 `res/mipmap-xxxhdpi-v4/appicon_plain.png` 回退；APK 中仍有 MAUI 自动生成的 `appicon` / `appicon_round` 等资源，但未被 manifest 引用。旧式 PNG-only / 透明圆角方案只是中间迭代。
- **构建结果**：[build-v140-debug-20.log](../build-logs/build-v140-debug-20.log)（强制 Rebuild，对应 `ForegroundScale=0.64` 最终自适应图标）为 **0 警告 / 0 错误**；[build-v140-release-11.log](../build-logs/build-v140-release-11.log) 在清理旧 obj 后全新 publish 成功，退出 0，日志无警告/错误条目。`build-v140-debug-17.log` / `build-v140-release-09.log` 是上一版纯白 + 旧式 PNG 的中间迭代；`build-v140-debug-18.log`（暖白但旧式 PNG）、`build-v140-debug-19.log`（自适应未缩放，内容被裁切）、`build-v140-release-10.log`（旧式 PNG 暖白）以及更早的 `build-v140-debug-11.log` / `build-v140-release-07.log` 均不作最终证据。
- **安装与审计**：最终 Release-11 已安装到模拟器（1.4.0 / 6）；[最终审计日志](../build-logs/v140-release-11-final-audit.log) 记录 APK 34,034,403 字节 / SHA-256、application icon 为 `res/mipmap-anydpi-v26/appicon_plain.xml`、`PLAIN_ICON_ENTRIES=res/mipmap-xxxhdpi-v4/appicon_plain.png,res/mipmap-anydpi-v26/appicon_plain.xml`、自定义 XML 只有 background + foreground、`CUSTOM_ADAPTIVE_XML_HAS_MONOCHROME=False`、`FOREGROUND_SCALE=0.64`、`ICON_BACKGROUND_COLOR=#FFFDF2`、`BACKGROUND_CORNER=(255,253,242,255)`、`FALLBACK_CORNER=(255,253,242,255)`、`SVG_TEXT_ELEMENTS=0`、`SIGNATURE_VECTOR_PATH_PRESENT=True`、`BRANDMARK_BACKGROUND=#FFFDF2` 与安装版本。应用抽屉截图 [17](../deliverables/screenshots/zhiyu-v140-17-icon-final.png)（整块浅暖白圆底、无蓝环 / 主题色外环）与 780×780 近景 [18](../deliverables/screenshots/zhiyu-v140-18-icon-final-closeup.png)（可见右下角 `Reid Duan` 签名）均来自最终 Release-11；`launcher-current.png` 是旧图标对照。
- **最终 Release 主页**：[截图 19](../deliverables/screenshots/zhiyu-v140-19-home-final.png) 显示护眼主题下页头 / 页脚使用不带签名的最终品牌图形、BrandMark 背景 `#FFFDF2`，统计卡为 3 个知识库 / 15 条 / 0 已完成，最近对话为空态；[v140-release-11-smoke.log](../build-logs/v140-release-11-smoke.log) 记录 `hasHero=false`、`hasDaily=false`、`hasContinue=false`、`theme=eye`、`scheme=light`、`bg=rgb(237, 234, 217)`、`conversationLists=0` / `flatCards=0`（空态）、`groups=0`、`emptyState=true` 与页脚贴底数值；较早同代码路径的 [v140-release-09-state.log](../build-logs/v140-release-09-state.log) 记录 0 个对话、0 个模型与主题初值 `light`、smokes 后 `eye`。截图 15 / 16 分别为旧图标中间态 / 旧 Release-07 主页历史，不是当前最终图。
- **范围**：最终 Release-11 未重跑 DeepSeek / Mock / 预设 API 测试 / 长书导入 / 16 对话平铺 E2E；这些结果来自 release-06 / release-04 / release-03 等仍有效的较早构建。release-06 主题 / 平铺 / 预设 / 冷启动结果仍有效。

## 8. 同版本构建真实 DeepSeek（release-03；后续未改 DeepSeek 解析/请求选项）

日志：首轮 [v140-release-03-real-deepseek.log](../build-logs/v140-release-03-real-deepseek.log)，同一对话第二轮追问 [v140-release-03-real-followup.log](../build-logs/v140-release-03-real-followup.log)。

> 该轮之后只修改主题、预设文本（普通文本作为额外系统指令）、全部对话平铺、AppShell 外观与图标品牌资源，未改 DeepSeek 解析与请求选项；release-06（最终 Release 之前一轮）复验主题 / 平铺 / 预设，最终 Release-11 完成安装、最终图标 / 启动器验证与主题 / 主页结构 smokes，未重跑 DeepSeek / Mock E2E；AiCoreProbe 36/36 覆盖三协议普通文本预设。

| 指标 | 结果 |
| --- | --- |
| 环境 | 本机 `tools/deepseek-bridge.js`（OpenAI 兼容，模型 `deepseek-flash`）；App 内模型「DeepSeek 真实测试」只保存 `bridge-dummy-key` 占位值；真实 Key 只由 bridge 从本机密钥文件读取 |
| 场景 | 开启「深度思考」+「智能搜索」，提问 DeepSeek `deepseek_web_search` 的声明方式、官方文档、开启方式与要点 |
| 耗时 | **18.182 秒** |
| 错误 | **0** |
| 思考过程 | 显示完整「深度思考过程」（JSON 中 `reasoning` 非空且完整） |
| 联网来源 | 显示「联网来源 · 24 点击展开」，**24 条**链接（含官方文档、更新日志、社区文章等） |
| 回答要点 | 引用官方文档 `api-docs.deepseek.com/zh-cn/guides/web_tools`（中英文），说明 Chat Completions 声明 `tools:[{"type":"deepseek_web_search"}]`、thinking disabled 对应联网搜索 / enabled 对应深度思考搜索、需 `deepseek-flash`、由模型自主判断是否搜索、`tool_choice` 不能强制该工具等 |
| 第二轮追问 | **30.984 秒**、**0 错误**；助手消息 1→2 条；显示思考过程与 **19 条去重后的联网来源**；回答继续依据官方文档解释 `tool_choice` 不能强制指定 `deepseek_web_search`，验证历史 `reasoning_content` 回传 + tools 多轮可用 |

- 两轮为**同一对话**：第二轮不新增会话，只增加 1 条助手消息（1→2 条）；该验证同时覆盖工具声明在多轮中继续可用、历史 `reasoning_content` 正确回传。首轮 24 条、第二轮 19 条均为界面展示的来源数量。
- 回答内容来自真实模型与公网检索，可能随模型版本、采样与检索结果变化；此处只记录本轮结果，不构成对后续回答或搜索结果的保证。
- **上一轮 / 更早中间构建补充（不作主数字）**：上一轮 release-02 为 18.826 秒 / 16 条与 19.191 秒 / 11 条去重来源（[首轮](../build-logs/v140-release-02-real-deepseek.log)、[追问](../build-logs/v140-release-02-real-followup.log)）；更早 release-01 为 18.007 秒 / 13 条与 14.825 秒 / 16 条（[首轮](../build-logs/v140-release-real-deepseek.log)、[追问](../build-logs/v140-release-real-followup.log)）；Debug 构建另有 26.405 秒 / 15 条（未去重）。这些不是最终 Release 的主验收数字。
- 这是 v1.4.0 唯一真实服务验证。Claude 与 Gemini 仍只用本地协议 / Mock；不构成对 Anthropic / Google 服务的保证。

## 9. 开放 API 预设：JSON 对象与普通文本

日志：[v140-release-06-flat-theme-preset.log](../build-logs/v140-release-06-flat-theme-preset.log)、[ai-core-probe-v140-textpreset.log](../build-logs/ai-core-probe-v140-textpreset.log)、[v140-preset-validation.log](../build-logs/v140-preset-validation.log)（早期 JSON 校验历史）。

- **release-06（最终 Release 之前一轮；结果仍有效）普通文本预设**：在 `v140-release-06-flat-theme-preset.log` 中，预设 hint 为「可填 JSON 对象（合并进请求体）或普通文本（作为额外系统指令）；勿写 API Key/Header。」；保存普通文本「请只依据所选书籍回答；如果没有资料就明确说明。」，API 测试成功（205 ms）。
- **JSON 对象模式**（trim 后以 `{` 开头且能解析）：合并进每次请求体；基础字段不可覆盖；顶层 `api_key` / `apiKey` / `key` / `authorization` / `headers` 禁止；重复字段被拒；DeepSeek 的 `thinking` / `tools` 由对话开关覆盖；OpenAI / Claude / Gemini 均支持顶层合并（Gemini `generationConfig` 递归）。
- **普通文本模式**（其他文本，包括自然语言、多行、数组文本等）：作为额外系统指令注入 system（OpenAI `messages` system、Claude `system`、Gemini `system_instruction`），位于对话前；不执行代码、不解析 URL、不写请求体、不读取密钥；文本里出现 API Key 字样不拦截；空 / 纯空白无效，上限 8,000 字符；以 `{` 开头的坏 JSON 仍被拒绝并提示普通文本不要以 `{` 开头。TestConnection 三协议同样注入。
- **探针**：`AiCoreProbe` 扩展到 **36 / 36**（A18–A24、B7–B12 等覆盖普通文本 / 三协议 / 坏 JSON / 8,000 限制 / DeepSeek 组合 / API 测试）；早期 `v140-preset-validation.log` 的 `{bad` 拒绝仅作历史 JSON 校验记录，不代替本轮普通文本验证。

## 10. 最终 Release 安装验收快照与历史 E2E 快照

| 指标 | 值 | 证据 |
| --- | --- | --- |
| 知识库 / 条目 | **3 个 / 15 条知识笔记** | [v140-release-11-smoke.log](../build-logs/v140-release-11-smoke.log)；[截图 19](../deliverables/screenshots/zhiyu-v140-19-home-final.png) 的统计卡 |
| 已完成 | **0 已完成** | [v140-release-11-smoke.log](../build-logs/v140-release-11-smoke.log)；[截图 19](../deliverables/screenshots/zhiyu-v140-19-home-final.png) |
| 模型 | **0 个**（没有可用的模型配置，因此最终 Release-11 未重跑预设 API 测试） | 较早同代码路径的 [v140-release-09-state.log](../build-logs/v140-release-09-state.log) |
| 对话 / 消息 | **0 个对话 / 0 条消息**（空态，`emptyState=true`） | [v140-release-11-smoke.log](../build-logs/v140-release-11-smoke.log)、[state](../build-logs/v140-release-09-state.log) |
| 主题 | 初始 `light`，本机 smokes 后 `eye`；最终 Release-11 启动后核对 `theme=eye`、`scheme=light`、按钮三项 | [v140-release-11-smoke.log](../build-logs/v140-release-11-smoke.log)、较早同代码路径的 [coldstart-theme](../build-logs/v140-release-09-coldstart-theme.log) |
| 最终应用图标 | 用户确认的 v3 + 签名 + 浅暖白 `#FFFDF2` 底；最终 Release-11 已安装 1.4.0 / 6；整块浅暖白圆形底、无蓝环 / 主题色外环，线稿翻书、卷线太阳、右下角 `Reid Duan` 签名完整在安全区 | [截图 17](../deliverables/screenshots/zhiyu-v140-17-icon-final.png)、[截图 18](../deliverables/screenshots/zhiyu-v140-18-icon-final-closeup.png)、[最终审计日志](../build-logs/v140-release-11-final-audit.log) |
| 最终 Release 主页 / 品牌图形 | 护眼主题主页的页头 / 页脚使用不带签名的最终品牌图形、BrandMark 背景 `#FFFDF2`；`hasHero=false`、`hasDaily=false`、`hasContinue=false`、`h1=null`；3 个知识库 / 15 条 / 0 已完成，最近对话空态 | [截图 19](../deliverables/screenshots/zhiyu-v140-19-home-final.png)、[smoke](../build-logs/v140-release-11-smoke.log)、[state](../build-logs/v140-release-09-state.log) |
| 安装版本 | versionName **1.4.0** / versionCode **6** | [最终审计日志](../build-logs/v140-release-11-final-audit.log) |

- 上表是最终 Release-11 安装验收所用模拟器当前的测试数据快照：3 个知识库 / 15 条 / 0 已完成、0 个对话、0 个模型。没有可用模型配置，所以最终 Release-11 没有重跑预设 API 测试；当前对话为空态，`conversationLists=0` / `flatCards=0` 不代表分组状态，`groupSections=0`、`groupTitles=0`、`groups=0`、`emptyState=true`。这是测试数据快照的差异，不是产品数据丢失或用户数据丢失。
- **release-06 E2E 时的测试快照（历史证据）**：9 个知识库 / 7,675 条、3 个模型（DeepSeek Mock 测试 `deepseek-mock`、普通 Mock 测试 `zhiyu-mock`、DeepSeek 真实测试 `deepseek-flash`）、**16 个对话 / 32 条消息**、主题 `eye`、DeepSeek Mock 预设为普通文本、全部对话平铺（0 分组、16 张卡）；真实 DeepSeek 最新会话 4 条消息（两轮问答），第二轮显示 19 条去重后的联网来源（release-03 同版本构建）。该快照只用于说明 release-06 E2E 时的测试状态，不是最终 Release 当前设备状态；[截图 11](../deliverables/screenshots/zhiyu-v140-11-home-footer-bottom.png) 等 11–14 截图也来自该较早轮次。

## 11. 真实 Key 与隐私检查

- **App 内 Key**：真实 DeepSeek 模型在 App 内只保存 `bridge-dummy-key` 占位值；真实 Key 只由 bridge 进程从本机密钥文件读取，不打印、不写入状态 JSON、导出文件、文档、日志或截图。
- **预设校验**：JSON 对象进请求体、普通文本作为额外系统指令进 system；空 / 纯空白无效，8,000 字符上限，以 `{` 开头的坏 JSON 被拒且不污染原合法预设；普通文本不执行代码、不解析 URL、不读取密钥，文本里出现 API Key 字样不拦截，但仍请勿写入真实密钥。预设保存在本机应用数据，不是密钥，也不出现在知识库导出中。
- **日志**：Mock 日志只记录 protocol / model / stream / refs / test / images / status / DeepSeek mode 等非敏感字段；bridge 日志只记录请求元数据；真实 DeepSeek 日志记录回答与公网来源链接，不包含 Key。
- **截图**：v1.4.0 共 **19 张编号截图**（01–19），均不含 API Key；[deliverables/screenshots](../deliverables/screenshots) 目录共 51 个文件，含历史版本截图，另有一张历史命名的 `zhiyu-v140-showcase-home.png`，不计入 19 张编号。真实回答截图显示模型名与深度思考/联网来源，不显示密钥配置。**当前最终 Release-11 截图为 17（最终 Release 应用抽屉图标：整块浅暖白 `#FFFDF2` 圆形底、无蓝环 / 主题色外环，书、卷线太阳、极小 `Reid Duan` 签名可见）、18（图标 780×780 近景：浅暖白圆底，图形与签名完整在安全区）、19（最终 Release 护眼主题主页：BrandMark 背景 `#FFFDF2`、3 个知识库 / 15 条 / 0 已完成、最近对话空态）**；**11–14 是 release-06 E2E 快照，仍然有效，但不是最终 Release-11 安装验收的设备当前状态**：11 主页页脚贴底、12 护眼主题与三项按钮、13 平铺全部对话（16 个对话）、14 普通文本预设；**15 是旧图标中间态（米黄 `#F4E9CC` 底、实心暖橙圆太阳），16 是旧 Release-07 主页，均为历史，不是当前最终图标 / 主页**。01/02 来自早期构建（聊天消息界面未改），03/06 为旧弹窗与旧预设提示，07 为上一轮「我的」页清理，04/05 为导入页面，08/10 为更早的主页中间态，**09 为已撤销的按书籍分组界面（历史，非当前）**；`launcher-current.png` 是旧图标对照。
- **真实 Key 字面值全量扫描**：**0 命中**（源码包 **585** 个文件、APK 解包 **1,103** 个文件、交付目录 **62** 个文件；Key 只在内存中比对，不写入日志）。扫描本身不等同于完整隐私审计。

## 12. 截图

v1.4.0 截图位于 [deliverables/screenshots](../deliverables/screenshots)：

| 截图 | 内容 |
| --- | --- |
| [zhiyu-v140-01-real-answer.png](../deliverables/screenshots/zhiyu-v140-01-real-answer.png) | 真实 DeepSeek 回答、两个开启的按钮（深度思考 / 智能搜索）、可折叠「深度思考过程」（早期构建；聊天消息界面未改）。 |
| [zhiyu-v140-02-web-sources.png](../deliverables/screenshots/zhiyu-v140-02-web-sources.png) | 展开的首轮 13 条联网来源（早期构建）。 |
| [zhiyu-v140-03-api-preset.png](../deliverables/screenshots/zhiyu-v140-03-api-preset.png) | 模型编辑弹窗中的「服务商」（自动识别 / DeepSeek / 通用）与「开放 API 预设」（上一轮弹窗、旧预设提示；历史）。 |
| [zhiyu-v140-04-import-granularity.png](../deliverables/screenshots/zhiyu-v140-04-import-granularity.png) | 导入弹窗中的细 / 中 / 粗 / 自定义粒度与 PDF 三带说明（导入页面）。 |
| [zhiyu-v140-05-pdf-three-bands.png](../deliverables/screenshots/zhiyu-v140-05-pdf-three-bands.png) | 7,437 条 PDF 知识库与「第 2 页（上）/（中）/（下）」条目。 |
| [zhiyu-v140-06-api-cleanup.png](../deliverables/screenshots/zhiyu-v140-06-api-cleanup.png) | 上一轮精简后的模型弹窗：模型 ID 独占一行，下方同一行「获取模型 → API 测试」；旧预设提示，当前见 14。 |
| [zhiyu-v140-07-my-clean.png](../deliverables/screenshots/zhiyu-v140-07-my-clean.png) | 「我的」页底部：已无关于 / 团队 / 页脚，以数据与隐私收尾（上一轮清理，清理结果仍有效）。 |
| [zhiyu-v140-08-home-clean.png](../deliverables/screenshots/zhiyu-v140-08-home-clean.png) | 更早的 UI 清理中间主页：当时仍有 hero 与继续学习，**不是当前最终主页**。 |
| [zhiyu-v140-09-chat-groups.png](../deliverables/screenshots/zhiyu-v140-09-chat-groups.png) | **已撤销的按书籍分组界面（历史，非当前）**：`v140-pdf-real` 5 个、`AI 素养、学习方法、表达与写作` 11 个；最终 Release 已恢复平铺。 |
| [zhiyu-v140-10-home-minimal.png](../deliverables/screenshots/zhiyu-v140-10-home-minimal.png) | 主页精简版：仅统计卡 + 最近对话（以及 header / 页脚），无 hero、今日一读与继续学习；页脚尚未贴底（内容同当前）。 |
| [zhiyu-v140-11-home-footer-bottom.png](../deliverables/screenshots/zhiyu-v140-11-home-footer-bottom.png) | **release-06 E2E 时的测试快照（历史证据，仍然有效）**：统计卡 9 个知识库 / 7,675 条 + 最近对话 + 固定到页面最底部的页脚（底部导航上方），无 hero / 今日一读 / 继续学习；不是最终 Release-11 安装验收的设备当前状态。 |
| [zhiyu-v140-12-eye-theme.png](../deliverables/screenshots/zhiyu-v140-12-eye-theme.png) | **release-06 E2E 时的测试快照（历史证据，仍然有效）**：「外观」页浅色 / 护眼（叶子图标）/ 深色三项，护眼主题已选中；小字「浅色纸页、护眼暖纸或深色夜间」。最终 Release-11 的护眼与三项按钮另由 [smoke](../build-logs/v140-release-11-smoke.log) 验证，较早同代码路径的 coldstart-theme 见 [release-09-coldstart-theme](../build-logs/v140-release-09-coldstart-theme.log)。 |
| [zhiyu-v140-13-flat-chat-list.png](../deliverables/screenshots/zhiyu-v140-13-flat-chat-list.png) | **release-06 E2E 时的测试快照（历史证据，仍然有效）**：「全部对话」单个列表平铺 16 个对话，顶部「共 16 个对话 · 按最近更新排序」，无分组；最终 Release-11 当前测试快照对话为空态（0 个对话）。 |
| [zhiyu-v140-14-plain-preset.png](../deliverables/screenshots/zhiyu-v140-14-plain-preset.png) | **release-06 E2E 时的测试快照（历史证据，仍然有效）**：模型弹窗中的普通文本预设，hint「可填 JSON 对象（合并进请求体）或普通文本（作为额外系统指令）；勿写 API Key/Header。」。 |
| [zhiyu-v140-15-icon-new.png](../deliverables/screenshots/zhiyu-v140-15-icon-new.png) | **旧图标中间态（历史，非当前最终图标）**：米黄 `#F4E9CC` 底、实心暖橙圆太阳、翻开书；不是当前最终图标。 |
| [zhiyu-v140-16-home-new-icon.png](../deliverables/screenshots/zhiyu-v140-16-home-new-icon.png) | **旧 Release-07 主页（历史，非当前最终主页）**：旧品牌图形、统计卡 9 个知识库 / 7,675 条与最近对话。 |
| [zhiyu-v140-17-icon-final.png](../deliverables/screenshots/zhiyu-v140-17-icon-final.png) | **当前最终 Release-11 应用抽屉图标**：最终 Release-11 安装后 Android 应用抽屉中的知屿图标——整块浅暖白 `#FFFDF2` 圆形底、无蓝环 / 主题色外环，线稿翻书、卷线太阳、极小 `Reid Duan` 签名。 |
| [zhiyu-v140-18-icon-final-closeup.png](../deliverables/screenshots/zhiyu-v140-18-icon-final-closeup.png) | **当前最终 Release-11 图标近景**：最终 Release-11 应用抽屉图标的 780×780 近景（浅暖白圆底），可见右下角 `Reid Duan` 签名，图形与签名完整在安全区。 |
| [zhiyu-v140-19-home-final.png](../deliverables/screenshots/zhiyu-v140-19-home-final.png) | **当前最终 Release-11 主页**：护眼主题，页头 / 页脚使用最终品牌图形（小尺寸不带签名，BrandMark 背景 `#FFFDF2`），3 个知识库 / 15 条 / 0 已完成、最近对话空态。 |

> v1.4.0 共 **19 张编号截图**（01–19），均不含 Key；[deliverables/screenshots](../deliverables/screenshots) 目录共 51 个文件，含历史版本截图，另有一张历史命名的 `zhiyu-v140-showcase-home.png`，不计入 19 张编号。截图中「DeepSeek 真实测试」为经本机 bridge 的真实 DeepSeek；「DeepSeek Mock 测试」「普通 Mock 测试」为本地模拟模型。**当前最终 Release-11 截图为 17（最终 Release 应用抽屉图标：整块浅暖白 `#FFFDF2` 圆形底、无蓝环 / 主题色外环）、18（图标 780×780 近景：浅暖白圆底，图形与签名完整在安全区）、19（最终 Release 护眼主题主页：BrandMark 背景 `#FFFDF2`、3 个知识库 / 15 条 / 0 已完成、最近对话空态）**；**11–14 是 release-06 E2E 快照，仍然有效，但不是最终 Release-11 安装验收的设备当前状态**：11 主页页脚贴底、12 护眼主题与三项按钮、13 平铺全部对话（16 个对话）、14 普通文本预设；15 是旧图标中间态（米黄 `#F4E9CC` 底、实心暖橙圆太阳），16 是旧 Release-07 主页，均为历史，不是当前最终图标 / 主页。01/02 来自早期构建（聊天消息界面未改）；03/06 为旧弹窗与旧预设提示；07 为上一轮「我的」页清理；04/05 为导入页面；08/10 为更早的主页中间态；**09 为已撤销的按书籍分组界面（历史，非当前）**；`launcher-current.png` 是旧图标对照。v1.3.1 / v1.3.0 历史截图仍在同一目录。测试书与长 PDF 不在交付目录，截图只展示 App 界面与短摘录。

## 13. 未覆盖项与限制（v1.4.0）

1. **真实模型范围**：真实服务只验证了 DeepSeek（OpenAI 兼容，经本机 bridge）；Claude 与 Gemini 只用本地协议 / Mock，未使用真实 Anthropic / Google Key。与最终 Release 同一版本、主题/预设文本/平铺/图标调整前的 release-03 构建完成 DeepSeek 一个对话的两轮问答（首轮 18.182 秒 / 24 条来源、第二轮追问 30.984 秒 / 19 条去重来源）；后续只改主题、预设文本、平铺、AppShell 外观与图标品牌资源，未改 DeepSeek 解析/请求选项；AiCoreProbe **36 / 36** 覆盖三协议普通文本预设。最终 Release-11 完成安装、最终图标 / 启动器验证与主题 / 主页结构 smokes，未重跑 DeepSeek / Mock / 预设 API / 长书导入 / 16 对话平铺 E2E；这些结果来自 release-06 / release-04 / release-03 等仍有效的较早构建。更早的 release-02 为 18.826 秒 / 16 条与 19.191 秒 / 11 条，release-01 为 18.007 秒 / 13 条与 14.825 秒 / 16 条，另有 Debug 26.405 秒 / 15 条（未去重），仅作补充。不代表长期稳定性、搜索覆盖率或所有问题的质量。
2. **设备矩阵**：仅 Android 17（API 37）x86_64 模拟器 `CSharp_API37`；未覆盖 Android 7–16、arm64 真机、平板、折叠屏、不同厂商 WebView 或 TalkBack。
3. **发布签名**：APK 使用 Android Debug 证书，只适合验收；正式上架需自有发布证书、重新签名与商店合规。
4. **长书与存储边界**：单文件 40 MB、单本 20,000 条、JSON 文件/文本 64 MB、每库 20,000 条、单次最多 50 个知识库、解析阶段单条约 12,000 字、存储单条 20,000 字；达到上限仍会截断或拒绝，不保证所有书都能完整导入。长 PDF / 文档导入验证在早期 v1.4.0 构建上完成，仅验证 2,480 页长 PDF 与若干样例；42.809 秒是模拟器结果；旧版本导入的知识库不会自动重切，需重新导入。
5. **PDF 三带边界**：任一带为空或词序不一致时回退为整页正文分 3 段；有效文字不足 3 字的极端页保留 1 条；空白页跳过；扫描件或纯图片 PDF 无 OCR；单带 >8,000 字继续拆块并加「（i/n）」。PDF 中文空格清理存在「第一章 海风」→「第一章海风」的小限制。
6. **DeepSeek 联网边界**：仅 OpenAI 兼容协议显示并发送开关；联网工具要求 `deepseek-flash`；不自动更换模型，不支持模型由 API 400 提示；`deepseek_read_url` 的 signature 多轮回传未实现，若预设自行开启 `read_url` 不能保证多轮网页上下文；是否搜索由模型自主判断，客户端不执行搜索；搜索结果与费用不由知屿控制，可能带来额外耗时与 Token 费用。UI 提示不是硬安全边界，模型仍可能出错或忽略指令。
7. **开放 API 预设边界**：JSON 对象是请求参数，普通文本是额外系统指令；二者都不是可执行代码，也不是硬安全边界。JSON 模式基础字段不可覆盖，DeepSeek 的 `thinking` / `tools` 由对话开关权威覆盖；普通文本不执行代码、不解析 URL、不读取密钥，文本里出现 API Key 字样不拦截，但仍只是提示词约束，模型可能忽略；服务商兼容性、参数含义与费用需自行核对。请勿写入真实 API Key、Header 或敏感信息。
8. **老师与本地检索边界**：多书轮转配额、邻块扩展与约 12,000 字资料预算不保证整本书进入上下文；模型可能忽略资料或引用不当；教学方式只是提示词约束；没有跨对话 learner 长期记忆、本地模型、embedding 或 OCR。
9. **迁移验证边界**：v1.4.0 未改 `schemaVersion`（仍为 3）；本轮测试记录未包含迁移套件重跑，迁移路径沿用 v1.3.1 的 Release 验收（历史附录）；未直接读取系统安全存储核对旧 Key 后台清理。最终 Debug-20 验证了构建（0 警告 / 0 错误）；更早 Debug 有一次 Debug DeepSeek 补充运行，但未重跑完整 Debug E2E 套件。
10. **测试文件版权**：长 PDF 与真实书测试文件仅本机 `.test-books/` / `.test-temp/` 使用，来源仓库未见 LICENSE，本项目未获得再分发授权；不随 APK、源码包或交付目录分发。报告只引用极短内容作为功能证据。
11. **其他未专项覆盖**：8 本大书同时进入老师书单的最坏延迟、中文输入法/软键盘、TalkBack 真机交互、系统分享面板接收方、存储写满、生成中被系统回收或杀进程、长时间稳定性；真实 DeepSeek 调用产生的费用由提供 Key 的账号承担。

## 14. 复现命令

以下命令在普通终端中执行；先保证模拟器 `CSharp_API37` 已启动、`adb` 可用、Node.js 与 .NET SDK 11 可用。

```powershell
# 0) 安装 Release APK（v1.4.0）
adb install -r deliverables\ZhiYu-v1.4.0-android.apk
```

独立探针（不需要真实 Key）：

```powershell
# 文档解析探针：38 项
dotnet run --project tests\DocParserProbe\DocParserProbe.csproj -c Release

# AI 核心请求体/预设/SSE 探针：36 项
dotnet run --project tests\AiCoreProbe\AiCoreProbe.csproj -c Release

# 老师核心探针：23 项
dotnet run --project tests\TeacherCoreProbe\TeacherCoreProbe.csproj -c Release

# Mock 三协议 + DeepSeek Mock 探针：28 项
node tests\mock-protocols-probe.js
```

Mock 8787 与真实 bridge（可选）：

```powershell
# 终端 A：启动本地 Mock；DeepSeek Mock 模式由 deepseek* 模型或 thinking / deepseek_web_search 触发
node tools\mock-openai-server.js

# 终端 B
adb reverse tcp:8787 tcp:8787
```

```powershell
# 仅在你已自备真实 DeepSeek Key 并了解计费/隐私时启用
$env:DEEPSEEK_KEY_FILE = "<你的 DeepSeek 密钥文件路径>"
node tools\deepseek-bridge.js

# 终端 B（与 8787 可同时存在）
adb reverse tcp:8788 tcp:8788
```

> v1.4.0 的文档导入、长 PDF、UI 清理 / 删除、主题、平铺列表、页脚贴底校验、DeepSeek Mock/真实对话与预设脚本位于本机 `.test-temp/`，**不随源码包**，因此无法只靠交付物一键复现；可按 [用户指南](USER-GUIDE.md) 在 App 中手动执行：导入 PDF/TXT 并选择粒度、检查精简主页（含贴底页脚）/ 对话页 /「我的」、切换浅色 / 护眼 / 深色并冷启动核对、查看平铺的全部对话、配置 DeepSeek Mock 或 bridge 模型、填写 JSON 对象或普通文本预设并测试 / 保存。原始日志见第 15 节与 `build-logs/`。

## 15. 日志索引（v1.4.0）

### 构建

- [build-v140-release-11.log](../build-logs/build-v140-release-11.log)（最终 Release-11，清理旧 obj 后全新 publish；退出 0，日志无警告/错误条目）
- [build-v140-debug-20.log](../build-logs/build-v140-debug-20.log)（最终 Debug，强制 Rebuild，对应 `ForegroundScale=0.64`；0 警告 / 0 错误）
- 图标中间迭代（不作最终证据）：[debug-17](../build-logs/build-v140-debug-17.log) / [release-09](../build-logs/build-v140-release-09.log)（上一版纯白 + 旧式 PNG）、[debug-18](../build-logs/build-v140-debug-18.log)（暖白但旧式 PNG）、[debug-19](../build-logs/build-v140-debug-19.log)（自适应未缩放，内容被裁切）、[release-10](../build-logs/build-v140-release-10.log)（旧式 PNG 暖白）、[debug-11](../build-logs/build-v140-debug-11.log) / [release-07](../build-logs/build-v140-release-07.log)（更早旧图标）
- [build-v140-release-06.log](../build-logs/build-v140-release-06.log) · [build-v140-debug-10.log](../build-logs/build-v140-debug-10.log)（主题 / 普通文本预设 / 平铺撤销后、图标更新前；其 E2E 结果仍有效）
- [build-v140-release-04.log](../build-logs/build-v140-release-04.log) · [build-v140-debug-08.log](../build-logs/build-v140-debug-08.log)（页脚贴底后、主题/平铺/预设调整前构建；页脚与 UI 删除验证仍有效）
- [build-v140-release-03.log](../build-logs/build-v140-release-03.log) · [build-v140-debug-07.log](../build-logs/build-v140-debug-07.log)（分组版构建；DeepSeek / Mock 核心回归使用；分组已撤销）
- [build-v140-release-02.log](../build-logs/build-v140-release-02.log) · [build-v140-debug-04.log](../build-logs/build-v140-debug-04.log)（上一轮 UI 清理中间构建）
- [build-v140-release-01.log](../build-logs/build-v140-release-01.log) · [build-v140-debug-02.log](../build-logs/build-v140-debug-02.log)（更早 UI 清理前中间构建）

### 探针

- [docparser-probe-v140.log](../build-logs/docparser-probe-v140.log) — 38 / 38 PASS
- [ai-core-probe-v140-textpreset.log](../build-logs/ai-core-probe-v140-textpreset.log) — **36 / 36 PASS**，`AI_CORE_PROBE_OK`
- [ai-core-probe-v140.log](../build-logs/ai-core-probe-v140.log) — 23 / 23 PASS（旧版本，历史）
- [teacher-core-probe-v140.log](../build-logs/teacher-core-probe-v140.log) — 23 / 23 PASS，`TEACHER_CORE_PROBE_OK passed=23`
- [mock-protocols-probe-v140.log](../build-logs/mock-protocols-probe-v140.log) — 28 / 28 PASS，`MOCK_PROTOCOLS_PROBE_OK`

### release-06 主题 / 平铺 / 普通文本预设 E2E（最终 Release 之前一轮；结果仍有效）

- [v140-release-06-flat-theme-preset.log](../build-logs/v140-release-06-flat-theme-preset.log) — 主题三项 / 护眼 eye / 平铺 16 卡 0 分组 / 普通文本预设 API 测试成功 205 ms 并保存
- [v140-release-06-coldstart-theme.log](../build-logs/v140-release-06-coldstart-theme.log) — 冷启动 theme=eye、按钮仍三项
- [v140-release-06-flat-chat.log](../build-logs/v140-release-06-flat-chat.log) — 16 张卡、0 分组、文案「共 16 个对话 · 按最近更新排序」
- [v140-finish-models.log](../build-logs/v140-finish-models.log) — 3 个已配置模型

### 最终 Release-11 安装后 smoke 与图标 / 启动器验证（v3 + 签名，浅暖白底）

- [v140-release-11-smoke.log](../build-logs/v140-release-11-smoke.log) — 最终 Release-11：主题按钮三项 / 护眼 `theme=eye`、`scheme=light`、`bg=rgb(237, 234, 217)`；空态对话 `conversationLists=0` / `flatCards=0`、`groupSections=0` / `groupTitles=0` / `groups=0`、`intro=false`、`teacherEmpty=false`、`emptyState=true`；页脚 `footerBottom=802` / `scrollBottom=828` / `gap=26` / `scrollHeight=clientHeight=779`；主页 `hasHero=false` / `hasDaily=false` / `hasContinue=false`；统计 3 个知识库 / 15 条 / 0 已完成
- [v140-release-11-final-audit.log](../build-logs/v140-release-11-final-audit.log) — 最终 APK 34,034,403 字节 / SHA-256 `763B0BEF…F9ED`、application icon 为 `res/mipmap-anydpi-v26/appicon_plain.xml`、自定义 XML 只有 background + foreground、`CUSTOM_ADAPTIVE_XML_HAS_MONOCHROME=False`、`FOREGROUND_SCALE=0.64`、`ICON_BACKGROUND_COLOR=#FFFDF2`、`BACKGROUND_CORNER=(255,253,242,255)`、`FALLBACK_CORNER=(255,253,242,255)`、`SVG_TEXT_ELEMENTS=0`、`SIGNATURE_VECTOR_PATH_PRESENT=True`、`BRANDMARK_BACKGROUND=#FFFDF2`、安装版本 1.4.0 / 6
- 较早同代码路径 smoke：[v140-release-09-app-ready.log](../build-logs/v140-release-09-app-ready.log)（首次启动 ready、home footer、nav）、[v140-release-09-coldstart-theme.log](../build-logs/v140-release-09-coldstart-theme.log)（重启后导航到「我的」`theme=eye`、`scheme=light`、按钮三项）、[v140-release-09-state.log](../build-logs/v140-release-09-state.log)（3 个知识库 / 15 条 / 0 已完成、0 个对话、0 个模型；主题初始 `light`、smokes 后 `eye`）
- [v140-release-09-coldstart.log](../build-logs/v140-release-09-coldstart.log) — 较早 smoke 中刚 ready 的瞬时状态（`theme=light`），不单独引用为主题验证
- [zhiyu-v140-17-icon-final.png](../deliverables/screenshots/zhiyu-v140-17-icon-final.png) — 最终 Release-11 安装后 Android 应用抽屉图标：整块浅暖白 `#FFFDF2` 圆底、无蓝环 / 主题色外环，书、卷线太阳、极小 `Reid Duan` 签名（当前最终）
- [zhiyu-v140-18-icon-final-closeup.png](../deliverables/screenshots/zhiyu-v140-18-icon-final-closeup.png) — 最终 Release-11 应用抽屉图标 780×780 近景（浅暖白圆底），图形与签名完整在安全区（当前最终）
- [zhiyu-v140-19-home-final.png](../deliverables/screenshots/zhiyu-v140-19-home-final.png) — 最终 Release-11 护眼主题主页：BrandMark 背景 `#FFFDF2`、3 个知识库 / 15 条 / 0 已完成、最近对话空态（当前最终）
- [zhiyu-v140-15-icon-new.png](../deliverables/screenshots/zhiyu-v140-15-icon-new.png) — 旧图标中间态（米黄底、实心暖橙圆太阳），历史
- [zhiyu-v140-16-home-new-icon.png](../deliverables/screenshots/zhiyu-v140-16-home-new-icon.png) — 旧 Release-07 主页（旧品牌图形、9 个知识库 / 7,675 条），历史

### 页脚贴底与 UI 删除验证（release-04；分组断言已撤销）

- [v140-release-04-ui-removals.log](../build-logs/v140-release-04-ui-removals.log) — 主页 / 对话页删除断言；其中 5 + 11 按书分组断言已在最终 Release 撤销
- [v140-release-04-footer-check.log](../build-logs/v140-release-04-footer-check.log) — 页脚文本「知屿 · 让学习有迹可循」；footerBottom=802、home-scroll bottom=828、gap=26、scrollHeight=clientHeight=779

### 同版本构建 DeepSeek / Mock 核心回归（release-03）

- [v140-release-03-ui-removals.log](../build-logs/v140-release-03-ui-removals.log) — 当时的 UI 删除与按书分组断言（分组已撤销，历史）
- [v140-groups-finish.log](../build-logs/v140-groups-finish.log) — 已撤销的单书分组核对（历史）
- [v140-release-03-deepseek-chat.log](../build-logs/v140-release-03-deepseek-chat.log) — DeepSeek Mock 2.087 秒 / 普通 Mock 1.667 秒
- [v140-release-03-real-deepseek.log](../build-logs/v140-release-03-real-deepseek.log) — 真实 DeepSeek 首轮 18.182 秒 / 24 条联网来源
- [v140-release-03-real-followup.log](../build-logs/v140-release-03-real-followup.log) — 同一对话第二轮追问 30.984 秒 / 19 条去重后的联网来源 / 助手消息 1→2

### 上一轮 UI 清理中间构建补充

- [v140-release-ui-cleanup.log](../build-logs/v140-release-ui-cleanup.log) — 上一轮「我的」页 / 模型弹窗清理断言；旧预设提示已被最终两种模式替换
- [v140-release-02-deepseek-chat.log](../build-logs/v140-release-02-deepseek-chat.log) — DeepSeek Mock 2.155 秒 / 普通 Mock 1.533 秒
- [v140-release-02-real-deepseek.log](../build-logs/v140-release-02-real-deepseek.log) — 真实 DeepSeek 首轮 18.826 秒 / 16 条联网来源
- [v140-release-02-real-followup.log](../build-logs/v140-release-02-real-followup.log) — 同一对话第二轮追问 19.191 秒 / 11 条去重后的联网来源 / 助手消息 1→2
- [v140-release-02-relaunch.log](../build-logs/v140-release-02-relaunch.log) — 上一轮重启后 9 个知识库 / 7,675 条

### 早期功能验证

- [v140-doc-import.log](../build-logs/v140-doc-import.log) — 5 个导入用例 PASS，`V140_DOC_IMPORT_OK count=5`
- [v140-longpdf-import.log](../build-logs/v140-longpdf-import.log) — 7,437 条 / 42.809 秒
- [v140-release-deepseek-chat.log](../build-logs/v140-release-deepseek-chat.log) — DeepSeek Mock 2.538 秒 / 普通 Mock 1.617 秒（含开关持久化核对）
- [v140-release-real-deepseek.log](../build-logs/v140-release-real-deepseek.log) — 真实 DeepSeek 首轮 18.007 秒 / 13 条联网来源
- [v140-release-real-followup.log](../build-logs/v140-release-real-followup.log) — 同一对话第二轮追问 14.825 秒 / 16 条去重后的联网来源 / 助手消息 1→2
- [v140-preset-validation.log](../build-logs/v140-preset-validation.log) — 非法预设被拒、原预设保留
- [v140-current3.log](../build-logs/v140-current3.log) — 长 PDF 知识库条目与三带标题核对

### 历史对照（非 v1.4.0 结果）

- 文末附录保留 v1.3.1 测试与验收报告全文（含 12 个 E2E 日志 101 PASS、DocParser 32/32、TeacherCoreProbe 23/23、Mock 21/21、真实 Key 扫描等）。
- `build-logs/v131-*`、`v13-release-*`、`v12-*`、`v11-*` 等日志只作历史对照。

---

# 历史报告：知屿 ZhiYu v1.3.1 测试与验收报告（归档）

> 以下为 v1.3.1 测试与验收报告原文，保留作为历史记录。其中 Release 12 个 E2E 日志共 101 条 PASS、`DocParserProbe` 32 / 32、Mock 探针 21 / 21、单本 6,000 条上限、真实 Key 扫描等均为 **v1.3.1 当时结果**，不是 v1.4.0 当前结果；v1.4.0 当前内容见文首。v1.3.1 的 `TeacherCoreProbe` 23 / 23 恰好与 v1.4.0 重跑结果相同，但证据文件分别为 `teacher-core-probe-v131.log` 与 `teacher-core-probe-v140.log`，不可混用。

- **报告日期 / 最终登记日期**：2026-12-30
- **被测对象**：Release APK，versionName `1.3.1`，versionCode `5`，包名 `com.zhiyulabs.zhiyu`
- **被测文件**：[ZhiYu-v1.3.1-android.apk](../deliverables/ZhiYu-v1.3.1-android.apk)
- **文件大小**：33,944,121 字节（约 32.4 MB）
- **SHA-256**：`14AFE03C740B21184DD2F276114E89298B508CC8804BF95B4FF0392D1414EB4C`
- **源码包**：[ZhiYu-v1.3.1-source.zip](../deliverables/ZhiYu-v1.3.1-source.zip)（大小与 SHA-256 以 `deliverables/SHA256SUMS.txt` 为准）
- **结论**：Release **12 个 E2E 日志共 101 条 PASS / 0 条 FAIL**（书单老师新功能 14 + 回归 87）；`DocParserProbe` **32 / 32**；`TeacherCoreProbe` **23 / 23**；Mock 三协议探针 **21 / 21**；真实 DeepSeek 读图套件 **9 PASS / 0 FAIL**（回答 2 + 2 = 4）及书单老师真实两问均 0 错误（诗词 7.663 秒 / 3 条来源，两论 15.844 秒 / 6 条来源、两书各 3、取到第 3/18/32 页）；长书实测 7 个文件导入 4,459 条（加示例共 10 个知识库 / 4,474 条），旧版 400 条截断问题已修复；APK v2 / v3 签名通过；最终代码 Debug 构建 0 警告 / 0 错误；最终 Release publish 成功并产出 APK（build-v131-release-03.log）。

> 说明：本报告只把 v1.3.1 本轮实际生成并以通过标记结束的日志计为当前证据。`v13-release-*`、`v12-*`、`v11-*` 等旧前缀日志属于 v1.3.0 / v1.2 历史记录，不充作 v1.3.1 结果；v1.3.1 证据统一使用 `v131-*` 前缀，另有 `docparser-probe-v131.log`、`teacher-core-probe-v131.log`、`mock-protocols-probe-v131.log` 与真实书日志 `v131-mao-*.log`。本轮不沿用 v1.2 或 v1.3.0 的通过数字。

## 1. 测试环境

| 项目 | 值 |
| --- | --- |
| 构建机 | Windows 本地工作区，普通终端权限 |
| .NET SDK | 11.0.101 |
| .NET MAUI | 11.0.0（`net11.0-android`） |
| JDK | Microsoft OpenJDK 21.0.13.1 |
| Android SDK | Platform 37.0 / Build-Tools 37.0.0 / Platform-Tools 37.0.1 |
| 模拟器 | `CSharp_API37`，Pixel 6，Android 17（API 37），x86_64，1080×2400，420 dpi |
| 应用配置 | label 知屿；minSdk 24，targetSdk 37；ABI `arm64-v8a`、`x86_64` |
| 运行环境 | Node.js（E2E、Mock、bridge）；.NET SDK 11（探针）；ADB |
| 测试方式 | WebView DevTools 协议（CDP）驱动真实页面 UI + 断言；ADB 启动/停止/重启应用；真实 Android 文件选择器；本机 Mock 8787；本机 DeepSeek bridge 8788；Debug 用 `run-as`、Release 用已 root 模拟器只读检查应用私有数据 |
| 真实模型 / 真实 Key | 通过本机 bridge 使用用户现有 DeepSeek Key：`deepseek-flash`。真实 DeepSeek 调用仅用于 `e2e-v11-images` 与真实书单老师两问；`e2e-v11-persist-before/after` 只验证图片套件留下并保存的真实对话状态，不再发起真实请求。App 内始终只保存 `bridge-dummy-key` 占位值，bridge 进程从本机密钥文件读取 Key |
| 外部测试书 | 从 `https://github.com/M0rtzz/Selected-Works-of-MaoTseTung` 本机下载 7 个文件到 `.test-books/`，仅本机验收；不随包分发，来源仓库未见 LICENSE |

> 构建、安装与 E2E 在普通终端权限下完成；受限沙箱无法调用 Android AAPT2 / MSBuild 命名管道。真实 Key 从未写入本报告、日志、截图或仓库；行文只记录 Key 的处理方式。

## 2. 构建与安装包检查

| 检查项 | 结果 | 证据 |
| --- | --- | --- |
| Release 构建（最终） | publish 成功并产出 APK | [build-v131-release-03.log](../build-logs/build-v131-release-03.log) |
| Release 构建（中间） | 早期/中间构建，不作为最终 Release 证据 | [build-v131-release-02.log](../build-logs/build-v131-release-02.log) · [build-v131-release-01.log](../build-logs/build-v131-release-01.log) |
| Debug 构建（最终代码） | 通过，日志明确汇总 **0 警告 / 0 错误** | [build-v131-debug-02.log](../build-logs/build-v131-debug-02.log) |
| Debug 构建（邻块修复前） | 中间构建，仅作修复前对照，不是最终交付依据 | [build-v131-debug-01.log](../build-logs/build-v131-debug-01.log) |
| APK 签名 | APK Signature Scheme v2 通过、v3 通过；v1 未使用 | `apksigner verify --verbose --print-certs` |
| 签名证书 | `CN=Android Debug, O=Android, C=US`；RSA 3072 | `apksigner` 输出 |
| 包信息 | `com.zhiyulabs.zhiyu`，label 知屿，versionName `1.3.1`，versionCode `5`，minSdk 24，targetSdk 37 | `aapt2 dump badging` / `dumpsys package` |
| 原生 ABI | `arm64-v8a`、`x86_64` | `aapt2 dump badging` / APK `lib/` 条目 |
| 文件大小 / 哈希 | 33,944,121 字节；SHA-256 与文首一致 | `Get-FileHash` / 文件属性 |
| 安装与启动 | `adb install -r` 成功；模拟器可启动并完成全部本轮 E2E | 测试运行记录与 E2E 日志 |

> Release 包使用 `-p:AndroidKeyStore=false` 构建，因此由 Android Debug 证书签名；该包适合验收，**不应直接上架应用商店**。

## 3. 测试方法与工具改动

### 3.1 CDP 页面自动化

E2E 脚本位于 [tests](../tests)，公共连接与页面助手位于 [tools/e2e-lib.js](../tools/e2e-lib.js)。测试通过 WebView DevTools 协议连接应用，在真实页面中点击按钮、填写输入、切换页面并读取 DOM/ARIA 状态；数值与文本断言在 Node.js 侧执行。

### 3.2 Mock 8787 与请求标记

- [Mock 服务](../tools/mock-openai-server.js) 同时模拟 OpenAI 兼容、Claude 与 Gemini 三种协议（模型列表、非流式、SSE 流式、图片计数与错误响应）。
- Mock 日志只记录 protocol / model / stream / refs / test / images / status 等非敏感字段，不记录请求体、请求头、Authorization、x-api-key 或带 Key 的完整 URL。
- 书单老师 E2E 通过可选 `MOCK_TRACE_MARKER` 在日志末尾记录 `marker=1/0`；`marker=1` 表示请求体含当前对话历史/问题中的测试暗号，`marker=0` 表示不含。日志不记录暗号值、请求体或 Key。

### 3.3 真实 Android 文件选择器

文档导入回归（`v131-release-docs.log`）通过 [tools/android-picker.js](../tools/android-picker.js) 将夹具推送到设备下载目录，驱动**真实 Android 文件选择器**选择文件，再等待应用导入完成。v1.3.1 修复了测试工具的以下问题（**只影响测试工具，不影响 App**）：

- 兼容英文系统「Downloads」抽屉；
- 推送文件后执行 `touch` 与媒体扫描，避免选择器看不到新文件；
- 兼容旧排序缓存。
- [tools/restart-and-wait.js](../tools/restart-and-wait.js) 在重启后等待 `.bottom-nav` 就绪，避免页面尚未恢复时过早断言。

### 3.4 真实 DeepSeek bridge 8788

- 本轮**实际启用**了 [tools/deepseek-bridge.js](../tools/deepseek-bridge.js)：本机 8788 监听，OpenAI 兼容路径转发到真实 DeepSeek；`DEEPSEEK_KEY_FILE` 指向用户自备的本机密钥文件，Key 只在 bridge 进程内读取，不打印、不落盘。
- App 内通过 UI 添加「DeepSeek 真实测试」（OpenAI 兼容，URL `http://127.0.0.1:8788/v1`，模型 `deepseek-flash`），API Key 位置填写 `bridge-dummy-key` 占位值；App 状态文件只保存模型配置，不保存该占位值或真实 Key。
- 真实 DeepSeek 请求范围：`e2e-v11-images.js`（读图、纯文本追问）与真实书单老师两问（本机脚本 `mao-real-chat.js`）。`e2e-v11-persist-before.js` / `e2e-v11-persist-after.js` 只读取、重启并核对图片套件留下并保存的真实对话状态，不发起新的模型请求。其余 E2E、探针与六位书单老师 Mock 提问不连接真实 DeepSeek。
- bridge 日志 [real-deepseek-bridge.log](../build-logs/real-deepseek-bridge.log) 只记录 method / path / model / stream / status / duration_ms / req_bytes / resp_bytes，不记录 Key、鉴权头或请求体。

### 3.5 独立探针

- [tests/DocParserProbe](../tests/DocParserProbe)：文档解析探针 **32 / 32**，新增 MOBI 32 位哈希 / GUID 书名识别与文件名回退，并把 TXT 超限用例更新为 6,000 条。
- [tests/TeacherCoreProbe](../tests/TeacherCoreProbe)：多书检索、老师提示词与状态模型代码 **23 / 23**，新增 A11 邻块扩展与命中摘录保持、A12 两书轮转配额各 3 条；普通 `dotnet run` 通过。
- [tests/mock-protocols-probe.js](../tests/mock-protocols-probe.js)：三协议 Mock **21 / 21**；不读取真实 Key，不触碰运行中的 8787。

### 3.6 真实书验收脚本与夹具

- 本轮真实书验收使用本机临时脚本（位于 `.test-temp/`，**不随源码包**）：`import-mao-books.js`（批量导入 7 个文件）、`mao-setup-teachers.js`（创建六位书单老师）、`mao-chat-test.js`（六位老师 Mock 提问）、`mao-real-chat.js`（两次真实 DeepSeek 问答）。对应日志保存在 `build-logs/`，随源码包保留。
- 最终 APK 上另有六位老师全部使用真实 DeepSeek 的补充运行（`v131-mao-real-six-teachers.log`，全 0 错误、引用 5/6/6/6/6/6、两论 3+3）；它不是主表统计，主表仍是显式选择「书籍测试 Mock」的受控结果。
- 测试书来自外部仓库，仅下载到本机 `.test-books/`，不进入 `tests/fixtures/`、源码包、APK 或 `deliverables/`；来源仓库未见 LICENSE，本项目未获得再分发授权。
- `tools/android-picker.js` 的修复仅用于 E2E 夹具选择，不改变 App 的导入行为。

### 3.7 本轮验收状态链

1. 重置到 0 模型 / 0 老师 / 0 对话 / 3 知识库 → `e2e-v13-teachers`（脚本自行启停 Mock 8787，结束时 1 老师 / 4 对话）→ 重置。
2. `v12-models`（3 个用户模型）→ `v12-knowledge` → `import-chat` → `settings` → `persistence-before` → 重启 → `persistence-after-reset`。
3. 重置 → `e2e-v11-docs`（真实文件选择器导入 9 个夹具，共 110 条，最终 12 知识库 / 125 条）。
4. 启动真实 bridge 8788 → `e2e-v11-images`（真实读图与追问）→ `e2e-v11-persist-before`（只读核对）→ 重启 → `e2e-v11-persist-after`（只读核对并重置为 3 / 15 / 0 / 0）→ `e2e-v12-migration`（注入 v1.1 状态、重启迁移、再次重置）。
5. 重置 → 导入 7 个真实书文件 → 创建六位书单老师 → 六位老师 Mock 提问（6 个对话）→ 真实 DeepSeek 两问（2 个对话）。最终 10 个知识库 / 4,474 条 / 6 位老师 / 2 个模型 / 8 个对话。

> 图像套件本轮已使用真实 DeepSeek 完成；依赖其状态的 `v11-persist` 前 / 后两套也重新运行，核对真实对话状态并验证重启持久化，不再跳过。`v131-release-v11-restart.log` 与 `v131-release-reset-*.log` 只记录重启/重置过程，不计断言数。

## 4. Release 端到端结果（12 个日志，101 PASS / 0 FAIL）

| 套件 | 日志 | 结果 | 断言亮点 |
| --- | --- | --- | --- |
| 书单老师新功能 `v13-teachers` | [v131-release-e2e-teachers.log](../build-logs/v131-release-e2e-teachers.log) | **14 PASS / 0 FAIL** | T1–T14 见第 5 节；0 模型下管理老师、1 书/2 书老师、书单只读、会话独立、双书来源、修改书单旧快照不变、删除老师转通用、重启持久化、状态无 key/secret。 |
| 模型管理 `v12-models` | [v131-release-v12-models.log](../build-logs/v131-release-v12-models.log) | **9 PASS / 0 FAIL** | 0 模型空状态；从空状态进入添加弹窗；三协议获取模型/API 测试/保存；Key 留空、移除、恢复；最终 3 个自建模型、3 KB / 15 条 / 0 对话。 |
| 知识库 `v12-knowledge` | [v131-release-v12-knowledge.log](../build-logs/v131-release-v12-knowledge.log) | **16 PASS / 0 FAIL** | 学习台 3 / 15 / 0；知识库 CRUD、Markdown、标签、搜索、筛选、掌握进度、沉浸阅读、空表单校验、导出不含密钥/对话。 |
| 导入与对话 `import-chat` | [v131-release-import-chat.log](../build-logs/v131-release-import-chat.log) | **11 PASS / 0 FAIL** | C1–C5：JSON 导入、非法 JSON、带 `apiKey` 字段不产生密钥、导出无泄露、知识库搜索；D1–D6：OpenAI / Claude / Gemini Mock 三轮流式问答、来源默认折叠、展开回原文。 |
| 设置与管理 `settings` | [v131-release-settings.log](../build-logs/v131-release-settings.log) | **7 PASS / 0 FAIL** | 备用模型、切换模型、重命名、无知识库通用回答、清空/删除对话、主题大字体、团队六人、隐私说明。 |
| 持久化与重置 `persist` | [before](../build-logs/v131-release-persist-before.log) · [after](../build-logs/v131-release-persist-after.log) | **3 + 5 PASS / 0 FAIL** | 重启前 5 KB / 19 条 / 2 已掌握 / 1 对话；重启后 4 个自建模型、密钥状态、8 条消息保持；重置回 3 / 15 / 0 / 0。 |
| 文档导入 `v11-docs` | [v131-release-docs.log](../build-logs/v131-release-docs.log) | **14 PASS / 0 FAIL** | 真实选择器导入 9 个文件（TXT、GBK TXT、PDF、EPUB、MOBI、HUFF MOBI、AZW、KF8 AZW3、真实 AZW3），共 110 条；最终 12 KB / 125 条；PDF 中文页、KF8/AZW3 搜索命中；DRM MOBI 与损坏 PDF 中文错误。 |
| 真实 DeepSeek 图片 `v11-images` | [v131-release-images.log](../build-logs/v131-release-images.log) | **9 PASS / 0 FAIL** | I1–I6、I9（含 I2b / I4b）；通过真实 UI 添加 bridge 模型、/models 与 API 测试、只发图片读图回答 **2 + 2 = 4**、纯文本追问「间隔重复是什么？」、来源折叠/展开、图片移除、密钥不回显、最终 2 问 2 答 0 错误 1 张图。 |
| 图片持久化 `v11-persist` | [before](../build-logs/v131-release-v11-persist-before.log) · [after](../build-logs/v131-release-v11-persist-after.log) | **3 + 7 PASS / 0 FAIL** | 重启前 12 KB / 125 条；重启后对话 2 user / 2 assistant、1 图、真实答案、模型、3 个引用与来源保持；编辑弹窗 Key 不回显；状态无 base64 / 无 Key；重置后图片 0 张。 |
| 升级迁移 `v12-migration` | [v131-release-migration.log](../build-logs/v131-release-migration.log) | **3 PASS / 0 FAIL** | 注入 v1.1 状态；重启后仅保留 2 个自建模型；`schemaVersion=3`、`teachers=0`、旧对话 `teacherId=""`、旧消息/2 个知识库引用/1 条来源保留；可重置回 3 / 15 / 0 / 0。 |

**合计：12 个日志、101 条 PASS、0 条 FAIL。** 其中新功能 14 条，回归 11 个套件 87 条（9 + 16 + 11 + 7 + 3 + 5 + 14 + 9 + 3 + 7 + 3 = 87）。

## 5. 书单老师 E2E 明细（T1–T14）

日志：[v131-release-e2e-teachers.log](../build-logs/v131-release-e2e-teachers.log)。结果 `PASS=14 FAIL=0`，结束标记 `V13_TEACHERS_E2E_OK`。v1.3.1 未改老师 UI/数据模型，本轮重新运行确认无回归。

| ID | 场景与结果 | 关键证据 |
| --- | --- | --- |
| T1 | 初始 0 模型：对话首页可见「我的老师」/「新建老师」/空态，创建老师表单可打开；0 模型时仍可管理老师 | 3 个书单选项、无模型 banner、`providers=0`、`teachers=0` |
| T2 | 表单校验：空名称/未选书显示中文内联错误；取消后重开无脏数据 | 「请填写老师名称。」「请至少选择一本书。」；老师仍为 0 |
| T3 | 创建老师 A「费曼老师」：简介/教学方式/仅《学习方法》入库 | 1 本快照、1 个书名 chip、`descriptionSaved` 与 `instructionsSaved` 为真 |
| T4 | 创建老师 B「双书老师」：无简介时卡片显示「2 本书」与两个书名 | 2 本快照、两个书名 chip、`teacherCount=2` |
| T5 | 用真实 UI 添加「V13 Mock」（OpenAI 兼容，获取模型/API 测试/保存） | 连接成功、保存 Toast、1 个已配置模型、状态中不含 dummy key（`dummyKeyInState=false`） |
| T6 | 从老师 A 卡片进入新建对话：预选 A、只读 1 本且无知识库勾选框、欢迎语正确 | `kbOptionCount=0`、只读《学习方法》、欢迎语正确、老师/AI/书单 chip 正常 |
| T7 | 老师 A 首次对话发送暗号：引用仅《学习方法》，Mock 请求 `marker=1` | `refs=1`、1 条引用、2 条消息、`citationBooks=["学习方法"]`、`marker=1` |
| T8 | 同一对话追问「请只回复：好的」：历史随请求发送，引用仍只来自《学习方法》 | 4 条消息、仍 1 条引用、`marker=1` |
| T9 | 老师 A 再开新对话：旧对话不变、新对话 0 消息、首次请求 `marker=0` | 旧对话 4 条且哈希不变；新对话 ID 不同、初始 0 消息；`marker=0`、引用仍仅《学习方法》 |
| T10 | 老师 B 新对话：双书只读、解答引用两本书、`marker=0`（不含老师 A 暗号历史） | `refs=6`；UI 与状态均 6 条引用、`citationBooks` 同时含两书；`marker=0` |
| T11 | 编辑老师 B 只留《AI 素养》：旧对话仍 2 本快照并提示，新对话 1 本，旧对话未改 | 旧对话 `oldSnapshotBooks=2`、显示快照提示、旧消息哈希不变；新对话 `newSnapshotBooks=1` |
| T12 | 删除老师 A：卡片/状态移除，两个旧对话转通用且保留消息与书单快照 | `teacherCount=1`；A 的 2 个对话 `teacherId=""`、消息 4 / 2 条、快照各 1 本；`lastTeacherIdCleared=true` |
| T13 | 强制停止并重启：老师 B、旧/新快照、删除 A 后的普通对话与状态无 key/secret 均保持 | `restarted=true`、老师 B 1 本；旧对话 2 本 / 2 条、新对话 1 本 / 0 条；`suspiciousStateKeys=0`、`dummyKeyInState=false` |
| T14 | 最终状态计数与落盘校验 | `schemaVersion=3`、`teachers=1`、`providers=1`、`knowledgeBases=3`、`conversations=4`、共 8 条消息、`chatMarkers=[1,1,0,0]`、状态无 key/secret |

### 5.1 独立历史与书单快照的请求日志证据

- T7 / T8：老师 A 的当前对话请求 `marker=1`，说明本对话历史被带入后续请求；引用只来自《学习方法》。
- T9 / T10：老师 A 与老师 B 的新对话首次请求均为 `marker=0`，说明未携带老师 A 旧对话中的暗号历史，两位老师的新对话互不继承。
- T10：双书问题返回 `refs=6`，引用来源同时包含两本书。
- 日志只记录 `marker=1/0` 和计数类字段，**不包含标记值、请求体或 Key**。
- T13 / T14 状态检查：`suspiciousStateKeys=0`、`dummyKeyInState=false`，状态文件未出现 key/secret 字段或测试占位 Key。

## 6. 回归套件结果（11 个套件，87 PASS / 0 FAIL）

| 套件 | 日志 | 结果 |
| --- | --- | --- |
| 模型管理 | [v131-release-v12-models.log](../build-logs/v131-release-v12-models.log) | 9 PASS / 0 FAIL |
| 知识库 | [v131-release-v12-knowledge.log](../build-logs/v131-release-v12-knowledge.log) | 16 PASS / 0 FAIL |
| 导入与对话 | [v131-release-import-chat.log](../build-logs/v131-release-import-chat.log) | 11 PASS / 0 FAIL |
| 设置与管理 | [v131-release-settings.log](../build-logs/v131-release-settings.log) | 7 PASS / 0 FAIL |
| 持久化前 / 后 | [before](../build-logs/v131-release-persist-before.log) · [after](../build-logs/v131-release-persist-after.log) | 3 + 5 PASS / 0 FAIL |
| 文档导入 | [v131-release-docs.log](../build-logs/v131-release-docs.log) | 14 PASS / 0 FAIL |
| 真实 DeepSeek 图片 | [v131-release-images.log](../build-logs/v131-release-images.log) | 9 PASS / 0 FAIL |
| 图片持久化前 / 后 | [before](../build-logs/v131-release-v11-persist-before.log) · [after](../build-logs/v131-release-v11-persist-after.log) | 3 + 7 PASS / 0 FAIL |
| 升级迁移 | [v131-release-migration.log](../build-logs/v131-release-migration.log) | 3 PASS / 0 FAIL |

**回归合计：87 条 PASS / 0 条 FAIL。** 文档导入 9 个夹具共 110 条（3 + 5 + 2 + 3 + 2 + 2 + 2 + 3 + 88），最终 12 知识库 / 125 条；图片套件后状态为 12 / 125，重启持久化验证后重置。

## 7. 文档解析探针：DocParserProbe 32 / 32

日志：[docparser-probe-v131.log](../build-logs/docparser-probe-v131.log)。结果 `通过 32 / 失败 0`。

| 分组 | 项数 | 覆盖内容 |
| --- | --- | --- |
| 支持扩展名 | 1 | 扩展名清单与顺序。 |
| TXT / Markdown | 9 | UTF-8 章节拆分、GBK 长文切块、无章节长文、UTF-16 LE BOM、Markdown 标题与代码围栏、编码矩阵（UTF-8/GBK/GB18030/UTF-16/UTF-32）、超长无标点硬切、**超过 6,000 条截断并写明 Notice**、`.TXT` / `.text`。 |
| PDF | 2 | 中文 PDF 逐页提取、空页跳过、空格清理；英文 PDF 保留词间距。 |
| EPUB | 6 | spine 顺序与标题优先级；DRM 报错；无效包报错；纯图片无正文报错；字体混淆不误判；单条目 >8MB 压缩包炸弹拦截。 |
| 扩展名拒绝 | 1 | `.pub` 不再支持，明确拒绝。 |
| MOBI / AZW / AZW3 | 8 | MOBI6 PalmDOC 与 EXTH；**32 位哈希 / GUID 书名识别与文件名回退（新增）**；trailing data；HUFF/CDIC；AZW；KF8-only AZW3；MOBI6+KF8 混合；MOBI DRM 报错。 |
| 损坏文件 | 1 | 损坏 PDF / MOBI / EPUB 均返回中文错误。 |
| 参数与错误矩阵 | 1 | null / 空 / 超 40MB / `.json` / 不支持格式。 |
| 真实样例 | 3 | 真实 MOBI6、真实 KF8 AZW3、真实 EPUB3。 |

> 关键变化：`TXT：超过 6000 条截断并写明 Notice` 验证上限为 6,000（旧版为 400）；`MOBI：32 位哈希 / GUID 书名识别与文件名回退` 直接覆盖本轮修复的真实问题。`参数与错误矩阵` 仍验证 40MB 文档上限未放宽。

## 8. 核心探针：TeacherCoreProbe 23 / 23

日志：[teacher-core-probe-v131.log](../build-logs/teacher-core-probe-v131.log)。结果 `SUMMARY total=23 passed=23 failed=0`，结束标记 `TEACHER_CORE_PROBE_OK passed=23`；普通 `dotnet run --project tests\TeacherCoreProbe\TeacherCoreProbe.csproj -c Release` 已通过。

| 分组 | 项数 | 覆盖内容 |
| --- | --- | --- |
| A1–A12 多书检索 `RetrieveScoped` | 12 | A1 强书/弱书按书保底与公平顺序；A2 快照顺序与引用；A3 泛化问题保留零命中但有内容的书；A4 无关问题返回空；A5 `topK=1` 单块；A6 topK 小于书数时优先书；A7 260 字符预算下每书保底且不超预算；A8 重复/无效 id 忽略；A9 追问保持作用域；A10 绝不返回未选书；**A11 邻块扩展加入上下文但保留命中摘录**；**A12 两书轮转配额，各 3 条**。 |
| B1–B5 老师提示词 | 5 | 无老师返回空、通用提示不变；含老师书单与约束；单书老师排除未选书；教学方式为空省略该节；身份、作用域与基础规则优先级。 |
| C1–C3 JSON 与状态 | 3 | 老师/对话/快照/教学方式 JSON 往返；默认 schema 与无老师通用提示不变；序列化无 key/secret 字段。 |
| D1–D2 旧检索兼容 | 2 | 旧 `Retrieve` 携带上一问仍返回片段；旧 `BuildBroadSelection` 可调用。 |
| E1 并发只读 | 1 | `RetrieveScoped` 为纯函数、线程安全，调用前后状态不变。 |

> **A11 明细**：夹具为一条含 5 个块的条目，查询命中中间块「标记三」。普通检索只返回命中块；开启 `expandNeighbors` 后，结果包含前一块「标记二」、命中块「标记三」、后一块「标记四」，不包含更外侧的「标记一」「标记五」；`Snippet` 仍只含「标记三」，展开后的正文长度大于原始命中块。这验证了「模型看到前后文、引用摘录仍取命中块」。
>
> **A12 明细**：夹具为「甲书」「乙书」各 4 条、均命中「费曼学习法」；`topK=6`、`maxChars=12,000` 时结果共 6 条，甲书 3 条、乙书 3 条，无重复条目，且只返回两本已选书。这验证了补位阶段按书轮转而不是由归一化分数高的一本书拿走剩余名额。
>
> A11 使用 6,000 字预算的夹具验证邻块边界；A12 使用 `topK=6` / 12,000 字预算验证两书各 3 条。二者都由真实书单老师两问的结果进一步佐证。

## 9. Mock 三协议探针：21 / 21

日志：[mock-protocols-probe-v131.log](../build-logs/mock-protocols-probe-v131.log)。结果 `MOCK_PROTOCOLS_PROBE_OK`。

- **OpenAI 兼容**：`GET /v1/models`；非流式（测试连接、带参考来源与 2 张图片、无资料来源）；SSE 流式（带参考来源与 1 张图片）；缺少 Authorization 时返回 401 JSON `error.message`。
- **Claude**：非流式（测试连接、普通消息、带 2 张 base64 图片）；SSE 流式；`GET /v1/models`（`x-api-key` + `anthropic-version`）；缺少/空 Key 返回 401，缺少 `anthropic-version` 返回 400。
- **Gemini**：`GET /v1beta/models?key=...`；`:generateContent` 非流式（测试连接、普通消息、带 2 张 inline_data 图片）；`:streamGenerateContent?alt=sse` 流式；缺少/空 key 返回 401；兼容 Base URL 以 `/v1` 结尾。
- **日志脱敏**：服务器日志仅含 protocol / stream / images / status 等允许字段，不含 Key、鉴权头或请求体；结果 **21 项 PASS / 0 FAIL**。
- 探针不读取真实 Key；Claude 与 Gemini 仅经过本地 Mock，不代表真实厂商服务行为。

## 10. 真实 DeepSeek：读图与书单老师两问

### 10.1 凭据处理

- 真实 Key 只存在于本机密钥文件，由 [tools/deepseek-bridge.js](../tools/deepseek-bridge.js) 进程读取并转发；`DEEPSEEK_KEY_FILE` 可指定路径。
- App 内模型「DeepSeek 真实测试」只保存 `bridge-dummy-key`；状态 JSON、日志、截图不包含该占位值或真实 Key。
- 本轮真实 DeepSeek 请求只发生在 `v11-images` 与真实书单老师两问；`v11-persist` 只是对 `v11-images` 留下的真实对话做持久化核对，不再请求模型。其余测试均为 Mock / 占位 Key。真实调用可能产生少量 DeepSeek 费用，由提供 Key 的账号承担。

### 10.2 真实读图（v131-release-images.log：9 PASS / 0 FAIL）

日志：[v131-release-images.log](../build-logs/v131-release-images.log)，结束标记 `V11_IMAGES_E2E_OK`。

| 步骤 | 结果 |
| --- | --- |
| I1 | 0 模型空状态；通过真实界面添加「DeepSeek 真实测试」，真实 `/models` 返回 `deepseek-flash` / `deepseek-v4-pro`；API 测试连接成功（507 ms，模型回复「连接成功」）；App 内占位 Key，状态无 Key。 |
| I2 / I2b | 开始对话选中 DeepSeek 真实测试与 3 个种子知识库；待发送 JPEG 缩略图（640×400）、仅图片可发送。 |
| I3 | 仅图片发送真实 DeepSeek：读图回答 **2 + 2 = 4**，标题「图片提问」，无来源、无错误。 |
| I4 / I4b | 图片预览打开/关闭；纯文本追问「间隔重复是什么？」得到真实回答；来源默认折叠，展开后 2 条引用可见。 |
| I5 | 移除待发送图片后发送按钮禁用。 |
| I6 | 设置页仅 1 个已配置模型；编辑时 Key 不回显，提示「已有密钥保存在系统安全存储中」，关闭不保存。 |
| I9 | 最终 1 个对话、2 user / 2 assistant、0 错误、1 张图；当前 AI 与 3 个引用正确。 |

> 脚本中的断言编号为 I1、I2、I2b、I3、I4、I4b、I5、I6、I9，共 9 条 PASS；没有 I7 / I8 断言。`v11-persist-before` 3 条与 `v11-persist-after` 7 条继续验证重启、状态落盘（`stateBytes=329003`、1 个图片文件、无 base64）、密钥不回显与重置清空图片。

### 10.3 真实书单老师两问

日志：[v131-mao-real-api.log](../build-logs/v131-mao-real-api.log)（Release v1.3.1，`mao-real-chat.js` 两次问答，首条即诗词）。

| 老师 | 问题 | 耗时 | 来源 | 错误 | 结果摘要 |
| --- | --- | --- | --- | --- | --- |
| 诗词老师 | 请根据书中的原文回答：《沁园春·雪》里写了哪些景物和人物？引用时请标出来源编号。 | 7.663 秒 | 3 条 | 0 | 逐句引用「北国风光，千里冰封，万里雪飘」「望长城内外，惟余莽莽」「大河上下，顿失滔滔」「山舞银蛇，原驰蜡象」「须晴日，看红装素裹」「惜秦皇汉武…唐宗宋祖…成吉思汗…」等，解释注释与写作背景，结尾按老师教学方式提出思考题。 |
| 两论老师 | 请比较《实践论》和《毛泽东早期文稿》在学习和实践问题上的看法，说明两本书各自的侧重点，并标出来源编号。 | 15.844 秒 | 6 条（两书各 3） | 0 | 取到《实践论、矛盾论》第 **3、18、32** 页，能依据 [4] 等正文讨论「实践—认识—再实践—再认识」，同时依据《毛泽东早期文稿》（讲授、修养、团体、潜在态度等）；最终回答仍声明比较只就所选材料而言，区分早期文稿的修身箴言与《实践论》的系统认识论，不把第 3 页编者文字冒充《实践论》原文。 |

- 两问均流式完成，界面无错误；教师/书单快照、标题、教师 chip 与来源卡片正常。
- 回答文字可能因模型版本、采样与上下文变化而不同；上表只记录本轮结果，不构成对后续回答的保证。
- **补充证据**：最终 APK 上六位老师全部使用真实 DeepSeek 再跑一遍（[v131-mao-real-six-teachers.log](../build-logs/v131-mao-real-six-teachers.log)），全部 0 错误，引用 5/6/6/6/6/6，两论 3+3；该日志作为补充，不改变第 6 节与上面的受控 Mock 统计。

### 10.4 修复前后对照（A11 的真实效果）

| 阶段 | 构建 / 日志 | 诗词老师结果 |
| --- | --- | --- |
| 邻块扩展前 | 中间构建（早于最终 Release；[build-v131-debug-01.log](../build-logs/build-v131-debug-01.log)），日志 [mao-books-real-api.log](../build-logs/mao-books-real-api.log) | 11.382 秒、3 条来源、0 错误；模型说资料里「只出现了标题和写作时间，并没有收录这首词的词句」，并明确拒绝「凭印象补写诗句当作原文引用」。两论老师同一轮 23.622 秒、6 条来源，当时也只能看到第 3 页材料。 |
| 邻块扩展后（轮转配额前，中间复测） | [mao-books-real-poetry-retest.log](../build-logs/mao-books-real-poetry-retest.log) | 10.924 秒、5 条来源、0 错误；逐句引用完整词句并解释。 |
| 邻块扩展 + 按书轮转配额（最终 Release v1.3.1） | [v131-mao-real-api.log](../build-logs/v131-mao-real-api.log) | 诗词老师 7.663 秒、3 条来源、0 错误，逐句引用完整词句并解释，结尾提出思考题；两论老师 15.844 秒、6 条来源（两书各 3），取到第 3、18、32 页。 |

> 修复内容：每个命中块连同同条目前后各一块（共最多约 3 块），老师资料预算从 6,000 提高到 12,000 字；引用摘录仍取命中块；多书补位改为按书轮转配额。修复前模型只看到 560 字命中块，修复后能看到跨块的诗句与注释；轮转前两论老师只能取到第 3 页，轮转后取到第 3、18、32 页。该对照说明这两项改动对真实模型有效，但不代表所有问题都能得到完整回答。

### 10.5 最终真实书状态

- 8 个对话：6 个 Mock 真实书问题 + 2 个真实 DeepSeek 问题；每个对话 2 条消息（1 问 1 答），教师与书单快照正确。
- 6 位老师：诗词老师（1 本）、两论老师（2 本）、选集·EPUB / PDF / MOBI / TXT 老师（各 1 本）。
- 2 个模型：「书籍测试 Mock」（本地 Mock）与「DeepSeek 真实测试」（本机 bridge 的 `deepseek-flash`）。
- 全部对话 0 错误；真实模型回答文本见日志与截图，截图不含 Key。

## 11. 长书实测摘要（Release v1.3.1）

完整数据、哈希、六位老师逐问与边界见 [真实书籍长文测试报告](LONG-BOOK-TEST.md)。

| 文件 | 格式 | 字节数 | 条数 | 导入正文合计字符 |
| --- | --- | --- | --- | --- |
| 实践论、矛盾论.pdf | PDF | 1,124,576 | 57 | 42,522 |
| 毛泽东早期文稿.txt | TXT | 537,417 | 98 | 261,181 |
| 毛泽东诗词.txt | TXT | 38,962 | 6 | 16,187 |
| 毛泽东选集·TXT.txt | TXT | 3,948,663 | **589** | 1,957,785 |
| 毛泽东选集·EPUB.epub | EPUB | 2,918,518 | **673** | 1,886,711 |
| 毛泽东选集·MOBI.mobi | MOBI | 11,373,932 | **557** | 1,862,582 |
| 毛泽东选集·PDF.pdf（2,480 页） | PDF | 16,438,771 | **2,479** | 1,952,772 |
| **合计** | 4 种格式 | **36,380,839** | **4,459** | **7,979,740** |

- 7 个文件全部导入，Toast 均无「已仅导入 / 截断」提示；加 3 个示例知识库 15 条后为 **10 个知识库 / 4,474 条**。
- 导入后状态 `zhiyu-state.json` 为 **25,104,516 字节（约 25.1 MB）**，是 4 种《选集》副本同时导入的极端副本测试；6 位老师、2 个模型、8 个对话。
- PDF 2,480 页约 **41 秒**导入；末条为「第 2480 页」，正文为「版本信息 / V1.00 (2016.05.31)，初版完成。/ 2480/2480」，证明读到全书末页。TXT 末条「序言（277/277）」、EPUB 末条「版本信息」、MOBI 末条「第七卷（静火版）（98/98）」同样表明各格式已导入至末尾。
- **v1.3.0 对照**：旧日志 [mao-books-import.log](../build-logs/mao-books-import.log) 与 [mao-books-import-rest.log](../build-logs/mao-books-import-rest.log) 显示 TXT / EPUB / MOBI / PDF 均只导入 400 条并提示省略；PDF 只导入前 400 条（到第 401 页附近），MOBI 书名显示为哈希 `54d361e073144016b8585f2488b1b04c`。v1.3.1 已修复。
- **六位书单老师受控 Mock 提问**（[v131-mao-chat-ui.log](../build-logs/v131-mao-chat-ui.log)）：显式选择「书籍测试 Mock」模型，全部 0 错误、耗时约 2.1–2.6 秒；引用条数为 5 / 6 / 6 / 6 / 6 / 6，两论老师为 **3+3**；PDF 老师引用出现第 368、369、386、442、505、798 页等靠后页码；菜单、标题、教师 chip、书单引用正常。Mock 回答为模板，仅验证检索与界面。

## 12. 升级迁移：schemaVersion 3（未变）

[v12-migration 套件](../tests/e2e-v12-migration.js) 与 [v131-release-migration.log](../build-logs/v131-release-migration.log) 验证：

- 测试停止应用后，向应用私有目录写入 `schemaVersion=1` 状态，包含旧内置助手、4 个旧预置（DeepSeek / 通义千问 / 智谱 GLM / 自定义）、「我的学习模型」、用于保留的「保留模型」（OpenAI 兼容 / study-model-x）与「保留 Claude」（Claude / claude-mock）；`lastProviderId` 指向被移除的旧预置。
- MIG-1：重启后模型列表只有「保留模型」与「保留 Claude」，无旧内置助手、旧预置、「我的学习模型」或空状态。
- MIG-2：触发保存后 `schemaVersion=3`、`lastTeacherId=""`、`lastProviderId=""`；旧对话 `teacherId=""`，`knowledgeBaseIds` 2 项、2 条消息（user / assistant）与 1 条来源保留。
- MIG-3：迁移后仍可重置回 3 知识库 / 15 条 / 0 对话 / 0 模型。
- v1.3.1 未改 schema，仍为 3；迁移样本为 v1.1 状态，实现同时兼容缺 `Teachers` / `teacherId` 字段的旧 v2 状态。

**验证边界**：注入状态不含 Key，保留模型显示「待配置 Key」；测试只读写非敏感状态文件，**未读取系统安全存储**；应用启动时对被移除模型后台清理安全存储 Key 的行为，未在本次测试中直接读取核对。

## 13. 持久化、真实 Key 与隐私检查

- **最终长书状态**：只读拉取最终 `zhiyu-state.json` 做结构检查：10 个知识库 / 4,474 条、6 位老师、2 个模型、8 个对话；递归属性名未发现 `key` / `secret` / `token` / `authorization` 字段；文件中未出现 `dummy`、`bridge-dummy-key` 或 `sk-` 字面值。状态只保存解析正文与模型配置，不保存真实 Key。
- **图片持久化**（V11-P7a）：`imageFiles=1`、`jsonValid=true`、`hasDataImage=false`、`hasJpegBase64Fragment=false`、`hasDummyKey=false`、`providerHasKeyField=false`、`providers=1`、`stateBytes=329003`；编辑弹窗显示已存密钥提示且 Key 不回显。
- **重置**：图片持久化 `after` 用例重置后 3 KB / 15 条 / 0 对话 / 0 模型、`chat-images` 图片数 0、状态无图片 base64。
- **App 内 Key**：所有测试模型（Mock 与真实 bridge）在 App 内只保存占位 Key；真实 DeepSeek Key 仅由 bridge 进程读取本机密钥文件，bridge 日志只记录请求元数据。
- **日志**：Mock 请求日志、bridge 日志与测试日志不含 Key、鉴权头、请求体或用户真实数据；仅含计数、协议、状态与 `marker=1/0`。
- **截图**：5 张 v1.3.1 截图不含 Key；真实回答截图显示「DeepSeek 真实测试」但未显示 API Key 配置。
- **真实 Key 字面值全量扫描**：交付前重新执行以真实 Key 为基准的扫描（Key 只在内存中比对，不写入日志）：解包后的源码包 **413 个文件 0 命中**；解包后的 APK **1,101 个文件 0 命中**；`deliverables/` 原始交付目录 **39 个文件 0 命中**。扫描不等同于完整隐私审计。

## 14. 截图

v1.3.1 截图位于 [deliverables/screenshots](../deliverables/screenshots)：

| 截图 | 内容 |
| --- | --- |
| [zhiyu-v131-01-books.png](../deliverables/screenshots/zhiyu-v131-01-books.png) | 10 个知识库 / 4,474 条；展示 PDF 2,479、MOBI 557、EPUB 673、TXT 589。 |
| [zhiyu-v131-02-teachers.png](../deliverables/screenshots/zhiyu-v131-02-teachers.png) | 「我的老师」（六位真实书老师，可横向滑动）、开始新对话与 8 个最近对话。 |
| [zhiyu-v131-03-real-answer.png](../deliverables/screenshots/zhiyu-v131-03-real-answer.png) | 真实 DeepSeek 逐句引用《沁园春·雪》。 |
| [zhiyu-v131-04-real-sources.png](../deliverables/screenshots/zhiyu-v131-04-real-sources.png) | 展开真实回答的 3 条《毛泽东诗词》来源。 |
| [zhiyu-v131-05-pdf-citations.png](../deliverables/screenshots/zhiyu-v131-05-pdf-citations.png) | PDF 老师《论持久战》来源第 368–798 页；模型标注为「书籍测试 Mock」。 |

> 截图中「书籍测试 Mock」是本地模拟模型；「DeepSeek 真实测试」是经本机 bridge 的真实 DeepSeek，App 内为占位 Key；截图不含 Key。v1.3.0 的 9 张历史截图仍在同一目录。

## 15. 未覆盖项与限制

1. **真实模型范围**：真实服务只验证了 DeepSeek（经本机 bridge，用户现有 Key）；Claude 与 Gemini 只用本地协议 Mock 验证，未使用真实 Anthropic / Google Key。真实 DeepSeek 主表为读图套件与两问书单老师测试，另有六位老师全部使用真实 DeepSeek 的补充运行；这些结果不代表长期稳定性或所有问题的回答质量。
2. **设备矩阵**：仅 Android 17（API 37）x86_64 模拟器 `CSharp_API37`；未覆盖 Android 7–16、arm64 真机、平板、折叠屏、不同厂商 WebView 或 TalkBack。
3. **发布签名**：APK 使用 Android Debug 证书，只适合验收；正式上架需自有发布证书、重新签名与商店合规。
4. **长书与存储边界**：单文件 40 MB、单次 6,000 条、解析阶段单条约 12,000 字、存储单条 20,000 字 / 每库 6,000 条；达到上限仍会截断或拒绝，**不保证所有书都能完整导入**。本轮只验证 7 个外部文件；PDF 2,480 页模拟器约 41 秒，4 份《选集》同时导入使状态达 25.1 MB（极端副本测试，不代表日常）。v1.3.0 中已按 400 条截断的知识库不会自动补全，需重新导入。
5. **老师上下文**：多书按书轮转配额在两书候选充足时各 3 条，候选不足或预算耗尽时仍由其他书补位；每个命中块最多带同条目前后各一块、整体约 12,000 字，不保证整本书进入上下文；引用摘录仍取命中块，模型可能忽略部分资料或引用不当。六位老师 Mock 回答是模板，不能用于评价内容质量；真实内容质量主表验证了诗词与两论两问，另有六位老师真实补充运行，仍不是全面质量评估。
6. **电子书限制**：不支持 DRM/加密电子书（不进行解密或绕过）；扫描件或纯图片 PDF 无 OCR；EPUB 纯图片无正文会报错；PDF 中文空格清理存在「第一章 海风」→「第一章海风」的小限制。导入后只保存已解析正文与引用，不保留原始电子书文件字节。
7. **迁移验证边界**：未直接读取系统安全存储核对旧 Key 后台清理；注入状态不含 Key；迁移日志只在 Release 留存。Debug 本轮只验证构建，未运行 Debug E2E。
8. **测试书版权**：7 个测试书文件仅本机 `.test-books/` 使用，来源仓库未见 LICENSE，本项目未获得再分发授权；不随 APK、源码包或交付目录分发。报告只引用极短词句作为功能证据，不整段复制书稿。
9. **真实 Key 扫描**：已执行真实 Key 字面值扫描（源码包 413 / APK 1,101 / 交付目录 39 个文件，均 0 命中）；真实 Key 未写入任何文档、日志、截图或仓库。
10. **其他未专项覆盖**：8 本大书同时进入老师书单的最坏延迟、中文输入法/软键盘、TalkBack 真机交互、系统分享面板接收方、存储写满、生成中被系统回收或杀进程、长时间稳定性；真实 DeepSeek 调用产生的费用由提供 Key 的账号承担。

## 16. 复现命令

以下命令在普通终端中执行；先保证模拟器 `CSharp_API37` 已启动、`adb` 可用、Node.js 与 .NET SDK 11 可用。E2E 依赖状态，请按顺序运行，不要跳过重置/重启步骤。

```powershell
# 0) 安装 Release APK（v1.3.1）
adb install -r deliverables\ZhiYu-v1.3.1-android.apk
```

先运行书单老师新功能套件（脚本自行在 8787 启停 Mock，并启用 `MOCK_TRACE_MARKER`；请先确认 8787 空闲）：

```powershell
node tools\reset-and-wait.js
node tests\e2e-v13-teachers.js
node tools\reset-and-wait.js
```

启动 Mock 8787（终端 A）：

```powershell
node tools\mock-openai-server.js
```

端口反向映射（终端 B）：

```powershell
adb reverse tcp:8787 tcp:8787
```

执行回归套件（模型、知识库、导入与对话、设置、持久化、文档导入）：

```powershell
node tests\e2e-v12-models.js
node tests\e2e-knowledge.js
node tests\e2e-import-and-chat.js
node tests\e2e-settings-and-management.js
node tests\e2e-persistence-before.js
node tools\restart-and-wait.js
node tests\e2e-persistence-after-reset.js

node tools\reset-and-wait.js
node tests\e2e-v11-docs.js
```

真实图片套件与图片持久化套件需要**你自备真实 DeepSeek Key**。真实 Key 只能放在本机密钥文件中并交给 bridge 进程读取；不要在命令行、日志、截图或仓库中粘贴 Key。App 内 Key 仍填 `bridge-dummy-key` 占位值（`e2e-v11-images.js` 已按此设计）。

```powershell
# 终端 C：仅在你已自备真实 DeepSeek Key 并了解计费/隐私时启用
$env:DEEPSEEK_KEY_FILE = "<你的 DeepSeek 密钥文件路径>"
node tools\deepseek-bridge.js

# 终端 B（与 8787 可同时存在）
adb reverse tcp:8788 tcp:8788
```

```powershell
node tests\e2e-v11-images.js
node tests\e2e-v11-persist-before.js
node tools\restart-and-wait.js
node tests\e2e-v11-persist-after.js

# v11-persist-after 结束时已重置；如状态不干净可再重置
node tools\reset-and-wait.js
node tests\e2e-v12-migration.js
```

独立探针（不需要真实 Key）：

```powershell
# 文档解析探针：32 项；日志可保存为 build-logs\docparser-probe-v131.log
dotnet run --project tests\DocParserProbe\DocParserProbe.csproj -c Release

# 核心探针：22 项；日志可保存为 build-logs\teacher-core-probe-v131.log
dotnet run --project tests\TeacherCoreProbe\TeacherCoreProbe.csproj -c Release

# Mock 三协议探针：21 项；日志可保存为 build-logs\mock-protocols-probe-v131.log
node tests\mock-protocols-probe.js
```

**真实书验收复现说明**：本轮用于批量导入、创建六位老师、Mock 提问与真实两问的脚本是 `.test-temp/` 下的临时脚本（`import-mao-books.js`、`mao-setup-teachers.js`、`mao-chat-test.js`、`mao-real-chat.js`），**不随源码包**。如自行复现，请从上述外部仓库在本机下载对应 7 个文件，安装 v1.3.1 APK 后按「重置 → 导入 7 本书 → 创建老师 → 提问」操作；真实两问需先按上一节启动 bridge 并自备 Key。测试书只在本机使用，不得放入仓库或交付包。

## 17. 日志索引

### 构建

- [build-v131-release-03.log](../build-logs/build-v131-release-03.log)（最终 Release publish 成功并产出 APK）
- [build-v131-release-02.log](../build-logs/build-v131-release-02.log) · [build-v131-release-01.log](../build-logs/build-v131-release-01.log)（中间构建，不作为最终证据）
- [build-v131-debug-02.log](../build-logs/build-v131-debug-02.log)（最终代码 Debug，0 警告 / 0 错误）
- [build-v131-debug-01.log](../build-logs/build-v131-debug-01.log)（邻块修复前中间构建）

### Release E2E（12 个日志，101 PASS / 0 FAIL）

- [v131-release-e2e-teachers.log](../build-logs/v131-release-e2e-teachers.log) — `V13_TEACHERS_E2E_OK`，14 PASS
- [v131-release-v12-models.log](../build-logs/v131-release-v12-models.log) — `V12_MODELS_E2E_OK`，9 PASS
- [v131-release-v12-knowledge.log](../build-logs/v131-release-v12-knowledge.log) — `KNOWLEDGE_E2E_OK`，16 PASS
- [v131-release-import-chat.log](../build-logs/v131-release-import-chat.log) — `IMPORT_CHAT_PART1_OK`，11 PASS
- [v131-release-settings.log](../build-logs/v131-release-settings.log) — `SETTINGS_MANAGEMENT_E2E_OK`，7 PASS
- [v131-release-persist-before.log](../build-logs/v131-release-persist-before.log) — `PERSISTENCE_BEFORE_OK`，3 PASS
- [v131-release-persist-after.log](../build-logs/v131-release-persist-after.log) — `PERSISTENCE_AFTER_AND_RESET_OK`，5 PASS
- [v131-release-docs.log](../build-logs/v131-release-docs.log) — `V11_DOCS_E2E_OK`，14 PASS
- [v131-release-images.log](../build-logs/v131-release-images.log) — `V11_IMAGES_E2E_OK`，9 PASS（真实 DeepSeek）
- [v131-release-v11-persist-before.log](../build-logs/v131-release-v11-persist-before.log) — `V11_PERSIST_BEFORE_OK`，3 PASS
- [v131-release-v11-persist-after.log](../build-logs/v131-release-v11-persist-after.log) — `V11_PERSIST_AFTER_AND_RESET_OK`，7 PASS
- [v131-release-migration.log](../build-logs/v131-release-migration.log) — `V12_MIGRATION_E2E_OK`，3 PASS

### 探针

- [docparser-probe-v131.log](../build-logs/docparser-probe-v131.log) — 32 / 32 PASS
- [teacher-core-probe-v131.log](../build-logs/teacher-core-probe-v131.log) — 23 / 23 PASS，`TEACHER_CORE_PROBE_OK passed=23`
- [mock-protocols-probe-v131.log](../build-logs/mock-protocols-probe-v131.log) — 21 / 21 PASS，`MOCK_PROTOCOLS_PROBE_OK`

### 真实书测试

- [v131-mao-import.log](../build-logs/v131-mao-import.log) — 7 文件导入，`MAO_BOOK_IMPORT_OK count=7`
- [v131-mao-setup.log](../build-logs/v131-mao-setup.log) — 六位老师创建成功
- [v131-mao-chat-ui.log](../build-logs/v131-mao-chat-ui.log) — 六位老师 Mock 提问
- [v131-mao-real-api.log](../build-logs/v131-mao-real-api.log) — 真实 DeepSeek 两问
- [v131-mao-real-six-teachers.log](../build-logs/v131-mao-real-six-teachers.log) — 最终 APK 上六位老师全部使用真实 DeepSeek 的补充运行
- [real-deepseek-bridge.log](../build-logs/real-deepseek-bridge.log) — bridge 请求元数据日志
- [mao-books-real-api.log](../build-logs/mao-books-real-api.log) — 邻块修复前真实对照（中间构建）
- [mao-books-real-poetry-retest.log](../build-logs/mao-books-real-poetry-retest.log) — 邻块扩展后中间复测
- [v131-mao-reset.log](../build-logs/v131-mao-reset.log) · [v131-final-relaunch.log](../build-logs/v131-final-relaunch.log) — 长书测试前后的重置/重启记录

### 历史对照（非本轮 v1.3.1 结果）

- [mao-books-import.log](../build-logs/mao-books-import.log) · [mao-books-import-rest.log](../build-logs/mao-books-import-rest.log) — v1.3.0 的 400 条截断与 MOBI 哈希书名对照
- `build-logs/v13-release-*.log` — v1.3.0 的 9 个 Release E2E 日志（82 PASS）
- `build-logs/v12-release-*.log`、`v12-docparser-probe.log`、`teacher-core-probe.log`、`mock-protocols-probe.log` — v1.3.0 / v1.2 历史探针与套件

### 截图与夹具

- [deliverables/screenshots](../deliverables/screenshots) — v1.3.1 的 5 张截图与历史截图
- [tests/fixtures/docs](../tests/fixtures/docs) — 文档夹具
- [tests/fixtures/vision-question.png](../tests/fixtures/vision-question.png) — 图片问答夹具（本轮图片套件使用）

---

**最终登记日期：2026-12-30。**

知屿科技（虚构）· 知屿 ZhiYu v1.3.1 测试与验收报告
