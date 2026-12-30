# DocParserProbe — 知屿文档解析探针（v1.4：PDF 上/中/下三带 + 导入粒度）

独立控制台项目，用来验证 `app/ZhiYu/Services/Documents/` 中的文档导入实现（TXT / MD / PDF / EPUB / MOBI / AZW / AZW3）。探针只依赖 BCL 与本地源 `local-feed/pdfpig.0.1.16.nupkg`，不会修改 App 的共享文件。

> v1.2 更正：电子书格式是 **EPUB**，`.pub` 扩展名不再支持并按不支持格式拒绝（错误提示只列 EPUB）；旧的 `sample.pub`（与 `sample.epub` 字节一致）和旧电子书格式专用夹具 `sample-publisher.pub` 已删除，探针启动时也会清理这两个遗留 fixture 名称。

## 运行

在仓库根目录（工作区根）执行：

```powershell
$env:NUGET_PACKAGES = Join-Path (Get-Location) '.nuget-packages'
dotnet run --project tests\DocParserProbe\DocParserProbe.csproj
```

- 探针会先重新生成 `tests/fixtures/docs/sample*` 合成夹具，再读取全部夹具（包括只读的 `real-*`）做断言，最后打印「夹具导入摘要」表；退出码 0 表示全部通过。
- 可选参数：`dotnet run --project ... -- <夹具目录>` 指定夹具目录。
- 若 `dotnet build/run` 在本机受限沙箱中因命名管道被拒（CoreCompile 报 `Access to the path '\\.\pipe\LOCAL\dotnet_...' is denied`），可使用本目录下的降级脚本：它通过 `MSBuild.exe -restore` 还原，然后直接调用 Roslyn `csc.dll` 编译并运行：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tests\DocParserProbe\build-local.ps1 -Run
```

## 夹具清单与预期验收结果

合成夹具每次运行由 `FixtureGenerator` 重新生成并覆盖；`real-*` 为 lead 下载的真实公有领域样例，探针只读取不修改（来源见 `tests/fixtures/docs/real-README.md`）。

| 文件 | 预期导入 Name | 条目数 | SourceFormat / Icon / Color | 预期标题与关键正文 |
| --- | --- | --- | --- | --- |
| sample-zh.txt | sample-zh | 3 | TXT / 📄 / #2E6685 | 第一章 海风、第二章 灯塔、第三章 归途；含“知屿岛的灯塔在雾中若隐若现”“夜航的船只” |
| sample-gbk.txt | sample-gbk | 15 | TXT / 📄 / #2E6685 | sample-gbk · 1 … · 15（默认 fine 300–800 字/条）；含“竹影”“归航的钟声”，无乱码替换符；非末块 300–800 字 |
| sample-unchaptered.txt | sample-unchaptered | 14 | TXT / 📄 / #2E6685 | sample-unchaptered · 1 … · 14；含“归航的渔船”；非末块 300–800 字 |
| sample-utf16.txt | sample-utf16 | 2 | TXT / 📄 / #2E6685 | 第一章 晨雾、第二章 归港；含“灯塔只剩下一个模糊的轮廓” |
| sample.md | sample | 3 | TXT / 📄 / #2E6685 | 岛上笔记、第一章 潮声、第二章 灯塔；代码围栏内 `# 这不是标题…` 保留为正文；Description 标“Markdown 文本” |
| sample.pdf | 知屿测试 PDF | 6 | PDF / 📄 / #2E6685 | 第 1 页（上/中/下）、第 2 页（上/中/下）（第 3 页空页跳过）；含“清晨的海风带着咸味”“The quick brown fox…”；作者 苏禾 |
| sample-en.pdf | The Island Notes | 6 | PDF / 📄 / #2E6685 | 第 1 页（上/中/下）、第 2 页（上/中/下）；含 “The quick brown fox jumps over the lazy dog.”；作者 Su He |
| sample-short.pdf | Short Page PDF | 4 | PDF / 📄 / #2E6685 | 第 1 页（2 字，保留 `AB` 单条）、第 2 页（上/中/下，`X`/`Y`/`Z`）；作者 Su He |
| sample-tall.pdf | Long Band PDF | 6 | PDF / 📄 / #2E6685 | 上/中/下每带 >8000 字，各续拆为 2 块：`第 1 页（上）（1/2）` … `第 1 页（下）（2/2）`；每条 ≤8000 字 |
| sample.epub | 岛屿手记 | 3 | EPUB / 📗 / #2B6F63 | 第一章 潮声（h1）、第二章 灯塔（NCX，优先于 `<title>`）、尾声（`<title>`）；含 “A & B”“…未完的航程”，无 script/style/svg/nav 残留 |
| sample.mobi | 知屿测试 MOBI | 2 | MOBI / 📘 / #3D5A80 | 第一章 海风、第二章 灯塔；含“知屿岛的灯塔在雾中若隐若现”“夜航的船只”；作者 苏禾，Description 标“MOBI6 正文” |
| sample-trailer.mobi | 知屿测试 MOBI 尾部数据 | 2 | MOBI / 📘 / #3D5A80 | 与 sample.mobi 同正文；trailing data flags=3（multibyte+1 trailer），正文不含 “TRAILER” |
| sample-huff.mobi | 知屿测试 HUFF MOBI | 2 | MOBI / 📘 / #3D5A80 | 第一章 压缩、第二章 解压；含 “HUFF/CDIC 压缩”；compression=17480 |
| sample.azw | 知屿测试 AZW | 2 | AZW / 📙 / #7A4E2D | 第一章 海风、第二章 灯塔；Description 标“AZW 电子书（MOBI6 正文）” |
| sample-kf8.azw3 | 知屿测试 AZW3 | 3 | AZW / 📙 / #7A4E2D | 第一章 雾港（h1）、第二章 星图（`<title>`≠书名）、第三章 归汐（h2）；含“KF8 正文从这里开始”；compression=1 |
| sample-hybrid.azw3 | 知屿测试 混合 AZW3 | 2 | AZW / 📙 / #7A4E2D | 第一章 旧格式、第二章 旧格式续；含“MOBI6 正文仍然优先”，不含 KF8 正文 “KF8_PART_TEXT”（混合文件优先前半 MOBI6） |
| real-a-study-in-scarlet.mobi | A Study in Scarlet | 430 | MOBI / 📘 / #3D5A80 | 开篇（1/2）+ CHAPTER I… 等；含 “Sherlock Holmes”“SCIENCE OF DEDUCTION”“LAURISTON GARDENS MYSTERY”；作者 Arthur Conan Doyle，Description 标 MOBI6；默认 fine 切块 |
| real-a-study-in-scarlet.azw3 | A Study in Scarlet | 432 | AZW / 📙 / #7A4E2D | 首条 “The Project Gutenberg eBook of A Study in Scarlet（1/2）” 等；含 “CHAPTER I. MR. SHERLOCK HOLMES.”“THE SCIENCE OF DEDUCTION”；Description 标 KF8；默认 fine 切块 |
| real-a-study-in-scarlet.epub | A Study in Scarlet | 429 | EPUB / 📗 / #2B6F63 | 首条 “The Project Gutenberg eBook of A Study in Scarlet（1/2）” 等；含 “CHAPTER I. MR. SHERLOCK HOLMES.”“Sherlock Holmes”；默认 fine 切块 |

错误样例（探针断言 `DocumentImportException` 且错误消息包含指定中文片段）：

| 文件 | 预期错误 |
| --- | --- |
| sample-drm.epub | 含“DRM”“加密” |
| sample-bad.epub | 含 “container.xml” |
| sample-scan.epub | 含“未找到可提取的正文文字” |
| sample-drm.mobi | 含“DRM”“加密” |
| sample-corrupt.pdf | 含 “PDF”（损坏提示） |
| sample-corrupt.mobi | 含“无效或已损坏” |
| sample-corrupt.epub | 含 “ZIP” |

另有内存用例：UTF-16/UTF-32 BOM、UTF-8 无 BOM、GBK、GB18030 编码矩阵；无标点 30000 字按默认 fine 硬切为 38 条（37×800 + 400）；`DocumentChunkOptions` 默认 fine、medium、coarse、custom 映射与非法范围校验；同一无章节长文按 fine/medium/coarse/custom(200–400) 切块，块数递减、每块不超软上限、非末块不低于软下限、正文内容一致；20001 章截断为 20000 条并写 Notice；`.TXT` 大写扩展名与 `.text`；字体混淆 `encryption.xml` 不误判为 DRM；单条目 9MB 的 EPUB 压缩包炸弹被拦截；null/空/超过 40MB/`.json`/`.docx`/无扩展名/纯空白等参数错误。PDF 额外覆盖：1–2 字页保留单条、3 字页固定上/中/下、单带 >8000 字按（i/n）续拆、PDF 忽略粒度选项。EPUB 单章节长正文与 MOBI6 / KF8 章节正文按 fine/medium/coarse 拆分并断言（i/n）标题与条数关系。`.pub`（含大写扩展名）传入合法 EPUB 字节时被拒绝，错误消息为“暂不支持 .pub 格式。当前支持 TXT、MD、PDF、EPUB、MOBI、AZW、AZW3，请先转换格式后再导入。”；旧夹具 `sample.pub`、`sample-publisher.pub` 不存在且 `sample.epub` 可正常导入 3 条。

## 最近一次运行结果（证据）

- 环境：Windows，.NET SDK 11.0.101，运行时 11.0.1，PdfPig 0.1.16（`local-feed`），中文字体 `C:\Windows\Fonts\Deng.ttf`（PdfPig Writer 无法嵌入 simhei/simkai/simfang，已用 Deng.ttf 生成中文 PDF；缺失该字体时 `sample.pdf` 自动回退为英文 PDF 并在输出中说明）。
- 结果：**38 / 38 通过，0 失败**（v1.4 重跑，含 PDF 上/中/下与长带续拆、1–2 字页边界、导入粒度对比、20000 条上限、EPUB/MOBI/KF8 章节级切块用例）。
- 本次运行方式：`dotnet run ...` 在本机受限沙箱中因 MSBuild Csc 命名管道被拒绝（`\\.\pipe\LOCAL\dotnet_...`），改用 `tests\DocParserProbe\build-local.ps1 -Run`：脚本用 Roslyn `csc.dll` 直接编译 `tests\DocParserProbe\*.cs` 与 `app\ZhiYu\Services\Documents\*.cs`（0 错误）并运行探针。未执行完整 Android App 构建或设备运行（由 lead 集成 / E2E）；`ImportDialog.razor` 的 Razor 编译与 UI 交互不在探针覆盖范围内。
- 真实 AZW3 的头部实测：`compression=2`（PalmDOC）、`version=8`、`textRecords=81`、`extraFlags=3`（multibyte+trailer）、`FDST` 5 个 flow、`SKEL/FRAG` 索引齐全；真实 MOBI6：`compression=2`、`version=6`、`textRecords=77`、`extraFlags=3`。两者 `crypto_type=0`（无 DRM）。

## 支持范围与已知限制

- **TXT / .text / .md**：BOM（UTF-8 / UTF-16 LE/BE / UTF-32 LE/BE）、严格 UTF-8、GB18030、GBK；章节标题识别（第X章/回/节/卷/篇/部/集/幕、序言/前言/楔子/后记/附录/番外等、Chapter/Part/Prologue 等英文标题、Markdown `#`–`###`）；切块粒度可选 `DocumentChunkOptions`：fine=300–800（默认）、medium=800–1600、coarse=2200–3000、custom=100–8000（最小≤最大），硬上限等于所选最大字数；无章节按段落/句子切块（中文章节内句子直接相连，英文句子间保留空格），有章节时章节正文也按所选粒度切块（不会因章节 ≤8000 字就整章一条），多块标题加“（i/n）”；无章节多块标题为“书名 · i”；最多 20000 条并写 Notice。TXT 无元数据，Name 取文件名（去扩展名）。
- **PDF**：PdfPig 0.1.16；对每个有文字层的非空页，用 `ContentOrderTextExtractor.GetText` 取整页清理正文，再用 `page.GetWords()` 的词框中点 Y（原点左下、Y 越大越靠上）把词按本页正文垂直范围分到上/中/下三带，带内保持 PdfPig 词序（不按词频重排）；三带拼接与整页正文（忽略空白）不一致、任一带为空或词框异常时，回退为把整页正文按段落→句子→换行→词边界→字符均分的顺序切成 3 段。标题为“第 N 页（上）”“第 N 页（中）”“第 N 页（下）”；单带超过 8000 字时按原 3600/2200/8000 切块继续拆并追加“（i/n）”。空白页跳过；有效文字不足 3 字的页不强行三拆，保留 1 条“第 N 页”（不会丢正文）。PDF 忽略导入粒度选项。读取 Title/Author 元数据；清理中文之间多余空格（含中文与 ASCII 标点之间的空隙），英文词间距保留；加密 PDF（含空用户密码）拒绝；无文字层（扫描件）给出明确中文错误；损坏 PDF 给出中文错误。**不做 OCR**。清理 CJK 间距时也会去掉标题里“第一章 海风”这种中文间空格（变为“第一章海风”）。
- **EPUB**：仅用 BCL 解析 ZIP + container.xml → OPF（metadata title/creator、manifest、spine）→ XHTML/HTML；标题优先级 h1–h3 → NCX/nav 映射 → `<title>`（≠书名）→“第 N 节”；章节正文按所选 `DocumentChunkOptions` 切块（默认 fine 300–800），多块标题加“（i/n）”；跳过 `linear="no"` 与 nav 文档、空文档；剔除 script/style/svg/head/comments，块标签和 `<br>` 转段落，命名/数字实体解码；单条目读取上限 8MB、总读取上限 80MB、ZIP 条目数上限 2000；`encryption.xml` 中除字体混淆（IDPF / Adobe）外的加密或 `META-INF/license.lcpl` 判为 DRM 拒绝；纯图片/无正文给出错误。支持扩展名仅 `.epub`；`.pub` 按不支持格式拒绝，解析器内已移除旧电子书格式的支持分支与文案。
- **MOBI / AZW / AZW3**：PalmDB + MOBI 头 + EXTH（100 作者、503 更新书名、完整书名回退）；compression 1（未压缩）、2（PalmDOC）、17480（HUFF/CDIC）；trailing data flags（bit0 multibyte 与其余 trailer 项）；`crypto_type != 0` 一律拒绝并提示 DRM/加密，**不做任何解密**；混合 MOBI6+KF8 文件只读第一个头对应的 MOBI6 前半部分；MOBI6 正文转纯文本后按 TXT 章节规则/所选粒度切块处理（目录行可能被识别成小章节，真实样例有少量这类伪章节，正文完整）；KF8-only（version=8 + FDST + SKEL/FRAG）重建 XHTML，按 h1–h3 / `<title>`（≠书名）/“第 N 节”取标题，章节正文同样按所选粒度切块并加“（i/n）”。**KF8 限制**：不解析 KF8 的 NCX/guide 目录、不处理固定版式/字典类、不修复 KindleUnpack 针对“损坏的 fragment insert position”的 `locate_beg_end_of_tag` 兜底逻辑；无法重建或没有正文时给出明确中文错误，不会导入乱码；Print Replica（`%MOP`）未支持；HUFF/CDIC 仅在合成固定码 HUFF 夹具上验证（两份真实 bookorbit 文件是 PalmDOC compression=2），KF8 逻辑同时通过真实 AZW3 与合成 KF8-only/混合夹具验证。
- **通用**：`data` 为 null / 空 / 超过 40MB 返回失败的 Task（异常类型 `DocumentImportException`）；`.json` → “请使用知识库 JSON 导入。”；`DocumentImporter.ImportAsync(byte[] data, string fileName, CancellationToken ct = default)` 旧重载保留，新增 `ImportAsync(byte[] data, string fileName, DocumentChunkOptions? chunkOptions, CancellationToken ct = default)`，`chunkOptions` 为 null 时用默认 fine；Name ≤ 40 字、Description ≤ 100 字（格式 + 作者 + 条目数）、条目 ≤ 20000、Title ≤ 80、Content ≤ 8000 字（fine 默认下每条 ≤800；PDF 单带续拆后 ≤8000）；所有解析在 `Task.Run` 中执行；不写日志、不联网；`CancellationToken` 在解析循环中响应。
- **许可证**：MOBI 相关实现改写了 GPLv3 的 KindleUnpack（HUFF/CDIC、INDX/TAGX、KF8 重建、头部字段逻辑），详见 `app/ZhiYu/Services/Documents/THIRD-PARTY-NOTICES.md`；项目需按 GPLv3 兼容方式发布并随附 GPLv3 全文。其余代码为本项目原创；PDF 依赖 PdfPig（Apache-2.0）。
