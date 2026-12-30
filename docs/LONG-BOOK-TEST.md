# 知屿 ZhiYu v1.4.0 真实书籍长文测试报告

- **报告日期**：2026-12-30
- **被测对象**：v1.4.0 Release，versionName `1.4.0`，versionCode `6`，包名 `com.zhiyulabs.zhiyu`
- **最终交付 APK**：[ZhiYu-v1.4.0-android.apk](https://github.com/ReidDuan/ZhiYu/releases/download/v1.4.0/ZhiYu-v1.4.0-android.apk)；34,034,403 字节，SHA-256 `763B0BEF3D3A59A908609BF25B45E98BD18949F8790D31439EF7534CF33BF9ED`（最终构建，[build-v140-release-11.log](../build-logs/build-v140-release-11.log)；Debug 为 [build-v140-debug-20.log](../build-logs/build-v140-debug-20.log)）
- **长文 / 导入实测所用构建**：v1.4.0 Release **早期 UI 清理前构建**；34,067,001 字节，SHA-256 `5DE4D511189369D1E982AD855134A7E28791BB0EAFD439CD0E15EAB2C8FC63DC`（[build-v140-release-01.log](../build-logs/build-v140-release-01.log)）。主题、预设文本、平铺、UI 清理、图标与启动器资源只改界面 / 资源，不改导入解析路径；release-06（最终 Release 之前一轮）复验主题 / 平铺 / 预设，四块 UI 删除与页脚贴底在 release-04 验证并保持有效；最终 Release-11 完成安装、最终图标（v3 + 签名、浅暖白 `#FFFDF2` 底；`appicon.svg` / `appiconfg.svg` / `splash.svg` / `BrandMark.razor` 中原纯白填充均已改为 `#FFFDF2`，主界面其他 CSS 白色未改）+ 自定义无 monochrome 自适应图标验证及主题 / 主页结构 smokes（最终审计见 [v140-release-11-final-audit.log](../build-logs/v140-release-11-final-audit.log)），未重跑全部 E2E 或长书导入；DeepSeek / Mock 核心回归在同版本 release-03 构建上完成，见 [测试与验收报告](TEST-REPORT.md)。
- **签名**：沿用 Android Debug 证书（`CN=Android Debug`，`O=Android, C=US`）的验收签名方式，仅适合验收。
- **测试设备**：Android 17（API 37）x86_64 模拟器 `CSharp_API37`（Pixel 6，1080×2400，420 dpi）
- **测试模型**：本地 Mock / DeepSeek Mock（`deepseek-mock`、`zhiyu-mock`）；真实 DeepSeek 经本机 bridge 8788（模型 `deepseek-flash`，App 内为占位 Key）。长书导入专项本身不依赖模型。
- **结论**：v1.4.0 的长 PDF 实测 2,480 页中 2,479 个非空页，每页恰好 3 条，共 **7,437 条**，导入约 **42.809 秒**，未触发 20,000 条上限；同一 31,075 字节 TXT 按细 / 粗 / 自定义 200–400 分别得到 **14 / 4 / 28 条**；2 页样例 PDF → 6 条、57 页真实 PDF → 171 条，验证 PDF 忽略粒度、固定每页三带。与最终 Release 同一版本的 release-03 构建（之后仅改主题、预设文本、平铺、AppShell 外观与图标品牌资源）完成真实 DeepSeek（非长书专项）同一对话两轮问答：首轮 18.182 秒、0 错误、24 条联网来源；第二轮追问 30.984 秒、0 错误、19 条去重后的联网来源。更早的 release-02 为 18.826 秒 / 16 条与 19.191 秒 / 11 条，release-01 为 18.007 秒 / 13 条与 14.825 秒 / 16 条，均仅作补充。最终 Release-11 完成安装、最终图标（浅暖白 `#FFFDF2` + 无 monochrome 自适应图标）/ 启动器验证与主题 / 主页结构 smokes，未重跑长书导入或 DeepSeek E2E。

> 本报告是 v1.4.0 长文导入测试的核心记录。测试书与长 PDF 仅存于本机 `.test-books/` / `.test-temp/`，**不随 APK、源码包或交付目录分发**；来源仓库未见 LICENSE，本项目未获得其再分发授权。报告只引用极短词句作为功能证据，不整段复制书稿。v1.3.1 的 7 文件 / 4,459 条测试原文保留在文末历史附录，**不是 v1.4.0 本轮结果**。

## 1. 测试来源与合规边界

- **来源仓库**：`https://github.com/M0rtzz/Selected-Works-of-MaoTseTung`（与 v1.3.1 相同的外部测试书来源）。
- **测试方式**：从该仓库下载测试文件到本机 `.test-books/` / `.test-temp/` 目录，通过知屿 App 的真实导入界面逐个导入；下载与导入脚本只用于本机验收，**不随源码包分发**。
- **许可状态**：该仓库未见 LICENSE。本项目未获得其再分发授权，因此：
  - 测试书与长 PDF 文件不放入源码包、APK、`deliverables/`、`tests/fixtures/` 或任何交付物；
  - 不在文档中给出单个书文件的下载直链，只记录来源仓库、文件清单、字节数与本机测试结果；
  - 报告与截图只使用极短词句和来源卡片摘要作为功能证据。
- **测试用途**：仅验证长文解析、PDF 三带、导入粒度、导入上限、本地存储与引用；不代表对书稿内容、版本校勘或版权的任何主张。

## 2. v1.4.0 测试文件与导入结果

| 文件 | 格式 / 规模 | 粒度 | 导入条数 | 耗时 | 证据 |
| --- | --- | --- | ---: | ---: | --- |
| v140-pdf-sample.pdf | PDF，2 页样例 | 固定（PDF） | **6** | 1.758 秒 | [v140-doc-import.log](../build-logs/v140-doc-import.log) |
| v140-pdf-real.pdf | PDF，57 页真实文件 | 固定（PDF） | **171** | 2.340 秒 | 同上 |
| 同一 TXT | 31,075 字节 | 细（默认 300–800） | **14** | 0.841 秒 | 同上 |
| 同一 TXT | 31,075 字节 | 粗（2200–3000） | **4** | 0.853 秒 | 同上 |
| 同一 TXT | 31,075 字节 | 自定义 200–400 | **28** | 0.830 秒 | 同上 |
| v140-pdf-long.pdf | PDF，2,480 页（2,479 个非空页） | 固定（PDF） | **7,437** | **42.809 秒** | [v140-longpdf-import.log](../build-logs/v140-longpdf-import.log) |

说明：

- 2 页样例 PDF 与 57 页真实 PDF 均按「每页上/中/下 3 条」得到 6 条与 171 条；导入日志中 UI 仍选中「细 300–800 字/条 · 默认」，但 PDF 条数不受其影响，直接证明 **PDF 忽略粒度选项**。
- 57 页真实 PDF 在 v1.3.1 历史测试中为《实践论、矛盾论》PDF（1,124,576 字节）；v1.4.0 日志只记录页数与条数，文件身份沿用同一外部来源。2,480 页长 PDF 在 v1.3.1 历史测试中为《毛泽东选集》PDF（16,438,771 字节）；v1.4.0 日志显示导入后知识库名《毛泽东选集》、共 7,437 条。
- 同一 31,075 字节 TXT 在细 / 粗 / 自定义 200–400 下得到 14 / 4 / 28 条：粒度越细条目越多；粗粒度实际块长 1960–2986，尾块可低于 2200，因此「粗 2200–3000」是目标区间而非每条硬边界。
- 所有导入 Toast 只显示实际条数，无「已仅导入 / 截断」提示（除达到上限的专项探针用例外）；导入结果以知识库卡片与 Toast 为准。

## 3. v1.4.0 的 PDF 三带、粒度与上限

| 能力 | v1.4.0 行为 | 证据 |
| --- | --- | --- |
| PDF 拆分 | 每个有文字的非空页按正文垂直范围分上/中/下三带，标题「第 N 页（上）/（中）/（下）」；任一带为空或词序不一致时回退为整页正文按顺序分 3 段；每页至少 3 条（有效文字不足 3 字的极端页保留 1 条，空白页跳过）；单带 >8,000 字继续拆块并加「（i/n）」 | 2 页样例 6 条、57 页 171 条、2,480 页 7,437 条；`DocParserProbe` 38 / 38 |
| 导入粒度 | TXT / Markdown / EPUB / MOBI / AZW / AZW3：细 300–800（默认）、中 800–1600、粗 2200–3000、自定义 100–8000（最小≤最大）；有章节与无章节正文都按粒度切；PDF 忽略粒度 | 同一 TXT 细 / 粗 / 自定义 → 14 / 4 / 28 条；`DocParserProbe` 粒度用例 |
| 单本上限 | **20,000 条**；单文件 40 MB；JSON 64 MB / 每库 20,000 条；单条存储 20,000 字、解析阶段单条约 12,000 字；达到上限仍可能截断 | `DocParserProbe`「超过 20000 条截断并写明 Notice」；长 PDF 7,437 条未触及上限 |
| 旧库 | v1.3.1 及更早版本导入的知识库不会自动重切；旧单本上限 6,000 条、PDF 每页一条为历史行为 | 发布说明与用户指南；旧库需重新导入 |
| 不支持项 | 扫描件/纯图片 PDF 无 OCR；DRM/加密电子书不导入、不解密 | `DocParserProbe` 错误矩阵；界面提示 |

> **为什么 20,000 条**：v1.4.0 长 PDF 已达到 7,437 条（v1.3.1 单本 6,000 条上限无法容纳），提高上限是为更长的书留出余量；同时单书仍受 40 MB 文件、单条约 12,000 / 20,000 字与 20,000 条多重上限约束，不承诺任意书籍都能完整导入。

## 4. 导入后的状态规模与内容

| 指标 | 值 |
| --- | --- |
| 长 PDF 知识库 | 《毛泽东选集》PDF，**7,437 条**（每页 3 条） |
| 导入后状态文件 | `zhiyu-state.json` **8,299,386 字节**（约 7.9 MB） |
| 当时知识库 / 条目 | 9 个知识库 / **7,675 条**（含其他样例与粒度测试） |
| 当时模型 / 对话 | 3 个模型 / 16 个对话 / 32 条消息（导入时的测试快照，非最终 Release 当前状态，见下） |
| 导入耗时 | **42.809 秒**（日志 `elapsed=42809` ms） |

- 7,437 条 = 2,479 个非空页 × 3 条；第 1 页无正文被跳过。导入后条目顺序从「第 2 页（上）」开始，标题与正文由 [v140-current3.log](../build-logs/v140-current3.log) 与 [截图](../deliverables/screenshots/zhiyu-v140-05-pdf-three-bands.png) 交叉验证。
- 状态文件只保存解析后的 `KbEntry` 正文与引用，不保存原始书文件字节；8,299,386 字节是含多个样例的测试状态，不代表日常占用，也不是 v1.3.1 的 25.1 MB 极端副本状态。
- **release-06 E2E 时的测试快照（历史证据）**：9 个知识库 / 7,675 条、3 个模型（DeepSeek Mock 测试、普通 Mock 测试、DeepSeek 真实测试）、**16 个对话 / 32 条消息**、主题 `eye`；DeepSeek Mock 预设为普通文本；全部对话平铺（0 分组，16 张卡）；真实 DeepSeek 最新会话为 **4 条消息**（两轮问答），第二轮界面显示 **19 条去重后的联网来源**（release-03 同版本构建）。这只是长书 / E2E 当时的测试数据快照，不是最终 Release 当前设备状态。**最终 Release-11 当前验证快照**为 3 个知识库 / 15 条 / 0 已完成、0 个对话、0 个模型，主题初始 `light`、本机 smokes 后 `eye`；最终 Release-11 已安装（1.4.0 / 6）。两种快照的差异是测试数据不同，不是产品数据丢失或用户数据丢失。

### 4.1 导入耗时与体验

- 2,480 页 PDF 导入约 **42.809 秒**（模拟器）；2 页样例 1.758 秒、57 页 2.340 秒；31,075 字节 TXT 的三种粒度均约 0.83–0.85 秒。
- 首次导入长书需要等待，应用保持前台；该耗时是 Android 17 x86_64 模拟器结果，真机、低端设备与更大文件可能不同。
- 导入长 PDF 后状态文件明显增大，请预留本机存储空间；状态规模与导入条数、正文总量相关。

## 5. 本轮改进点与证据

| 改进 | v1.3.1 / 更早 | v1.4.0 | 证据 |
| --- | --- | --- | --- |
| PDF 拆分 | 每页一条 | 每页上/中/下三带；回退整页分 3 段；空白页跳过；极端短页 1 条 | 2 页 6 条、57 页 171 条、2,480 页 7,437 条；`DocParserProbe` 38 / 38 |
| 导入粒度 | 固定切块 / 整章一条 | 细 / 中 / 粗 / 自定义；有/无章节都按粒度切 | 同一 TXT 14 / 4 / 28 条；`DocParserProbe` 粒度矩阵 |
| 单本上限 | 6,000 条（历史）；更早 400 条 | **20,000 条** | 长 PDF 7,437 条未触发上限；探针 20,000 条截断用例 |
| JSON 上限 | 每库 6,000 条（历史） | 每库 **20,000 条**；文件/文本仍 64 MB、单次 50 库 | 发布说明与用户指南；`AppStore` 上限检查 |
| DeepSeek 对话 | 无思考/联网工具 | 深度思考、智能搜索、独立联网来源；OpenAI 兼容 | 同版本 release-03 构建真实 DeepSeek 两轮：18.182 秒 / 24 条，追问 30.984 秒 / 19 条去重来源；release-03 DeepSeek Mock UI E2E（后续仅改主题/预设文本/平铺/AppShell/图标品牌资源）；最终 Release-11 完成安装、图标 / 启动器验证与 smokes，未重跑 DeepSeek / Mock E2E |
| API 预设 | 无 | 服务商（自动识别 / DeepSeek / 通用）+ 开放 API 预设两种模式（JSON 对象合并进请求体；普通文本作为额外系统指令注入 system，三协议）；校验与拒绝 | `AiCoreProbe` 36 / 36（`ai-core-probe-v140-textpreset.log`）；release-06 普通文本预测试 / 保存；Mock 协议探针 28 / 28 |
| 测试工具 | `zhiyu-mock` 仅普通 Mock | Mock 服务支持 DeepSeek 模式（`deepseek*` 或 thinking / search 触发，旧行为不变） | Mock 协议探针 28 / 28 |

补充说明：

- **为什么 PDF 每页要 3 条**：整页正文作为一条时，长页可能超过 8,000 字并被迫拆块，检索粒度也偏粗；按正文垂直范围分上/中/下三带，能在不改变阅读顺序的前提下提供更细的引用定位。任一带为空或词序不一致时回退整页分 3 段，避免产生无意义或错序条目。
- **为什么粒度对章节生效**：章节标题用于条目语境，但正文仍需按用户选择的粒度切块，避免「≤8000 字整章一条」导致条目过大、检索不准。PDF 是版面结构，统一三带更可预测。
- **为什么旧库不自动重切**：重新切块会改变已有条目、引用与老师书单快照的对应关系，风险高；用户可自行重新导入原文件获得新结构。

## 6. 相关真实 DeepSeek 验证（非长书专项）

v1.4.0 的真实模型验证不以书籍为专项，但与本轮 DeepSeek 功能相关，记录如下（详见 [测试与验收报告](TEST-REPORT.md) 第 8 节）：

- 同版本 release-03 构建真实 DeepSeek（经本机 bridge，`deepseek-flash`）开启深度思考 + 智能搜索：首轮 **18.182 秒、0 错误**，显示完整「深度思考过程」与 **24 条**联网来源，回答引用官方文档并说明 `tools:[{"type":"deepseek_web_search"}]`、thinking disabled/enabled 对应联网搜索/深度思考搜索。
- 同一对话第二轮追问：**30.984 秒、0 错误**，助手消息 1→2 条，显示思考过程与 **19 条去重后的联网来源**，回答继续依据官方文档解释 `tool_choice` 不能强制指定 `deepseek_web_search`，验证历史 `reasoning_content` 回传 + tools 多轮可用；第二轮不新增会话（真实 DeepSeek 最新会话共 4 条消息）。
- 同版本 release-03 构建 DeepSeek Mock UI E2E：两个开关 false→true，**2.087 秒、0 错误**，思考 28 字、2 条联网来源；普通 Mock 不显示按钮、无思考/联网来源，耗时 1.667 秒（后续只改主题 / 预设文本 / 平铺 / AppShell 外观 / 图标品牌资源，未改 DeepSeek 解析与请求选项）。
- 上一轮 / 更早中间构建补充（不作主数字）：上一轮 release-02 为真实 DeepSeek 18.826 秒 / 16 条与 19.191 秒 / 11 条，Mock 2.155 / 1.533 秒；更早 release-01 为 18.007 秒 / 13 条与 14.825 秒 / 16 条；Debug 一次 26.405 秒 / 15 条（未去重）。
- 联网来源是 DeepSeek 服务端搜索返回的公网内容，**不是本地书**，与本地「参考来源」分开；本地书仍由知屿本地检索。服务端工具由 DeepSeek 执行，客户端不执行搜索，模型自行判断是否搜索；开启会带来额外耗时与 Token 费用。

## 7. 截图

截图共 **19 张**（编号 01–19），均位于 [deliverables/screenshots](../deliverables/screenshots)；该目录共 51 个文件，含历史版本截图，另有一张历史命名的 `zhiyu-v140-showcase-home.png`，不计入 19 张编号：

| 截图 | 内容 |
| --- | --- |
| [zhiyu-v140-01-real-answer.png](../deliverables/screenshots/zhiyu-v140-01-real-answer.png) | 真实 DeepSeek 回答、两个开启的按钮（深度思考 / 智能搜索）、思考折叠（早期构建；聊天消息界面未改）。 |
| [zhiyu-v140-02-web-sources.png](../deliverables/screenshots/zhiyu-v140-02-web-sources.png) | 展开的首轮 13 条联网来源（早期构建）。 |
| [zhiyu-v140-03-api-preset.png](../deliverables/screenshots/zhiyu-v140-03-api-preset.png) | 服务商与开放 API 预设（上一轮弹窗、旧预设提示；历史）。 |
| [zhiyu-v140-04-import-granularity.png](../deliverables/screenshots/zhiyu-v140-04-import-granularity.png) | 导入粒度：细 / 中 / 粗 / 自定义（导入页面）。 |
| [zhiyu-v140-05-pdf-three-bands.png](../deliverables/screenshots/zhiyu-v140-05-pdf-three-bands.png) | 7,437 条 PDF 知识库、第 2 页（上）/（中）/（下）条目。 |
| [zhiyu-v140-06-api-cleanup.png](../deliverables/screenshots/zhiyu-v140-06-api-cleanup.png) | 上一轮精简后的模型弹窗：获取模型 → API 测试同一行；旧预设提示，当前见 14。 |
| [zhiyu-v140-07-my-clean.png](../deliverables/screenshots/zhiyu-v140-07-my-clean.png) | 「我的」页：已无关于 / 团队 / 页脚（上一轮清理，清理结果仍有效）。 |
| [zhiyu-v140-08-home-clean.png](../deliverables/screenshots/zhiyu-v140-08-home-clean.png) | 上一轮 UI 清理后的主页：当时仍有 hero 与继续学习，非当前最终主页。 |
| [zhiyu-v140-09-chat-groups.png](../deliverables/screenshots/zhiyu-v140-09-chat-groups.png) | **已撤销的按书籍分组界面（历史，非当前）**：`v140-pdf-real` 5 个、`AI 素养、学习方法、表达与写作` 11 个；最终 Release 已恢复平铺。 |
| [zhiyu-v140-10-home-minimal.png](../deliverables/screenshots/zhiyu-v140-10-home-minimal.png) | 主页精简版：仅统计卡 + 最近对话（以及 header / 页脚）；页脚尚未贴底，内容同当前。 |
| [zhiyu-v140-11-home-footer-bottom.png](../deliverables/screenshots/zhiyu-v140-11-home-footer-bottom.png) | **release-06 E2E 时的测试快照（历史证据，仍然有效）**：统计卡 9 个知识库 / 7,675 条 + 最近对话 + 固定到页面最底部的页脚（底部导航上方）；不是最终 Release-11 当前设备状态。 |
| [zhiyu-v140-12-eye-theme.png](../deliverables/screenshots/zhiyu-v140-12-eye-theme.png) | **release-06 E2E 时的测试快照（历史证据，仍然有效）**：浅色 / 护眼（叶子图标）/ 深色三项，护眼主题已选中；最终 Release-11 的护眼与三项按钮另由最终 smoke 验证。 |
| [zhiyu-v140-13-flat-chat-list.png](../deliverables/screenshots/zhiyu-v140-13-flat-chat-list.png) | **release-06 E2E 时的测试快照（历史证据，仍然有效）**：单个列表平铺 16 个对话，顶部「共 16 个对话 · 按最近更新排序」，无分组；最终 Release-11 当前测试快照对话为空态（0 个对话）。 |
| [zhiyu-v140-14-plain-preset.png](../deliverables/screenshots/zhiyu-v140-14-plain-preset.png) | **release-06 E2E 时的测试快照（历史证据，仍然有效）**：普通文本预设，hint 说明 JSON 对象 / 普通文本两种模式。 |
| [zhiyu-v140-15-icon-new.png](../deliverables/screenshots/zhiyu-v140-15-icon-new.png) | **旧图标中间态（历史，非当前最终图标）**：米黄 `#F4E9CC` 底、实心暖橙圆太阳、翻开书。`launcher-current.png` 为旧图标对照。 |
| [zhiyu-v140-16-home-new-icon.png](../deliverables/screenshots/zhiyu-v140-16-home-new-icon.png) | **旧 Release-07 主页（历史，非当前最终主页）**：旧品牌图形、统计卡 9 个知识库 / 7,675 条与最近对话。 |
| [zhiyu-v140-17-icon-final.png](../deliverables/screenshots/zhiyu-v140-17-icon-final.png) | **当前最终 Release-11 应用抽屉图标**：最终 Release-11 安装后 Android 应用抽屉中的知屿图标——整块浅暖白 `#FFFDF2` 圆形底、无蓝环 / 主题色外环，线稿翻书、卷线太阳、极小 `Reid Duan` 签名。 |
| [zhiyu-v140-18-icon-final-closeup.png](../deliverables/screenshots/zhiyu-v140-18-icon-final-closeup.png) | **当前最终 Release-11 图标近景**：最终 Release-11 应用抽屉图标的 780×780 近景（浅暖白圆底），可见右下角 `Reid Duan` 签名，图形与签名完整在安全区。 |
| [zhiyu-v140-19-home-final.png](../deliverables/screenshots/zhiyu-v140-19-home-final.png) | **当前最终 Release-11 主页**：护眼主题，页头 / 页脚使用最终品牌图形（小尺寸不带签名，BrandMark 背景 `#FFFDF2`），3 个知识库 / 15 条 / 0 已完成、最近对话空态。 |

> 截图不含 API Key；「DeepSeek 真实测试」为经本机 bridge 的真实 DeepSeek，「DeepSeek Mock 测试」「普通 Mock 测试」为本地模拟模型。**当前最终 Release-11 截图为 17（最终 Release 应用抽屉图标：整块浅暖白 `#FFFDF2` 圆形底、无蓝环 / 主题色外环）、18（图标 780×780 近景：浅暖白圆底，图形与签名完整在安全区）、19（最终 Release 护眼主题主页：BrandMark 背景 `#FFFDF2`、3 个知识库 / 15 条 / 0 已完成、最近对话空态）**；**11–14 是 release-06 E2E 快照，仍然有效，但不是最终 Release-11 安装验收的设备当前状态**：11 主页页脚贴底、12 护眼主题与三项按钮、13 平铺全部对话（16 个对话）、14 普通文本预设；15 是旧图标中间态（米黄 `#F4E9CC` 底、实心暖橙圆太阳），16 是旧 Release-07 主页，均为历史，不是当前最终图标 / 主页。01/02 来自早期构建（聊天消息界面未改）；03/06 为旧弹窗与旧预设提示；07 为上一轮「我的」页清理；04/05 为导入页面；08/10 为更早的主页中间态；**09 为已撤销的按书籍分组界面（历史，非当前）**。测试书与长 PDF 不在交付目录，截图只展示 App 界面与短摘录。

## 8. 边界与限制

1. **上限仍是上限**：文档单文件 40 MB、单本最多 20,000 条、解析阶段单条约 12,000 字、存储单条 20,000 字；JSON 文件/文本 64 MB、每库 20,000 条、单次最多 50 个知识库。达到任一上限仍会截断或拒绝，**不保证所有书都能完整导入**。
2. **20,000 不是目标**：v1.4.0 测试长 PDF 为 7,437 条；选 20,000 是为更长书籍留余量，不覆盖任意大小、任意排版的电子书。
3. **旧库不会自动重切**：v1.3.1 及更早版本导入的知识库保持原结构（旧 PDF 每页一条、旧限 6,000 条）；要使用三带、新粒度或 20,000 条上限需重新导入原文件。删除旧知识库会同时从老师书单与对话快照移除该书。
4. **PDF 结构边界**：任一带为空或词序不一致时回退整页正文按顺序分 3 段；有效文字不足 3 字的极端页保留 1 条；空白页跳过；单带 >8,000 字续拆并加「（i/n）」；扫描件/纯图片 PDF 无 OCR；PDF 中文空格清理存在「第一章 海风」→「第一章海风」的小限制。
5. **本机状态为测试状态**：8,299,386 字节来自含其他样例的 7,675 条测试状态，不代表日常占用；长书导入会明显增加存储占用与首次导入等待时间；42.809 秒是模拟器数据。
6. **粒度是目标区间**：粗 2200–3000 按段落/句读尽量贴近，尾块可低于 2200；达到 20,000 条上限时仍可能截断。
7. **不支持的类型不因上限放宽而支持**：DRM/加密电子书不导入、不解密；扫描件或纯图片 PDF 无 OCR；EPUB 纯图片无正文报错。
8. **老师上下文不是全书**：每个命中块连同前后各一块（共最多约 3 块）、总预算约 12,000 字；多书按书轮转配额在两书候选充足时各 3 条，但候选不足或预算耗尽时仍由其他书补位；回答可能只覆盖部分章节；引用摘录指向命中块，模型可能引用不当或忽略资料；教学方式仅为提示词约束。
9. **Mock 与真实模型不同**：DeepSeek Mock 与普通 Mock 只验证开关、解析、检索与界面；与最终 Release 同一版本的 release-03 构建（之后仅改主题、预设文本、平铺、AppShell 外观与图标品牌资源，未改 DeepSeek 解析/请求选项）完成真实模型验证：DeepSeek 深度思考 + 智能搜索的一个对话两轮问答（首轮 18.182 秒 / 24 条来源，第二轮追问 30.984 秒 / 19 条去重来源）；AiCoreProbe **36 / 36** 覆盖三协议普通文本预设；release-06（最终 Release 之前一轮）复验主题 / 平铺 / 预设；最终 Release-11 完成安装、最终图标（v3 + 签名、浅暖白底 + 无 monochrome 自适应图标）与启动器验证及 smokes，未重跑这些 E2E。更早的 release-02 为 18.826 秒 / 16 条与 19.191 秒 / 11 条，release-01 为 18.007 秒 / 13 条与 14.825 秒 / 16 条，另有更早 Debug 补充运行，均仅作补充；Claude / Gemini 未使用真实服务验证，也不构成稳定性或内容质量保证。
10. **真实凭据**：真实 DeepSeek 调用使用用户现有 Key，仅由本机 bridge 读取；App 内只存占位 Key；文档、日志、截图不包含 Key。真实调用可能产生费用。最终真实 Key 扫描：**0 命中**（源码包 **585** 个文件、APK 解包 **1,103** 个文件、交付目录 **62** 个文件）。
11. **测试书版权**：`.test-books/` / `.test-temp/` 中的测试文件仅用于本机验收，不随包分发；来源仓库未见 LICENSE，本项目未获得再分发授权。报告只引用极短词句，不提供书文件下载链接。
12. **设备与稳定性**：仅在 Android 17 x86_64 模拟器验证；未覆盖 Android 7–16、arm64 真机、平板、折叠屏、TalkBack、8 本大书同时进入老师书单的最坏延迟、存储写满与长时间稳定性。

## 9. 测试日志与复现

日志（v1.4.0）：

- 最终 Release-11 构建：[build-v140-release-11.log](../build-logs/build-v140-release-11.log)（清理旧 obj 后全新 publish，退出 0，日志无警告/错误条目）；最终 Debug：[build-v140-debug-20.log](../build-logs/build-v140-debug-20.log)（强制 Rebuild，对应 `ForegroundScale=0.64`；0 警告 / 0 错误）。图标中间迭代不作最终证据：`debug-17` / `release-09`（上一版纯白 + 旧式 PNG）、`debug-18`（暖白但旧式 PNG）、`debug-19`（自适应未缩放，内容被裁切）、`release-10`（旧式 PNG 暖白）、更早的 `debug-11` / `release-07`
- 最终 Release-11 安装后验证：[v140-release-11-smoke.log](../build-logs/v140-release-11-smoke.log)（主题 / 主页结构 / 页脚 / 空态对话；`theme=eye`、BrandMark 背景 `#FFFDF2`）、[v140-release-11-final-audit.log](../build-logs/v140-release-11-final-audit.log)（APK 大小 / SHA-256、application icon 为 `res/mipmap-anydpi-v26/appicon_plain.xml`、自定义 XML 只有 background + foreground、`CUSTOM_ADAPTIVE_XML_HAS_MONOCHROME=False`、`FOREGROUND_SCALE=0.64`、`ICON_BACKGROUND_COLOR=#FFFDF2`、`BACKGROUND_CORNER=(255,253,242,255)`、`FALLBACK_CORNER=(255,253,242,255)`、`SVG_TEXT_ELEMENTS=0`、`SIGNATURE_VECTOR_PATH_PRESENT=True`、`BRANDMARK_BACKGROUND=#FFFDF2`、安装版本 1.4.0 / 6）；较早同代码路径 smoke：[v140-release-09-app-ready.log](../build-logs/v140-release-09-app-ready.log)、[v140-release-09-coldstart-theme.log](../build-logs/v140-release-09-coldstart-theme.log)、[v140-release-09-state.log](../build-logs/v140-release-09-state.log)（3 个知识库 / 15 条 / 0 对话 / 0 模型，主题初始 `light`、smokes 后 `eye`）
- 最终 Release-11 图标与主页：应用抽屉 [截图 17](../deliverables/screenshots/zhiyu-v140-17-icon-final.png) 与 780×780 近景 [截图 18](../deliverables/screenshots/zhiyu-v140-18-icon-final-closeup.png)（整块浅暖白 `#FFFDF2` 圆底、无蓝环 / 主题色外环，线稿翻书、卷线太阳、右下角 `Reid Duan` 签名完整在安全区）；护眼主题主页 [截图 19](../deliverables/screenshots/zhiyu-v140-19-home-final.png)（最终品牌图形、BrandMark 背景 `#FFFDF2`、3 个知识库 / 15 条 / 0 已完成、最近对话空态）。截图 15 / 16 为旧图标 / 旧 Release-07 主页历史，`launcher-current.png` 为旧图标对照
- release-06（最终 Release 之前一轮；结果仍有效）主题 / 平铺 / 普通文本预设 E2E：[v140-release-06-flat-theme-preset.log](../build-logs/v140-release-06-flat-theme-preset.log)、[v140-release-06-coldstart-theme.log](../build-logs/v140-release-06-coldstart-theme.log)、[v140-release-06-flat-chat.log](../build-logs/v140-release-06-flat-chat.log)
- 页脚贴底与 UI 删除验证（release-04；分组断言已撤销）：[v140-release-04-ui-removals.log](../build-logs/v140-release-04-ui-removals.log)、[v140-release-04-footer-check.log](../build-logs/v140-release-04-footer-check.log)
- 上一轮 UI 清理 E2E：[v140-release-ui-cleanup.log](../build-logs/v140-release-ui-cleanup.log)（我的 / 弹窗；主页部分为中间状态）
- 文档导入与粒度：[v140-doc-import.log](../build-logs/v140-doc-import.log)
- 2,480 页长 PDF：[v140-longpdf-import.log](../build-logs/v140-longpdf-import.log)
- 长 PDF 条目/标题核对：[v140-current3.log](../build-logs/v140-current3.log)
- 同版本构建 DeepSeek / Mock 核心回归（release-03）：[build-v140-release-03.log](../build-logs/build-v140-release-03.log)、[build-v140-debug-07.log](../build-logs/build-v140-debug-07.log)、[v140-release-03-deepseek-chat.log](../build-logs/v140-release-03-deepseek-chat.log)、[v140-release-03-real-deepseek.log](../build-logs/v140-release-03-real-deepseek.log)、[v140-release-03-real-followup.log](../build-logs/v140-release-03-real-followup.log)
- 已撤销的按书分组历史：[v140-release-03-ui-removals.log](../build-logs/v140-release-03-ui-removals.log)、[v140-groups-finish.log](../build-logs/v140-groups-finish.log)、[09 截图（历史）](../deliverables/screenshots/zhiyu-v140-09-chat-groups.png)
- 上一轮 / 更早构建：[build-v140-release-02.log](../build-logs/build-v140-release-02.log)、[build-v140-debug-04.log](../build-logs/build-v140-debug-04.log)、[build-v140-release-01.log](../build-logs/build-v140-release-01.log)、[build-v140-debug-02.log](../build-logs/build-v140-debug-02.log)
- 探针：[docparser-probe-v140.log](../build-logs/docparser-probe-v140.log)、[ai-core-probe-v140-textpreset.log](../build-logs/ai-core-probe-v140-textpreset.log)（36/36）、[ai-core-probe-v140.log](../build-logs/ai-core-probe-v140.log)（旧 23/23，历史）、[teacher-core-probe-v140.log](../build-logs/teacher-core-probe-v140.log)、[mock-protocols-probe-v140.log](../build-logs/mock-protocols-probe-v140.log)
- 上一轮 / 更早补充：[v140-release-02-deepseek-chat.log](../build-logs/v140-release-02-deepseek-chat.log)、[v140-release-02-real-deepseek.log](../build-logs/v140-release-02-real-deepseek.log)、[v140-release-02-real-followup.log](../build-logs/v140-release-02-real-followup.log)、[v140-release-deepseek-chat.log](../build-logs/v140-release-deepseek-chat.log)、[v140-release-real-deepseek.log](../build-logs/v140-release-real-deepseek.log)、[v140-release-real-followup.log](../build-logs/v140-release-real-followup.log)、[v140-preset-validation.log](../build-logs/v140-preset-validation.log)
- 最终 Release-11 当前验证快照：3 个知识库 / 15 条 / 0 已完成、0 个对话空态见 [v140-release-11-smoke.log](../build-logs/v140-release-11-smoke.log) 与 [截图 19](../deliverables/screenshots/zhiyu-v140-19-home-final.png)；0 个模型见较早同代码路径的 [v140-release-09-state.log](../build-logs/v140-release-09-state.log)；**release-06 E2E 时的测试快照（历史证据）**：9 个知识库 / 7,675 条见 [截图 11](../deliverables/screenshots/zhiyu-v140-11-home-footer-bottom.png)，16 个对话与平铺列表见 [v140-release-06-flat-chat.log](../build-logs/v140-release-06-flat-chat.log) 与 [截图 13](../deliverables/screenshots/zhiyu-v140-13-flat-chat-list.png)，3 个模型见 [v140-finish-models.log](../build-logs/v140-finish-models.log)

复现步骤（v1.4.0 的 E2E 脚本位于 `.test-temp/`，不随源码包）：

1. 从上述外部仓库在本机 `.test-books/` 下载测试文件；不要提交到仓库或放入 `deliverables/`。长 PDF 与 57 页 PDF 可从同一来源获取；测试文件不在交付物中。
2. 安装 Release APK（`adb install -r deliverables\ZhiYu-v1.4.0-android.apk`），确认版本 `1.4.0` / versionCode `6`。
3. 通过 App「知识库 → 导入 → 文档 / 电子书」导入：2 页样例 PDF 应得 6 条；57 页 PDF 应得 171 条；2,480 页 PDF 应得 7,437 条；同一 TXT 分别选细 / 粗 / 自定义 200–400，应得 14 / 4 / 28 条（粗实际块长 1960–2986、尾块可低于 2200）。确认 Toast 无截断提示。
4. 长 PDF 导入后在知识库查看总条目数 7,437，以及「第 2 页（上）/（中）/（下）」条目；核对状态计数与截图。
5. 探针复现命令见 [测试与验收报告](TEST-REPORT.md) 第 14 节；DeepSeek 相关验证需自备 Key / bridge，步骤见该报告与发布说明。
6. 检查 `build-logs/v140-*.log` 与应用状态 JSON 的知识库/条目计数；不要打印或提交真实 Key。

> 完整 E2E、探针与历史套件复现命令见 [测试与验收报告](TEST-REPORT.md)。v1.4.0 的 `.test-temp/` 脚本不随源码包，若不在源码包内，请按 App 手动步骤复现。

> **构建口径**：长文 / 导入数字（7,437 条、42.809 秒、14 / 4 / 28 条等）来自早期 v1.4.0 Release 构建（34,067,001 字节、SHA-256 `5DE4…63DC`）；更早的 `release-02` 为 34,042,425 字节、SHA-256 `1D76927B…C3514`；分组版 `release-03` 为 34,042,425 字节、SHA-256 `D5F52BFA…4E53`（DeepSeek / Mock 核心回归使用；分组已撤销）；页脚贴底版 `release-04` 为 34,042,425 字节、SHA-256 `1E1EE585…0FC5`；主题 / 平铺 / 普通文本预设版 `release-06` 为 34,038,329 字节、SHA-256 `DDEF8D18…070C`；当前最终 Release-11 为 34,034,403 字节、SHA-256 `763B0BEF…F9ED`（`build-v140-release-11.log`、`build-v140-debug-20.log`），在 release-06 之后继续修复图标（浅暖白 `#FFFDF2` + 无 monochrome 自适应图标 + `ForegroundScale=0.64`）/ 启动器资源并完成安装、最终图标与启动器验证（截图 17 / 18、[最终审计日志](../build-logs/v140-release-11-final-audit.log)）及最终 smokes，未重跑主题 / 平铺 / 预设 E2E，也未重跑文档导入 / 长 PDF E2E。UI 删除 / 平铺 / 主题 / 页脚 CSS / 图标品牌资源不改导入解析路径。

---

# 历史报告：知屿 ZhiYu v1.3.1 真实书籍长文测试报告（归档）

> 以下为 v1.3.1 长文测试报告原文，保留作为历史记录。其中 7 个真实文件共 **4,459 条**、10 个知识库 / 4,474 条、状态 25,104,516 字节、PDF 2,480 页 → 2,479 条（每页一条）、单本上限 6,000 条、DocParser 32/32 等均为 **v1.3.1 当时结果**，不是 v1.4.0 当前结果；v1.4.0 当前内容见文首。v1.4.0 对同一 2,480 页 PDF 的导入结果为 7,437 条（每页 3 条）。

- **报告日期**：2026-12-30
- **被测对象**：Release APK，versionName `1.3.1`，versionCode `5`，包名 `com.zhiyulabs.zhiyu`
- **被测文件**：[ZhiYu-v1.3.1-android.apk](../deliverables/ZhiYu-v1.3.1-android.apk)
- **文件大小**：33,944,121 字节（约 32.4 MB）
- **SHA-256**：`14AFE03C740B21184DD2F276114E89298B508CC8804BF95B4FF0392D1414EB4C`
- **签名**：APK Signature Scheme v2 / v3 通过；证书 `CN=Android Debug`（`O=Android, C=US`），仅适合验收。
- **测试设备**：Android 17（API 37）x86_64 模拟器 `CSharp_API37`（Pixel 6，1080×2400，420 dpi）
- **测试模型**：本地 Mock「书籍测试 Mock」；真实 DeepSeek 经本机 bridge 8788（模型 `deepseek-flash`，App 内为占位 Key）
- **结论**：7 个真实文件全部导入，共 **4,459 条**；旧 v1.3.0 的 400 条截断、MOBI 哈希书名、老师只看到 560 字命中块、多书补位被一本书挤占等问题均已修复。加示例知识库后为 **10 个知识库 / 4,474 条**，状态文件 **25,104,516 字节（约 25.1 MB）**；六位书单老师 Mock 提问全部 0 错误；真实 DeepSeek 两问均 0 错误：诗词老师 7.663 秒逐句引用《沁园春·雪》，两论老师 15.844 秒、两书各 3 条并取到第 3、18、32 页。

> 本报告是本轮真实书测试的核心记录。测试书文件仅存于本机 `.test-books/`，**不随 APK、源码包或交付目录分发**；来源仓库未见 LICENSE，本项目未获得其再分发授权。报告只引用极短词句作为功能证据，不整段复制书稿。

## 1. 测试来源与合规边界

- **来源仓库**：`https://github.com/M0rtzz/Selected-Works-of-MaoTseTung`
- **测试方式**：从该仓库下载 7 个代表文件到本机 `.test-books/`，复制为不重名的本机测试副本后，通过知屿 App 的真实导入界面逐个导入。下载与导入脚本只用于本机验收，**不随源码包分发**。
- **许可状态**：该仓库未见 LICENSE。本项目未获得其再分发授权，因此：
  - 7 个书文件不放入源码包、APK、`deliverables/`、`tests/fixtures/` 或任何交付物；
  - 不在文档中给出单个书文件的下载直链，只记录来源仓库、文件清单、字节数与 SHA-256；
  - 报告与截图只使用极短词句和来源卡片摘要作为功能证据。
- **测试用途**：仅验证长文解析、导入上限、本地存储、书单检索、老师引用与真实模型上下文；不代表对书稿内容、版本校勘或版权的任何主张。

## 2. 测试文件与导入结果

下表文件名为导入时使用的本机文件名；原始下载文件名以 `两论__`、`其他__`、`毛泽东选集__` 前缀区分，字节数与哈希一致。

| 导入文件名 | 格式 | 字节数 | SHA-256 | 导入条数 | 导入正文合计字符 | 导入耗时 |
| --- | --- | ---: | --- | ---: | ---: | ---: |
| 实践论、矛盾论.pdf | PDF | 1,124,576 | `e64584fe8564b3de170c2a28058253f1d27d28b1d5824cbad61c3827081de59d` | 57 | 42,522 | 3.266 秒 |
| 毛泽东早期文稿.txt | TXT | 537,417 | `9475ec6d2f6d17eed9c8aae41d81516702ee0d5c45130eb60d9f6cf15c197d4e` | 98 | 261,181 | 1.132 秒 |
| 毛泽东诗词.txt | TXT | 38,962 | `711fb4e856c0c48bdc9e139ff2d847a20637445a45590931c541afb9b618a85d` | 6 | 16,187 | 0.860 秒 |
| 毛泽东选集·TXT.txt | TXT | 3,948,663 | `3717668a1519039c6af21e79f5ae0c454ebffde0c6da67635703f73992eff8ba` | **589** | 1,957,785 | 1.209 秒 |
| 毛泽东选集·EPUB.epub | EPUB | 2,918,518 | `ccffc821c7b52f6c26e30a5e16406d09432e2ed707246d1ec8f798f350f82f26` | **673** | 1,886,711 | 1.464 秒 |
| 毛泽东选集·MOBI.mobi | MOBI | 11,373,932 | `d6c4ddd0e5a15393fe61d6b912a921a8f368ebef67fe7b3cc26509dbfcb9aaf9` | **557** | 1,862,582 | 1.423 秒 |
| 毛泽东选集·PDF.pdf | PDF | 16,438,771 | `e65195a022c0a066d8bbcf68fcf452a764f7f759019331cf153dadd16233d242` | **2,479** | 1,952,772 | 41.223 秒 |
| **合计** | TXT / EPUB / MOBI / PDF | **36,380,839** | — | **4,459** | **7,979,740** | — |

说明：

- 「导入正文合计字符」由最终 `zhiyu-state.json` 中各知识库 `entries[].content` 长度求和，含标点与空白、不含标题与标签，用于展示本轮导入文本规模，不是出版领域意义上的「字数」统计。
- 7 个文件日志均为 `PASS`，Toast 只显示「已从 XX 导入《XX》：N 条学习笔记」，**没有**「文档内容较长，已仅导入前 N 条」「其余页面已省略」等截断提示。日志：[v131-mao-import.log](../build-logs/v131-mao-import.log)，结束标记 `MAO_BOOK_IMPORT_OK count=7`。
- `毛泽东选集·PDF.pdf` 为 **2,480 页**，第 1 页没有正文，因此导入 **2,479 条**；末条标题为「第 2480 页」，正文为「版本信息 / V1.00 (2016.05.31)，初版完成。/ 2480/2480」。
- 另三种《选集》也导入到末尾：TXT 末条「序言（277/277）」、EPUB 末条「版本信息」、MOBI 末条「第七卷（静火版）（98/98）」。仅凭条数不能证明完整，但首尾条目与文件末尾内容说明这些文件已读到末尾。
- 「实践论、矛盾论.pdf」全文解析为 57 条；早期轮次《实践论》一侧只能看到第 3 页的一小段，最终多书轮转配额后取到第 **3、18、32** 页，模型仍只就所选材料作比较，不把所选材料当作全文。

## 3. 旧 v1.3.0 的 400 条截断与 v1.3.1 对照

v1.3.0 的历史日志（仅作对照，不是本轮结果）：

- [mao-books-import.log](../build-logs/mao-books-import.log)：
  - 《毛泽东选集·TXT.txt》导入 **400 条**，Toast：「文档内容较长，已仅导入前 400 条，其余内容已省略。」
  - 《毛泽东选集·EPUB.epub》导入 **400 条**，Toast：「EPUB 内容较多，已仅导入前 400 条，其余章节已省略。」
  - 该轮脚本随后因卡片标题断言失败而中止，MOBI 与 PDF 由下一份日志补充。
- [mao-books-import-rest.log](../build-logs/mao-books-import-rest.log)：
  - 《毛泽东选集·MOBI.mobi》导入 **400 条**，Toast：「文档内容较长，已仅导入前 400 条，其余内容已省略。」且书名显示为 32 位哈希 `54d361e073144016b8585f2488b1b04c`。
  - 《毛泽东选集·PDF.pdf》导入 **400 条**，Toast：「PDF 内容较多，已仅导入前 400 条，其余页面已省略。」

**对照结论**：

| 文件 | v1.3.0 | v1.3.1 | 结果 |
| --- | --- | --- | --- |
| 毛泽东选集·TXT.txt | 400 条 + 截断提示 | 589 条，无截断提示 | 完整导入 |
| 毛泽东选集·EPUB.epub | 400 条 + 截断提示 | 673 条，无截断提示 | 完整导入 |
| 毛泽东选集·MOBI.mobi | 400 条 + 截断提示；标题为哈希 | 557 条，无截断提示；标题《毛泽东选集·MOBI》 | 完整导入且书名修复 |
| 毛泽东选集·PDF.pdf | 400 条 + 截断提示；只到第 401 页 | 2,479 条，无截断提示；读到第 2,480 页版本信息 | 完整导入 |

> 旧 PDF 的 400 条对应第 2–401 页：v1.3.1 的导入结果从「第 2 页」开始、每页一条，因此旧版第 1 页无正文时，400 条恰好止于第 401 页；旧日志本身只记录「400 条 + 其余页面已省略」，第 401 页为按导入结构的对应推算。

## 4. 导入后的状态规模与内容

最终状态（v1.3.1 Release，2026-12-30）：

| 指标 | 值 |
| --- | --- |
| 知识库 | 10 个（7 个测试书 + 3 个示例知识库） |
| 学习条目 | **4,474 条**（测试书 4,459 + 示例 15） |
| 老师 | 6 位（均为真实测试书书单） |
| 模型 | 2 个（「书籍测试 Mock」+「DeepSeek 真实测试」） |
| 对话 | 8 个（6 个 Mock 真实书问题 + 2 个真实 DeepSeek 问题） |
| `zhiyu-state.json` | **25,104,516 字节（约 25.1 MB）** |
| 每个对话消息数 | 2 条（1 问 + 1 答） |

- **极端副本测试**：本轮同时导入了 TXT / EPUB / MOBI / PDF 四份《毛泽东选集》，每份约 186–196 万字符，因此状态达到约 25.1 MB。普通用户只导入一份时占用会小得多；该数字只用于证明长书可用与存储规模可控，不是日常占用基准。
- 状态文件只保存解析后的 `KbEntry` 正文与引用，不保存原始书文件字节；导入的原始文件仍在本机 `.test-books/`，不被应用复制。
- 6 位老师的书单分别为：诗词老师（毛泽东诗词）、两论老师（实践论、矛盾论 + 毛泽东早期文稿）、选集·EPUB / PDF / MOBI / TXT 老师（各一本对应格式的《毛泽东选集》）。

### 4.1 导入耗时与体验

- 最大文件《毛泽东选集·PDF.pdf》2,480 页约 **41 秒**（41,223 ms）；其余文件均约 0.8–3.3 秒。
- 导入过程中未出现 Toast 截断提示；PDF 导入后卡片显示 2,479 条，知识库总览与 4,474 条统计一致。
- 首次导入长书需要等待，应用在前台完成。该耗时是 Android 17 x86_64 模拟器结果，真机、低端设备与大文件可能不同。

## 5. 本轮修复点

| 修复 | 修复前 | 修复后 | 证据 |
| --- | --- | --- | --- |
| 文档导入上限 | 400 条 | **6,000 条**；文档解析、导入层、JSON 备份/恢复统一使用该上限 | 长书 7 文件导入日志；DocParserProbe 的 6,000 条用例；v1.3.0 对照日志 |
| AppStore 文档导入 | 500 条 | **6,000 条** | 代码检查（`app/ZhiYu/Services/AppStore.cs` 的 `MaxDocumentEntries`） |
| JSON 文件/文本上限 | 3 MB | **64 MB**（约 6,400 万字符） | JSON 导入上限检查；`AppStore.MaxImportChars = 64_000_000` |
| 每知识库 JSON 导入条数 | 300 条 | **6,000 条** | 导入限制实现；用户指南与发布说明同步 |
| 单条正文 / 单文件 / 解析截断 | 20,000 / 40 MB / 12,000 字 | **保持不变**：20,000 / 40 MB / 12,000 字 | `AppStore` 与 `DocumentText` 常量；DocParserProbe 40MB 矩阵 |
| MOBI 书名 | 32 位哈希被当作书名，真实文件显示 `54d361e073144016b8585f2488b1b04c` | 哈希/GUID 书名回退到上传文件名，显示《毛泽东选集·MOBI》 | 真实导入日志；DocParserProbe「MOBI：32 位哈希 / GUID 书名识别与文件名回退」；A Study in Scarlet 真实 MOBI 仍显示正常书名 |
| 老师检索上下文 | 每个命中只送约 560 字块；预算 6,000 字 | 每个命中块连同前后各一块（共最多约 3 块）；预算 **12,000 字**；引用摘录仍取命中块 | TeacherCoreProbe A11；真实 DeepSeek 修复前后对照；v1.3.1 真实两问 |
| 多书补位配额 | 每书保底 1 条后按全局归一化补位，可能一本书拿 5 条、另一本只 1 条 | **按书轮转配额**：每轮每书各取一条；两本书 `topK=6` 且候选充足时各 **3 条**；候选不足或预算耗尽时由其他书补位 | TeacherCoreProbe A12；真实两论老师引用《实践论、矛盾论》3 条 +《毛泽东早期文稿》3 条；取到第 3、18、32 页 |
| 通用对话 | topK 5 / 4,200 字 | **不变**，不扩展邻块 | 代码 `ChatEngine`；TeacherCoreProbe 旧检索兼容用例 |
| 测试工具 | 英文 Downloads 不可用；推送后选择器看不到文件；旧排序缓存；重启后过早断言 | `touch` + 媒体扫描、英文 Downloads、旧缓存兼容；重启后等待 `.bottom-nav` | `tools/android-picker.js`、`tools/restart-and-wait.js`；v131-release-docs 14 PASS；仅测试工具，不改 App |

补充说明：

- **为什么是 6,000**：真实长书《毛泽东选集》PDF 为 2,479 条，EPUB 673 条，TXT 589 条，MOBI 557 条；6,000 条能覆盖这些代表文件，但仍是明确上限，不承诺无限导入。
- **为什么 JSON 放宽到 64 MB / 6,000 条**：导出/备份需能承载同样的长书知识库；JSON 导入与文档导入、AppStore 收纳使用同一知识库规模上限。单条正文仍限制 20,000 字，因此单条很长的书仍会在存储阶段被截断。
- **为什么老师要相邻块**：长条目被切成块后，诗句、论证常跨块；只送命中块会让模型误以为资料缺失。相邻块只扩展送给模型的上下文，来源摘录仍取命中块，避免引用指向非命中位置。
- **为什么按书轮转**：只按分数全局补位时，强书会拿走剩余名额，对比类问题容易变成一本书的单边讲解。轮转配额让两本书在 `topK=6` 时各 3 条，真实两论老师因此同时取到两本书的材料；候选不足的书不会占住名额。
- **测试工具修复不进入 APK**：`tools/android-picker.js` 只用于 E2E 推送与选择夹具，`tools/restart-and-wait.js` 只用于等待页面就绪。

## 6. 六位书单老师 Mock 提问

条件：最终 Release v1.3.1，最终 10 个知识库状态，显式选择「书籍测试 Mock」模型（`zhiyu-mock`，本地 8787）作为受控 Mock 统计。每位老师各新建一个独立对话，各问一次；回答为 Mock 模板。日志：[v131-mao-chat-ui.log](../build-logs/v131-mao-chat-ui.log)。

| 老师 | 书单 | 问题 | 引用条数 | 耗时 | 错误 | 关键核验 |
| --- | --- | --- | ---: | ---: | ---: | --- |
| 诗词老师 | 毛泽东诗词（6 条） | 《沁园春·雪》里写了哪些景物和人物？ | 5 | 2.587 秒 | 0 | 只引用《毛泽东诗词》；标题、教师 chip、teacher 快照正确。 |
| 两论老师 | 实践论、矛盾论（57 条）+ 毛泽东早期文稿（98 条） | 请比较《实践论》和《毛泽东早期文稿》在学习和实践问题上的看法。 | 6（3+3） | 2.595 秒 | 0 | 引用同时包含《实践论、矛盾论》3 条与《毛泽东早期文稿》3 条。 |
| 选集·EPUB老师 | 毛泽东选集 EPUB（673 条） | 《论持久战》的主要观点是什么？ | 6 | 2.348 秒 | 0 | 引用全部来自 EPUB 版本。 |
| 选集·PDF老师 | 毛泽东选集 PDF（2,479 条） | 《论持久战》的主要观点是什么？ | 6 | 2.248 秒 | 0 | 来源出现第 368、369、386、442、505、798 页等靠后页码。 |
| 选集·MOBI老师 | 毛泽东选集·MOBI（557 条） | 《论持久战》的主要观点是什么？ | 6 | 2.101 秒 | 0 | 书名显示《毛泽东选集·MOBI》，引用来自 MOBI。 |
| 选集·TXT老师 | 毛泽东选集·TXT（589 条） | 《论持久战》的主要观点是什么？ | 6 | 2.156 秒 | 0 | 引用来自 TXT。 |

**汇总**：6 问全部 0 错误；耗时约 **2.1–2.6 秒**（2.101–2.595 秒，平均 2.3 秒）；引用为 **5 / 6 / 6 / 6 / 6 / 6** 条，两论老师为 **3+3**。菜单、对话标题、教师 chip、书单引用卡片均正常。Mock 回答是固定模板，只能证明检索、书单作用域、引用与界面链路，不能用来评价回答内容质量。

> PDF 老师来源页码是「长书已全文导入」的直接证据：若仍按旧版 400 条截断，第 442、505、798 等页不会出现在检索结果中。

## 7. 真实 DeepSeek 两问

环境：本机 [tools/deepseek-bridge.js](../tools/deepseek-bridge.js) 在 8788 监听真实 DeepSeek；App 内添加「DeepSeek 真实测试」（OpenAI 兼容，URL `http://127.0.0.1:8788/v1`，模型 `deepseek-flash`），API Key 填写 `bridge-dummy-key`。真实 Key 只由 bridge 进程从本机密钥文件读取，不打印、不写入 App 状态、文档、日志或截图。日志：[v131-mao-real-api.log](../build-logs/v131-mao-real-api.log)；bridge 请求元数据：[real-deepseek-bridge.log](../build-logs/real-deepseek-bridge.log)。

| 老师 | 问题 | 耗时 | 来源 | 错误 | 结果 |
| --- | --- | ---: | ---: | ---: | --- |
| 诗词老师 | 请根据书中的原文回答：《沁园春·雪》里写了哪些景物和人物？引用时请标出来源编号。 | **7.663 秒** | 3 条 | 0 | 回答逐句引用「北国风光，千里冰封，万里雪飘」「望长城内外，惟余莽莽」「大河上下，顿失滔滔」「山舞银蛇，原驰蜡象」「须晴日，看红装素裹」「惜秦皇汉武…唐宗宋祖…成吉思汗…」等句（多标 [2]），解释「莽莽」「红装素裹」等注释与写作背景，并在结尾按老师教学方式提出思考题。 |
| 两论老师 | 请比较《实践论》和《毛泽东早期文稿》在学习和实践问题上的看法，说明两本书各自的侧重点，并标出来源编号。 | **15.844 秒** | 6 条（两书各 3） | 0 | 取到《实践论、矛盾论》第 **3、18、32** 页，能依据 [4] 等正文讨论「实践—认识—再实践—再认识」；同时依据《毛泽东早期文稿》（讲授、修养、团体、潜在态度等）。最终回答仍声明比较只就所选材料而言、区分早期文稿的修身箴言与《实践论》的系统认识论，不能把第 3 页编者文字冒充《实践论》原文，也不能用所选材料代替全文。 |

- 两问均以流式完成，界面无错误；标题、教师 chip、书单快照与来源卡片正常。
- 两论老师的最终回答仍是「诚实引用、不伪造」的正例：在取到第 3、18、32 页并能引用《实践论》正文的同时，仍说明比较只就所选材料而言，不把第 3 页编者文字冒充《实践论》原文，也不声称拿到全文。这也说明，导入条数上限不等于每本书的每一页都进入某次回答的上下文。
- **补充**：最终 APK 上六位老师全部改用真实 DeepSeek 再跑一遍（[v131-mao-real-six-teachers.log](../build-logs/v131-mao-real-six-teachers.log)），全部 0 错误、引用 5/6/6/6/6/6、两论 3+3；它是补充证据，不改变第 6 节的受控 Mock 统计。
- 模型回答会随服务端模型版本、采样、上下文变化而不同；上述为一轮真实结果，不构成对后续回答的保证。

### 7.1 修复前后对照（相邻块扩展）

| 阶段 | 构建 / 日志 | 诗词老师《沁园春·雪》结果 |
| --- | --- | --- |
| 修复前 | 邻块扩展前的中间构建（[build-v131-debug-01.log](../build-logs/build-v131-debug-01.log) 之后，早于最终 Release）；[mao-books-real-api.log](../build-logs/mao-books-real-api.log) | 11.382 秒、3 条来源、0 错误。模型说本次资料里「只出现了标题和写作时间，并没有收录这首词的词句」，目录只列「沁园春·雪 一九三六年二月」，并明确表示「不能凭印象替你补写诗句当作原文引用……书中没有字句，我就不替你编句子」。两论老师同轮 23.622 秒、6 条来源，当时也只能看到第 3 页材料。 |
| 邻块扩展后（轮转配额前，中间复测） | [mao-books-real-poetry-retest.log](../build-logs/mao-books-real-poetry-retest.log) | 10.924 秒、5 条来源、0 错误；逐句引用「北国风光，千里冰封，万里雪飘」等完整词句，并解释注释与背景。 |
| 邻块扩展 + 按书轮转配额（最终 Release v1.3.1） | [v131-mao-real-api.log](../build-logs/v131-mao-real-api.log) | 诗词老师 7.663 秒、3 条来源、0 错误；逐句引用完整词句，结尾提出思考题。两论老师 15.844 秒、6 条来源（两书各 3），取到第 3、18、32 页。 |

**原因与修复**：

- 长条目被切成块。修复前只把约 **560 字**的命中块交给模型，而《沁园春·雪》正文、注释、题解分布在相邻块中，模型看到目录条目却看不到词句，因此诚实拒绝编造。
- v1.3.1 让书单老师检索的每个命中块连同同条目的前一块、后一块（共最多约 3 块），把老师资料预算从 **6,000 字**提高到 **12,000 字**；引用摘录仍取命中块本身。
- 多书补位改为按书轮转配额：早期两论老师只能看到第 3 页，轮转后《实践论、矛盾论》与《毛泽东早期文稿》各 3 条，取到第 3、18、32 页。这项改动与相邻块扩展共同改善了最终回答，但两者作用不同（配额改善两书材料分布，邻块扩展改善单条命中上下文）。
- 通用对话保持原有 topK 5 / 约 4,200 字，不扩展邻块，避免改变既有行为与预算。
- `TeacherCoreProbe` 新增 **A11**（邻块边界与命中摘录）与 **A12**（两书 `topK=6` 各 3 条），最终 **23 / 23** 通过。A12 使用 `topK=6`、`maxChars=12,000` 的夹具，验证结果 6 条、甲书 3 条、乙书 3 条、无重复且不越界。
- 局限：每个命中块连同前后各一块（共最多约 3 块）、老师总预算约 12,000 字，仍不保证整本书进入上下文；配额在两书候选充足时各 3 条，候选不足或预算耗尽时仍由其他书补位；模型仍可能忽略资料或引用不当。

## 8. 修复后的最终状态与截图

- 8 个对话：6 个 Mock 真实书问题（第 6 节）+ 2 个真实 DeepSeek 问题（第 7 节）；每个 2 条消息；所有对话 0 错误。
- 最终模型 2 个：「书籍测试 Mock」与「DeepSeek 真实测试」；App 内均只保存占位 Key。
- 6 位老师的书单快照与各对话一致；两论老师为 2 本，其余 1 本。

截图（均位于 [deliverables/screenshots](../deliverables/screenshots)）：

| 截图 | 内容 |
| --- | --- |
| [zhiyu-v131-01-books.png](../deliverables/screenshots/zhiyu-v131-01-books.png) | 知识库总览：10 个知识库 / 4,474 条；显示 PDF 2,479、MOBI 557、EPUB 673、TXT 589。 |
| [zhiyu-v131-02-teachers.png](../deliverables/screenshots/zhiyu-v131-02-teachers.png) | 「我的老师」（六位真实书老师，可横向滑动）与 8 个对话；对话 meta 显示真实 DeepSeek 与两论老师。 |
| [zhiyu-v131-03-real-answer.png](../deliverables/screenshots/zhiyu-v131-03-real-answer.png) | 真实 DeepSeek 逐句引用《沁园春·雪》，模型标注「DeepSeek 真实测试」。 |
| [zhiyu-v131-04-real-sources.png](../deliverables/screenshots/zhiyu-v131-04-real-sources.png) | 展开真实回答的 3 条《毛泽东诗词》来源与思考题结尾。 |
| [zhiyu-v131-05-pdf-citations.png](../deliverables/screenshots/zhiyu-v131-05-pdf-citations.png) | PDF 老师《论持久战》来源第 368–798 页；模型为「书籍测试 Mock」。 |

> 截图不含 API Key；「书籍测试 Mock」为本地模拟模型，「DeepSeek 真实测试」为经本机 bridge 的真实 DeepSeek。测试书文件不在交付目录，截图只展示 App 界面与短摘录。

## 9. 边界与限制

1. **上限仍是上限**：文档单文件 40 MB、单次最多 6,000 条、解析阶段单条约 12,000 字、存储单条 20,000 字 / 每库 6,000 条；JSON 单文件/文本 64 MB、每库 6,000 条、单次最多 50 个知识库。达到任一上限仍会截断或拒绝，**不保证所有书都能完整导入**。
2. **6,000 不是目标**：本轮 7 个文件最多 2,479 条；选择 6,000 是为了给更长书籍留余量，但并不覆盖任意大小、任意排版的电子书。
3. **本机状态为极端副本**：25.1 MB 来自 4 份《选集》不同格式同时导入；正常使用通常更小。长书导入会明显增加存储占用与首次导入等待时间；2,480 页 PDF 约 41 秒是模拟器数据。
4. **旧数据不会自动补全**：v1.3.0 中已按 400 条截断的知识库只保存了前 400 条；升级到 v1.3.1 后需重新导入原文件（删除旧知识库会同时从老师书单与对话快照移除该书）。
5. **不支持的类型不因上限放宽而支持**：DRM/加密电子书不导入、不解密；扫描件或纯图片 PDF 无 OCR；EPUB 纯图片无正文报错；PDF 中文空格清理存在「第一章 海风」→「第一章海风」的小限制。
6. **老师上下文不是全书**：每个命中块连同前后各一块（共最多约 3 块）、总预算约 12,000 字；多书按书轮转配额在两书候选充足时各 3 条，但候选不足或预算耗尽时仍由其他书补位；回答可能只覆盖部分章节；引用摘录指向命中块，模型可能引用不当或忽略资料；教学方式仅为提示词约束。
7. **Mock 与真实模型不同**：六位老师 Mock 提问只验证检索、引用、书单与 UI；真实模型两问验证了 DeepSeek 的诗词、两论两问，另有六位老师全部使用真实 DeepSeek 的补充运行（不作为主表统计）。Claude / Gemini 未使用真实服务验证；真实 DeepSeek 也只完成一轮，不代表稳定性或所有问题的质量。
8. **真实凭据**：本轮真实 DeepSeek 调用使用用户现有 Key，仅由本机 bridge 读取；App 内只存占位 Key；文档、日志、截图不包含 Key。真实调用可能产生费用。最终交付前已执行真实 Key 字面值扫描：源码包 413 个文件、APK 解包 1,101 个文件、交付目录 39 个文件均 0 命中。
9. **测试书版权**：`.test-books/` 中的 7 个文件仅用于本机验收，不随包分发；来源仓库未见 LICENSE，本项目未获得再分发授权。报告只引用极短词句，不提供书文件下载链接。
10. **设备与稳定性**：仅在 Android 17 x86_64 模拟器验证；未覆盖 Android 7–16、arm64 真机、平板、折叠屏、TalkBack、8 本大书同时进入老师书单的最坏延迟、存储写满与长时间稳定性。

## 10. 测试日志与复现

日志：

- 批量导入 7 个文件：[v131-mao-import.log](../build-logs/v131-mao-import.log)
- 创建六位老师：[v131-mao-setup.log](../build-logs/v131-mao-setup.log)
- 六位老师 Mock 提问：[v131-mao-chat-ui.log](../build-logs/v131-mao-chat-ui.log)
- 真实 DeepSeek 两问：[v131-mao-real-api.log](../build-logs/v131-mao-real-api.log)
- 六位老师全部使用真实 DeepSeek 的补充运行：[v131-mao-real-six-teachers.log](../build-logs/v131-mao-real-six-teachers.log)
- 最终 Release 构建：[build-v131-release-03.log](../build-logs/build-v131-release-03.log)（`build-v131-release-01.log` / `02.log` 为中间构建）
- bridge 元数据：[real-deepseek-bridge.log](../build-logs/real-deepseek-bridge.log)
- 修复前真实对照：[mao-books-real-api.log](../build-logs/mao-books-real-api.log)
- 修复后中间复测：[mao-books-real-poetry-retest.log](../build-logs/mao-books-real-poetry-retest.log)
- v1.3.0 400 条对照：[mao-books-import.log](../build-logs/mao-books-import.log)、[mao-books-import-rest.log](../build-logs/mao-books-import-rest.log)
- 探针：[docparser-probe-v131.log](../build-logs/docparser-probe-v131.log)、[teacher-core-probe-v131.log](../build-logs/teacher-core-probe-v131.log)、[mock-protocols-probe-v131.log](../build-logs/mock-protocols-probe-v131.log)

复现步骤（本轮脚本位于 `.test-temp/`，不随源码包）：

1. 从上述外部仓库在本机 `.test-books/` 下载 7 个文件；不要提交到仓库或放入 `deliverables/`。
2. 安装 Release APK（`adb install -r deliverables\ZhiYu-v1.3.1-android.apk`），确认版本 `1.3.1` / versionCode `5`。
3. 通过 App 的「知识库 → 导入 → 文档 / 电子书」逐个导入 7 个文件；确认 Toast 无截断提示，知识库总览为 7 个测试知识库 + 3 个示例，共 4,474 条（在导入全部 7 个文件后）。
4. 启动本地 Mock 8787 并 `adb reverse tcp:8787 tcp:8787`，在「对话 → 我的老师」创建六位老师（书单按第 6 节），**显式选择「书籍测试 Mock」模型**后提问；或运行本轮本机脚本 `mao-setup-teachers.js`、`mao-chat-test.js`。这样得到的才是第 6 节的受控 Mock 统计。
5. 真实 DeepSeek：准备自己的本机密钥文件，设置 `DEEPSEEK_KEY_FILE`，启动 `node tools\deepseek-bridge.js`，`adb reverse tcp:8788 tcp:8788`；在 App 添加指向 8788 的模型并填 `bridge-dummy-key`，再运行 `mao-real-chat.js` 或手动提问（也可使用 `tests\e2e-v11-images.js` 验证读图）。
6. 检查 `build-logs/v131-mao-*.log`、`build-logs/real-deepseek-bridge.log`，以及应用状态 JSON 的知识库/条目/老师/对话计数；不要打印或提交真实 Key。

> 完整 E2E、探针与旧套件复现命令见 [测试与验收报告](TEST-REPORT.md)。

---

知屿科技（虚构）· 知屿 ZhiYu v1.3.1 真实书籍长文测试报告 · 2026-12-30
