# TeacherCoreProbe

知屿书单老师功能的纯 C# 核心探针。项目直接链接以下产品源码（不依赖 Android、MAUI 或任何 NuGet 包）：

- `app/ZhiYu/Models/Models.cs`
- `app/ZhiYu/Models/ZhiYuJsonContext.cs`
- `app/ZhiYu/Services/KnowledgeRetriever.cs`
- `app/ZhiYu/Services/TeacherPromptBuilder.cs`

探针不会修改上述源码，也不会读取应用种子文件或使用任何真实 API Key；所有测试数据都在 `Program.cs` 内构造。

## 运行

在仓库根目录执行：

```powershell
dotnet run --project tests\TeacherCoreProbe\TeacherCoreProbe.csproj -c Release
```

如需保存日志：

```powershell
dotnet run --project tests\TeacherCoreProbe\TeacherCoreProbe.csproj -c Release *> build-logs\teacher-core-probe.log
```

全部通过时退出码为 0，并输出 `TEACHER_CORE_PROBE_OK passed=<通过数>`；任一断言失败时退出码非 0，并输出 `FAIL <用例名>: <原因>`。

## 覆盖范围（21 个用例）

- **A（10 个）** `KnowledgeRetriever.RetrieveScoped`：
  - 强书/弱书 4 条结果中每书保底，弱书最佳片段排在强书第 2 条之前；
  - 严格限定在所选书单，第三本书不出现；
  - 两本书按快照顺序传入时结果引用状态中的真实对象，且同分/代表片段保持传入顺序；`KnowledgeBase.Name`、`Entry.Title`、`Text`、`Snippet` 非空；
  - 泛化比较问题为零命中书保留代表片段；
  - 完全无关的具体问题返回空，不凭空塞书；
  - `topK=1` 只返回 1 条；4 本书 `topK=2` 最多 2 条且优先最高分书；
  - `maxChars=260` 时两本书各保留一条，实际返回 `Text` 总长度不超过预算；
  - 重复 id 只处理一次、无效 id 被忽略；
  - 追问（上一问「费曼学习法」、当前问「它的误区有哪些」）仍返回内容且不越界；
  - `topK` 大于条目数时也不返回未选中的书。
- **B（5 个）** `TeacherPromptBuilder.Build`：空老师返回空串；姓名、Instructions、两本书名与约束语义存在；只选一本书时不泄露未选中书名；空/空白 Instructions 不产生教学方式段；老师身份、教学范围与基础规则优先级字段存在。
- **C（3 个）** JSON/Models：`AppState`（Teacher、Conversation 的 TeacherId 与书单快照、Provider、KnowledgeBase）经 `ZhiYuJson.Pretty` 往返完整；`SchemaVersion` 默认 3，无老师时通用提示不变；序列化结果不含 key/secret 类属性名。
- **D（2 个）** 旧接口：`RetrieveWithPrevious` 对匹配查询与追问均返回非空；`BuildBroadSelection` 可调用并按书轮转。
- **E（1 个）** 纯函数/线程安全：256 次并发 `RetrieveScoped`（混合查询、`topK`、预算）不抛异常且结果合法；调用前后 `AppState` 的 JSON、KB 数量、条目数量与内容完全不变，KB 对象引用未被替换。

## 备注

- 测试内容使用中文 fixtures，并显式检查弱书确实对泛化问题零关键词命中，避免断言空转。
- 预算用例只校验最终返回的 `Text.Length` 总和不超过 `maxChars`，不依赖内部实现如何计价换行或截断空白。
- 若 MSBuild 命名管道不可用（`Access to the path '\\.\pipe\LOCAL\...' is denied`），可使用 SDK 自带 Roslyn `csc.dll` 直接编译同一组源码。链接源码时需同时传入两个源生成器（否则 `ZhiYuJsonContext` 与 `[GeneratedRegex]` 无法编译）：
  - `packs/Microsoft.NETCore.App.Ref/<版本>/analyzers/dotnet/cs/System.Text.Json.SourceGeneration.dll`
  - `packs/Microsoft.NETCore.App.Ref/<版本>/analyzers/dotnet/cs/System.Text.RegularExpressions.Generator.dll`
  
  以 `-r:` 引用 `packs/Microsoft.NETCore.App.Ref/<版本>/ref/net11.0/*.dll`，补充 `global using System;` 等隐式 using 文件，编译出 .dll 后放置 `runtimeconfig.json`（`Microsoft.NETCore.App` 11.0.1）再用 `dotnet <探针>.dll` 运行。本次回退产物位于 `tests/TeacherCoreProbe/bin/manual/`，仅供参考，不属于产品代码。
