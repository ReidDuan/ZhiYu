using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using ZhiYu.Models;
using ZhiYu.Services;

Console.OutputEncoding = Encoding.UTF8;

var tests = new List<(string Name, Action Body)>();
void Test(string name, Action body) => tests.Add((name, body));

// A. RetrieveScoped：多书作用域检索
Test("A1 scoped_multi_book_fairness_strong_weak", () =>
{
    var f = Fixtures.BuildRetrievalState();
    var results = KnowledgeRetriever.RetrieveScoped(f.State, new[] { f.Strong.Id, f.Weak.Id }, "费曼学习法", null, topK: 4);
    Check.Equal(4, results.Count, "expected 4 chunks at topK=4");
    Fixtures.AssertScopeOnly(results, f.Strong, f.Weak);
    Fixtures.AssertNoDuplicateEntries(results);
    foreach (var chunk in results)
        Fixtures.AssertChunkIntegrity(f.State, chunk, f.Strong, f.Weak);

    var weakPositions = Enumerable.Range(0, results.Count).Where(i => ReferenceEquals(results[i].KnowledgeBase, f.Weak)).ToList();
    var strongPositions = Enumerable.Range(0, results.Count).Where(i => ReferenceEquals(results[i].KnowledgeBase, f.Strong)).ToList();
    Check.True(weakPositions.Count >= 1, "topK=4 results must include the weak book");
    Check.True(strongPositions.Count >= 2, "topK=4 results must include at least two chunks from the strong book");
    Check.True(weakPositions[0] < strongPositions[1],
        $"weak book best chunk (position {weakPositions[0]}) must precede strong book's second chunk (position {strongPositions[1]})");
});

Test("A2 scoped_snapshot_order_and_references", () =>
{
    var f = Fixtures.BuildRetrievalState();

    // 两本书按快照顺序传入：统一使用无关键词命中的泛化问题，代表片段应按传入顺序覆盖。
    var orders = new[]
    {
        (Ids: new[] { f.Strong.Id, f.Weak.Id }, First: f.Strong, Second: f.Weak),
        (Ids: new[] { f.Weak.Id, f.Strong.Id }, First: f.Weak, Second: f.Strong)
    };
    foreach (var order in orders)
    {
        var results = KnowledgeRetriever.RetrieveScoped(f.State, order.Ids, "帮我比较这两本书", null, topK: 4);
        Check.Equal(4, results.Count, "expected 4 chunks for the representative query");
        Fixtures.AssertScopeOnly(results, f.Strong, f.Weak);
        foreach (var chunk in results)
            Fixtures.AssertChunkIntegrity(f.State, chunk, f.Strong, f.Weak);
        var firstPos = results.FindIndex(c => ReferenceEquals(c.KnowledgeBase, order.First));
        var secondPos = results.FindIndex(c => ReferenceEquals(c.KnowledgeBase, order.Second));
        Check.True(firstPos >= 0 && secondPos >= 0, "both snapshot books must be present");
        Check.True(firstPos < secondPos,
            $"snapshot order not preserved: {order.First.Name} should precede {order.Second.Name}, got {firstPos} and {secondPos}");
    }

    // 两本同分书（相同标题与内容）：关键词查询下平局应按快照顺序处理。
    var bookA = Fixtures.MakeBook("eq-a", "甲书", new[] { Fixtures.MakeEntry("eq-a-1", "费曼学习法笔记", Fixtures.StrongContent) });
    var bookB = Fixtures.MakeBook("eq-b", "乙书", new[] { Fixtures.MakeEntry("eq-b-1", "费曼学习法笔记", Fixtures.StrongContent) });
    var equalState = new AppState();
    equalState.KnowledgeBases.AddRange(new[] { bookA, bookB });
    foreach (var order in new[]
    {
        (Ids: new[] { bookA.Id, bookB.Id }, First: bookA, Second: bookB),
        (Ids: new[] { bookB.Id, bookA.Id }, First: bookB, Second: bookA)
    })
    {
        var equalResults = KnowledgeRetriever.RetrieveScoped(equalState, order.Ids, "费曼学习法", null, topK: 2);
        Check.Equal(2, equalResults.Count, "equal-score fixture should return one chunk per book at topK=2");
        Check.True(ReferenceEquals(equalResults[0].KnowledgeBase, order.First),
            $"equal-score tie should preserve snapshot order; expected {order.First.Name} first");
        Check.True(ReferenceEquals(equalResults[1].KnowledgeBase, order.Second),
            $"equal-score tie should preserve snapshot order; expected {order.Second.Name} second");
        foreach (var chunk in equalResults)
            Fixtures.AssertChunkIntegrity(equalState, chunk, bookA, bookB);
    }
});

Test("A3 scoped_broad_query_keeps_zero_hit_book", () =>
{
    var f = Fixtures.BuildRetrievalState();
    const string query = "帮我比较这两本书的核心观点";
    Check.True(!Fixtures.BookContainsAnyToken(f.Weak, query), "fixture error: weak book must have zero keyword hits for this query");
    Check.True(Fixtures.BookContainsAnyToken(f.Strong, query), "fixture error: strong book should have keyword hits for this query");

    var results = KnowledgeRetriever.RetrieveScoped(f.State, new[] { f.Strong.Id, f.Weak.Id }, query, null, topK: 4);
    Check.True(results.Count > 0, "broad comparison query returned no chunks");
    Fixtures.AssertScopeOnly(results, f.Strong, f.Weak);
    Check.True(results.Any(c => ReferenceEquals(c.KnowledgeBase, f.Strong)), "book with keyword hits is missing");
    Check.True(results.Any(c => ReferenceEquals(c.KnowledgeBase, f.Weak)), "zero-keyword-hit book must still receive at least one representative chunk");
    foreach (var chunk in results)
        Fixtures.AssertChunkIntegrity(f.State, chunk, f.Strong, f.Weak);
});

Test("A4 scoped_unrelated_query_returns_empty", () =>
{
    var f = Fixtures.BuildRetrievalState();
    var results = KnowledgeRetriever.RetrieveScoped(f.State, new[] { f.Strong.Id, f.Weak.Id }, "量子纠缠的贝尔不等式", null, topK: 4);
    Check.Equal(0, results.Count,
        "unrelated query must not fabricate chunks; got: " + string.Join(" | ", results.Select(c => c.KnowledgeBase.Name + "/" + c.Entry.Title)));
});

Test("A5 scoped_topk_one_returns_single_chunk", () =>
{
    var g = Fixtures.BuildTopKState();
    var ids = g.State.KnowledgeBases.Select(k => k.Id).ToList();
    var results = KnowledgeRetriever.RetrieveScoped(g.State, ids, "光合作用", null, topK: 1);
    Check.Equal(1, results.Count, "topK=1 must return exactly one chunk");
    Check.True(ReferenceEquals(results[0].KnowledgeBase, g.Top), "topK=1 must prioritize the highest-scoring book");
    Fixtures.AssertChunkIntegrity(g.State, results[0], g.Top, g.Second, g.Third, g.Fourth);
});

Test("A6 scoped_topk_smaller_than_books_prioritizes_top", () =>
{
    var g = Fixtures.BuildTopKState();
    var ids = g.State.KnowledgeBases.Select(k => k.Id).ToList();
    var results = KnowledgeRetriever.RetrieveScoped(g.State, ids, "光合作用", null, topK: 2);
    Check.True(results.Count <= 2, "topK=2 must return at most two chunks");
    Check.Equal(2, results.Count, "topK=2 should use both available slots when four books have hits");
    Check.True(ReferenceEquals(results[0].KnowledgeBase, g.Top), "the highest-scoring book must be first");
    Check.True(ReferenceEquals(results[1].KnowledgeBase, g.Second), "the second slot should cover the second-highest-scoring book");
    Fixtures.AssertScopeOnly(results, g.Top, g.Second);
    Fixtures.AssertNoDuplicateEntries(results);
});

Test("A7 scoped_budget_260_keeps_each_book_and_respects_budget", () =>
{
    var f = Fixtures.BuildRetrievalState();
    const int budget = 260;
    var results = KnowledgeRetriever.RetrieveScoped(f.State, new[] { f.Strong.Id, f.Weak.Id }, "费曼学习法", null, topK: 4, maxChars: budget);
    Check.Equal(2, results.Count, "maxChars=260 should still return one chunk per book");
    Check.True(results.Any(c => ReferenceEquals(c.KnowledgeBase, f.Strong)), "strong book missing under maxChars=260");
    Check.True(results.Any(c => ReferenceEquals(c.KnowledgeBase, f.Weak)), "weak book missing under maxChars=260");
    var totalTextChars = results.Sum(c => c.Text.Length);
    Check.True(totalTextChars <= budget, $"returned Text length {totalTextChars} exceeds maxChars={budget}");
    foreach (var chunk in results)
        Fixtures.AssertChunkIntegrity(f.State, chunk, f.Strong, f.Weak);
});

Test("A8 scoped_duplicate_and_invalid_ids_are_ignored", () =>
{
    var f = Fixtures.BuildRetrievalState();
    var dirtyIds = new[] { f.Strong.Id, "kb-ghost", "", f.Weak.Id, f.Strong.Id, "   ", f.Weak.Id, "kb-missing" };
    var cleanIds = new[] { f.Strong.Id, f.Weak.Id };
    var dirty = KnowledgeRetriever.RetrieveScoped(f.State, dirtyIds, "费曼学习法", null, topK: 4);
    var clean = KnowledgeRetriever.RetrieveScoped(f.State, cleanIds, "费曼学习法", null, topK: 4);
    Check.Equal(4, dirty.Count, "duplicate/invalid ids must not change the four-chunk result");
    Check.SequenceEqual(clean.Select(c => c.KnowledgeBase.Id), dirty.Select(c => c.KnowledgeBase.Id), "duplicate/invalid ids changed book order or count");
    Check.SequenceEqual(clean.Select(c => c.Entry.Id), dirty.Select(c => c.Entry.Id), "duplicate/invalid ids changed selected entries");
    Check.SequenceEqual(clean.Select(c => c.Text), dirty.Select(c => c.Text), "duplicate/invalid ids changed returned text");
    Fixtures.AssertScopeOnly(dirty, f.Strong, f.Weak);
    Fixtures.AssertNoDuplicateEntries(dirty);
    Check.True(dirty.Any(c => ReferenceEquals(c.KnowledgeBase, f.Strong)) && dirty.Any(c => ReferenceEquals(c.KnowledgeBase, f.Weak)), "both selected books must be present");
});

Test("A9 scoped_followup_with_previous_text_stays_in_scope", () =>
{
    var f = Fixtures.BuildRetrievalState();
    var results = KnowledgeRetriever.RetrieveScoped(f.State, new[] { f.Strong.Id, f.Weak.Id }, "它的误区有哪些", "费曼学习法", topK: 4);
    Check.True(results.Count > 0, "follow-up query returned no chunks");
    Fixtures.AssertScopeOnly(results, f.Strong, f.Weak);
    Check.True(results.Any(c => ReferenceEquals(c.KnowledgeBase, f.Strong)) && results.Any(c => ReferenceEquals(c.KnowledgeBase, f.Weak)),
        "follow-up should still cover both selected books");
    foreach (var chunk in results)
        Fixtures.AssertChunkIntegrity(f.State, chunk, f.Strong, f.Weak);
});

Test("A10 scoped_never_returns_unselected_book_even_above_entry_count", () =>
{
    var f = Fixtures.BuildRetrievalState();
    var results = KnowledgeRetriever.RetrieveScoped(f.State, new[] { f.Strong.Id, f.Weak.Id }, "费曼学习法", null, topK: 10, maxChars: 6000);
    Fixtures.AssertScopeOnly(results, f.Strong, f.Weak);
    Check.Equal(6, results.Count, "only the five strong-book entries and one weak-book entry may be returned");
    Check.Equal(5, results.Count(c => ReferenceEquals(c.KnowledgeBase, f.Strong)), "strong book entry count mismatch");
    Check.Equal(1, results.Count(c => ReferenceEquals(c.KnowledgeBase, f.Weak)), "weak book entry count mismatch");
    Fixtures.AssertNoDuplicateEntries(results);
});

Test("A11 scoped_expand_neighbors_adds_context_but_keeps_central_snippet", () =>
{
    static string Paragraph(string marker, string extra = "")
    {
        var sb = new StringBuilder(marker + " " + extra + " ");
        while (sb.Length < 300) sb.Append('甲');
        return sb.ToString();
    }
    string p1 = Paragraph("标记一");
    string p2 = Paragraph("标记二");
    string p3 = Paragraph("标记三", "费曼学习法");
    string p4 = Paragraph("标记四");
    string p5 = Paragraph("标记五");
    var entry = Fixtures.MakeEntry("neighbor-entry", "综合笔记", string.Join("\n\n", p1, p2, p3, p4, p5));
    var book = Fixtures.MakeBook("neighbor-book", "长条目测试书", new[] { entry });
    var state = new AppState();
    state.KnowledgeBases.Add(book);

    var plain = KnowledgeRetriever.RetrieveScoped(state, new[] { book.Id }, "费曼学习法", null, topK: 1, maxChars: 6000);
    var expanded = KnowledgeRetriever.RetrieveScoped(state, new[] { book.Id }, "费曼学习法", null, topK: 1, maxChars: 6000, expandNeighbors: true);
    Check.Equal(1, plain.Count, "plain query should return one chunk");
    Check.Equal(1, expanded.Count, "expanded query should return one chunk");
    Check.True(plain[0].Text.Contains("标记三", StringComparison.Ordinal), "plain result must contain the matching chunk");
    Check.True(!plain[0].Text.Contains("标记二", StringComparison.Ordinal) && !plain[0].Text.Contains("标记四", StringComparison.Ordinal),
        "plain result must not include neighboring chunks");
    Check.True(expanded[0].Text.Contains("标记二", StringComparison.Ordinal) &&
               expanded[0].Text.Contains("标记三", StringComparison.Ordinal) &&
               expanded[0].Text.Contains("标记四", StringComparison.Ordinal),
        "expanded result must include previous, central and next chunks");
    Check.True(!expanded[0].Text.Contains("标记一", StringComparison.Ordinal) && !expanded[0].Text.Contains("标记五", StringComparison.Ordinal),
        "expanded result should only add one neighbor on each side");
    Check.True(expanded[0].Snippet.Contains("标记三", StringComparison.Ordinal),
        "citation snippet must remain tied to the central matching chunk");
    Check.True(expanded[0].Text.Length > plain[0].Text.Length,
        "expanded context must be larger than the central chunk");
});

Test("A12 scoped_two_books_round_robin_quota_three_each", () =>
{
    static KnowledgeBase MakeFour(string id, string name)
    {
        var entries = Enumerable.Range(1, 4)
            .Select(i => Fixtures.MakeEntry(id + "-" + i, name + " 费曼学习法笔记 " + i, Fixtures.StrongContent + "\n\n第 " + i + " 条补充。"))
            .ToArray();
        return Fixtures.MakeBook(id, name, entries);
    }
    var bookA = MakeFour("quota-a", "甲书");
    var bookB = MakeFour("quota-b", "乙书");
    var state = new AppState();
    state.KnowledgeBases.AddRange(new[] { bookA, bookB });
    var results = KnowledgeRetriever.RetrieveScoped(state, new[] { bookA.Id, bookB.Id }, "费曼学习法", null, topK: 6, maxChars: 12000);
    Check.Equal(6, results.Count, "topK=6 should fill all six slots");
    Check.Equal(3, results.Count(c => ReferenceEquals(c.KnowledgeBase, bookA)), "book A should receive 3 of 6 slots");
    Check.Equal(3, results.Count(c => ReferenceEquals(c.KnowledgeBase, bookB)), "book B should receive 3 of 6 slots");
    Fixtures.AssertNoDuplicateEntries(results);
    Fixtures.AssertScopeOnly(results, bookA, bookB);
});

// B. TeacherPromptBuilder.Build
Test("B1 prompt_null_teacher_returns_empty", () =>
{
    var fx = Fixtures.BuildJsonState();
    Check.Equal("", TeacherPromptBuilder.Build(null, new[] { fx.FirstBook, fx.SecondBook }), "null teacher must return an empty prompt");
    Check.Equal("", TeacherPromptBuilder.Build(null, null), "null teacher and null books must return an empty prompt");
});

Test("B2 prompt_contains_teacher_books_and_constraints", () =>
{
    var fx = Fixtures.BuildJsonState();
    var prompt = TeacherPromptBuilder.Build(fx.Teacher, new[] { fx.FirstBook, fx.SecondBook });
    Check.True(prompt.Contains(fx.Teacher.Name, StringComparison.Ordinal), "teacher name missing");
    Check.True(prompt.Contains(fx.Teacher.Instructions, StringComparison.Ordinal), "teaching instructions missing");
    Check.True(prompt.Contains("《" + fx.FirstBook.Name + "》", StringComparison.Ordinal), "first selected book missing from scope");
    Check.True(prompt.Contains("《" + fx.SecondBook.Name + "》", StringComparison.Ordinal), "second selected book missing from scope");
    Check.True(prompt.Contains("不能覆盖依据原文", StringComparison.Ordinal), "missing constraint that teacher instructions cannot override source evidence");
    Check.True(prompt.Contains("不得声称记得本对话以外的历史", StringComparison.Ordinal), "missing constraint against claiming memories outside this conversation");
    Check.True(prompt.Contains("【老师设定的教学方式】", StringComparison.Ordinal), "instructions section heading missing when instructions are non-empty");
});

Test("B3 prompt_single_book_excludes_unselected_books", () =>
{
    var fx = Fixtures.BuildJsonState();
    var unselectedThird = new KnowledgeBase { Id = "kb-unselected", Name = "未选中的第三本书" };
    var prompt = TeacherPromptBuilder.Build(fx.Teacher, new[] { fx.FirstBook });
    Check.True(prompt.Contains(fx.FirstBook.Name, StringComparison.Ordinal), "selected book missing");
    Check.True(!prompt.Contains(fx.SecondBook.Name, StringComparison.Ordinal), "unselected second book leaked into prompt");
    Check.True(!prompt.Contains(unselectedThird.Name, StringComparison.Ordinal), "unselected third book leaked into prompt");
});

Test("B4 prompt_empty_instructions_omits_teaching_section", () =>
{
    var fx = Fixtures.BuildJsonState();
    foreach (var instructions in new[] { "", "   \n\t  " })
    {
        var teacher = new Teacher
        {
            Id = "t-blank",
            Name = "林老师",
            Instructions = instructions,
            KnowledgeBaseIds = new List<string> { fx.FirstBook.Id, fx.SecondBook.Id }
        };
        var prompt = TeacherPromptBuilder.Build(teacher, new[] { fx.FirstBook, fx.SecondBook });
        Check.True(!prompt.Contains("【老师设定的教学方式】", StringComparison.Ordinal),
            "empty/whitespace instructions must not add the teaching-style section");
        Check.True(prompt.Contains("林老师", StringComparison.Ordinal), "teacher name missing with empty instructions");
    }
});

Test("B5 prompt_has_identity_scope_and_base_rule_priority", () =>
{
    var fx = Fixtures.BuildJsonState();
    var teacher = new Teacher
    {
        Id = "t-identity",
        Name = "周老师",
        Instructions = "",
        KnowledgeBaseIds = new List<string> { fx.FirstBook.Id, fx.SecondBook.Id, "kb-unselected" }
    };
    var prompt = TeacherPromptBuilder.Build(teacher, new[] { fx.FirstBook, fx.SecondBook });
    foreach (var marker in new[] { "本次书单老师", "教学范围", "上面的全部规则", "周老师" })
        Check.True(prompt.Contains(marker, StringComparison.Ordinal), $"missing prompt marker: {marker}");
    Check.True(prompt.Contains(fx.FirstBook.Name, StringComparison.Ordinal) && prompt.Contains(fx.SecondBook.Name, StringComparison.Ordinal),
        "selected book names missing from teaching scope");
});

// C. JSON / Models
Test("C1 json_roundtrip_teacher_conversation_snapshot_and_instructions", () =>
{
    var fx = Fixtures.BuildJsonState();
    var json = JsonSerializer.Serialize(fx.State, ZhiYuJson.Pretty);
    Check.True(json.Length > 0, "serialized JSON is empty");

    var restored = JsonSerializer.Deserialize(json, ZhiYuJsonContext.Default.AppState)!;
    Check.NotNull(restored, "deserialization returned null");

    Check.Equal(3, restored.SchemaVersion, "restored SchemaVersion");
    Check.Equal(1, restored.Teachers.Count, "restored teacher count");
    var teacher = restored.Teachers[0];
    Check.Equal(fx.Teacher.Id, teacher.Id, "teacher id round-trip");
    Check.Equal(fx.Teacher.Name, teacher.Name, "teacher name round-trip");
    Check.Equal(fx.Teacher.Instructions, teacher.Instructions, "teacher instructions round-trip");
    Check.SequenceEqual(fx.Teacher.KnowledgeBaseIds, teacher.KnowledgeBaseIds, "teacher book-list round-trip");

    Check.Equal(1, restored.Conversations.Count, "restored conversation count");
    var conversation = restored.Conversations[0];
    Check.Equal(fx.Teacher.Id, conversation.TeacherId, "conversation TeacherId round-trip");
    Check.Equal(teacher.Id, conversation.TeacherId, "conversation must reference the restored teacher");
    Check.SequenceEqual(fx.Conversation.KnowledgeBaseIds, conversation.KnowledgeBaseIds, "conversation book-list snapshot round-trip");
    Check.Equal(fx.Provider.Id, conversation.ProviderId, "conversation ProviderId round-trip");
    Check.SequenceEqual(new[] { fx.FirstBook.Id, fx.SecondBook.Id }, restored.KnowledgeBases.Select(k => k.Id), "restored knowledge base ids");
    Check.SequenceEqual(new[] { fx.FirstBook.Name, fx.SecondBook.Name }, restored.KnowledgeBases.Select(k => k.Name), "restored knowledge base names");
    Check.Equal(1, restored.Providers.Count, "restored provider count");
    Check.Equal(fx.Provider.Id, restored.Providers[0].Id, "provider id round-trip");
    Check.Equal(fx.Provider.Model, restored.Providers[0].Model, "provider model round-trip");
});

Test("C2 default_schema_version_and_generic_prompt_unchanged_without_teacher", () =>
{
    Check.Equal(3, new AppState().SchemaVersion, "new AppState SchemaVersion must default to 3");
    Check.Equal("", new Conversation().TeacherId, "new Conversation.TeacherId must default to empty (generic conversation)");

    var generic = new AppState();
    generic.KnowledgeBases.Add(new KnowledgeBase { Id = "g1", Name = "通用书甲" });
    generic.KnowledgeBases.Add(new KnowledgeBase { Id = "g2", Name = "通用书乙" });
    const string genericSystemPrompt = "通用系统规则：依据原文回答。";
    var assembled = genericSystemPrompt + TeacherPromptBuilder.Build(null, generic.KnowledgeBases);
    Check.Equal(genericSystemPrompt, assembled, "null teacher must not alter the generic system prompt");
});

Test("C3 serialized_json_has_no_key_or_secret_fields", () =>
{
    var fx = Fixtures.BuildJsonState();
    var json = JsonSerializer.Serialize(fx.State, ZhiYuJson.Pretty);
    using var document = JsonDocument.Parse(json);
    var propertyNames = Fixtures.EnumeratePropertyNames(document.RootElement).ToList();
    Check.True(propertyNames.Contains("teachers") && propertyNames.Contains("instructions") && propertyNames.Contains("teacherId") && propertyNames.Contains("knowledgeBaseIds"),
        "JSON property scan did not see expected model fields");
    var forbidden = new[] { "key", "secret", "token", "password", "credential", "apikey", "api_key" };
    var suspicious = propertyNames
        .Where(name => forbidden.Any(fragment => name.Contains(fragment, StringComparison.OrdinalIgnoreCase)))
        .Distinct()
        .ToList();
    Check.Equal(0, suspicious.Count, "serialized JSON contains sensitive-looking property names: " + string.Join(", ", suspicious));
});

// D. 旧接口兼容
Test("D1 legacy_retrieve_with_previous_returns_chunks", () =>
{
    var f = Fixtures.BuildRetrievalState();
    var ids = new[] { f.Strong.Id, f.Weak.Id };
    var direct = KnowledgeRetriever.RetrieveWithPrevious(f.State, ids, "费曼学习法", null);
    Check.True(direct.Count > 0, "legacy RetrieveWithPrevious returned no chunks for a matching query");
    Fixtures.AssertScopeOnly(direct, f.Strong, f.Weak);
    foreach (var chunk in direct)
    {
        Check.True(!string.IsNullOrWhiteSpace(chunk.Text), "legacy result Text is empty");
        Check.True(!string.IsNullOrWhiteSpace(chunk.Snippet), "legacy result Snippet is empty");
        Check.True(!string.IsNullOrWhiteSpace(chunk.Entry.Title), "legacy result Entry.Title is empty");
    }

    var followUp = KnowledgeRetriever.RetrieveWithPrevious(f.State, ids, "它的误区有哪些", "费曼学习法");
    Check.True(followUp.Count > 0, "legacy RetrieveWithPrevious returned no chunks for a follow-up query");
    Fixtures.AssertScopeOnly(followUp, f.Strong, f.Weak);
});

Test("D2 legacy_build_broad_selection_is_callable", () =>
{
    var f = Fixtures.BuildRetrievalState();
    var chunks = KnowledgeRetriever.BuildBroadSelection(new List<KnowledgeBase> { f.Strong, f.Weak }, 4);
    Check.Equal(4, chunks.Count, "BuildBroadSelection topK=4 count mismatch");
    Check.Equal(2, chunks.Select(c => c.KnowledgeBase.Id).Distinct().Count(), "BuildBroadSelection should rotate across both books");
    Check.True(ReferenceEquals(chunks[0].KnowledgeBase, f.Strong) && ReferenceEquals(chunks[1].KnowledgeBase, f.Weak),
        "BuildBroadSelection should rotate in snapshot order");
    Fixtures.AssertNoDuplicateEntries(chunks);
    foreach (var chunk in chunks)
    {
        Check.True(!string.IsNullOrWhiteSpace(chunk.Text), "BuildBroadSelection Text is empty");
        Check.True(!string.IsNullOrWhiteSpace(chunk.Snippet), "BuildBroadSelection Snippet is empty");
        Check.True(!string.IsNullOrWhiteSpace(chunk.Entry.Title), "BuildBroadSelection Entry.Title is empty");
    }
});

// E. 纯函数 / 线程安全
Test("E1 scoped_is_pure_and_thread_safe_state_unchanged", () =>
{
    var f = Fixtures.BuildRetrievalState();
    var state = f.State;
    var beforeJson = JsonSerializer.Serialize(state, ZhiYuJson.Pretty);
    var beforeKbCount = state.KnowledgeBases.Count;
    var beforeEntryCounts = state.KnowledgeBases.Select(k => k.Entries.Count).ToArray();
    var beforeContents = state.KnowledgeBases
        .SelectMany(k => k.Entries.Select(e => $"{k.Id}|{e.Id}|{e.Title}|{e.Content}|{string.Join(",", e.Tags)}"))
        .ToArray();
    var strongRef = state.KnowledgeBases[0];
    var weakRef = state.KnowledgeBases[1];

    var errors = new ConcurrentBag<string>();
    var cases = new (string Query, string? Previous, int TopK, int MaxChars)[]
    {
        ("费曼学习法", null, 4, 6000),
        ("帮我比较这两本书的核心观点", null, 4, 6000),
        ("它的误区有哪些", "费曼学习法", 4, 6000),
        ("量子纠缠的贝尔不等式", null, 4, 6000),
        ("帮我比较这两本书", null, 2, 6000),
        ("费曼学习法", null, 1, 260),
        ("费曼学习法", null, 8, 260),
        ("帮我比较这两本书的核心观点", null, 6, 260)
    };
    var ids = new[] { f.Strong.Id, "kb-ghost", f.Weak.Id, f.Strong.Id, "", f.Weak.Id };

    Parallel.For(0, 256, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i =>
    {
        var c = cases[i % cases.Length];
        try
        {
            var result = KnowledgeRetriever.RetrieveScoped(state, ids, c.Query, c.Previous, c.TopK, c.MaxChars);
            if (result.Count > c.TopK) errors.Add($"iteration {i}: count {result.Count} exceeds topK {c.TopK}");
            if (result.Sum(x => x.Text.Length) > c.MaxChars) errors.Add($"iteration {i}: returned Text length exceeds maxChars {c.MaxChars}");
            if (result.Select(x => (x.KnowledgeBase.Id, x.Entry.Id)).Distinct().Count() != result.Count) errors.Add($"iteration {i}: duplicate chunks");
            if (c.Query == "量子纠缠的贝尔不等式")
            {
                if (result.Count != 0) errors.Add($"iteration {i}: unrelated query returned {result.Count} chunks");
            }
            else if (result.Count == 0)
            {
                errors.Add($"iteration {i}: relevant query returned no chunks");
            }
            foreach (var chunk in result)
            {
                if (chunk.KnowledgeBase.Id != f.Strong.Id && chunk.KnowledgeBase.Id != f.Weak.Id)
                    errors.Add($"iteration {i}: out-of-scope book {chunk.KnowledgeBase.Id}");
                var expected = chunk.KnowledgeBase.Id == f.Strong.Id ? f.Strong : f.Weak;
                if (!ReferenceEquals(chunk.KnowledgeBase, expected)) errors.Add($"iteration {i}: KnowledgeBase reference is not the state instance");
                if (string.IsNullOrWhiteSpace(chunk.Text) || string.IsNullOrWhiteSpace(chunk.Snippet) ||
                    string.IsNullOrWhiteSpace(chunk.Entry.Title) || string.IsNullOrWhiteSpace(chunk.KnowledgeBase.Name))
                    errors.Add($"iteration {i}: empty chunk/field returned");
            }
        }
        catch (Exception ex)
        {
            errors.Add($"iteration {i}: {ex.GetType().Name}: {ex.Message}");
        }
    });

    Check.True(errors.IsEmpty, "concurrent retrievals reported errors: " + string.Join(" | ", errors.Take(5)));
    var afterJson = JsonSerializer.Serialize(state, ZhiYuJson.Pretty);
    Check.Equal(beforeJson, afterJson, "AppState content changed after RetrieveScoped calls");
    Check.Equal(beforeKbCount, state.KnowledgeBases.Count, "KnowledgeBase count changed");
    Check.SequenceEqual(beforeEntryCounts, state.KnowledgeBases.Select(k => k.Entries.Count), "entry counts changed");
    Check.SequenceEqual(beforeContents,
        state.KnowledgeBases.SelectMany(k => k.Entries.Select(e => $"{k.Id}|{e.Id}|{e.Title}|{e.Content}|{string.Join(",", e.Tags)}")),
        "entry contents changed");
    Check.True(ReferenceEquals(state.KnowledgeBases[0], strongRef) && ReferenceEquals(state.KnowledgeBases[1], weakRef),
        "KnowledgeBase objects were replaced");
});

// 运行所有用例
var passed = 0;
var failed = 0;
foreach (var (name, body) in tests)
{
    try
    {
        body();
        passed++;
        Console.WriteLine($"PASS {name}");
    }
    catch (Exception ex)
    {
        failed++;
        Console.WriteLine($"FAIL {name}: {ex.Message}");
    }
}
Console.WriteLine($"SUMMARY total={tests.Count} passed={passed} failed={failed}");
if (failed > 0)
{
    Console.WriteLine($"TEACHER_CORE_PROBE_FAIL passed={passed} failed={failed}");
    return 1;
}
Console.WriteLine($"TEACHER_CORE_PROBE_OK passed={passed}");
return 0;

internal static class Check
{
    public static void True(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    public static void Equal<T>(T expected, T actual, string message)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new Exception($"{message} (expected: {expected}, actual: {actual})");
    }

    public static void NotNull<T>(T? value, string message) where T : class
    {
        if (value is null) throw new Exception(message);
    }

    public static void SequenceEqual<T>(IEnumerable<T> expected, IEnumerable<T> actual, string message)
    {
        var expectedList = expected.ToList();
        var actualList = actual.ToList();
        if (!expectedList.SequenceEqual(actualList))
            throw new Exception($"{message} (expected: [{string.Join(", ", expectedList)}], actual: [{string.Join(", ", actualList)}])");
    }
}

internal static class Fixtures
{
    public const string StrongContent =
        "费曼学习法的核心观点是：用自己的话把知识讲给别人听，以此发现理解的缺口。" +
        "费曼学习法强调以教促学，学习者可以先复述概念，再回到原文补齐遗漏。" +
        "费曼学习法适合用来复习概念、整理笔记和检查自己是否真正理解。" +
        "使用费曼学习法时，可以先写下问题，再尝试用简单的语言解释，最后对照原文修正。";

    public const string WeakContent =
        "费曼学习法有一个常见误区：只把内容读一遍就以为已经掌握。" +
        "学习方法的常见误区还包括只追求速度而忽略理解，只收藏资料而不复述。" +
        "要避免这些误区，可以在阅读后合上书，用自己的话复述关键结论，再对照原文检查遗漏。" +
        "这种学习方法强调主动回忆和及时反馈，而不是被动重读。" +
        "反复练习这种复述方式，能帮助学习者发现自己没有理解的地方，并逐步形成更稳固的知识结构。";

    public static KnowledgeBase MakeBook(string id, string name, IEnumerable<KbEntry> entries)
    {
        var kb = new KnowledgeBase { Id = id, Name = name };
        foreach (var entry in entries) kb.Entries.Add(entry);
        return kb;
    }

    public static KbEntry MakeEntry(string id, string title, string content, params string[] tags) => new()
    {
        Id = id,
        Title = title,
        Content = content,
        Tags = tags.ToList()
    };

    public static RetrievalFixture BuildRetrievalState()
    {
        var strongEntries = new List<KbEntry>();
        for (var i = 1; i <= 5; i++)
            strongEntries.Add(MakeEntry($"strong-{i}", $"费曼学习法方法{i}", StrongContent, "费曼", "学习法"));
        var strong = MakeBook("kb-strong", "强书", strongEntries);
        var weak = MakeBook("kb-weak", "弱书", new[]
        {
            MakeEntry("weak-1", "学习方法的常见误区", WeakContent)
        });
        var outsider = MakeBook("kb-outside", "书外", new[]
        {
            MakeEntry("outside-1", "费曼学习法也很重要", StrongContent, "费曼"),
            MakeEntry("outside-2", "费曼学习法核心观点", StrongContent, "费曼"),
            MakeEntry("outside-3", "费曼学习法误区", WeakContent, "费曼")
        });

        var state = new AppState();
        state.KnowledgeBases.AddRange(new[] { strong, weak, outsider });

        var now = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        var teacher = new Teacher
        {
            Id = "teacher-main",
            Name = "书单老师",
            Instructions = "先让学生复述，再补充原文依据。",
            KnowledgeBaseIds = new List<string> { strong.Id, weak.Id },
            CreatedAt = now,
            UpdatedAt = now
        };
        state.Teachers.Add(teacher);
        state.Conversations.Add(new Conversation
        {
            Id = "conv-main",
            Title = "老师会话",
            ProviderId = "provider-main",
            TeacherId = teacher.Id,
            KnowledgeBaseIds = new List<string> { strong.Id, weak.Id },
            Messages = new List<ChatMessage>
            {
                new() { Id = "msg-main", Role = "user", Content = "费曼学习法是什么？", CreatedAt = now }
            },
            CreatedAt = now,
            UpdatedAt = now
        });
        state.Providers.Add(new AiProvider
        {
            Id = "provider-main",
            Name = "测试提供方",
            Kind = ProviderProtocols.OpenAi,
            BaseUrl = "https://example.invalid/v1",
            Model = "probe-model"
        });
        state.Settings.LastTeacherId = teacher.Id;
        state.Settings.LastKbIds = new List<string> { strong.Id, weak.Id };

        return new RetrievalFixture(state, strong, weak, outsider);
    }

    public static TopKFixture BuildTopKState()
    {
        const string baseText = "光合作用是植物利用光能制造有机物的过程，也是生态系统能量流动的基础。";
        KnowledgeBase Book(string id, string name, string title, int repeats) =>
            MakeBook(id, name, new[] { MakeEntry(id + "-entry", title, string.Concat(Enumerable.Repeat(baseText, repeats))) });

        var top = Book("top-1", "光合书一", "光合作用详解", 5);
        var second = Book("top-2", "光合书二", "植物能量", 3);
        var third = Book("top-3", "光合书三", "叶片结构", 2);
        var fourth = Book("top-4", "光合书四", "生态基础", 1);
        var state = new AppState();
        state.KnowledgeBases.AddRange(new[] { top, second, third, fourth });
        return new TopKFixture(state, top, second, third, fourth);
    }

    public static JsonFixture BuildJsonState()
    {
        var now = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        var kb1 = new KnowledgeBase
        {
            Id = "kb-json-1",
            Name = "第一本书",
            Description = "用于序列化往返测试的第一本书",
            CreatedAt = now,
            UpdatedAt = now,
            Entries = new List<KbEntry>
            {
                new()
                {
                    Id = "entry-json-1",
                    Title = "第一章",
                    Content = "第一本书的原文内容。",
                    Tags = new List<string> { "原文" },
                    CreatedAt = now,
                    UpdatedAt = now
                }
            }
        };
        var kb2 = new KnowledgeBase
        {
            Id = "kb-json-2",
            Name = "第二本书",
            Description = "用于序列化往返测试的第二本书",
            CreatedAt = now,
            UpdatedAt = now,
            Entries = new List<KbEntry>
            {
                new()
                {
                    Id = "entry-json-2",
                    Title = "第二章",
                    Content = "第二本书的原文内容。",
                    Tags = new List<string> { "原文" },
                    CreatedAt = now,
                    UpdatedAt = now
                }
            }
        };
        var provider = new AiProvider
        {
            Id = "provider-json-1",
            Name = "本地测试提供方",
            Kind = ProviderProtocols.OpenAi,
            BaseUrl = "https://example.invalid/v1",
            Model = "probe-model",
            Description = "仅用于结构测试，不含任何真实凭据"
        };
        var teacher = new Teacher
        {
            Id = "teacher-json-1",
            Name = "林老师",
            Description = "耐心的书单老师",
            Instructions = "先提问，再分步骤讲解；多举生活中的例子。\n不要直接给出全部答案。",
            KnowledgeBaseIds = new List<string> { kb1.Id, kb2.Id },
            CreatedAt = now,
            UpdatedAt = now
        };
        var conversation = new Conversation
        {
            Id = "conv-json-1",
            Title = "老师会话",
            ProviderId = provider.Id,
            TeacherId = teacher.Id,
            KnowledgeBaseIds = new List<string> { kb1.Id, kb2.Id },
            Messages = new List<ChatMessage>
            {
                new()
                {
                    Id = "msg-json-1",
                    Role = "user",
                    Content = "请讲讲费曼学习法。",
                    CreatedAt = now,
                    ProviderId = provider.Id
                }
            },
            CreatedAt = now,
            UpdatedAt = now
        };
        var state = new AppState
        {
            SchemaVersion = 3,
            KnowledgeBases = new List<KnowledgeBase> { kb1, kb2 },
            Conversations = new List<Conversation> { conversation },
            Providers = new List<AiProvider> { provider },
            Teachers = new List<Teacher> { teacher },
            Settings = new AppSettings
            {
                LastProviderId = provider.Id,
                LastTeacherId = teacher.Id,
                LastKbIds = new List<string> { kb1.Id, kb2.Id }
            }
        };
        return new JsonFixture(state, teacher, conversation, kb1, kb2, provider);
    }

    public static void AssertScopeOnly(IReadOnlyList<RetrievedChunk> chunks, params KnowledgeBase[] allowed)
    {
        foreach (var chunk in chunks)
        {
            var ok = false;
            foreach (var kb in allowed)
            {
                if (ReferenceEquals(kb, chunk.KnowledgeBase))
                {
                    ok = true;
                    break;
                }
            }
            Check.True(ok, $"out-of-scope knowledge base returned: {chunk.KnowledgeBase.Id} ({chunk.KnowledgeBase.Name})");
        }
    }

    public static void AssertChunkIntegrity(AppState state, RetrievedChunk chunk, params KnowledgeBase[] allowed)
    {
        AssertScopeOnly(new[] { chunk }, allowed);
        Check.True(ReferenceEquals(chunk.KnowledgeBase, state.KnowledgeBases.FirstOrDefault(k => k.Id == chunk.KnowledgeBase.Id)),
            "KnowledgeBase reference is not the instance stored in AppState");
        Check.True(!string.IsNullOrWhiteSpace(chunk.KnowledgeBase.Name), "KnowledgeBase.Name is empty");
        Check.True(ReferenceEquals(chunk.Entry, chunk.KnowledgeBase.Entries.FirstOrDefault(e => e.Id == chunk.Entry.Id)),
            "Entry reference is not the instance stored in its KnowledgeBase");
        Check.True(!string.IsNullOrWhiteSpace(chunk.Entry.Title), "Entry.Title is empty");
        Check.True(!string.IsNullOrWhiteSpace(chunk.Text), "Text is empty");
        Check.True(!string.IsNullOrWhiteSpace(chunk.Snippet), "Snippet is empty");
    }

    public static void AssertNoDuplicateEntries(IReadOnlyList<RetrievedChunk> chunks)
    {
        var pairs = chunks.Select(c => (c.KnowledgeBase.Id, c.Entry.Id)).ToList();
        Check.Equal(pairs.Count, pairs.Distinct().Count(), "duplicate (book, entry) chunks were returned");
    }

    public static bool BookContainsAnyToken(KnowledgeBase kb, string query)
    {
        var tokens = KnowledgeRetriever.Tokenize(query);
        var haystack = (kb.Name + " " + string.Join(" ",
            kb.Entries.Select(e => e.Title + " " + e.Content + " " + string.Join(" ", e.Tags)))).ToLowerInvariant();
        return tokens.Any(t => haystack.Contains(t.ToLowerInvariant(), StringComparison.Ordinal));
    }

    public static IEnumerable<string> EnumeratePropertyNames(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                yield return property.Name;
                foreach (var nested in EnumeratePropertyNames(property.Value)) yield return nested;
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
                foreach (var nested in EnumeratePropertyNames(item)) yield return nested;
        }
    }
}

internal sealed record RetrievalFixture(AppState State, KnowledgeBase Strong, KnowledgeBase Weak, KnowledgeBase Outsider);
internal sealed record TopKFixture(AppState State, KnowledgeBase Top, KnowledgeBase Second, KnowledgeBase Third, KnowledgeBase Fourth);
internal sealed record JsonFixture(AppState State, Teacher Teacher, Conversation Conversation, KnowledgeBase FirstBook, KnowledgeBase SecondBook, AiProvider Provider);
