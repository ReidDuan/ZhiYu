using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace ZhiYu.Services;

/// <summary>最小化、安全的 Markdown 子集渲染：先 HTML 编码再套用格式，不允许原始 HTML。</summary>
public static partial class MarkdownRenderer
{
    [GeneratedRegex(@"\*\*(.+?)\*\*", RegexOptions.Singleline)]
    private static partial Regex BoldRegex();

    [GeneratedRegex(@"(?<!\*)\*([^*\n]+)\*(?!\*)")]
    private static partial Regex ItalicRegex();

    [GeneratedRegex(@"`([^`\n]+)`")]
    private static partial Regex InlineCodeRegex();

    [GeneratedRegex(@"\[(\d{1,2})\]")]
    private static partial Regex CiteRegex();

    public static string ToHtml(string? markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown)) return "";
        var lines = markdown.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var sb = new StringBuilder();
        var i = 0;
        var paragraph = new List<string>();
        var listType = "";
        var listItems = new List<string>();
        var code = new List<string>();
        var inCode = false;

        void InlineParagraph()
        {
            if (paragraph.Count == 0) return;
            var text = string.Join("<br/>", paragraph.Select(Inline));
            sb.Append("<p>").Append(text).Append("</p>");
            paragraph.Clear();
        }
        void InlineList()
        {
            if (listType.Length == 0) return;
            sb.Append('<').Append(listType).Append('>');
            foreach (var item in listItems) sb.Append("<li>").Append(Inline(item)).Append("</li>");
            sb.Append("</").Append(listType).Append('>');
            listType = "";
            listItems.Clear();
        }
        void FlushAll()
        {
            InlineParagraph();
            InlineList();
        }

        while (i < lines.Length)
        {
            var raw = lines[i];
            var trimmed = raw.Trim();
            if (trimmed.StartsWith("```", StringComparison.Ordinal))
            {
                if (inCode)
                {
                    sb.Append("<pre><code>").Append(WebUtility.HtmlEncode(string.Join("\n", code))).Append("</code></pre>");
                    code.Clear();
                    inCode = false;
                }
                else
                {
                    FlushAll();
                    inCode = true;
                }
                i++;
                continue;
            }
            if (inCode)
            {
                code.Add(raw);
                i++;
                continue;
            }
            if (trimmed.Length == 0)
            {
                FlushAll();
                i++;
                continue;
            }
            if (trimmed.StartsWith("### ", StringComparison.Ordinal) || trimmed.StartsWith("#### ", StringComparison.Ordinal))
            {
                FlushAll();
                sb.Append("<h5>").Append(Inline(trimmed[(trimmed.StartsWith("#### ") ? 5 : 4)..])).Append("</h5>");
                i++;
                continue;
            }
            if (trimmed.StartsWith("## ", StringComparison.Ordinal))
            {
                FlushAll();
                sb.Append("<h4>").Append(Inline(trimmed[3..])).Append("</h4>");
                i++;
                continue;
            }
            if (trimmed.StartsWith("# ", StringComparison.Ordinal))
            {
                FlushAll();
                sb.Append("<h3>").Append(Inline(trimmed[2..])).Append("</h3>");
                i++;
                continue;
            }
            if (trimmed.StartsWith("- ", StringComparison.Ordinal) || trimmed.StartsWith("* ", StringComparison.Ordinal) || trimmed.StartsWith("• ", StringComparison.Ordinal))
            {
                InlineParagraph();
                if (listType != "ul") InlineList();
                listType = "ul";
                listItems.Add(trimmed[2..]);
                i++;
                continue;
            }
            var ordered = Regex.Match(trimmed, @"^(\d+)[.、)]\s+(.+)$");
            if (ordered.Success)
            {
                InlineParagraph();
                if (listType != "ol") InlineList();
                listType = "ol";
                listItems.Add(ordered.Groups[2].Value);
                i++;
                continue;
            }
            if (trimmed.StartsWith("> ", StringComparison.Ordinal))
            {
                FlushAll();
                sb.Append("<blockquote>").Append(Inline(trimmed[2..])).Append("</blockquote>");
                i++;
                continue;
            }
            if (trimmed is "---" or "***")
            {
                FlushAll();
                sb.Append("<hr/>");
                i++;
                continue;
            }
            InlineList();
            paragraph.Add(trimmed);
            i++;
        }
        if (inCode)
            sb.Append("<pre><code>").Append(WebUtility.HtmlEncode(string.Join("\n", code))).Append("</code></pre>");
        FlushAll();
        return sb.ToString();
    }

    /// <summary>纯文本摘要，用于消息预览。</summary>
    public static string ToPlainText(string? markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown)) return "";
        var t = Regex.Replace(markdown, @"```[\s\S]*?```", " ");
        t = Regex.Replace(t, @"!\[[^\]]*\]\([^)]*\)", " ");
        t = Regex.Replace(t, @"\[([^\]]+)\]\([^)]*\)", "$1");
        t = Regex.Replace(t, @"[#>*_`~\-]+", " ");
        t = Regex.Replace(t, @"\s+", " ").Trim();
        return t;
    }

    private static string Inline(string text)
    {
        var encoded = WebUtility.HtmlEncode(text);
        var codeSpans = new Dictionary<string, string>();
        encoded = InlineCodeRegex().Replace(encoded, m =>
        {
            var key = $"\u0001CODE{codeSpans.Count}\u0001";
            codeSpans[key] = "<code>" + m.Groups[1].Value + "</code>";
            return key;
        });
        encoded = BoldRegex().Replace(encoded, "<strong>$1</strong>");
        encoded = ItalicRegex().Replace(encoded, "<em>$1</em>");
        encoded = CiteRegex().Replace(encoded, "<span class=\"cite-mark\">[$1]</span>");
        foreach (var pair in codeSpans) encoded = encoded.Replace(pair.Key, pair.Value);
        return encoded;
    }
}
