using System.Buffers.Binary;
using System.Numerics;
using System.Text;

namespace ZhiYu.Services.Documents;

internal sealed class MobiPalmDatabase
{
    private readonly byte[] _data;
    private readonly int[] _offsets;

    private MobiPalmDatabase(byte[] data, int[] offsets, string type, string creator, string name)
    {
        _data = data;
        _offsets = offsets;
        Type = type;
        Creator = creator;
        DatabaseName = name;
    }

    public int RecordCount => _offsets.Length - 1;

    public string Type { get; }

    public string Creator { get; }

    public string DatabaseName { get; }

    public static MobiPalmDatabase Open(byte[] data)
    {
        if (data.Length < 78) throw new MobiFormatException("short palm database header");
        int count = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(76));
        if (count <= 0 || 78 + count * 8 > data.Length) throw new MobiFormatException("invalid record table");

        var offsets = new int[count + 1];
        for (int i = 0; i < count; i++)
        {
            uint offset = BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(78 + i * 8));
            if (offset > (uint)data.Length) throw new MobiFormatException("record offset out of range");
            offsets[i] = (int)offset;
        }
        offsets[count] = data.Length;
        for (int i = 0; i < count; i++)
        {
            if (offsets[i] < 78 || offsets[i] > offsets[i + 1]) throw new MobiFormatException("invalid record offsets");
        }

        string type = Encoding.ASCII.GetString(data, 60, 4);
        string creator = Encoding.ASCII.GetString(data, 64, 4);
        string name = Encoding.Latin1.GetString(data, 0, 32).TrimEnd('\0').Trim();
        return new MobiPalmDatabase(data, offsets, type, creator, name);
    }

    public byte[] GetRecord(int index)
    {
        if (index < 0 || index >= RecordCount) throw new MobiFormatException("record index out of range");
        int start = _offsets[index];
        int end = _offsets[index + 1];
        if (start < 0 || end < start || end > _data.Length) throw new MobiFormatException("invalid record bounds");
        var result = new byte[end - start];
        Buffer.BlockCopy(_data, start, result, 0, end - start);
        return result;
    }
}

internal sealed class MobiHeaderInfo
{
    public byte[] Section0 { get; set; } = Array.Empty<byte>();
    public bool HasMobiHeader { get; set; }
    public int Compression { get; set; }
    public long TextLength { get; set; }
    public int TextRecordCount { get; set; }
    public int CryptoType { get; set; }
    public int Version { get; set; }
    public int CodePage { get; set; } = 1252;
    public int MobiHeaderLength { get; set; }
    public int HuffRecordOffset { get; set; } = -1;
    public int HuffRecordCount { get; set; }
    public int ExtraFlags { get; set; }
    public int SkelIndex { get; set; } = -1;
    public int FragIndex { get; set; } = -1;
    public int FdstIndex { get; set; } = -1;
    public int FdstCount { get; set; }
    public int NcxIndex { get; set; } = -1;
    public int GuideIndex { get; set; } = -1;
    public string? FullName { get; set; }
    public string? UpdatedTitle { get; set; }
    public List<string> Authors { get; set; } = new();

    public string? FinalTitle => !string.IsNullOrWhiteSpace(UpdatedTitle) ? UpdatedTitle : FullName;

    public static MobiHeaderInfo Read(MobiPalmDatabase db)
    {
        byte[] s0 = db.GetRecord(0);
        if (s0.Length < 16) throw new MobiFormatException("section 0 too short");
        var header = new MobiHeaderInfo { Section0 = s0 };
        header.Compression = BinaryPrimitives.ReadUInt16BigEndian(s0.AsSpan(0));
        header.TextLength = BinaryPrimitives.ReadUInt32BigEndian(s0.AsSpan(4));
        header.TextRecordCount = BinaryPrimitives.ReadUInt16BigEndian(s0.AsSpan(8));
        header.CryptoType = BinaryPrimitives.ReadUInt16BigEndian(s0.AsSpan(12));
        header.HasMobiHeader = s0.Length >= 20 && s0[16] == (byte)'M' && s0[17] == (byte)'O' && s0[18] == (byte)'B' && s0[19] == (byte)'I';
        if (!header.HasMobiHeader) return header;
        if (s0.Length < 0xF8) throw new MobiFormatException("MOBI header too short");

        uint mobiLength = BinaryPrimitives.ReadUInt32BigEndian(s0.AsSpan(0x14));
        if (mobiLength == 0 || 16L + mobiLength > s0.Length) throw new MobiFormatException("invalid MOBI header length");
        header.MobiHeaderLength = (int)mobiLength;
        header.CodePage = (int)BinaryPrimitives.ReadUInt32BigEndian(s0.AsSpan(0x1C));
        header.Version = (int)BinaryPrimitives.ReadUInt32BigEndian(s0.AsSpan(0x24));
        int minVersion = (int)BinaryPrimitives.ReadUInt32BigEndian(s0.AsSpan(0x68));
        header.HuffRecordOffset = ReadField(s0, 0x70);
        header.HuffRecordCount = (int)Math.Min(BinaryPrimitives.ReadUInt32BigEndian(s0.AsSpan(0x74)), 1024u);
        uint exthFlags = BinaryPrimitives.ReadUInt32BigEndian(s0.AsSpan(0x80));
        if (header.MobiHeaderLength >= 0xE4 && (header.Version >= 5 || minVersion >= 5))
        {
            header.ExtraFlags = BinaryPrimitives.ReadUInt16BigEndian(s0.AsSpan(0xF2));
        }
        if (header.Version >= 8)
        {
            if (s0.Length < 0x108) throw new MobiFormatException("KF8 header too short");
            header.FdstIndex = ReadField(s0, 0xC0);
            header.FdstCount = (int)Math.Min(BinaryPrimitives.ReadUInt32BigEndian(s0.AsSpan(0xC4)), 1024u);
            header.FragIndex = ReadField(s0, 0xF8);
            header.SkelIndex = ReadField(s0, 0xFC);
            header.NcxIndex = ReadField(s0, 0xF4);
            header.GuideIndex = ReadField(s0, 0x104);
        }
        else
        {
            header.NcxIndex = ReadField(s0, 0xF4);
        }

        int codePage = header.CodePage <= 0 ? 1252 : header.CodePage;
        uint titleOffset = BinaryPrimitives.ReadUInt32BigEndian(s0.AsSpan(0x54));
        uint titleLength = BinaryPrimitives.ReadUInt32BigEndian(s0.AsSpan(0x58));
        if (titleLength > 0 && titleOffset <= (uint)s0.Length && titleLength <= (uint)s0.Length - titleOffset)
        {
            string name = DocumentText.CollapseInline(Decode(s0, (int)titleOffset, (int)titleLength, codePage).Trim('\0'));
            if (name.Length > 0) header.FullName = name;
        }

        if ((exthFlags & 0x40) != 0)
        {
            int exthStart = 16 + header.MobiHeaderLength;
            if (exthStart + 12 <= s0.Length && HasTag(s0, exthStart, "EXTH"))
            {
                uint exthLength = BinaryPrimitives.ReadUInt32BigEndian(s0.AsSpan(exthStart + 4));
                uint recordCount = BinaryPrimitives.ReadUInt32BigEndian(s0.AsSpan(exthStart + 8));
                long exthEnd = Math.Min((long)exthStart + exthLength, s0.Length);
                if (exthEnd < exthStart + 12) exthEnd = s0.Length;
                int pos = exthStart + 12;
                int limit = (int)Math.Min(recordCount, 4096u);
                for (int r = 0; r < limit; r++)
                {
                    if (pos + 8 > exthEnd) break;
                    uint recordType = BinaryPrimitives.ReadUInt32BigEndian(s0.AsSpan(pos));
                    uint recordSize = BinaryPrimitives.ReadUInt32BigEndian(s0.AsSpan(pos + 4));
                    if (recordSize < 8 || pos + (long)recordSize > exthEnd) break;
                    int dataStart = pos + 8;
                    int dataLength = (int)recordSize - 8;
                    if (recordType == 100)
                    {
                        string author = DocumentText.CollapseInline(Decode(s0, dataStart, dataLength, codePage).Trim('\0'));
                        if (author.Length > 0) header.Authors.Add(author);
                    }
                    else if (recordType == 503)
                    {
                        string title = DocumentText.CollapseInline(Decode(s0, dataStart, dataLength, codePage).Trim('\0'));
                        if (title.Length > 0) header.UpdatedTitle = title;
                    }
                    pos += (int)recordSize;
                }
            }
        }
        return header;
    }

    private static int ReadField(byte[] data, int offset)
    {
        if (offset < 0 || offset + 4 > data.Length) return -1;
        uint value = BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(offset));
        if (value == 0xFFFFFFFF || value > int.MaxValue) return -1;
        return (int)value;
    }

    private static bool HasTag(byte[] data, int offset, string tag)
    {
        if (offset < 0 || offset + 4 > data.Length) return false;
        return data[offset] == (byte)tag[0] && data[offset + 1] == (byte)tag[1] && data[offset + 2] == (byte)tag[2] && data[offset + 3] == (byte)tag[3];
    }

    private static string Decode(byte[] data, int offset, int count, int codePage)
    {
        if (count <= 0) return "";
        try
        {
            Encoding encoding = codePage switch
            {
                65001 => new UTF8Encoding(false, false),
                1252 => Encoding.GetEncoding(1252),
                0 => Encoding.GetEncoding(1252),
                _ => Encoding.GetEncoding(codePage)
            };
            return encoding.GetString(data, offset, count);
        }
        catch (Exception)
        {
            return Encoding.UTF8.GetString(data, offset, count);
        }
    }
}

internal static class MobiDocumentParser
{
    private const int MaxRawBytes = 96 * 1024 * 1024;
    private const string DrmMessage = "该电子书已加密（DRM 保护），不支持导入或解密。请使用无 DRM 的 MOBI/AZW/AZW3 文件。";
    private const string InvalidBookMessage = "电子书文件无效或已损坏，无法读取。请确认文件是完整的 MOBI/AZW/AZW3 文件，或转换为 EPUB/TXT 后重试。";
    private const string InvalidKf8Message = "该 AZW3/KF8 电子书的正文结构无法识别（可能已损坏或为不支持的变体），未能提取正文。请转换为 EPUB/TXT 后重试。";
    private const string NoTextMessage = "未能从该电子书中提取到正文文字。文件可能只包含图片、为空或格式不受支持，请更换文件后重试。";

    public static ParsedDocument Parse(byte[] data, string fileName, string ext, DocumentChunkOptions chunkOptions, CancellationToken ct)
    {
        DocumentText.RegisterEncodings();
        string formatName = ext switch { ".azw" => "AZW", ".azw3" => "AZW3", _ => "MOBI" };
        bool isAzw = ext != ".mobi";
        string tag = isAzw ? "AZW" : "MOBI";
        string icon = isAzw ? "📙" : "📘";
        string color = isAzw ? "#7A4E2D" : "#3D5A80";

        MobiPalmDatabase database;
        try
        {
            database = MobiPalmDatabase.Open(data);
        }
        catch (MobiFormatException)
        {
            throw new DocumentImportException(InvalidBookMessage);
        }
        bool isBookMobi = database.Type == "BOOK" && database.Creator == "MOBI";
        bool isPalmDoc = database.Type == "TEXt" && database.Creator == "REAd";
        if (!isBookMobi && !isPalmDoc)
        {
            throw new DocumentImportException("该文件不是受支持的 MOBI/AZW 电子书（Palm 数据库类型不受支持）。请使用标准的 MOBI、AZW 或 AZW3 文件。");
        }

        MobiHeaderInfo header;
        try
        {
            header = MobiHeaderInfo.Read(database);
        }
        catch (MobiFormatException)
        {
            throw new DocumentImportException(InvalidBookMessage);
        }
        if (header.CryptoType != 0)
        {
            throw new DocumentImportException(DrmMessage);
        }
        if (header.Compression != 1 && header.Compression != 2 && header.Compression != 17480)
        {
            throw new DocumentImportException(InvalidBookMessage);
        }
        if (header.TextRecordCount <= 0 || header.TextRecordCount > database.RecordCount - 1)
        {
            throw new DocumentImportException(InvalidBookMessage);
        }

        bool useKf8 = header.Version >= 8 && header.FdstCount > 1 && header.FdstIndex >= 0 && header.SkelIndex >= 0 && header.FragIndex >= 0;
        string? bookTitle = DocumentText.CollapseInline(header.FinalTitle);
        // 有些 MOBI 的内部书名/文件名字段是 32 位哈希或 GUID；这类值不是可读书名，
        // 回退到上传文件名，避免知识库与来源卡片显示一串无意义的十六进制。
        if (bookTitle.Length == 0 || LooksLikeOpaqueTitle(bookTitle)) bookTitle = null;
        string author = DocumentText.JoinAuthors(header.Authors);
        string bookName = bookTitle ?? DocumentText.CleanText(DocumentText.GetFileBaseName(fileName));
        if (bookName.Length == 0)
        {
            string dbName = DocumentText.CollapseInline(database.DatabaseName);
            bookName = dbName.Length > 0 ? dbName : "未命名文档";
        }

        try
        {
            ct.ThrowIfCancellationRequested();
            byte[] rawml = ExtractRawText(database, header, ct);

            if (useKf8)
            {
                List<(string FileName, byte[] Data)> parts = Kf8TextBuilder.Rebuild(database, header, rawml);
                var entries = new List<ImportedDocumentEntry>();
                bool truncated = false;
                int sectionNo = 0;
                int codePage = header.CodePage <= 0 ? 1252 : header.CodePage;
                foreach ((string _, byte[] partBytes) in parts)
                {
                    ct.ThrowIfCancellationRequested();
                    string partHtml = Decode(partBytes, codePage);
                    HtmlExtractionResult extracted = HtmlTextExtractor.Extract(partHtml);
                    string text = extracted.Text;
                    if (text.Length == 0) continue;
                    sectionNo++;
                    string title = PickTitle(extracted, bookTitle, sectionNo);
                    List<string> chunks = DocumentText.SplitIntoChunks(text, chunkOptions.SoftMax, chunkOptions.SoftMin, chunkOptions.HardMax);
                    for (int i = 0; i < chunks.Count; i++)
                    {
                        if (entries.Count >= DocumentText.MaxEntries)
                        {
                            truncated = true;
                            break;
                        }
                        string entryTitle = chunks.Count == 1
                            ? title
                            : DocumentText.LimitWithSuffix(title, $"（{i + 1}/{chunks.Count}）");
                        entries.Add(new ImportedDocumentEntry
                        {
                            Title = entryTitle,
                            Content = chunks[i],
                            Tags = new List<string> { tag }
                        });
                    }
                    if (truncated) break;
                }
                if (entries.Count == 0) throw new DocumentImportException(NoTextMessage);
                return new ParsedDocument
                {
                    Title = bookTitle,
                    Author = author.Length > 0 ? author : null,
                    FormatLabel = $"{formatName} 电子书（KF8 正文）",
                    SourceFormat = isAzw ? "AZW" : "MOBI",
                    Icon = icon,
                    Color = color,
                    Tag = tag,
                    Entries = entries,
            Notice = truncated ? $"电子书内容较多，已仅导入前 {DocumentText.MaxEntries} 条，其余章节已省略。" : null
                };
            }

            if (header.TextLength > 0 && header.TextLength < rawml.LongLength)
            {
                rawml = rawml[..(int)header.TextLength];
            }
            string decoded = Decode(rawml, header.CodePage <= 0 ? 1252 : header.CodePage);
            string plain = decoded.IndexOf('<') >= 0
                ? HtmlTextExtractor.Extract(decoded).Text
                : DocumentText.CleanText(decoded);
            if (plain.Length == 0) throw new DocumentImportException(NoTextMessage);
            var (entries2, notice) = TextDocumentParser.BuildEntriesFromPlainText(plain, bookName, false, tag, chunkOptions, ct);
            if (entries2.Count == 0) throw new DocumentImportException(NoTextMessage);
            return new ParsedDocument
            {
                Title = bookTitle,
                Author = author.Length > 0 ? author : null,
                FormatLabel = $"{formatName} 电子书（MOBI6 正文）",
                SourceFormat = isAzw ? "AZW" : "MOBI",
                Icon = icon,
                Color = color,
                Tag = tag,
                Entries = entries2,
                Notice = notice
            };
        }
        catch (DocumentImportException)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (MobiFormatException)
        {
            throw new DocumentImportException(useKf8 ? InvalidKf8Message : InvalidBookMessage);
        }
        catch (Exception)
        {
            throw new DocumentImportException(useKf8 ? InvalidKf8Message : InvalidBookMessage);
        }
    }

    private static string PickTitle(HtmlExtractionResult extracted, string? bookTitle, int sectionNo)
    {
        string heading = extracted.Headings.Select(DocumentText.CollapseInline).FirstOrDefault(h => h.Length > 0) ?? "";
        if (heading.Length > 0) return DocumentText.Limit(heading, 80);
        string docTitle = DocumentText.CollapseInline(extracted.Title);
        if (docTitle.Length > 0 && (bookTitle == null || !docTitle.Equals(bookTitle, StringComparison.OrdinalIgnoreCase)))
        {
            return DocumentText.Limit(docTitle, 80);
        }
        return $"第 {sectionNo} 节";
    }

    private static byte[] ExtractRawText(MobiPalmDatabase database, MobiHeaderInfo header, CancellationToken ct)
    {
        HuffCdicDecompressor? huff = null;
        if (header.Compression == 17480)
        {
            if (header.HuffRecordOffset < 0 || header.HuffRecordCount <= 1 || header.HuffRecordOffset + header.HuffRecordCount > database.RecordCount)
            {
                throw new MobiFormatException("missing huff records");
            }
            huff = new HuffCdicDecompressor();
            huff.LoadHuff(database.GetRecord(header.HuffRecordOffset));
            for (int i = 1; i < header.HuffRecordCount; i++)
            {
                huff.LoadCdic(database.GetRecord(header.HuffRecordOffset + i));
            }
        }

        using var raw = new MemoryStream();
        for (int i = 0; i < header.TextRecordCount; i++)
        {
            ct.ThrowIfCancellationRequested();
            byte[] record = database.GetRecord(1 + i);
            byte[] trimmed = TrimTrailingData(record, header.ExtraFlags);
            byte[] chunk = header.Compression switch
            {
                1 => trimmed,
                2 => PalmDocDecompressor.Decompress(trimmed, MaxRawBytes),
                17480 => huff!.Decompress(trimmed),
                _ => throw new MobiFormatException("unsupported compression")
            };
            if (raw.Length + chunk.Length > MaxRawBytes) throw new MobiFormatException("text too large");
            raw.Write(chunk, 0, chunk.Length);
        }
        return raw.ToArray();
    }

    private static byte[] TrimTrailingData(byte[] record, int extraFlags)
    {
        if (extraFlags == 0) return record;
        int multibyte = extraFlags & 1;
        int trailers = BitOperations.PopCount((uint)(extraFlags >> 1));
        int length = record.Length;
        for (int i = 0; i < trailers && length > 0; i++)
        {
            int size = GetTrailingDataSize(record, length);
            if (size <= 0) break;
            if (size > length)
            {
                length = 0;
                break;
            }
            length -= size;
        }
        if (multibyte != 0 && length > 0)
        {
            int size = (record[length - 1] & 3) + 1;
            if (size > length) size = length;
            length -= size;
        }
        if (length == record.Length) return record;
        var result = new byte[length];
        Buffer.BlockCopy(record, 0, result, 0, length);
        return result;
    }

    private static int GetTrailingDataSize(byte[] record, int length)
    {
        int value = 0;
        int start = Math.Max(0, length - 4);
        for (int i = start; i < length; i++)
        {
            int b = record[i];
            if ((b & 0x80) != 0) value = 0;
            value = (value << 7) | (b & 0x7F);
        }
        return value;
    }

    private static string Decode(byte[] data, int codePage)
    {
        if (data.Length == 0) return "";
        try
        {
            Encoding encoding = codePage switch
            {
                65001 => new UTF8Encoding(false, false),
                1252 => Encoding.GetEncoding(1252),
                0 => Encoding.GetEncoding(1252),
                _ => Encoding.GetEncoding(codePage)
            };
            return encoding.GetString(data);
        }
        catch (Exception)
        {
            return Encoding.UTF8.GetString(data);
        }
    }

    internal static bool LooksLikeOpaqueTitle(string? title)
    {
        if (string.IsNullOrWhiteSpace(title)) return true;
        string value = title.Trim();
        if (Guid.TryParse(value, out _)) return true;
        if (value.Length < 16) return false;
        for (int i = 0; i < value.Length; i++)
        {
            if (!Uri.IsHexDigit(value[i])) return false;
        }
        return true;
    }
}
