using System.Text;
using System.Text.RegularExpressions;
using ZhiYu.Models;

namespace ZhiYu.Services;

public sealed class RetrievedChunk
{
    public required KnowledgeBase KnowledgeBase { get; init; }
    public required KbEntry Entry { get; init; }
    public string Text { get; init; } = "";
    public string Snippet { get; init; } = "";
    public double Score { get; init; }
    public int Order { get; init; }
}

/// <summary>纯本地的轻量关键词检索：中文二元切分 + 英文/数字词，标题与标签加权。</summary>
public static partial class KnowledgeRetriever
{
    private const int MaxChunkChars = 560;
    private const int DefaultTopK = 5;
    private const int MaxContextChars = 4200;
    private const int MaxScopedTopK = 12;

    private static readonly HashSet<string> StopWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "的", "了", "和", "与", "是", "在", "我", "你", "他", "她", "它", "我们", "你们", "他们",
        "什么", "怎么", "如何", "为什么", "请问", "请", "帮我", "一下", "可以", "能否", "是否",
        "这个", "那个", "这些", "那些", "关于", "以及", "还有", "一个", "一种", "吗", "呢", "啊",
        "the", "a", "an", "is", "are", "to", "of", "and", "or", "in", "on", "for", "what", "how", "why"
    };

    private static readonly string[] BroadIntentWords =
    [
        "总结", "概括", "梳理", "大纲", "重点", "复习", "概览", "讲了什么", "讲什么",
        "怎么学", "如何学", "学习路径", "主要讲", "归纳", "串讲", "脉络", "比较", "对比"
    ];

    private static readonly HashSet<string> GreetingWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "你好", "您好", "嗨", "在吗", "hello", "hi", "哈喽", "早上好", "下午好", "晚上好", "谢谢", "感谢"
    };

    // 疑问词与语气助词不参与检索，避免“是什”“法的”之类的跨词碎片带来误命中。
    private static readonly string[] QuestionPhrases =
    [
        "是什么意思", "什么意思", "是什么", "什么是", "为什么", "怎么样", "怎么办",
        "有哪些", "哪一个", "哪个", "哪些", "怎么", "如何", "请问", "请帮我", "帮我",
        "一下", "介绍", "解释", "讲讲", "说说", "告诉我", "能否", "可以", "是否"
    ];

    private static readonly char[] ParticleChars = ['的', '了', '和', '与', '及', '吗', '呢', '啊', '吧', '呀'];

    [GeneratedRegex(@"[\u4e00-\u9fff]+")]
    private static partial Regex CjkRunRegex();

    [GeneratedRegex(@"[a-zA-Z0-9][a-zA-Z0-9._+\-]*")]
    private static partial Regex LatinTokenRegex();

    public static bool IsGreeting(string query)
    {
        var q = Regex.Replace(query.Trim().ToLowerInvariant(), @"[\s，。！？!?,.、~～]+", "");
        return q.Length > 0 && GreetingWords.Contains(q);
    }

    public static List<string> Tokenize(string? query)
    {
        var tokens = new List<string>();
        var q = (query ?? "").ToLowerInvariant();
        foreach (var phrase in QuestionPhrases)
            q = q.Replace(phrase, " ", StringComparison.Ordinal);
        foreach (var ch in ParticleChars)
            q = q.Replace(ch, ' ');
        foreach (Match m in CjkRunRegex().Matches(q))
        {
            var run = m.Value;
            if (run.Length == 1)
            {
                if (!StopWords.Contains(run)) tokens.Add(run);
                continue;
            }
            for (var i = 0; i < run.Length - 1; i++)
            {
                var bg = run.Substring(i, 2);
                if (!StopWords.Contains(bg)) tokens.Add(bg);
            }
            // 保留较短的关键中文短语，用于命中完整词语。
            if (run.Length is >= 2 and <= 5 && !StopWords.Contains(run)) tokens.Add(run);
        }
        foreach (Match m in LatinTokenRegex().Matches(q))
        {
            var w = m.Value;
            if (w.Length >= 2 && !StopWords.Contains(w)) tokens.Add(w);
        }
        return tokens.Distinct().ToList();
    }

    public static int TopKFor(IEnumerable<string>? kbIds, int topK = DefaultTopK) => Math.Clamp(topK, 1, 8);

    public static List<RetrievedChunk> Retrieve(
        AppState state,
        IEnumerable<string>? kbIds,
        string query,
        int topK = DefaultTopK,
        int maxChars = MaxContextChars)
    {
        if (string.IsNullOrWhiteSpace(query)) return [];
        topK = Math.Clamp(topK, 1, 8);
        var selected = (kbIds ?? [])
            .Select(id => state.KnowledgeBases.FirstOrDefault(k => k.Id == id))
            .Where(k => k is not null)
            .Select(k => k!)
            .ToList();
        if (selected.Count == 0) return [];

        var tokens = Tokenize(query);
        var cleanedQuery = CleanQuery(query);
        var broad = IsBroadQuery(query);
        var scored = new List<RetrievedChunk>();
        var order = 0;
        foreach (var kb in selected)
        {
            foreach (var entry in kb.Entries)
            {
                var chunks = SplitIntoChunks(entry.Content);
                for (var ci = 0; ci < chunks.Count; ci++)
                {
                    var text = chunks[ci];
                    var score = ScoreChunk(entry.Title, entry.Tags, text, tokens, cleanedQuery);
                    if (score > 0)
                    {
                        scored.Add(new RetrievedChunk
                        {
                            KnowledgeBase = kb,
                            Entry = entry,
                            Text = text,
                            Snippet = MakeSnippet(text, tokens, 96),
                            Score = score,
                            Order = order++
                        });
                    }
                }
            }
        }

        // 每个条目只保留得分最高的片段，避免引用列表重复。
        var ranked = scored
            .GroupBy(c => c.Entry.Id)
            .Select(g => g.OrderByDescending(c => c.Score).ThenBy(c => c.Order).First())
            .OrderByDescending(c => c.Score)
            .ThenBy(c => c.Order)
            .ToList();

        // 关键词命中后，过滤掉与最高分差距过大的弱相关条目，避免“学习”“核心”等通用词带来无关来源。
        if (ranked.Count > 1)
        {
            var topScore = ranked[0].Score;
            var cutoff = Math.Max(1.2, topScore * 0.36);
            ranked = ranked.Where(c => c.Score >= cutoff).ToList();
        }

        // “总结/梳理/对比”等泛化请求：按知识库轮流选取代表性条目。
        var wantsWholeSelection = broad && Regex.IsMatch(query, "所选|全部|这些|这几个|知识库的|整体|总体");
        if (wantsWholeSelection)
        {
            ranked = BuildBroadSelection(selected, topK);
        }
        else if (broad && (ranked.Count == 0 || tokens.Count == 0 || IsVeryShortUsefulQuery(cleanedQuery)))
        {
            ranked = BuildBroadSelection(selected, topK);
        }
        else if (broad && ranked.Count < Math.Min(topK, 3))
        {
            // 泛化意图下补足其他知识库的代表条目，保证跨库对比时上下文均衡。
            var have = ranked.Select(c => c.Entry.Id).ToHashSet();
            foreach (var c in BuildBroadSelection(selected, topK))
            {
                if (ranked.Count >= topK) break;
                if (have.Add(c.Entry.Id)) ranked.Add(c);
            }
        }

        var result = new List<RetrievedChunk>();
        var total = 0;
        foreach (var c in ranked)
        {
            if (result.Count >= topK) break;
            var piece = c.Text;
            var remaining = maxChars - total;
            if (remaining < 80) break;
            if (piece.Length > remaining) piece = piece[..remaining];
            result.Add(new RetrievedChunk
            {
                KnowledgeBase = c.KnowledgeBase,
                Entry = c.Entry,
                Text = piece,
                Snippet = c.Snippet,
                Score = c.Score,
                Order = c.Order
            });
            total += piece.Length + 32;
        }
        return result;
    }

    /// <summary>当追问没有命中时，用上一轮问题扩大检索范围。</summary>
    public static List<RetrievedChunk> RetrieveWithPrevious(
        AppState state, IEnumerable<string>? kbIds, string query, string? previousUserText, int topK = DefaultTopK)
    {
        var followUp = !string.IsNullOrWhiteSpace(previousUserText) && IsFollowUp(query);
        if (followUp)
        {
            var combined = Retrieve(state, kbIds, previousUserText + " " + query, topK);
            if (combined.Count > 0) return combined;
        }
        var hits = Retrieve(state, kbIds, query, topK);
        if (hits.Count > 0 || !followUp) return hits;
        return Retrieve(state, kbIds, previousUserText!, topK);
    }

    private static bool IsFollowUp(string query) =>
        Regex.IsMatch(query, @"它|这个|那个|这些|那些|上述|其中|这里|这种|为什么|怎么做|误区|例子|举个例子|还有呢|然后呢|再具体");

    /// <summary>
    /// 多书作用域检索：每本书先独立取最佳片段，再按书内归一化得分补足，避免单本高分书挤掉其他书。
    /// </summary>
    public static List<RetrievedChunk> RetrieveScoped(
        AppState state,
        IEnumerable<string>? kbIds,
        string query,
        string? previousUserText = null,
        int topK = 6,
        int maxChars = 6000,
        bool expandNeighbors = false)
    {
        if (state is null || string.IsNullOrWhiteSpace(query)) return [];

        // 严格按传入书单过滤：忽略无效/空 id，按 id 去重，并保持传入顺序。
        var selected = new List<KnowledgeBase>();
        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in kbIds ?? [])
        {
            if (string.IsNullOrWhiteSpace(id) || !seenIds.Add(id)) continue;
            var kb = state.KnowledgeBases.FirstOrDefault(k => k.Id == id);
            if (kb is not null) selected.Add(kb);
        }
        if (selected.Count == 0 || maxChars <= 0) return [];
        topK = Math.Clamp(topK, 1, MaxScopedTopK);

        // 追问最多做三层尝试：上一问+当前问 → 当前问 → 上一问，不继续向外扩大范围。
        var followUp = !string.IsNullOrWhiteSpace(previousUserText) && IsFollowUp(query);
        if (followUp)
        {
            var combined = RetrieveScopedCore(selected, previousUserText + " " + query, topK, maxChars, expandNeighbors);
            if (combined.Count > 0) return combined;
        }
        var hits = RetrieveScopedCore(selected, query, topK, maxChars, expandNeighbors);
        if (hits.Count > 0 || !followUp) return hits;
        return RetrieveScopedCore(selected, previousUserText!, topK, maxChars, expandNeighbors);
    }

    private static List<RetrievedChunk> RetrieveScopedCore(
        List<KnowledgeBase> selected,
        string query,
        int topK,
        int maxChars,
        bool expandNeighbors)
    {
        var tokens = Tokenize(query);
        var cleanedQuery = CleanQuery(query);
        var broad = IsBroadQuery(query);
        var books = new List<ScopedBook>();
        var scanOrder = 0;

        // 每本书独立切片/打分；沿用现有做法，每个条目只保留最高分片段以免引用重复。
        for (var bookIndex = 0; bookIndex < selected.Count; bookIndex++)
        {
            var kb = selected[bookIndex];
            var entryBestChunks = new List<RetrievedChunk>();
            foreach (var entry in kb.Entries)
            {
                var chunks = SplitIntoChunks(entry.Content);
                int bestIndex = -1;
                double bestScore = 0;
                int bestOrder = 0;
                for (int ci = 0; ci < chunks.Count; ci++)
                {
                    var text = chunks[ci];
                    var score = ScoreChunk(entry.Title, entry.Tags, text, tokens, cleanedQuery);
                    if (score <= 0) continue;
                    var order = scanOrder++;
                    if (bestIndex < 0 || score > bestScore || (score == bestScore && order < bestOrder))
                    {
                        bestIndex = ci;
                        bestScore = score;
                        bestOrder = order;
                    }
                }
                if (bestIndex >= 0)
                {
                    var central = chunks[bestIndex];
                    // 长条目里的一句诗、一段论证可能跨越相邻块；老师会话把命中块前后各一块
                    // 一起送入上下文，避免只看到标题/上句却看不到下句。引用摘录仍取命中块本身。
                    var context = expandNeighbors
                        ? ExpandNeighborChunks(chunks, bestIndex)
                        : central;
                    entryBestChunks.Add(new RetrievedChunk
                    {
                        KnowledgeBase = kb,
                        Entry = entry,
                        Text = context,
                        Snippet = MakeSnippet(central, tokens, 96),
                        Score = bestScore,
                        Order = bestOrder
                    });
                }
            }

            if (entryBestChunks.Count > 0)
            {
                var bookTop = entryBestChunks.Max(c => c.Score);
                // 书内相对过滤：弱于本书最高分一定比例的片段不再补位，但本书最佳片段始终保留。
                var cutoff = Math.Max(1.2, bookTop * 0.36);
                var best = entryBestChunks
                    .OrderByDescending(c => c.Score)
                    .ThenBy(c => c.Order)
                    .First();
                var candidates = entryBestChunks
                    .Where(c => c.Score >= cutoff || ReferenceEquals(c, best))
                    .OrderByDescending(c => c.Score)
                    .ThenBy(c => c.Order)
                    .Select(c => new ScopedCandidate
                    {
                        Chunk = c,
                        Normalized = bookTop > 0 ? c.Score / bookTop : 0
                    })
                    .ToList();
                books.Add(new ScopedBook
                {
                    Best = candidates[0],
                    Candidates = candidates,
                    BookTop = bookTop,
                    BookIndex = bookIndex
                });
            }
            else if (broad)
            {
                // 泛化请求即使关键词很弱，也为有内容的书保留一条代表性片段。
                var representative = FirstRepresentativeChunk(kb, scanOrder);
                if (representative is null) continue;
                scanOrder++;
                books.Add(new ScopedBook
                {
                    Best = new ScopedCandidate { Chunk = representative, Normalized = 0 },
                    Candidates = [],
                    BookTop = 0,
                    BookIndex = bookIndex
                });
            }
        }
        if (books.Count == 0) return [];

        var picked = new List<RetrievedChunk>();
        var chosenEntries = new HashSet<(KnowledgeBase Kb, KbEntry Entry)>();
        var totalChars = 0;

        // 覆盖阶段：按本书最高分从高到低覆盖最多 topK 本书；预算按剩余名额公平切分，
        // 这样 topK / maxChars 较小时也不会由前面的书吃光预算而挤掉后面的书。
        var coverBooks = books
            .OrderByDescending(b => b.BookTop)
            .ThenBy(b => b.BookIndex)
            .Take(topK)
            .ToList();
        for (var i = 0; i < coverBooks.Count; i++)
        {
            var remaining = maxChars - totalChars;
            if (remaining <= 0) break;
            var slots = coverBooks.Count - i;
            var allowance = Math.Max(1, remaining / slots);
            var source = coverBooks[i].Best.Chunk;
            var piece = TruncateForBudget(source.Text, allowance);
            if (piece.Length == 0) continue;
            if (!chosenEntries.Add((source.KnowledgeBase, source.Entry))) continue;
            picked.Add(WithText(source, piece));
            totalChars += piece.Length;
        }

        // 补位阶段：按书轮转分配名额，而不是让一本书凭归一化分数拿走全部剩余位置。
        // 两本书 topK=6 时，每本书在保底 1 条后还能各拿 2 条，避免“比较两本书”只有
        // 一本书的 5 段和另一本书的 1 段。书内仍按归一化得分、原始分和扫描顺序排序。
        var extraQueues = coverBooks
            .Select(b => new Queue<ScopedCandidate>(b.Candidates
                .Where(c => !chosenEntries.Contains((c.Chunk.KnowledgeBase, c.Chunk.Entry)))
                .OrderByDescending(c => c.Normalized)
                .ThenByDescending(c => c.Chunk.Score)
                .ThenBy(c => c.Chunk.Order)))
            .ToList();
        var progressed = true;
        while (picked.Count < topK && progressed)
        {
            progressed = false;
            foreach (var queue in extraQueues)
            {
                if (picked.Count >= topK) break;
                var remaining = maxChars - totalChars;
                if (remaining <= 0) break;
                ScopedCandidate? next = null;
                while (queue.Count > 0)
                {
                    var candidate = queue.Dequeue();
                    if (chosenEntries.Contains((candidate.Chunk.KnowledgeBase, candidate.Chunk.Entry))) continue;
                    next = candidate;
                    break;
                }
                if (next is null) continue;
                var source = next.Chunk;
                var piece = TruncateForBudget(source.Text, remaining);
                if (piece.Length == 0) continue;
                if (!chosenEntries.Add((source.KnowledgeBase, source.Entry))) continue;
                picked.Add(WithText(source, piece));
                totalChars += piece.Length;
                progressed = true;
            }
        }

        // 泛化请求再按 BuildBroadSelection 的轮转思路补充各书其他条目的代表片段。
        if (broad)
        {
            foreach (var candidate in BuildBroadSelection(selected, topK))
            {
                if (picked.Count >= topK) break;
                var remaining = maxChars - totalChars;
                if (remaining <= 0) break;
                var piece = TruncateForBudget(candidate.Text, remaining);
                if (piece.Length == 0) continue;
                if (!chosenEntries.Add((candidate.KnowledgeBase, candidate.Entry))) continue;
                picked.Add(WithText(candidate, piece));
                totalChars += piece.Length;
            }
        }

        // 输出顺序即优先级顺序；Snippet 按最终（可能被预算截断的）文本重新生成。
        var result = new List<RetrievedChunk>(picked.Count);
        for (var i = 0; i < picked.Count; i++)
        {
            var c = picked[i];
            result.Add(new RetrievedChunk
            {
                KnowledgeBase = c.KnowledgeBase,
                Entry = c.Entry,
                Text = c.Text,
                Snippet = string.IsNullOrWhiteSpace(c.Snippet) ? MakeSnippet(c.Text, tokens, 96) : c.Snippet,
                Score = c.Score,
                Order = i
            });
        }
        return result;
    }

    private static string ExpandNeighborChunks(List<string> chunks, int bestIndex)
    {
        if (chunks.Count <= 1) return chunks[bestIndex];
        int start = Math.Max(0, bestIndex - 1);
        int end = Math.Min(chunks.Count - 1, bestIndex + 1);
        var sb = new StringBuilder();
        for (int i = start; i <= end; i++)
        {
            if (i > start) sb.Append("\n\n");
            sb.Append(chunks[i]);
        }
        return sb.ToString();
    }

    private static RetrievedChunk WithText(RetrievedChunk source, string text) => new()
    {
        KnowledgeBase = source.KnowledgeBase,
        Entry = source.Entry,
        Text = text,
        Snippet = source.Snippet,
        Score = source.Score,
        Order = source.Order
    };

    private static string TruncateForBudget(string text, int maxLength)
    {
        if (maxLength <= 0) return "";
        if (text.Length <= maxLength) return text;
        return text[..maxLength].TrimEnd();
    }

    private static RetrievedChunk? FirstRepresentativeChunk(KnowledgeBase kb, int order)
    {
        foreach (var entry in kb.Entries)
        {
            var chunk = SplitIntoChunks(entry.Content).FirstOrDefault();
            if (chunk is null) continue;
            return new RetrievedChunk
            {
                KnowledgeBase = kb,
                Entry = entry,
                Text = chunk,
                Snippet = MakeSnippet(chunk, [], 96),
                Score = 0,
                Order = order
            };
        }
        return null;
    }

    private sealed class ScopedCandidate
    {
        public required RetrievedChunk Chunk { get; init; }
        public double Normalized { get; init; }
    }

    private sealed class ScopedBook
    {
        public required ScopedCandidate Best { get; init; }
        public required List<ScopedCandidate> Candidates { get; init; }
        public double BookTop { get; init; }
        public int BookIndex { get; init; }
    }

    public static List<RetrievedChunk> BuildBroadSelection(List<KnowledgeBase> selected, int topK)
    {
        var result = new List<RetrievedChunk>();
        var maxEntries = selected.Count == 0 ? 0 : selected.Max(k => k.Entries.Count);
        var knocks = 0;
        var order = 0;
        for (var i = 0; i < maxEntries && result.Count < topK; i++)
        {
            foreach (var kb in selected)
            {
                if (result.Count >= topK) break;
                if (i >= kb.Entries.Count) continue;
                knocks++;
                if (knocks > 1000) break;
                var entry = kb.Entries[i];
                var chunk = SplitIntoChunks(entry.Content).FirstOrDefault() ?? entry.Content;
                result.Add(new RetrievedChunk
                {
                    KnowledgeBase = kb,
                    Entry = entry,
                    Text = chunk,
                    Snippet = MakeSnippet(chunk, [], 96),
                    Score = 0,
                    Order = order++
                });
            }
        }
        return result;
    }

    public static bool IsBroadQuery(string? query)
    {
        var q = query ?? "";
        return BroadIntentWords.Any(w => q.Contains(w, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsVeryShortUsefulQuery(string cleaned) => cleaned.Length is > 0 and <= 6;

    private static string CleanQuery(string query)
    {
        var s = (query ?? "").ToLowerInvariant();
        s = Regex.Replace(s, @"[\s，。！？!?,.、；;：:""'“”‘’（）()【】\[\]《》<>]+", "");
        foreach (var w in new[] { "请问", "请帮我", "帮我", "麻烦", "一下", "什么是", "是什么", "怎么样", "怎么", "如何", "为什么" })
            s = s.Replace(w, "", StringComparison.Ordinal);
        return s;
    }

    private static double ScoreChunk(string title, List<string> tags, string text, List<string> tokens, string cleanedQuery)
    {
        var titleL = title.ToLowerInvariant();
        var tagsL = string.Join(" ", tags).ToLowerInvariant();
        var textL = text.ToLowerInvariant();
        double score = 0;
        foreach (var token in tokens)
        {
            if (titleL.Contains(token, StringComparison.Ordinal)) score += 5;
            if (tagsL.Contains(token, StringComparison.Ordinal)) score += 3;
            if (textL.Contains(token, StringComparison.Ordinal))
            {
                var count = Math.Min(4, CountOccurrences(textL, token));
                score += 1.0 + 0.4 * (count - 1);
            }
        }
        if (cleanedQuery.Length >= 2)
        {
            if (titleL.Contains(cleanedQuery, StringComparison.Ordinal)) score += 9;
            if (tagsL.Contains(cleanedQuery, StringComparison.Ordinal)) score += 5;
            if (textL.Contains(cleanedQuery, StringComparison.Ordinal)) score += 2;
        }
        return score;
    }

    private static int CountOccurrences(string haystack, string needle)
    {
        var count = 0;
        var idx = 0;
        while ((idx = haystack.IndexOf(needle, idx, StringComparison.Ordinal)) >= 0)
        {
            count++;
            idx += needle.Length;
            if (count >= 8) break;
        }
        return count;
    }

    public static List<string> SplitIntoChunks(string? content)
    {
        content = (content ?? "").Trim();
        if (content.Length == 0) return [];
        if (content.Length <= MaxChunkChars) return [content];
        var result = new List<string>();
        var paragraphs = Regex.Split(content, @"\n\s*\n");
        var current = new StringBuilder();
        void Flush()
        {
            var s = current.ToString().Trim();
            if (s.Length > 0) result.Add(s);
            current.Clear();
        }
        foreach (var p in paragraphs)
        {
            var para = p.Trim();
            if (para.Length == 0) continue;
            if (para.Length > MaxChunkChars)
            {
                Flush();
                var pos = 0;
                while (pos < para.Length)
                {
                    var len = Math.Min(MaxChunkChars, para.Length - pos);
                    if (pos + len < para.Length)
                    {
                        var window = para.Substring(pos, len);
                        var cut = Math.Max(window.LastIndexOfAny(['。', '！', '？', '；', '!', '?', ';', '\n']), window.LastIndexOf(' '));
                        if (cut > len * 0.55) len = cut + 1;
                    }
                    var part = para.Substring(pos, len).Trim();
                    if (part.Length > 0) result.Add(part);
                    pos += len;
                }
            }
            else if (current.Length + para.Length + 2 > MaxChunkChars)
            {
                Flush();
                current.Append(para);
            }
            else
            {
                if (current.Length > 0) current.Append("\n\n");
                current.Append(para);
            }
        }
        Flush();
        return result.Count > 0 ? result : [content[..Math.Min(content.Length, MaxChunkChars)]];
    }

    public static string MakeSnippet(string text, IReadOnlyList<string> tokens, int maxLength)
    {
        var flat = Regex.Replace(text ?? "", @"\s+", " ").Trim();
        if (flat.Length <= maxLength) return flat;
        var lower = flat.ToLowerInvariant();
        var firstHit = -1;
        foreach (var t in tokens)
        {
            var i = lower.IndexOf(t, StringComparison.Ordinal);
            if (i >= 0 && (firstHit < 0 || i < firstHit)) firstHit = i;
        }
        var start = firstHit < 0 ? 0 : Math.Max(0, firstHit - 18);
        if (start + maxLength > flat.Length) start = Math.Max(0, flat.Length - maxLength);
        var snip = flat.Substring(start, Math.Min(maxLength, flat.Length - start));
        return (start > 0 ? "…" : "") + snip + (start + maxLength < flat.Length ? "…" : "");
    }
}
