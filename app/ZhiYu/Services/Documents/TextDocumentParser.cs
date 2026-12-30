using System.Text;
using System.Text.RegularExpressions;

namespace ZhiYu.Services.Documents;

internal sealed class TextSection
{
    public string Title { get; set; } = "";

    public string Body { get; set; } = "";
}

internal static class TextDocumentParser
{
    private static readonly Regex MarkdownHeadingRx = new(@"^(#{1,3})[ \t]+(.+?)[ \t]*#*[ \t]*$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex CnChapterRx = new(@"^第\s*[0-9０-９零〇一二三四五六七八九十百千万两]+\s*[章回节卷篇部集幕]", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex CnSpecialRx = new(@"^(序言|序章|前言|楔子|引子|引言|后记|尾声|结语|附录|番外篇?|跋|致谢|作者的话)(?:$|[\s　：:、.．·\-—].*$)", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex CnSpecialNumberedRx = new(@"^(附录|番外)\s*[A-Za-z0-9一二三四五六七八九十]+(?:$|[\s　：:、.．·\-—].*$)", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex CnRestRejectRx = new(@"^(的|中|里|内|是|讲|说|写|描|介|将|会|已|未|所|和|与|及|等|内容|主要|介绍|讲述|描写)", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex EnChapterRx = new(@"^(chapter|part|book|section)\s+([0-9]+|[ivxlcdm]+|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve)\b(?:[\s:：.\-—].*)?$", RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex EnChapterColonRx = new(@"^(chapter|part|book|section)\s*[:：.\-—]\s*\S.{0,60}$", RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex EnSpecialRx = new(@"^(prologue|epilogue|preface|foreword|introduction|afterword|appendix)\b(?:$|[\s:：.\-—].{0,50})$", RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly char[] SentenceMarks = { '。', '！', '？', '；' };

    public static ParsedDocument Parse(byte[] data, string fileName, string ext, DocumentChunkOptions chunkOptions, CancellationToken ct)
    {
        string decoded = DocumentText.DecodeText(data);
        if (LooksBinary(decoded))
        {
            throw new DocumentImportException("文本文件包含无法识别的二进制内容，可能不是纯文本文件。请确认文件内容后重试。");
        }
        string text = DocumentText.CleanText(decoded);
        if (text.Length == 0)
        {
            throw new DocumentImportException("文本文件中没有可导入的文字内容。");
        }

        string bookName = DocumentText.GetFileBaseName(fileName);
        if (bookName.Length == 0) bookName = "未命名文档";
        bool markdown = ext == ".md";
        var (entries, notice) = BuildEntriesFromPlainText(text, bookName, markdown, "TXT", chunkOptions, ct);
        if (entries.Count == 0)
        {
            throw new DocumentImportException("文本文件中没有可导入的文字内容。");
        }

        return new ParsedDocument
        {
            Title = null,
            Author = null,
            FormatLabel = markdown ? "Markdown 文本" : "TXT 文本",
            SourceFormat = "TXT",
            Icon = "📄",
            Color = "#2E6685",
            Tag = "TXT",
            Entries = entries,
            Notice = notice
        };
    }

    public static (List<ImportedDocumentEntry> Entries, string? Notice) BuildEntriesFromPlainText(string text, string bookName, bool markdown, string tag, DocumentChunkOptions chunkOptions, CancellationToken ct)
    {
        var entries = new List<ImportedDocumentEntry>();
        bool truncated = false;
        var sections = SplitChapters(text, markdown);
        bool hasChapters = sections.Any(s => s.Title.Length > 0);

        if (!hasChapters)
        {
            string plain = sections.Count > 0 ? string.Join("\n\n", sections.Select(s => s.Body)) : text;
            var chunks = DocumentText.SplitIntoChunks(plain, chunkOptions.SoftMax, chunkOptions.SoftMin, chunkOptions.HardMax);
            for (int i = 0; i < chunks.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                if (entries.Count >= DocumentText.MaxEntries)
                {
                    truncated = true;
                    break;
                }
                string title = chunks.Count == 1
                    ? bookName
                    : DocumentText.LimitWithSuffix(bookName, $" · {i + 1}");
                entries.Add(new ImportedDocumentEntry
                {
                    Title = DocumentText.Limit(title, 80),
                    Content = chunks[i],
                    Tags = new List<string> { tag }
                });
            }
        }
        else
        {
            foreach (TextSection section in sections)
            {
                ct.ThrowIfCancellationRequested();
                // 章节正文同样按所选粒度切块：默认 fine（300–800）下长章节会被拆成多条，
                // 不能因为章节正文 ≤ 8000 字就把整章塞进一条。
                List<string> pieces = DocumentText.SplitIntoChunks(section.Body, chunkOptions.SoftMax, chunkOptions.SoftMin, chunkOptions.HardMax);
                for (int i = 0; i < pieces.Count; i++)
                {
                    if (entries.Count >= DocumentText.MaxEntries)
                    {
                        truncated = true;
                        break;
                    }
                    string title = pieces.Count == 1
                        ? DocumentText.Limit(section.Title, 80)
                        : DocumentText.LimitWithSuffix(section.Title, $"（{i + 1}/{pieces.Count}）");
                    entries.Add(new ImportedDocumentEntry
                    {
                        Title = title,
                        Content = pieces[i],
                        Tags = new List<string> { tag }
                    });
                }
                if (truncated) break;
            }
        }

        string? notice = truncated ? $"文档内容较长，已仅导入前 {DocumentText.MaxEntries} 条，其余内容已省略。" : null;
        return (entries, notice);
    }

    public static List<TextSection> SplitChapters(string text, bool markdown)
    {
        string whole = text.Trim();
        if (whole.Length == 0) return new List<TextSection>();

        bool sawHeading = false;
        string? currentTitle = null;
        var body = new StringBuilder();
        var sections = new List<TextSection>();

        void Flush()
        {
            string cleaned = DocumentText.CleanText(body.ToString());
            body.Clear();
            if (cleaned.Length == 0) return;
            string title = currentTitle ?? "";
            if (title.Length == 0)
            {
                if (cleaned.Length < 20) return;
                title = "开篇";
            }
            sections.Add(new TextSection { Title = DocumentText.Limit(title, 80), Body = cleaned });
        }

        bool inFence = false;
        foreach (string line in text.Split('\n'))
        {
            string trimmed = line.Trim();
            if (markdown && trimmed.StartsWith("```", StringComparison.Ordinal))
            {
                inFence = !inFence;
                body.Append(line).Append('\n');
                continue;
            }
            if (!inFence && TryGetHeading(line, markdown, out string heading))
            {
                sawHeading = true;
                Flush();
                currentTitle = heading;
                continue;
            }
            body.Append(line).Append('\n');
        }
        Flush();

        if (!sawHeading)
        {
            return new List<TextSection> { new() { Title = "", Body = whole } };
        }
        return sections;
    }

    private static bool TryGetHeading(string line, bool markdown, out string title)
    {
        title = "";
        string s = DocumentText.CollapseInline(line);
        if (s.Length == 0 || s.Length > 80) return false;
        if (s.IndexOfAny(SentenceMarks) >= 0) return false;

        if (markdown)
        {
            Match markdownMatch = MarkdownHeadingRx.Match(s);
            if (markdownMatch.Success)
            {
                string t = markdownMatch.Groups[2].Value.Trim().Trim('*', '_', '`', ' ');
                if (t.Length > 0)
                {
                    title = DocumentText.Limit(t, 80);
                    return true;
                }
            }
        }

        if (s.Length <= 50)
        {
            Match chapterMatch = CnChapterRx.Match(s);
            if (chapterMatch.Success)
            {
                string rest = s[chapterMatch.Length..];
                if (rest.Length == 0)
                {
                    title = s;
                    return true;
                }
                char first = rest[0];
                bool separated = char.IsWhiteSpace(first) || "：:、.．·-—".IndexOf(first) >= 0;
                string restTrim = rest.TrimStart(' ', '\u3000', '\t', '：', ':', '、', '.', '．', '·', '-', '—');
                if (separated)
                {
                    if (restTrim.Length <= 40)
                    {
                        title = s;
                        return true;
                    }
                    return false;
                }
                if (restTrim.Length <= 20 && !CnRestRejectRx.IsMatch(restTrim))
                {
                    title = s;
                    return true;
                }
                return false;
            }
            if (CnSpecialRx.IsMatch(s) || CnSpecialNumberedRx.IsMatch(s) || s == "序")
            {
                title = s;
                return true;
            }
        }

        if (EnChapterRx.IsMatch(s) || EnChapterColonRx.IsMatch(s) || EnSpecialRx.IsMatch(s))
        {
            title = s;
            return true;
        }
        return false;
    }

    private static bool LooksBinary(string text)
    {
        if (text.Length == 0) return false;
        int nul = 0, replacement = 0;
        int limit = Math.Min(text.Length, 65536);
        for (int i = 0; i < limit; i++)
        {
            char c = text[i];
            if (c == '\0') nul++;
            else if (c == '\uFFFD') replacement++;
        }
        return nul * 32 > limit || replacement * 16 > limit;
    }
}
