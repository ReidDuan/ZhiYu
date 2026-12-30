using System.Text;
using System.Text.RegularExpressions;

namespace ZhiYu.Services.Documents;

internal static class DocumentText
{
    // 一部长书可能包含数千个章节/页面（如《毛泽东选集》PDF 有 2480 页）。
    // 导入层、解析层和 JSON 备份层必须使用同一个上限，避免解析完整但保存时被二次截断。
    // PDF 每页固定拆成上/中/下至少 3 条，2480 页的选集就需要 7440 条；
    // 因此为整本书保留 20000 条容量，同时仍由 40MB 文件、64MB JSON 与单条长度上限约束资源。
    public const int MaxEntries = 20000;
    public const int MaxContentLength = 12000;
    public const int ChunkSoftMax = 2800;
    public const int ChunkSoftMin = 2000;
    public const int ChunkHardMax = 8000;

    private static readonly Regex MultiSpaceRx = new(@"[ \t\f\v\u00A0\u3000]+", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex ParagraphSplitRx = new(@"\n[ \t]*\n+", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex SentenceRx = new(@"[^。！？!?；;…]+(?:[。！？!?；;…]+[”’」』）)\]】""']*)?", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex CjkGapRx = new(@"(?<=[\u2E80-\u9FFF\uF900-\uFAFF\u3000-\u303F\uFF00-\uFFEF])[ \t]+(?=[\u2E80-\u9FFF\uF900-\uFAFF\u3000-\u303F\uFF00-\uFFEF])", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex CjkAsciiPunctAfterRx = new(@"(?<=[\u2E80-\u9FFF\uF900-\uFAFF])[ \t]+(?=[,.!?;:)\]])", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex CjkAsciiPunctBeforeRx = new(@"(?<=[(/,.!?;:])[ \t]+(?=[\u2E80-\u9FFF\uF900-\uFAFF])", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex RepeatedBlanksRx = new(@"\n[ \t]*\n[ \t]*\n+", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    static DocumentText()
    {
        RegisterEncodings();
    }

    public static void RegisterEncodings()
    {
        try
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        }
        catch
        {
        }
    }

    public static string CollapseInline(string? text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var sb = new StringBuilder(text.Length);
        bool pendingSpace = false;
        foreach (char ch in text)
        {
            if (ch == '\uFEFF' || ch == '\u200B' || ch == '\u200C' || ch == '\u200D' || ch == '\u2060' || ch == '\u00AD')
            {
                continue;
            }
            if (ch == '\u00A0' || ch == '\u3000' || char.IsWhiteSpace(ch))
            {
                if (sb.Length > 0) pendingSpace = true;
                continue;
            }
            if (ch < 0x20 || ch == 0x7F)
            {
                if (sb.Length > 0) pendingSpace = true;
                continue;
            }
            if (pendingSpace)
            {
                sb.Append(' ');
                pendingSpace = false;
            }
            sb.Append(ch);
        }
        return sb.ToString();
    }

    public static string CleanText(string? text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var raw = new StringBuilder(text.Length);
        for (int i = 0; i < text.Length; i++)
        {
            char ch = text[i];
            if (ch == '\r')
            {
                if (i + 1 < text.Length && text[i + 1] == '\n') i++;
                raw.Append('\n');
                continue;
            }
            if (ch == '\n') { raw.Append('\n'); continue; }
            if (ch == '\t') { raw.Append(' '); continue; }
            if (ch == '\u2028' || ch == '\u2029') { raw.Append('\n'); continue; }
            if (ch == '\uFEFF' || ch == '\u200B' || ch == '\u200C' || ch == '\u200D' || ch == '\u2060' || ch == '\u00AD') continue;
            if (ch < 0x20 || ch == 0x7F) continue;
            if (ch == '\u00A0' || ch == '\u3000') { raw.Append(' '); continue; }
            raw.Append(ch);
        }

        var lines = raw.ToString().Split('\n');
        var sb = new StringBuilder(raw.Length);
        bool hasContent = false;
        bool pendingBlank = false;
        foreach (string rawLine in lines)
        {
            string line = MultiSpaceRx.Replace(rawLine, " ").Trim();
            if (line.Length == 0)
            {
                if (hasContent) pendingBlank = true;
                continue;
            }
            if (hasContent) sb.Append(pendingBlank ? "\n\n" : "\n");
            sb.Append(line);
            hasContent = true;
            pendingBlank = false;
        }
        return sb.ToString();
    }

    public static string Limit(string text, int max)
    {
        if (string.IsNullOrEmpty(text) || max <= 0) return "";
        if (text.Length <= max) return text;
        if (max == 1) return "…";
        return text[..(max - 1)].TrimEnd() + "…";
    }

    public static string LimitWithSuffix(string baseTitle, string suffix, int max = 80)
    {
        string title = CollapseInline(baseTitle);
        if (string.IsNullOrEmpty(suffix)) return Limit(title, max);
        if (max <= suffix.Length) return suffix[..max];
        int room = max - suffix.Length;
        if (title.Length > room) title = room <= 1 ? (room == 1 ? "…" : "") : title[..(room - 1)].TrimEnd() + "…";
        return title + suffix;
    }

    public static string GetFileBaseName(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName)) return "";
        string s = fileName.Trim();
        int slash = Math.Max(s.LastIndexOf('/'), s.LastIndexOf('\\'));
        if (slash >= 0) s = s[(slash + 1)..];
        int dot = s.LastIndexOf('.');
        if (dot > 0) s = s[..dot];
        return CollapseInline(s);
    }

    public static string GetExtension(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName)) return "";
        string s = fileName.Trim();
        int slash = Math.Max(s.LastIndexOf('/'), s.LastIndexOf('\\'));
        if (slash >= 0) s = s[(slash + 1)..];
        int dot = s.LastIndexOf('.');
        if (dot < 0 || dot == s.Length - 1) return "";
        return s[dot..].ToLowerInvariant();
    }

    public static string DecodeText(byte[] data)
    {
        if (data.Length == 0) return "";
        if (data.Length >= 4 && data[0] == 0x00 && data[1] == 0x00 && data[2] == 0xFE && data[3] == 0xFF)
        {
            return new UTF32Encoding(true, false, false).GetString(data, 4, data.Length - 4);
        }
        if (data.Length >= 4 && data[0] == 0xFF && data[1] == 0xFE && data[2] == 0x00 && data[3] == 0x00)
        {
            return new UTF32Encoding(false, false, false).GetString(data, 4, data.Length - 4);
        }
        if (data.Length >= 3 && data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF)
        {
            try { return new UTF8Encoding(false, true).GetString(data, 3, data.Length - 3); }
            catch (DecoderFallbackException) { return Encoding.UTF8.GetString(data, 3, data.Length - 3); }
        }
        if (data.Length >= 2 && data[0] == 0xFE && data[1] == 0xFF)
        {
            return new UnicodeEncoding(true, false, false).GetString(data, 2, data.Length - 2);
        }
        if (data.Length >= 2 && data[0] == 0xFF && data[1] == 0xFE)
        {
            return new UnicodeEncoding(false, false, false).GetString(data, 2, data.Length - 2);
        }

        int sampleLen = Math.Min(data.Length, 4096);
        if (sampleLen >= 16)
        {
            int evenZero = 0, oddZero = 0;
            for (int i = 0; i < sampleLen; i++)
            {
                if (data[i] != 0) continue;
                if ((i & 1) == 0) evenZero++; else oddZero++;
            }
            if (oddZero > sampleLen / 4 && evenZero < sampleLen / 32)
            {
                return new UnicodeEncoding(false, false, false).GetString(data);
            }
            if (evenZero > sampleLen / 4 && oddZero < sampleLen / 32)
            {
                return new UnicodeEncoding(true, false, false).GetString(data);
            }
        }

        try
        {
            return new UTF8Encoding(false, true).GetString(data);
        }
        catch (DecoderFallbackException)
        {
        }

        foreach (int codePage in new[] { 54936, 936 })
        {
            try
            {
                var encoding = Encoding.GetEncoding(codePage, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
                return encoding.GetString(data);
            }
            catch (Exception)
            {
            }
        }

        return Encoding.UTF8.GetString(data);
    }

    public static string DecodeMarkup(byte[] data)
    {
        if (data.Length == 0) return "";
        if (data.Length >= 3 && data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF)
        {
            try { return new UTF8Encoding(false, true).GetString(data, 3, data.Length - 3); }
            catch (DecoderFallbackException) { return Encoding.UTF8.GetString(data, 3, data.Length - 3); }
        }
        if (data.Length >= 2 && data[0] == 0xFE && data[1] == 0xFF)
        {
            return new UnicodeEncoding(true, false, false).GetString(data, 2, data.Length - 2);
        }
        if (data.Length >= 2 && data[0] == 0xFF && data[1] == 0xFE)
        {
            return new UnicodeEncoding(false, false, false).GetString(data, 2, data.Length - 2);
        }
        int sampleLen = Math.Min(data.Length, 4096);
        if (sampleLen >= 16)
        {
            int evenZero = 0, oddZero = 0;
            for (int i = 0; i < sampleLen; i++)
            {
                if (data[i] != 0) continue;
                if ((i & 1) == 0) evenZero++; else oddZero++;
            }
            if (oddZero > sampleLen / 4 && evenZero < sampleLen / 32)
            {
                return new UnicodeEncoding(false, false, false).GetString(data);
            }
            if (evenZero > sampleLen / 4 && oddZero < sampleLen / 32)
            {
                return new UnicodeEncoding(true, false, false).GetString(data);
            }
        }
        try
        {
            return new UTF8Encoding(false, true).GetString(data);
        }
        catch (DecoderFallbackException)
        {
            return Encoding.UTF8.GetString(data);
        }
    }

    public static string CleanPdfText(string? raw)
    {
        string text = CleanText(raw);
        if (text.Length == 0) return "";
        var sb = new StringBuilder(text.Length);
        foreach (string line in text.Split('\n'))
        {
            if (line.Length == 0)
            {
                sb.Append('\n');
                continue;
            }
            string cleaned = CjkGapRx.Replace(line, "");
            cleaned = CjkAsciiPunctAfterRx.Replace(cleaned, "");
            cleaned = CjkAsciiPunctBeforeRx.Replace(cleaned, "");
            cleaned = MultiSpaceRx.Replace(cleaned, " ").Trim();
            sb.Append(cleaned).Append('\n');
        }
        return CleanText(sb.ToString());
    }

    public static List<string> SplitIntoChunks(string? text, int softMax, int softMin, int hardMax)
    {
        var chunks = new List<string>();
        if (string.IsNullOrWhiteSpace(text)) return chunks;
        string value = text!.Trim();
        if (value.Length <= softMax)
        {
            chunks.Add(value);
            return chunks;
        }

        if (softMin > softMax) softMin = softMax;
        if (hardMax < softMax) hardMax = softMax;

        var units = new List<(string Text, bool Continuation)>();
        foreach (string paragraph in ParagraphSplitRx.Split(value))
        {
            string p = paragraph.Trim();
            if (p.Length == 0) continue;
            if (p.Length <= softMax)
            {
                units.Add((p, false));
                continue;
            }

            bool first = true;
            bool matchedAny = false;
            foreach (Match match in SentenceRx.Matches(p))
            {
                matchedAny = true;
                string sentence = match.Value.Trim();
                if (sentence.Length == 0) continue;
                if (sentence.Length <= hardMax)
                {
                    units.Add((sentence, !first));
                    first = false;
                }
                else
                {
                    var pieces = new List<string>();
                    HardSplit(sentence, hardMax, pieces);
                    for (int k = 0; k < pieces.Count; k++)
                    {
                        units.Add((pieces[k], !(first && k == 0)));
                    }
                    first = false;
                }
            }
            if (!matchedAny)
            {
                if (p.Length <= hardMax)
                {
                    units.Add((p, false));
                }
                else
                {
                    var pieces = new List<string>();
                    HardSplit(p, hardMax, pieces);
                    for (int k = 0; k < pieces.Count; k++) units.Add((pieces[k], k > 0));
                }
            }
        }

        if (units.Count == 0)
        {
            HardSplit(value, hardMax, chunks);
            return chunks;
        }

        var sb = new StringBuilder();
        foreach ((string unit, bool continuation) in units)
        {
            if (sb.Length == 0)
            {
                sb.Append(unit);
                continue;
            }
            string separator = continuation ? (NeedsInlineSpace(sb[^1]) ? " " : "") : "\n\n";
            int projected = sb.Length + separator.Length + unit.Length;
            bool exceedsHard = projected > hardMax;
            bool exceedsSoft = sb.Length >= softMin && projected > softMax;
            if (exceedsHard || exceedsSoft)
            {
                chunks.Add(sb.ToString().Trim());
                sb.Clear();
                sb.Append(unit);
            }
            else
            {
                sb.Append(separator).Append(unit);
            }
        }
        if (sb.Length > 0) chunks.Add(sb.ToString().Trim());
        return chunks;
    }

    private static bool NeedsInlineSpace(char last)
    {
        if (last >= 0x2E80) return false;
        return "”’」』）】》〉…—".IndexOf(last) < 0;
    }

    private static void HardSplit(string s, int hardMax, List<string> output)
    {
        s = s.Trim();
        while (s.Length > hardMax)
        {
            int cut = hardMax;
            int min = Math.Max(1, hardMax * 3 / 5);
            for (int i = hardMax; i >= min; i--)
            {
                char c = s[i - 1];
                if (c == '\n' || c == ' ' || c == '\t' || c == '，' || c == ',' || c == '、' || c == '：' || c == ':' || c == '；' || c == ';' || c == '。' || c == '.' || c == '！' || c == '!' || c == '？' || c == '?')
                {
                    cut = i;
                    break;
                }
            }
            if (cut <= 0) cut = hardMax;
            string head = s[..cut].TrimEnd();
            if (head.Length > 0) output.Add(head);
            s = s[cut..].TrimStart();
        }
        if (s.Length > 0) output.Add(s);
    }

    public static string JoinAuthors(IEnumerable<string?> authors)
    {
        var list = new List<string>();
        foreach (string? raw in authors)
        {
            string item = CollapseInline(raw);
            if (item.Length == 0) continue;
            if (list.Contains(item, StringComparer.OrdinalIgnoreCase)) continue;
            list.Add(item);
            if (list.Count >= 3) break;
        }
        return string.Join(" / ", list);
    }
}
