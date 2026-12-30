using System.Buffers.Binary;
using System.Globalization;
using System.Text;

namespace DocParserProbe;

internal static class MobiFixtureBuilder
{
    private static readonly byte[] MultibyteBytes = { 0x41, 0x42, 0x42 };
    private static readonly byte[] TrailerBytes = Encoding.ASCII.GetBytes("TRAILER!").Concat(new byte[] { 0x89 }).ToArray();

    public static byte[] BuildMobi6(string title, string author, string html)
    {
        return BuildPalm("zhiyu-mobi6", BuildMobi6Records(title, author, html, 2, 0, true, 0, false));
    }

    public static byte[] BuildMobi6WithTrailer(string title, string author, string html)
    {
        return BuildPalm("zhiyu-trailer", BuildMobi6Records(title, author, html, 2, 3, true, 0, false));
    }

    public static byte[] BuildHuffMobi6(string title, string author, string html)
    {
        return BuildPalm("zhiyu-huff", BuildMobi6Records(title, author, html, 17480, 0, true, 0, false));
    }

    public static byte[] BuildDrmMobi6(string title, string author, string html)
    {
        return BuildPalm("zhiyu-drm", BuildMobi6Records(title, author, html, 2, 0, true, 2, false));
    }

    public static byte[] BuildKf8Azw3(string title, string author, IReadOnlyList<(string Title, string BodyHtml)> parts, IReadOnlyList<string>? docTitles = null)
    {
        return BuildPalm("zhiyu-kf8", BuildKf8Records(title, author, parts, 0, docTitles));
    }

    public static byte[] BuildHybridAzw3(string mobi6Title, string mobi6Author, string mobi6Html, string kf8Title, string kf8Author, IReadOnlyList<(string Title, string BodyHtml)> kf8Parts)
    {
        List<byte[]> mobi6Records = BuildMobi6Records(mobi6Title, mobi6Author, mobi6Html, 2, 0, true, 0, true);
        int boundary = mobi6Records.Count;
        List<byte[]> kf8Records = BuildKf8Records(kf8Title, kf8Author, kf8Parts, boundary, null);
        var all = new List<byte[]>(mobi6Records);
        all.AddRange(kf8Records);
        return BuildPalm("zhiyu-hybrid", all);
    }

    private static List<byte[]> BuildMobi6Records(string title, string author, string html, int compression, int extraFlags, bool addExthTitle, int cryptoType, bool addBoundaryMarker)
    {
        byte[] text = Encoding.UTF8.GetBytes(html);
        var textRecords = new List<byte[]>();
        foreach (byte[] chunk in SplitBytes(text, 4096))
        {
            byte[] payload = compression switch
            {
                1 => chunk,
                2 => PalmDocCompress(chunk),
                17480 => FixedHuffCompress(chunk),
                _ => throw new InvalidOperationException("unsupported compression")
            };
            if ((extraFlags & 0x01) != 0) payload = Concat(payload, MultibyteBytes);
            if ((extraFlags & 0x02) != 0) payload = Concat(payload, TrailerBytes);
            textRecords.Add(payload);
        }

        var records = new List<byte[]> { Array.Empty<byte>() };
        records.AddRange(textRecords);
        int huffOffset = -1;
        int huffCount = 0;
        if (compression == 17480)
        {
            huffOffset = records.Count;
            records.Add(BuildHuffRecord());
            records.Add(BuildCdicRecord());
            huffCount = 2;
        }

        var exthRecords = new List<(uint Type, byte[] Data)>
        {
            (100, Encoding.UTF8.GetBytes(author))
        };
        if (addExthTitle) exthRecords.Add((503, Encoding.UTF8.GetBytes(title)));
        if (addBoundaryMarker)
        {
            int boundary = 1 + textRecords.Count;
            exthRecords.Add((121, U32((uint)boundary)));
        }
        byte[] exth = BuildExth(exthRecords);

        const int mobiLength = 0xE8;
        byte[] fullName = Encoding.UTF8.GetBytes(title);
        int titleOffset = 16 + mobiLength + exth.Length;
        byte[] section0 = new byte[titleOffset + fullName.Length];
        WriteU16(section0, 0, compression);
        WriteU32(section0, 4, (uint)text.Length);
        WriteU16(section0, 8, textRecords.Count);
        WriteU16(section0, 10, 4096);
        WriteU16(section0, 12, cryptoType);
        section0[16] = (byte)'M';
        section0[17] = (byte)'O';
        section0[18] = (byte)'B';
        section0[19] = (byte)'I';
        WriteU32(section0, 0x14, mobiLength);
        WriteU32(section0, 0x18, 2);
        WriteU32(section0, 0x1C, 65001);
        WriteU32(section0, 0x20, 1);
        WriteU32(section0, 0x24, 6);
        WriteU32(section0, 0x50, 0xFFFFFFFF);
        WriteU32(section0, 0x54, (uint)titleOffset);
        WriteU32(section0, 0x58, (uint)fullName.Length);
        WriteU32(section0, 0x5C, 0x0804);
        WriteU32(section0, 0x68, 6);
        WriteU32(section0, 0x6C, 0xFFFFFFFF);
        WriteU32(section0, 0x70, huffOffset >= 0 ? (uint)huffOffset : 0);
        WriteU32(section0, 0x74, (uint)huffCount);
        WriteU32(section0, 0x80, 0x40);
        WriteU16(section0, 0xC0, 1);
        WriteU16(section0, 0xC2, (ushort)textRecords.Count);
        WriteU16(section0, 0xF2, (ushort)extraFlags);
        WriteU32(section0, 0xF4, 0xFFFFFFFF);
        Buffer.BlockCopy(exth, 0, section0, 16 + mobiLength, exth.Length);
        Buffer.BlockCopy(fullName, 0, section0, titleOffset, fullName.Length);
        records[0] = section0;
        return records;
    }

    private static List<byte[]> BuildKf8Records(string title, string author, IReadOnlyList<(string Title, string BodyHtml)> parts, int baseRecordIndex, IReadOnlyList<string>? docTitles)
    {
        var flow0 = new List<byte>();
        var skelEntries = new List<IndxEntry>();
        var fragRaw = new List<(int InsertPos, int FileNum, int FragStart, int FragLen)>();

        for (int i = 0; i < parts.Count; i++)
        {
            string docTitle = docTitles != null && i < docTitles.Count && !string.IsNullOrWhiteSpace(docTitles[i]) ? docTitles[i] : title;
            string skeleton = "<?xml version=\"1.0\" encoding=\"utf-8\"?><html xmlns=\"http://www.w3.org/1999/xhtml\"><head><title>" + EscapeXml(docTitle) + "</title></head><body><div></div></body></html>";
            int insertCharOffset = skeleton.IndexOf("</div></body>", StringComparison.Ordinal);
            int insertOffset = Encoding.UTF8.GetByteCount(skeleton[..insertCharOffset]);
            byte[] skelBytes = Encoding.UTF8.GetBytes(skeleton);
            int skelStart = flow0.Count;
            flow0.AddRange(skelBytes);
            byte[] fragBytes = Encoding.UTF8.GetBytes(parts[i].BodyHtml);
            int fragStart = flow0.Count;
            flow0.AddRange(fragBytes);
            skelEntries.Add(new IndxEntry
            {
                Text = $"part{i:D4}.xhtml",
                Payload = SkelPayload(1, skelStart, skelBytes.Length)
            });
            fragRaw.Add((skelStart + insertOffset, i, fragStart, fragBytes.Length));
        }

        byte[] flow0Bytes = flow0.ToArray();
        byte[] cssBytes = Encoding.UTF8.GetBytes("body { margin: 0; padding: 0; }");
        byte[] rawml = Concat(flow0Bytes, cssBytes);

        var ctoc = new List<byte>();
        var ctocOffsets = new List<int>();
        foreach ((int _, int fileNum, int _, int _) in fragRaw)
        {
            ctocOffsets.Add(ctoc.Count);
            byte[] name = Encoding.ASCII.GetBytes($"aid-{fileNum + 1:D4}");
            ctoc.AddRange(EncodeVar(name.Length));
            ctoc.AddRange(name);
        }

        var fragEntries = new List<IndxEntry>();
        for (int i = 0; i < fragRaw.Count; i++)
        {
            var frag = fragRaw[i];
            var payload = new List<byte> { 0x0F };
            payload.AddRange(EncodeVar(ctocOffsets[i]));
            payload.AddRange(EncodeVar(frag.FileNum));
            payload.AddRange(EncodeVar(1));
            payload.AddRange(EncodeVar(frag.FragStart));
            payload.AddRange(EncodeVar(frag.FragLen));
            fragEntries.Add(new IndxEntry
            {
                Text = frag.InsertPos.ToString(CultureInfo.InvariantCulture),
                Payload = payload.ToArray()
            });
        }

        var skelTags = new (int Tag, int ValuesPerEntry, int Mask, int EndFlag)[]
        {
            (1, 1, 0x01, 0),
            (6, 2, 0x02, 0),
            (0, 0, 0, 1)
        };
        var fragTags = new (int Tag, int ValuesPerEntry, int Mask, int EndFlag)[]
        {
            (2, 1, 0x01, 0),
            (3, 1, 0x02, 0),
            (4, 1, 0x04, 0),
            (6, 2, 0x08, 0),
            (0, 0, 0, 1)
        };
        List<byte[]> skelSections = BuildIndx(skelEntries, skelTags, 1, null);
        List<byte[]> fragSections = BuildIndx(fragEntries, fragTags, 1, ctoc.ToArray());

        var textRecords = new List<byte[]>();
        foreach (byte[] chunk in SplitBytes(rawml, 4096)) textRecords.Add(chunk);

        int fdstIndex = baseRecordIndex + 1 + textRecords.Count;
        int skelIndex = fdstIndex + 1;
        int fragIndex = skelIndex + skelSections.Count;

        byte[] fdst = new byte[12 + 16];
        Encoding.ASCII.GetBytes("FDST").CopyTo(fdst, 0);
        WriteU32(fdst, 8, 2);
        WriteU32(fdst, 12, 0);
        WriteU32(fdst, 16, (uint)flow0Bytes.Length);
        WriteU32(fdst, 20, (uint)flow0Bytes.Length);
        WriteU32(fdst, 24, (uint)rawml.Length);

        var exth = BuildExth(new List<(uint Type, byte[] Data)>
        {
            (100, Encoding.UTF8.GetBytes(author)),
            (503, Encoding.UTF8.GetBytes(title))
        });
        const int mobiLength = 0x108;
        byte[] fullName = Encoding.UTF8.GetBytes(title);
        int titleOffset = 16 + mobiLength + exth.Length;
        byte[] section0 = new byte[titleOffset + fullName.Length];
        WriteU16(section0, 0, 1);
        WriteU32(section0, 4, (uint)rawml.Length);
        WriteU16(section0, 8, textRecords.Count);
        WriteU16(section0, 10, 4096);
        WriteU16(section0, 12, 0);
        section0[16] = (byte)'M';
        section0[17] = (byte)'O';
        section0[18] = (byte)'B';
        section0[19] = (byte)'I';
        WriteU32(section0, 0x14, mobiLength);
        WriteU32(section0, 0x18, 2);
        WriteU32(section0, 0x1C, 65001);
        WriteU32(section0, 0x20, 1);
        WriteU32(section0, 0x24, 8);
        WriteU32(section0, 0x50, 0xFFFFFFFF);
        WriteU32(section0, 0x54, (uint)titleOffset);
        WriteU32(section0, 0x58, (uint)fullName.Length);
        WriteU32(section0, 0x5C, 0x0804);
        WriteU32(section0, 0x68, 8);
        WriteU32(section0, 0x6C, 0xFFFFFFFF);
        WriteU32(section0, 0x80, 0x40);
        WriteU32(section0, 0xC0, (uint)fdstIndex);
        WriteU32(section0, 0xC4, 2);
        WriteU32(section0, 0xC8, 0xFFFFFFFF);
        WriteU32(section0, 0xCC, 0xFFFFFFFF);
        WriteU32(section0, 0xD0, 0xFFFFFFFF);
        WriteU32(section0, 0xD4, 0xFFFFFFFF);
        WriteU32(section0, 0xF4, 0xFFFFFFFF);
        WriteU32(section0, 0xF8, (uint)fragIndex);
        WriteU32(section0, 0xFC, (uint)skelIndex);
        WriteU32(section0, 0x104, 0xFFFFFFFF);
        Buffer.BlockCopy(exth, 0, section0, 16 + mobiLength, exth.Length);
        Buffer.BlockCopy(fullName, 0, section0, titleOffset, fullName.Length);

        var records = new List<byte[]> { section0 };
        records.AddRange(textRecords);
        records.Add(fdst);
        records.AddRange(skelSections);
        records.AddRange(fragSections);
        return records;
    }

    private static byte[] SkelPayload(int fragCount, int start, int length)
    {
        var payload = new List<byte> { 0x03 };
        payload.AddRange(EncodeVar(fragCount));
        payload.AddRange(EncodeVar(start));
        payload.AddRange(EncodeVar(length));
        return payload.ToArray();
    }

    private static List<byte[]> BuildIndx(List<IndxEntry> entries, (int Tag, int ValuesPerEntry, int Mask, int EndFlag)[] tags, int controlByteCount, byte[]? ctoc)
    {
        const int headerLength = 56;
        var child = new List<byte>(new byte[headerLength]);
        var offsets = new List<int>();
        foreach (IndxEntry entry in entries)
        {
            offsets.Add(child.Count);
            byte[] text = Encoding.ASCII.GetBytes(entry.Text);
            if (text.Length > 255) throw new InvalidOperationException("index text too long");
            child.Add((byte)text.Length);
            child.AddRange(text);
            child.AddRange(entry.Payload);
        }
        int idxtPos = child.Count;
        child.AddRange(Encoding.ASCII.GetBytes("IDXT"));
        foreach (int offset in offsets)
        {
            child.Add((byte)(offset >> 8));
            child.Add((byte)(offset & 0xFF));
        }
        byte[] childBytes = child.ToArray();
        Encoding.ASCII.GetBytes("INDX").CopyTo(childBytes, 0);
        WriteU32(childBytes, 4, headerLength);
        WriteU32(childBytes, 20, (uint)idxtPos);
        WriteU32(childBytes, 24, (uint)entries.Count);

        var main = new List<byte>();
        main.AddRange(Encoding.ASCII.GetBytes("INDX"));
        uint[] headerFields = new uint[13];
        headerFields[0] = headerLength;
        headerFields[5] = 1;
        headerFields[8] = (uint)entries.Count;
        headerFields[12] = ctoc != null ? 1u : 0u;
        foreach (uint field in headerFields) main.AddRange(U32(field));
        main.AddRange(Encoding.ASCII.GetBytes("TAGX"));
        main.AddRange(U32((uint)(12 + tags.Length * 4)));
        main.AddRange(U32((uint)controlByteCount));
        foreach ((int tag, int valuesPerEntry, int mask, int endFlag) in tags)
        {
            main.Add((byte)tag);
            main.Add((byte)valuesPerEntry);
            main.Add((byte)mask);
            main.Add((byte)endFlag);
        }

        var sections = new List<byte[]> { main.ToArray(), childBytes };
        if (ctoc != null) sections.Add(ctoc);
        return sections;
    }

    private sealed class IndxEntry
    {
        public string Text { get; set; } = "";
        public byte[] Payload { get; set; } = Array.Empty<byte>();
    }

    private static byte[] BuildExth(List<(uint Type, byte[] Data)> records)
    {
        int total = 12;
        foreach ((uint _, byte[] data) in records) total += 8 + data.Length;
        int padded = (total + 3) & ~3;
        byte[] result = new byte[padded];
        Encoding.ASCII.GetBytes("EXTH").CopyTo(result, 0);
        WriteU32(result, 4, (uint)padded);
        WriteU32(result, 8, (uint)records.Count);
        int pos = 12;
        foreach ((uint type, byte[] data) in records)
        {
            WriteU32(result, pos, type);
            WriteU32(result, pos + 4, (uint)(8 + data.Length));
            Buffer.BlockCopy(data, 0, result, pos + 8, data.Length);
            pos += 8 + data.Length;
        }
        return result;
    }

    private static byte[] BuildPalm(string name, List<byte[]> records)
    {
        int count = records.Count;
        int tableStart = 78;
        int dataStart = tableStart + count * 8;
        int total = dataStart;
        foreach (byte[] record in records) total += record.Length;
        byte[] result = new byte[total];
        byte[] nameBytes = Encoding.ASCII.GetBytes(name);
        Buffer.BlockCopy(nameBytes, 0, result, 0, Math.Min(nameBytes.Length, 32));
        WriteU16(result, 32, 0);
        WriteU16(result, 34, 2);
        Encoding.ASCII.GetBytes("BOOK").CopyTo(result, 60);
        Encoding.ASCII.GetBytes("MOBI").CopyTo(result, 64);
        WriteU32(result, 68, 1);
        WriteU32(result, 72, 0);
        WriteU16(result, 76, (ushort)count);
        int offset = dataStart;
        for (int i = 0; i < count; i++)
        {
            WriteU32(result, tableStart + i * 8, (uint)offset);
            result[tableStart + i * 8 + 4] = 0;
            result[tableStart + i * 8 + 5] = 0;
            result[tableStart + i * 8 + 6] = 0;
            result[tableStart + i * 8 + 7] = (byte)i;
            offset += records[i].Length;
        }
        offset = dataStart;
        foreach (byte[] record in records)
        {
            Buffer.BlockCopy(record, 0, result, offset, record.Length);
            offset += record.Length;
        }
        return result;
    }

    private static byte[] PalmDocCompress(byte[] input)
    {
        var output = new List<byte>(input.Length);
        int pos = 0;
        while (pos < input.Length)
        {
            int bestLen = 0;
            int bestDistance = 0;
            int maxLen = Math.Min(10, input.Length - pos);
            if (maxLen >= 3)
            {
                int windowStart = Math.Max(0, pos - 2047);
                for (int j = pos - 1; j >= windowStart; j--)
                {
                    int maxForJ = Math.Min(maxLen, pos - j);
                    if (maxForJ <= bestLen) continue;
                    int length = 0;
                    while (length < maxForJ && input[j + length] == input[pos + length]) length++;
                    if (length > bestLen)
                    {
                        bestLen = length;
                        bestDistance = pos - j;
                        if (bestLen == maxLen) break;
                    }
                }
            }
            if (bestLen >= 3)
            {
                int pair = 0x8000 | (bestDistance << 3) | (bestLen - 3);
                output.Add((byte)(pair >> 8));
                output.Add((byte)(pair & 0xFF));
                pos += bestLen;
            }
            else
            {
                byte b = input[pos++];
                if (b == 0 || b >= 0x80 || (b >= 1 && b <= 8))
                {
                    output.Add(0x01);
                    output.Add(b);
                }
                else
                {
                    output.Add(b);
                }
            }
        }
        return output.ToArray();
    }

    private static byte[] FixedHuffCompress(byte[] input)
    {
        var output = new byte[input.Length];
        for (int i = 0; i < input.Length; i++) output[i] = (byte)(255 - input[i]);
        return output;
    }

    private static byte[] BuildHuffRecord()
    {
        byte[] record = new byte[24 + 256 * 4 + 64 * 4];
        Encoding.ASCII.GetBytes("HUFF").CopyTo(record, 0);
        WriteU32(record, 4, 0x18);
        int off1 = 24;
        int off2 = 24 + 256 * 4;
        WriteU32(record, 8, (uint)off1);
        WriteU32(record, 12, (uint)off2);
        for (int i = 0; i < 256; i++) WriteU32(record, off1 + i * 4, 0x0000FF88);
        return record;
    }

    private static byte[] BuildCdicRecord()
    {
        int tableSize = 256 * 2;
        int dataStart = 16 + tableSize;
        byte[] record = new byte[dataStart + 256 * 3];
        Encoding.ASCII.GetBytes("CDIC").CopyTo(record, 0);
        WriteU32(record, 4, 0x10);
        WriteU32(record, 8, 256);
        WriteU32(record, 12, 8);
        for (int i = 0; i < 256; i++)
        {
            WriteU16(record, 16 + i * 2, (ushort)(tableSize + i * 3));
            WriteU16(record, dataStart + i * 3, 0x8001);
            record[dataStart + i * 3 + 2] = (byte)i;
        }
        return record;
    }

    private static IEnumerable<byte[]> SplitBytes(byte[] data, int size)
    {
        for (int offset = 0; offset < data.Length; offset += size)
        {
            int length = Math.Min(size, data.Length - offset);
            byte[] chunk = new byte[length];
            Buffer.BlockCopy(data, offset, chunk, 0, length);
            yield return chunk;
        }
    }

    private static byte[] Concat(params byte[][] arrays)
    {
        int total = 0;
        foreach (byte[] array in arrays) total += array.Length;
        byte[] result = new byte[total];
        int offset = 0;
        foreach (byte[] array in arrays)
        {
            Buffer.BlockCopy(array, 0, result, offset, array.Length);
            offset += array.Length;
        }
        return result;
    }

    private static byte[] EncodeVar(int value)
    {
        var groups = new List<byte>();
        do
        {
            groups.Add((byte)(value & 0x7F));
            value >>= 7;
        } while (value > 0);
        groups.Reverse();
        for (int i = 0; i < groups.Count - 1; i++) groups[i] &= 0x7F;
        groups[^1] |= 0x80;
        return groups.ToArray();
    }

    private static byte[] U32(uint value)
    {
        byte[] result = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(result, value);
        return result;
    }

    private static void WriteU16(byte[] data, int offset, int value)
    {
        BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(offset), (ushort)value);
    }

    private static void WriteU32(byte[] data, int offset, uint value)
    {
        BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(offset), value);
    }

    private static string EscapeXml(string text)
    {
        return text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
    }
}


