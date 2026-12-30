using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace ZhiYu.Services.Documents;

internal sealed class HtmlExtractionResult
{
    public string Text { get; set; } = "";

    public string Title { get; set; } = "";

    public List<string> Headings { get; set; } = new();
}

internal static class HtmlTextExtractor
{
    private static readonly HashSet<string> SkipNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "script", "style", "svg", "head", "noscript", "template", "iframe", "object", "embed", "canvas", "video", "audio", "select", "math"
    };

    private static readonly HashSet<string> BlockNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "p", "div", "h1", "h2", "h3", "h4", "h5", "h6", "li", "ul", "ol", "dl", "dt", "dd", "tr", "table", "thead", "tbody", "tfoot",
        "blockquote", "pre", "section", "article", "header", "footer", "aside", "main", "nav", "figure", "figcaption", "hr", "address",
        "center", "form", "fieldset", "details", "summary", "caption", "td", "th", "body", "html"
    };

    private static readonly Regex WhitespaceRx = new(@"\s+", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex CommentRx = new(@"<!--.*?-->", RegexOptions.Singleline | RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex TitleRx = new(@"<title\b[^>]*>(.*?)</title\s*>", RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex HeadingRx = new(@"<h([1-3])\b[^>]*>(.*?)</h\1\s*>", RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex HeadRx = new(@"<head\b[^>]*>.*?</head\s*>", RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex SkipElementRx = new(@"<(script|style|svg|noscript|template|iframe|object|embed|canvas|video|audio|select)\b[^>]*>.*?</\1\s*>", RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex SelfClosingSkipRx = new(@"<(script|style|svg|noscript|template|iframe|object|embed|canvas|video|audio|select)\b[^>]*/\s*>", RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex BodyOpenRx = new(@"<body\b[^>]*>", RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex BodyCloseRx = new(@"</body\s*>", RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex RawWhitespaceRx = new(@"[\r\n\t\f\v\u00A0]+", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex BrRx = new(@"<br\b[^>]*>", RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex BlockRx = new(@"</?(p|div|h[1-6]|li|ul|ol|dl|dt|dd|tr|table|thead|tbody|tfoot|blockquote|pre|section|article|header|footer|aside|main|nav|figure|figcaption|hr|address|center|form|fieldset|details|summary|caption)\b[^>]*>", RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex CellRx = new(@"</?(td|th)\b[^>]*>", RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex TagRx = new(@"</?[A-Za-z][^>]*>|<![^>]*>|<\?[^>]*\?>", RegexOptions.Singleline | RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static HtmlExtractionResult Extract(string? html)
    {
        if (string.IsNullOrEmpty(html)) return new HtmlExtractionResult();
        string s = html!.TrimStart('\uFEFF');
        if (TryLoadXml(s, out XDocument document))
        {
            try
            {
                var result = new HtmlExtractionResult
                {
                    Title = ExtractXmlTitle(document),
                    Headings = ExtractXmlHeadings(document),
                    Text = ExtractXmlBody(document)
                };
                return result;
            }
            catch (Exception)
            {
                return ExtractLoose(s);
            }
        }
        return ExtractLoose(s);
    }

    public static HtmlExtractionResult ExtractLoose(string? html)
    {
        var result = new HtmlExtractionResult();
        if (string.IsNullOrEmpty(html)) return result;
        string s = html!.TrimStart('\uFEFF');

        s = CommentRx.Replace(s, " ");
        Match titleMatch = TitleRx.Match(s);
        if (titleMatch.Success) result.Title = CleanInline(DecodeAndStrip(titleMatch.Groups[1].Value));
        foreach (Match headingMatch in HeadingRx.Matches(s))
        {
            string heading = CleanInline(DecodeAndStrip(headingMatch.Groups[2].Value));
            if (heading.Length > 0) result.Headings.Add(heading);
        }

        s = HeadRx.Replace(s, " ");
        s = SkipElementRx.Replace(s, " ");
        s = SelfClosingSkipRx.Replace(s, " ");
        s = CommentRx.Replace(s, " ");

        Match bodyOpen = BodyOpenRx.Match(s);
        if (bodyOpen.Success)
        {
            s = s[(bodyOpen.Index + bodyOpen.Length)..];
            Match bodyClose = BodyCloseRx.Match(s);
            if (bodyClose.Success) s = s[..bodyClose.Index];
        }
        else
        {
            Match bodyClose = BodyCloseRx.Match(s);
            if (bodyClose.Success) s = s[..bodyClose.Index];
        }

        s = RawWhitespaceRx.Replace(s, " ");
        s = BrRx.Replace(s, "\n");
        s = BlockRx.Replace(s, "\n\n");
        s = CellRx.Replace(s, "\n");
        s = CommentRx.Replace(s, " ");
        s = TagRx.Replace(s, "");
        s = WebUtility.HtmlDecode(s);
        result.Text = DocumentText.CleanText(s);
        return result;
    }

    private static bool TryLoadXml(string text, out XDocument document)
    {
        document = null!;
        try
        {
            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                IgnoreComments = false,
                IgnoreProcessingInstructions = true,
                IgnoreWhitespace = false,
                CheckCharacters = false,
                MaxCharactersInDocument = 64L * 1024 * 1024
            };
            using var reader = XmlReader.Create(new StringReader(text), settings);
            document = XDocument.Load(reader, LoadOptions.None);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static string ExtractXmlTitle(XDocument document)
    {
        XElement? head = document.Descendants().FirstOrDefault(e => e.Name.LocalName.Equals("head", StringComparison.OrdinalIgnoreCase));
        XElement? title = head?.Descendants().FirstOrDefault(e => e.Name.LocalName.Equals("title", StringComparison.OrdinalIgnoreCase))
            ?? document.Descendants().FirstOrDefault(e => e.Name.LocalName.Equals("title", StringComparison.OrdinalIgnoreCase));
        return title == null ? "" : DocumentText.CollapseInline(InlineText(title));
    }

    private static List<string> ExtractXmlHeadings(XDocument document)
    {
        var headings = new List<string>();
        foreach (XElement element in document.Descendants())
        {
            string name = element.Name.LocalName;
            if (!(name.Equals("h1", StringComparison.OrdinalIgnoreCase) || name.Equals("h2", StringComparison.OrdinalIgnoreCase) || name.Equals("h3", StringComparison.OrdinalIgnoreCase))) continue;
            if (HasSkippedAncestor(element, includeHead: true)) continue;
            string heading = DocumentText.CollapseInline(InlineText(element));
            if (heading.Length > 0) headings.Add(heading);
        }
        return headings;
    }

    private static string ExtractXmlBody(XDocument document)
    {
        XElement? body = document.Descendants().FirstOrDefault(e => e.Name.LocalName.Equals("body", StringComparison.OrdinalIgnoreCase));
        XElement root = body ?? document.Root ?? throw new InvalidOperationException("empty document");
        var sb = new StringBuilder();
        WalkXml(root, sb);
        return DocumentText.CleanText(sb.ToString());
    }

    private static void WalkXml(XElement parent, StringBuilder sb)
    {
        foreach (XNode node in parent.Nodes())
        {
            switch (node)
            {
                case XCData cdata:
                    AppendCollapsed(sb, cdata.Value);
                    break;
                case XText text:
                    AppendCollapsed(sb, text.Value);
                    break;
                case XElement element:
                    string name = element.Name.LocalName.ToLowerInvariant();
                    if (name == "br")
                    {
                        sb.Append('\n');
                        continue;
                    }
                    if (SkipNames.Contains(name)) continue;
                    if (BlockNames.Contains(name))
                    {
                        if (name == "td" || name == "th")
                        {
                            sb.Append('\n');
                            WalkXml(element, sb);
                            sb.Append('\n');
                        }
                        else
                        {
                            sb.Append("\n\n");
                            WalkXml(element, sb);
                            sb.Append("\n\n");
                        }
                    }
                    else
                    {
                        WalkXml(element, sb);
                    }
                    break;
            }
        }
    }

    private static void AppendCollapsed(StringBuilder sb, string? value)
    {
        if (string.IsNullOrEmpty(value)) return;
        sb.Append(WhitespaceRx.Replace(value, " "));
    }

    private static bool HasSkippedAncestor(XElement element, bool includeHead)
    {
        foreach (XElement ancestor in element.Ancestors())
        {
            string name = ancestor.Name.LocalName.ToLowerInvariant();
            if (name == "head" && includeHead) return true;
            if (name == "head") continue;
            if (SkipNames.Contains(name)) return true;
        }
        return false;
    }

    private static string InlineText(XElement element)
    {
        var sb = new StringBuilder();
        foreach (XNode node in element.DescendantNodes())
        {
            if (node is XText text) sb.Append(text.Value);
            else if (node is XCData cdata) sb.Append(cdata.Value);
        }
        return sb.ToString();
    }

    private static string CleanInline(string? text)
    {
        string value = DocumentText.CollapseInline(WebUtility.HtmlDecode(text ?? ""));
        return value.Trim();
    }

    private static string DecodeAndStrip(string html)
    {
        return TagRx.Replace(html, "");
    }
}
