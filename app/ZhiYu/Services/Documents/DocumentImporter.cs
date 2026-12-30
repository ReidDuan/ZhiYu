namespace ZhiYu.Services.Documents;

public static class DocumentImporter
{
    public const int MaxFileBytes = 40 * 1024 * 1024;

    private static readonly string[] ExtensionArray = { ".txt", ".text", ".md", ".pdf", ".epub", ".mobi", ".azw", ".azw3" };
    private static readonly IReadOnlyList<string> ExtensionList = Array.AsReadOnly(ExtensionArray);

    static DocumentImporter()
    {
        DocumentText.RegisterEncodings();
    }

    public static IReadOnlyList<string> SupportedExtensions => ExtensionList;

    public static Task<ImportedDocument> ImportAsync(byte[] data, string fileName, CancellationToken ct = default)
    {
        return ImportAsync(data, fileName, null, ct);
    }

    /// <summary>
    /// 导入文档。chunkOptions 只影响 TXT / Markdown / EPUB / MOBI / AZW / AZW3 的切块粒度；
    /// PDF 固定按页上/中/下拆条，会忽略该选项。为 null 时使用默认 fine（300–800 字/条）。
    /// </summary>
    public static Task<ImportedDocument> ImportAsync(byte[] data, string fileName, DocumentChunkOptions? chunkOptions, CancellationToken ct = default)
    {
        if (data is null)
        {
            return Task.FromException<ImportedDocument>(new DocumentImportException("未选择文件或文件内容为空，请重新选择要导入的文档。"));
        }

        string name = fileName ?? "";
        string ext = DocumentText.GetExtension(name);
        if (ext == ".json")
        {
            return Task.FromException<ImportedDocument>(new DocumentImportException("请使用知识库 JSON 导入。"));
        }
        if (!ExtensionArray.Contains(ext, StringComparer.Ordinal))
        {
            string message = ext.Length == 0
                ? "无法识别文件格式：文件名缺少扩展名。当前支持 TXT、MD、PDF、EPUB、MOBI、AZW、AZW3。"
                : $"暂不支持 {ext} 格式。当前支持 TXT、MD、PDF、EPUB、MOBI、AZW、AZW3，请先转换格式后再导入。";
            return Task.FromException<ImportedDocument>(new DocumentImportException(message));
        }
        if (data.Length == 0)
        {
            return Task.FromException<ImportedDocument>(new DocumentImportException("文件内容为空，无法导入。"));
        }
        if (data.Length > MaxFileBytes)
        {
            return Task.FromException<ImportedDocument>(new DocumentImportException("文件大小超过 40MB 上限，请压缩或拆分后重试。"));
        }

        DocumentChunkOptions options = chunkOptions ?? DocumentChunkOptions.Default;
        return Task.Run(() => ImportCore(data, name, ext, options, ct), ct);
    }

    private static ImportedDocument ImportCore(byte[] data, string fileName, string ext, DocumentChunkOptions options, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        ParsedDocument parsed;
        try
        {
            parsed = ext switch
            {
                ".txt" or ".text" or ".md" => TextDocumentParser.Parse(data, fileName, ext, options, ct),
                ".pdf" => PdfDocumentParser.Parse(data, fileName, ct),
                ".epub" => EpubDocumentParser.Parse(data, fileName, options, ct),
                ".mobi" or ".azw" or ".azw3" => MobiDocumentParser.Parse(data, fileName, ext, options, ct),
                _ => throw new DocumentImportException("暂不支持该文件格式。")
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
            throw new DocumentImportException(GenericFailure(ext));
        }
        return Finalize(parsed, fileName);
    }

    private static ImportedDocument Finalize(ParsedDocument parsed, string fileName)
    {
        string baseName = DocumentText.CleanText(DocumentText.GetFileBaseName(fileName));
        if (baseName.Length == 0) baseName = "未命名文档";
        string title = DocumentText.CollapseInline(parsed.Title);
        string name = DocumentText.Limit(title.Length > 0 ? title : baseName, 40);
        if (name.Length == 0) name = "未命名文档";

        var entries = new List<ImportedDocumentEntry>();
        bool truncated = false;
        foreach (ImportedDocumentEntry source in parsed.Entries ?? new List<ImportedDocumentEntry>())
        {
            if (source == null) continue;
            if (entries.Count >= DocumentText.MaxEntries)
            {
                truncated = true;
                break;
            }
            string content = DocumentText.CleanText(source.Content);
            if (content.Length == 0) continue;
            if (content.Length > DocumentText.MaxContentLength)
            {
                content = content[..(DocumentText.MaxContentLength - 1)].TrimEnd() + "…";
            }

            string entryTitle = DocumentText.CollapseInline(source.Title);
            if (entryTitle.Length == 0) entryTitle = $"{name} · {entries.Count + 1}";
            entryTitle = DocumentText.Limit(entryTitle, 80);

            var tags = new List<string>();
            foreach (string rawTag in source.Tags ?? new List<string>())
            {
                string tag = DocumentText.CollapseInline(rawTag);
                if (tag.Length == 0 || tag.Length > 20) continue;
                if (tags.Contains(tag, StringComparer.OrdinalIgnoreCase)) continue;
                tags.Add(tag);
                if (tags.Count >= 4) break;
            }
            if (tags.Count == 0) tags.Add(parsed.Tag);

            entries.Add(new ImportedDocumentEntry
            {
                Title = entryTitle,
                Content = content,
                Tags = tags
            });
        }

        if (entries.Count == 0)
        {
            throw new DocumentImportException("未从文档中提取到可导入的文字内容。");
        }

        string? notice = parsed.Notice;
        if (truncated && string.IsNullOrEmpty(notice))
        {
            notice = $"文档内容较长，已仅导入前 {DocumentText.MaxEntries} 条，其余内容已省略。";
        }

        string author = DocumentText.CollapseInline(parsed.Author);
        if (author.Length == 0) author = "未知";
        else if (author.Length > 24) author = DocumentText.Limit(author, 24);
        string description = $"{parsed.FormatLabel} · 作者：{author} · 共 {entries.Count} 条";
        if (description.Length > 100) description = DocumentText.Limit(description, 100);

        return new ImportedDocument
        {
            Name = name,
            Description = description,
            Icon = string.IsNullOrWhiteSpace(parsed.Icon) ? "📄" : parsed.Icon,
            Color = string.IsNullOrWhiteSpace(parsed.Color) ? "#2E6685" : parsed.Color,
            SourceFormat = string.IsNullOrWhiteSpace(parsed.SourceFormat) ? "TXT" : parsed.SourceFormat,
            Notice = string.IsNullOrWhiteSpace(notice) ? null : notice,
            Entries = entries
        };
    }

    private static string GenericFailure(string ext)
    {
        return ext switch
        {
            ".pdf" => "PDF 文件损坏或格式不受支持，无法读取。请确认文件完整，或重新导出后再试。",
            ".epub" => "电子书文件无效或已损坏，无法解析。请确认文件完整后重试。",
            ".mobi" or ".azw" or ".azw3" => "电子书文件无效或已损坏，无法解析。请确认文件完整，或转换为 EPUB/TXT 后重试。",
            _ => "文件解析失败：请确认文件内容正常且未损坏后重试。"
        };
    }
}
