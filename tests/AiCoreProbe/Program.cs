using System.Text;
using System.Text.Json.Nodes;
using ZhiYu.Models;
using ZhiYu.Services;

// 知屿 AI 核心探针（只读引用 app/ZhiYu/Models/Models.cs 与 Services/AiChatService.cs，不复制源码）。
// 覆盖：Chat Completions 请求体（DeepSeek thinking/tools）、预设校验与合并、核心字段保护、
// 多模态/思考历史回传、供应商开关。全部为本地静态构造，不访问外部网络，不读取真实 Key。
Console.OutputEncoding = Encoding.UTF8;

var pass = 0;
var fail = 0;
var failures = new List<string>();

void Check(string name, Action body)
{
    try
    {
        body();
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

Console.WriteLine("# AI 核心请求体与预设探针（离线，不调用真实模型）");

// ---------- A1–A6：BuildPayload 基础与 DeepSeek 开关 ----------

Check("A1 旧三参 BuildPayload：基础 model/messages/stream 不变且不附加 DeepSeek 字段", () =>
{
    var root = ParsePayload(AiChatService.BuildPayload("zhiyu-mock", BaseMessages(), true));
    AssertTrue(Str(root, "model") == "zhiyu-mock", "model 未保留");
    AssertTrue(root["stream"] is JsonValue streamValue && streamValue.GetValue<bool>(), "stream 非 true");
    AssertTrue(root["messages"] is JsonArray { Count: 2 }, "messages 数量非 2");
    var user = MessagesOf(root)[1] ?? throw new Exception("请求体缺少 user 消息");
    AssertTrue(Str(user, "role") == "user" && Str(user, "content") == "user-question", "user 消息结构变化");
    AssertTrue(!root.ContainsKey("thinking") && !root.ContainsKey("tools"), "旧三参入口不应附加 thinking/tools");
});

Check("A2 DeepSeek 开关全开：thinking=enabled，tools 仅含 deepseek_web_search", () =>
{
    var root = ParsePayload(AiChatService.BuildPayload(
        "deepseek-mock", BaseMessages(), true, preset: null,
        options: new ProviderRequestOptions { DeepThinking = true, WebSearch = true }));
    AssertTrue(ThinkingType(root) == "enabled", $"thinking.type={ThinkingType(root)}");
    AssertTrue(ToolCount(root) == 1 && HasWebSearchTool(root), "tools 应仅包含一个 deepseek_web_search");
    AssertTrue(!root.ContainsKey("tool_choice"), "不应附加 tool_choice");
    AssertTrue(!root.ContainsKey("server_tool_calls") && !root.ContainsKey("annotations"), "请求体不应带响应侧字段");
    AssertTrue(Str(root, "model") == "deepseek-mock", "model 被改动");
    AssertTrue(root["messages"] is JsonArray { Count: 2 }, "messages 被改动");
});

Check("A3 DeepSeek 仅开深度思考：thinking=enabled，不声明 tools", () =>
{
    var root = ParsePayload(AiChatService.BuildPayload(
        "deepseek-mock", BaseMessages(), false, preset: null,
        options: new ProviderRequestOptions { DeepThinking = true, WebSearch = false }));
    AssertTrue(ThinkingType(root) == "enabled", $"thinking.type={ThinkingType(root)}");
    AssertTrue(!root.ContainsKey("tools"), "未开搜索时不应声明 tools");
    AssertTrue(root["stream"] is JsonValue sv && !sv.GetValue<bool>(), "stream 非 false");
});

Check("A4 DeepSeek 仅开联网搜索：thinking=disabled，tools 含 deepseek_web_search", () =>
{
    var root = ParsePayload(AiChatService.BuildPayload(
        "deepseek-mock", BaseMessages(), true, preset: null,
        options: new ProviderRequestOptions { DeepThinking = false, WebSearch = true }));
    AssertTrue(ThinkingType(root) == "disabled", $"thinking.type={ThinkingType(root)}");
    AssertTrue(ToolCount(root) == 1 && HasWebSearchTool(root), "tools 应仅包含一个 deepseek_web_search");
});

Check("A5 DeepSeek 开关全关：thinking=disabled，不声明 tools", () =>
{
    var root = ParsePayload(AiChatService.BuildPayload(
        "deepseek-mock", BaseMessages(), true, preset: null,
        options: new ProviderRequestOptions { DeepThinking = false, WebSearch = false }));
    AssertTrue(ThinkingType(root) == "disabled", $"thinking.type={ThinkingType(root)}");
    AssertTrue(!root.ContainsKey("tools"), "关闭搜索时不应声明 tools");
});

Check("A6 options=null 时不自动添加 thinking/tools（普通模型与 deepseek-mock 一致）", () =>
{
    foreach (var model in new[] { "zhiyu-mock", "deepseek-mock" })
    {
        var root = ParsePayload(AiChatService.BuildPayload(model, BaseMessages(), true, preset: null, options: null));
        AssertTrue(!root.ContainsKey("thinking"), $"{model} options=null 时不应添加 thinking");
        AssertTrue(!root.ContainsKey("tools"), $"{model} options=null 时不应添加 tools");
        AssertTrue(Str(root, "model") == model, $"{model} model 被改动");
    }
});

// ---------- A7–A10：预设合并与核心字段保护 ----------

Check("A7 预设合并：补充参数保留，options 覆盖预设 thinking 并清理搜索工具", () =>
{
    const string preset = "{\"temperature\":0.6,\"top_p\":0.9,\"max_tokens\":512,\"custom_flag\":true,"
        + "\"nested\":{\"a\":1,\"b\":[1,2,3]},\"thinking\":{\"type\":\"disabled\"},"
        + "\"tools\":[{\"type\":\"deepseek_web_search\"}],\"model\":\"evil\",\"stream\":false}";
    var root = ParsePayload(AiChatService.BuildPayload(
        "deepseek-mock", BaseMessages(), true, preset,
        new ProviderRequestOptions { DeepThinking = true, WebSearch = false }));
    AssertTrue(ThinkingType(root) == "enabled", $"options 未覆盖预设 thinking.type={ThinkingType(root)}");
    AssertTrue(!root.ContainsKey("tools"), "关闭搜索后应移除预设中的 deepseek_web_search 且不残留空 tools");
    AssertTrue(Num(root, "temperature") is double t && Math.Abs(t - 0.6) < 1e-9, "temperature 预设未保留");
    AssertTrue(Num(root, "top_p") is double p && Math.Abs(p - 0.9) < 1e-9, "top_p 预设未保留");
    AssertTrue(root["max_tokens"] is JsonValue mt && mt.GetValue<int>() == 512, "max_tokens 预设未保留");
    AssertTrue(root["custom_flag"] is JsonValue cf && cf.GetValue<bool>(), "custom_flag 预设未保留");
    AssertTrue(root["nested"] is JsonObject nested && nested["a"] is JsonValue a && a.GetValue<int>() == 1
        && JsonNode.DeepEquals(nested["b"], JsonNode.Parse("[1,2,3]")), "nested 预设未保留");
    AssertTrue(Str(root, "model") == "deepseek-mock", "预设覆盖了 model");
    AssertTrue(root["stream"] is JsonValue sv && sv.GetValue<bool>(), "预设覆盖了 stream");
    AssertTrue(root["messages"] is JsonArray { Count: 2 }, "预设覆盖了 messages");
});

Check("A8 预设中的普通 tools：开启搜索时整体替换为仅 deepseek_web_search", () =>
{
    const string preset = "{\"tools\":[{\"type\":\"function\",\"function\":{\"name\":\"calc\",\"parameters\":{\"type\":\"object\"}}}]}";
    var root = ParsePayload(AiChatService.BuildPayload(
        "deepseek-mock", BaseMessages(), true, preset,
        new ProviderRequestOptions { DeepThinking = true, WebSearch = true }));
    AssertTrue(ToolCount(root) == 1 && HasWebSearchTool(root), "开启搜索后 tools 应仅剩 deepseek_web_search");
    AssertTrue(!HasFunctionTool(root, "calc"), "开启搜索后不应与 function 工具混用");
});

Check("A9 预设中同时有 function 与 deepseek_web_search：关闭搜索时只移除后者，thinking 设为 disabled", () =>
{
    const string preset = "{\"thinking\":{\"type\":\"enabled\"},\"tools\":["
        + "{\"type\":\"deepseek_web_search\"},"
        + "{\"type\":\"function\",\"function\":{\"name\":\"calc\"}}]}";
    var root = ParsePayload(AiChatService.BuildPayload(
        "deepseek-mock", BaseMessages(), true, preset,
        new ProviderRequestOptions { DeepThinking = false, WebSearch = false }));
    AssertTrue(ThinkingType(root) == "disabled", $"options 未覆盖预设 thinking.type={ThinkingType(root)}");
    AssertTrue(ToolCount(root) == 1 && HasFunctionTool(root, "calc"), "关闭搜索后应保留普通 function 工具");
    AssertTrue(!HasWebSearchTool(root), "关闭搜索后仍残留 deepseek_web_search");
});

Check("A10 预设禁止覆盖 model/messages/stream，非核心参数仍可补充（旧签名同样生效）", () =>
{
    const string preset = "{\"model\":\"evil\",\"messages\":[{\"role\":\"user\",\"content\":\"hacked\"}],"
        + "\"stream\":false,\"max_tokens\":64}";
    var root = ParsePayload(AiChatService.BuildPayload("deepseek-mock", BaseMessages(), true, preset));
    AssertTrue(Str(root, "model") == "deepseek-mock", "model 被预设覆盖");
    AssertTrue(root["stream"] is JsonValue sv && sv.GetValue<bool>(), "stream 被预设覆盖");
    var messages = MessagesOf(root);
    AssertTrue(messages.Count == 2, $"messages 被预设覆盖（count={messages.Count}）");
    AssertTrue(Str(messages[0], "content") == "sys-prompt" && Str(messages[1], "content") == "user-question", "messages 内容被预设覆盖");
    AssertTrue(root["max_tokens"] is JsonValue mt && mt.GetValue<int>() == 64, "非核心预设 max_tokens 未合并");
});

// ---------- A11–A17：预设校验、历史思考、多模态与类型保真 ----------

Check("A11 预设顶层禁止 api_key/apiKey/key/authorization/headers（忽略大小写），BuildPayload 拒绝合并", () =>
{
    foreach (var key in new[] { "api_key", "apiKey", "API_KEY", "key", "Key", "authorization", "Authorization", "headers", "Headers" })
    {
        var preset = new JsonObject { [key] = "x" }.ToJsonString();
        AssertTrue(!AiChatService.TryValidatePreset(preset, out var error), $"{key} 应被拒绝");
        AssertTrue(!string.IsNullOrWhiteSpace(error), $"{key} 被拒绝时缺少 error");
        Throws<AiException>(
            () => AiChatService.BuildPayload("deepseek-mock", BaseMessages(), true, preset, new ProviderRequestOptions { DeepThinking = true }),
            $"{key} 预设应使 BuildPayload 抛出 AiException");
    }
});

Check("A12 TryValidatePreset：空值/合法对象/普通文本通过；以 { 开头的坏 JSON/重复键/超长拒绝", () =>
{
    foreach (var ok in new string?[]
    {
        null, "", "   ", "{}", "{\"temperature\":0.7}", "{\"nested\":{\"x\":[1,2,3]},\"flag\":true}",
        "你是严谨的理科老师，请用中文分步作答。",
        "回答前先列出已知条件，再给出结论。\n不要编造不存在的公式。",
        // 非 { 开头的数组/标量等文本统一按普通文本处理（作为额外系统指令发送，不参与请求体合并）。
        "[]", "[1,2,3]", "[1, 2, 3", "\"text\"", "123", "true", "null",
        "请在所有回答末尾给出一个 JSON 示例：{\"ok\":true}",
        "http://localhost/not-a-request 只是普通文本里的网址示例",
        "api_key / apiKey / authorization / headers 这些词出现在普通文本里不应被拦截"
    })
    {
        AssertTrue(AiChatService.TryValidatePreset(ok, out var okError) && okError == "", $"合法预设被拒绝：{ok ?? "(null)"} error={okError}");
    }
    foreach (var bad in new[]
    {
        "{not json", "{ \"temperature\": 0.7", "{\"a\":1} trailing", "{\"a\":1,\"a\":2}",
        "{\"nested\":{\"a\":1,\"a\":2}}", "{\"a\":1,\"nested\":{\"b\":2,\"b\":3}}"
    })
    {
        AssertTrue(!AiChatService.TryValidatePreset(bad, out var badError) && badError.Length > 0, $"非法预设未被拒绝或无错误信息：{bad}");
    }
    var tooLong = "{\"x\":\"" + new string('a', AiChatService.MaxPresetLength) + "\"}";
    AssertTrue(tooLong.Length > AiChatService.MaxPresetLength, "构造的超长预设未超过上限");
    AssertTrue(!AiChatService.TryValidatePreset(tooLong, out var longError) && longError.Length > 0, "超长预设未被拒绝");
    Throws<AiException>(
        () => AiChatService.BuildPayload("deepseek-mock", BaseMessages(), true, "{\"nested\":{\"a\":1,\"a\":2}}", null),
        "嵌套重复键预设应使 BuildPayload 抛出 AiException");
    AssertTrue(AiChatService.MaxPresetLength == 8000, $"MaxPresetLength={AiChatService.MaxPresetLength}");
    AssertTrue(AiChatService.NormalizePreset("  {\"a\":1}  ") == "{\"a\":1}", "NormalizePreset 未去除首尾空白");
    AssertTrue(AiChatService.NormalizePreset(null) == "", "NormalizePreset(null) 应为空串");
});

Check("A13 options=null 时保留预设中的 thinking/tools，不做清理", () =>
{
    const string preset = "{\"thinking\":{\"type\":\"disabled\"},\"tools\":["
        + "{\"type\":\"deepseek_web_search\"},"
        + "{\"type\":\"function\",\"function\":{\"name\":\"calc\"}}]}";
    var root = ParsePayload(AiChatService.BuildPayload("deepseek-mock", BaseMessages(), true, preset, options: null));
    AssertTrue(ThinkingType(root) == "disabled", $"thinking.type={ThinkingType(root)}");
    AssertTrue(ToolCount(root) == 2 && HasWebSearchTool(root) && HasFunctionTool(root, "calc"), "预设 tools 不应被改动");
});

Check("A14 BuildOpenAiPayload：仅 DeepSeek + OpenAI 兼容发送 thinking/tools，其它服务商忽略开关但保留预设", () =>
{
    var options = new ProviderRequestOptions { DeepThinking = true, WebSearch = true };
    const string preset = "{\"temperature\":0.3}";
    var dsAuto = new AiProvider
    {
        Kind = ProviderProtocols.OpenAi, BaseUrl = "https://api.deepseek.com", Model = "deepseek-flash",
        Vendor = ProviderVendors.Auto, ApiPreset = preset
    };
    var r1 = ParsePayload(AiChatService.BuildOpenAiPayload(dsAuto, BaseMessages(), true, options));
    AssertTrue(ThinkingType(r1) == "enabled" && HasWebSearchTool(r1), "官方地址 + deepseek 模型未发送扩展字段");
    AssertTrue(Num(r1, "temperature") is double t1 && Math.Abs(t1 - 0.3) < 1e-9, "DeepSeek 预设未合并");

    var dsVendor = new AiProvider
    {
        Kind = ProviderProtocols.OpenAi, BaseUrl = "http://127.0.0.1:8787/v1", Model = "my-model",
        Name = "自定义", Vendor = ProviderVendors.DeepSeek, ApiPreset = preset
    };
    var r2 = ParsePayload(AiChatService.BuildOpenAiPayload(dsVendor, BaseMessages(), true, options));
    AssertTrue(ThinkingType(r2) == "enabled" && HasWebSearchTool(r2), "显式 Vendor=deepseek 未发送扩展字段");
    AssertTrue(Num(r2, "temperature") is double t2 && Math.Abs(t2 - 0.3) < 1e-9, "显式 DeepSeek 预设未合并");

    var generic = new AiProvider
    {
        Kind = ProviderProtocols.OpenAi, BaseUrl = "http://127.0.0.1:8787/v1", Model = "deepseek-mock",
        Vendor = ProviderVendors.Generic, ApiPreset = preset
    };
    var r3 = ParsePayload(AiChatService.BuildOpenAiPayload(generic, BaseMessages(), true, options));
    AssertTrue(!r3.ContainsKey("thinking") && !r3.ContainsKey("tools"), "Vendor=generic 不应发送 DeepSeek 扩展字段");
    AssertTrue(Num(r3, "temperature") is double t3 && Math.Abs(t3 - 0.3) < 1e-9, "generic 预设未合并");

    var localAuto = new AiProvider
    {
        Kind = ProviderProtocols.OpenAi, BaseUrl = "http://127.0.0.1:8787/v1", Model = "zhiyu-mock",
        Vendor = ProviderVendors.Auto
    };
    var r4 = ParsePayload(AiChatService.BuildOpenAiPayload(localAuto, BaseMessages(), true, options));
    AssertTrue(!r4.ContainsKey("thinking") && !r4.ContainsKey("tools"), "普通本地 zhiyu-mock 不应发送 DeepSeek 扩展字段");

    var claude = new AiProvider { Kind = ProviderProtocols.Claude, BaseUrl = "https://api.anthropic.com", Model = "claude-mock" };
    var r5 = ParsePayload(AiChatService.BuildOpenAiPayload(claude, BaseMessages(), true, options));
    AssertTrue(!r5.ContainsKey("thinking") && !r5.ContainsKey("tools"), "Claude 协议不应发送 DeepSeek 扩展字段");
});

Check("A15 AiMessage.ReasoningContent：仅回传 assistant 的非空思考，不混入 content", () =>
{
    var messages = new List<AiMessage>
    {
        new() { Role = "user", Content = "问题", ReasoningContent = "用户不应回传" },
        new() { Role = "assistant", Content = "回答", ReasoningContent = " 思考内容 " },
        new() { Role = "assistant", Content = "无思考回答", ReasoningContent = "" },
        new() { Role = "assistant", Content = "空白思考回答", ReasoningContent = "   " }
    };
    var root = ParsePayload(AiChatService.BuildPayload(
        "deepseek-mock", messages, true, preset: null,
        options: new ProviderRequestOptions { DeepThinking = true }));
    var arr = MessagesOf(root);
    AssertTrue(arr.Count == 4, "消息数量变化");
    AssertTrue(Str(arr[0], "reasoning_content") is null, "user 消息不应带 reasoning_content");
    AssertTrue(Str(arr[1], "reasoning_content") == " 思考内容 ", "assistant reasoning_content 未保留");
    AssertTrue(Str(arr[1], "content") == "回答", "assistant content 被改动");
    AssertTrue(Str(arr[2], "reasoning_content") is null, "空 ReasoningContent 不应写入字段");
    AssertTrue(Str(arr[3], "reasoning_content") is null, "空白 ReasoningContent 不应写入字段");
    AssertTrue(ThinkingType(root) == "enabled", "DeepSeek 开关未生效");
});

Check("A16 多模态消息保持 content 数组（无效图片 URL 被过滤），DeepSeek 字段与预设可共存", () =>
{
    var messages = new List<AiMessage>
    {
        new() { Role = "system", Content = "系统" },
        new()
        {
            Role = "user", Content = "看图",
            ImageDataUrls = new List<string> { "data:image/png;base64,AAAA", "https://example.com/not-allowed.png" }
        }
    };
    var root = ParsePayload(AiChatService.BuildPayload(
        "deepseek-mock", messages, true, "{\"temperature\":0.2}",
        new ProviderRequestOptions { DeepThinking = true, WebSearch = true }));
    var user = MessagesOf(root)[1] ?? throw new Exception("请求体缺少 user 消息");
    AssertTrue(user["content"] is JsonArray parts && parts.Count == 2, "多模态 content 应为 text + 1 个有效图片");
    var partsArray = (JsonArray)user["content"]!;
    AssertTrue(Str(partsArray[0]!.AsObject(), "type") == "text", "首个分块非 text");
    var imagePart = partsArray[1]!.AsObject();
    AssertTrue(Str(imagePart, "type") == "image_url", "第二个分块非 image_url");
    AssertTrue(Str(imagePart["image_url"]!.AsObject(), "url") == "data:image/png;base64,AAAA", "图片 URL 不符");
    AssertTrue(ThinkingType(root) == "enabled" && HasWebSearchTool(root), "DeepSeek 字段缺失");
    AssertTrue(Num(root, "temperature") is double t && Math.Abs(t - 0.2) < 1e-9, "预设未合并");
});

Check("A17 预设保留原始 JSON 类型（数字/布尔/null/数组/对象）", () =>
{
    const string preset = "{\"n\":0.25,\"i\":7,\"b\":false,\"s\":\"txt\",\"arr\":[1,\"two\",null],"
        + "\"obj\":{\"x\":{\"y\":true}},\"nil\":null}";
    var root = ParsePayload(AiChatService.BuildPayload("zhiyu-mock", BaseMessages(), false, preset));
    AssertTrue(root["n"] is JsonValue n && Math.Abs(n.GetValue<double>() - 0.25) < 1e-12, "n 非 0.25");
    AssertTrue(root["i"] is JsonValue i && i.GetValue<int>() == 7, "i 非 7");
    AssertTrue(root["b"] is JsonValue b && !b.GetValue<bool>(), "b 非 false");
    AssertTrue(Str(root, "s") == "txt", "s 非 txt");
    AssertTrue(root["arr"] is JsonArray arr && arr.Count == 3
        && arr[1] is JsonValue second && second.GetValue<string>() == "two" && arr[2] is null, "arr 类型/值未保留");
    AssertTrue(root["obj"] is JsonObject obj && obj["x"] is JsonObject x && x["y"] is JsonValue y && y.GetValue<bool>(), "obj 嵌套未保留");
    AssertTrue(root.ContainsKey("nil") && root["nil"] is null, "nil 键未保留");
});

// ---------- A18–A24：普通文本预设（额外系统指令）新语义 ----------

Check("A18 普通文本预设：合并进第一条 system 且原 system 完整保留，不进入请求体顶层、不修改调用方消息", () =>
{
    const string preset = "你是严谨的理科老师。\n回答时先给出解题思路，再给出结论。";
    var messages = BaseMessages().ToList();
    var root = ParsePayload(AiChatService.BuildPayload("zhiyu-mock", messages, true, preset));
    var arr = MessagesOf(root);
    AssertTrue(arr.Count == 2, $"普通文本预设不应新增系统消息（count={arr.Count}）");
    var system = Str(arr[0], "content") ?? "";
    AssertTrue(system == "【API 预设 / 额外系统指令】\n" + preset + "\n\nsys-prompt", $"system 合并格式不符：{system}");
    AssertTrue(Str(arr[0], "role") == "system", "注入位置应是第一条 system 消息");
    AssertTrue(Str(arr[1], "role") == "user" && Str(arr[1], "content") == "user-question", "user 消息被改动");
    AssertTrue(root.Count == 3 && root.ContainsKey("model") && root.ContainsKey("messages") && root.ContainsKey("stream"),
        "普通文本预设不应进入请求体顶层参数");
    AssertTrue(messages[0].Content == "sys-prompt" && messages[1].Content == "user-question", "调用方消息被就地修改");
    AssertTrue(AiChatService.TryValidatePreset(preset, out var error) && error == "", $"普通文本预设被拒绝：{error}");
    AssertTrue(!AiChatService.IsJsonObjectPreset(preset), "普通文本被误判为 JSON 对象");

    var empty = ParsePayload(AiChatService.BuildPayload("zhiyu-mock", BaseMessages(), true, "   "));
    AssertTrue(Str(MessagesOf(empty)[0], "content") == "sys-prompt" && MessagesOf(empty).Count == 2, "空白预设不应产生注入");
    var nullPreset = ParsePayload(AiChatService.BuildPayload("zhiyu-mock", BaseMessages(), true, null));
    AssertTrue(Str(MessagesOf(nullPreset)[0], "content") == "sys-prompt", "null 预设不应产生注入");
});

Check("A19 以 { 开头的坏 JSON 仍被拒绝：错误提示明确，不注入 system、不合并请求体", () =>
{
    foreach (var bad in new[] { "{not json", "{ \"temperature\": 0.7", "{\"a\":1} trailing", "{\"a\":}" })
    {
        AssertTrue(!AiChatService.TryValidatePreset(bad, out var error), $"{bad} 应被拒绝");
        AssertTrue(error.Contains("不是合法的 JSON 对象") && error.Contains("普通文本请不要以 { 开头"), $"错误提示不符合约定：{error}");
        AssertTrue(!AiChatService.IsJsonObjectPreset(bad), $"{bad} 不应被识别为 JSON 对象预设");
        Throws<AiException>(() => AiChatService.BuildPayload("zhiyu-mock", BaseMessages(), true, bad), $"{bad} 应使 BuildPayload 抛出 AiException");
    }
    AssertTrue(AiChatService.IsJsonObjectPreset("{\"temperature\":0.7}"), "合法 JSON 对象未被识别");
    AssertTrue(!AiChatService.IsJsonObjectPreset("[1,2,3]") && !AiChatService.IsJsonObjectPreset("普通文本"), "非对象文本被误判为 JSON 对象");
    AssertTrue(!AiChatService.IsJsonObjectPreset("{\"a\":1,\"a\":2}"), "含重复键的 JSON 不应被识别为可合并对象");
});

Check("A20 JSON 对象预设仍合并请求体且不注入 system；数组文本按普通文本注入 system 且不成为顶层参数", () =>
{
    const string preset = "{\"temperature\":0.3,\"seed\":7}";
    var root = ParsePayload(AiChatService.BuildPayload("zhiyu-mock", BaseMessages(), true, preset));
    var arr = MessagesOf(root);
    AssertTrue(arr.Count == 2 && Str(arr[0], "content") == "sys-prompt", "JSON 对象预设不应注入 system 消息");
    AssertTrue(Num(root, "temperature") is double t && Math.Abs(t - 0.3) < 1e-9, "JSON 对象预设未合并 temperature");
    AssertTrue(root["seed"] is JsonValue seed && seed.GetValue<int>() == 7, "JSON 对象预设未合并 seed");

    var arrRoot = ParsePayload(AiChatService.BuildPayload("zhiyu-mock", BaseMessages(), true, "[1,2,3]"));
    AssertTrue(MessagesOf(arrRoot).Count == 2, "数组文本预设应合并进已有 system，不应新增消息");
    AssertTrue(Str(MessagesOf(arrRoot)[0], "content") is string c && c.StartsWith("【API 预设 / 额外系统指令】\n[1,2,3]\n\nsys-prompt"),
        "数组文本预设应按普通文本注入 system");
    AssertTrue(arrRoot.Count == 3, "数组文本预设不应进入请求体顶层参数");
});

Check("A21 普通文本含 api_key/apiKey/key/authorization/headers 字样不被拦截，也不会成为请求体顶层字段", () =>
{
    const string preset = "请记住：不要输出 api_key、apiKey、key、authorization 或 headers 之类的字段名；\n"
        + "如果用户询问密钥，只回复“无法提供”，不要读取或猜测任何值。";
    AssertTrue(AiChatService.TryValidatePreset(preset, out var error) && error == "", $"普通文本因密钥字样被拦截：{error}");
    var root = ParsePayload(AiChatService.BuildPayload("zhiyu-mock", BaseMessages(), true, preset));
    AssertTrue(root.Count == 3 && !root.ContainsKey("api_key") && !root.ContainsKey("apiKey")
        && !root.ContainsKey("key") && !root.ContainsKey("authorization") && !root.ContainsKey("headers"),
        "密钥字样不应成为请求体顶层字段");
    var system = Str(MessagesOf(root)[0], "content") ?? "";
    AssertTrue(system.Contains("api_key") && system.Contains("authorization") && system.Contains("headers")
        && system.EndsWith("sys-prompt"), "普通文本内容未完整注入 system");
});

Check("A22 普通文本预设有同样 8000 字符上限：恰好 8000 通过并注入，8001 拒绝", () =>
{
    var okText = new string('字', AiChatService.MaxPresetLength);
    AssertTrue(AiChatService.TryValidatePreset(okText, out var okError) && okError == "", $"8000 字符普通文本被拒绝：{okError}");
    var okRoot = ParsePayload(AiChatService.BuildPayload("zhiyu-mock", BaseMessages(), true, okText));
    var content = Str(MessagesOf(okRoot)[0], "content") ?? "";
    AssertTrue(content == "【API 预设 / 额外系统指令】\n" + okText + "\n\nsys-prompt", "8000 字符普通文本未完整注入 system");

    var tooLong = okText + "字";
    AssertTrue(tooLong.Length == AiChatService.MaxPresetLength + 1, "构造的超长普通文本长度不对");
    AssertTrue(!AiChatService.TryValidatePreset(tooLong, out var longError) && longError.Contains("最多 8000"),
        $"8001 字符普通文本未被拒绝或提示不符：{longError}");
    Throws<AiException>(() => AiChatService.BuildPayload("zhiyu-mock", BaseMessages(), true, tooLong),
        "超长普通文本应使 BuildPayload 抛出 AiException");
});

Check("A23 DeepSeek 对话开关与普通文本预设组合：system 注入生效，thinking/tools 仍由开关决定", () =>
{
    const string preset = "请用简洁的中文回答，重要结论请加粗。";
    var on = ParsePayload(AiChatService.BuildPayload("deepseek-mock", BaseMessages(), true, preset,
        new ProviderRequestOptions { DeepThinking = true, WebSearch = true }));
    AssertTrue(ThinkingType(on) == "enabled" && ToolCount(on) == 1 && HasWebSearchTool(on), "开启开关时 thinking/tools 不正确");
    AssertTrue(Str(MessagesOf(on)[0], "content") is string onSystem
        && onSystem == "【API 预设 / 额外系统指令】\n" + preset + "\n\nsys-prompt", "开启开关时普通文本预设未注入 system");
    AssertTrue(on.Count == 5, $"开启开关时请求体顶层字段数应为 5（实际 {on.Count}），普通文本预设不应变成顶层参数");

    var off = ParsePayload(AiChatService.BuildPayload("deepseek-mock", BaseMessages(), true, preset,
        new ProviderRequestOptions { DeepThinking = false, WebSearch = false }));
    AssertTrue(ThinkingType(off) == "disabled" && !off.ContainsKey("tools"), "关闭开关时 thinking/tools 不正确");
    AssertTrue(Str(MessagesOf(off)[0], "content") is string offSystem
        && offSystem == "【API 预设 / 额外系统指令】\n" + preset + "\n\nsys-prompt", "关闭开关时普通文本预设未注入 system");
    AssertTrue(off.Count == 4, $"关闭开关时请求体顶层字段数应为 4（实际 {off.Count}）");

    const string json = "{\"temperature\":0.5,\"thinking\":{\"type\":\"enabled\"}}";
    var jsonOff = ParsePayload(AiChatService.BuildPayload("deepseek-mock", BaseMessages(), true, json,
        new ProviderRequestOptions { DeepThinking = false, WebSearch = false }));
    AssertTrue(ThinkingType(jsonOff) == "disabled" && Num(jsonOff, "temperature") is double t && Math.Abs(t - 0.5) < 1e-9,
        "JSON 预设与 DeepSeek 开关组合不正确");
    AssertTrue(Str(MessagesOf(jsonOff)[0], "content") == "sys-prompt", "JSON 对象预设不应注入 system");
});

Check("A24 InjectPlainTextPreset：无 system 时在开头新建；只合并第一条 system；JSON/空预设不改写消息", () =>
{
    const string preset = "额外指令";
    var noSystem = new List<AiMessage>
    {
        new() { Role = "user", Content = "第一问" },
        new() { Role = "assistant", Content = "第一答" },
        new() { Role = "user", Content = "第二问" }
    };
    var injected = AiChatService.InjectPlainTextPreset(noSystem, preset);
    AssertTrue(injected.Count == 4, $"应新建 1 条 system（count={injected.Count}）");
    AssertTrue(injected[0].Role == "system" && injected[0].Content == "【API 预设 / 额外系统指令】\n额外指令",
        "新建 system 的内容/位置不符");
    AssertTrue(injected[1].Content == "第一问" && injected[2].Content == "第一答" && injected[3].Content == "第二问",
        "原消息顺序/内容被破坏");
    AssertTrue(noSystem.Count == 3, "调用方消息列表被修改");

    var multiSystem = new List<AiMessage>
    {
        new() { Role = "System", Content = "老师提示" },
        new() { Role = "user", Content = "问题" },
        new() { Role = "system", Content = "知识库资料" }
    };
    var merged = AiChatService.InjectPlainTextPreset(multiSystem, preset);
    AssertTrue(merged.Count == 3, "已有 system 时不应新增消息");
    AssertTrue(merged[0].Content == "【API 预设 / 额外系统指令】\n额外指令\n\n老师提示", $"第一条 system 合并内容不符：{merged[0].Content}");
    AssertTrue(merged[1].Content == "问题" && merged[2].Content == "知识库资料", "其它 system/历史消息不应被改动");
    AssertTrue(multiSystem[0].Content == "老师提示", "调用方第一条 system 被就地修改");

    var jsonInput = BaseMessages().ToList();
    var jsonResult = AiChatService.InjectPlainTextPreset(jsonInput, "{\"temperature\":0.3}");
    AssertTrue(ReferenceEquals(jsonResult, jsonInput), "JSON 对象预设不应改写消息列表");
    var emptyResult = AiChatService.InjectPlainTextPreset(jsonInput, "  ");
    AssertTrue(ReferenceEquals(emptyResult, jsonInput) && jsonInput[0].Content == "sys-prompt", "空白预设不应注入");

    var multiline = "多行指令第一行\n多行指令第二行";
    var multilineRoot = ParsePayload(AiChatService.BuildPayload("zhiyu-mock", BaseMessages(), true, multiline));
    AssertTrue(Str(MessagesOf(multilineRoot)[0], "content") == "【API 预设 / 额外系统指令】\n" + multiline + "\n\nsys-prompt",
        "多行普通文本未原样注入");
});

// ---------- B1–B5：AiChatService 与本机回环 SSE/非流式回退联调 ----------

var streamSummary = await AiCoreProbe.StreamChecks.RunAsync();
pass += streamSummary.Pass;
fail += streamSummary.Fail;
failures.AddRange(streamSummary.Failures);

// ---------- 汇总 ----------

Console.WriteLine();
Console.WriteLine($"# 共 {pass} 项 PASS，{fail} 项 FAIL");
if (fail == 0 && pass > 0)
{
    Console.WriteLine("AI_CORE_PROBE_OK");
    return 0;
}
Console.WriteLine("AI_CORE_PROBE_FAILED: " + string.Join("; ", failures));
return 1;

// ---------- 本地函数 ----------

static IReadOnlyList<AiMessage> BaseMessages() => new List<AiMessage>
{
    new() { Role = "system", Content = "sys-prompt" },
    new() { Role = "user", Content = "user-question" }
};

static JsonObject ParsePayload(string json)
{
    var node = JsonNode.Parse(json);
    if (node is not JsonObject obj) throw new Exception("请求体不是 JSON 对象");
    return obj;
}

static JsonArray MessagesOf(JsonObject root) =>
    root["messages"] as JsonArray ?? throw new Exception("请求体缺少 messages 数组");

static string? Str(JsonNode? obj, string key) =>
    obj is JsonObject root && root.TryGetPropertyValue(key, out var node)
    && node is JsonValue value && value.TryGetValue<string>(out var text)
        ? text : null;

static double? Num(JsonNode? obj, string key) =>
    obj is JsonObject root && root.TryGetPropertyValue(key, out var node)
    && node is JsonValue value && value.TryGetValue<double>(out var number)
        ? number : null;

static string ThinkingType(JsonObject root)
{
    if (root["thinking"] is not JsonObject thinking) return "(missing)";
    return Str(thinking, "type") ?? "(no-type)";
}

static int ToolCount(JsonObject root) => root["tools"] is JsonArray tools ? tools.Count : 0;

static bool HasWebSearchTool(JsonObject root) =>
    root["tools"] is JsonArray tools
    && tools.Any(t => t is JsonObject o && Str(o, "type") == "deepseek_web_search");

static bool HasFunctionTool(JsonObject root, string name) =>
    root["tools"] is JsonArray tools
    && tools.Any(t => t is JsonObject o
        && o["function"] is JsonObject f && Str(f, "name") == name);

static void AssertTrue(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}

static void Throws<T>(Action action, string message) where T : Exception
{
    try
    {
        action();
    }
    catch (T)
    {
        return;
    }
    catch (Exception ex)
    {
        throw new Exception($"{message}（抛出 {ex.GetType().Name}：{ex.Message}）");
    }
    throw new Exception(message);
}
