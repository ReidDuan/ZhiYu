using System.Text.Json;
using ZhiYu.Models;

namespace ZhiYu.Services;

public sealed class ImportException : Exception
{
    public ImportException(string message) : base(message) { }
}

public sealed class ImportResult
{
    public int KnowledgeBaseCount { get; set; }
    public int EntryCount { get; set; }
}

public sealed class AppStore
{
    /// <summary>设置页的“添加模型”哨兵：聊天页把该值传给设置页时会自动打开添加弹窗。</summary>
    public const string AddProviderSentinel = "__new__";
    private const string StateFileName = "zhiyu-state.json";
    private const int MaxDocumentEntries = 20000;
    // 允许备份/恢复包含长书的完整知识库；与单本 20000 条上限配套。
    private const int MaxImportChars = 64_000_000;
    private static readonly HashSet<string> LegacyProviderIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "builtin-guide", "deepseek", "qwen", "zhipu", "custom"
    };
    private readonly SemaphoreSlim _gate = new(1, 1);
    private bool _initialized;

    public AppStore(SecretStore secrets, ImageStore? images = null)
    {
        Secrets = secrets;
        Images = images ?? new ImageStore();
        StatePath = Path.Combine(FileSystem.AppDataDirectory, StateFileName);
    }

    public SecretStore Secrets { get; }
    public ImageStore Images { get; }
    public string StatePath { get; }
    public AppState State { get; private set; } = new();

    /// <summary>未配置任何可用模型（或按 id 找不到模型）时的占位模型，不应被持久化。</summary>
    public static AiProvider UnconfiguredProvider => new()
    {
        Id = "",
        Name = "未配置 AI 模型",
        Icon = "🧩",
        Color = "#6B7280",
        Kind = "none",
        BaseUrl = "",
        Model = "",
        Description = "请先添加你自己的 AI 模型",
        IsBuiltIn = false
    };

    public bool IsInitialized => _initialized;
    public string? StartupNotice { get; private set; }
    public string? LastSaveError { get; private set; }
    public event Action? Changed;

    public async Task InitializeAsync()
    {
        if (_initialized) return;
        await _gate.WaitAsync();
        try
        {
            if (_initialized) return;
            var loadedProviderIds = new List<string>();
            var removedSecretIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (File.Exists(StatePath))
            {
                try
                {
                    var json = await File.ReadAllTextAsync(StatePath);
                    var loaded = JsonSerializer.Deserialize(json, ZhiYuJsonContext.Default.AppState)
                                 ?? throw new InvalidDataException("empty state");
                    var previousSchema = loaded.SchemaVersion;
                    loadedProviderIds = (loaded.Providers ?? [])
                        .Where(p => p is not null)
                        .Select(p => p.Id)
                        .Where(id => !string.IsNullOrWhiteSpace(id))
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList();
                    State = Normalize(loaded);
                    var currentProviderIds = State.Providers.Select(p => p.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
                    var removedIds = loadedProviderIds.Where(id => !currentProviderIds.Contains(id)).ToList();
                    if (previousSchema < 2 || removedIds.Count > 0)
                    {
                        foreach (var id in LegacyProviderIds) removedSecretIds.Add(id);
                        foreach (var id in removedIds) removedSecretIds.Add(id);
                    }
                }
                catch
                {
                    TryBackupCorruptState();
                    State = await CreateSeedStateAsync();
                    await WriteStateCoreAsync();
                    StartupNotice = "本地数据读取失败，已恢复为内置示例内容。";
                }
            }
            else
            {
                State = await CreateSeedStateAsync();
                await WriteStateCoreAsync();
            }
            // 仅在升级迁移时后台清除旧模型密钥，避免首次启动阻塞系统安全存储初始化。
            if (removedSecretIds.Count > 0)
            {
                var ids = removedSecretIds.ToList();
                _ = Task.Run(() =>
                {
                    foreach (var legacyId in ids) Secrets.RemovePersisted(legacyId);
                });
            }
            _initialized = true;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> SaveAsync()
    {
        await _gate.WaitAsync();
        try
        {
            await WriteStateCoreAsync();
            return true;
        }
        catch (Exception ex)
        {
            LastSaveError = ex.Message;
            return false;
        }
        finally
        {
            _gate.Release();
            Changed?.Invoke();
        }
    }

    private async Task WriteStateCoreAsync()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(StatePath)!);
        var json = JsonSerializer.Serialize(State, ZhiYuJson.Pretty);
        var temp = StatePath + ".tmp";
        await File.WriteAllTextAsync(temp, json, new System.Text.UTF8Encoding(false));
        File.Move(temp, StatePath, true);
        LastSaveError = null;
    }

    private void TryBackupCorruptState()
    {
        try
        {
            var backup = Path.Combine(FileSystem.AppDataDirectory, $"zhiyu-state.corrupt-{DateTime.Now:yyyyMMdd-HHmmss}.json");
            File.Copy(StatePath, backup, true);
        }
        catch { }
    }

    public void NotifyChanged() => Changed?.Invoke();

    private static AppState Normalize(AppState state)
    {
        state.KnowledgeBases ??= [];
        state.Conversations ??= [];
        state.Providers ??= [];
        state.Teachers ??= [];
        state.Settings ??= new AppSettings();
        var previousSchema = state.SchemaVersion;
        state.SchemaVersion = 3;

        // v1.2：不再内置任何模型。清理导读助手（builtin）/demo/旧预设与“我的学习模型”，其余用户自建模型保留。
        state.Providers = state.Providers
            .Where(p => p is not null)
            .Where(p => !LegacyProviderIds.Contains((p.Id ?? "").Trim())
                        && !p.IsBuiltIn
                        && !string.Equals((p.Kind ?? "").Trim(), "demo", StringComparison.OrdinalIgnoreCase)
                        && !(previousSchema < 2 && string.Equals((p.Name ?? "").Trim(), "我的学习模型", StringComparison.Ordinal)))
            .GroupBy(p => string.IsNullOrWhiteSpace(p.Id) ? Ids.New() : p.Id)
            .Select(g => g.First())
            .ToList();
        foreach (var p in state.Providers)
        {
            if (string.IsNullOrWhiteSpace(p.Id)) p.Id = Ids.New();
            if (string.IsNullOrWhiteSpace(p.Name)) p.Name = "未命名模型";
            if (string.IsNullOrWhiteSpace(p.Icon)) p.Icon = "🧩";
            p.Color = AppPalette.NormalizeColor(p.Color, "#3A6EA5");
            p.Kind = ProviderProtocols.Normalize(p.Kind);
            p.BaseUrl ??= "";
            p.Model ??= "";
            p.Description ??= "";
            p.Vendor = ProviderVendors.Normalize(p.Vendor);
            p.ApiPreset ??= "";
            if (p.ApiPreset.Length > 8000) p.ApiPreset = p.ApiPreset[..8000];
            p.IsBuiltIn = false;
        }

        var kbIds = state.KnowledgeBases.Select(k => k.Id).ToHashSet();
        foreach (var kb in state.KnowledgeBases)
        {
            if (string.IsNullOrWhiteSpace(kb.Id)) kb.Id = Ids.New();
            kb.Name = string.IsNullOrWhiteSpace(kb.Name) ? "未命名知识库" : kb.Name.Trim();
            kb.Description ??= "";
            if (string.IsNullOrWhiteSpace(kb.Icon)) kb.Icon = "📘";
            kb.Color = AppPalette.NormalizeColor(kb.Color);
            kb.SourceFormat = (kb.SourceFormat ?? "").Trim().ToUpperInvariant();
            kb.Entries ??= [];
            foreach (var e in kb.Entries)
            {
                if (string.IsNullOrWhiteSpace(e.Id)) e.Id = Ids.New();
                e.Title = string.IsNullOrWhiteSpace(e.Title) ? "未命名条目" : e.Title;
                e.Content ??= "";
                e.Tags ??= [];
                e.Tags = e.Tags.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim()).Distinct().Take(8).ToList();
            }
            kb.Entries = kb.Entries.Where(e => !string.IsNullOrWhiteSpace(e.Content) || !string.IsNullOrWhiteSpace(e.Title)).ToList();
        }
        // 清理重复 ID，避免引用串库。
        var seenKb = new HashSet<string>();
        foreach (var kb in state.KnowledgeBases)
        {
            while (!seenKb.Add(kb.Id)) kb.Id = Ids.New();
            var seenEntry = new HashSet<string>();
            kb.Entries.RemoveAll(e => !seenEntry.Add(e.Id));
        }
        kbIds = state.KnowledgeBases.Select(k => k.Id).ToHashSet();

        // v3：书单老师。清理空名与重复/无效 Id；旧 v1/v2 数据没有 Teachers，升级后为空，不影响旧会话。
        state.Teachers = state.Teachers
            .Where(t => t is not null && !string.IsNullOrWhiteSpace(t.Name))
            .ToList();
        var seenTeacher = new HashSet<string>();
        foreach (var t in state.Teachers)
        {
            if (string.IsNullOrWhiteSpace(t.Id)) t.Id = Ids.New();
            while (!seenTeacher.Add(t.Id)) t.Id = Ids.New();
            t.Name = CutText(t.Name, 24);
            t.Description = CutText(t.Description, 80);
            t.Instructions = CutText(t.Instructions, 2000);
            if (string.IsNullOrWhiteSpace(t.Icon)) t.Icon = "🎓";
            t.Color = AppPalette.NormalizeColor(t.Color);
            t.KnowledgeBaseIds = (t.KnowledgeBaseIds ?? []).Where(kbIds.Contains).Distinct().ToList();
            if (t.CreatedAt == default) t.CreatedAt = DateTime.UtcNow;
            if (t.UpdatedAt == default) t.UpdatedAt = t.CreatedAt;
        }
        var teacherIds = state.Teachers.Select(t => t.Id).ToHashSet();

        var providerIds = state.Providers.Select(p => p.Id).ToHashSet();
        // 主题只保留 light / eye / dark；旧版 system 或无效值一律回退为 light。
        var validThemes = new[] { "light", "eye", "dark" };
        if (!validThemes.Contains(state.Settings.Theme)) state.Settings.Theme = "light";
        if (state.Settings.FontScale is not ("standard" or "large")) state.Settings.FontScale = "standard";
        if (string.IsNullOrWhiteSpace(state.Settings.LastProviderId) || !providerIds.Contains(state.Settings.LastProviderId))
            state.Settings.LastProviderId = "";
        state.Settings.LastKbIds = (state.Settings.LastKbIds ?? []).Where(kbIds.Contains).Distinct().ToList();
        if (string.IsNullOrWhiteSpace(state.Settings.LastTeacherId) || !teacherIds.Contains(state.Settings.LastTeacherId))
            state.Settings.LastTeacherId = "";

        state.Conversations = state.Conversations.Where(c => c is not null).ToList();
        var seenConv = new HashSet<string>();
        foreach (var c in state.Conversations)
        {
            if (string.IsNullOrWhiteSpace(c.Id) || !seenConv.Add(c.Id)) c.Id = Ids.New();
            if (string.IsNullOrWhiteSpace(c.ProviderId) || !providerIds.Contains(c.ProviderId)) c.ProviderId = "";
            // 老师已不存在的会话退回普通对话；书单快照与消息原样保留，供继续使用。
            if (string.IsNullOrWhiteSpace(c.TeacherId) || !teacherIds.Contains(c.TeacherId)) c.TeacherId = "";
            c.KnowledgeBaseIds = (c.KnowledgeBaseIds ?? []).Where(kbIds.Contains).Distinct().ToList();
            c.Messages ??= [];
            c.Messages = c.Messages.Where(m => m is not null && (!string.IsNullOrWhiteSpace(m.Content) || (m.Images?.Count ?? 0) > 0)).ToList();
            foreach (var m in c.Messages)
            {
                if (string.IsNullOrWhiteSpace(m.Id)) m.Id = Ids.New();
                m.Content ??= "";
                m.Images ??= [];
                m.Images = m.Images.Where(x => x is not null).Take(3).ToList();
                m.Citations ??= [];
                m.Citations = m.Citations.Where(x => x is not null).ToList();
                m.Reasoning ??= "";
                m.WebSources ??= [];
                m.WebSources = m.WebSources
                    .Where(x => x is not null && (!string.IsNullOrWhiteSpace(x.Url) || !string.IsNullOrWhiteSpace(x.Title)))
                    .GroupBy(x => (x.Url ?? "").Trim(), StringComparer.OrdinalIgnoreCase)
                    .Select(g => g.First())
                    .Take(20)
                    .ToList();
                if (string.IsNullOrWhiteSpace(m.ModelName)) m.ModelName = "";
                if (string.IsNullOrWhiteSpace(m.ProviderId)) m.ProviderId = c.ProviderId;
            }
            if (string.IsNullOrWhiteSpace(c.Title)) c.Title = "新对话";
        }
        return state;
    }

    private async Task<AppState> CreateSeedStateAsync()
    {
        var state = new AppState
        {
            SchemaVersion = 3,
            Providers = [],
            Teachers = [],
            Settings = new AppSettings
            {
                Theme = "light",
                FontScale = "standard",
                LastProviderId = "",
                LastKbIds = [],
                LastTeacherId = ""
            }
        };
        try
        {
            using var stream = await FileSystem.OpenAppPackageFileAsync("seed.json");
            var seed = await JsonSerializer.DeserializeAsync(stream, ZhiYuJsonContext.Default.SeedFile);
            if (seed?.KnowledgeBases is { Count: > 0 })
            {
                var now = DateTime.UtcNow;
                foreach (var s in seed.KnowledgeBases)
                {
                    var kb = new KnowledgeBase
                    {
                        Name = string.IsNullOrWhiteSpace(s.Name) ? "未命名知识库" : s.Name.Trim(),
                        Description = s.Description?.Trim() ?? "",
                        Icon = string.IsNullOrWhiteSpace(s.Icon) ? "📘" : s.Icon,
                        Color = AppPalette.NormalizeColor(s.Color),
                        CreatedAt = now,
                        UpdatedAt = now
                    };
                    foreach (var e in s.Entries ?? [])
                    {
                        kb.Entries.Add(new KbEntry
                        {
                            Title = e.Title.Trim(),
                            Content = e.Content.Trim(),
                            Tags = (e.Tags ?? []).Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim()).Distinct().Take(8).ToList(),
                            CreatedAt = now,
                            UpdatedAt = now
                        });
                    }
                    state.KnowledgeBases.Add(kb);
                }
            }
        }
        catch
        {
            // 内置资料异常时保留一个可用的最小示例，保证应用能启动。
        }
        if (state.KnowledgeBases.Count == 0)
        {
            var now = DateTime.UtcNow;
            var kb = new KnowledgeBase
            {
                Name = "开始使用",
                Description = "认识知屿的第一座小岛",
                Icon = "🌱",
                Color = "#2F6F5E"
            };
            kb.Entries.Add(new KbEntry
            {
                Title = "欢迎来到知屿",
                Content = "知屿是一座属于你的知识岛屿。\n\n你可以新建知识库、添加学习条目，在对话里勾选要引用的知识库并选择 AI，让回答有据可查。\n\n点击右上角「+」开始创建你的第一座知识岛。",
                Tags = ["入门"],
                CreatedAt = now,
                UpdatedAt = now
            });
            state.KnowledgeBases.Add(kb);
        }
        if (state.Settings is null) state.Settings = new AppSettings();
        if (state.Settings.LastKbIds.Count == 0)
            state.Settings.LastKbIds = state.KnowledgeBases.Select(k => k.Id).ToList();
        return state;
    }

    // ---------- Reads ----------

    public KnowledgeBase? FindKb(string? id) => State.KnowledgeBases.FirstOrDefault(k => k.Id == id);

    public Teacher? FindTeacher(string? id) =>
        string.IsNullOrWhiteSpace(id) ? null : State.Teachers.FirstOrDefault(t => t.Id == id);

    public KbEntry? FindEntry(string? kbId, string? entryId) =>
        FindKb(kbId)?.Entries.FirstOrDefault(e => e.Id == entryId);

    public Conversation? FindConversation(string? id) => State.Conversations.FirstOrDefault(c => c.Id == id);

    public AiProvider FindProvider(string? id) =>
        FindConfiguredProvider(id) ?? UnconfiguredProvider;

    private AiProvider? FindConfiguredProvider(string? id) =>
        string.IsNullOrWhiteSpace(id) ? null : State.Providers.FirstOrDefault(p => p.Id == id);

    public string ProviderDisplayName(string? id) => FindProvider(id).Name;

    // ---------- Knowledge bases ----------

    public async Task<KnowledgeBase> CreateKnowledgeBaseAsync(string name, string description, string icon, string color)
    {
        var now = DateTime.UtcNow;
        var kb = new KnowledgeBase
        {
            Name = string.IsNullOrWhiteSpace(name) ? "未命名知识库" : name.Trim(),
            Description = description?.Trim() ?? "",
            Icon = string.IsNullOrWhiteSpace(icon) ? "📘" : icon,
            Color = AppPalette.NormalizeColor(color),
            CreatedAt = now,
            UpdatedAt = now
        };
        State.KnowledgeBases.Insert(0, kb);
        await SaveAsync();
        return kb;
    }

    public async Task<bool> UpdateKnowledgeBaseAsync(string id, string name, string description, string icon, string color)
    {
        var kb = FindKb(id);
        if (kb is null) return false;
        kb.Name = string.IsNullOrWhiteSpace(name) ? kb.Name : name.Trim();
        kb.Description = description?.Trim() ?? "";
        kb.Icon = string.IsNullOrWhiteSpace(icon) ? kb.Icon : icon;
        kb.Color = AppPalette.NormalizeColor(color, kb.Color);
        kb.UpdatedAt = DateTime.UtcNow;
        foreach (var c in State.Conversations)
        {
            foreach (var m in c.Messages)
            {
                foreach (var cite in m.Citations.Where(x => x.KnowledgeBaseId == kb.Id))
                    cite.KnowledgeBaseName = kb.Name;
            }
        }
        await SaveAsync();
        return true;
    }

    public async Task DeleteKnowledgeBaseAsync(string id)
    {
        var kb = FindKb(id);
        if (kb is null) return;
        State.KnowledgeBases.Remove(kb);
        foreach (var c in State.Conversations)
        {
            c.KnowledgeBaseIds.Remove(id);
            foreach (var m in c.Messages)
                m.Citations.RemoveAll(x => x.KnowledgeBaseId == id);
        }
        // 老师绑定的书单同步移除该书；老师可能暂时变成 0 本，由界面提示补书。
        foreach (var t in State.Teachers)
        {
            if (t.KnowledgeBaseIds.Remove(id))
                t.UpdatedAt = DateTime.UtcNow;
        }
        State.Settings.LastKbIds.Remove(id);
        await SaveAsync();
    }

    public async Task<KbEntry?> AddEntryAsync(string kbId, string title, string content, IEnumerable<string> tags)
    {
        var kb = FindKb(kbId);
        if (kb is null) return null;
        var now = DateTime.UtcNow;
        var entry = new KbEntry
        {
            Title = title.Trim(),
            Content = content.Trim(),
            Tags = CleanTags(tags),
            CreatedAt = now,
            UpdatedAt = now
        };
        kb.Entries.Insert(0, entry);
        kb.UpdatedAt = now;
        await SaveAsync();
        return entry;
    }

    public async Task<bool> UpdateEntryAsync(string kbId, string entryId, string title, string content, IEnumerable<string> tags)
    {
        var kb = FindKb(kbId);
        var entry = kb?.Entries.FirstOrDefault(e => e.Id == entryId);
        if (kb is null || entry is null) return false;
        entry.Title = title.Trim();
        entry.Content = content.Trim();
        entry.Tags = CleanTags(tags);
        entry.UpdatedAt = DateTime.UtcNow;
        kb.UpdatedAt = DateTime.UtcNow;
        await SaveAsync();
        return true;
    }

    public async Task DeleteEntryAsync(string kbId, string entryId)
    {
        var kb = FindKb(kbId);
        if (kb is null) return;
        if (kb.Entries.RemoveAll(e => e.Id == entryId) > 0)
        {
            kb.UpdatedAt = DateTime.UtcNow;
            await SaveAsync();
        }
    }

    public async Task ToggleMasteredAsync(string kbId, string entryId)
    {
        var entry = FindEntry(kbId, entryId);
        if (entry is null) return;
        entry.Mastered = !entry.Mastered;
        entry.UpdatedAt = DateTime.UtcNow;
        await SaveAsync();
    }

    private static List<string> CleanTags(IEnumerable<string>? tags) =>
        (tags ?? [])
            .Select(t => (t ?? "").Trim().TrimStart('#').Trim())
            .Where(t => t.Length > 0)
            .Select(t => t.Length > 16 ? t[..16] : t)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(8)
            .ToList();

    // ---------- 书单老师 ----------

    public async Task<Teacher> CreateTeacherAsync(string name, string description, string instructions, IEnumerable<string> kbIds)
    {
        var (cleanName, cleanDescription, cleanInstructions, books) = ValidateTeacher(name, description, instructions, kbIds);
        var now = DateTime.UtcNow;
        var teacher = new Teacher
        {
            Name = cleanName,
            Description = cleanDescription,
            Instructions = cleanInstructions,
            Icon = "🎓",
            Color = AppPalette.KbColors[State.Teachers.Count % AppPalette.KbColors.Length],
            KnowledgeBaseIds = books,
            CreatedAt = now,
            UpdatedAt = now
        };
        State.Teachers.Insert(0, teacher);
        await SaveAsync();
        return teacher;
    }

    public async Task<bool> UpdateTeacherAsync(string id, string name, string description, string instructions, IEnumerable<string> kbIds)
    {
        var teacher = FindTeacher(id);
        if (teacher is null) return false;
        var (cleanName, cleanDescription, cleanInstructions, books) = ValidateTeacher(name, description, instructions, kbIds);
        teacher.Name = cleanName;
        teacher.Description = cleanDescription;
        teacher.Instructions = cleanInstructions;
        teacher.KnowledgeBaseIds = books;
        teacher.UpdatedAt = DateTime.UtcNow;
        // 只更新老师自身；已有会话保存的是创建时的书单快照，不在此处回写，之后的新对话才使用新书单。
        await SaveAsync();
        return true;
    }

    public async Task DeleteTeacherAsync(string id)
    {
        var teacher = FindTeacher(id);
        if (teacher is null) return;
        State.Teachers.Remove(teacher);
        // 解除绑定但保留原会话的书单快照与消息，让它们作为普通对话继续可用。
        foreach (var c in State.Conversations.Where(c => c.TeacherId == id))
            c.TeacherId = "";
        if (State.Settings.LastTeacherId == id)
            State.Settings.LastTeacherId = "";
        await SaveAsync();
    }

    /// <summary>校验并整理老师字段：名称必填，书单至少 1 本有效知识库，文本按上限截断。</summary>
    private (string Name, string Description, string Instructions, List<string> Books) ValidateTeacher(
        string name, string description, string instructions, IEnumerable<string>? kbIds)
    {
        var cleanName = (name ?? "").Trim();
        if (cleanName.Length == 0) throw new InvalidOperationException("请填写老师名称。");
        var books = (kbIds ?? [])
            .Where(id => FindKb(id) is not null)
            .Distinct()
            .ToList();
        if (books.Count == 0) throw new InvalidOperationException("请至少选择一本书。");
        return (CutText(cleanName, 24), CutText(description, 80), CutText(instructions, 2000), books);
    }

    /// <summary>去除首尾空白并截断到指定字符数（老师名称 / 简介 / 指令的存储上限）。</summary>
    private static string CutText(string? value, int max)
    {
        var text = (value ?? "").Trim();
        return text.Length > max ? text[..max] : text;
    }

    // ---------- Conversations ----------

    public Task<Conversation> CreateConversationAsync(string providerId, IEnumerable<string> kbIds) =>
        CreateConversationAsync(providerId, kbIds, null);

    /// <summary>
    /// 新建对话。teacherId 指向有效老师时绑定该老师，并冻结老师当前书单；
    /// 否则创建通用对话并按传入 kbIds 过滤有效知识库。旧的两参数重载等价于通用对话。
    /// </summary>
    public async Task<Conversation> CreateConversationAsync(string providerId, IEnumerable<string>? kbIds, string? teacherId)
    {
        var provider = FindConfiguredProvider(providerId)
            ?? throw new InvalidOperationException("请先添加 AI 模型。");
        var teacher = FindTeacher(teacherId);
        var ids = teacher is not null
            ? teacher.KnowledgeBaseIds.Where(id => FindKb(id) is not null).Distinct().ToList()
            : (kbIds ?? []).Where(id => FindKb(id) is not null).Distinct().ToList();
        var now = DateTime.UtcNow;
        var conv = new Conversation
        {
            ProviderId = provider.Id,
            TeacherId = teacher?.Id ?? "",
            KnowledgeBaseIds = ids,
            CreatedAt = now,
            UpdatedAt = now
        };
        State.Conversations.Insert(0, conv);
        State.Settings.LastProviderId = provider.Id;
        State.Settings.LastKbIds = ids.ToList();
        // 记住本次选择：老师会话记住该老师，通用对话清空，下一次“发起对话”沿用。 
        State.Settings.LastTeacherId = teacher?.Id ?? "";
        await SaveAsync();
        return conv;
    }

    public Task UpdateConversationSettingsAsync(string conversationId, string providerId, IEnumerable<string> kbIds) =>
        UpdateConversationSettingsAsync(conversationId, providerId, kbIds, null);

    /// <summary>
    /// 更新对话设置。老师会话只切换模型，TeacherId 与创建时的书单快照保持不变；
    /// 通用对话可修改书单；通用对话传入有效 teacherId 时改为绑定该老师并使用老师当前书单。
    /// </summary>
    public async Task UpdateConversationSettingsAsync(
        string conversationId, string providerId, IEnumerable<string> kbIds, string? teacherId)
    {
        var provider = FindConfiguredProvider(providerId)
            ?? throw new InvalidOperationException("请先添加 AI 模型。");
        var conv = FindConversation(conversationId);
        if (conv is null) return;
        conv.ProviderId = provider.Id;
        // 老师会话：书单在创建时已冻结，切换 AI 不改书单、不换老师。
        if (FindTeacher(conv.TeacherId) is null)
        {
            var teacher = FindTeacher(teacherId);
            if (teacher is not null)
            {
                conv.TeacherId = teacher.Id;
                conv.KnowledgeBaseIds = teacher.KnowledgeBaseIds.Where(id => FindKb(id) is not null).Distinct().ToList();
                State.Settings.LastTeacherId = teacher.Id;
            }
            else
            {
                conv.TeacherId = "";
                conv.KnowledgeBaseIds = (kbIds ?? []).Where(id => FindKb(id) is not null).Distinct().ToList();
                State.Settings.LastTeacherId = "";
            }
        }
        conv.UpdatedAt = DateTime.UtcNow;
        await SaveAsync();
    }

    /// <summary>保存当前对话的 DeepSeek 深度思考 / 智能搜索开关。</summary>
    public async Task UpdateConversationCapabilitiesAsync(string conversationId, bool deepThinking, bool webSearch)
    {
        var conv = FindConversation(conversationId);
        if (conv is null) return;
        if (conv.DeepThinkingEnabled == deepThinking && conv.WebSearchEnabled == webSearch) return;
        conv.DeepThinkingEnabled = deepThinking;
        conv.WebSearchEnabled = webSearch;
        conv.UpdatedAt = DateTime.UtcNow;
        await SaveAsync();
    }

    public async Task RenameConversationAsync(string conversationId, string title)
    {
        var conv = FindConversation(conversationId);
        if (conv is null) return;
        var t = string.Join(" ", (title ?? "").Split(['\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries)).Trim();
        if (t.Length == 0) return;
        conv.Title = t.Length > 30 ? t[..30] : t;
        conv.UpdatedAt = DateTime.UtcNow;
        await SaveAsync();
    }

    public async Task DeleteConversationAsync(string conversationId)
    {
        var conv = FindConversation(conversationId);
        if (conv is null) return;
        var images = conv.Messages.SelectMany(m => m.Images ?? []).Where(i => i is not null).ToList();
        State.Conversations.Remove(conv);
        await SaveAsync();
        await Images.DeleteRangeAsync(images);
    }

    public async Task ClearConversationMessagesAsync(string conversationId)
    {
        var conv = FindConversation(conversationId);
        if (conv is null) return;
        var images = conv.Messages.SelectMany(m => m.Images ?? []).Where(i => i is not null).ToList();
        conv.Messages.Clear();
        conv.Title = "新对话";
        conv.UpdatedAt = DateTime.UtcNow;
        await SaveAsync();
        await Images.DeleteRangeAsync(images);
    }

    public async Task AddMessageAsync(string conversationId, ChatMessage message)
    {
        var conv = FindConversation(conversationId);
        if (conv is null) return;
        if (string.IsNullOrWhiteSpace(message.Id)) message.Id = Ids.New();
        conv.Messages.Add(message);
        if (message.Role == "user" && !conv.Messages.Any(m => m.Role == "user" && m.Id != message.Id) && conv.Title == "新对话")
            conv.Title = MakeConversationTitle(message.Content, message.Images?.Count ?? 0);
        conv.UpdatedAt = DateTime.UtcNow;
        await SaveAsync();
    }

    /// <summary>仅保存已有对象的最新状态（例如流式生成完成后的引用）。</summary>
    public async Task SaveConversationAsync(string conversationId)
    {
        var conv = FindConversation(conversationId);
        if (conv is null) return;
        conv.UpdatedAt = DateTime.UtcNow;
        await SaveAsync();
    }

    public static string MakeConversationTitle(string text)
        => MakeConversationTitle(text, 0);

    public static string MakeConversationTitle(string? text, int imageCount)
    {
        var t = string.Join(" ", (text ?? "").Split(['\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries)).Trim();
        if (t.Length == 0) return imageCount > 0 ? "图片提问" : "新对话";
        return t.Length > 18 ? t[..18] + "…" : t;
    }

    public async Task ClearAllConversationsAsync()
    {
        var images = State.Conversations
            .SelectMany(c => c.Messages ?? [])
            .SelectMany(m => m.Images ?? [])
            .Where(i => i is not null)
            .ToList();
        State.Conversations.Clear();
        await SaveAsync();
        await Images.DeleteRangeAsync(images);
    }

    // ---------- Providers ----------

    public async Task<(bool Saved, bool SecretSaved)> UpsertProviderAsync(AiProvider incoming, string? apiKey, bool updateKey)
    {
        var existing = State.Providers.FirstOrDefault(p => p.Id == incoming.Id);
        var name = (incoming.Name ?? "").Trim();
        if (name.Length == 0) throw new InvalidOperationException("请填写模型名称。");
        if (name.Length > 24) name = name[..24];
        var baseUrl = (incoming.BaseUrl ?? "").Trim().TrimEnd('/');
        var model = (incoming.Model ?? "").Trim();
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            throw new InvalidOperationException("Base URL 需以 http:// 或 https:// 开头。");
        if (model.Length == 0) throw new InvalidOperationException("请填写模型名称（Model ID）。");
        if (model.Length > 80) model = model[..80];

        var target = existing ?? incoming;
        target.Name = name;
        target.Icon = string.IsNullOrWhiteSpace(incoming.Icon) ? "🧩" : incoming.Icon;
        target.Color = AppPalette.NormalizeColor(incoming.Color, "#3A6EA5");
        target.BaseUrl = baseUrl;
        target.Model = model;
        target.Vendor = ProviderVendors.Normalize(incoming.Vendor);
        target.ApiPreset = (incoming.ApiPreset ?? "").Trim();
        if (target.ApiPreset.Length > 8000) target.ApiPreset = target.ApiPreset[..8000];
        target.Description = (incoming.Description ?? "").Trim();
        if (target.Description.Length > 80) target.Description = target.Description[..80];
        // 保留协议（claude / gemini / openai），未知值按 openai 处理；编辑时未带协议则沿用原协议。
        target.Kind = ProviderProtocols.Normalize(
            string.IsNullOrWhiteSpace(incoming.Kind) && existing is not null ? existing.Kind : incoming.Kind);
        target.IsBuiltIn = false;
        if (existing is null)
        {
            target.Id = string.IsNullOrWhiteSpace(incoming.Id) || incoming.Id == AddProviderSentinel ? Ids.New() : incoming.Id;
            if (State.Providers.Any(p => p.Id == target.Id)) target.Id = Ids.New();
            State.Providers.Add(target);
        }
        var secretOk = true;
        if (updateKey)
        {
            if (string.IsNullOrWhiteSpace(apiKey))
                Secrets.Remove(target.Id);
            else
                secretOk = await Secrets.SetAsync(target.Id, apiKey.Trim());
        }
        await SaveAsync();
        return (true, secretOk);
    }

    public async Task DeleteProviderAsync(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return;
        var p = State.Providers.FirstOrDefault(x => x.Id == id);
        if (p is null) return;
        State.Providers.Remove(p);
        Secrets.Remove(id);
        foreach (var c in State.Conversations.Where(c => c.ProviderId == id))
            c.ProviderId = "";
        if (State.Settings.LastProviderId == id)
            State.Settings.LastProviderId = "";
        await SaveAsync();
    }

    // ---------- Appearance & reset ----------

    public async Task UpdateAppearanceAsync(string theme, string fontScale)
    {
        State.Settings.Theme = theme is "light" or "eye" or "dark" ? theme : "light";
        State.Settings.FontScale = fontScale == "large" ? "large" : "standard";
        await SaveAsync();
    }

    public async Task ResetAllAsync()
    {
        foreach (var p in State.Providers)
            Secrets.Remove(p.Id);
        State = await CreateSeedStateAsync();
        await SaveAsync();
        await Images.ClearAsync();
    }

    // ---------- Import / export ----------

    /// <summary>把文档解析结果创建为一个新的知识库（来源：TXT / PDF / EPUB / MOBI / AZW 等）。</summary>
    public async Task<KnowledgeBase> ImportDocumentKnowledgeBaseAsync(
        string name, string description, string icon, string color, string sourceFormat, IEnumerable<ImportedEntry> entries)
    {
        var now = DateTime.UtcNow;
        var kb = new KnowledgeBase
        {
            Name = string.IsNullOrWhiteSpace(name) ? "导入的文档" : AppPalette.Truncate(name.Trim(), 40),
            Description = AppPalette.Truncate((description ?? "").Trim(), 110),
            Icon = string.IsNullOrWhiteSpace(icon) ? "📄" : icon.Trim(),
            Color = AppPalette.NormalizeColor(color),
            SourceFormat = (sourceFormat ?? "").Trim().ToUpperInvariant(),
            CreatedAt = now,
            UpdatedAt = now
        };
        foreach (var e in entries ?? [])
        {
            if (e is null) continue;
            var content = (e.Content ?? "").Trim();
            if (content.Length == 0) continue;
            if (content.Length > 20_000) content = content[..20_000];
            var title = (e.Title ?? "").Trim();
            if (title.Length == 0) title = "未命名条目";
            if (title.Length > 80) title = title[..80];
            kb.Entries.Add(new KbEntry
            {
                Title = title,
                Content = content,
                Tags = CleanTags(e.Tags),
                Mastered = e.Mastered,
                CreatedAt = now,
                UpdatedAt = now
            });
            if (kb.Entries.Count >= MaxDocumentEntries) break;
        }
        if (kb.Entries.Count == 0) throw new ImportException("文档中没有可导入的正文内容。");
        State.KnowledgeBases.Insert(0, kb);
        await SaveAsync();
        return kb;
    }

    public string ExportKnowledgeBasesJson(IEnumerable<string>? ids = null)
    {
        var wanted = ids?.ToHashSet();
        var kbs = State.KnowledgeBases
            .Where(k => wanted is null || wanted.Contains(k.Id))
            .Select(k => new KnowledgeBase
            {
                Id = k.Id,
                Name = k.Name,
                Description = k.Description,
                Icon = k.Icon,
                Color = k.Color,
                CreatedAt = k.CreatedAt,
                UpdatedAt = k.UpdatedAt,
                Entries = k.Entries.Select(e => new KbEntry
                {
                    Id = e.Id,
                    Title = e.Title,
                    Content = e.Content,
                    Tags = e.Tags.ToList(),
                    Mastered = e.Mastered,
                    CreatedAt = e.CreatedAt,
                    UpdatedAt = e.UpdatedAt
                }).ToList()
            }).ToList();
        var bundle = new ExportBundle { KnowledgeBases = kbs, ExportedAt = DateTime.UtcNow };
        return JsonSerializer.Serialize(bundle, ZhiYuJson.Pretty);
    }

    public async Task<ImportResult> ImportKnowledgeBasesAsync(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) throw new ImportException("内容为空，请粘贴 JSON 或选择文件。");
        if (json.Length > MaxImportChars) throw new ImportException("导入内容过大（上限约 64 MB），请拆分后再试。");
        List<ImportedKb> raw;
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Array)
            {
                raw = JsonSerializer.Deserialize(root.GetRawText(), ZhiYuJsonContext.Default.ListImportedKb) ?? [];
            }
            else if (root.ValueKind == JsonValueKind.Object)
            {
                JsonElement? listEl = null;
                foreach (var prop in root.EnumerateObject())
                {
                    if (prop.Name.Equals("knowledgeBases", StringComparison.OrdinalIgnoreCase) && prop.Value.ValueKind == JsonValueKind.Array)
                    {
                        listEl = prop.Value;
                        break;
                    }
                }
                if (listEl is not null)
                    raw = JsonSerializer.Deserialize(listEl.Value.GetRawText(), ZhiYuJsonContext.Default.ListImportedKb) ?? [];
                else if (root.TryGetProperty("name", out _) || root.TryGetProperty("Name", out _))
                    raw = [JsonSerializer.Deserialize(root.GetRawText(), ZhiYuJsonContext.Default.ImportedKb) ?? new ImportedKb()];
                else
                    throw new ImportException("未找到知识库数据。需要 zhiyu 导出文件、单个知识库对象或知识库数组。");
            }
            else
            {
                throw new ImportException("JSON 格式不正确。");
            }
        }
        catch (ImportException) { throw; }
        catch (JsonException)
        {
            throw new ImportException("JSON 解析失败，请检查文件是否完整、引号与逗号是否正确。");
        }
        if (raw.Count == 0) throw new ImportException("文件中没有可导入的知识库。");
        if (raw.Count > 50) throw new ImportException("一次最多导入 50 个知识库。");

        var now = DateTime.UtcNow;
        var toAdd = new List<KnowledgeBase>();
        var entryCount = 0;
        var index = 1;
        foreach (var item in raw)
        {
            if (item is null) continue;
            var name = (item.Name ?? "").Trim();
            if (name.Length == 0) name = $"导入的知识库 {index}";
            if (name.Length > 40) name = name[..40];
            var desc = (item.Description ?? "").Trim();
            if (desc.Length > 120) desc = desc[..120];
            var kb = new KnowledgeBase
            {
                Name = name,
                Description = desc,
                Icon = string.IsNullOrWhiteSpace(item.Icon) ? "📘" : item.Icon.Trim(),
                Color = AppPalette.NormalizeColor(item.Color),
                CreatedAt = now,
                UpdatedAt = now
            };
            foreach (var e in (item.Entries ?? []).Take(MaxDocumentEntries))
            {
                if (e is null) continue;
                var content = (e.Content ?? "").Trim();
                if (content.Length == 0) continue;
                if (content.Length > 20_000) content = content[..20_000];
                var title = (e.Title ?? "").Trim();
                if (title.Length == 0) title = "未命名条目";
                if (title.Length > 80) title = title[..80];
                kb.Entries.Add(new KbEntry
                {
                    Title = title,
                    Content = content,
                    Tags = CleanTags(e.Tags),
                    Mastered = e.Mastered,
                    CreatedAt = now,
                    UpdatedAt = now
                });
                entryCount++;
            }
            toAdd.Add(kb);
            index++;
        }
        if (toAdd.Count == 0) throw new ImportException("文件中没有可导入的知识库。");
        State.KnowledgeBases.InsertRange(0, toAdd);
        await SaveAsync();
        return new ImportResult { KnowledgeBaseCount = toAdd.Count, EntryCount = entryCount };
    }
}
