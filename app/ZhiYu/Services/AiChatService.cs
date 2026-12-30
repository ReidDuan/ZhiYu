using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ZhiYu.Models;

namespace ZhiYu.Services;

public sealed class AiException : Exception
{
    public AiException(string message) : base(message) { }
}

public sealed class AiMessage
{
    public string Role { get; set; } = "user";
    public string Content { get; set; } = "";
    /// <summary>可选的多模态图片（data:image/...;base64,...），为空时按纯文本消息发送。</summary>
    public List<string> ImageDataUrls { get; set; } = [];
    /// <summary>
    /// DeepSeek 多轮历史中的 assistant 思考内容。仅 DeepSeek + OpenAI 兼容协议由 ChatEngine 填入，
    /// 会作为消息的 reasoning_content 回传，绝不混入 content；其他服务商保持为空。
    /// </summary>
    public string ReasoningContent { get; set; } = "";
}

/// <summary>对话页的 DeepSeek 能力开关；仅对 DeepSeek + OpenAI 兼容协议生效。</summary>
public sealed class ProviderRequestOptions
{
    public bool DeepThinking { get; set; }
    public bool WebSearch { get; set; }
}

/// <summary>一次对话请求的完整结果；思考内容与正文分开，联网来源按 URL 去重。</summary>
public sealed class AiStreamResult
{
    public string Content { get; set; } = "";
    public string Reasoning { get; set; } = "";
    public List<WebSource> WebSources { get; set; } = [];
    public bool SearchUsed { get; set; }
}

public sealed class AiTestResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public long LatencyMs { get; set; }
}

/// <summary>
/// 知屿 AI 模型客户端：支持 OpenAI 兼容 Chat Completions、Claude Messages、Gemini generateContent 三种协议。
/// 不记录请求头、请求正文与密钥；错误信息中的密钥会被脱敏。
/// </summary>
public sealed class AiChatService
{
    private const int DefaultTimeoutSeconds = 100;
    private const int DeepSeekTimeoutSeconds = 240;
    private const int TestTimeoutSeconds = 30;
    private const int ModelsTimeoutSeconds = 30;
    private const int MaxModels = 200;
    private const int ClaudeMaxTokens = 4096;
    private const int ClaudeTestMaxTokens = 64;
    private const int GeminiTestMaxTokens = 64;
    private const string ClaudeApiVersion = "2023-06-01";
    private const string DefaultClaudeBaseUrl = "https://api.anthropic.com";
    private const string DefaultGeminiBaseUrl = "https://generativelanguage.googleapis.com/v1beta";
    private const string DeepSeekWebSearchToolType = "deepseek_web_search";
    /// <summary>API 预设允许的最大字符数，与 AppStore 的保存上限保持一致。</summary>
    public const int MaxPresetLength = 8000;

    private readonly HttpClient _http;

    public AiChatService()
    {
        var handler = new HttpClientHandler
        {
            AutomaticDecompression = System.Net.DecompressionMethods.GZip | System.Net.DecompressionMethods.Deflate
        };
        _http = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("ZhiYu/1.0 (Android; MAUI)");
    }

    // ---------- OpenAI 兼容端点（保留既有公共 API 与行为） ----------

    public static string BuildEndpoint(string baseUrl)
    {
        var u = (baseUrl ?? "").Trim().TrimEnd('/');
        if (u.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase)) return u;
        if (!Uri.TryCreate(u, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            throw new AiException("Base URL 格式不正确，需以 http:// 或 https:// 开头。");
        var path = uri.AbsolutePath.TrimEnd('/');
        if (path.EndsWith("/v1", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith("/v4", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith("/v3", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith("/v2", StringComparison.OrdinalIgnoreCase))
            return u + "/chat/completions";
        return u + "/v1/chat/completions";
    }

    // ---------- 流式对话 ----------

    /// <summary>旧调用入口：仅返回最终正文。需要思考内容/联网来源时请使用返回 <see cref="AiStreamResult"/> 的重载。</summary>
    public async Task<string> StreamChatAsync(
        AiProvider provider,
        string apiKey,
        IReadOnlyList<AiMessage> messages,
        Func<string, Task> onDelta,
        CancellationToken ct)
    {
        var result = await StreamChatAsync(provider, apiKey, messages, onDelta, null, null, ct);
        return result.Content;
    }

    /// <summary>
    /// 返回完整结果的流式入口。<paramref name="options"/> 仅在 DeepSeek + OpenAI 兼容协议下生效，
    /// 其他服务商以及 Claude/Gemini 会忽略它（绝不发送 DeepSeek 扩展字段）。
    /// </summary>
    public Task<AiStreamResult> StreamChatAsync(
        AiProvider provider,
        string apiKey,
        IReadOnlyList<AiMessage> messages,
        Func<string, Task> onDelta,
        ProviderRequestOptions? options,
        Func<string, Task>? onReasoning,
        CancellationToken ct)
    {
        if (provider is null) throw new AiException("尚未配置可用的 AI 模型。请先在「我的 → AI 模型」添加一个模型，再开始对话。");
        var kind = (provider.Kind ?? "").Trim().ToLowerInvariant();
        return kind switch
        {
            "none" => throw new AiException("尚未配置可用的 AI 模型。请先在「我的 → AI 模型」添加一个模型，再开始对话。"),
            ProviderProtocols.Claude => StreamClaudeAsync(provider, apiKey, messages, onDelta, ct),
            ProviderProtocols.Gemini => StreamGeminiAsync(provider, apiKey, messages, onDelta, ct),
            _ => StreamOpenAiAsync(provider, apiKey, messages, onDelta, options, onReasoning, ct)
        };
    }

    private async Task<AiStreamResult> StreamOpenAiAsync(
        AiProvider provider,
        string apiKey,
        IReadOnlyList<AiMessage> messages,
        Func<string, Task> onDelta,
        ProviderRequestOptions? options,
        Func<string, Task>? onReasoning,
        CancellationToken ct)
    {
        // 只有 DeepSeek + OpenAI 兼容协议才允许发送 thinking/tools；其他服务商完全忽略这些开关。
        var effectiveOptions = ProviderVendors.SupportsDeepSeekOptions(provider) ? options : null;
        var extended = effectiveOptions is not null && (effectiveOptions.DeepThinking || effectiveOptions.WebSearch);
        var timeoutSeconds = extended ? DeepSeekTimeoutSeconds : DefaultTimeoutSeconds;
        var endpoint = BuildEndpoint(provider.BaseUrl);
        var payload = BuildOpenAiPayload(provider, messages, stream: true, options: effectiveOptions);
        var hadImages = HasImages(messages);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
        linked.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json")
            };
            request.Headers.Authorization = CreateBearer(apiKey);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));

            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linked.Token);
            if (!response.IsSuccessStatusCode)
            {
                var body = await SafeReadBodyAsync(response, linked.Token);
                throw new AiException(MapHttpError((int)response.StatusCode, ExtractErrorMessage(Redact(body, apiKey)), hadImages));
            }

            await using var stream = await response.Content.ReadAsStreamAsync(linked.Token);
            return await ReadOpenAiStreamAsync(stream, apiKey, onDelta, onReasoning, linked.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new AiException(extended
                ? $"请求超时（{timeoutSeconds} 秒）。深度思考/联网搜索可能需要更久，请稍后重试，或换一个响应更快的模型。"
                : $"请求超时（{timeoutSeconds} 秒）。请检查网络后重试，或换一个响应更快的模型。");
        }
        catch (HttpRequestException)
        {
            throw new AiException("无法连接 AI 服务。请检查网络、Base URL 是否可访问，以及模型服务是否支持手机网络。");
        }
        catch (IOException)
        {
            throw new AiException("与 AI 服务的连接中断。请检查网络后重试。");
        }
    }

    private async Task<AiStreamResult> StreamClaudeAsync(
        AiProvider provider,
        string apiKey,
        IReadOnlyList<AiMessage> messages,
        Func<string, Task> onDelta,
        CancellationToken ct)
    {
        var endpoint = BuildClaudeMessagesEndpoint(provider.BaseUrl);
        var payload = BuildClaudePayload(provider.Model, messages, stream: true, maxTokens: ClaudeMaxTokens, preset: provider.ApiPreset);
        var hadImages = HasImages(messages);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
        linked.CancelAfter(TimeSpan.FromSeconds(DefaultTimeoutSeconds));
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json")
            };
            ApplyClaudeHeaders(request, apiKey, stream: true);

            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linked.Token);
            if (!response.IsSuccessStatusCode)
            {
                var body = await SafeReadBodyAsync(response, linked.Token);
                throw new AiException(MapHttpError((int)response.StatusCode, ExtractErrorMessage(Redact(body, apiKey)), hadImages));
            }

            await using var stream = await response.Content.ReadAsStreamAsync(linked.Token);
            var content = await ReadStreamContentAsync(
                stream,
                data => ParseClaudeSseData(data, apiKey),
                body => ExtractClaudeNonStreamContent(body, apiKey),
                onDelta,
                linked.Token);
            return new AiStreamResult { Content = content };
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new AiException("请求超时（100 秒）。请检查网络后重试，或换一个响应更快的模型。");
        }
        catch (HttpRequestException)
        {
            throw new AiException("无法连接 AI 服务。请检查网络、Base URL 是否可访问，以及模型服务是否支持手机网络。");
        }
        catch (IOException)
        {
            throw new AiException("与 AI 服务的连接中断。请检查网络后重试。");
        }
    }

    private async Task<AiStreamResult> StreamGeminiAsync(
        AiProvider provider,
        string apiKey,
        IReadOnlyList<AiMessage> messages,
        Func<string, Task> onDelta,
        CancellationToken ct)
    {
        var endpoint = BuildGeminiChatEndpoint(provider.BaseUrl, provider.Model, stream: true, apiKey);
        var payload = BuildGeminiPayload(messages, maxOutputTokens: null, preset: provider.ApiPreset);
        var hadImages = HasImages(messages);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
        linked.CancelAfter(TimeSpan.FromSeconds(DefaultTimeoutSeconds));
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json")
            };
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));

            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linked.Token);
            if (!response.IsSuccessStatusCode)
            {
                var body = await SafeReadBodyAsync(response, linked.Token);
                throw new AiException(MapHttpError((int)response.StatusCode, ExtractErrorMessage(Redact(body, apiKey)), hadImages));
            }

            await using var stream = await response.Content.ReadAsStreamAsync(linked.Token);
            var content = await ReadStreamContentAsync(
                stream,
                data => ParseGeminiSseData(data, apiKey),
                body => ExtractGeminiNonStreamContent(body, apiKey),
                onDelta,
                linked.Token);
            return new AiStreamResult { Content = content };
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new AiException("请求超时（100 秒）。请检查网络后重试，或换一个响应更快的模型。");
        }
        catch (HttpRequestException)
        {
            throw new AiException("无法连接 AI 服务。请检查网络、Base URL 是否可访问，以及模型服务是否支持手机网络。");
        }
        catch (IOException)
        {
            throw new AiException("与 AI 服务的连接中断。请检查网络后重试。");
        }
    }

    /// <summary>
    /// 读取流式响应：优先按 SSE 逐条解析 data 行；若服务忽略了 stream 参数直接返回普通 JSON，则在结束时整体解析并补发一次。
    /// </summary>
    private static async Task<string> ReadStreamContentAsync(
        Stream stream,
        Func<string, string?> parseSseData,
        Func<string, string> parseFullBody,
        Func<string, Task> onDelta,
        CancellationToken ct)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var content = new StringBuilder();
        var fallback = new StringBuilder();
        var sawSse = false;
        try
        {
            while (true)
            {
                var line = await reader.ReadLineAsync(ct);
                if (line is null) break;
                if (line.Length == 0) continue;
                if (line.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                {
                    sawSse = true;
                    var data = line[5..].Trim();
                    if (data.Length == 0) continue;
                    if (data == "[DONE]") break;
                    var delta = parseSseData(data);
                    if (!string.IsNullOrEmpty(delta))
                    {
                        content.Append(delta);
                        await onDelta(delta);
                    }
                }
                else if (line.StartsWith("event:", StringComparison.OrdinalIgnoreCase) || line.StartsWith(':'))
                {
                    continue;
                }
                else if (!sawSse)
                {
                    fallback.AppendLine(line);
                }
                else
                {
                    // 少数网关会在 SSE 中夹杂非 data 行，尝试按 JSON 解析。
                    var trimmed = line.Trim();
                    if (trimmed.StartsWith('{'))
                    {
                        var delta = parseSseData(trimmed);
                        if (!string.IsNullOrEmpty(delta))
                        {
                            content.Append(delta);
                            await onDelta(delta);
                        }
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }

        if (!sawSse && fallback.Length > 0)
        {
            // 兼容未按 stream=true 返回 SSE、而是直接返回普通 JSON 的兼容服务。
            var text = parseFullBody(fallback.ToString());
            if (!string.IsNullOrEmpty(text))
            {
                content.Append(text);
                await onDelta(text);
            }
        }
        if (content.Length == 0)
            throw new AiException("模型没有返回任何内容。请重试，或在对话设置中换一个模型。");
        return content.ToString();
    }

    /// <summary>
    /// OpenAI 兼容协议的流式读取：正文与思考内容分别累积并各自回调；
    /// 同时收集 DeepSeek 服务端工具事件里的网页来源。只有正文和思考内容都为空时才视为无内容。
    /// </summary>
    private static async Task<AiStreamResult> ReadOpenAiStreamAsync(
        Stream stream,
        string? secret,
        Func<string, Task> onDelta,
        Func<string, Task>? onReasoning,
        CancellationToken ct)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var content = new StringBuilder();
        var reasoning = new StringBuilder();
        var collector = new WebSearchCollector();
        var fallback = new StringBuilder();
        var sawSse = false;

        async Task ApplyDeltaAsync(OpenAiStreamDelta? delta)
        {
            if (delta is null) return;
            if (!string.IsNullOrEmpty(delta.Reasoning))
            {
                reasoning.Append(delta.Reasoning);
                if (onReasoning is not null) await onReasoning(delta.Reasoning);
            }
            if (!string.IsNullOrEmpty(delta.Content))
            {
                content.Append(delta.Content);
                if (onDelta is not null) await onDelta(delta.Content);
            }
        }

        async Task ApplyResultAsync(AiStreamResult result)
        {
            if (!string.IsNullOrEmpty(result.Reasoning))
            {
                reasoning.Append(result.Reasoning);
                if (onReasoning is not null) await onReasoning(result.Reasoning);
            }
            if (!string.IsNullOrEmpty(result.Content))
            {
                content.Append(result.Content);
                if (onDelta is not null) await onDelta(result.Content);
            }
            foreach (var source in result.WebSources)
                collector.AddSource(source.Url, source.Title, source.Snippet, source.SiteName);
            if (result.SearchUsed) collector.SearchUsed = true;
        }

        while (true)
        {
            var line = await reader.ReadLineAsync(ct);
            if (line is null) break;
            if (line.Length == 0) continue;
            if (line.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            {
                sawSse = true;
                var data = line[5..].Trim();
                if (data.Length == 0) continue;
                if (data == "[DONE]") break;
                await ApplyDeltaAsync(ParseOpenAiSseData(data, secret, collector));
            }
            else if (line.StartsWith("event:", StringComparison.OrdinalIgnoreCase) || line.StartsWith(':'))
            {
                continue;
            }
            else if (!sawSse)
            {
                fallback.AppendLine(line);
            }
            else
            {
                // 少数网关会在 SSE 中夹杂非 data 行，尝试按 JSON 解析。
                var trimmed = line.Trim();
                if (trimmed.StartsWith('{'))
                    await ApplyDeltaAsync(ParseOpenAiSseData(trimmed, secret, collector));
            }
        }

        if (!sawSse && fallback.Length > 0)
        {
            // 兼容忽略 stream=true、直接返回普通 JSON 的服务。
            await ApplyResultAsync(ExtractOpenAiNonStreamResult(fallback.ToString(), secret));
        }

        // DeepSeek 在深度思考/搜索时可能只返回 reasoning_content，不能按“正文为空”判失败。
        if (content.Length == 0 && reasoning.Length == 0)
            throw new AiException("模型没有返回任何内容。请重试，或在对话设置中换一个模型。");

        return new AiStreamResult
        {
            Content = content.ToString(),
            Reasoning = reasoning.ToString(),
            WebSources = collector.Snapshot(),
            SearchUsed = collector.SearchUsed || collector.Sources.Count > 0
        };
    }

    // ---------- 连接测试 ----------

    public Task<AiTestResult> TestConnectionAsync(AiProvider provider, string apiKey, CancellationToken ct = default)
    {
        if (provider is null) return Task.FromResult(FailedTest("请选择一个 AI 模型。"));
        if (string.IsNullOrWhiteSpace(apiKey)) return Task.FromResult(FailedTest("请先填写 API Key。"));
        var kind = (provider.Kind ?? "").Trim().ToLowerInvariant();
        return kind switch
        {
            "none" => Task.FromResult(FailedTest("尚未配置可用的 AI 模型。请先添加一个模型再测试。")),
            ProviderProtocols.Claude => TestClaudeAsync(provider, apiKey, ct),
            ProviderProtocols.Gemini => TestGeminiAsync(provider, apiKey, ct),
            _ => TestOpenAiAsync(provider, apiKey, ct)
        };
    }

    private static AiTestResult FailedTest(string message) =>
        new() { Success = false, Message = message, LatencyMs = 0 };

    private static List<AiMessage> CreateTestMessages() =>
    [
        new() { Role = "system", Content = "你是一个连接测试助手，只回复：连接成功" },
        new() { Role = "user", Content = "请只回复：连接成功" }
    ];

    private Task<AiTestResult> TestOpenAiAsync(AiProvider provider, string apiKey, CancellationToken ct)
    {
        var messages = CreateTestMessages();
        return TestCoreAsync(apiKey, async token =>
        {
            var endpoint = BuildEndpoint(provider.BaseUrl);
            // 测试请求不自动开启深度思考/联网搜索，只合并用户预设里自己写的参数。
            var payload = BuildOpenAiPayload(provider, messages, stream: false, options: null);
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json")
            };
            request.Headers.Authorization = CreateBearer(apiKey);
            using var response = await _http.SendAsync(request, token);
            var body = await response.Content.ReadAsStringAsync(token);
            if (!response.IsSuccessStatusCode)
                throw new AiException(MapHttpError((int)response.StatusCode, ExtractErrorMessage(Redact(body, apiKey))));
            return ExtractNonStreamContent(body, apiKey);
        }, ct);
    }

    private Task<AiTestResult> TestClaudeAsync(AiProvider provider, string apiKey, CancellationToken ct)
    {
        var messages = CreateTestMessages();
        return TestCoreAsync(apiKey, async token =>
        {
            var endpoint = BuildClaudeMessagesEndpoint(provider.BaseUrl);
            var payload = BuildClaudePayload(provider.Model, messages, stream: false, maxTokens: ClaudeTestMaxTokens, preset: provider.ApiPreset);
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json")
            };
            ApplyClaudeHeaders(request, apiKey, stream: false);
            using var response = await _http.SendAsync(request, token);
            var body = await response.Content.ReadAsStringAsync(token);
            if (!response.IsSuccessStatusCode)
                throw new AiException(MapHttpError((int)response.StatusCode, ExtractErrorMessage(Redact(body, apiKey))));
            return ExtractClaudeNonStreamContent(body, apiKey);
        }, ct);
    }

    private Task<AiTestResult> TestGeminiAsync(AiProvider provider, string apiKey, CancellationToken ct)
    {
        var messages = CreateTestMessages();
        return TestCoreAsync(apiKey, async token =>
        {
            var endpoint = BuildGeminiChatEndpoint(provider.BaseUrl, provider.Model, stream: false, apiKey);
            var payload = BuildGeminiPayload(messages, GeminiTestMaxTokens, preset: provider.ApiPreset);
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json")
            };
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            using var response = await _http.SendAsync(request, token);
            var body = await response.Content.ReadAsStringAsync(token);
            if (!response.IsSuccessStatusCode)
                throw new AiException(MapHttpError((int)response.StatusCode, ExtractErrorMessage(Redact(body, apiKey))));
            return ExtractGeminiNonStreamContent(body, apiKey);
        }, ct);
    }

    private async Task<AiTestResult> TestCoreAsync(
        string apiKey,
        Func<CancellationToken, Task<string>> sendAsync,
        CancellationToken ct)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
        linked.CancelAfter(TimeSpan.FromSeconds(TestTimeoutSeconds));
        try
        {
            var reply = await sendAsync(linked.Token);
            sw.Stop();
            if (string.IsNullOrWhiteSpace(reply))
            {
                return new AiTestResult
                {
                    Success = false,
                    LatencyMs = sw.ElapsedMilliseconds,
                    Message = "服务已响应，但没有返回可读内容。请确认模型名是否正确。"
                };
            }
            return new AiTestResult
            {
                Success = true,
                LatencyMs = sw.ElapsedMilliseconds,
                Message = $"连接成功 · {sw.ElapsedMilliseconds} ms · 模型回复：{AppPalette.Truncate(reply.Replace("\n", " "), 40)}"
            };
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            sw.Stop();
            return new AiTestResult { Success = false, LatencyMs = sw.ElapsedMilliseconds, Message = "连接超时（30 秒）。请检查网络与 Base URL。" };
        }
        catch (HttpRequestException)
        {
            sw.Stop();
            return new AiTestResult { Success = false, LatencyMs = sw.ElapsedMilliseconds, Message = "无法连接到该地址。请检查网络与 Base URL，并确认服务支持 HTTPS（或本机地址）。" };
        }
        catch (AiException ex)
        {
            sw.Stop();
            return new AiTestResult { Success = false, LatencyMs = sw.ElapsedMilliseconds, Message = Redact(ex.Message, apiKey) };
        }
    }

    // ---------- 获取模型列表 ----------

    /// <summary>
    /// 按协议请求模型列表，返回去重后的模型 ID（最多 200 个）。失败抛出中文可读的 <see cref="AiException"/>，不含密钥。
    /// </summary>
    public async Task<IReadOnlyList<string>> FetchModelsAsync(
        string protocol,
        string baseUrl,
        string apiKey,
        CancellationToken ct = default)
    {
        var kind = (protocol ?? "").Trim().ToLowerInvariant();
        if (kind is not (ProviderProtocols.OpenAi or ProviderProtocols.Claude or ProviderProtocols.Gemini))
            throw new AiException("不支持的模型协议，请选择 OpenAI 兼容、Claude 或 Gemini。");
        var key = (apiKey ?? "").Trim();
        if (key.Length == 0) throw new AiException("请先填写 API Key，再获取模型列表。");

        var endpoint = kind switch
        {
            ProviderProtocols.Claude => BuildClaudeModelsEndpoint(baseUrl),
            ProviderProtocols.Gemini => BuildGeminiModelsEndpoint(baseUrl, key),
            _ => BuildOpenAiModelsEndpoint(baseUrl)
        };

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
        linked.CancelAfter(TimeSpan.FromSeconds(ModelsTimeoutSeconds));
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, endpoint);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            if (kind == ProviderProtocols.OpenAi)
            {
                request.Headers.Authorization = CreateBearer(key);
            }
            else if (kind == ProviderProtocols.Claude)
            {
                ApplyClaudeHeaders(request, key, stream: false);
            }

            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linked.Token);
            if (!response.IsSuccessStatusCode)
            {
                var errBody = await SafeReadBodyAsync(response, linked.Token);
                throw new AiException(MapHttpError((int)response.StatusCode, ExtractErrorMessage(Redact(errBody, key))));
            }
            var body = await response.Content.ReadAsStringAsync(linked.Token);
            return ParseModelList(kind, body, key);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new AiException("获取模型列表超时（30 秒）。请检查网络与 Base URL。");
        }
        catch (HttpRequestException)
        {
            throw new AiException("无法连接 AI 服务。请检查网络与 Base URL 是否可访问。");
        }
    }

    // ---------- 请求体构造 ----------

    /// <summary>
    /// 构造 Chat Completions 请求体（旧签名）。带图消息使用多模态 content 数组，其余消息保持纯字符串 content 以兼容文本模型。
    /// </summary>
    public static string BuildPayload(string model, IReadOnlyList<AiMessage> messages, bool stream)
        => BuildPayload(model, messages, stream, preset: null, options: null);

    /// <summary>
    /// 构造 Chat Completions 请求体，可应用“开放API设置预设”并应用 DeepSeek 对话开关。
    /// 预设两种形态：以 { 开头的合法 JSON 对象作为额外请求参数合并进请求体；
    /// 其余非空文本（普通自然语言、数组/标量文本等）作为“额外系统指令”注入系统消息，不进入请求体顶层。
    /// Chat Completions 是无状态接口，不存在单独的“先配置会话”调用，所以预设必须合并进每一次请求体。
    /// 顺序：基础字段 → 预设（只能补充，不能覆盖 model/messages/stream 等基础字段）→ DeepSeek 开关
    /// （覆盖预设中的 thinking，并由开关权威决定是否声明 deepseek_web_search）。
    /// <paramref name="options"/> 只应由 DeepSeek 调用方传入；为 null 时不改动预设里的 thinking/tools。
    /// </summary>
    public static string BuildPayload(
        string model,
        IReadOnlyList<AiMessage> messages,
        bool stream,
        string? preset = null,
        ProviderRequestOptions? options = null)
        => BuildPayloadCore(model, messages, stream, preset, options, includeReasoningContent: true);

    private static string BuildPayloadCore(
        string model,
        IReadOnlyList<AiMessage> messages,
        bool stream,
        string? preset,
        ProviderRequestOptions? options,
        bool includeReasoningContent)
    {
        // 普通文本预设先注入系统消息（合并进第一条 system，没有则新建），JSON 对象预设不改动消息。
        var effectiveMessages = InjectPlainTextPreset(messages, preset);
        var root = BuildOpenAiBasePayload(model, effectiveMessages, stream, includeReasoningContent);
        ApplyPreset(root, preset, OpenAiProtectedPresetKeys);
        if (options is not null) ApplyDeepSeekOptions(root, options);
        return root.ToJsonString();
    }

    /// <summary>
    /// 按模型配置构造 OpenAI 兼容 Chat Completions 请求体。
    /// 仅当 <see cref="ProviderVendors.SupportsDeepSeekOptions"/> 为 true 时才会发送 DeepSeek 的 thinking/tools 扩展；
    /// 其他 OpenAI 兼容服务商只合并预设，不自动附加任何 DeepSeek 字段，请求体与旧版一致。
    /// </summary>
    public static string BuildOpenAiPayload(
        AiProvider provider,
        IReadOnlyList<AiMessage> messages,
        bool stream,
        ProviderRequestOptions? options = null)
    {
        if (provider is null) throw new AiException("尚未配置可用的 AI 模型。");
        var supportsDeepSeek = ProviderVendors.SupportsDeepSeekOptions(provider);
        var effectiveOptions = supportsDeepSeek ? options : null;
        // 非 DeepSeek 即使调用方误填了 ReasoningContent，也不发送 reasoning_content，避免兼容服务报错。
        return BuildPayloadCore(provider.Model, messages, stream, provider.ApiPreset, effectiveOptions,
            includeReasoningContent: supportsDeepSeek);
    }

    private static JsonObject BuildOpenAiBasePayload(string model, IReadOnlyList<AiMessage> messages, bool stream, bool includeReasoningContent)
    {
        var array = new JsonArray();
        foreach (var m in messages ?? [])
        {
            var images = (m.ImageDataUrls ?? [])
                .Where(IsSupportedImageDataUrl)
                .Select(u => u.Trim())
                .ToList();
            if (images.Count == 0)
            {
                var message = new JsonObject { ["role"] = m.Role, ["content"] = m.Content };
                AddReasoningContent(message, m, includeReasoningContent);
                array.Add(message);
                continue;
            }

            var content = new JsonArray
            {
                new JsonObject { ["type"] = "text", ["text"] = m.Content ?? "" }
            };
            foreach (var url in images)
            {
                content.Add(new JsonObject
                {
                    ["type"] = "image_url",
                    ["image_url"] = new JsonObject { ["url"] = url }
                });
            }
            var multimodal = new JsonObject { ["role"] = m.Role, ["content"] = content };
            AddReasoningContent(multimodal, m, includeReasoningContent);
            array.Add(multimodal);
        }
        return new JsonObject
        {
            ["model"] = model,
            ["messages"] = array,
            ["stream"] = stream
        };
    }

    /// <summary>仅回传 assistant 的非空 reasoning_content；由 ChatEngine 保证只对 DeepSeek 填入。</summary>
    private static void AddReasoningContent(JsonObject message, AiMessage source, bool includeReasoningContent)
    {
        if (!includeReasoningContent) return;
        if (!IsAssistantMessage(source)) return;
        if (string.IsNullOrWhiteSpace(source.ReasoningContent)) return;
        message["reasoning_content"] = source.ReasoningContent;
    }

    // ---------- 开放API预设：校验与合并 ----------

    private static readonly HashSet<string> ForbiddenPresetKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "api_key", "apiKey", "key", "authorization", "headers"
    };

    // 各协议的基础请求字段：预设永远不能覆盖或补写。
    private static readonly HashSet<string> OpenAiProtectedPresetKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "model", "messages", "stream"
    };

    private static readonly HashSet<string> ClaudeProtectedPresetKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "model", "messages", "max_tokens", "stream"
    };

    private static readonly HashSet<string> GeminiProtectedPresetKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "contents", "system_instruction"
    };

    private static bool IsForbiddenPresetKey(string? key) =>
        !string.IsNullOrWhiteSpace(key) && ForbiddenPresetKeys.Contains(key.Trim());

    /// <summary>
    /// 校验“开放API设置预设”：空字符串合法；去除首尾空白后以 { 开头的文本必须是合法 JSON 对象，
    /// 且顶层禁止 api_key / apiKey / key / authorization / headers（忽略大小写）；
    /// 其他所有非空内容（普通自然语言，以及不以 { 开头的数组、标量等文本）一律按“普通文本”接受，
    /// 作为额外系统指令发送给模型，不做 JSON 解析，因此其中出现 api_key 等词不会被拦截。
    /// 只做静态文本/JSON 结构校验：不执行代码、不解析 URL、不读取任何密钥。
    /// </summary>
    public static bool TryValidatePreset(string? preset, out string error)
    {
        error = "";
        var text = (preset ?? "").Trim();
        if (text.Length == 0) return true;
        if (text.Length > MaxPresetLength)
        {
            error = $"预设过长：最多 {MaxPresetLength} 个字符。";
            return false;
        }
        // 只有以 { 开头的内容才尝试按 JSON 对象解析；其余内容统一视为普通文本（额外系统指令）。
        // 这样数组、标量或任何自然语言（即使看起来像 URL、代码或包含 api_key 字样）都能合法存在，
        // 它们只会被当作系统提示文本发送，不会被当作请求参数执行。
        if (!text.StartsWith('{')) return true;

        try
        {
            var node = JsonNode.Parse(text);
            if (node is not JsonObject presetObject)
            {
                error = PresetNotJsonObjectError;
                return false;
            }

            foreach (var item in presetObject)
            {
                if (!IsForbiddenPresetKey(item.Key)) continue;
                error = $"预设中不能包含顶层字段 {AppPalette.Truncate(item.Key, 32)}（禁止写入 API 密钥、认证信息或请求头）。";
                return false;
            }
            // JsonObject 在枚举时才建立内部字典并发现重复键；仅序列化会直接写缓存的 JsonElement，
            // 不会检查嵌套对象，所以这里必须递归遍历所有对象/数组，把每一层都物化。
            EnsureNoDuplicatePresetKeys(presetObject);
            return true;
        }
        catch (JsonException)
        {
            error = PresetNotJsonObjectError;
            return false;
        }
        catch (ArgumentException)
        {
            error = "预设 JSON 中存在重复的字段名，请只保留一个。";
            return false;
        }
    }

    /// <summary>递归遍历并物化预设中的每个 JsonObject，使任意深度的重复键都在校验阶段被拒绝。</summary>
    private static void EnsureNoDuplicatePresetKeys(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var item in obj)
                    EnsureNoDuplicatePresetKeys(item.Value);
                break;
            case JsonArray array:
                foreach (var item in array)
                    EnsureNoDuplicatePresetKeys(item);
                break;
        }
    }

    /// <summary>去除首尾空白；空字符串返回空串。合法性请先调用 <see cref="TryValidatePreset"/>。</summary>
    public static string NormalizePreset(string? preset) => (preset ?? "").Trim();

    private const string PlainTextPresetPrefix = "【API 预设 / 额外系统指令】";

    private const string PresetNotJsonObjectError =
        "预设以 { 开头，但不是合法的 JSON 对象；普通文本请不要以 { 开头。";

    /// <summary>
    /// 判断预设是否按“JSON 对象请求参数”处理：去除首尾空白后以 { 开头且能解析为 JSON 对象。
    /// 其余内容（普通文本、以 [ 开头的数组、标量文本等）返回 false，按普通文本（额外系统指令）处理。
    /// 注意：以 { 开头但不是合法 JSON 对象的内容同样返回 false，但会由 <see cref="TryValidatePreset"/> 判为非法并被拒绝；
    /// 调用方在构造请求前应先校验，<see cref="InjectPlainTextPreset"/> 也不会把这类内容当普通文本注入。
    /// </summary>
    public static bool IsJsonObjectPreset(string? preset)
    {
        var text = NormalizePreset(preset);
        if (!text.StartsWith('{')) return false;
        try
        {
            if (JsonNode.Parse(text) is not JsonObject presetObject) return false;
            // 重复键的 JSON 对象不是可合并的有效预设；这里物化一次，避免把它误当普通文本注入。
            EnsureNoDuplicatePresetKeys(presetObject);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <summary>
    /// 普通文本预设（非空且不以 { 开头）的注入语义：把用户文本作为“额外系统指令 / API 预设”发送给模型，
    /// 不进入请求体顶层参数。它只是系统消息的一部分，不会被当作可执行代码、URL 或密钥处理。
    /// 注入位置：优先合并进第一条 system 消息，形如
    /// <c>【API 预设 / 额外系统指令】\n&lt;用户文本&gt;\n\n&lt;原 system&gt;</c>，
    /// 原系统提示、老师提示、知识库资料与历史消息保持原样；消息中没有 system 时在最前面插入一条新的 system。
    /// 返回新列表，不修改调用方传入的消息对象。JSON 对象预设、空/空白预设返回原列表。
    /// </summary>
    public static IReadOnlyList<AiMessage> InjectPlainTextPreset(IReadOnlyList<AiMessage> messages, string? preset)
    {
        var text = NormalizePreset(preset);
        var source = messages ?? Array.Empty<AiMessage>();
        // 空预设无效果；以 { 开头的内容只属于 JSON 对象分支（非法时由校验拒绝，绝不作为普通文本注入）。
        if (text.Length == 0 || text.StartsWith('{')) return source;

        var firstSystemIndex = -1;
        for (var i = 0; i < source.Count; i++)
        {
            if (IsSystemMessage(source[i]))
            {
                firstSystemIndex = i;
                break;
            }
        }

        var injected = PlainTextPresetPrefix + "\n" + text;
        var result = new List<AiMessage>(source.Count + 1);
        for (var i = 0; i < source.Count; i++)
        {
            if (i != firstSystemIndex)
            {
                result.Add(source[i]);
                continue;
            }

            // 只复制需要改写的那条 system 消息，保留其图片/思考内容等其它字段，避免改动调用方对象。
            var original = source[i];
            var originalContent = original.Content ?? "";
            var merged = originalContent.Length > 0 ? injected + "\n\n" + originalContent : injected;
            result.Add(new AiMessage
            {
                Role = original.Role,
                Content = merged,
                ImageDataUrls = original.ImageDataUrls is null ? [] : new List<string>(original.ImageDataUrls),
                ReasoningContent = original.ReasoningContent
            });
        }
        if (firstSystemIndex < 0)
            result.Insert(0, new AiMessage { Role = "system", Content = injected });
        return result;
    }

    /// <summary>
    /// 把 JSON 对象预设作为请求体顶层参数合并进 root；普通文本预设（非 JSON 对象）不合并请求体，
    /// 只作为额外系统指令由调用方在构造消息时通过 <see cref="InjectPlainTextPreset"/> 注入。
    /// 预设中基础请求体已有的键不会被覆盖（对象递归合并时同样保留基础字段），
    /// 数组/标量直接采用预设值；使用 JsonNode 保留原始类型（数字、布尔、数组、对象），不经过字符串二次解析。
    /// </summary>
    private static void ApplyPreset(JsonObject root, string? preset, HashSet<string> protectedKeys)
    {
        var text = NormalizePreset(preset);
        if (text.Length == 0) return;
        if (!TryValidatePreset(text, out var error))
            throw new AiException("API 预设无效：" + error);
        // 非 JSON 对象（普通文本、数组/标量文本）不进入请求体顶层；其系统指令注入在构造消息时已完成。
        if (!IsJsonObjectPreset(text)) return;
        if (JsonNode.Parse(text) is not JsonObject presetObject)
            throw new AiException("API 预设无效：" + PresetNotJsonObjectError);
        MergePresetMissing(root, presetObject, protectedKeys);
    }

    private static void MergePresetMissing(JsonObject target, JsonObject preset, HashSet<string> protectedKeys)
    {
        foreach (var item in preset)
        {
            // 校验已拦截；这里再次跳过，确保任何路径都不会把密钥/请求头字段并入请求。
            if (IsForbiddenPresetKey(item.Key)) continue;
            // 基础字段即使当前请求体里没有该键（例如 Claude 非流式请求未写 stream），也不允许预设补写。
            if (protectedKeys.Contains(item.Key)) continue;
            if (!target.TryGetPropertyValue(item.Key, out var existing))
            {
                target[item.Key] = item.Value?.DeepClone();
                continue;
            }
            if (existing is JsonObject existingObject && item.Value is JsonObject presetObject)
                MergePresetMissing(existingObject, presetObject, protectedKeys);
        }
    }

    // ---------- DeepSeek 深度思考 / 智能搜索 ----------

    /// <summary>
    /// 应用 DeepSeek 对话开关：thinking 显式发送 enabled/disabled（不依赖服务端“省略时默认开启”）；
    /// 智能搜索开启时只声明官方服务端工具 deepseek_web_search（不使用客户端回传，也不与其他工具混用）；
    /// 关闭时从预设 tools 中移除 deepseek_web_search 并保留其他工具。
    /// 已知限制：本应用不实现 read_url signature 的历史回传；若在预设中自行开启 read_url，
    /// 后续对话无法保证回传网页 signature，可能无法正常多轮回读。
    /// </summary>
    private static void ApplyDeepSeekOptions(JsonObject root, ProviderRequestOptions options)
    {
        root["thinking"] = new JsonObject { ["type"] = options.DeepThinking ? "enabled" : "disabled" };
        if (options.WebSearch)
        {
            // 仅官方服务端搜索工具：模型在服务端完成搜索，客户端无需回传搜索结果。
            root["tools"] = new JsonArray { new JsonObject { ["type"] = DeepSeekWebSearchToolType } };
            return;
        }

        if (root["tools"] is JsonArray tools)
        {
            for (var i = tools.Count - 1; i >= 0; i--)
            {
                if (tools[i] is JsonObject tool && IsDeepSeekWebSearchTool(tool))
                    tools.RemoveAt(i);
            }
            if (tools.Count == 0) root.Remove("tools");
        }
    }

    private static bool IsDeepSeekWebSearchTool(JsonObject tool)
    {
        if (string.Equals(ReadString(tool, "type"), DeepSeekWebSearchToolType, StringComparison.OrdinalIgnoreCase)) return true;
        if (string.Equals(ReadString(tool, "name"), DeepSeekWebSearchToolType, StringComparison.OrdinalIgnoreCase)) return true;
        return tool["function"] is JsonObject function
               && string.Equals(ReadString(function, "name"), DeepSeekWebSearchToolType, StringComparison.OrdinalIgnoreCase);
    }

    private static string? ReadString(JsonObject obj, string name) =>
        obj.TryGetPropertyValue(name, out var node) && node is JsonValue value
        && value.TryGetValue<string>(out var text) ? text : null;

    /// <summary>
    /// 构造 Claude Messages 请求体：system 单独成字段，messages 只含 user/assistant，图片使用 base64 source。
    /// 普通文本预设会先合并进系统消息（或新建 system），随后被聚合进 system 字段；
    /// JSON 对象预设则作为顶层扩展参数合并（model/messages/max_tokens/stream 等基础字段不可被覆盖）。
    /// </summary>
    private static string BuildClaudePayload(string model, IReadOnlyList<AiMessage> messages, bool stream, int maxTokens, string? preset = null)
    {
        // 普通文本预设注入系统消息；JSON 对象预设不影响消息。
        var effectiveMessages = InjectPlainTextPreset(messages, preset);
        var root = new JsonObject
        {
            ["model"] = model,
            ["max_tokens"] = maxTokens,
            ["messages"] = new JsonArray()
        };
        if (stream) root["stream"] = true;

        var system = new StringBuilder();
        foreach (var m in effectiveMessages)
        {
            if (!IsSystemMessage(m) || string.IsNullOrWhiteSpace(m.Content)) continue;
            if (system.Length > 0) system.Append("\n\n");
            system.Append(m.Content.Trim());
        }
        if (system.Length > 0) root["system"] = system.ToString();

        var array = (JsonArray)root["messages"]!;
        string? lastRole = null;
        JsonArray? lastContent = null;
        foreach (var m in effectiveMessages)
        {
            if (IsSystemMessage(m)) continue;
            var role = IsAssistantMessage(m) ? "assistant" : "user";
            var hasText = !string.IsNullOrWhiteSpace(m.Content);
            var images = (m.ImageDataUrls ?? []).Where(IsSupportedImageDataUrl).Select(u => u.Trim()).ToList();
            if (!hasText && images.Count == 0) continue;

            if (role != lastRole || lastContent is null)
            {
                lastContent = new JsonArray();
                array.Add(new JsonObject { ["role"] = role, ["content"] = lastContent });
                lastRole = role;
            }
            if (hasText)
                lastContent.Add(new JsonObject { ["type"] = "text", ["text"] = m.Content });
            foreach (var url in images)
            {
                if (!TryParseImageDataUrl(url, out var mimeType, out var base64)) continue;
                lastContent.Add(new JsonObject
                {
                    ["type"] = "image",
                    ["source"] = new JsonObject
                    {
                        ["type"] = "base64",
                        ["media_type"] = mimeType,
                        ["data"] = base64
                    }
                });
            }
        }
        // 仅 JSON 对象预设会作为顶层扩展参数合并；普通文本预设已注入 system。
        ApplyPreset(root, preset, ClaudeProtectedPresetKeys);
        return root.ToJsonString();
    }

    /// <summary>
    /// 构造 Gemini generateContent 请求体：system_instruction 单独成字段，assistant 映射为 model，图片使用 inline_data。
    /// 普通文本预设会先合并进系统消息（或新建 system），随后被聚合进 system_instruction；
    /// JSON 对象预设则作为顶层扩展参数合并（contents/system_instruction 等基础字段不可被覆盖）。
    /// </summary>
    private static string BuildGeminiPayload(IReadOnlyList<AiMessage> messages, int? maxOutputTokens, string? preset = null)
    {
        // 普通文本预设注入系统消息；JSON 对象预设不影响消息。
        var effectiveMessages = InjectPlainTextPreset(messages, preset);
        var root = new JsonObject
        {
            ["contents"] = new JsonArray()
        };

        var system = new StringBuilder();
        foreach (var m in effectiveMessages)
        {
            if (!IsSystemMessage(m) || string.IsNullOrWhiteSpace(m.Content)) continue;
            if (system.Length > 0) system.Append("\n\n");
            system.Append(m.Content.Trim());
        }
        if (system.Length > 0)
        {
            root["system_instruction"] = new JsonObject
            {
                ["parts"] = new JsonArray { new JsonObject { ["text"] = system.ToString() } }
            };
        }

        var contents = (JsonArray)root["contents"]!;
        string? lastRole = null;
        JsonArray? lastParts = null;
        foreach (var m in effectiveMessages)
        {
            if (IsSystemMessage(m)) continue;
            var role = IsAssistantMessage(m) ? "model" : "user";
            var hasText = !string.IsNullOrWhiteSpace(m.Content);
            var images = (m.ImageDataUrls ?? []).Where(IsSupportedImageDataUrl).Select(u => u.Trim()).ToList();
            if (!hasText && images.Count == 0) continue;

            if (role != lastRole || lastParts is null)
            {
                lastParts = new JsonArray();
                contents.Add(new JsonObject { ["role"] = role, ["parts"] = lastParts });
                lastRole = role;
            }
            if (hasText)
                lastParts.Add(new JsonObject { ["text"] = m.Content });
            foreach (var url in images)
            {
                if (!TryParseImageDataUrl(url, out var mimeType, out var base64)) continue;
                lastParts.Add(new JsonObject
                {
                    ["inline_data"] = new JsonObject
                    {
                        ["mime_type"] = mimeType,
                        ["data"] = base64
                    }
                });
            }
        }
        if (maxOutputTokens is > 0)
            root["generationConfig"] = new JsonObject { ["maxOutputTokens"] = maxOutputTokens.Value };
        // 仅 JSON 对象预设会作为顶层扩展参数合并；普通文本预设已注入 system_instruction。
        // contents/system_instruction 等基础字段不可被覆盖
        // （generationConfig 对象会递归补充预设里的其他字段，但 maxOutputTokens 保留基础值）。
        ApplyPreset(root, preset, GeminiProtectedPresetKeys);
        return root.ToJsonString();
    }

    /// <summary>仅接受内联的 base64 图片 data URL，避免把任意 URL 或非图片数据放进请求。</summary>
    public static bool IsSupportedImageDataUrl(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        var v = value.Trim();
        // 单张压缩后图片通常远小于此上限；保留宽松上限以防异常大对象进入请求。
        if (v.Length > 24_000_000) return false;
        var comma = v.IndexOf(',');
        if (comma <= 0) return false;
        var header = v[..comma];
        if (!header.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase)) return false;
        if (!header.EndsWith(";base64", StringComparison.OrdinalIgnoreCase)) return false;
        var mime = header[5..^7].Trim().ToLowerInvariant();
        if (mime is not ("image/jpeg" or "image/jpg" or "image/png" or "image/webp" or "image/gif")) return false;
        return comma < v.Length - 1;
    }

    private static bool HasImages(IReadOnlyList<AiMessage>? messages) =>
        messages is not null && messages.Any(m => (m.ImageDataUrls ?? []).Any(IsSupportedImageDataUrl));

    // ---------- 端点 / 请求头 / 密钥安全 ----------

    private static string NormalizeBaseUrl(string? baseUrl, string defaultBaseUrl)
    {
        var u = (baseUrl ?? "").Trim().TrimEnd('/');
        if (u.Length == 0) u = defaultBaseUrl;
        if (!Uri.TryCreate(u, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            throw new AiException("Base URL 格式不正确，需以 http:// 或 https:// 开头。");
        return u;
    }

    private static string ClaudeRoot(string? baseUrl)
    {
        var u = NormalizeBaseUrl(baseUrl, DefaultClaudeBaseUrl);
        if (u.EndsWith("/v1/messages", StringComparison.OrdinalIgnoreCase))
            u = u[..^"/messages".Length];
        else if (u.EndsWith("/v1/models", StringComparison.OrdinalIgnoreCase))
            u = u[..^"/models".Length];
        if (!u.EndsWith("/v1", StringComparison.OrdinalIgnoreCase)) u += "/v1";
        return u;
    }

    private static string BuildClaudeMessagesEndpoint(string? baseUrl) => ClaudeRoot(baseUrl) + "/messages";

    private static string BuildClaudeModelsEndpoint(string? baseUrl) => ClaudeRoot(baseUrl) + "/models";

    private static string GeminiRoot(string? baseUrl)
    {
        var u = NormalizeBaseUrl(baseUrl, DefaultGeminiBaseUrl);
        if (u.EndsWith("/models", StringComparison.OrdinalIgnoreCase))
            u = u[..^"/models".Length];
        if (!u.EndsWith("/v1beta", StringComparison.OrdinalIgnoreCase)
            && !u.EndsWith("/v1alpha", StringComparison.OrdinalIgnoreCase)
            && !u.EndsWith("/v1", StringComparison.OrdinalIgnoreCase))
            u += "/v1beta";
        return u;
    }

    private static string BuildGeminiChatEndpoint(string? baseUrl, string? model, bool stream, string? apiKey)
    {
        var key = ValidateGeminiKey(apiKey);
        var root = GeminiRoot(baseUrl);
        var m = (model ?? "").Trim();
        if (m.StartsWith("models/", StringComparison.OrdinalIgnoreCase)) m = m["models/".Length..];
        if (m.Length == 0) throw new AiException("请填写模型名称（Model ID）。");
        var action = stream ? "streamGenerateContent" : "generateContent";
        var query = stream ? "?alt=sse&key=" : "?key=";
        return $"{root}/models/{Uri.EscapeDataString(m)}:{action}{query}{Uri.EscapeDataString(key)}";
    }

    private static string BuildGeminiModelsEndpoint(string? baseUrl, string? apiKey)
    {
        var key = ValidateGeminiKey(apiKey);
        return $"{GeminiRoot(baseUrl)}/models?key={Uri.EscapeDataString(key)}";
    }

    private static string BuildOpenAiModelsEndpoint(string? baseUrl)
    {
        var u = (baseUrl ?? "").Trim().TrimEnd('/');
        if (!Uri.TryCreate(u, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            throw new AiException("Base URL 格式不正确，需以 http:// 或 https:// 开头。");
        if (u.EndsWith("/models", StringComparison.OrdinalIgnoreCase)) return u;
        if (u.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase))
            u = u[..^"/chat/completions".Length];
        var path = Uri.TryCreate(u, UriKind.Absolute, out var baseUri) ? baseUri.AbsolutePath.TrimEnd('/') : "";
        if (path.EndsWith("/v1", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith("/v2", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith("/v3", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith("/v4", StringComparison.OrdinalIgnoreCase))
            return u + "/models";
        return u + "/v1/models";
    }

    private static AuthenticationHeaderValue CreateBearer(string? apiKey)
    {
        var key = (apiKey ?? "").Trim();
        if (key.Length == 0) throw new AiException("请先填写 API Key。");
        if (key.Any(char.IsWhiteSpace) || key.Any(char.IsControl))
            throw new AiException("API Key 格式不正确，请检查是否复制了多余空格或换行。");
        return new AuthenticationHeaderValue("Bearer", key);
    }

    private static string ValidateGeminiKey(string? apiKey)
    {
        var key = (apiKey ?? "").Trim();
        if (key.Length == 0) throw new AiException("请先填写 API Key。");
        if (key.Any(char.IsControl))
            throw new AiException("API Key 格式不正确，请检查是否复制了多余字符。");
        return key;
    }

    private static void ApplyClaudeHeaders(HttpRequestMessage request, string? apiKey, bool stream)
    {
        var key = (apiKey ?? "").Trim();
        if (key.Length == 0) throw new AiException("请先填写 API Key。");
        if (key.Any(char.IsControl))
            throw new AiException("API Key 格式不正确，请检查是否复制了多余字符。");
        request.Headers.TryAddWithoutValidation("x-api-key", key);
        request.Headers.TryAddWithoutValidation("anthropic-version", ClaudeApiVersion);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(stream ? "text/event-stream" : "application/json"));
    }

    /// <summary>把可能被服务回显的密钥替换为 ***，避免进入界面错误信息。</summary>
    private static string Redact(string? text, string? secret)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var key = (secret ?? "").Trim();
        if (key.Length < 4) return text;
        var result = text.Replace(key, "***", StringComparison.Ordinal);
        var encoded = Uri.EscapeDataString(key);
        if (!string.Equals(encoded, key, StringComparison.Ordinal))
            result = result.Replace(encoded, "***", StringComparison.Ordinal);
        return result;
    }

    private static bool IsSystemMessage(AiMessage m) =>
        string.Equals((m.Role ?? "").Trim(), "system", StringComparison.OrdinalIgnoreCase);

    private static bool IsAssistantMessage(AiMessage m) =>
        string.Equals((m.Role ?? "").Trim(), "assistant", StringComparison.OrdinalIgnoreCase);

    private static bool TryParseImageDataUrl(string? value, out string mimeType, out string base64)
    {
        mimeType = "";
        base64 = "";
        if (!IsSupportedImageDataUrl(value)) return false;
        var v = value!.Trim();
        var comma = v.IndexOf(',');
        var header = v[..comma];
        var mime = header[5..^7].Trim().ToLowerInvariant();
        if (mime == "image/jpg") mime = "image/jpeg";
        mimeType = mime;
        base64 = v[(comma + 1)..];
        return base64.Length > 0;
    }

    // ---------- OpenAI 响应解析（含 DeepSeek 思考内容 / 服务端搜索事件） ----------

    private sealed class OpenAiStreamDelta
    {
        public string? Content { get; init; }
        public string? Reasoning { get; init; }
    }

    /// <summary>收集 DeepSeek 服务端工具事件/引用里的网页来源，按 URL 去重。</summary>
    private sealed class WebSearchCollector
    {
        private readonly List<WebSource> _sources = [];
        private readonly Dictionary<string, int> _indexByUrl = new(StringComparer.OrdinalIgnoreCase);
        public bool SearchUsed { get; set; }
        public IReadOnlyList<WebSource> Sources => _sources;

        public void AddSource(string? url, string? title, string? snippet, string? siteName)
        {
            var normalizedUrl = (url ?? "").Trim();
            if (normalizedUrl.Length == 0) return;
            SearchUsed = true;
            if (_indexByUrl.TryGetValue(normalizedUrl, out var index))
            {
                var existing = _sources[index];
                if (string.IsNullOrWhiteSpace(existing.Title) && !string.IsNullOrWhiteSpace(title)) existing.Title = title.Trim();
                if (string.IsNullOrWhiteSpace(existing.Snippet) && !string.IsNullOrWhiteSpace(snippet)) existing.Snippet = snippet.Trim();
                if (string.IsNullOrWhiteSpace(existing.SiteName) && !string.IsNullOrWhiteSpace(siteName)) existing.SiteName = siteName.Trim();
                return;
            }
            _indexByUrl[normalizedUrl] = _sources.Count;
            _sources.Add(new WebSource
            {
                Url = normalizedUrl,
                Title = (title ?? "").Trim(),
                Snippet = (snippet ?? "").Trim(),
                SiteName = (siteName ?? "").Trim()
            });
        }

        public List<WebSource> Snapshot() => _sources.Select(s => new WebSource
        {
            Url = s.Url,
            Title = s.Title,
            Snippet = s.Snippet,
            SiteName = s.SiteName
        }).ToList();
    }

    private static bool TryGetFirstChoice(JsonElement root, out JsonElement choice)
    {
        choice = default;
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("choices", out var choices)
            || choices.ValueKind != JsonValueKind.Array
            || choices.GetArrayLength() == 0) return false;
        choice = choices[0];
        return choice.ValueKind == JsonValueKind.Object;
    }

    /// <summary>
    /// 解析一个 SSE data JSON（或兼容服务直接吐出的 chunk）。正文与思考内容可以出现在同一个 chunk；
    /// 未知字段忽略，工具事件/引用写入 collector。
    /// </summary>
    private static OpenAiStreamDelta? ParseOpenAiSseData(string data, string? secret, WebSearchCollector collector)
    {
        try
        {
            using var doc = JsonDocument.Parse(data);
            var root = doc.RootElement;
            ThrowIfError(root, secret);
            CollectOpenAiSearchExtras(root, collector);

            string? content = null;
            string? reasoning = null;
            if (TryGetFirstChoice(root, out var choice))
            {
                if (choice.TryGetProperty("delta", out var delta) && delta.ValueKind == JsonValueKind.Object)
                    ReadDeltaFields(delta, ref content, ref reasoning);
                if (content is null && reasoning is null
                    && choice.TryGetProperty("message", out var message) && message.ValueKind == JsonValueKind.Object)
                    ReadDeltaFields(message, ref content, ref reasoning);
                if (content is null && choice.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String)
                    content = text.GetString();
            }
            // 少数网关省略 choices，或把 delta/message 放在根上。
            if (content is null && reasoning is null
                && root.TryGetProperty("delta", out var rootDelta) && rootDelta.ValueKind == JsonValueKind.Object)
                ReadDeltaFields(rootDelta, ref content, ref reasoning);
            if (content is null && reasoning is null
                && root.TryGetProperty("message", out var rootMessage) && rootMessage.ValueKind == JsonValueKind.Object)
                ReadDeltaFields(rootMessage, ref content, ref reasoning);

            if (content is null && reasoning is null) return null;
            return new OpenAiStreamDelta { Content = content, Reasoning = reasoning };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static void ReadDeltaFields(JsonElement obj, ref string? content, ref string? reasoning)
    {
        if (obj.TryGetProperty("reasoning_content", out var reasoningProperty))
            reasoning = ReadContent(reasoningProperty) ?? reasoning;
        // 部分 OpenAI 兼容服务使用 reasoning 字段；DeepSeek 官方使用 reasoning_content。
        if (reasoning is null && obj.TryGetProperty("reasoning", out var reasoningAlias))
            reasoning = ReadContent(reasoningAlias);
        if (obj.TryGetProperty("content", out var contentProperty))
            content = ReadContent(contentProperty);
    }

    // ----- DeepSeek 服务端工具事件 / 联网来源 -----

    private static void CollectOpenAiSearchExtras(JsonElement root, WebSearchCollector collector)
    {
        if (root.ValueKind != JsonValueKind.Object) return;
        CollectSearchExtrasFromContainer(root, collector);
        if (root.TryGetProperty("delta", out var rootDelta) && rootDelta.ValueKind == JsonValueKind.Object)
            CollectSearchExtrasFromContainer(rootDelta, collector);
        if (root.TryGetProperty("message", out var rootMessage) && rootMessage.ValueKind == JsonValueKind.Object)
            CollectSearchExtrasFromContainer(rootMessage, collector);
        if (!root.TryGetProperty("choices", out var choices) || choices.ValueKind != JsonValueKind.Array) return;
        foreach (var choice in choices.EnumerateArray())
        {
            if (choice.ValueKind != JsonValueKind.Object) continue;
            // 官方流式事件在 choice 级（与 delta 同级）；这里同时兼容 delta/message 内部携带的情况。
            CollectSearchExtrasFromContainer(choice, collector);
            if (choice.TryGetProperty("delta", out var delta) && delta.ValueKind == JsonValueKind.Object)
                CollectSearchExtrasFromContainer(delta, collector);
            if (choice.TryGetProperty("message", out var message) && message.ValueKind == JsonValueKind.Object)
                CollectSearchExtrasFromContainer(message, collector);
        }
    }

    private static void CollectSearchExtrasFromContainer(JsonElement container, WebSearchCollector collector)
    {
        if (container.ValueKind != JsonValueKind.Object) return;
        // 有些网关把事件字段直接摊平在容器上：{ "type": "server_tool_event", "call": {...} }。
        if (LooksLikeServerToolEvent(container))
            ProcessServerToolEvent(container, collector);
        if (container.TryGetProperty("server_tool_event", out var serverToolEvent))
            ProcessServerToolEventValue(serverToolEvent, collector);
        if (container.TryGetProperty("server_tool_calls", out var serverToolCalls))
            ProcessServerToolCallsValue(serverToolCalls, collector);
        if (container.TryGetProperty("annotations", out var annotations))
            ProcessAnnotationsValue(annotations, collector);
    }

    private static bool LooksLikeServerToolEvent(JsonElement obj)
    {
        if (obj.ValueKind != JsonValueKind.Object) return false;
        foreach (var name in new[] { "event", "event_type", "type" })
        {
            if (!TryGetStringProperty(obj, name, out var value)) continue;
            if (value.Contains("server_tool_event", StringComparison.OrdinalIgnoreCase)
                || value.Contains("call_started", StringComparison.OrdinalIgnoreCase)
                || value.Contains("call_completed", StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private static void ProcessServerToolEventValue(JsonElement value, WebSearchCollector collector)
    {
        if (value.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in value.EnumerateArray()) ProcessServerToolEventValue(item, collector);
            return;
        }
        if (value.ValueKind == JsonValueKind.Object) ProcessServerToolEvent(value, collector);
    }

    private static void ProcessServerToolEvent(JsonElement evt, WebSearchCollector collector)
    {
        if (evt.ValueKind != JsonValueKind.Object) return;
        // 事件对象自身也可能带 type/kind/action（如 call_started 已在事件上标明 deepseek_web_search）。
        if (IsDeepSeekWebSearchCall(evt)) collector.SearchUsed = true;
        if (evt.TryGetProperty("call", out var call))
            ProcessServerToolCall(call, collector);
        if (evt.TryGetProperty("calls", out var calls))
            ProcessServerToolCallsValue(calls, collector);
        // 有些网关把 call 字段直接摊平在事件对象上。
        if (!evt.TryGetProperty("call", out _) && !evt.TryGetProperty("calls", out _))
            ProcessServerToolCall(evt, collector);
    }

    private static void ProcessServerToolCall(JsonElement call, WebSearchCollector collector)
    {
        if (call.ValueKind != JsonValueKind.Object) return;
        // call.type/kind/action/status 等；检测到 deepseek_web_search 调用即视为搜索已使用，
        // 即使服务只返回了调用、没有任何来源。
        if (IsDeepSeekWebSearchCall(call)) collector.SearchUsed = true;
        CollectSourcesAndPage(call, collector);
        if (call.TryGetProperty("result", out var result)) CollectSourcesAndPage(result, collector);
        if (call.TryGetProperty("output", out var output)) CollectSourcesAndPage(output, collector);
    }

    private static void ProcessServerToolCallsValue(JsonElement value, WebSearchCollector collector)
    {
        if (value.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in value.EnumerateArray()) ProcessServerToolCallStep(item, collector);
            return;
        }
        if (value.ValueKind == JsonValueKind.Object) ProcessServerToolCallStep(value, collector);
    }

    /// <summary>delta.server_tool_calls 的每个步骤形如 { calls: [...] }，calls[] 里带 sources/page。</summary>
    private static void ProcessServerToolCallStep(JsonElement step, WebSearchCollector collector)
    {
        if (step.ValueKind != JsonValueKind.Object) return;
        if (step.TryGetProperty("calls", out var calls) && calls.ValueKind == JsonValueKind.Array)
        {
            foreach (var call in calls.EnumerateArray()) ProcessServerToolCall(call, collector);
            // 步骤本身也可能携带 type 或 sources/page。
            ProcessServerToolCall(step, collector);
            return;
        }
        ProcessServerToolCall(step, collector);
    }

    private static void CollectSourcesAndPage(JsonElement obj, WebSearchCollector collector)
    {
        if (obj.ValueKind != JsonValueKind.Object) return;
        if (obj.TryGetProperty("sources", out var sources) && HasAnyValue(sources))
        {
            collector.SearchUsed = true;
            ProcessWebSourcesValue(sources, collector);
        }
        if (obj.TryGetProperty("page", out var page) && HasAnyValue(page))
        {
            collector.SearchUsed = true;
            ProcessWebSourcesValue(page, collector);
        }
    }

    private static bool HasAnyValue(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Array => value.GetArrayLength() > 0,
        JsonValueKind.Object => true,
        JsonValueKind.String => !string.IsNullOrWhiteSpace(value.GetString()),
        _ => false
    };

    private static void ProcessWebSourcesValue(JsonElement value, WebSearchCollector collector)
    {
        if (value.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in value.EnumerateArray()) ProcessWebSourcesValue(item, collector);
            return;
        }
        if (value.ValueKind == JsonValueKind.String)
        {
            collector.AddSource(value.GetString(), null, null, null);
            return;
        }
        if (value.ValueKind != JsonValueKind.Object) return;
        ReadSourceFields(value, out var url, out var title, out var snippet, out var siteName);
        collector.AddSource(url, title, snippet, siteName);
    }

    /// <summary>annotations：type=url_citation，支持 { url_citation: {...} } 与直接平铺两种结构。</summary>
    private static void ProcessAnnotationsValue(JsonElement value, WebSearchCollector collector)
    {
        if (value.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in value.EnumerateArray()) ProcessAnnotationsValue(item, collector);
            return;
        }
        if (value.ValueKind != JsonValueKind.Object) return;

        if (value.TryGetProperty("url_citation", out var citation) && citation.ValueKind == JsonValueKind.Object)
        {
            collector.SearchUsed = true;
            ReadSourceFields(citation, out var url, out var title, out var snippet, out var siteName);
            collector.AddSource(url, title, snippet, siteName);
            return;
        }

        if (TryGetStringProperty(value, "type", out var type)
            && type.Contains("url_citation", StringComparison.OrdinalIgnoreCase))
        {
            collector.SearchUsed = true;
            ReadSourceFields(value, out var url, out var title, out var snippet, out var siteName);
            collector.AddSource(url, title, snippet, siteName);
            return;
        }

        // 少数兼容服务直接给出 url/title 而省略 type。
        if (value.TryGetProperty("url", out var directUrl) && directUrl.ValueKind == JsonValueKind.String
            && value.TryGetProperty("title", out _))
        {
            collector.SearchUsed = true;
            ReadSourceFields(value, out var url, out var title, out var snippet, out var siteName);
            collector.AddSource(url, title, snippet, siteName);
        }
    }

    private static void ReadSourceFields(JsonElement obj, out string url, out string title, out string snippet, out string siteName)
    {
        url = ReadStringProperty(obj, "url") ?? ReadStringProperty(obj, "link") ?? "";
        title = ReadStringProperty(obj, "title") ?? ReadStringProperty(obj, "name") ?? "";
        snippet = ReadStringProperty(obj, "snippet") ?? ReadStringProperty(obj, "description") ?? "";
        siteName = ReadStringProperty(obj, "site_name") ?? ReadStringProperty(obj, "siteName") ?? "";
    }

    private static string? ReadStringProperty(JsonElement obj, string name)
    {
        if (obj.ValueKind != JsonValueKind.Object || !obj.TryGetProperty(name, out var prop)) return null;
        return prop.ValueKind == JsonValueKind.String ? prop.GetString() : null;
    }

    private static bool TryGetStringProperty(JsonElement obj, string name, out string value)
    {
        value = "";
        if (obj.ValueKind != JsonValueKind.Object || !obj.TryGetProperty(name, out var prop) || prop.ValueKind != JsonValueKind.String)
            return false;
        value = prop.GetString() ?? "";
        return value.Length > 0;
    }

    private static bool IsDeepSeekWebSearchCall(JsonElement obj)
    {
        if (obj.ValueKind != JsonValueKind.Object) return false;
        var hasServerToolType = false;
        var hasWebSearchKind = false;
        foreach (var name in new[] { "type", "kind", "action", "name", "tool", "tool_name" })
        {
            if (!TryGetStringProperty(obj, name, out var value)) continue;
            if (value.Contains("deepseek_web_search", StringComparison.OrdinalIgnoreCase)
                || value.Contains("deepseek-web-search", StringComparison.OrdinalIgnoreCase))
                return true;
            if (name == "type" && value.Contains("server_tool", StringComparison.OrdinalIgnoreCase))
                hasServerToolType = true;
            if (name is "kind" or "action" && value.Contains("web_search", StringComparison.OrdinalIgnoreCase))
                hasWebSearchKind = true;
        }
        return hasServerToolType && hasWebSearchKind;
    }

    private static string? ReadContent(JsonElement content)
    {
        switch (content.ValueKind)
        {
            case JsonValueKind.String:
                return content.GetString();
            case JsonValueKind.Array:
                {
                    var sb = new StringBuilder();
                    foreach (var item in content.EnumerateArray())
                    {
                        if (item.ValueKind == JsonValueKind.String) sb.Append(item.GetString());
                        else if (item.ValueKind == JsonValueKind.Object)
                        {
                            if (item.TryGetProperty("text", out var t) && t.ValueKind == JsonValueKind.String) sb.Append(t.GetString());
                            else if (item.TryGetProperty("content", out var cc) && cc.ValueKind == JsonValueKind.String) sb.Append(cc.GetString());
                        }
                    }
                    return sb.ToString();
                }
            default:
                return null;
        }
    }

    /// <summary>非流式响应（或忽略 stream 参数的服务）：同时提取正文、reasoning_content、服务端工具调用来源与 annotations。</summary>
    private static AiStreamResult ExtractOpenAiNonStreamResult(string body, string? secret = null)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            ThrowIfError(root, secret);
            var collector = new WebSearchCollector();
            CollectOpenAiSearchExtras(root, collector);

            var content = "";
            var reasoning = "";
            if (TryGetFirstChoice(root, out var choice))
            {
                if (choice.TryGetProperty("message", out var message) && message.ValueKind == JsonValueKind.Object)
                    ReadFullFields(message, out content, out reasoning);
                else if (choice.TryGetProperty("delta", out var delta) && delta.ValueKind == JsonValueKind.Object)
                    ReadFullFields(delta, out content, out reasoning);
                else if (choice.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String)
                    content = text.GetString() ?? "";
            }
            else if (root.ValueKind == JsonValueKind.Object)
            {
                if (root.TryGetProperty("message", out var rootMessage) && rootMessage.ValueKind == JsonValueKind.Object)
                    ReadFullFields(rootMessage, out content, out reasoning);
                else if (root.TryGetProperty("delta", out var rootDelta) && rootDelta.ValueKind == JsonValueKind.Object)
                    ReadFullFields(rootDelta, out content, out reasoning);
            }

            return new AiStreamResult
            {
                Content = content,
                Reasoning = reasoning,
                WebSources = collector.Snapshot(),
                SearchUsed = collector.SearchUsed
            };
        }
        catch (JsonException)
        {
            throw new AiException("AI 服务返回了无法识别的格式。请确认该服务兼容 OpenAI Chat Completions 接口。");
        }
    }

    private static void ReadFullFields(JsonElement obj, out string content, out string reasoning)
    {
        content = obj.TryGetProperty("content", out var contentProperty) ? ReadContent(contentProperty) ?? "" : "";
        reasoning = "";
        if (obj.TryGetProperty("reasoning_content", out var reasoningProperty))
            reasoning = ReadContent(reasoningProperty) ?? "";
        if (reasoning.Length == 0 && obj.TryGetProperty("reasoning", out var reasoningAlias))
            reasoning = ReadContent(reasoningAlias) ?? "";
    }

    /// <summary>连接测试等只需“可读回复”的场景：优先正文；DeepSeek 只返回思考内容时也算有内容。</summary>
    private static string ExtractNonStreamContent(string body, string? secret = null)
    {
        var result = ExtractOpenAiNonStreamResult(body, secret);
        return result.Content.Length > 0 ? result.Content : result.Reasoning;
    }

    private static string? ParseClaudeSseData(string data, string? secret)
    {
        try
        {
            using var doc = JsonDocument.Parse(data);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;
            ThrowIfError(root, secret);
            var type = root.TryGetProperty("type", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() : null;
            // content_block_delta：delta.text（部分网关不返回 type，同样按 delta.text 读取）。
            if (root.TryGetProperty("delta", out var delta) && delta.ValueKind == JsonValueKind.Object
                && delta.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String)
                return text.GetString();
            // 少数服务把首个文本块放在 content_block_start 中。
            if (string.Equals(type, "content_block_start", StringComparison.OrdinalIgnoreCase)
                && root.TryGetProperty("content_block", out var block) && block.ValueKind == JsonValueKind.Object
                && block.TryGetProperty("text", out var blockText) && blockText.ValueKind == JsonValueKind.String)
                return blockText.GetString();
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string ExtractClaudeNonStreamContent(string body, string? secret)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            ThrowIfError(root, secret);
            return ExtractClaudeText(root);
        }
        catch (JsonException)
        {
            throw new AiException("AI 服务返回了无法识别的格式。请确认该服务兼容 Claude Messages 接口。");
        }
    }

    private static string ExtractClaudeText(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object) return "";
        if (!root.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Array) return "";
        var sb = new StringBuilder();
        foreach (var block in content.EnumerateArray())
        {
            if (block.ValueKind != JsonValueKind.Object) continue;
            if (block.TryGetProperty("type", out var type) && type.ValueKind == JsonValueKind.String
                && !string.Equals(type.GetString(), "text", StringComparison.OrdinalIgnoreCase)) continue;
            if (block.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String)
                sb.Append(text.GetString());
        }
        return sb.ToString();
    }

    private static string? ParseGeminiSseData(string data, string? secret)
    {
        try
        {
            using var doc = JsonDocument.Parse(data);
            var root = doc.RootElement;
            ThrowIfError(root, secret);
            return ExtractGeminiText(root);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string ExtractGeminiNonStreamContent(string body, string? secret)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            ThrowIfError(root, secret);
            return ExtractGeminiText(root);
        }
        catch (JsonException)
        {
            throw new AiException("AI 服务返回了无法识别的格式。请确认该服务兼容 Gemini generateContent 接口。");
        }
    }

    private static string ExtractGeminiText(JsonElement root)
    {
        // 未开启 alt=sse 时，streamGenerateContent 可能返回 JSON 数组。
        if (root.ValueKind == JsonValueKind.Array)
        {
            var all = new StringBuilder();
            foreach (var item in root.EnumerateArray()) all.Append(ExtractGeminiText(item));
            return all.ToString();
        }
        if (root.ValueKind != JsonValueKind.Object) return "";
        if (!root.TryGetProperty("candidates", out var candidates) || candidates.ValueKind != JsonValueKind.Array) return "";
        var sb = new StringBuilder();
        foreach (var candidate in candidates.EnumerateArray())
        {
            if (candidate.ValueKind != JsonValueKind.Object) continue;
            if (!candidate.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Object) continue;
            if (!content.TryGetProperty("parts", out var parts) || parts.ValueKind != JsonValueKind.Array) continue;
            foreach (var part in parts.EnumerateArray())
            {
                if (part.ValueKind != JsonValueKind.Object) continue;
                // 思考摘要不属于正文，跳过。
                if (part.TryGetProperty("thought", out var thought) && thought.ValueKind == JsonValueKind.True) continue;
                if (part.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String)
                    sb.Append(text.GetString());
            }
            break;
        }
        return sb.ToString();
    }

    private static void ThrowIfError(JsonElement root, string? secret = null)
    {
        if (root.ValueKind != JsonValueKind.Object) return;
        if (root.TryGetProperty("error", out var err))
        {
            string? msg = null;
            if (err.ValueKind == JsonValueKind.String) msg = err.GetString();
            else if (err.ValueKind == JsonValueKind.Object && err.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String) msg = m.GetString();
            throw new AiException("AI 服务返回错误：" + AppPalette.Truncate(Redact(msg ?? "未知错误", secret), 160));
        }
        if (root.TryGetProperty("type", out var type) && type.ValueKind == JsonValueKind.String
            && string.Equals(type.GetString(), "error", StringComparison.OrdinalIgnoreCase))
        {
            var msg = root.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String ? m.GetString() : null;
            throw new AiException("AI 服务返回错误：" + AppPalette.Truncate(Redact(msg ?? "未知错误", secret), 160));
        }
    }

    private static string ExtractErrorMessage(string body)
    {
        if (string.IsNullOrWhiteSpace(body)) return "";
        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Object)
            {
                if (root.TryGetProperty("error", out var err))
                {
                    if (err.ValueKind == JsonValueKind.String) return AppPalette.Truncate(err.GetString(), 240);
                    if (err.ValueKind == JsonValueKind.Object && err.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String)
                        return AppPalette.Truncate(m.GetString(), 240);
                }
                if (root.TryGetProperty("message", out var msg) && msg.ValueKind == JsonValueKind.String)
                    return AppPalette.Truncate(msg.GetString(), 240);
            }
        }
        catch (JsonException) { }
        return AppPalette.Truncate(RegexStrip(body), 200);
    }

    private static string RegexStrip(string input) =>
        System.Text.RegularExpressions.Regex.Replace(input, @"\s+", " ").Trim();

    private static IReadOnlyList<string> ParseModelList(string kind, string body, string? secret)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            ThrowIfError(root, secret);
            var result = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (kind == ProviderProtocols.Gemini)
            {
                if (root.ValueKind == JsonValueKind.Object
                    && root.TryGetProperty("models", out var models) && models.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in models.EnumerateArray())
                    {
                        if (item.ValueKind != JsonValueKind.Object) continue;
                        if (item.TryGetProperty("supportedGenerationMethods", out var methods) && methods.ValueKind == JsonValueKind.Array)
                        {
                            var supported = false;
                            foreach (var method in methods.EnumerateArray())
                            {
                                if (method.ValueKind == JsonValueKind.String
                                    && string.Equals(method.GetString(), "generateContent", StringComparison.OrdinalIgnoreCase))
                                {
                                    supported = true;
                                    break;
                                }
                            }
                            if (!supported) continue;
                        }
                        if (item.TryGetProperty("name", out var name) && name.ValueKind == JsonValueKind.String)
                            AddModel(result, seen, StripModelsPrefix(name.GetString()));
                    }
                }
            }
            else if (root.ValueKind == JsonValueKind.Object
                     && root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in data.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object) continue;
                    if (item.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String)
                        AddModel(result, seen, id.GetString());
                }
            }
            return result;
        }
        catch (JsonException)
        {
            throw new AiException("模型列表返回了无法识别的格式。请确认 Base URL 与所选协议是否匹配。");
        }
    }

    private static void AddModel(List<string> result, HashSet<string> seen, string? id)
    {
        if (result.Count >= MaxModels) return;
        var v = (id ?? "").Trim();
        if (v.Length == 0) return;
        if (seen.Add(v)) result.Add(v);
    }

    private static string StripModelsPrefix(string? name)
    {
        var v = (name ?? "").Trim();
        if (v.StartsWith("models/", StringComparison.OrdinalIgnoreCase)) v = v["models/".Length..];
        return v;
    }

    private static string MapHttpError(int status, string detail, bool hadImages = false)
    {
        var extra = string.IsNullOrWhiteSpace(detail) ? "" : $"\n服务提示：{detail}";
        return status switch
        {
            400 => "请求被模型服务拒绝（400）。请检查模型名、Base URL 与参数是否被该服务支持。"
                   + (hadImages ? "\n该模型可能不支持图片输入，请换用支持视觉的模型。" : "") + extra,
            401 => "API Key 无效或已过期（401）。请到「我的 → AI 模型」检查密钥是否填写正确，注意不要多复制空格。" + extra,
            402 => "模型账户余额不足（402）。请到服务商控制台充值或更换模型。" + extra,
            403 => "没有访问该模型的权限（403）。请确认账号已开通对应模型。" + extra,
            404 => "接口地址或模型不存在（404）。请检查 Base URL 是否包含正确的版本路径（如 /v1），以及模型名是否正确。" + extra,
            408 => "模型服务请求超时（408），请稍后重试。" + extra,
            413 => "发送的内容过长（413）。请减少引用知识库数量或缩短问题。" + extra,
            429 => "请求过于频繁或额度不足（429）。请稍后再试，或检查服务商配额。" + extra,
            >= 500 and < 600 => $"模型服务暂时不可用（{status}）。请稍后重试或更换模型。" + extra,
            _ => $"模型服务返回错误（{status}）。" + extra
        };
    }

    private static async Task<string> SafeReadBodyAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(8));
            return await response.Content.ReadAsStringAsync(cts.Token);
        }
        catch
        {
            return "";
        }
    }
}
