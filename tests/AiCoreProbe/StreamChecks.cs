using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;
using ZhiYu.Models;
using ZhiYu.Services;

namespace AiCoreProbe;

/// <summary>
/// 用本机回环 TCP 服务器返回与 tools/mock-openai-server.js DeepSeek 模式一致的 SSE / 非流式 JSON，
/// 调用 AiChatService.StreamChatAsync 验证请求体确实按 options 发出、响应中的
/// reasoning_content / server_tool_event / server_tool_calls / annotations / 普通 content 被正确解析。
/// 不访问外部网络，不连接真实模型，不读取真实 Key。
/// </summary>
internal static class StreamChecks
{
    public sealed class CapturedRequest
    {
        public string Method { get; set; } = "";
        public string Path { get; set; } = "";
        public Dictionary<string, string> Headers { get; } = new(StringComparer.OrdinalIgnoreCase);
        public string Body { get; set; } = "";
    }

    public sealed class StreamRun
    {
        public AiStreamResult Result { get; set; } = new();
        public List<string> Deltas { get; } = [];
        public List<string> Reasonings { get; } = [];
    }

    public static async Task<(int Pass, int Fail, List<string> Failures)> RunAsync()
    {
        Console.WriteLine();
        Console.WriteLine("# Mock SSE / 非流式回退与 AiChatService 解析联调（仅本机回环，不访问外部网络）");
        var pass = 0;
        var fail = 0;
        var failures = new List<string>();

        async Task CheckAsync(string name, Func<Task> body)
        {
            try
            {
                await body();
                pass++;
                Console.WriteLine($"PASS  {name}");
            }
            catch (Exception ex)
            {
                fail++;
                failures.Add(name);
                Console.WriteLine($"FAIL  {name}  {ex.Message}");
            }
        }

        // B1：完整 DeepSeek 流式结构（思考 → 搜索事件 → 正文 → 最终扩展字段）
        await CheckAsync("B1 流式 DeepSeek SSE（reasoning → call_started/call_completed → content → 最终 server_tool_calls/annotations）被完整解析，实际请求体带 thinking/tools/预设", async () =>
        {
            var (run, req) = await RunAsync(
                "text/event-stream; charset=utf-8",
                BuildRichSse(),
                new ProviderRequestOptions { DeepThinking = true, WebSearch = true },
                preset: "{\"temperature\":0.4}");
            var body = JsonNode.Parse(req.Body)?.AsObject() ?? throw new Exception("服务器收到的请求体不是 JSON 对象");
            Assert(req.Method == "POST", $"请求方法=${req.Method}");
            Assert(req.Path == "/v1/chat/completions", $"请求路径=${req.Path}");
            Assert(req.Headers.TryGetValue("Authorization", out var auth) && auth == "Bearer probe-key", "请求未携带假 Bearer Key");
            Assert(Str(body, "model") == "deepseek-mock", "实际请求体 model 不对");
            Assert(body["stream"] is JsonValue streamValue && streamValue.GetValue<bool>(), "实际请求体 stream 非 true");
            Assert(ThinkingType(body) == "enabled", $"实际请求体 thinking.type={ThinkingType(body)}");
            Assert(body["tools"] is JsonArray tools && tools.Any(t => t is JsonObject o && Str(o, "type") == "deepseek_web_search"), "实际请求体缺少 deepseek_web_search");
            Assert(body["temperature"] is JsonValue temp && Math.Abs(temp.GetValue<double>() - 0.4) < 1e-9, "预设 temperature 未合并进实际请求体");

            Assert(run.Result.Content == "搜索后的回答正文。[1]", $"Content={run.Result.Content}");
            Assert(string.Join("", run.Deltas) == run.Result.Content, "onDelta 回调拼接与 Content 不一致");
            Assert(run.Deltas.Count == 2, $"onDelta 次数=${run.Deltas.Count}");
            Assert(run.Result.Reasoning == "先检查资料，再结合联网来源作答。", $"Reasoning={run.Result.Reasoning}");
            Assert(string.Join("", run.Reasonings) == run.Result.Reasoning, "onReasoning 回调拼接与 Reasoning 不一致");
            Assert(run.Reasonings.Count == 2, $"onReasoning 次数=${run.Reasonings.Count}");
            Assert(run.Result.SearchUsed, "SearchUsed 应为 true");
            Assert(run.Result.WebSources.Count == 2, $"WebSources 数量=${run.Result.WebSources.Count}（应按 URL 去重，而非 call_completed 与最终步骤重复计 4 条）");
            var s1 = run.Result.WebSources.FirstOrDefault(s => s.Url == "https://example.com/zhiyu-search");
            var s2 = run.Result.WebSources.FirstOrDefault(s => s.Url == "https://example.com/zhiyu-search-2");
            Assert(s1 is not null && s1.Title == "知屿测试联网来源" && s1.Snippet == "知屿 Mock 搜索来源一摘要" && s1.SiteName == "Example", "来源 1 字段未正确解析");
            Assert(s2 is not null && s2.Title == "知屿测试联网来源 2", "来源 2 字段未正确解析");
        });

        // B2：关闭思考与搜索，只返回正文
        await CheckAsync("B2 流式 content-only SSE（thinking disabled、无 tools）：正文正常、Reasoning 空、无 WebSources/SearchUsed", async () =>
        {
            var (run, req) = await RunAsync(
                "text/event-stream; charset=utf-8",
                BuildContentOnlySse(),
                new ProviderRequestOptions { DeepThinking = false, WebSearch = false });
            var body = JsonNode.Parse(req.Body)?.AsObject() ?? throw new Exception("服务器收到的请求体不是 JSON 对象");
            Assert(ThinkingType(body) == "disabled", $"实际请求体 thinking.type={ThinkingType(body)}");
            Assert(!body.ContainsKey("tools"), "关闭搜索时实际请求体不应包含 tools");
            Assert(run.Result.Content == "普通回答。[1]", $"Content={run.Result.Content}");
            Assert(run.Result.Reasoning == "", $"Reasoning={run.Result.Reasoning}");
            Assert(run.Reasonings.Count == 0, $"onReasoning 次数=${run.Reasonings.Count}");
            Assert(!run.Result.SearchUsed, "SearchUsed 应为 false");
            Assert(run.Result.WebSources.Count == 0, $"WebSources 数量=${run.Result.WebSources.Count}");
            Assert(run.Deltas.Count == 2, $"onDelta 次数=${run.Deltas.Count}");
        });

        // B3：关闭思考但开启搜索（搜索事件与来源仍在）
        await CheckAsync("B3 流式搜索-only SSE（thinking disabled + deepseek_web_search）：Reasoning 空，但 SearchUsed/WebSources 正常", async () =>
        {
            var (run, req) = await RunAsync(
                "text/event-stream; charset=utf-8",
                BuildSearchOnlySse(),
                new ProviderRequestOptions { DeepThinking = false, WebSearch = true });
            var body = JsonNode.Parse(req.Body)?.AsObject() ?? throw new Exception("服务器收到的请求体不是 JSON 对象");
            Assert(ThinkingType(body) == "disabled", $"实际请求体 thinking.type={ThinkingType(body)}");
            Assert(body["tools"] is JsonArray tools && tools.Any(t => t is JsonObject o && Str(o, "type") == "deepseek_web_search"), "实际请求体缺少 deepseek_web_search");
            Assert(run.Result.Content == "仅搜索回答。[1]", $"Content={run.Result.Content}");
            Assert(run.Result.Reasoning == "", $"Reasoning={run.Result.Reasoning}");
            Assert(!run.Result.Content.Contains("reasoning", StringComparison.OrdinalIgnoreCase), "正文混入了 reasoning 内容");
            Assert(run.Result.SearchUsed, "SearchUsed 应为 true");
            Assert(run.Result.WebSources.Count == 2, $"WebSources 数量=${run.Result.WebSources.Count}");
        });

        // B4：服务忽略 stream 返回普通 JSON 的回退路径
        await CheckAsync("B4 stream=true 但服务返回非流式 chat.completion JSON：回退解析出 content/reasoning/server_tool_calls/annotations", async () =>
        {
            var (run, _) = await RunAsync(
                "application/json; charset=utf-8",
                BuildNonStreamJson(),
                new ProviderRequestOptions { DeepThinking = true, WebSearch = true });
            Assert(run.Result.Content == "非流式正文。[1]", $"Content={run.Result.Content}");
            Assert(run.Result.Reasoning == "非流式思考。", $"Reasoning={run.Result.Reasoning}");
            Assert(run.Result.SearchUsed, "SearchUsed 应为 true");
            Assert(run.Result.WebSources.Count == 2, $"WebSources 数量=${run.Result.WebSources.Count}");
            Assert(run.Result.WebSources.Any(s => s.Url == "https://example.com/zhiyu-search" && s.Title == "知屿测试联网来源"), "非流式回退未解析出来源");
            Assert(run.Deltas.Count == 1 && run.Deltas[0] == run.Result.Content, "非流式回退应整体回调一次 onDelta");
        });

        // B5：旧五参入口仍可用且只返回正文
        await CheckAsync("B5 旧五参 StreamChatAsync 仍返回正文（普通 content-only SSE，不发 DeepSeek 扩展字段）", async () =>
        {
            var (run, req) = await RunAsync(
                "text/event-stream; charset=utf-8",
                BuildContentOnlySse(),
                options: null,
                providerModel: "zhiyu-mock",
                useOldFiveArg: true);
            var body = JsonNode.Parse(req.Body)?.AsObject() ?? throw new Exception("服务器收到的请求体不是 JSON 对象");
            Assert(ThinkingType(body) == "(missing)" && !body.ContainsKey("tools"), "旧五参入口不应发送 thinking/tools");
            Assert(run.Result.Content == "普通回答。[1]", $"Content={run.Result.Content}");
            Assert(run.Result.Reasoning == "" && run.Result.WebSources.Count == 0 && !run.Result.SearchUsed, "旧五参入口不应产出 DeepSeek 结果");
            Assert(string.Join("", run.Deltas) == run.Result.Content, "旧五参入口 onDelta 拼接与返回值不一致");
        });

        // B6：来源条目缺少 URL 时，非空 sources 仍应判定为搜索已使用
        await CheckAsync("B6 流式 server_tool_event 的 sources 非空但条目无 URL：SearchUsed=true、WebSources 空、正文正常", async () =>
        {
            var (run, _) = await RunAsync(
                "text/event-stream; charset=utf-8",
                BuildNoUrlSourcesSse(),
                new ProviderRequestOptions { DeepThinking = false, WebSearch = true });
            Assert(run.Result.Content == "事件来源回答。", $"Content={run.Result.Content}");
            Assert(run.Result.SearchUsed, "非空 sources（即使条目没有 URL）也应置 SearchUsed=true");
            Assert(run.Result.WebSources.Count == 0, $"WebSources 数量应为 0（无有效 URL），实际 {run.Result.WebSources.Count}");
            Assert(run.Result.Reasoning == "", $"Reasoning={run.Result.Reasoning}");
        });

        // B7–B12：普通文本预设（额外系统指令）与 JSON 对象预设在三协议下的实际请求验证
        await CheckAsync("B7 Claude 流式：普通文本预设合并进 system 字段并保留原系统提示，不进入顶层参数", async () =>
        {
            const string preset = "你是法语翻译助手，只输出法语译文。";
            var (run, req) = await RunProtocolStreamAsync(
                ProviderProtocols.Claude,
                "text/event-stream; charset=utf-8",
                BuildClaudeSse("Bonjour"),
                "/v1",
                "claude-mock",
                preset,
                new List<AiMessage>
                {
                    new() { Role = "system", Content = "sys-probe" },
                    new() { Role = "user", Content = "probe-question" }
                });
            var body = ParseJsonObject(req.Body);
            Assert(req.Method == "POST", $"请求方法=${req.Method}");
            Assert(req.Path == "/v1/messages", $"请求路径=${req.Path}");
            var system = Str(body, "system") ?? "";
            Assert(system == "【API 预设 / 额外系统指令】\n" + preset + "\n\nsys-probe", $"Claude system 不符：{system}");
            Assert(body["messages"] is JsonArray { Count: 1 } claudeMessages && Str(claudeMessages[0], "role") == "user",
                "Claude messages 不应包含 system 或被改写");
            Assert(body["max_tokens"] is JsonValue maxTokens && maxTokens.GetValue<int>() == 4096, "Claude max_tokens 不符");
            Assert(body["stream"] is JsonValue stream && stream.GetValue<bool>(), "Claude stream 非 true");
            Assert(!body.ContainsKey("temperature") && body.Count == 5,
                $"普通文本预设不应进入 Claude 顶层参数（keys={string.Join(",", body.Select(kv => kv.Key))}）");
            Assert(run.Result.Content == "Bonjour", $"Content={run.Result.Content}");
        });

        await CheckAsync("B8 Gemini 流式：普通文本预设合并进 system_instruction 并保留原系统提示，不进入顶层参数", async () =>
        {
            const string preset = "你是严谨的数学老师，请逐步验算。";
            var (run, req) = await RunProtocolStreamAsync(
                ProviderProtocols.Gemini,
                "text/event-stream; charset=utf-8",
                BuildGeminiSse("2"),
                "/v1beta",
                "gemini-mock",
                preset,
                new List<AiMessage>
                {
                    new() { Role = "system", Content = "sys-probe" },
                    new() { Role = "user", Content = "probe-question" }
                });
            var body = ParseJsonObject(req.Body);
            Assert(req.Method == "POST", $"请求方法=${req.Method}");
            Assert(req.Path == "/v1beta/models/gemini-mock:streamGenerateContent?alt=sse&key=probe-key", $"请求路径=${req.Path}");
            var systemText = ReadGeminiSystemInstruction(body);
            Assert(systemText == "【API 预设 / 额外系统指令】\n" + preset + "\n\nsys-probe",
                $"Gemini system_instruction 不符：{systemText}");
            Assert(body["contents"] is JsonArray { Count: 1 } contents && Str(contents[0], "role") == "user",
                "Gemini contents 不应包含 system 或被改写");
            Assert(body.Count == 2, $"普通文本预设不应进入 Gemini 顶层参数（keys={string.Join(",", body.Select(kv => kv.Key))}）");
            Assert(run.Result.Content == "2", $"Content={run.Result.Content}");
        });

        await CheckAsync("B9 TestConnectionAsync 三协议都携带普通文本预设：OpenAI messages[0]/Claude system/Gemini system_instruction 均含预设且保留测试系统提示", async () =>
        {
            const string preset = "测试用额外指令：请只回复连接成功。";
            const string originalSystem = "你是一个连接测试助手，只回复：连接成功";
            var expected = "【API 预设 / 额外系统指令】\n" + preset + "\n\n" + originalSystem;
            const string openAiReply = "{\"choices\":[{\"message\":{\"role\":\"assistant\",\"content\":\"连接成功\"}}]}";
            const string claudeReply = "{\"content\":[{\"type\":\"text\",\"text\":\"连接成功\"}]}";
            const string geminiReply = "{\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"连接成功\"}]}}]}";

            var (openAiResult, openAiReq) = await RunTestConnectionAsync(ProviderProtocols.OpenAi, openAiReply, preset);
            var openAiBody = ParseJsonObject(openAiReq.Body);
            Assert(openAiResult.Success, $"OpenAI TestConnection 失败：{openAiResult.Message}");
            Assert(openAiReq.Path == "/v1/chat/completions", $"OpenAI 测试请求路径=${openAiReq.Path}");
            Assert(openAiBody["messages"] is JsonArray { Count: 2 } openAiMessages
                && Str(openAiMessages[0], "role") == "system" && Str(openAiMessages[0], "content") == expected,
                "OpenAI TestConnection 的预设未注入首条 system 或测试系统提示丢失");
            Assert(!openAiBody.ContainsKey("temperature"), "OpenAI 普通文本预设不应进入请求体顶层");

            var (claudeResult, claudeReq) = await RunTestConnectionAsync(ProviderProtocols.Claude, claudeReply, preset);
            var claudeBody = ParseJsonObject(claudeReq.Body);
            Assert(claudeResult.Success, $"Claude TestConnection 失败：{claudeResult.Message}");
            Assert(claudeReq.Path == "/v1/messages", $"Claude 测试请求路径=${claudeReq.Path}");
            Assert(Str(claudeBody, "system") == expected, "Claude TestConnection 的预设未合并进 system 或测试系统提示丢失");
            Assert(claudeBody["messages"] is JsonArray { Count: 1 }, "Claude TestConnection 的 messages 不应包含 system");

            var (geminiResult, geminiReq) = await RunTestConnectionAsync(ProviderProtocols.Gemini, geminiReply, preset);
            var geminiBody = ParseJsonObject(geminiReq.Body);
            Assert(geminiResult.Success, $"Gemini TestConnection 失败：{geminiResult.Message}");
            Assert(geminiReq.Path == "/v1beta/models/gemini-mock:generateContent?key=probe-key", $"Gemini 测试请求路径=${geminiReq.Path}");
            Assert(ReadGeminiSystemInstruction(geminiBody) == expected,
                $"Gemini TestConnection 的预设未合并进 system_instruction 或测试系统提示丢失：{ReadGeminiSystemInstruction(geminiBody)}");
        });

        await CheckAsync("B10 TestConnectionAsync 三协议仍合并 JSON 对象预设到请求体顶层，且不注入 system", async () =>
        {
            const string originalSystem = "你是一个连接测试助手，只回复：连接成功";
            const string openAiReply = "{\"choices\":[{\"message\":{\"role\":\"assistant\",\"content\":\"连接成功\"}}]}";
            const string claudeReply = "{\"content\":[{\"type\":\"text\",\"text\":\"连接成功\"}]}";
            const string geminiReply = "{\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"连接成功\"}]}}]}";

            var (openAiResult, openAiReq) = await RunTestConnectionAsync(
                ProviderProtocols.OpenAi, openAiReply, "{\"temperature\":0.2}");
            var openAiBody = ParseJsonObject(openAiReq.Body);
            Assert(openAiResult.Success, $"OpenAI TestConnection 失败：{openAiResult.Message}");
            Assert(openAiBody["temperature"] is JsonValue openAiTemp && Math.Abs(openAiTemp.GetValue<double>() - 0.2) < 1e-9,
                "OpenAI TestConnection 未合并 JSON 预设");
            Assert(openAiBody["messages"] is JsonArray { Count: 2 } openAiMessages
                && Str(openAiMessages[0], "content") == originalSystem, "OpenAI JSON 对象预设不应注入 system");

            var (claudeResult, claudeReq) = await RunTestConnectionAsync(
                ProviderProtocols.Claude, claudeReply, "{\"temperature\":0.3,\"top_k\":4}");
            var claudeBody = ParseJsonObject(claudeReq.Body);
            Assert(claudeResult.Success, $"Claude TestConnection 失败：{claudeResult.Message}");
            Assert(claudeBody["temperature"] is JsonValue claudeTemp && Math.Abs(claudeTemp.GetValue<double>() - 0.3) < 1e-9,
                "Claude TestConnection 未合并 temperature");
            Assert(claudeBody["top_k"] is JsonValue topK && topK.GetValue<int>() == 4, "Claude TestConnection 未合并 top_k");
            Assert(Str(claudeBody, "system") == originalSystem, "Claude JSON 对象预设不应注入 system");

            var (geminiResult, geminiReq) = await RunTestConnectionAsync(
                ProviderProtocols.Gemini, geminiReply, "{\"temperature\":0.4,\"topK\":5}");
            var geminiBody = ParseJsonObject(geminiReq.Body);
            Assert(geminiResult.Success, $"Gemini TestConnection 失败：{geminiResult.Message}");
            Assert(geminiBody["temperature"] is JsonValue geminiTemp && Math.Abs(geminiTemp.GetValue<double>() - 0.4) < 1e-9,
                "Gemini TestConnection 未合并 temperature");
            Assert(geminiBody["topK"] is JsonValue geminiTopK && geminiTopK.GetValue<int>() == 5,
                "Gemini TestConnection 未合并 topK");
            Assert(ReadGeminiSystemInstruction(geminiBody) == originalSystem, "Gemini JSON 对象预设不应注入 system_instruction");
        });

        await CheckAsync("B11 OpenAI 流式：无 system 的对话注入普通文本预设为新 system，DeepSeek 开关仍生效且预设不进入顶层", async () =>
        {
            const string preset = "回答时请先复述问题要点，再给出结论。";
            var (run, req) = await RunProtocolStreamAsync(
                ProviderProtocols.OpenAi,
                "text/event-stream; charset=utf-8",
                BuildContentOnlySse(),
                "/v1",
                "deepseek-mock",
                preset,
                new List<AiMessage> { new() { Role = "user", Content = "probe-question" } },
                new ProviderRequestOptions { DeepThinking = false, WebSearch = false });
            var body = ParseJsonObject(req.Body);
            Assert(req.Path == "/v1/chat/completions", $"请求路径=${req.Path}");
            var messages = body["messages"] as JsonArray ?? throw new Exception("请求体缺少 messages 数组");
            Assert(messages.Count == 2, "应新增一条 system 消息");
            Assert(Str(messages[0], "role") == "system" && Str(messages[0], "content") == "【API 预设 / 额外系统指令】\n" + preset,
                "新 system 内容/位置不符");
            Assert(Str(messages[1], "role") == "user" && Str(messages[1], "content") == "probe-question", "原 user 消息被改动");
            Assert(ThinkingType(body) == "disabled" && !body.ContainsKey("tools"), "DeepSeek 关闭开关未生效");
            Assert(body.Count == 4, $"普通文本预设不应进入请求体顶层（keys={string.Join(",", body.Select(kv => kv.Key))}）");
            Assert(run.Result.Content == "普通回答。[1]", $"Content={run.Result.Content}");
        });

        await CheckAsync("B12 Claude/Gemini 流式：JSON 对象预设合并进请求体顶层，system/system_instruction 保持原样", async () =>
        {
            var (claudeRun, claudeReq) = await RunProtocolStreamAsync(
                ProviderProtocols.Claude,
                "text/event-stream; charset=utf-8",
                BuildClaudeSse("ok"),
                "/v1",
                "claude-mock",
                "{\"temperature\":0.4,\"top_k\":5}",
                new List<AiMessage>
                {
                    new() { Role = "system", Content = "sys-probe" },
                    new() { Role = "user", Content = "probe-question" }
                });
            var claudeBody = ParseJsonObject(claudeReq.Body);
            Assert(claudeBody["temperature"] is JsonValue claudeTemp && Math.Abs(claudeTemp.GetValue<double>() - 0.4) < 1e-9,
                "Claude 未合并 temperature");
            Assert(claudeBody["top_k"] is JsonValue topK && topK.GetValue<int>() == 5, "Claude 未合并 top_k");
            Assert(Str(claudeBody, "system") == "sys-probe", "Claude JSON 对象预设不应注入 system");
            Assert(claudeRun.Result.Content == "ok", $"Claude Content={claudeRun.Result.Content}");

            var (geminiRun, geminiReq) = await RunProtocolStreamAsync(
                ProviderProtocols.Gemini,
                "text/event-stream; charset=utf-8",
                BuildGeminiSse("ok"),
                "/v1beta",
                "gemini-mock",
                "{\"temperature\":0.5,\"topK\":6}",
                new List<AiMessage>
                {
                    new() { Role = "system", Content = "sys-probe" },
                    new() { Role = "user", Content = "probe-question" }
                });
            var geminiBody = ParseJsonObject(geminiReq.Body);
            Assert(geminiBody["temperature"] is JsonValue geminiTemp && Math.Abs(geminiTemp.GetValue<double>() - 0.5) < 1e-9,
                "Gemini 未合并 temperature");
            Assert(geminiBody["topK"] is JsonValue geminiTopK && geminiTopK.GetValue<int>() == 6, "Gemini 未合并 topK");
            Assert(ReadGeminiSystemInstruction(geminiBody) == "sys-probe", "Gemini JSON 对象预设不应注入 system_instruction");
            Assert(geminiRun.Result.Content == "ok", $"Gemini Content={geminiRun.Result.Content}");
        });

        return (pass, fail, failures);
    }

    private static async Task<(StreamRun Run, CapturedRequest Request)> RunAsync(
        string responseContentType,
        string responseBody,
        ProviderRequestOptions? options,
        string providerModel = "deepseek-mock",
        string preset = "",
        bool useOldFiveArg = false)
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var captured = new CapturedRequest();
        var serverTask = Task.Run(async () =>
        {
            using var client = await listener.AcceptTcpClientAsync();
            using var network = client.GetStream();
            captured = await ReadRequestAsync(network);
            var bodyBytes = Encoding.UTF8.GetBytes(responseBody);
            var head = "HTTP/1.1 200 OK\r\n"
                + "Content-Type: " + responseContentType + "\r\n"
                + "Content-Length: " + bodyBytes.Length + "\r\n"
                + "Cache-Control: no-cache\r\n"
                + "Connection: close\r\n\r\n";
            await network.WriteAsync(Encoding.UTF8.GetBytes(head));
            await network.WriteAsync(bodyBytes);
            await network.FlushAsync();
        });
        try
        {
            var service = new AiChatService();
            var provider = new AiProvider
            {
                Kind = ProviderProtocols.OpenAi,
                BaseUrl = $"http://127.0.0.1:{port}/v1",
                Model = providerModel,
                Vendor = ProviderVendors.Auto,
                ApiPreset = preset
            };
            var messages = new List<AiMessage> { new() { Role = "user", Content = "probe-question" } };
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var run = new StreamRun();
            if (useOldFiveArg)
            {
                var text = await service.StreamChatAsync(provider, "probe-key", messages,
                    delta => { run.Deltas.Add(delta); return Task.CompletedTask; }, cts.Token);
                run.Result.Content = text;
            }
            else
            {
                run.Result = await service.StreamChatAsync(provider, "probe-key", messages,
                    delta => { run.Deltas.Add(delta); return Task.CompletedTask; },
                    options,
                    reasoning => { run.Reasonings.Add(reasoning); return Task.CompletedTask; },
                    cts.Token);
            }
            await serverTask.WaitAsync(TimeSpan.FromSeconds(5));
            return (run, captured);
        }
        finally
        {
            listener.Stop();
        }
    }

    /// <summary>按指定协议启动本机回环服务器并调用流式对话，返回实际收到的请求。</summary>
    private static async Task<(StreamRun Run, CapturedRequest Request)> RunProtocolStreamAsync(
        string kind,
        string responseContentType,
        string responseBody,
        string baseUrlSuffix,
        string model,
        string preset,
        IReadOnlyList<AiMessage> messages,
        ProviderRequestOptions? options = null)
    {
        return await RunWithLoopbackAsync(responseContentType, responseBody, async (service, port, ct) =>
        {
            var provider = new AiProvider
            {
                Kind = kind,
                BaseUrl = $"http://127.0.0.1:{port}{baseUrlSuffix}",
                Model = model,
                ApiPreset = preset
            };
            var run = new StreamRun();
            run.Result = await service.StreamChatAsync(provider, "probe-key", messages,
                delta => { run.Deltas.Add(delta); return Task.CompletedTask; },
                options,
                reasoning => { run.Reasonings.Add(reasoning); return Task.CompletedTask; },
                ct);
            return run;
        });
    }

    /// <summary>按指定协议启动本机回环服务器并调用 TestConnectionAsync，返回测试结果与实际收到的请求。</summary>
    private static async Task<(AiTestResult Result, CapturedRequest Request)> RunTestConnectionAsync(
        string kind,
        string responseJson,
        string preset)
    {
        return await RunWithLoopbackAsync("application/json; charset=utf-8", responseJson, async (service, port, ct) =>
        {
            var baseUrl = kind switch
            {
                ProviderProtocols.Claude => $"http://127.0.0.1:{port}/v1",
                ProviderProtocols.Gemini => $"http://127.0.0.1:{port}/v1beta",
                _ => $"http://127.0.0.1:{port}/v1"
            };
            var model = kind switch
            {
                ProviderProtocols.Claude => "claude-mock",
                ProviderProtocols.Gemini => "gemini-mock",
                _ => "zhiyu-mock"
            };
            var provider = new AiProvider
            {
                Kind = kind,
                BaseUrl = baseUrl,
                Model = model,
                Vendor = ProviderVendors.Generic,
                ApiPreset = preset
            };
            return await service.TestConnectionAsync(provider, "probe-key", ct);
        });
    }

    /// <summary>启动只监听本机回环、只接受一次请求的 TCP 服务器，返回回调结果与捕获的请求。</summary>
    private static async Task<(T Result, CapturedRequest Request)> RunWithLoopbackAsync<T>(
        string responseContentType,
        string responseBody,
        Func<AiChatService, int, CancellationToken, Task<T>> callAsync)
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var captured = new CapturedRequest();
        var serverTask = Task.Run(async () =>
        {
            using var client = await listener.AcceptTcpClientAsync();
            using var network = client.GetStream();
            captured = await ReadRequestAsync(network);
            var bodyBytes = Encoding.UTF8.GetBytes(responseBody);
            var head = "HTTP/1.1 200 OK\r\n"
                + "Content-Type: " + responseContentType + "\r\n"
                + "Content-Length: " + bodyBytes.Length + "\r\n"
                + "Cache-Control: no-cache\r\n"
                + "Connection: close\r\n\r\n";
            await network.WriteAsync(Encoding.UTF8.GetBytes(head));
            await network.WriteAsync(bodyBytes);
            await network.FlushAsync();
        });
        try
        {
            var service = new AiChatService();
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var result = await callAsync(service, port, cts.Token);
            await serverTask.WaitAsync(TimeSpan.FromSeconds(5));
            return (result, captured);
        }
        finally
        {
            listener.Stop();
        }
    }

    private static JsonObject ParseJsonObject(string json) =>
        JsonNode.Parse(json)?.AsObject() ?? throw new Exception("服务器收到的请求体不是 JSON 对象");

    private static string ReadGeminiSystemInstruction(JsonObject body)
    {
        if (body["system_instruction"] is not JsonObject instruction
            || instruction["parts"] is not JsonArray parts
            || parts.Count == 0
            || parts[0] is not JsonObject part) return "";
        return Str(part, "text") ?? "";
    }

    private static async Task<CapturedRequest> ReadRequestAsync(NetworkStream network)
    {
        var header = new List<byte>();
        var one = new byte[1];
        while (true)
        {
            var n = await network.ReadAsync(one.AsMemory(0, 1));
            if (n == 0) break;
            header.Add(one[0]);
            if (header.Count >= 4
                && header[^4] == 13 && header[^3] == 10 && header[^2] == 13 && header[^1] == 10) break;
        }
        var headText = Encoding.ASCII.GetString(header.ToArray());
        var lines = headText.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        var request = new CapturedRequest();
        var firstLine = lines.Length > 0 ? lines[0].Split(' ') : [];
        request.Method = firstLine.Length > 0 ? firstLine[0] : "";
        request.Path = firstLine.Length > 1 ? firstLine[1] : "";
        foreach (var line in lines.Skip(1))
        {
            var colon = line.IndexOf(':');
            if (colon <= 0) continue;
            request.Headers[line[..colon].Trim()] = line[(colon + 1)..].Trim();
        }
        var contentLength = 0;
        if (request.Headers.TryGetValue("Content-Length", out var lengthText)) int.TryParse(lengthText, out contentLength);
        var body = new byte[contentLength];
        var read = 0;
        while (read < contentLength)
        {
            var n = await network.ReadAsync(body.AsMemory(read, contentLength - read));
            if (n == 0) break;
            read += n;
        }
        request.Body = Encoding.UTF8.GetString(body, 0, read);
        return request;
    }

    // ---------- 与 tools/mock-openai-server.js 相同形状的测试响应 ----------

    private static JsonArray BuildSources() => new()
    {
        new JsonObject
        {
            ["type"] = "url",
            ["url"] = "https://example.com/zhiyu-search",
            ["title"] = "知屿测试联网来源",
            ["snippet"] = "知屿 Mock 搜索来源一摘要",
            ["site_name"] = "Example"
        },
        new JsonObject
        {
            ["type"] = "url",
            ["url"] = "https://example.com/zhiyu-search-2",
            ["title"] = "知屿测试联网来源 2",
            ["snippet"] = "知屿 Mock 搜索来源二摘要",
            ["site_name"] = "Example"
        }
    };

    private static JsonObject BuildSearchCall(JsonArray? sources)
    {
        var call = new JsonObject
        {
            ["index"] = 0,
            ["id"] = "srvtoolu_mock_00_search",
            ["type"] = "deepseek_web_search",
            ["kind"] = "search",
            ["action"] = new JsonObject
            {
                ["type"] = "search",
                ["queries"] = new JsonArray { "知屿 Mock 联网搜索" }
            },
            ["status"] = sources is null ? "in_progress" : "completed"
        };
        // JsonNode 只能有一个父节点：同一份来源会同时用于 call_completed 与最终 server_tool_calls，必须克隆。
        if (sources is not null) call["sources"] = sources.DeepClone();
        return call;
    }

    private static JsonObject BuildChunk(JsonObject delta, string? finishReason = null, JsonObject? choiceExtra = null)
    {
        var choice = new JsonObject
        {
            ["index"] = 0,
            ["delta"] = delta,
            ["finish_reason"] = finishReason is null ? null : JsonValue.Create(finishReason)
        };
        if (choiceExtra is not null)
        {
            foreach (var pair in choiceExtra) choice[pair.Key] = pair.Value?.DeepClone();
        }
        return new JsonObject
        {
            ["id"] = "chatcmpl-mock",
            ["object"] = "chat.completion.chunk",
            ["created"] = 1700000000,
            ["model"] = "deepseek-mock",
            ["choices"] = new JsonArray { choice }
        };
    }

    private static void AppendChunk(StringBuilder builder, JsonObject chunk) =>
        builder.Append("data: ").Append(chunk.ToJsonString()).Append("\n\n");

    private static string BuildRichSse()
    {
        const string reasoning = "先检查资料，再结合联网来源作答。";
        var sources = BuildSources();
        var builder = new StringBuilder();
        AppendChunk(builder, BuildChunk(new JsonObject { ["reasoning_content"] = "先检查资料，" }));
        AppendChunk(builder, BuildChunk(new JsonObject { ["reasoning_content"] = "再结合联网来源作答。" }));
        AppendChunk(builder, BuildChunk(new JsonObject(),
            choiceExtra: new JsonObject
            {
                ["server_tool_event"] = new JsonObject
                {
                    ["type"] = "call_started",
                    ["step"] = 0,
                    ["call"] = BuildSearchCall(null)
                }
            }));
        AppendChunk(builder, BuildChunk(new JsonObject(),
            choiceExtra: new JsonObject
            {
                ["server_tool_event"] = new JsonObject
                {
                    ["type"] = "call_completed",
                    ["step"] = 0,
                    ["call"] = BuildSearchCall(sources)
                }
            }));
        AppendChunk(builder, BuildChunk(new JsonObject { ["content"] = "搜索后的" }));
        AppendChunk(builder, BuildChunk(new JsonObject { ["content"] = "回答正文。[1]" }));
        var finalDelta = new JsonObject
        {
            ["server_tool_calls"] = new JsonArray
            {
                new JsonObject
                {
                    ["index"] = 0,
                    ["reasoning_content"] = reasoning,
                    ["calls"] = new JsonArray { BuildSearchCall(sources) }
                }
            },
            ["annotations"] = new JsonArray
            {
                new JsonObject
                {
                    ["type"] = "url_citation",
                    ["url_citation"] = new JsonObject
                    {
                        ["url"] = "https://example.com/zhiyu-search",
                        ["title"] = "知屿测试联网来源",
                        ["start_index"] = 12,
                        ["end_index"] = 15
                    }
                }
            }
        };
        AppendChunk(builder, BuildChunk(finalDelta, "stop"));
        builder.Append("data: [DONE]\n\n");
        return builder.ToString();
    }

    private static string BuildContentOnlySse()
    {
        var builder = new StringBuilder();
        AppendChunk(builder, BuildChunk(new JsonObject { ["content"] = "普通" }));
        AppendChunk(builder, BuildChunk(new JsonObject { ["content"] = "回答。[1]" }));
        AppendChunk(builder, BuildChunk(new JsonObject(), "stop"));
        builder.Append("data: [DONE]\n\n");
        return builder.ToString();
    }

    /// <summary>与 Claude Messages 流式响应形状一致的 SSE（content_block_delta.text）。</summary>
    private static string BuildClaudeSse(params string[] texts)
    {
        var builder = new StringBuilder();
        builder.Append("event: message_start\ndata: ")
            .Append(new JsonObject
            {
                ["type"] = "message_start",
                ["message"] = new JsonObject
                {
                    ["id"] = "msg_mock",
                    ["type"] = "message",
                    ["role"] = "assistant",
                    ["content"] = new JsonArray()
                }
            }.ToJsonString())
            .Append("\n\n");
        foreach (var text in texts)
        {
            builder.Append("event: content_block_delta\ndata: ")
                .Append(new JsonObject
                {
                    ["type"] = "content_block_delta",
                    ["index"] = 0,
                    ["delta"] = new JsonObject { ["type"] = "text_delta", ["text"] = text }
                }.ToJsonString())
                .Append("\n\n");
        }
        builder.Append("event: message_stop\ndata: {\"type\":\"message_stop\"}\n\n");
        builder.Append("data: [DONE]\n\n");
        return builder.ToString();
    }

    /// <summary>与 Gemini streamGenerateContent 流式响应形状一致的 SSE（candidates[0].content.parts[0].text）。</summary>
    private static string BuildGeminiSse(params string[] texts)
    {
        var builder = new StringBuilder();
        foreach (var text in texts)
        {
            builder.Append("data: ")
                .Append(new JsonObject
                {
                    ["candidates"] = new JsonArray
                    {
                        new JsonObject
                        {
                            ["content"] = new JsonObject
                            {
                                ["role"] = "model",
                                ["parts"] = new JsonArray { new JsonObject { ["text"] = text } }
                            }
                        }
                    }
                }.ToJsonString())
                .Append("\n\n");
        }
        builder.Append("data: [DONE]\n\n");
        return builder.ToString();
    }

    private static string BuildSearchOnlySse()
    {
        var sources = BuildSources();
        var builder = new StringBuilder();
        AppendChunk(builder, BuildChunk(new JsonObject(),
            choiceExtra: new JsonObject
            {
                ["server_tool_event"] = new JsonObject
                {
                    ["type"] = "call_started",
                    ["step"] = 0,
                    ["call"] = BuildSearchCall(null)
                }
            }));
        AppendChunk(builder, BuildChunk(new JsonObject(),
            choiceExtra: new JsonObject
            {
                ["server_tool_event"] = new JsonObject
                {
                    ["type"] = "call_completed",
                    ["step"] = 0,
                    ["call"] = BuildSearchCall(sources)
                }
            }));
        AppendChunk(builder, BuildChunk(new JsonObject { ["content"] = "仅搜索回答。[1]" }));
        var finalDelta = new JsonObject
        {
            ["server_tool_calls"] = new JsonArray
            {
                new JsonObject
                {
                    ["index"] = 0,
                    ["calls"] = new JsonArray { BuildSearchCall(sources) }
                }
            },
            ["annotations"] = new JsonArray
            {
                new JsonObject
                {
                    ["type"] = "url_citation",
                    ["url_citation"] = new JsonObject
                    {
                        ["url"] = "https://example.com/zhiyu-search",
                        ["title"] = "知屿测试联网来源",
                        ["start_index"] = 7,
                        ["end_index"] = 10
                    }
                }
            }
        };
        AppendChunk(builder, BuildChunk(finalDelta, "stop"));
        builder.Append("data: [DONE]\n\n");
        return builder.ToString();
    }

    private static string BuildNonStreamJson()
    {
        var sources = BuildSources();
        var message = new JsonObject
        {
            ["role"] = "assistant",
            ["reasoning_content"] = "非流式思考。",
            ["content"] = "非流式正文。[1]",
            ["annotations"] = new JsonArray
            {
                new JsonObject
                {
                    ["type"] = "url_citation",
                    ["url_citation"] = new JsonObject
                    {
                        ["url"] = "https://example.com/zhiyu-search",
                        ["title"] = "知屿测试联网来源",
                        ["start_index"] = 6,
                        ["end_index"] = 9
                    }
                }
            },
            ["server_tool_calls"] = new JsonArray
            {
                new JsonObject
                {
                    ["index"] = 0,
                    ["reasoning_content"] = "非流式思考。",
                    ["calls"] = new JsonArray { BuildSearchCall(sources) }
                }
            }
        };
        var root = new JsonObject
        {
            ["id"] = "chatcmpl-mock",
            ["object"] = "chat.completion",
            ["created"] = 1700000000,
            ["model"] = "deepseek-mock",
            ["choices"] = new JsonArray
            {
                new JsonObject
                {
                    ["index"] = 0,
                    ["message"] = message,
                    ["finish_reason"] = "stop"
                }
            }
        };
        return root.ToJsonString();
    }

    private static string BuildNoUrlSourcesSse()
    {
        var noUrlSources = new JsonArray
        {
            new JsonObject
            {
                ["type"] = "url",
                ["title"] = "缺少 URL 的来源",
                ["snippet"] = "仅展示字段",
                ["site_name"] = "Example"
            }
        };
        var builder = new StringBuilder();
        AppendChunk(builder, BuildChunk(new JsonObject(),
            choiceExtra: new JsonObject
            {
                ["server_tool_event"] = new JsonObject
                {
                    ["type"] = "call_started",
                    ["step"] = 0,
                    ["call"] = BuildSearchCall(null)
                }
            }));
        AppendChunk(builder, BuildChunk(new JsonObject(),
            choiceExtra: new JsonObject
            {
                ["server_tool_event"] = new JsonObject
                {
                    ["type"] = "call_completed",
                    ["step"] = 0,
                    ["call"] = BuildSearchCall(noUrlSources)
                }
            }));
        AppendChunk(builder, BuildChunk(new JsonObject { ["content"] = "事件来源回答。" }));
        AppendChunk(builder, BuildChunk(new JsonObject(), "stop"));
        builder.Append("data: [DONE]\n\n");
        return builder.ToString();
    }

    // ---------- 本地断言辅助 ----------

    private static string? Str(JsonNode? obj, string key) =>
        obj is JsonObject root && root.TryGetPropertyValue(key, out var node)
        && node is JsonValue value && value.TryGetValue<string>(out var text)
            ? text : null;

    private static string ThinkingType(JsonNode? root)
    {
        if (root is not JsonObject obj || obj["thinking"] is not JsonObject thinking) return "(missing)";
        return Str(thinking, "type") ?? "(no-type)";
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
