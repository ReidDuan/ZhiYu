using System.Text;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
using UglyToad.PdfPig.Exceptions;

namespace ZhiYu.Services.Documents;

internal static class PdfDocumentParser
{
    private const string EncryptedMessage = "该 PDF 已加密（受密码保护），暂不支持导入加密 PDF。请先移除密码保护后再试。";
    private const string NoTextMessage = "该 PDF 没有可提取的文字层，可能是扫描件或纯图片 PDF，暂不支持 OCR。请先将其转换为可复制文字的 PDF，或改用 TXT/EPUB 格式导入。";
    private const string CorruptMessage = "PDF 文件损坏或格式不受支持，无法读取。请确认文件完整，或重新导出后再试。";

    // PDF 每页固定按上/中/下三带生成基础条目。三带都取自真实的词框几何位置；
    // 页面文字过少、词框缺失或内容顺序无法还原时，回退为把整页正文按边界顺序切成 3 段。
    private static readonly string[] BandLabels = { "上", "中", "下" };
    private static readonly char[] SentenceMarks = { '。', '！', '？', '!', '?', '；', ';', '…' };
    private const string ClosingQuotes = "”’」』）)]】\"'";

    public static ParsedDocument Parse(byte[] data, string fileName, CancellationToken ct)
    {
        try
        {
            using PdfDocument document = PdfDocument.Open(data);
            if (document.IsEncrypted)
            {
                throw new DocumentImportException(EncryptedMessage);
            }

            string? title = null;
            string? author = null;
            try
            {
                var information = document.Information;
                if (information != null)
                {
                    title = DocumentText.CollapseInline(information.Title);
                    author = DocumentText.CollapseInline(information.Author);
                }
            }
            catch (Exception)
            {
            }

            var entries = new List<ImportedDocumentEntry>();
            bool truncated = false;
            int pageCounter = 0;

            foreach (UglyToad.PdfPig.Content.Page page in document.GetPages())
            {
                ct.ThrowIfCancellationRequested();
                pageCounter++;

                string raw = "";
                try
                {
                    raw = ContentOrderTextExtractor.GetText(page, true) ?? "";
                }
                catch (Exception)
                {
                    raw = "";
                }
                if (string.IsNullOrWhiteSpace(raw))
                {
                    try
                    {
                        raw = page.Text ?? "";
                    }
                    catch (Exception)
                    {
                        raw = "";
                    }
                }

                string text = DocumentText.CleanPdfText(raw);
                if (text.Length == 0) continue;

                int pageNo = page.Number > 0 ? page.Number : pageCounter;
                List<(string Label, string Content)> parts = BuildPageParts(page, text);
                foreach ((string label, string content) in parts)
                {
                    // 每带仍受硬上限约束：带内容超过 8000 字时按原切块逻辑续拆并追加（i/n）。
                    List<string> chunks = content.Length <= DocumentText.ChunkHardMax
                        ? new List<string> { content }
                        : DocumentText.SplitIntoChunks(content, 3600, 2200, DocumentText.ChunkHardMax);
                    string partTitle = label.Length == 0 ? $"第 {pageNo} 页" : $"第 {pageNo} 页（{label}）";
                    for (int i = 0; i < chunks.Count; i++)
                    {
                        if (entries.Count >= DocumentText.MaxEntries)
                        {
                            truncated = true;
                            break;
                        }
                        string entryTitle = chunks.Count == 1
                            ? partTitle
                            : $"{partTitle}（{i + 1}/{chunks.Count}）";
                        entries.Add(new ImportedDocumentEntry
                        {
                            Title = entryTitle,
                            Content = chunks[i],
                            Tags = new List<string> { "PDF" }
                        });
                    }
                    if (truncated) break;
                }
                if (truncated) break;
            }

            if (entries.Count == 0)
            {
                throw new DocumentImportException(NoTextMessage);
            }

            return new ParsedDocument
            {
                Title = title,
                Author = author,
                FormatLabel = "PDF 文档",
                SourceFormat = "PDF",
                Icon = "📄",
                Color = "#2E6685",
                Tag = "PDF",
                Entries = entries,
                Notice = truncated ? $"PDF 内容较多，已仅导入前 {DocumentText.MaxEntries} 条，其余页面已省略。" : null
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
        catch (PdfDocumentEncryptedException)
        {
            throw new DocumentImportException(EncryptedMessage);
        }
        catch (Exception)
        {
            throw new DocumentImportException(CorruptMessage);
        }
    }

    /// <summary>
    /// 生成一页的基础条目（上/中/下）。只有不足 3 个可见字符的页才退化为单条（标题“第 N 页”），
    /// 因此 1–2 字页也不会被丢弃；其余非空页固定返回 3 个非空部分。
    /// </summary>
    private static List<(string Label, string Content)> BuildPageParts(UglyToad.PdfPig.Content.Page page, string text)
    {
        var parts = new List<(string, string)>(3);
        if (CountVisibleCharacters(text) < BandLabels.Length)
        {
            parts.Add(("", text));
            return parts;
        }

        if (TryGetGeometricBands(page, out List<string> bands) && BandsMatchFullText(text, bands))
        {
            for (int i = 0; i < BandLabels.Length; i++) parts.Add((BandLabels[i], bands[i]));
            return parts;
        }

        if (TrySplitPageIntoThree(text, out bands))
        {
            for (int i = 0; i < BandLabels.Length; i++) parts.Add((BandLabels[i], bands[i]));
            return parts;
        }

        // 理论上不会走到这里（可见字符 ≥ 3 时按字符均分一定能成功）；保留整页单条兜底，避免丢正文。
        parts.Add(("", text));
        return parts;
    }

    /// <summary>
    /// 按 page.GetWords() 的词框中点 Y 把词分到上/中/下三带。
    /// 页面坐标原点在左下，Y 越大越靠上；垂直范围取该页所有词框的正文范围。
    /// 词序沿用 PdfPig 的词提取顺序（内容流/阅读顺序），不做按词频重排。
    /// </summary>
    private static bool TryGetGeometricBands(UglyToad.PdfPig.Content.Page page, out List<string> bands)
    {
        bands = new List<string>();
        var words = new List<Word>();
        try
        {
            foreach (Word word in page.GetWords())
            {
                if (word is null || string.IsNullOrEmpty(word.Text)) continue;
                words.Add(word);
            }
        }
        catch (Exception)
        {
            return false;
        }
        if (words.Count == 0) return false;

        double minBottom = double.MaxValue;
        double maxTop = double.MinValue;
        foreach (Word word in words)
        {
            var box = word.BoundingBox;
            double top = box.Top;
            double bottom = box.Bottom;
            if (double.IsNaN(top) || double.IsInfinity(top) || double.IsNaN(bottom) || double.IsInfinity(bottom)) return false;
            if (top > maxTop) maxTop = top;
            if (bottom < minBottom) minBottom = bottom;
        }

        double height = maxTop - minBottom;
        if (!(height > 0) || double.IsInfinity(height)) return false;

        double topCut = maxTop - height / 3.0;
        double bottomCut = maxTop - height * 2.0 / 3.0;
        var builders = new[] { new StringBuilder(), new StringBuilder(), new StringBuilder() };
        foreach (Word word in words)
        {
            var box = word.BoundingBox;
            double midY = (box.Top + box.Bottom) / 2.0;
            int band = midY >= topCut ? 0 : (midY >= bottomCut ? 1 : 2);
            if (builders[band].Length > 0) builders[band].Append(' ');
            builders[band].Append(word.Text);
        }

        for (int i = 0; i < builders.Length; i++)
        {
            string band = DocumentText.CleanPdfText(builders[i].ToString());
            if (band.Length == 0) return false;
            bands.Add(band);
        }
        return true;
    }

    /// <summary>
    /// 校验“按带拼接后的正文”与整页清理正文（忽略空白）完全一致。
    /// ContentOrderTextExtractor 与 page.GetWords() 可能对空格、换行甚至词序给出不同结果；
    /// 一旦不一致就回退到整页正文切三段，保证不串序、不丢字、不重复。
    /// </summary>
    private static bool BandsMatchFullText(string fullText, List<string> bands)
    {
        if (bands.Count != BandLabels.Length) return false;
        var joined = new StringBuilder();
        foreach (string band in bands) joined.Append(band);
        string left = StripWhitespace(joined.ToString());
        string right = StripWhitespace(fullText);
        return left.Length > 0 && string.Equals(left, right, StringComparison.Ordinal);
    }

    private static int CountVisibleCharacters(string text)
    {
        int count = 0;
        foreach (char c in text)
        {
            if (!char.IsWhiteSpace(c)) count++;
        }
        return count;
    }

    private static string StripWhitespace(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (char c in text)
        {
            if (!char.IsWhiteSpace(c)) sb.Append(c);
        }
        return sb.ToString();
    }

    /// <summary>整页回退：优先段落边界，其次句子边界、换行/词边界，最后按字符均分。</summary>
    private static bool TrySplitPageIntoThree(string text, out List<string> parts)
    {
        parts = new List<string>();
        if (TrySplitByCuts(text, ParagraphCuts(text), out parts)) return true;
        if (TrySplitByCuts(text, SentenceCuts(text), out parts)) return true;
        if (TrySplitByCuts(text, NewlineCuts(text), out parts)) return true;
        if (TrySplitByCuts(text, WordCuts(text), out parts)) return true;
        return TrySplitByCharacters(text, out parts);
    }

    private static List<int> ParagraphCuts(string text)
    {
        var cuts = new List<int>();
        int index = 0;
        while (index < text.Length)
        {
            int found = text.IndexOf("\n\n", index, StringComparison.Ordinal);
            if (found < 0) break;
            cuts.Add(found + 2);
            index = found + 2;
        }
        return cuts;
    }

    private static List<int> NewlineCuts(string text)
    {
        var cuts = new List<int>();
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == '\n') cuts.Add(i + 1);
        }
        return cuts;
    }

    private static List<int> WordCuts(string text)
    {
        var cuts = new List<int>();
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == ' ' || text[i] == '\t') cuts.Add(i + 1);
        }
        return cuts;
    }

    /// <summary>中英文句末标点后的切点；英文句点只在后面是空白/结尾且不是小数点或省略号时计入。</summary>
    private static List<int> SentenceCuts(string text)
    {
        var cuts = new List<int>();
        int length = text.Length;
        for (int i = 0; i < length; i++)
        {
            char c = text[i];
            bool mark = Array.IndexOf(SentenceMarks, c) >= 0;
            if (!mark && c == '.')
            {
                bool nextIsBoundary = i + 1 >= length || char.IsWhiteSpace(text[i + 1]);
                bool nextIsDigit = i + 1 < length && char.IsDigit(text[i + 1]);
                bool prevIsDigit = i > 0 && char.IsDigit(text[i - 1]);
                bool prevIsDot = i > 0 && text[i - 1] == '.';
                mark = nextIsBoundary && !nextIsDigit && !prevIsDigit && !prevIsDot;
            }
            if (!mark) continue;

            int j = i + 1;
            while (j < length && (Array.IndexOf(SentenceMarks, text[j]) >= 0 || ClosingQuotes.IndexOf(text[j]) >= 0)) j++;
            if (j < length) cuts.Add(j);
            i = j - 1;
        }
        return cuts;
    }

    /// <summary>在候选切点中，为每段挑选最接近 1/3、2/3 位置的切点，确保三段非空。</summary>
    private static bool TrySplitByCuts(string text, List<int> rawCuts, out List<string> parts)
    {
        parts = new List<string>();
        if (rawCuts.Count < 2) return false;
        var cuts = new List<int>(rawCuts.Count);
        foreach (int cut in rawCuts)
        {
            if (cut > 0 && cut < text.Length) cuts.Add(cut);
        }
        cuts.Sort();
        var unique = new List<int>(cuts.Count);
        foreach (int cut in cuts)
        {
            if (unique.Count == 0 || unique[^1] != cut) unique.Add(cut);
        }
        if (unique.Count < 2) return false;

        int target1 = text.Length / 3;
        int target2 = text.Length * 2 / 3;
        int bestA = -1;
        int bestB = -1;
        long bestScore = long.MaxValue;
        for (int a = 0; a < unique.Count - 1; a++)
        {
            int b = NearestIndex(unique, target2);
            if (b <= a) b = a + 1;
            if (b >= unique.Count) b = unique.Count - 1;
            if (b <= a) continue;
            long score = Math.Abs((long)unique[a] - target1) + Math.Abs((long)unique[b] - target2);
            if (score >= bestScore) continue;
            string first = text[..unique[a]].Trim();
            string second = text[unique[a]..unique[b]].Trim();
            string third = text[unique[b]..].Trim();
            if (first.Length == 0 || second.Length == 0 || third.Length == 0) continue;
            bestScore = score;
            bestA = unique[a];
            bestB = unique[b];
        }
        if (bestA < 0) return false;
        parts.Add(text[..bestA].Trim());
        parts.Add(text[bestA..bestB].Trim());
        parts.Add(text[bestB..].Trim());
        return true;
    }

    private static int NearestIndex(List<int> cuts, int target)
    {
        int low = 0;
        int high = cuts.Count - 1;
        while (low < high)
        {
            int mid = low + (high - low) / 2;
            if (cuts[mid] < target) low = mid + 1;
            else high = mid;
        }
        if (low > 0 && Math.Abs(cuts[low - 1] - target) <= Math.Abs(cuts[low] - target)) return low - 1;
        return low;
    }

    /// <summary>按非空白字符数近似三等分；切点落在代理对低位时回退到高位，避免截断字符。</summary>
    private static bool TrySplitByCharacters(string text, out List<string> parts)
    {
        parts = new List<string>();
        var positions = new List<int>();
        for (int i = 0; i < text.Length; i++)
        {
            if (!char.IsWhiteSpace(text[i])) positions.Add(i);
        }
        int visible = positions.Count;
        if (visible < 3) return false;

        int firstGroup = visible / 3;
        int secondGroup = visible * 2 / 3;
        if (firstGroup <= 0) firstGroup = 1;
        if (secondGroup <= firstGroup) secondGroup = firstGroup + 1;
        if (secondGroup >= visible) secondGroup = visible - 1;

        int cut1 = positions[firstGroup];
        int cut2 = positions[secondGroup];
        if (char.IsLowSurrogate(text[cut1])) cut1--;
        if (char.IsLowSurrogate(text[cut2])) cut2--;
        if (cut1 <= 0) cut1 = 1;
        if (cut2 <= cut1) cut2 = cut1 + 1;
        if (cut2 >= text.Length) cut2 = text.Length - 1;
        if (cut2 <= cut1) return false;

        string first = text[..cut1].Trim();
        string second = text[cut1..cut2].Trim();
        string third = text[cut2..].Trim();
        if (first.Length == 0 || second.Length == 0 || third.Length == 0) return false;
        parts.Add(first);
        parts.Add(second);
        parts.Add(third);
        return true;
    }
}
