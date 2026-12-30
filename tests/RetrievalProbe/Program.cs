using System.Text.Json;
using ZhiYu.Models;
using ZhiYu.Services;

var seedPath = Path.Combine(AppContext.BaseDirectory, "seed.json");
var seed = JsonSerializer.Deserialize(File.ReadAllText(seedPath), ZhiYuJsonContext.Default.SeedFile)!;
var state = new AppState();
var now = DateTime.UtcNow;
foreach (var s in seed.KnowledgeBases)
{
    var kb = new KnowledgeBase { Name = s.Name, Description = s.Description, Icon = s.Icon, Color = s.Color, CreatedAt = now, UpdatedAt = now };
    foreach (var e in s.Entries)
        kb.Entries.Add(new KbEntry { Title = e.Title, Content = e.Content, Tags = e.Tags, CreatedAt = now, UpdatedAt = now });
    state.KnowledgeBases.Add(kb);
}
var kbIds = state.KnowledgeBases.Take(2).Select(k => k.Id).ToList();

var queries = args.Length > 0 ? args : ["费曼学习法的核心步骤是什么？", "它常见的误区有哪些？", "量子纠缠是什么？", "帮我梳理所选知识库的核心脉络", "量子纠缠", "什么是量子纠缠"];
string? prev = null;
foreach (var q in queries)
{
    Console.WriteLine("=== " + q + " ===");
    Console.WriteLine("tokens: " + string.Join(", ", KnowledgeRetriever.Tokenize(q)));
    var hits = KnowledgeRetriever.RetrieveWithPrevious(state, kbIds, q, prev);
    foreach (var h in hits)
        Console.WriteLine($"  {h.Score:0.0}  {h.KnowledgeBase.Name} / {h.Entry.Title}");
    prev = q;
}
