using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ZhiYu.Models;

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    WriteIndented = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(AppState))]
[JsonSerializable(typeof(Conversation))]
[JsonSerializable(typeof(Teacher))]
[JsonSerializable(typeof(KnowledgeBase))]
[JsonSerializable(typeof(List<KnowledgeBase>))]
[JsonSerializable(typeof(ExportBundle))]
[JsonSerializable(typeof(SeedFile))]
[JsonSerializable(typeof(ImportedKb))]
[JsonSerializable(typeof(List<ImportedKb>))]
[JsonSerializable(typeof(ImportEnvelope))]
internal partial class ZhiYuJsonContext : JsonSerializerContext
{
}

public sealed class ImportEnvelope
{
    public List<ImportedKb>? KnowledgeBases { get; set; }
}

public static class ZhiYuJson
{
    public static readonly JsonSerializerOptions Pretty = new(ZhiYuJsonContext.Default.Options)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = true
    };

    public static readonly JsonSerializerOptions Compact = new(ZhiYuJsonContext.Default.Options)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = false
    };
}
