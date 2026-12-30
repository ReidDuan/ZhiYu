# 第三方代码说明 / Third-Party Notices

本目录（`app/ZhiYu/Services/Documents/`）中的 MOBI / AZW / AZW3 解析实现参考并改写了以下开源项目的代码。改写代码已翻译为 C#，并删除了原项目代码中的全部注释。

## KindleUnpack

- 原始项目：KindleUnpack（作者：Kevin Hendricks 及贡献者）
- 来源 URL：https://github.com/kevinhendricks/KindleUnpack
- 许可证：GNU General Public License v3.0（GPLv3）
  - 许可证全文：https://www.gnu.org/licenses/gpl-3.0.html
- 参考的原始文件：`mobi_uncompress.py`、`mobi_index.py`、`mobi_k8proc.py`、`mobi_header.py`（另参考 `mobi_sectioner.py` 的 Palm 数据库记录表布局说明）
- 拷贝 / 改写范围：
  - `MobiDecompression.cs`：PalmDOC 解压算法（`PalmdocReader`）与 HUFF/CDIC 解压算法（`HuffcdicReader.loadHuff` / `loadCdic` / `unpack`）。
  - `MobiKf8.cs`：INDX / TAGX / CTOC 索引读取（`MobiIndex.getIndexData`、`readTagSection`、`getTagMap`、`readCTOC`），KF8 的 FDST / skeleton（SKEL）/ fragment（FRAG）解析与 XHTML 重建（`K8Processor` 的 `buildParts` 逻辑）。
  - `MobiDocumentParser.cs`：Palm 数据库记录表、MOBI 头字段偏移、EXTH 元数据读取、text record 的 trailing data 裁剪（multibyte 字节与 trailer 项）、KF8 判定条件参考 `mobi_header.py`、`mobi_sectioner.py`。
- 未拷贝的内容：KindleUnpack 的 DRM 处理、DRM 解密、图片/字体资源提取、NCX 生成、EPUB 重新打包等。本项目遇到加密电子书（`crypto_type != 0`、EPUB 加密内容）只做拒绝并给出中文错误提示，不进行任何解密或 DRM 绕过。
- 本目录中其余代码（`DocumentImporter.cs`、`DocumentText.cs`、`HtmlTextExtractor.cs`、`TextDocumentParser.cs`、`PdfDocumentParser.cs`、`EpubDocumentParser.cs`、`DocumentModels.cs`）为本项目原创实现，其中 PDF 解析依赖 NuGet 包 PdfPig（Apache-2.0，https://github.com/UglyToad/PdfPig）。

## 许可证义务（请项目负责人阅读）

上述改写部分属于 GPLv3 衍生作品。经用户明确授权，知屿项目整体按 GPLv3 兼容方式开源发布；发布时必须：

1. 随附 GPLv3 许可证全文（例如在仓库根目录加入 `LICENSE`，内容为 GPLv3）。
2. 保留本说明文件，并保持上述来源 URL、原始项目、许可证与改写范围的说明。
3. 若分发改写后的二进制安装包，同时提供对应的完整源码（GPLv3 第 6 条要求）。

如果未来不再使用本目录中的 KindleUnpack 改写代码（或以兼容方式重写），可重新评估项目的许可证。
