using System.IO.Compression;
using System.Text;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

namespace DocParserProbe;

internal static class FixtureGenerator
{
    public const string MobiTitle = "知屿测试 MOBI";
    public const string MobiAuthor = "苏禾";
    public const string MobiHtml =
        "<html><head><title>知屿测试 MOBI</title></head><body>" +
        "<h1>第一章 海风</h1><p>清晨的海风带着咸味，知屿岛的灯塔在雾中若隐若现。</p><p>苏禾背着相机沿着海岸线走去。</p>" +
        "<h1>第二章 灯塔</h1><p>守塔人说，每一束灯光都要为夜航的船只点亮。</p><p>夜色降临，灯塔在潮声中缓缓旋转。</p>" +
        "</body></html>";

    public const string HuffTitle = "知屿测试 HUFF MOBI";
    public const string HuffHtml =
        "<html><head><title>知屿测试 HUFF MOBI</title></head><body>" +
        "<h1>第一章 压缩</h1><p>这本电子书使用 HUFF/CDIC 压缩，知屿岛的灯塔依然清晰。</p>" +
        "<h1>第二章 解压</h1><p>文字被完整还原，没有图片二进制混入正文。</p>" +
        "</body></html>";

    public const string Kf8Title = "知屿测试 AZW3";
    public static readonly (string Title, string BodyHtml)[] Kf8Parts =
    {
        ("第一章 雾港", "<h1>第一章 雾港</h1><p>清晨的雾停在知屿岛的港口，KF8 正文从这里开始。</p>"),
        ("第二章 星图", "<p>灯塔的光穿过雾层，守塔人记下了潮汐的时间。</p>"),
        ("第三章 归汐", "<h2>第三章 归汐</h2><p>潮水退去，星图被重新折好，放回抽屉。</p>")
    };
    public static readonly string[] Kf8DocTitles = { Kf8Title, "第二章 星图", Kf8Title };

    public const string HybridTitle = "知屿测试 混合 AZW3";
    public const string HybridMobiHtml =
        "<html><head><title>知屿测试 混合 AZW3</title></head><body>" +
        "<h1>第一章 旧格式</h1><p>MOBI6 正文仍然优先，混合文件应当读取这一部分。</p>" +
        "<h1>第二章 旧格式续</h1><p>这是前半部分的最后一节内容。</p>" +
        "</body></html>";

    public static bool ChinesePdfGenerated { get; private set; }

    public static void GenerateAll(string dir)
    {
        Directory.CreateDirectory(dir);
        foreach (string legacy in new[] { "sample.pub", "sample-publisher.pub" })
        {
            string legacyPath = Path.Combine(dir, legacy);
            if (File.Exists(legacyPath)) File.Delete(legacyPath);
        }
        WriteTextFixtures(dir);
        WriteEpubFixtures(dir);
        WritePdfFixtures(dir);
        WriteMobiFixtures(dir);
        WriteErrorFixtures(dir);
    }

    private static void Write(string dir, string name, byte[] data)
    {
        File.WriteAllBytes(Path.Combine(dir, name), data);
    }

    private static void Write(string dir, string name, string content, Encoding? encoding = null)
    {
        File.WriteAllBytes(Path.Combine(dir, name), (encoding ?? new UTF8Encoding(false)).GetBytes(content));
    }

    private static void WriteTextFixtures(string dir)
    {
        const string zh =
            "海风与岛屿\n" +
            "作者：知屿测试组\n" +
            "\n" +
            "第一章 海风\n" +
            "清晨的海风带着咸味，知屿岛的灯塔在雾中若隐若现。苏禾背着相机，沿着海岸线慢慢走去。\n" +
            "\n" +
            "礁石上停着几只白色的海鸟，它们并不怕人。潮水退去后，沙滩上留下了细碎的贝壳。\n" +
            "\n" +
            "第二章 灯塔\n" +
            "守塔人说，每一束灯光都要为夜航的船只点亮。夜幕降临，灯塔的光柱在潮声中缓缓旋转。\n" +
            "\n" +
            "苏禾在灯塔下写完了第一页笔记，又抬头望了望远处的海面。\n" +
            "\n" +
            "第三章 归途\n" +
            "清晨的渡船靠上了码头。苏禾回头望了一眼灯塔，把它记进了这本小小的岛屿手记。\n";
        Write(dir, "sample-zh.txt", zh, new UTF8Encoding(true));

        var gbk = new StringBuilder();
        for (int i = 1; i <= 120; i++)
        {
            gbk.Append("第").Append(i).Append("段：潮水在礁石间来回，竹影在风里轻轻摇晃。守岛人把今天的见闻写进笔记，又把纸页晾在檐下。远处传来归航的钟声，像在提醒人们天色将晚。");
            gbk.Append("海风从码头吹来，带着咸味和一点晒干的海藻气息。\n\n");
        }
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        Write(dir, "sample-gbk.txt", gbk.ToString(), Encoding.GetEncoding(936));

        var unchaptered = new StringBuilder();
        unchaptered.Append("这是一份没有章节标题的长文，讲述知屿岛上一位守岛人的日常。\n\n");
        for (int i = 1; i <= 200; i++)
        {
            unchaptered.Append("这是第").Append(i).Append("次潮声拍打礁石，守岛人把一只纸船放进水里，看着它慢慢漂向归航的渔船。");
        }
        unchaptered.Append("\n\n");
        for (int i = 1; i <= 100; i++)
        {
            unchaptered.Append("第").Append(i).Append("盏灯在雾里亮起，远处的海面像一张被风轻轻掀起的信纸。");
        }
        Write(dir, "sample-unchaptered.txt", unchaptered.ToString());

        const string utf16Text =
            "第一章 晨雾\n" +
            "清晨的雾气笼罩着码头，远处的灯塔只剩下一个模糊的轮廓。\n" +
            "\n" +
            "第二章 归港\n" +
            "午后的渡船缓缓靠岸，岛上的人们收起晾晒的渔网。\n";
        Write(dir, "sample-utf16.txt", Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes(utf16Text)).ToArray());

        const string markdown =
            "# 岛上笔记\n" +
            "\n" +
            "这是开篇说明，记下一些关于知屿岛的零散印象。\n" +
            "\n" +
            "## 第一章 潮声\n" +
            "\n" +
            "清晨的潮声拍打着礁石。\n" +
            "\n" +
            "```text\n" +
            "# 这不是标题，而是代码块里的内容\n" +
            "```\n" +
            "\n" +
            "## 第二章 灯塔\n" +
            "\n" +
            "灯塔的光划破夜雾，守塔人敲响了钟。\n";
        Write(dir, "sample.md", markdown);
    }

    private static List<(string Path, byte[] Data)> BuildSampleEpubFiles()
    {
        const string container =
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" +
            "<container version=\"1.0\" xmlns=\"urn:oasis:names:tc:opendocument:xmlns:container\"><rootfiles>" +
            "<rootfile full-path=\"OEBPS/content.opf\" media-type=\"application/oebps-package+xml\"/></rootfiles></container>";
        const string opf =
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" +
            "<package xmlns=\"http://www.idpf.org/2007/opf\" version=\"3.0\" unique-identifier=\"bookid\">" +
            "<metadata xmlns:dc=\"http://purl.org/dc/elements/1.1/\">" +
            "<dc:identifier id=\"bookid\">urn:uuid:zhiyu-test</dc:identifier>" +
            "<dc:title>岛屿手记</dc:title><dc:creator>苏禾</dc:creator><dc:language>zh-CN</dc:language></metadata>" +
            "<manifest>" +
            "<item id=\"ncx\" href=\"toc.ncx\" media-type=\"application/x-dtbncx+xml\"/>" +
            "<item id=\"nav\" href=\"Text/nav.xhtml\" media-type=\"application/xhtml+xml\" properties=\"nav\"/>" +
            "<item id=\"ch1\" href=\"Text/ch1.xhtml\" media-type=\"application/xhtml+xml\"/>" +
            "<item id=\"ch2\" href=\"Text/ch2.xhtml\" media-type=\"application/xhtml+xml\"/>" +
            "<item id=\"ch3\" href=\"Text/ch3.xhtml\" media-type=\"application/xhtml+xml\"/>" +
            "</manifest>" +
            "<spine toc=\"ncx\"><itemref idref=\"ch1\"/><itemref idref=\"ch2\"/><itemref idref=\"nav\" linear=\"no\"/><itemref idref=\"ch3\"/></spine>" +
            "</package>";
        const string ncx =
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" +
            "<ncx xmlns=\"http://www.daisy.org/z3986/2005/ncx/\" version=\"2005-1\"><head><meta name=\"dtb:uid\" content=\"urn:uuid:zhiyu-test\"/></head>" +
            "<docTitle><text>岛屿手记</text></docTitle><navMap>" +
            "<navPoint id=\"n1\" playOrder=\"1\"><navLabel><text>第一章 潮声</text></navLabel><content src=\"Text/ch1.xhtml\"/></navPoint>" +
            "<navPoint id=\"n2\" playOrder=\"2\"><navLabel><text>第二章 灯塔</text></navLabel><content src=\"Text/ch2.xhtml\"/></navPoint>" +
            "</navMap></ncx>";
        const string ch1 =
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" +
            "<html xmlns=\"http://www.w3.org/1999/xhtml\"><head><title>岛屿手记</title></head><body>" +
            "<h1>第一章 潮声</h1>" +
            "<p>清晨的潮声拍打着礁石，&amp; 海鸟掠过灯塔。</p>" +
            "<p>苏禾在岛上写下了第一行笔记。</p>" +
            "<script>alert(\"xss\")</script><style>.x { color: red; }</style>" +
            "</body></html>";
        const string ch2 =
            "<!DOCTYPE html>\n" +
            "<html><head><title>未命名小节</title></head><body>" +
            "<p>灯塔的光划破夜雾&nbsp;— 守塔人敲响了钟。<br>远处传来汽笛声。</p>" +
            "<p>这里记录着 A &amp; B 的暗号，以及&hellip;未完的航程。</p>" +
            "<script>alert(\"bad\")</script>" +
            "<svg><text>SVG_TEXT_SHOULD_NOT_APPEAR</text></svg>" +
            "</body></html>";
        const string ch3 =
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" +
            "<html xmlns=\"http://www.w3.org/1999/xhtml\"><head><title>尾声</title></head><body>" +
            "<p>潮水退去，知屿岛重归宁静。归途上，苏禾回头望了一眼灯塔。</p></body></html>";
        const string nav =
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" +
            "<html xmlns=\"http://www.w3.org/1999/xhtml\" xmlns:epub=\"http://www.idpf.org/2007/ops\"><head><title>目录</title></head><body>" +
            "<nav epub:type=\"toc\"><ol><li><a href=\"ch1.xhtml\">第一章 潮声</a></li><li><a href=\"ch2.xhtml\">第二章 灯塔</a></li></ol></nav>" +
            "</body></html>";
        return new List<(string, byte[])>
        {
            ("mimetype", Encoding.ASCII.GetBytes("application/epub+zip")),
            ("META-INF/container.xml", Utf8(container)),
            ("OEBPS/content.opf", Utf8(opf)),
            ("OEBPS/toc.ncx", Utf8(ncx)),
            ("OEBPS/Text/ch1.xhtml", Utf8(ch1)),
            ("OEBPS/Text/ch2.xhtml", Utf8(ch2)),
            ("OEBPS/Text/ch3.xhtml", Utf8(ch3)),
            ("OEBPS/Text/nav.xhtml", Utf8(nav))
        };
    }

    private static byte[] Utf8(string text) => Encoding.UTF8.GetBytes(text);

    private static byte[] BuildZip(IEnumerable<(string Path, byte[] Data)> files)
    {
        using var memory = new MemoryStream();
        using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach ((string path, byte[] data) in files)
            {
                ZipArchiveEntry entry = archive.CreateEntry(path, CompressionLevel.Optimal);
                using Stream stream = entry.Open();
                stream.Write(data, 0, data.Length);
            }
        }
        return memory.ToArray();
    }

    private static byte[] BuildZip(params (string Path, string Content)[] files)
    {
        return BuildZip(files.Select(f => (f.Path, Utf8(f.Content))));
    }

    private static void WriteEpubFixtures(string dir)
    {
        List<(string Path, byte[] Data)> sample = BuildSampleEpubFiles();
        byte[] sampleBytes = BuildZip(sample);
        Write(dir, "sample.epub", sampleBytes);

        byte[] drmEncryption = Utf8(
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" +
            "<encryption xmlns=\"urn:oasis:names:tc:opendocument:xmlns:container\" xmlns:enc=\"http://www.w3.org/2001/04/xmlenc#\">" +
            "<enc:EncryptedData><enc:EncryptionMethod Algorithm=\"http://www.w3.org/2001/04/xmlenc#aes128-cbc\"/>" +
            "<enc:CipherData><enc:CipherReference URI=\"OEBPS/Text/ch1.xhtml\"/></enc:CipherData></enc:EncryptedData></encryption>");
        var drmFiles = new List<(string Path, byte[] Data)>(sample) { ("META-INF/encryption.xml", drmEncryption) };
        Write(dir, "sample-drm.epub", BuildZip(drmFiles));

        byte[] badBytes = BuildZip(("mimetype", "application/epub+zip"), ("hello.txt", "这不是一个 EPUB"));
        Write(dir, "sample-bad.epub", badBytes);

        const string scanContainer =
            "<?xml version=\"1.0\" encoding=\"utf-8\"?><container version=\"1.0\" xmlns=\"urn:oasis:names:tc:opendocument:xmlns:container\"><rootfiles>" +
            "<rootfile full-path=\"OEBPS/content.opf\" media-type=\"application/oebps-package+xml\"/></rootfiles></container>";
        const string scanOpf =
            "<?xml version=\"1.0\" encoding=\"utf-8\"?><package xmlns=\"http://www.idpf.org/2007/opf\" version=\"3.0\" unique-identifier=\"bookid\">" +
            "<metadata xmlns:dc=\"http://purl.org/dc/elements/1.1/\"><dc:identifier id=\"bookid\">urn:uuid:zhiyu-scan</dc:identifier>" +
            "<dc:title>扫描测试</dc:title><dc:creator>苏禾</dc:creator><dc:language>zh-CN</dc:language></metadata>" +
            "<manifest><item id=\"img\" href=\"Images/pic.png\" media-type=\"image/png\"/><item id=\"p1\" href=\"Text/p1.xhtml\" media-type=\"application/xhtml+xml\"/></manifest>" +
            "<spine><itemref idref=\"p1\"/></spine></package>";
        const string scanPage =
            "<?xml version=\"1.0\" encoding=\"utf-8\"?><html xmlns=\"http://www.w3.org/1999/xhtml\"><head><title>扫描测试</title></head>" +
            "<body><div><img src=\"../Images/pic.png\" alt=\"扫描页\"/></div><script>var hidden = \"SCRIPT_TEXT\";</script></body></html>";
        byte[] tinyPng = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==");
        Write(dir, "sample-scan.epub", BuildZip(new List<(string, byte[])>
        {
            ("mimetype", Encoding.ASCII.GetBytes("application/epub+zip")),
            ("META-INF/container.xml", Utf8(scanContainer)),
            ("OEBPS/content.opf", Utf8(scanOpf)),
            ("OEBPS/Text/p1.xhtml", Utf8(scanPage)),
            ("OEBPS/Images/pic.png", tinyPng)
        }));
    }

    private static void WritePdfFixtures(string dir)
    {
        ChinesePdfGenerated = TryBuildChinesePdf();
        if (ChinesePdfGenerated)
        {
            Write(dir, "sample.pdf", BuildChinesePdf());
        }
        else
        {
            Write(dir, "sample.pdf", BuildFallbackEnglishPdf());
        }
        Write(dir, "sample-en.pdf", BuildEnglishPdf());
        Write(dir, "sample-short.pdf", BuildShortPagePdf());
        Write(dir, "sample-tall.pdf", BuildLongBandPdf());
    }

    private static bool TryBuildChinesePdf()
    {
        try
        {
            byte[] bytes = BuildChinesePdf();
            return bytes.Length > 0;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static byte[] BuildChinesePdf()
    {
        string[] candidates = { @"C:\Windows\Fonts\Deng.ttf", @"C:\Windows\Fonts\Dengb.ttf" };
        string? fontPath = candidates.FirstOrDefault(File.Exists);
        if (fontPath == null) throw new FileNotFoundException("no usable Chinese font found");
        byte[] fontBytes = File.ReadAllBytes(fontPath);
        var builder = new PdfDocumentBuilder();
        if (!builder.CanUseTrueTypeFont(fontBytes, out _)) throw new InvalidOperationException("font cannot be embedded by PdfPig writer");
        var font = builder.AddTrueTypeFont(fontBytes);
        builder.DocumentInformation.Title = "知屿测试 PDF";
        builder.DocumentInformation.Author = "苏禾";

        PdfPageBuilder page1 = builder.AddPage(595, 842);
        double y = 780;
        page1.AddText("知屿测试文档", 22, new PdfPoint(60, y), font);
        y -= 44;
        page1.AddText("第一章 海风", 15, new PdfPoint(60, y), font);
        y -= 30;
        page1.AddText("清晨的海风带着咸味，知屿岛的灯塔在雾中若隐若现。", 12, new PdfPoint(60, y), font);
        y -= 24;
        page1.AddText("苏禾背着相机，沿着海岸线慢慢走去。", 12, new PdfPoint(60, y), font);
        y -= 24;
        page1.AddText("The quick brown fox jumps over the lazy dog.", 12, new PdfPoint(60, y), font);

        PdfPageBuilder page2 = builder.AddPage(595, 842);
        y = 780;
        page2.AddText("第二章 灯塔", 15, new PdfPoint(60, y), font);
        y -= 30;
        page2.AddText("守塔人说，每一束灯光都要为夜航的船只点亮。", 12, new PdfPoint(60, y), font);
        y -= 24;
        page2.AddText("夜幕降临，灯塔的光柱在潮声中缓缓旋转。", 12, new PdfPoint(60, y), font);

        builder.AddPage(595, 842);
        return builder.Build();
    }

    private static byte[] BuildFallbackEnglishPdf()
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        builder.DocumentInformation.Title = "Zhiyu Test PDF";
        builder.DocumentInformation.Author = "Su He";
        PdfPageBuilder page1 = builder.AddPage(595, 842);
        page1.AddText("The Island Notes", 20, new PdfPoint(60, 780), font);
        page1.AddText("The morning sea breeze carries a salty smell.", 12, new PdfPoint(60, 740), font);
        page1.AddText("The quick brown fox jumps over the lazy dog.", 12, new PdfPoint(60, 716), font);
        PdfPageBuilder page2 = builder.AddPage(595, 842);
        page2.AddText("Chapter Two", 16, new PdfPoint(60, 780), font);
        page2.AddText("The lighthouse keeper lit the lamp at dusk.", 12, new PdfPoint(60, 740), font);
        return builder.Build();
    }

    private static byte[] BuildEnglishPdf()
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        builder.DocumentInformation.Title = "The Island Notes";
        builder.DocumentInformation.Author = "Su He";
        PdfPageBuilder page1 = builder.AddPage(595, 842);
        page1.AddText("The Island Notes", 20, new PdfPoint(60, 780), font);
        page1.AddText("The quick brown fox jumps over the lazy dog.", 12, new PdfPoint(60, 740), font);
        page1.AddText("Morning fog covered the harbour.", 12, new PdfPoint(60, 716), font);
        PdfPageBuilder page2 = builder.AddPage(595, 842);
        page2.AddText("Chapter Two: The Lighthouse", 16, new PdfPoint(60, 780), font);
        page2.AddText("Every evening the keeper climbed the stairs and lit the lamp.", 12, new PdfPoint(60, 740), font);
        return builder.Build();
    }

    /// <summary>第 1 页只有 2 个字符，第 2 页只有 3 个字符；用于验证 PDF 的短文边界。</summary>
    public static byte[] BuildShortPagePdf()
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        builder.DocumentInformation.Title = "Short Page PDF";
        builder.DocumentInformation.Author = "Su He";
        PdfPageBuilder page1 = builder.AddPage(595, 842);
        page1.AddText("AB", 12, new PdfPoint(60, 780), font);
        PdfPageBuilder page2 = builder.AddPage(595, 842);
        page2.AddText("XYZ", 12, new PdfPoint(60, 780), font);
        return builder.Build();
    }

    /// <summary>
    /// 单页高 2300pt，上/中/下三带各约 9k–10k 字符（无标点长行），
    /// 用于验证单带超过 8000 字时仍需续拆并追加（i/n）。
    /// </summary>
    public static byte[] BuildLongBandPdf()
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        builder.DocumentInformation.Title = "Long Band PDF";
        builder.DocumentInformation.Author = "Su He";
        PdfPageBuilder page = builder.AddPage(595, 2300);
        page.AddText("TOP", 12, new PdfPoint(60, 2250), font);
        string line = new string('a', 80);
        double y = 2200;
        for (int i = 0; i < 360; i++)
        {
            page.AddText(line, 8, new PdfPoint(60, y), font);
            y -= 5.5;
        }
        page.AddText("BOTTOM", 12, new PdfPoint(60, 100), font);
        return builder.Build();
    }

    private static void WriteMobiFixtures(string dir)
    {
        Write(dir, "sample.mobi", MobiFixtureBuilder.BuildMobi6(MobiTitle, MobiAuthor, MobiHtml));
        Write(dir, "sample-trailer.mobi", MobiFixtureBuilder.BuildMobi6WithTrailer("知屿测试 MOBI 尾部数据", MobiAuthor, MobiHtml));
        Write(dir, "sample-huff.mobi", MobiFixtureBuilder.BuildHuffMobi6(HuffTitle, MobiAuthor, HuffHtml));
        Write(dir, "sample-drm.mobi", MobiFixtureBuilder.BuildDrmMobi6("知屿测试 DRM MOBI", MobiAuthor, MobiHtml));
        Write(dir, "sample.azw", MobiFixtureBuilder.BuildMobi6("知屿测试 AZW", MobiAuthor, MobiHtml));
        Write(dir, "sample-kf8.azw3", MobiFixtureBuilder.BuildKf8Azw3(Kf8Title, MobiAuthor, Kf8Parts, Kf8DocTitles));
        Write(dir, "sample-hybrid.azw3", MobiFixtureBuilder.BuildHybridAzw3(
            HybridTitle, MobiAuthor, HybridMobiHtml,
            "知屿测试 混合 AZW3（KF8 部分）", MobiAuthor,
            new[]
            {
                ("第一章 新格式", "<h1>第一章 新格式</h1><p>KF8_PART_TEXT 这一部分不应被优先读取。</p>")
            }));
    }

    private static void WriteErrorFixtures(string dir)
    {
        Write(dir, "sample-corrupt.pdf", "这只是一个被改名的文本文件，不是 PDF。");
        Write(dir, "sample-corrupt.mobi", "this is not a mobi file at all");
        Write(dir, "sample-corrupt.epub", "this is not a zip archive at all");
    }

    public static byte[] BuildFontObfuscatedEpub()
    {
        List<(string Path, byte[] Data)> files = BuildSampleEpubFiles();
        byte[] encryption = Utf8(
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" +
            "<encryption xmlns=\"urn:oasis:names:tc:opendocument:xmlns:container\" xmlns:enc=\"http://www.w3.org/2001/04/xmlenc#\">" +
            "<enc:EncryptedData><enc:EncryptionMethod Algorithm=\"http://www.idpf.org/2008/embedding\"/>" +
            "<enc:CipherData><enc:CipherReference URI=\"OEBPS/Fonts/font.otf\"/></enc:CipherData></enc:EncryptedData></encryption>");
        files.Add(("META-INF/encryption.xml", encryption));
        return BuildZip(files);
    }

    public static byte[] BuildOversizedEntryEpub()
    {
        string big = new string('a', 9 * 1024 * 1024);
        const string container =
            "<?xml version=\"1.0\" encoding=\"utf-8\"?><container version=\"1.0\" xmlns=\"urn:oasis:names:tc:opendocument:xmlns:container\"><rootfiles>" +
            "<rootfile full-path=\"OEBPS/content.opf\" media-type=\"application/oebps-package+xml\"/></rootfiles></container>";
        const string opf =
            "<?xml version=\"1.0\" encoding=\"utf-8\"?><package xmlns=\"http://www.idpf.org/2007/opf\" version=\"3.0\" unique-identifier=\"bookid\">" +
            "<metadata xmlns:dc=\"http://purl.org/dc/elements/1.1/\"><dc:identifier id=\"bookid\">urn:uuid:zhiyu-bomb</dc:identifier>" +
            "<dc:title>超大条目</dc:title><dc:creator>苏禾</dc:creator><dc:language>zh-CN</dc:language></metadata>" +
            "<manifest><item id=\"c1\" href=\"c1.xhtml\" media-type=\"application/xhtml+xml\"/></manifest><spine><itemref idref=\"c1\"/></spine></package>";
        string page = "<?xml version=\"1.0\" encoding=\"utf-8\"?><html xmlns=\"http://www.w3.org/1999/xhtml\"><head><title>大</title></head><body><p>" + big + "</p></body></html>";
        return BuildZip(
            ("mimetype", "application/epub+zip"),
            ("META-INF/container.xml", container),
            ("OEBPS/content.opf", opf),
            ("OEBPS/c1.xhtml", page));
    }

    public static byte[] BuildText(string content, Encoding? encoding = null)
    {
        encoding ??= new UTF8Encoding(false);
        byte[] body = encoding.GetBytes(content);
        return encoding.GetPreamble().Concat(body).ToArray();
    }

    /// <summary>
    /// 生成用于验证章节级切块粒度的长正文：每句都以中文句号结尾，无章节标题，
    /// 便于断言 fine / medium / coarse / custom 的软下限与软上限。
    /// </summary>
    public static string BuildLongChapterPlainText(int sentenceCount = 240)
    {
        var sb = new StringBuilder();
        for (int i = 1; i <= sentenceCount; i++)
        {
            sb.Append("这是用于验证导入粒度切分的第").Append(i)
                .Append("句正文，守岛人沿着海岸线记录潮汐与灯塔的变化。");
        }
        return sb.ToString();
    }

    /// <summary>单章节长正文 EPUB，用于验证 EPUB 章节正文也会按导入粒度拆分。</summary>
    public static byte[] BuildLongChapterEpub(int sentenceCount = 240)
    {
        string body = BuildLongChapterPlainText(sentenceCount);
        const string container =
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" +
            "<container version=\"1.0\" xmlns=\"urn:oasis:names:tc:opendocument:xmlns:container\"><rootfiles>" +
            "<rootfile full-path=\"OEBPS/content.opf\" media-type=\"application/oebps-package+xml\"/></rootfiles></container>";
        const string opf =
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" +
            "<package xmlns=\"http://www.idpf.org/2007/opf\" version=\"3.0\" unique-identifier=\"bookid\">" +
            "<metadata xmlns:dc=\"http://purl.org/dc/elements/1.1/\">" +
            "<dc:identifier id=\"bookid\">urn:uuid:zhiyu-granularity</dc:identifier>" +
            "<dc:title>粒度测试 EPUB</dc:title><dc:creator>苏禾</dc:creator><dc:language>zh-CN</dc:language></metadata>" +
            "<manifest><item id=\"c1\" href=\"Text/c1.xhtml\" media-type=\"application/xhtml+xml\"/></manifest>" +
            "<spine><itemref idref=\"c1\"/></spine></package>";
        string chapter =
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" +
            "<html xmlns=\"http://www.w3.org/1999/xhtml\"><head><title>第一章 长章</title></head><body>" +
            "<h1>第一章 长章</h1><p>" + body + "</p></body></html>";
        return BuildZip(
            ("mimetype", "application/epub+zip"),
            ("META-INF/container.xml", container),
            ("OEBPS/content.opf", opf),
            ("OEBPS/Text/c1.xhtml", chapter));
    }
}
