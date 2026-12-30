using System.Globalization;
using System.Text.Json.Serialization;

namespace ZhiYu.Models;

public static class Ids
{
    public static string New() => Guid.NewGuid().ToString("N")[..12];
}

/// <summary>AI 模型协议标识与展示文案。未知协议统一归一化为 OpenAI 兼容。</summary>
public static class ProviderProtocols
{
    public const string OpenAi = "openai";
    public const string Claude = "claude";
    public const string Gemini = "gemini";

    /// <summary>把存储/输入中的协议值归一化为 openai / claude / gemini；未知值回退为 openai。</summary>
    public static string Normalize(string? kind)
    {
        var k = (kind ?? "").Trim().ToLowerInvariant();
        return k switch
        {
            Claude => Claude,
            Gemini => Gemini,
            _ => OpenAi
        };
    }

    public static string Label(string? kind) => Normalize(kind) switch
    {
        Claude => "Claude",
        Gemini => "Gemini",
        _ => "OpenAI 兼容"
    };

    public static string DefaultDescription(string? kind) => Normalize(kind) switch
    {
        Claude => "Claude 模型",
        Gemini => "Gemini 模型",
        _ => "OpenAI 兼容模型"
    };
}

/// <summary>模型服务商标记。默认自动识别；也可显式选择，避免把第三方兼容服务误当成 DeepSeek。</summary>
public static class ProviderVendors
{
    public const string Auto = "auto";
    public const string DeepSeek = "deepseek";
    public const string Generic = "generic";

    public static string Normalize(string? vendor)
    {
        var v = (vendor ?? "").Trim().ToLowerInvariant();
        return v switch
        {
            DeepSeek => DeepSeek,
            Generic => Generic,
            _ => Auto
        };
    }

    public static string Label(string? vendor) => Normalize(vendor) switch
    {
        DeepSeek => "DeepSeek",
        Generic => "通用",
        _ => "自动识别"
    };

    /// <summary>
    /// 是否按 DeepSeek 处理。显式选择优先；自动模式只根据官方域名、deepseek 模型名或配置名判断，
    /// 用户可把第三方代理显式设为「通用」来关闭 DeepSeek 专属参数。
    /// </summary>
    public static bool IsDeepSeek(AiProvider? provider)
    {
        if (provider is null) return false;
        string vendor = Normalize(provider.Vendor);
        if (vendor == Generic) return false;
        if (vendor == DeepSeek) return true;
        string url = (provider.BaseUrl ?? "").Trim();
        if (Uri.TryCreate(url, UriKind.Absolute, out Uri? uri))
        {
            string host = uri.Host.Trim().ToLowerInvariant();
            if (host == "deepseek.com" || host.EndsWith(".deepseek.com", StringComparison.Ordinal))
                return true;
        }
        string model = (provider.Model ?? "").Trim().ToLowerInvariant();
        if (model.StartsWith("deepseek", StringComparison.Ordinal)) return true;
        return (provider.Name ?? "").Contains("deepseek", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>深度思考 / 联网搜索使用 DeepSeek OpenAI 兼容 Chat Completions 的扩展字段。</summary>
    public static bool SupportsDeepSeekOptions(AiProvider? provider) =>
        provider is not null
        && ProviderProtocols.Normalize(provider.Kind) == ProviderProtocols.OpenAi
        && IsDeepSeek(provider);
}

public sealed class AppState
{
    public int SchemaVersion { get; set; } = 3;
    public List<KnowledgeBase> KnowledgeBases { get; set; } = [];
    public List<Conversation> Conversations { get; set; } = [];
    public List<AiProvider> Providers { get; set; } = [];
    public List<Teacher> Teachers { get; set; } = [];
    public AppSettings Settings { get; set; } = new();
}

public sealed class KnowledgeBase
{
    public string Id { get; set; } = Ids.New();
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Icon { get; set; } = "📘";
    public string Color { get; set; } = "#2F6F5E";
    /// <summary>从文档导入时的来源格式（TXT / PDF / EPUB / MOBI / AZW 等）；手动创建为空。</summary>
    public string SourceFormat { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public List<KbEntry> Entries { get; set; } = [];
}

public sealed class KbEntry
{
    public string Id { get; set; } = Ids.New();
    public string Title { get; set; } = "";
    public string Content { get; set; } = "";
    public List<string> Tags { get; set; } = [];
    public bool Mastered { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// 书单老师：一位拥有教学方式/人格指令的老师，可绑定多本知识库共同学习。
/// 老师只保存书单引用，原文仍长期保存在 KnowledgeBase 中，问答时由检索器挑选片段交给 API。
/// </summary>
public sealed class Teacher
{
    public string Id { get; set; } = Ids.New();
    public string Name { get; set; } = "";
    /// <summary>短简介（可选）。</summary>
    public string Description { get; set; } = "";
    /// <summary>教学方式 / 人格指令，写入老师会话的系统提示。</summary>
    public string Instructions { get; set; } = "";
    public string Icon { get; set; } = "🎓";
    public string Color { get; set; } = "#2B6F63";
    /// <summary>绑定的知识库（书籍）Id 列表；老师至少应有一本书，删除知识库后可能暂时为空。</summary>
    public List<string> KnowledgeBaseIds { get; set; } = [];
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class Conversation
{
    public string Id { get; set; } = Ids.New();
    public string Title { get; set; } = "新对话";
    public string ProviderId { get; set; } = "";
    /// <summary>所属老师 Id；为空表示通用对话。删除老师后会置空，作为普通对话继续可用。</summary>
    public string TeacherId { get; set; } = "";
    /// <summary>创建时冻结的书单快照；老师会话不随老师改书单或切换模型而变化。</summary>
    public List<string> KnowledgeBaseIds { get; set; } = [];
    /// <summary>DeepSeek 会话的深度思考开关；仅对 DeepSeek OpenAI 兼容模型生效。</summary>
    public bool DeepThinkingEnabled { get; set; }
    /// <summary>DeepSeek 会话的智能搜索开关；开启后声明 deepseek_web_search 服务端工具。</summary>
    public bool WebSearchEnabled { get; set; }
    public List<ChatMessage> Messages { get; set; } = [];
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class ChatMessage
{
    public string Id { get; set; } = Ids.New();
    public string Role { get; set; } = "user";
    public string Content { get; set; } = "";
    public List<ChatImage> Images { get; set; } = [];
    public List<Citation> Citations { get; set; } = [];
    /// <summary>DeepSeek 返回的思考内容；仅用于折叠展示与后续请求回传，不混入回答正文。</summary>
    public string Reasoning { get; set; } = "";
    /// <summary>DeepSeek 服务端联网搜索返回的来源；与本地书籍引用分开展示。</summary>
    public List<WebSource> WebSources { get; set; } = [];
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string ModelName { get; set; } = "";
    public string ProviderId { get; set; } = "";
    public bool IsError { get; set; }
}

public sealed class WebSource
{
    public string Title { get; set; } = "";
    public string Url { get; set; } = "";
    public string Snippet { get; set; } = "";
    public string SiteName { get; set; } = "";
}

public sealed class ChatImage
{
    public string Id { get; set; } = Ids.New();
    public string FileName { get; set; } = "";
    public string MimeType { get; set; } = "image/jpeg";
    public int Width { get; set; }
    public int Height { get; set; }
    public long SizeBytes { get; set; }
    /// <summary>仅内存缓存，用于在 WebView 中显示；不写入状态文件。</summary>
    [JsonIgnore]
    public string? DataUrl { get; set; }
}

public sealed class Citation
{
    public string KnowledgeBaseId { get; set; } = "";
    public string KnowledgeBaseName { get; set; } = "";
    public string EntryId { get; set; } = "";
    public string EntryTitle { get; set; } = "";
    public string Snippet { get; set; } = "";
}

public sealed class AiProvider
{
    public string Id { get; set; } = Ids.New();
    public string Name { get; set; } = "";
    public string Icon { get; set; } = "🧩";
    public string Color { get; set; } = "#3A6EA5";
    /// <summary>协议标识，只存 openai / claude / gemini（见 <see cref="ProviderProtocols"/>）。</summary>
    public string Kind { get; set; } = ProviderProtocols.OpenAi;
    public string BaseUrl { get; set; } = "";
    public string Model { get; set; } = "";
    public string Description { get; set; } = "";
    /// <summary>auto / deepseek / generic；影响是否显示并发送 DeepSeek 的深度思考与联网工具。</summary>
    public string Vendor { get; set; } = ProviderVendors.Auto;
    /// <summary>
    /// 可选预设。JSON 对象会合并进每次请求体（服务商专属参数）；
    /// 普通文本会作为额外系统指令注入对话前；最多 8000 字符。
    /// </summary>
    public string ApiPreset { get; set; } = "";
    /// <summary>仅用于兼容旧数据；v1.2 起不再有内置模型，始终为 false。</summary>
    public bool IsBuiltIn { get; set; }
}

public sealed class AppSettings
{
    /// <summary>外观主题：light（浅色）/ eye（护眼）/ dark（深色）；旧版 system 在加载时迁移为 light。</summary>
    public string Theme { get; set; } = "light";
    public string FontScale { get; set; } = "standard";
    public string LastProviderId { get; set; } = "";
    public List<string> LastKbIds { get; set; } = [];
    /// <summary>上次选择的老师 Id；为空表示通用对话，指向已不存在的老师时会在规范化时清空。</summary>
    public string LastTeacherId { get; set; } = "";
}

public sealed class ExportBundle
{
    public string Format { get; set; } = "zhiyu-knowledge-bundle";
    public int Version { get; set; } = 1;
    public DateTime ExportedAt { get; set; } = DateTime.UtcNow;
    public string App { get; set; } = "知屿 ZhiYu";
    public List<KnowledgeBase> KnowledgeBases { get; set; } = [];
}

public sealed class SeedFile
{
    public List<SeedKnowledgeBase> KnowledgeBases { get; set; } = [];
}

public sealed class SeedKnowledgeBase
{
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Icon { get; set; } = "📘";
    public string Color { get; set; } = "#2F6F5E";
    public List<SeedEntry> Entries { get; set; } = [];
}

public sealed class SeedEntry
{
    public string Title { get; set; } = "";
    public string Content { get; set; } = "";
    public List<string> Tags { get; set; } = [];
}

/// <summary>用于导入的宽松 DTO，未提供的字段使用默认值。</summary>
public sealed class ImportedKb
{
    public string? Name { get; set; }
    public string? Description { get; set; }
    public string? Icon { get; set; }
    public string? Color { get; set; }
    public List<ImportedEntry>? Entries { get; set; }
}

public sealed class ImportedEntry
{
    public string? Title { get; set; }
    public string? Content { get; set; }
    public List<string>? Tags { get; set; }
    public bool Mastered { get; set; }
}

public static class AppPalette
{
    public static readonly string[] KbColors = ["#2B6F63", "#2E6685", "#96502A", "#7A6016", "#8A3F43", "#4E5A52"];
    public static readonly string[] KbIcons = ["📘", "🧠", "🌱", "🧭", "🧩", "📐", "🌊", "🔭", "🎨", "🗺️", "💡", "📚"];
    public static readonly string[] ProviderColors = ["#2B6F63", "#2E6685", "#7A5AA6", "#96502A", "#7A6016", "#4E5A52"];
    public static readonly string[] ProviderIcons = ["🌿", "🐋", "☁️", "✨", "🧩", "🦉", "🚀", "🧭"];

    public static string NormalizeColor(string? color, string fallback = "#2B6F63")
    {
        if (string.IsNullOrWhiteSpace(color)) return fallback;
        var c = color.Trim();
        if (c.Length == 7 && c[0] == '#' && c.Skip(1).All(Uri.IsHexDigit))
        {
            var upper = c.ToUpperInvariant();
            return upper switch
            {
                "#2F6F5E" => "#2B6F63",
                "#3A6EA5" => "#2E6685",
                "#A45A3A" => "#96502A",
                "#B0893E" => "#7A6016",
                "#7A5AA6" => "#8A3F43",
                "#5B7C99" => "#4E5A52",
                _ => upper
            };
        }
        return fallback;
    }

    public static string SoftColor(string hex, double alpha = 0.14)
    {
        hex = NormalizeColor(hex);
        var r = Convert.ToInt32(hex.Substring(1, 2), 16);
        var g = Convert.ToInt32(hex.Substring(3, 2), 16);
        var b = Convert.ToInt32(hex.Substring(5, 2), 16);
        return $"rgba({r},{g},{b},{alpha.ToString("0.##", CultureInfo.InvariantCulture)})";
    }

    public static string Truncate(string? text, int max)
    {
        text ??= "";
        text = text.Trim();
        if (text.Length <= max) return text;
        return text[..Math.Max(0, max - 1)].TrimEnd() + "…";
    }
}
