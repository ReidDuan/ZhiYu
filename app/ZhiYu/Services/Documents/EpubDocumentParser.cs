using System.Net;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using System.IO.Compression;

namespace ZhiYu.Services.Documents;

internal static class EpubDocumentParser
{
    private const long MaxEntryBytes = 8L * 1024 * 1024;
    private const long MaxTotalBytes = 80L * 1024 * 1024;
    private const int MaxZipEntries = 2000;

    private const string DrmMessage = "该 EPUB 受 DRM 或加密保护，无法提取正文。请使用无 DRM 的 EPUB 文件。";
    private const string TooLargeMessage = "EPUB 内部文件过大或压缩异常（可能为异常打包文件），已停止导入。";
    private const string InvalidXmlMessage = "EPUB 内部文件格式异常或已损坏（container/OPF/NCX 解析失败）。请重新导出后再试。";

    private static readonly Regex AnchorRx = new(@"<a\b[^>]*?href\s*=\s*[""']([^""']+)[""'][^>]*>(.*?)</a\s*>", RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex TagStripRx = new(@"<[^>]*>", RegexOptions.Singleline | RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex FontUriRx = new(@"\.(ttf|otf|woff2?|ttc)([?#]|$)", RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private sealed class ManifestItem
    {
        public string Id { get; set; } = "";
        public string Href { get; set; } = "";
        public string MediaType { get; set; } = "";
        public string Properties { get; set; } = "";
        public string ZipPath { get; set; } = "";
    }

    public static ParsedDocument Parse(byte[] data, string fileName, DocumentChunkOptions chunkOptions, CancellationToken ct)
    {
        ZipArchive zip;
        try
        {
            zip = new ZipArchive(new MemoryStream(data, false), ZipArchiveMode.Read, leaveOpen: false);
        }
        catch (Exception)
        {
            throw new DocumentImportException("EPUB 文件无效或已损坏：不是有效的 ZIP 压缩包。请重新导出后再试。");
        }

        using (zip)
        {
            if (zip.Entries.Count == 0 || zip.Entries.Count > MaxZipEntries)
            {
                throw new DocumentImportException("EPUB 文件无效或已损坏：压缩包内容异常。请重新导出后再试。");
            }

            var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (ZipArchiveEntry entry in zip.Entries)
            {
                string name = NormalizeZipPath(entry.FullName);
                if (name.Length == 0 || entry.FullName.EndsWith("/", StringComparison.Ordinal)) continue;
                if (!entries.ContainsKey(name)) entries[name] = entry;
            }

            var reader = new ZipReader(entries, "EPUB 文件无效或已损坏：缺少必要的内部文件。请重新导出后再试。");

            if (!reader.Has("META-INF/container.xml"))
            {
                throw new DocumentImportException("EPUB 文件无效或已损坏：缺少 META-INF/container.xml。请重新导出后再试。");
            }

            try
            {
                if (reader.Has("META-INF/encryption.xml"))
                {
                    CheckEncryption(reader.ReadText("META-INF/encryption.xml", 2 * 1024 * 1024), ct);
                }
                if (reader.Has("META-INF/license.lcpl"))
                {
                    throw new DocumentImportException(DrmMessage);
                }

                XDocument container = LoadXmlOrThrow(reader.ReadText("META-INF/container.xml", 1024 * 1024));
                string opfHref = container.Descendants()
                    .Where(e => e.Name.LocalName == "rootfile")
                    .Select(e => e.Attribute("full-path")?.Value)
                    .FirstOrDefault(v => !string.IsNullOrWhiteSpace(v)) ?? "";
                if (opfHref.Length == 0)
                {
                    throw new DocumentImportException("EPUB 文件无效或已损坏：container.xml 中未声明 OPF 清单文件。请重新导出后再试。");
                }
                string opfPath = NormalizeZipPath(opfHref);
                if (!reader.Has(opfPath))
                {
                    throw new DocumentImportException("EPUB 文件无效或已损坏：找不到 OPF 清单文件。请重新导出后再试。");
                }

                XDocument opf = LoadXmlOrThrow(reader.ReadText(opfPath, 4 * 1024 * 1024));
                string opfDir = GetDirectory(opfPath);

                string bookTitle = DocumentText.CollapseInline(opf.Descendants().FirstOrDefault(e => e.Name.LocalName == "title")?.Value);
                string author = DocumentText.JoinAuthors(opf.Descendants()
                    .Where(e => e.Name.LocalName == "creator")
                    .Select(e => e.Value));

                var items = new Dictionary<string, ManifestItem>(StringComparer.Ordinal);
                foreach (XElement itemElement in opf.Descendants().Where(e => e.Name.LocalName == "item"))
                {
                    string id = itemElement.Attribute("id")?.Value?.Trim() ?? "";
                    string href = itemElement.Attribute("href")?.Value?.Trim() ?? "";
                    if (id.Length == 0 || href.Length == 0 || items.ContainsKey(id)) continue;
                    items[id] = new ManifestItem
                    {
                        Id = id,
                        Href = href,
                        MediaType = (itemElement.Attribute("media-type")?.Value ?? "").Trim().ToLowerInvariant(),
                        Properties = itemElement.Attribute("properties")?.Value ?? "",
                        ZipPath = ResolveHref(opfDir, href)
                    };
                }

                XElement? spine = opf.Descendants().FirstOrDefault(e => e.Name.LocalName == "spine");
                var itemRefs = spine?.Elements().Where(e => e.Name.LocalName == "itemref").ToList() ?? new List<XElement>();
                if (spine == null || itemRefs.Count == 0)
                {
                    throw new DocumentImportException("EPUB 文件无效或已损坏：未找到阅读顺序（spine）。请重新导出后再试。");
                }

                ManifestItem? ncxItem = null;
                string tocId = spine.Attribute("toc")?.Value?.Trim() ?? "";
                if (tocId.Length > 0 && items.TryGetValue(tocId, out ManifestItem? tocItem)) ncxItem = tocItem;
                ncxItem ??= items.Values.FirstOrDefault(i => i.MediaType == "application/x-dtbncx+xml" || i.ZipPath.EndsWith(".ncx", StringComparison.OrdinalIgnoreCase));
                ManifestItem? navItem = items.Values.FirstOrDefault(i => i.Properties.Split(' ', StringSplitOptions.RemoveEmptyEntries).Any(p => p.Equals("nav", StringComparison.OrdinalIgnoreCase)));

                var sectionTitles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                if (ncxItem != null && reader.Has(ncxItem.ZipPath))
                {
                    try
                    {
                        if (TryLoadXml(reader.ReadText(ncxItem.ZipPath, 8 * 1024 * 1024), out XDocument ncx))
                        {
                            string ncxDir = GetDirectory(ncxItem.ZipPath);
                            foreach (XElement navPoint in ncx.Descendants().Where(e => e.Name.LocalName == "navPoint"))
                            {
                                ct.ThrowIfCancellationRequested();
                                string label = DocumentText.CollapseInline(navPoint.Descendants().FirstOrDefault(e => e.Name.LocalName == "navLabel")?.Descendants().FirstOrDefault(e => e.Name.LocalName == "text")?.Value);
                                string src = navPoint.Descendants().FirstOrDefault(e => e.Name.LocalName == "content")?.Attribute("src")?.Value ?? "";
                                if (label.Length == 0 || src.Length == 0) continue;
                                string key = ResolveHref(ncxDir, src);
                                if (key.Length > 0 && !sectionTitles.ContainsKey(key)) sectionTitles[key] = DocumentText.Limit(label, 80);
                                if (sectionTitles.Count >= 1000) break;
                            }
                        }
                    }
                    catch (DocumentImportException)
                    {
                        throw;
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception)
                    {
                    }
                }

                if (navItem != null && reader.Has(navItem.ZipPath))
                {
                    try
                    {
                        string navHtml = reader.ReadText(navItem.ZipPath, 8 * 1024 * 1024);
                        string navDir = GetDirectory(navItem.ZipPath);
                        foreach (Match match in AnchorRx.Matches(navHtml))
                        {
                            ct.ThrowIfCancellationRequested();
                            string href = WebUtility.HtmlDecode(match.Groups[1].Value).Trim();
                            string label = DocumentText.CollapseInline(WebUtility.HtmlDecode(TagStripRx.Replace(match.Groups[2].Value, "")));
                            if (label.Length == 0 || href.Length == 0) continue;
                            if (href.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || href.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || href.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)) continue;
                            string key = ResolveHref(navDir, href);
                            if (key.Length > 0 && !sectionTitles.ContainsKey(key)) sectionTitles[key] = DocumentText.Limit(label, 80);
                            if (sectionTitles.Count >= 1000) break;
                        }
                    }
                    catch (DocumentImportException)
                    {
                        throw;
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception)
                    {
                    }
                }

                var importedEntries = new List<ImportedDocumentEntry>();
                bool truncated = false;
                int sectionNo = 0;

                foreach (XElement itemRef in itemRefs)
                {
                    ct.ThrowIfCancellationRequested();
                    string idRef = itemRef.Attribute("idref")?.Value?.Trim() ?? "";
                    if (idRef.Length == 0 || !items.TryGetValue(idRef, out ManifestItem? item)) continue;
                    if (string.Equals(itemRef.Attribute("linear")?.Value?.Trim(), "no", StringComparison.OrdinalIgnoreCase)) continue;
                    if (ReferenceEquals(item, navItem) || ReferenceEquals(item, ncxItem)) continue;
                    if (!IsHtml(item) || !reader.Has(item.ZipPath)) continue;

                    string html = reader.ReadText(item.ZipPath, MaxEntryBytes);
                    HtmlExtractionResult extracted = HtmlTextExtractor.Extract(html);
                    string text = extracted.Text;
                    if (text.Length == 0) continue;

                    sectionNo++;
                    string title = PickTitle(extracted, item.ZipPath, sectionTitles, bookTitle, sectionNo);
                    List<string> chunks = DocumentText.SplitIntoChunks(text, chunkOptions.SoftMax, chunkOptions.SoftMin, chunkOptions.HardMax);
                    for (int i = 0; i < chunks.Count; i++)
                    {
                        if (importedEntries.Count >= DocumentText.MaxEntries)
                        {
                            truncated = true;
                            break;
                        }
                        string entryTitle = chunks.Count == 1
                            ? title
                            : DocumentText.LimitWithSuffix(title, $"（{i + 1}/{chunks.Count}）");
                        importedEntries.Add(new ImportedDocumentEntry
                        {
                            Title = entryTitle,
                            Content = chunks[i],
                            Tags = new List<string> { "EPUB" }
                        });
                    }
                    if (truncated) break;
                }

                if (importedEntries.Count == 0)
                {
                    throw new DocumentImportException("EPUB 中未找到可提取的正文文字。文件可能只包含图片、导航页或加密内容，请更换文件后重试。");
                }

                return new ParsedDocument
                {
                    Title = bookTitle.Length > 0 ? bookTitle : null,
                    Author = author.Length > 0 ? author : null,
                    FormatLabel = "EPUB 电子书",
                    SourceFormat = "EPUB",
                    Icon = "📗",
                    Color = "#2B6F63",
                    Tag = "EPUB",
                    Entries = importedEntries,
                Notice = truncated ? $"EPUB 内容较多，已仅导入前 {DocumentText.MaxEntries} 条，其余章节已省略。" : null
                };
            }
            catch (DocumentImportException)
            {
                throw;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception)
            {
                throw new DocumentImportException("EPUB 文件无效或已损坏，无法解析。请重新导出后再试。");
            }
        }
    }

    private static void CheckEncryption(string xml, CancellationToken ct)
    {
        XDocument document;
        try
        {
            document = LoadXmlOrThrow(xml);
        }
        catch (DocumentImportException)
        {
            throw new DocumentImportException(DrmMessage);
        }

        foreach (XElement encryptedData in document.Descendants().Where(e => e.Name.LocalName == "EncryptedData"))
        {
            ct.ThrowIfCancellationRequested();
            string algorithm = encryptedData.Descendants().FirstOrDefault(e => e.Name.LocalName == "EncryptionMethod")?.Attribute("Algorithm")?.Value ?? "";
            string uri = encryptedData.Descendants().FirstOrDefault(e => e.Name.LocalName == "CipherReference")?.Attribute("URI")?.Value ?? "";
            bool fontAlgorithm = algorithm == "http://www.idpf.org/2008/embedding" || algorithm == "http://ns.adobe.com/pdf/enc#RC";
            bool fontUri = FontUriRx.IsMatch(uri);
            if (!fontAlgorithm || !fontUri)
            {
                throw new DocumentImportException(DrmMessage);
            }
        }
    }

    private static string PickTitle(HtmlExtractionResult extracted, string zipPath, Dictionary<string, string> sectionTitles, string bookTitle, int sectionNo)
    {
        string heading = extracted.Headings.Select(DocumentText.CollapseInline).FirstOrDefault(h => h.Length > 0) ?? "";
        if (heading.Length > 0) return DocumentText.Limit(heading, 80);
        if (sectionTitles.TryGetValue(zipPath, out string? mapped))
        {
            string mappedTitle = DocumentText.CollapseInline(mapped);
            if (mappedTitle.Length > 0) return DocumentText.Limit(mappedTitle, 80);
        }
        string docTitle = DocumentText.CollapseInline(extracted.Title);
        if (docTitle.Length > 0 && !docTitle.Equals(DocumentText.CollapseInline(bookTitle), StringComparison.OrdinalIgnoreCase))
        {
            return DocumentText.Limit(docTitle, 80);
        }
        return $"第 {sectionNo} 节";
    }

    private static bool IsHtml(ManifestItem item)
    {
        string media = item.MediaType;
        if (media == "application/xhtml+xml" || media == "text/html" || media == "application/html" || media == "text/x-oeb1-document") return true;
        string ext = DocumentText.GetExtension(item.ZipPath);
        return ext == ".xhtml" || ext == ".html" || ext == ".htm";
    }

    private static bool TryLoadXml(string text, out XDocument document)
    {
        try
        {
            document = LoadXmlOrThrow(text);
            return true;
        }
        catch (Exception)
        {
            document = null!;
            return false;
        }
    }

    private static XDocument LoadXmlOrThrow(string text)
    {
        try
        {
            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                IgnoreComments = true,
                IgnoreProcessingInstructions = true,
                CheckCharacters = false,
                MaxCharactersInDocument = 64L * 1024 * 1024
            };
            using var reader = XmlReader.Create(new StringReader(text), settings);
            return XDocument.Load(reader, LoadOptions.None);
        }
        catch (Exception)
        {
            throw new DocumentImportException(InvalidXmlMessage);
        }
    }

    private static string NormalizeZipPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "";
        string p = path.Trim().Replace('\\', '/');
        try
        {
            p = Uri.UnescapeDataString(p);
        }
        catch (UriFormatException)
        {
        }
        var stack = new List<string>();
        foreach (string segment in p.Split('/'))
        {
            if (segment.Length == 0 || segment == ".") continue;
            if (segment == "..")
            {
                if (stack.Count > 0) stack.RemoveAt(stack.Count - 1);
                continue;
            }
            stack.Add(segment);
        }
        return string.Join("/", stack);
    }

    private static string ResolveHref(string baseDir, string? href)
    {
        if (string.IsNullOrWhiteSpace(href)) return "";
        string h = href!.Trim();
        int hash = h.IndexOf('#');
        if (hash >= 0) h = h[..hash];
        int query = h.IndexOf('?');
        if (query >= 0) h = h[..query];
        h = h.Replace('\\', '/');
        if (h.Length == 0) return NormalizeZipPath(baseDir);
        if (h.StartsWith("/", StringComparison.Ordinal)) return NormalizeZipPath(h);
        string combined = string.IsNullOrEmpty(baseDir) ? h : baseDir.TrimEnd('/') + "/" + h;
        return NormalizeZipPath(combined);
    }

    private static string GetDirectory(string path)
    {
        int slash = path.LastIndexOf('/');
        return slash > 0 ? path[..slash] : "";
    }

    private sealed class ZipReader
    {
        private readonly Dictionary<string, ZipArchiveEntry> _entries;
        private readonly string _missingMessage;
        private long _totalRead;

        public ZipReader(Dictionary<string, ZipArchiveEntry> entries, string missingMessage)
        {
            _entries = entries;
            _missingMessage = missingMessage;
        }

        public bool Has(string path) => _entries.ContainsKey(NormalizeZipPath(path));

        public string ReadText(string path, long maxBytes)
        {
            byte[] bytes = ReadBytes(path, maxBytes);
            return DocumentText.DecodeMarkup(bytes);
        }

        private byte[] ReadBytes(string path, long maxBytes)
        {
            string key = NormalizeZipPath(path);
            if (!_entries.TryGetValue(key, out ZipArchiveEntry? entry))
            {
                throw new DocumentImportException(_missingMessage);
            }
            long limit = Math.Min(maxBytes, MaxEntryBytes);
            if (entry.Length > limit)
            {
                throw new DocumentImportException(TooLargeMessage);
            }

            using Stream stream = entry.Open();
            using var memory = new MemoryStream();
            byte[] buffer = new byte[81920];
            long entryRead = 0;
            int read;
            while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
            {
                entryRead += read;
                _totalRead += read;
                if (entryRead > limit || _totalRead > MaxTotalBytes)
                {
                    throw new DocumentImportException(TooLargeMessage);
                }
                memory.Write(buffer, 0, read);
            }
            return memory.ToArray();
        }
    }
}
