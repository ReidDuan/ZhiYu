using System.Text;
using System.Text.RegularExpressions;
using DocParserProbe;
using ZhiYu.Services.Documents;

namespace DocParserProbe;

internal static class Program
{
    private static int _passed;
    private static int _failed;
    private static readonly List<string> Failures = new();
    private static string _dir = "";

    private static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        _dir = ResolveFixturesDir(args);
        Directory.CreateDirectory(_dir);
        Console.WriteLine("=== 知屿文档解析探针（v1.4：PDF 每页上/中/下三带 + 导入粒度） ===");
        Console.WriteLine("夹具目录: " + _dir);

        try
        {
            FixtureGenerator.GenerateAll(_dir);
        }
        catch (Exception ex)
        {
            Console.WriteLine("[FATAL] 生成夹具失败: " + ex);
            return 2;
        }
        Console.WriteLine("sample.pdf 生成方式: " + (FixtureGenerator.ChinesePdfGenerated
            ? "PdfPig PdfDocumentBuilder + 系统 Deng.ttf（中文）"
            : "PdfPig PdfDocumentBuilder + Helvetica（英文回退：未找到可用中文字体）"));
        Console.WriteLine();

        await Run("SupportedExtensions 清单与顺序", TestSupportedExtensions);
        await Run("TXT：UTF-8 中文按章节拆分（sample-zh.txt）", TestSampleZh);
        await Run("TXT：GBK 长文默认 fine 切块（sample-gbk.txt）", TestGbk);
        await Run("TXT：UTF-8 无章节长文默认 fine 切块（sample-unchaptered.txt）", TestUnchaptered);
        await Run("TXT：UTF-16 LE BOM（sample-utf16.txt）", TestUtf16);
        await Run("Markdown：标题、代码围栏（sample.md）", TestMarkdown);
        await Run("TXT：编码矩阵 UTF-8/GBK/GB18030/UTF-16/UTF-32", TestEncodingMatrix);
        await Run("TXT：超长无标点文本按 fine 硬切且无死循环", TestHardCut);
    await Run("导入粒度：预设/自定义校验与默认 fine 映射", TestChunkOptionsModel);
        await Run("TXT：fine / medium / coarse / custom 200–400 切块对比", TestChunkGranularity);
    await Run("TXT：超过 20000 条截断并写明 Notice", TestEntryCap);
        await Run("TXT：.TXT 大写扩展名与 .text", TestTextExtensions);
        await Run("PDF：中文 PDF 每页上/中/下 3 条、空页跳过、空格清理（sample.pdf）", TestPdf);
        await Run("PDF：英文 PDF 上/中/下 3 条且保留英文词间距（sample-en.pdf）", TestPdfEnglish);
        await Run("PDF：1–2 字页保留单条、3 字页固定上/中/下 3 条", TestPdfShortPages);
        await Run("PDF：单带超过 8000 字按（i/n）续拆且不超硬上限", TestPdfLongBandSplit);
        await Run("EPUB：spine 顺序、h1/NCX/title 标题优先级、实体与脚本清理（sample.epub）", TestEpub);
        await Run("EPUB：单章节长正文按导入粒度拆分并标注（i/n）", TestEpubChunkGranularity);
        await Run("MOBI6 / AZW3(KF8)：章节正文按导入粒度拆分", TestMobiChunkGranularity);
        await Run("EPUB：DRM/加密明确报错（sample-drm.epub）", TestDrmEpub);
        await Run("EPUB：无效包明确报错（sample-bad.epub）", TestBadEpub);
        await Run("EPUB：纯图片无正文明确报错（sample-scan.epub）", TestScanEpub);
        await Run("EPUB：纯字体混淆 encryption.xml 不误判为 DRM", TestFontObfuscation);
        await Run("EPUB：单条目 >8MB 的压缩包炸弹拦截", TestZipBomb);
        await Run(".pub 扩展名不再支持：明确拒绝且提示只列 EPUB", TestPubRejected);
    await Run("MOBI6：PalmDOC 压缩、EXTH 书名/作者（sample.mobi）", TestMobi);
    await Run("MOBI：32 位哈希 / GUID 书名识别与文件名回退", TestMobiOpaqueTitle);
        await Run("MOBI6：trailing data flags（multibyte + trailer，sample-trailer.mobi）", TestTrailerMobi);
        await Run("MOBI6：HUFF/CDIC 压缩（sample-huff.mobi）", TestHuffMobi);
        await Run("AZW：MOBI6 结构改扩展名（sample.azw）", TestAzw);
        await Run("KF8-only AZW3：FDST+SKEL+FRAG 重建（sample-kf8.azw3）", TestKf8);
        await Run("混合 MOBI6+KF8：优先 MOBI6 前半部分（sample-hybrid.azw3）", TestHybrid);
        await Run("MOBI：DRM/加密明确报错（sample-drm.mobi）", TestDrmMobi);
        await Run("损坏文件：损坏的 PDF/MOBI/EPUB 均有中文错误", TestCorrupt);
        await Run("参数与错误矩阵：null/空/超 40MB/.json/不支持格式", TestArguments);
        await Run("真实样例：MOBI6（real-a-study-in-scarlet.mobi）", TestRealMobi);
        await Run("真实样例：KF8 AZW3（real-a-study-in-scarlet.azw3）", TestRealAzw3);
        await Run("真实样例：EPUB3（real-a-study-in-scarlet.epub）", TestRealEpub);

        Console.WriteLine();
        Console.WriteLine($"=== 结果: 通过 {_passed} / 失败 {_failed} ===");
        foreach (string failure in Failures) Console.WriteLine("  FAILED: " + failure);
        Console.WriteLine();
        await PrintDigest();
        return _failed == 0 ? 0 : 1;
    }

    private static async Task Run(string name, Func<Task> test)
    {
        try
        {
            await test();
            _passed++;
            Console.WriteLine("[PASS] " + name);
        }
        catch (Exception ex)
        {
            _failed++;
            Failures.Add(name + " -> " + ex.Message);
            Console.WriteLine("[FAIL] " + name + " :: " + ex.Message);
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static void Equal<T>(T expected, T actual, string what)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new Exception($"{what}: 期望 [{expected}]，实际 [{actual}]");
        }
    }

    private static void Contains(string? text, string needle, string what)
    {
        if (text == null || !text.Contains(needle, StringComparison.Ordinal))
        {
            throw new Exception($"{what}: 缺少 [{needle}]");
        }
    }

    private static void NotContains(string? text, string needle, string what)
    {
        if (text != null && text.Contains(needle, StringComparison.Ordinal))
        {
            throw new Exception($"{what}: 不应包含 [{needle}]");
        }
    }

    private static void Validate(ImportedDocument doc, string label)
    {
        Check(doc.Name.Length > 0 && doc.Name.Length <= 40, $"{label}: Name 长度异常 [{doc.Name}]");
        Check(doc.Description.Length > 0 && doc.Description.Length <= 100, $"{label}: Description 长度异常 ({doc.Description.Length}) [{doc.Description}]");
        Check(doc.Entries.Count >= 1 && doc.Entries.Count <= DocumentText.MaxEntries, $"{label}: Entries 数量 {doc.Entries.Count}");
        Check(!string.IsNullOrWhiteSpace(doc.Icon), $"{label}: Icon 为空");
        Check(!string.IsNullOrWhiteSpace(doc.Color), $"{label}: Color 为空");
        Check(!string.IsNullOrWhiteSpace(doc.SourceFormat), $"{label}: SourceFormat 为空");
        foreach (ImportedDocumentEntry entry in doc.Entries)
        {
            Check(entry.Title.Length > 0 && entry.Title.Length <= 80, $"{label}: Title 异常 [{entry.Title}]");
            Check(entry.Content.Length > 0 && entry.Content.Length <= 8000, $"{label}: Content 长度异常 [{entry.Title}] = {entry.Content.Length}");
            Check(!entry.Content.Contains('\0'), $"{label}: Content 含 NUL");
            Check(entry.Content == entry.Content.Trim(), $"{label}: Content 首尾有空白");
            Check(entry.Tags != null && entry.Tags.Count > 0, $"{label}: Tags 为空");
            foreach (string tag in entry.Tags ?? new List<string>())
            {
                Check(tag.Length > 0 && tag.Length <= 20 && !tag.Contains('\n') && tag == tag.Trim(), $"{label}: Tag 不干净 [{tag}]");
            }
        }
    }

    private static async Task<ImportedDocument> ImportFile(string name, DocumentChunkOptions? chunkOptions = null)
    {
        string path = Path.Combine(_dir, name);
        if (!File.Exists(path)) throw new Exception("夹具不存在: " + path);
        ImportedDocument doc = await DocumentImporter.ImportAsync(File.ReadAllBytes(path), name, chunkOptions);
        Validate(doc, name);
        return doc;
    }

    private static async Task<ImportedDocument> ImportBytes(byte[] data, string fileName, DocumentChunkOptions? chunkOptions = null)
    {
        ImportedDocument doc = await DocumentImporter.ImportAsync(data, fileName, chunkOptions);
        Validate(doc, fileName);
        return doc;
    }

    private static async Task ExpectError(string fileName, byte[]? data, params string[] fragments)
    {
        try
        {
            ImportedDocument doc = await DocumentImporter.ImportAsync(data!, fileName);
            throw new Exception($"期望失败但导入成功（Name={doc.Name}, entries={doc.Entries.Count}）");
        }
        catch (DocumentImportException ex)
        {
            foreach (string fragment in fragments)
            {
                if (!ex.Message.Contains(fragment, StringComparison.Ordinal))
                {
                    throw new Exception($"错误消息缺少 [{fragment}]，实际 [{ex.Message}]");
                }
            }
            Check(!ex.Message.Contains("Unhandled", StringComparison.OrdinalIgnoreCase) && !ex.Message.Contains(" at ", StringComparison.Ordinal), "错误消息疑似包含技术细节: " + ex.Message);
        }
    }

    private static string AllText(ImportedDocument doc) => string.Join("\n", doc.Entries.Select(e => e.Content));

    private static string Titles(ImportedDocument doc) => string.Join(" | ", doc.Entries.Select(e => e.Title));

    /// <summary>合并正文并把换行/连续空白压成单个空格，用于断言可能被分带或分块边界拆开的句子。</summary>
    private static string Flatten(string? text) => Regex.Replace(text ?? "", @"\s+", " ").Trim();

    private static string Flatten(IEnumerable<ImportedDocumentEntry> entries) => Flatten(string.Join(" ", entries.Select(e => e.Content)));

    private static string Flatten(IEnumerable<string> parts) => Flatten(string.Join(" ", parts));

    private static string StripWhitespace(string? text) => Regex.Replace(text ?? "", @"\s+", "");

    private static void ExpectOptionsError(Action action, string fragment)
    {
        try
        {
            action();
        }
        catch (DocumentImportException ex)
        {
            Contains(ex.Message, fragment, "粒度校验错误");
            return;
        }
        throw new Exception("期望粒度校验失败，但实际创建成功");
    }

    private static async Task TestSupportedExtensions()
    {
        string[] expected = { ".txt", ".text", ".md", ".pdf", ".epub", ".mobi", ".azw", ".azw3" };
        Equal(expected.Length, DocumentImporter.SupportedExtensions.Count, "SupportedExtensions 数量");
        for (int i = 0; i < expected.Length; i++)
        {
            Equal(expected[i], DocumentImporter.SupportedExtensions[i], "SupportedExtensions[" + i + "]");
        }
        await Task.CompletedTask;
    }

    private static async Task TestSampleZh()
    {
        ImportedDocument doc = await ImportFile("sample-zh.txt");
        Equal("sample-zh", doc.Name, "Name（TXT 无元数据，取文件名）");
        Equal("TXT", doc.SourceFormat, "SourceFormat");
        Equal("📄", doc.Icon, "Icon");
        Equal("#2E6685", doc.Color, "Color");
        Equal(3, doc.Entries.Count, "Entries");
        Equal("第一章 海风", doc.Entries[0].Title, "E0 Title");
        Equal("第二章 灯塔", doc.Entries[1].Title, "E1 Title");
        Equal("第三章 归途", doc.Entries[2].Title, "E2 Title");
        Contains(doc.Entries[0].Content, "知屿岛的灯塔在雾中若隐若现", "E0 正文");
        Contains(doc.Entries[1].Content, "夜航的船只", "E1 正文");
        Contains(doc.Entries[2].Content, "岛屿手记", "E2 正文");
        NotContains(doc.Entries[0].Content, "第二章", "E0 不应混入下一章");
        Check(doc.Entries.All(e => e.Tags.Contains("TXT")), "Tags 应含 TXT");
        Contains(doc.Description, "TXT", "Description 含格式");
        Contains(doc.Description, "作者：未知", "Description 含作者");
        Contains(doc.Description, "共 3 条", "Description 含条目数");
        Check(doc.Notice == null, "不应有 Notice: " + doc.Notice);
    }

    private static async Task TestGbk()
    {
        ImportedDocument doc = await ImportFile("sample-gbk.txt");
        Equal("sample-gbk", doc.Name, "Name");
        Check(doc.Entries.Count >= 10 && doc.Entries.Count <= 30, "GBK 长文按默认 fine（300–800）应切成 10–30 条，实际 " + doc.Entries.Count);
        for (int i = 0; i < doc.Entries.Count; i++)
        {
            Equal($"sample-gbk · {i + 1}", doc.Entries[i].Title, "切块标题");
            Contains(doc.Entries[i].Content, "竹影", "GBK 正文关键字");
            Check(doc.Entries[i].Content.Length <= 800, $"GBK 第 {i + 1} 块超过 fine 上限: {doc.Entries[i].Content.Length}");
            if (i < doc.Entries.Count - 1)
            {
                Check(doc.Entries[i].Content.Length >= 300, $"GBK 非末块第 {i + 1} 块低于 fine 软下限: {doc.Entries[i].Content.Length}");
            }
        }
        Check(doc.Entries[0].Content.Length >= 300 && doc.Entries[0].Content.Length <= 800, "首块长度应在 fine 目标区间: " + doc.Entries[0].Content.Length);
        Check(doc.Entries[0].Content.Length != doc.Entries[^1].Content.Length || doc.Entries.Count == 1, "应实际分块");
        string all = AllText(doc);
        NotContains(all, "\uFFFD", "GBK 解码不应出现替换符");
        NotContains(all, "锟斤拷", "GBK 误判为 UTF-8 的典型乱码");
        Check(doc.Notice == null, "不应有 Notice");
    }

    private static async Task TestUnchaptered()
    {
        ImportedDocument doc = await ImportFile("sample-unchaptered.txt");
        Equal("sample-unchaptered", doc.Name, "Name");
        Check(doc.Entries.Count >= 10 && doc.Entries.Count <= 30, "长文按默认 fine（300–800）应切成 10–30 条，实际 " + doc.Entries.Count);
        Equal("sample-unchaptered · 1", doc.Entries[0].Title, "首块标题");
        Check(doc.Entries[0].Content.Length >= 300 && doc.Entries[0].Content.Length <= 800, "首块长度应在 fine 目标区间: " + doc.Entries[0].Content.Length);
        Contains(AllText(doc), "归航的渔船", "正文关键字");
        Contains(doc.Entries[0].Content, "归航的渔船", "首块关键字");
        for (int i = 0; i < doc.Entries.Count; i++)
        {
            int length = doc.Entries[i].Content.Length;
            Check(length <= 800, $"fine 块超过上限: {length}");
            Check(length > 0, "块不应为空");
            if (i < doc.Entries.Count - 1)
            {
                Check(length >= 300, $"非末块低于 fine 软下限: {length}");
            }
            Equal($"sample-unchaptered · {i + 1}", doc.Entries[i].Title, "切块标题");
        }
    }

    private static async Task TestUtf16()
    {
        ImportedDocument doc = await ImportFile("sample-utf16.txt");
        Equal("sample-utf16", doc.Name, "Name");
        Equal(2, doc.Entries.Count, "Entries");
        Equal("第一章 晨雾", doc.Entries[0].Title, "E0 Title");
        Equal("第二章 归港", doc.Entries[1].Title, "E1 Title");
        Contains(doc.Entries[0].Content, "灯塔只剩下一个模糊的轮廓", "E0 正文");
        NotContains(AllText(doc), "\uFFFD", "不应出现替换符");
    }

    private static async Task TestMarkdown()
    {
        ImportedDocument doc = await ImportFile("sample.md");
        Equal("sample", doc.Name, "Name");
        Equal("TXT", doc.SourceFormat, "SourceFormat");
        Contains(doc.Description, "Markdown", "Description 含 Markdown");
        Equal(3, doc.Entries.Count, "Entries");
        Equal("岛上笔记", doc.Entries[0].Title, "E0 Title");
        Equal("第一章 潮声", doc.Entries[1].Title, "E1 Title");
        Equal("第二章 灯塔", doc.Entries[2].Title, "E2 Title");
        Contains(doc.Entries[1].Content, "# 这不是标题，而是代码块里的内容", "代码围栏内不应被当作标题");
        NotContains(doc.Entries[2].Content, "这不是标题", "代码块内容不应落入第二章");
        Contains(doc.Entries[1].Content, "清晨的潮声拍打着礁石", "E1 正文");
    }

    private static async Task TestEncodingMatrix()
    {
        string text = "第一章 编码\n这是编码矩阵的正文，知屿岛的海风很轻。";
        var utf32Le = new UTF32Encoding(false, true);
        var utf32Be = new UTF32Encoding(true, true);
        var cases = new (string Label, byte[] Data)[]
        {
            ("UTF-16LE BOM", Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes(text)).ToArray()),
            ("UTF-16BE BOM", Encoding.BigEndianUnicode.GetPreamble().Concat(Encoding.BigEndianUnicode.GetBytes(text)).ToArray()),
            ("UTF-32LE BOM", utf32Le.GetPreamble().Concat(utf32Le.GetBytes(text)).ToArray()),
            ("UTF-32BE BOM", utf32Be.GetPreamble().Concat(utf32Be.GetBytes(text)).ToArray()),
            ("UTF-8 无 BOM", new UTF8Encoding(false).GetBytes(text)),
            ("GBK", Encoding.GetEncoding(936).GetBytes(text)),
            ("GB18030", Encoding.GetEncoding(54936).GetBytes(text))
        };
        foreach ((string label, byte[] data) in cases)
        {
            ImportedDocument doc = await ImportBytes(data, "enc.txt");
            Equal(1, doc.Entries.Count, label + " 条目数");
            Equal("第一章 编码", doc.Entries[0].Title, label + " 标题");
            Contains(doc.Entries[0].Content, "编码矩阵的正文", label + " 正文");
            Equal("enc", doc.Name, label + " Name");
            NotContains(doc.Entries[0].Content, "\uFFFD", label + " 替换符");
        }
    }

    private static async Task TestHardCut()
    {
        string huge = new string('长', 30000);
        ImportedDocument doc = await ImportBytes(Encoding.UTF8.GetBytes(huge), "sample-huge.txt");
        Equal(38, doc.Entries.Count, "超长无标点文本按默认 fine 硬上限 800 应切为 38 条");
        for (int i = 0; i < 38; i++)
        {
            Equal($"{800 - (i == 37 ? 400 : 0)}", doc.Entries[i].Content.Length.ToString(), $"第 {i + 1} 块长度");
            Equal($"sample-huge · {i + 1}", doc.Entries[i].Title, $"第 {i + 1} 块标题");
        }
        NotContains(AllText(doc), "\uFFFD", "硬切不应产生替换符");
    }

    private static Task TestChunkOptionsModel()
    {
        DocumentChunkOptions fine = DocumentChunkOptions.Default;
        Equal(300, fine.SoftMin, "默认 fine SoftMin");
        Equal(800, fine.SoftMax, "默认 fine SoftMax");
        Equal(800, fine.HardMax, "默认 fine HardMax");

        DocumentChunkOptions medium = DocumentChunkOptions.FromPreset("medium");
        Equal(800, medium.SoftMin, "medium SoftMin");
        Equal(1600, medium.SoftMax, "medium SoftMax");
        Equal(1600, medium.HardMax, "medium HardMax");

        DocumentChunkOptions coarse = DocumentChunkOptions.FromPreset("coarse");
        Equal(2200, coarse.SoftMin, "coarse SoftMin");
        Equal(3000, coarse.SoftMax, "coarse SoftMax");
        Equal(3000, coarse.HardMax, "coarse HardMax");

        DocumentChunkOptions custom = DocumentChunkOptions.FromPreset("custom", 200, 400);
        Equal(200, custom.SoftMin, "custom SoftMin");
        Equal(400, custom.SoftMax, "custom SoftMax");
        Equal(400, custom.HardMax, "custom HardMax");

        DocumentChunkOptions unknown = DocumentChunkOptions.FromPreset("not-a-preset");
        Equal(300, unknown.SoftMin, "未知预设回退 fine SoftMin");
        Equal(800, unknown.SoftMax, "未知预设回退 fine SoftMax");

        ExpectOptionsError(() => DocumentChunkOptions.Create(99, 500), "100–8000");
        ExpectOptionsError(() => DocumentChunkOptions.Create(500, 8001), "100–8000");
        ExpectOptionsError(() => DocumentChunkOptions.Create(500, 400), "最小字数不能大于最大字数");
        ExpectOptionsError(() => DocumentChunkOptions.FromPreset("custom", 1000, 800), "最小字数不能大于最大字数");
        return Task.CompletedTask;
    }

    private static async Task TestChunkGranularity()
    {
        var sb = new StringBuilder();
        for (int i = 1; i <= 600; i++)
        {
            sb.Append("这是第").Append(i).Append("句用于验证分块粒度的正文，守岛人沿着海岸线记录潮汐与灯塔的变化。");
        }
        byte[] bytes = Encoding.UTF8.GetBytes(sb.ToString());

        ImportedDocument fine = await ImportBytes(bytes, "granularity.txt", DocumentChunkOptions.Default);
        ImportedDocument medium = await ImportBytes(bytes, "granularity.txt", DocumentChunkOptions.FromPreset("medium"));
        ImportedDocument coarse = await ImportBytes(bytes, "granularity.txt", DocumentChunkOptions.FromPreset("coarse"));
        DocumentChunkOptions customOptions = DocumentChunkOptions.FromPreset("custom", 200, 400);
        ImportedDocument custom = await ImportBytes(bytes, "granularity.txt", customOptions);

        Check(fine.Entries.Count > medium.Entries.Count, $"fine 应比 medium 多: fine={fine.Entries.Count}, medium={medium.Entries.Count}");
        Check(medium.Entries.Count > coarse.Entries.Count, $"medium 应比 coarse 多: medium={medium.Entries.Count}, coarse={coarse.Entries.Count}");
        Check(custom.Entries.Count > fine.Entries.Count, $"custom 200–400 应比 fine 多: custom={custom.Entries.Count}, fine={fine.Entries.Count}");

        CheckGranularity(fine, 300, 800, "fine");
        CheckGranularity(medium, 800, 1600, "medium");
        CheckGranularity(coarse, 2200, 3000, "coarse");
        CheckGranularity(custom, 200, 400, "custom 200–400");

        // 所有粒度导入的正文内容一致（只改变切块边界，不丢字、不重复），标题按顺序编号。
        Equal(StripWhitespace(AllText(fine)), StripWhitespace(AllText(coarse)), "fine 与 coarse 正文应一致");
        Equal(StripWhitespace(AllText(fine)), StripWhitespace(AllText(custom)), "fine 与 custom 正文应一致");
        for (int i = 0; i < fine.Entries.Count; i++) Equal($"granularity · {i + 1}", fine.Entries[i].Title, "fine 标题");
        for (int i = 0; i < custom.Entries.Count; i++) Equal($"granularity · {i + 1}", custom.Entries[i].Title, "custom 标题");
        Contains(AllText(fine), "这是第600句", "最后一句不应丢失");
        Contains(AllText(custom), "这是第600句", "custom 最后一句不应丢失");
    }

    private static void CheckGranularity(ImportedDocument doc, int softMin, int softMax, string label)
    {
        Check(doc.Entries.Count >= 2, $"{label}: 应产生多块，实际 {doc.Entries.Count}");
        for (int i = 0; i < doc.Entries.Count; i++)
        {
            int length = doc.Entries[i].Content.Length;
            Check(length > 0 && length <= softMax, $"{label} 第 {i + 1} 块长度超出 {softMax}: {length}");
            if (i < doc.Entries.Count - 1)
            {
                Check(length >= softMin, $"{label} 非末块第 {i + 1} 块低于软下限 {softMin}: {length}");
            }
        }
    }

    private static async Task TestEntryCap()
    {
        var sb = new StringBuilder();
        for (int i = 1; i <= 20001; i++)
        {
            sb.Append("第").Append(i).Append("章 章节").Append(i).Append('\n');
            sb.Append("这是第").Append(i).Append("章的正文内容，用于验证条目数量上限。\n\n");
        }
        ImportedDocument doc = await ImportBytes(Encoding.UTF8.GetBytes(sb.ToString()), "sample-20000.txt");
        Equal(20000, doc.Entries.Count, "条目上限");
        Equal("第1章 章节1", doc.Entries[0].Title, "首条标题");
        Equal("第20000章 章节20000", doc.Entries[^1].Title, "末条标题");
        Check(doc.Notice != null && doc.Notice!.Contains("20000"), "Notice 应说明 20000 条截断: " + doc.Notice);
        Contains(doc.Description, "共 20000 条", "Description 条目数");
        Contains(doc.Entries[19999].Content, "第20000章", "第 20000 条正文");
        NotContains(AllText(doc), "这是第20001章", "第 20001 章正文应被截断");
    }

    private static Task TestMobiOpaqueTitle()
    {
        Check(MobiDocumentParser.LooksLikeOpaqueTitle("54d361e073144016b8585f2488b1b04c"), "32 位十六进制应识别为不透明书名");
        Check(MobiDocumentParser.LooksLikeOpaqueTitle("123e4567-e89b-12d3-a456-426614174000"), "GUID 应识别为不透明书名");
        Check(!MobiDocumentParser.LooksLikeOpaqueTitle("毛泽东选集"), "正常中文书名不应被判为哈希");
        Check(!MobiDocumentParser.LooksLikeOpaqueTitle("A Study in Scarlet"), "正常英文书名不应被判为哈希");
        return Task.CompletedTask;
    }

    private static async Task TestTextExtensions()
    {
        ImportedDocument upper = await ImportBytes(Encoding.UTF8.GetBytes("第一章 大写扩展名\n正文内容是中文。"), "SAMPLE.TXT");
        Equal("SAMPLE", upper.Name, "大写扩展名 Name");
        Equal(1, upper.Entries.Count, "大写扩展名条目数");
        Equal("第一章 大写扩展名", upper.Entries[0].Title, "大写扩展名标题");

        ImportedDocument text = await ImportBytes(Encoding.UTF8.GetBytes("这是一段使用 text 扩展名的正文，内容很短。"), "notes.text");
        Equal("notes", text.Name, ".text Name");
        Equal("TXT", text.SourceFormat, ".text SourceFormat");
        Equal(1, text.Entries.Count, ".text 条目数");
        Equal("notes", text.Entries[0].Title, ".text 单条标题");
    }

    private static async Task TestPdf()
    {
        ImportedDocument doc = await ImportFile("sample.pdf");
        Equal("PDF", doc.SourceFormat, "SourceFormat");
        Equal("📄", doc.Icon, "Icon");
        Equal("#2E6685", doc.Color, "Color");
        Equal(6, doc.Entries.Count, "Entries（2 个非空页 × 上/中/下 3 条，第 3 页空页应跳过）");
        Equal("第 1 页（上）", doc.Entries[0].Title, "E0 Title");
        Equal("第 1 页（中）", doc.Entries[1].Title, "E1 Title");
        Equal("第 1 页（下）", doc.Entries[2].Title, "E2 Title");
        Equal("第 2 页（上）", doc.Entries[3].Title, "E3 Title");
        Equal("第 2 页（中）", doc.Entries[4].Title, "E4 Title");
        Equal("第 2 页（下）", doc.Entries[5].Title, "E5 Title");
        Check(doc.Entries.All(e => e.Tags.Contains("PDF")), "Tags 应含 PDF");
        Check(doc.Entries.All(e => e.Content.Length > 0), "上/中/下三带正文都不应为空");
        string page1 = Flatten(doc.Entries.Take(3).Select(e => e.Content));
        string page2 = Flatten(doc.Entries.Skip(3).Take(3).Select(e => e.Content));
        if (FixtureGenerator.ChinesePdfGenerated)
        {
            Equal("知屿测试 PDF", doc.Name, "Name 取 PDF 元数据 Title");
            Contains(doc.Description, "PDF", "Description 含格式");
            Contains(doc.Description, "苏禾", "Description 含 Author");
            Contains(doc.Description, "共 6 条", "Description 含条目数");
            // 按词框几何分带时上带是标题，中带是章节名与首句；断言合并后的整页正文，避免绑定具体行数。
            Contains(page1, "知屿测试文档", "第 1 页标题行");
            Contains(page1, "第一章海风", "第 1 页章节行（中文间空格清理）");
            Contains(page1, "清晨的海风带着咸味，知屿岛的灯塔在雾中若隐若现。", "第 1 页中文正文");
            Contains(page1, "知屿岛", "第 1 页中文关键字");
            Contains(page1, "苏禾背着相机，沿着海岸线慢慢走去。", "第 1 页第二行中文正文");
            Contains(page1, "The quick brown fox jumps over the lazy dog.", "第 1 页英文词间距保留");
            NotContains(page1, "清 晨", "中文之间多余空格应清理");
            NotContains(page1, "知 屿", "中文之间多余空格应清理");
            NotContains(page2, "知屿测试文档", "第 2 页不应混入第 1 页");
            Contains(page2, "第二章灯塔", "第 2 页章节行");
            Contains(page2, "守塔人说，每一束灯光都要为夜航的船只点亮。", "第 2 页中文正文");
            Contains(page2, "夜航的船只", "第 2 页中文关键字");
            Contains(page2, "夜幕降临，灯塔的光柱在潮声中缓缓旋转。", "第 2 页末行中文正文");
        }
        else
        {
            Equal("Zhiyu Test PDF", doc.Name, "Name 取 PDF 元数据 Title（英文回退夹具）");
            Contains(doc.Description, "Su He", "Description 含 Author");
            Contains(page1, "morning sea breeze", "第 1 页英文正文");
            Contains(page1, "The quick brown fox jumps over the lazy dog.", "第 1 页英文长句");
            NotContains(page1, "Thequick", "英文单词不应粘连");
        }

        // PDF 忽略导入粒度：coarse 仍固定每页上/中/下 3 条。
        ImportedDocument coarse = await ImportFile("sample.pdf", DocumentChunkOptions.FromPreset("coarse"));
        Equal(6, coarse.Entries.Count, "PDF 不应受 coarse 粒度影响");
        Equal("第 1 页（上）", coarse.Entries[0].Title, "coarse PDF 首条标题");
        Equal(StripWhitespace(AllText(doc)), StripWhitespace(AllText(coarse)), "PDF 正文不应随粒度变化");
    }

    private static async Task TestPdfEnglish()
    {
        ImportedDocument doc = await ImportFile("sample-en.pdf");
        Equal("The Island Notes", doc.Name, "Name 取 PDF 元数据 Title");
        Contains(doc.Description, "PDF", "Description 含格式");
        Contains(doc.Description, "Su He", "Description 含 Author");
        Equal(6, doc.Entries.Count, "Entries（每页上/中/下 3 条）");
        Equal("第 1 页（上）", doc.Entries[0].Title, "E0 Title");
        Equal("第 1 页（中）", doc.Entries[1].Title, "E1 Title");
        Equal("第 1 页（下）", doc.Entries[2].Title, "E2 Title");
        Equal("第 2 页（上）", doc.Entries[3].Title, "E3 Title");
        Equal("第 2 页（中）", doc.Entries[4].Title, "E4 Title");
        Equal("第 2 页（下）", doc.Entries[5].Title, "E5 Title");
        string page1 = Flatten(doc.Entries.Take(3).Select(e => e.Content));
        string page2 = Flatten(doc.Entries.Skip(3).Take(3).Select(e => e.Content));
        Contains(page1, "The Island Notes", "第 1 页标题行");
        Contains(page1, "The quick brown fox jumps over the lazy dog.", "第 1 页英文句子词间距");
        Contains(page1, "Morning fog covered the harbour.", "第 1 页第二行");
        // 第 2 页只有两行，几何分带会出现空带，回退为整页顺序三段；合并后仍应得到完整句子。
        Contains(page2, "Chapter Two: The Lighthouse", "第 2 页标题行");
        Contains(page2, "Every evening the keeper climbed the stairs and lit the lamp.", "第 2 页英文正文");
        Equal(6, doc.Entries.Count, "第 2 页回退后仍固定 3 条");
        Check(doc.Entries.Skip(3).All(e => e.Content.Length > 0), "第 2 页上/中/下均非空");
        NotContains(AllText(doc), "Thequick", "英文单词不应粘连");
    }

    private static async Task TestPdfShortPages()
    {
        ImportedDocument doc = await ImportBytes(FixtureGenerator.BuildShortPagePdf(), "sample-short.pdf", null);
        Equal("Short Page PDF", doc.Name, "Name 取 PDF 元数据 Title");
        Equal(4, doc.Entries.Count, "2 字页 1 条 + 3 字页固定 3 条");
        Equal("第 1 页", doc.Entries[0].Title, "2 字页标题保留“第 N 页”");
        Equal("AB", doc.Entries[0].Content, "2 字页正文不应丢失");
        Equal("第 2 页（上）", doc.Entries[1].Title, "3 字页上带标题");
        Equal("第 2 页（中）", doc.Entries[2].Title, "3 字页中带标题");
        Equal("第 2 页（下）", doc.Entries[3].Title, "3 字页下带标题");
        Equal("X", doc.Entries[1].Content, "3 字页上带正文");
        Equal("Y", doc.Entries[2].Content, "3 字页中带正文");
        Equal("Z", doc.Entries[3].Content, "3 字页下带正文");
        Check(doc.Entries.All(e => e.Tags.Contains("PDF")), "Tags 应含 PDF");
    }

    private static async Task TestPdfLongBandSplit()
    {
        ImportedDocument doc = await ImportBytes(FixtureGenerator.BuildLongBandPdf(), "sample-tall.pdf", null);
        Equal("Long Band PDF", doc.Name, "Name 取 PDF 元数据 Title");
        Equal(6, doc.Entries.Count, "上/中/下三带各 >8000 字，应各续拆为 2 块");
        string[] expected =
        {
            "第 1 页（上）（1/2）", "第 1 页（上）（2/2）",
            "第 1 页（中）（1/2）", "第 1 页（中）（2/2）",
            "第 1 页（下）（1/2）", "第 1 页（下）（2/2）"
        };
        for (int i = 0; i < expected.Length; i++)
        {
            Equal(expected[i], doc.Entries[i].Title, $"第 {i + 1} 条标题");
            Check(doc.Entries[i].Content.Length <= 8000, $"第 {i + 1} 条正文超过 8000 字: {doc.Entries[i].Content.Length}");
            Check(doc.Entries[i].Content.Length > 0, "续拆后的块不应为空");
        }
        Check(doc.Entries.Take(6).All(e => e.Content.Length <= 8000), "续拆后每条正文都应不超过硬上限");
        Check(doc.Entries.All(e => e.Tags.Contains("PDF")), "Tags 应含 PDF");
    }

    private static async Task TestEpub()
    {
        ImportedDocument doc = await ImportFile("sample.epub");
        Equal("岛屿手记", doc.Name, "Name 取 dc:title");
        Equal("EPUB", doc.SourceFormat, "SourceFormat");
        Equal("📗", doc.Icon, "Icon");
        Equal("#2B6F63", doc.Color, "Color");
        Contains(doc.Description, "EPUB", "Description 含格式");
        Contains(doc.Description, "苏禾", "Description 含作者");
        Contains(doc.Description, "共 3 条", "Description 含条目数");
        Equal(3, doc.Entries.Count, "Entries（nav 文档 linear=no 应跳过）");
        Equal("第一章 潮声", doc.Entries[0].Title, "E0 标题取 h1");
        Equal("第二章 灯塔", doc.Entries[1].Title, "E1 标题取 NCX（优先于 <title>）");
        Equal("尾声", doc.Entries[2].Title, "E2 标题取 <title>（不同于书名）");
        Contains(doc.Entries[0].Content, "清晨的潮声拍打着礁石，& 海鸟掠过灯塔。", "E0 实体解码");
        Contains(doc.Entries[0].Content, "苏禾在岛上写下了第一行笔记。", "E0 正文");
        NotContains(doc.Entries[0].Content, "alert(", "E0 应剔除 script");
        NotContains(doc.Entries[0].Content, "color: red", "E0 应剔除 style");
        Contains(doc.Entries[1].Content, "灯塔的光划破夜雾", "E1 正文");
        Contains(doc.Entries[1].Content, "守塔人敲响了钟。\n远处传来汽笛声。", "E1 <br> 转段落");
        Contains(doc.Entries[1].Content, "这里记录着 A & B 的暗号，以及…未完的航程。", "E1 命名实体解码");
        NotContains(doc.Entries[1].Content, "alert(", "E1 应剔除 script");
        NotContains(doc.Entries[1].Content, "SVG_TEXT", "E1 应剔除 svg");
        NotContains(doc.Entries[1].Content, "&nbsp;", "E1 不应残留实体");
        NotContains(doc.Entries[1].Content, "&amp;", "E1 不应残留实体");
        Contains(doc.Entries[2].Content, "潮水退去，知屿岛重归宁静。", "E2 正文");
        NotContains(AllText(doc), "目录", "nav 文档不应进入正文");
        Check(doc.Entries.All(e => e.Tags.Contains("EPUB")), "Tags 应含 EPUB");
    }

    private static async Task TestEpubChunkGranularity()
    {
        byte[] bytes = FixtureGenerator.BuildLongChapterEpub(240);
        ImportedDocument fine = await ImportBytes(bytes, "long-chapter.epub", DocumentChunkOptions.Default);
        ImportedDocument medium = await ImportBytes(bytes, "long-chapter.epub", DocumentChunkOptions.FromPreset("medium"));
        ImportedDocument coarse = await ImportBytes(bytes, "long-chapter.epub", DocumentChunkOptions.FromPreset("coarse"));

        Equal("粒度测试 EPUB", fine.Name, "EPUB Name");
        Equal("EPUB", fine.SourceFormat, "EPUB SourceFormat");
        Check(fine.Entries.Count > medium.Entries.Count, $"EPUB fine 应比 medium 多: fine={fine.Entries.Count}, medium={medium.Entries.Count}");
        Check(medium.Entries.Count > coarse.Entries.Count, $"EPUB medium 应比 coarse 多: medium={medium.Entries.Count}, coarse={coarse.Entries.Count}");
        Check(fine.Entries.Count >= 8, "长章节按 fine 应拆成较多条，实际 " + fine.Entries.Count);
        Check(coarse.Entries.Count >= 2, "长章节按 coarse 也不应整章一条，实际 " + coarse.Entries.Count);
        Check(fine.Entries.All(e => e.Title.StartsWith("第一章 长章", StringComparison.Ordinal)), "EPUB 标题应保留章节名: " + Titles(fine));
        Equal($"第一章 长章（1/{fine.Entries.Count}）", fine.Entries[0].Title, "EPUB 多块标题应带（i/n）");
        Equal($"第一章 长章（1/{coarse.Entries.Count}）", coarse.Entries[0].Title, "EPUB coarse 标题应带（i/n）");
        CheckGranularity(fine, 300, 800, "EPUB fine");
        CheckGranularity(medium, 800, 1600, "EPUB medium");
        CheckGranularity(coarse, 2200, 3000, "EPUB coarse");
        Equal(StripWhitespace(AllText(fine)), StripWhitespace(AllText(coarse)), "EPUB 不同粒度正文应一致");
        Contains(AllText(fine), "这是用于验证导入粒度切分的第240句正文", "EPUB 末句不应丢失");
        Contains(AllText(coarse), "这是用于验证导入粒度切分的第240句正文", "EPUB coarse 末句不应丢失");
    }

    private static async Task TestMobiChunkGranularity()
    {
        string plain = FixtureGenerator.BuildLongChapterPlainText(240);
        string html = "<html><head><title>粒度测试 MOBI</title></head><body><h1>第一章 长章</h1><p>" + plain + "</p></body></html>";

        foreach ((string ext, byte[] bytes, string label) in new (string, byte[], string)[]
        {
            (".mobi", MobiFixtureBuilder.BuildMobi6("粒度测试 MOBI", "苏禾", html), "MOBI6"),
            (".azw3", MobiFixtureBuilder.BuildKf8Azw3(
                "粒度测试 AZW3", "苏禾",
                new[] { ("第一章 长章", "<h1>第一章 长章</h1><p>" + plain + "</p>") },
                new[] { "粒度测试 AZW3" }), "KF8")
        })
        {
            ImportedDocument fine = await ImportBytes(bytes, "long-chapter" + ext, DocumentChunkOptions.Default);
            ImportedDocument medium = await ImportBytes(bytes, "long-chapter" + ext, DocumentChunkOptions.FromPreset("medium"));
            ImportedDocument coarse = await ImportBytes(bytes, "long-chapter" + ext, DocumentChunkOptions.FromPreset("coarse"));

            Check(fine.Entries.Count > medium.Entries.Count, $"{label} fine 应比 medium 多: fine={fine.Entries.Count}, medium={medium.Entries.Count}");
            Check(medium.Entries.Count > coarse.Entries.Count, $"{label} medium 应比 coarse 多: medium={medium.Entries.Count}, coarse={coarse.Entries.Count}");
            Check(fine.Entries.Count >= 8, $"{label} 长章节按 fine 应拆成较多条，实际 {fine.Entries.Count}");
            Check(coarse.Entries.Count >= 2, $"{label} 长章节按 coarse 不应整章一条，实际 {coarse.Entries.Count}");
            Check(fine.Entries.All(e => e.Title.StartsWith("第一章 长章", StringComparison.Ordinal)), $"{label} 标题应保留章节名: {Titles(fine)}");
            Equal($"第一章 长章（1/{fine.Entries.Count}）", fine.Entries[0].Title, $"{label} 多块标题应带（i/n）");
            Equal($"第一章 长章（1/{coarse.Entries.Count}）", coarse.Entries[0].Title, $"{label} coarse 标题应带（i/n）");
            CheckGranularity(fine, 300, 800, label + " fine");
            CheckGranularity(medium, 800, 1600, label + " medium");
            CheckGranularity(coarse, 2200, 3000, label + " coarse");
            Equal(StripWhitespace(AllText(fine)), StripWhitespace(AllText(coarse)), $"{label} 不同粒度正文应一致");
            Contains(AllText(fine), "这是用于验证导入粒度切分的第240句正文", $"{label} 末句不应丢失");
        }
    }

    private static async Task TestDrmEpub()
    {
        await ExpectError("sample-drm.epub", File.ReadAllBytes(Path.Combine(_dir, "sample-drm.epub")), "DRM", "加密");
    }

    private static async Task TestBadEpub()
    {
        await ExpectError("sample-bad.epub", File.ReadAllBytes(Path.Combine(_dir, "sample-bad.epub")), "container.xml");
    }

    private static async Task TestScanEpub()
    {
        await ExpectError("sample-scan.epub", File.ReadAllBytes(Path.Combine(_dir, "sample-scan.epub")), "未找到可提取的正文文字");
    }

    private static async Task TestFontObfuscation()
    {
        ImportedDocument doc = await ImportBytes(FixtureGenerator.BuildFontObfuscatedEpub(), "sample-obfuscated.epub");
        Equal("岛屿手记", doc.Name, "Name");
        Equal(3, doc.Entries.Count, "字体混淆不应阻止导入");
    }

    private static async Task TestZipBomb()
    {
        await ExpectError("sample-bomb.epub", FixtureGenerator.BuildOversizedEntryEpub(), "过大");
    }

    private static async Task TestPubRejected()
    {
        byte[] epubBytes = File.ReadAllBytes(Path.Combine(_dir, "sample.epub"));
        try
        {
            ImportedDocument doc = await DocumentImporter.ImportAsync(epubBytes, "sample.pub");
            throw new Exception($"期望 .pub 被拒绝但导入成功（Name={doc.Name}, entries={doc.Entries.Count}）");
        }
        catch (DocumentImportException ex)
        {
            Contains(ex.Message, "暂不支持 .pub 格式", ".pub 错误提示");
            Contains(ex.Message, "当前支持 TXT、MD、PDF、EPUB、MOBI、AZW、AZW3", "错误提示只列 EPUB 及现有格式");
        }
        await ExpectError("SAMPLE.PUB", epubBytes, "暂不支持 .pub 格式", "当前支持 TXT、MD、PDF、EPUB、MOBI、AZW、AZW3");
        Check(!File.Exists(Path.Combine(_dir, "sample.pub")), "旧夹具 sample.pub 应已删除");
        Check(!File.Exists(Path.Combine(_dir, "sample-publisher.pub")), "旧夹具 sample-publisher.pub 应已删除");
        Check(File.Exists(Path.Combine(_dir, "sample.epub")), "EPUB 夹具 sample.epub 应保留");
        ImportedDocument epub = await ImportFile("sample.epub");
        Equal("岛屿手记", epub.Name, "sample.epub Name");
        Equal(3, epub.Entries.Count, "sample.epub Entries");
    }

    private static async Task TestMobi()
    {
        ImportedDocument doc = await ImportFile("sample.mobi");
        Equal("知屿测试 MOBI", doc.Name, "Name 取 EXTH 书名");
        Equal("MOBI", doc.SourceFormat, "SourceFormat");
        Equal("📘", doc.Icon, "Icon");
        Equal("#3D5A80", doc.Color, "Color");
        Equal(2, doc.Entries.Count, "Entries");
        Equal("第一章 海风", doc.Entries[0].Title, "E0 Title");
        Equal("第二章 灯塔", doc.Entries[1].Title, "E1 Title");
        Contains(doc.Entries[0].Content, "知屿岛的灯塔在雾中若隐若现", "E0 正文");
        Contains(doc.Entries[1].Content, "夜航的船只点亮", "E1 正文");
        Contains(doc.Entries[1].Content, "灯塔在潮声中缓缓旋转", "E1 正文");
        Contains(doc.Description, "MOBI6", "Description 含 MOBI6");
        Contains(doc.Description, "苏禾", "Description 含作者");
        Check(doc.Entries.All(e => e.Tags.Contains("MOBI")), "Tags 应含 MOBI");
        NotContains(AllText(doc), "\uFFFD", "不应出现替换符");
    }

    private static async Task TestTrailerMobi()
    {
        ImportedDocument doc = await ImportFile("sample-trailer.mobi");
        Equal("知屿测试 MOBI 尾部数据", doc.Name, "Name");
        Equal(2, doc.Entries.Count, "Entries");
        Equal("第一章 海风", doc.Entries[0].Title, "E0 Title");
        Equal("第二章 灯塔", doc.Entries[1].Title, "E1 Title");
        Contains(doc.Entries[0].Content, "知屿岛的灯塔在雾中若隐若现", "E0 正文");
        NotContains(AllText(doc), "TRAILER", "尾部数据不应进入正文");
        Check(doc.Entries.All(e => e.Tags.Contains("MOBI")), "Tags 应含 MOBI");
    }

    private static async Task TestHuffMobi()
    {
        ImportedDocument doc = await ImportFile("sample-huff.mobi");
        Equal("知屿测试 HUFF MOBI", doc.Name, "Name");
        Equal(2, doc.Entries.Count, "Entries");
        Equal("第一章 压缩", doc.Entries[0].Title, "E0 Title");
        Equal("第二章 解压", doc.Entries[1].Title, "E1 Title");
        Contains(doc.Entries[0].Content, "HUFF/CDIC 压缩", "E0 正文");
        Contains(doc.Entries[0].Content, "知屿岛的灯塔依然清晰", "E0 正文");
        Contains(doc.Entries[1].Content, "没有图片二进制混入正文", "E1 正文");
        Contains(doc.Description, "MOBI6", "Description 含 MOBI6");
        NotContains(AllText(doc), "\uFFFD", "不应出现替换符");
    }

    private static async Task TestAzw()
    {
        ImportedDocument doc = await ImportFile("sample.azw");
        Equal("知屿测试 AZW", doc.Name, "Name");
        Equal("AZW", doc.SourceFormat, "SourceFormat");
        Equal("📙", doc.Icon, "Icon");
        Equal("#7A4E2D", doc.Color, "Color");
        Equal(2, doc.Entries.Count, "Entries");
        Equal("第一章 海风", doc.Entries[0].Title, "E0 Title");
        Contains(doc.Entries[0].Content, "知屿岛的灯塔在雾中若隐若现", "E0 正文");
        Contains(doc.Description, "AZW", "Description 含 AZW");
        Contains(doc.Description, "MOBI6", "Description 说明 MOBI6 正文");
        Check(doc.Entries.All(e => e.Tags.Contains("AZW")), "Tags 应含 AZW");
    }

    private static async Task TestKf8()
    {
        ImportedDocument doc = await ImportFile("sample-kf8.azw3");
        Equal("知屿测试 AZW3", doc.Name, "Name 取 EXTH 书名");
        Equal("AZW", doc.SourceFormat, "SourceFormat");
        Equal("📙", doc.Icon, "Icon");
        Equal("#7A4E2D", doc.Color, "Color");
        Equal(3, doc.Entries.Count, "Entries");
        Equal("第一章 雾港", doc.Entries[0].Title, "E0 标题取 h1");
        Equal("第二章 星图", doc.Entries[1].Title, "E1 标题取 <title>（不同于书名）");
        Equal("第三章 归汐", doc.Entries[2].Title, "E2 标题取 h2");
        Contains(doc.Entries[0].Content, "KF8 正文从这里开始", "E0 正文");
        Contains(doc.Entries[1].Content, "守塔人记下了潮汐的时间", "E1 正文");
        Contains(doc.Entries[2].Content, "星图被重新折好", "E2 正文");
        NotContains(AllText(doc), "body { margin", "CSS flow 不应进入正文");
        Contains(doc.Description, "AZW3", "Description 含 AZW3");
        Contains(doc.Description, "KF8", "Description 说明 KF8 正文");
        Contains(doc.Description, "苏禾", "Description 含作者");
        Check(doc.Entries.All(e => e.Tags.Contains("AZW")), "Tags 应含 AZW");
    }

    private static async Task TestHybrid()
    {
        ImportedDocument doc = await ImportFile("sample-hybrid.azw3");
        Equal("知屿测试 混合 AZW3", doc.Name, "Name");
        Equal("AZW", doc.SourceFormat, "SourceFormat");
        Equal(2, doc.Entries.Count, "Entries（应来自 MOBI6 前半部分）");
        Equal("第一章 旧格式", doc.Entries[0].Title, "E0 Title");
        Equal("第二章 旧格式续", doc.Entries[1].Title, "E1 Title");
        Contains(doc.Entries[0].Content, "MOBI6 正文仍然优先", "E0 正文来自 MOBI6");
        NotContains(AllText(doc), "KF8_PART_TEXT", "不应读取后半部分 KF8 正文");
        Contains(doc.Description, "MOBI6", "Description 说明 MOBI6 正文");
        Contains(doc.Description, "AZW3", "Description 含 AZW3");
        NotContains(doc.Description, "KF8 正文", "Description 不应声称 KF8");
    }

    private static async Task TestDrmMobi()
    {
        await ExpectError("sample-drm.mobi", File.ReadAllBytes(Path.Combine(_dir, "sample-drm.mobi")), "DRM", "加密");
    }

    private static async Task TestCorrupt()
    {
        await ExpectError("sample-corrupt.pdf", File.ReadAllBytes(Path.Combine(_dir, "sample-corrupt.pdf")), "PDF");
        await ExpectError("sample-corrupt.mobi", File.ReadAllBytes(Path.Combine(_dir, "sample-corrupt.mobi")), "无效或已损坏");
        await ExpectError("sample-corrupt.epub", File.ReadAllBytes(Path.Combine(_dir, "sample-corrupt.epub")), "ZIP");
    }

    private static async Task TestArguments()
    {
        await ExpectError("x.txt", null, "未选择文件");
        await ExpectError("x.txt", Array.Empty<byte>(), "为空");
        await ExpectError("big.txt", new byte[DocumentImporter.MaxFileBytes + 1], "40MB");
        await ExpectError("data.json", Encoding.UTF8.GetBytes("{}"), "请使用知识库 JSON 导入");
        await ExpectError("DATA.JSON", Encoding.UTF8.GetBytes("{}"), "请使用知识库 JSON 导入");
        await ExpectError("x.docx", Encoding.UTF8.GetBytes("x"), "暂不支持", ".docx");
        await ExpectError("noext", Encoding.UTF8.GetBytes("x"), "扩展名");
        await ExpectError("blank.txt", Encoding.UTF8.GetBytes("  \n\n\t "), "没有可导入的文字内容");
    }

    private static async Task TestRealMobi()
    {
        ImportedDocument doc = await ImportFile("real-a-study-in-scarlet.mobi");
        Equal("A Study in Scarlet", doc.Name, "Name");
        Equal("MOBI", doc.SourceFormat, "SourceFormat");
        Equal("📘", doc.Icon, "Icon");
        Contains(doc.Description, "MOBI6", "Description 含 MOBI6");
        Contains(doc.Description, "Arthur Conan Doyle", "Description 含作者");
        Check(doc.Entries.Count > 20, "真实长篇应产生较多条目，实际 " + doc.Entries.Count);
        string all = AllText(doc);
        Contains(all, "Sherlock Holmes", "正文关键字");
        Contains(all, "SCIENCE OF DEDUCTION", "章节正文关键字");
        Contains(all, "LAURISTON GARDENS MYSTERY", "章节正文关键字");
        NotContains(all, "\uFFFD", "不应出现替换符");
        Check(doc.Entries.Any(e => e.Title.Contains("CHAPTER I")), "应有 CHAPTER I 章节标题，实际: " + Titles(doc));
        Check(doc.Entries.Any(e => e.Title.Contains("PART I")), "应有 PART I 标题");
        Check(doc.Entries.Any(e => e.Content.Length >= 600), "应有长度接近 fine 切块目标的条目");
        Check(doc.Entries.All(e => e.Content.Length <= 800), "fine 每条应不超过 800 字");
    }

    private static async Task TestRealAzw3()
    {
        ImportedDocument doc = await ImportFile("real-a-study-in-scarlet.azw3");
        Equal("A Study in Scarlet", doc.Name, "Name");
        Equal("AZW", doc.SourceFormat, "SourceFormat");
        Equal("📙", doc.Icon, "Icon");
        Equal("#7A4E2D", doc.Color, "Color");
        Contains(doc.Description, "KF8", "Description 说明 KF8 正文");
        Contains(doc.Description, "Arthur Conan Doyle", "Description 含作者");
        Check(doc.Entries.Count > 20, "真实长篇应产生较多条目，实际 " + doc.Entries.Count);
        string all = AllText(doc);
        Contains(all, "Sherlock Holmes", "正文关键字");
        Contains(all, "CHAPTER I. MR. SHERLOCK HOLMES.", "章节标题进入正文");
        Contains(all, "THE SCIENCE OF DEDUCTION", "章节正文关键字");
        Contains(all, "LAURISTON GARDENS MYSTERY", "章节正文关键字");
        NotContains(all, "\uFFFD", "不应出现替换符");
        NotContains(all, "body { margin", "CSS flow 不应进入正文");
        Check(doc.Entries.Any(e => e.Title.Contains("CHAPTER I. MR. SHERLOCK HOLMES.")), "应有 CHAPTER I 章节标题，实际: " + Titles(doc));
        Check(doc.Entries.Any(e => e.Content.Length >= 600), "应有长度接近 fine 切块目标的条目");
        Check(doc.Entries.All(e => e.Content.Length <= 800), "fine 每条应不超过 800 字");
    }

    private static async Task TestRealEpub()
    {
        ImportedDocument doc = await ImportFile("real-a-study-in-scarlet.epub");
        Equal("A Study in Scarlet", doc.Name, "Name");
        Equal("EPUB", doc.SourceFormat, "SourceFormat");
        Equal("📗", doc.Icon, "Icon");
        Equal("#2B6F63", doc.Color, "Color");
        Contains(doc.Description, "EPUB", "Description 含 EPUB");
        Contains(doc.Description, "Arthur Conan Doyle", "Description 含作者");
        Check(doc.Entries.Count > 20, "真实长篇应产生较多条目，实际 " + doc.Entries.Count);
        string all = AllText(doc);
        Contains(all, "Sherlock Holmes", "正文关键字");
        Contains(all, "CHAPTER I. MR. SHERLOCK HOLMES.", "章节标题进入正文");
        Contains(all, "THE SCIENCE OF DEDUCTION", "章节正文关键字");
        NotContains(all, "\uFFFD", "不应出现替换符");
        Check(doc.Entries.Any(e => e.Title.Contains("CHAPTER I. MR. SHERLOCK HOLMES.")), "应有 CHAPTER I 章节标题，实际: " + Titles(doc));
        Check(doc.Entries.Any(e => e.Content.Length >= 600), "应有长度接近 fine 切块目标的条目");
        Check(doc.Entries.All(e => e.Content.Length <= 800), "fine 每条应不超过 800 字");
    }

    private static async Task PrintDigest()
    {
        string[] names =
        {
            "sample-zh.txt", "sample-gbk.txt", "sample-unchaptered.txt", "sample-utf16.txt", "sample.md",
            "sample.pdf", "sample-en.pdf", "sample-short.pdf", "sample-tall.pdf", "sample.epub", "sample.mobi", "sample-trailer.mobi",
            "sample-huff.mobi", "sample.azw", "sample-kf8.azw3", "sample-hybrid.azw3",
            "real-a-study-in-scarlet.mobi", "real-a-study-in-scarlet.azw3", "real-a-study-in-scarlet.epub"
        };
        Console.WriteLine("=== 夹具导入摘要（Name | 条目数 | SourceFormat | 首条标题 | 关键正文） ===");
        foreach (string name in names)
        {
            string path = Path.Combine(_dir, name);
            if (!File.Exists(path))
            {
                Console.WriteLine($"{name} | 缺失");
                continue;
            }
            try
            {
                ImportedDocument doc = await DocumentImporter.ImportAsync(File.ReadAllBytes(path), name);
                string firstContent = doc.Entries[0].Content.Replace("\n", " ").Replace("\r", " ");
                if (firstContent.Length > 70) firstContent = firstContent[..70];
                Console.WriteLine($"{name} | {doc.Name} | {doc.Entries.Count} | {doc.SourceFormat} | {doc.Entries[0].Title} | {firstContent}…");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"{name} | 导入失败: {ex.Message}");
            }
        }
    }

    private static string ResolveFixturesDir(string[] args)
    {
        if (args.Length > 0 && !string.IsNullOrWhiteSpace(args[0])) return Path.GetFullPath(args[0]);
        string cwd = Directory.GetCurrentDirectory();
        var candidates = new List<string>
        {
            Path.Combine(cwd, "tests", "fixtures", "docs"),
            Path.Combine(cwd, "fixtures", "docs"),
            Path.GetFullPath(Path.Combine(cwd, "..", "fixtures", "docs"))
        };
        DirectoryInfo? dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 8 && dir != null; i++, dir = dir.Parent)
        {
            candidates.Add(Path.Combine(dir.FullName, "tests", "fixtures", "docs"));
            candidates.Add(Path.Combine(dir.FullName, "fixtures", "docs"));
        }
        foreach (string candidate in candidates)
        {
            if (File.Exists(Path.Combine(candidate, "real-README.md"))) return Path.GetFullPath(candidate);
        }
        return Path.GetFullPath(Path.Combine(cwd, "tests", "fixtures", "docs"));
    }
}
