namespace ZhiYu.Services.Documents;

public sealed class DocumentImportException : Exception
{
    public DocumentImportException(string message) : base(message)
    {
    }
}

public sealed class ImportedDocumentEntry
{
    public string Title { get; set; } = "";

    public string Content { get; set; } = "";

    public List<string> Tags { get; set; } = new();
}

public sealed class ImportedDocument
{
    public string Name { get; set; } = "";

    public string Description { get; set; } = "";

    public string Icon { get; set; } = "📄";

    public string Color { get; set; } = "#2E6685";

    public string SourceFormat { get; set; } = "TXT";

    public string? Notice { get; set; }

    public List<ImportedDocumentEntry> Entries { get; set; } = new();
}

/// <summary>
/// TXT / Markdown / EPUB / MOBI / AZW 等文档的导入切块粒度。
/// 软下限与软上限用于按段落/句子聚合成条目；硬上限保证单条不超长。
/// </summary>
public sealed class DocumentChunkOptions
{
    public const int MinAllowed = 100;
    public const int MaxAllowed = 8000;

    public int SoftMin { get; }
    public int SoftMax { get; }
    public int HardMax { get; }

    private DocumentChunkOptions(int softMin, int softMax, int hardMax)
    {
        SoftMin = softMin;
        SoftMax = softMax;
        HardMax = hardMax;
    }

    public static DocumentChunkOptions Default => Create(300, 800);

    public static DocumentChunkOptions Create(int softMin, int softMax)
    {
        if (softMin < MinAllowed || softMax > MaxAllowed)
            throw new DocumentImportException($"导入粒度需在 {MinAllowed}–{MaxAllowed} 字之间，请调整后再试。");
        if (softMin > softMax)
            throw new DocumentImportException("导入粒度的最小字数不能大于最大字数。");
        return new DocumentChunkOptions(softMin, softMax, softMax);
    }

    /// <summary>fine=300–800、medium=800–1600、coarse=2200–3000、custom=自定义。</summary>
    public static DocumentChunkOptions FromPreset(string? preset, int customMin = 300, int customMax = 800)
    {
        return (preset ?? "").Trim().ToLowerInvariant() switch
        {
            "coarse" => Create(2200, 3000),
            "medium" => Create(800, 1600),
            "custom" => Create(customMin, customMax),
            _ => Default
        };
    }
}

internal sealed class ParsedDocument
{
    public string? Title { get; set; }

    public string? Author { get; set; }

    public string SourceFormat { get; set; } = "TXT";

    public string Icon { get; set; } = "📄";

    public string Color { get; set; } = "#2E6685";

    public string FormatLabel { get; set; } = "TXT 文本";

    public string Tag { get; set; } = "TXT";

    public List<ImportedDocumentEntry> Entries { get; set; } = new();

    public string? Notice { get; set; }
}
