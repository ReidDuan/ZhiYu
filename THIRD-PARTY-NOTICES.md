# 知屿（ZhiYu）开源许可证与第三方声明

本文档适用于知屿（ZhiYu）Android 应用及其仓库中的源代码。它说明项目整体许可证、所使用的第三方代码与组件、测试样例来源以及密钥与数据相关事项。

## 1. 项目整体许可证

除本文档另有说明外，知屿项目整体按 **GNU General Public License v3.0** 发布，SPDX 标识为 **GPL-3.0-only**（即仅 GPL 第 3 版，不含“或任何更新版本”选项）。许可证全文见仓库根目录的 `LICENSE` 文件，该文件为自由软件基金会（Free Software Foundation, Inc.）发布的 GPLv3 标准文本（Version 3, 29 June 2007），正文未作修改。

GPLv3 授予你运行、研究、修改和再分发本项目的权利，同时附有相应义务；本文档不修改、也不替代 GPLv3 的条款。如本文档的概括与 `LICENSE` 中的许可证正文存在任何不一致，以 `LICENSE` 的 GPLv3 条款为准。

## 2. KindleUnpack 衍生代码（GPLv3）

知屿的 MOBI / AZW / AZW3 文档解析实现参考并改写了以下开源项目：

- 原始项目：**KindleUnpack**
- 作者：**Kevin Hendricks 及贡献者**
- 项目地址：<https://github.com/kevinhendricks/KindleUnpack>
- 许可证：**GNU General Public License v3.0（GPLv3）**，许可证全文见本项目根目录 `LICENSE`

本项目中的以下文件位于 `app/ZhiYu/Services/Documents/`，属于对 KindleUnpack 的参考、翻译和改写：

- `MobiDecompression.cs`
- `MobiKf8.cs`
- `MobiDocumentParser.cs`

参考的 KindleUnpack 原始 Python 文件包括：`mobi_uncompress.py`、`mobi_index.py`、`mobi_k8proc.py`、`mobi_header.py`，并参考了 `mobi_sectioner.py` 中关于 Palm 数据库记录表布局的说明。

改写范围：

- `MobiDecompression.cs`：PalmDOC 解压算法，以及 HUFF/CDIC 解压算法。
- `MobiKf8.cs`：INDX / TAGX / CTOC 索引读取，KF8 的 FDST、skeleton（SKEL）、fragment（FRAG）解析与 XHTML 重建。
- `MobiDocumentParser.cs`：Palm DB 记录表、MOBI 头字段、EXTH 元数据、文本记录 trailing data（含 multibyte 与 trailer 项）裁剪，以及 KF8 判定。
- 上述改写已将相关逻辑翻译为 C# 并适配知屿的文档模型；所拷贝或改写代码中的全部原始注释均已删除。

未拷贝的内容：KindleUnpack 的 DRM 处理与解密相关逻辑、资源提取、NCX 生成及 EPUB 重新打包等。**本项目不进行任何 DRM 解密或 DRM 绕过。** 遇到加密或带 DRM 的电子书时，本项目仅拒绝解析并给出错误提示。

上述三个文件作为 KindleUnpack 的衍生作品，按 GPLv3 授权；其许可证全文见根目录 `LICENSE`。

## 3. PDF 解析：PdfPig

知屿的 PDF 解析功能使用 **PdfPig 0.1.16**（NuGet 包 `PdfPig`）：

- 项目地址：<https://github.com/UglyToad/PdfPig>
- 许可证：**Apache License 2.0**（Apache-2.0），许可证全文见 <https://www.apache.org/licenses/LICENSE-2.0>
- 版权归 PdfPig 的作者及贡献者所有。

## 4. .NET / .NET MAUI / ASP.NET Core 运行时与其他 NuGet 包

知屿基于 .NET 与 .NET MAUI（Android）构建，并使用 ASP.NET Core、Blazor 及相关 Microsoft 组件（例如 `Microsoft.Maui.Controls`、`Microsoft.AspNetCore.Components.WebView.Maui`、`Microsoft.Extensions.Logging.Debug` 等）。这些运行时、框架和 NuGet 包均按其各自许可证分发（包括 MIT 许可证等）；具体版权归属与许可条款以各组件及其 NuGet 包随附的许可证为准。

本项目引用的所有 NuGet 包（包括 PdfPig 及其他第三方包）的版权均归其各自作者或维护者所有，并按其各自许可证使用和分发。准确的包引用与版本以 `app/ZhiYu/ZhiYu.csproj` 及实际构建产物中的依赖为准。

## 5. 测试样例（公有领域）

`tests/fixtures/docs/real-a-study-in-scarlet.*`（包括 `.epub`、`.mobi`、`.azw3` 文件）来自 **Project Gutenberg eBook #244**，即 Arthur Conan Doyle 的《A Study in Scarlet》（1887）。该作品文本属于公有领域。

这些文件通过 GitHub 上的 `bookorbit/bookorbit` 仓库提交 `c79c0a58` 获取；相关来源与用途说明见 `tests/fixtures/docs/real-README.md`。按该说明，各文件保留了 Project Gutenberg 的许可证部分。上述样例**仅用于本项目的测试**，不用于应用功能，也不作为应用内容分发。

## 6. 项目原创内容

除上述第三方代码、组件、测试样例及另有说明的内容外，知屿的其余应用代码与内置知识库文字均为知屿项目原创，并按 GPLv3 发布。其版权归知屿项目作者及贡献者所有。书单老师的系统提示词为知屿原创中文，不来自下文所列设计参考项目。

## 7. 设计参考说明（书单老师，不复制代码/提示词/资产）

知屿 v1.3.0 的「书单老师」在设计和评审阶段阅读了以下公开项目及其公开分析报告，仅用于研究设计思路：

| 项目 | 许可证 | 公开来源 | 知屿参考的设计思路 |
| --- | --- | --- | --- |
| **Bowerbird** | **MIT** | <https://github.com/jolovicdev/bowerbird> | 多书检索按来源保底、来源标识稳定、老师风格与基础规则分层、引用可追溯、检索上下文按预算装配。 |
| **ReadAny** | **GPL-3.0-or-later** | <https://github.com/codedogQBY/ReadAny> | 对话线程独立、检索片段保留来源信息、按书界定检索范围、按当前对话维护历史。 |

具体说明：

- **仅作设计参考，无代码复制**：知屿没有复制、翻译、改写或以其他方式使用 Bowerbird、ReadAny 的源代码、提示词文本、界面或品牌资产、测试数据或模型权重；上述设计思路均由知屿使用 C#、.NET MAUI/Blazor 与现有检索/对话架构独立重新实现。
- **老师提示词原创**：知屿「书单老师」的系统提示词与中文文案为知屿原创，不来自 Bowerbird、ReadAny 或其分析报告。
- **无隶属或背书关系**：知屿科技（虚构）与 Bowerbird、ReadAny 及其作者、贡献者之间不存在隶属、合作、赞助、认可或背书关系；提及项目名称与许可证仅用于说明设计参考来源，不代表这些项目对知屿的实现或质量作出任何陈述或保证。
- **许可证处理**：本段说明不改变 Bowerbird、ReadAny 各自的许可证条款。知屿当前未随应用或源码包分发上述项目的代码、提示词或资产；若将来复用任何受其许可证保护的内容，将按其许可证要求单独处理并更新本声明。
- **整体许可证不变**：知屿项目整体仍按 **GPL-3.0-only** 发布；书单老师功能属于知屿原创实现，不因设计参考而改为其他许可证。

## 8. 密钥与用户数据

本开源仓库不包含任何 API Key、真实密钥或其他敏感凭证，也不包含任何用户数据。

## 9. 许可证全文、源码与 APK

GPLv3 许可证全文见根目录 `LICENSE`。知屿按 GPLv3 发布：完整源代码、许可证全文与本项目发布的 Android APK 一并提供。任何人再分发本项目或其修改版本时，须遵守 GPLv3 的条款，包括随附许可证、保留版权与许可声明，以及在分发二进制文件时提供相应的完整源码。
