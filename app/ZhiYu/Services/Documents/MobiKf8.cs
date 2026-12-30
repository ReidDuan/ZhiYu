using System.Buffers.Binary;
using System.Globalization;
using System.Text;

namespace ZhiYu.Services.Documents;

internal sealed class MobiIndexEntry
{
    public byte[] TextBytes { get; set; } = Array.Empty<byte>();

    public Dictionary<int, long[]> Tags { get; set; } = new();
}

internal sealed class MobiIndexData
{
    public List<MobiIndexEntry> Entries { get; set; } = new();

    public Dictionary<int, byte[]> Ctoc { get; set; } = new();
}

internal static class MobiIndexReader
{
    private sealed class IndexHeader
    {
        public int TagxOffset;
        public int Start;
        public int Count;
        public uint Code;
        public int CtocCount;
    }

    public static MobiIndexData Read(MobiPalmDatabase db, int indexRecord)
    {
        var result = new MobiIndexData();
        if (indexRecord < 0 || indexRecord >= db.RecordCount) return result;
        byte[] main = db.GetRecord(indexRecord);
        if (main.Length < 56 || !HasTag(main, 0, "INDX")) throw new MobiFormatException("invalid INDX header");
        IndexHeader header = ParseHeader(main);
        if (header.Count < 0 || header.Count > 4096 || header.CtocCount < 0 || header.CtocCount > 1024) throw new MobiFormatException("invalid INDX counts");

        byte[]? ordt2 = null;
        if (main.Length >= 0xb8)
        {
            int ocnt = (int)ReadU32(main, 0xa4);
            int oentries = (int)ReadU32(main, 0xa8);
            int op2 = (int)ReadU32(main, 0xb0);
            if ((header.Code == 0xfdea || ocnt != 0 || oentries > 0) && oentries > 0 && oentries <= 65536)
            {
                if (op2 < 0 || op2 + 4 + oentries * 2 > main.Length || !HasTag(main, op2, "ORDT")) throw new MobiFormatException("invalid ORDT");
                ordt2 = new byte[oentries];
                for (int i = 0; i < oentries; i++)
                {
                    ushort value = BinaryPrimitives.ReadUInt16BigEndian(main.AsSpan(op2 + 4 + i * 2));
                    if (value > 255) throw new MobiFormatException("invalid ORDT value");
                    ordt2[i] = (byte)value;
                }
            }
        }

        int ctocBase = 0;
        for (int j = 0; j < header.CtocCount; j++)
        {
            int ctocIndex = indexRecord + header.Count + 1 + j;
            if (ctocIndex >= db.RecordCount) throw new MobiFormatException("missing CTOC record");
            ReadCtoc(db.GetRecord(ctocIndex), ctocBase, result.Ctoc);
            ctocBase += 0x10000;
        }

        if (header.TagxOffset < 0 || header.TagxOffset + 12 > main.Length || !HasTag(main, header.TagxOffset, "TAGX")) throw new MobiFormatException("invalid TAGX");
        int firstEntry = (int)ReadU32(main, header.TagxOffset + 4);
        int controlByteCount = (int)ReadU32(main, header.TagxOffset + 8);
        if (firstEntry < 12 || header.TagxOffset + firstEntry > main.Length || controlByteCount < 0 || controlByteCount > 16) throw new MobiFormatException("invalid TAGX layout");
        var tagTable = new List<(int Tag, int ValuesPerEntry, int Mask, int EndFlag)>();
        for (int offset = 12; offset + 4 <= firstEntry; offset += 4)
        {
            int pos = header.TagxOffset + offset;
            tagTable.Add((main[pos], main[pos + 1], main[pos + 2], main[pos + 3]));
        }

        for (int i = 0; i < header.Count; i++)
        {
            int childIndex = indexRecord + 1 + i;
            if (childIndex >= db.RecordCount) throw new MobiFormatException("missing INDX child record");
            byte[] child = db.GetRecord(childIndex);
            if (child.Length < 56 || !HasTag(child, 0, "INDX")) throw new MobiFormatException("invalid INDX child");
            IndexHeader childHeader = ParseHeader(child);
            if (childHeader.Start < 56 || childHeader.Start > child.Length || childHeader.Count < 0 || childHeader.Count > 65535) throw new MobiFormatException("invalid INDX child header");
            int entryCount = childHeader.Count;
            if (entryCount == 0) continue;
            int idxt = childHeader.Start;
            if (idxt + 4 + 2 * entryCount > child.Length) throw new MobiFormatException("invalid IDXT table");
            var positions = new int[entryCount + 1];
            for (int j = 0; j < entryCount; j++)
            {
                positions[j] = BinaryPrimitives.ReadUInt16BigEndian(child.AsSpan(idxt + 4 + j * 2));
            }
            positions[entryCount] = idxt;

            for (int j = 0; j < entryCount; j++)
            {
                int startPos = positions[j];
                int endPos = positions[j + 1];
                if (startPos < 0 || startPos >= child.Length || endPos > child.Length || endPos <= startPos) throw new MobiFormatException("invalid INDX entry bounds");
                int textLength = child[startPos];
                if (startPos + 1 + textLength > endPos) throw new MobiFormatException("invalid INDX entry text");
                var text = new byte[textLength];
                Buffer.BlockCopy(child, startPos + 1, text, 0, textLength);
                if (ordt2 != null)
                {
                    for (int k = 0; k < text.Length; k++)
                    {
                        if (text[k] >= ordt2.Length) throw new MobiFormatException("invalid ORDT index");
                        text[k] = ordt2[text[k]];
                    }
                }
                Dictionary<int, long[]> tags = ReadTagMap(controlByteCount, tagTable, child, startPos + 1 + textLength, endPos);
                result.Entries.Add(new MobiIndexEntry { TextBytes = text, Tags = tags });
            }
        }
        return result;
    }

    private static IndexHeader ParseHeader(byte[] data)
    {
        return new IndexHeader
        {
            TagxOffset = (int)ReadU32(data, 4),
            Start = (int)ReadU32(data, 20),
            Count = (int)ReadU32(data, 24),
            Code = ReadU32(data, 28),
            CtocCount = (int)ReadU32(data, 52)
        };
    }

    private static void ReadCtoc(byte[] data, int baseOffset, Dictionary<int, byte[]> ctoc)
    {
        int offset = 0;
        while (offset < data.Length)
        {
            if (data[offset] == 0) break;
            int entryOffset = offset;
            (int consumed, long length) = ReadVar(data, offset);
            offset += consumed;
            if (length < 0 || length > 1024 * 1024 || offset + length > data.Length) throw new MobiFormatException("invalid CTOC entry");
            var name = new byte[length];
            Buffer.BlockCopy(data, offset, name, 0, (int)length);
            ctoc[baseOffset + entryOffset] = name;
            offset += (int)length;
        }
    }

    private static Dictionary<int, long[]> ReadTagMap(int controlByteCount, List<(int Tag, int ValuesPerEntry, int Mask, int EndFlag)> tagTable, byte[] data, int startPos, int endPos)
    {
        var map = new Dictionary<int, long[]>();
        int dataStart = startPos + controlByteCount;
        if (startPos < 0 || dataStart > endPos || endPos > data.Length) throw new MobiFormatException("invalid INDX tag area");
        int controlByteIndex = 0;
        var descriptors = new List<(int Tag, int ValueCount, int ValueBytes, int ValuesPerEntry)>();
        foreach ((int tag, int valuesPerEntry, int maskField, int endFlag) in tagTable)
        {
            if (endFlag == 1)
            {
                controlByteIndex++;
                continue;
            }
            if (valuesPerEntry <= 0 || valuesPerEntry > 16) throw new MobiFormatException("invalid TAGX descriptor");
            if (controlByteIndex >= controlByteCount) throw new MobiFormatException("invalid TAGX control byte");
            int mask = maskField;
            if (mask == 0) continue;
            int value = data[startPos + controlByteIndex] & mask;
            if (value == 0) continue;
            if (value == mask)
            {
                if (PopCount(mask) > 1)
                {
                    (int consumed, long byteCount) = ReadVar(data, dataStart, endPos);
                    dataStart += consumed;
                    if (byteCount < 0 || byteCount > int.MaxValue) throw new MobiFormatException("invalid TAGX byte count");
                    descriptors.Add((tag, 0, (int)byteCount, valuesPerEntry));
                }
                else
                {
                    descriptors.Add((tag, 1, 0, valuesPerEntry));
                }
            }
            else
            {
                int m = mask;
                int v = value;
                while ((m & 1) == 0)
                {
                    m >>= 1;
                    v >>= 1;
                }
                if (v <= 0 || v > 4096) throw new MobiFormatException("invalid TAGX occurrence count");
                descriptors.Add((tag, v, 0, valuesPerEntry));
            }
        }

        foreach ((int tag, int valueCount, int valueBytes, int valuesPerEntry) in descriptors)
        {
            var values = new List<long>();
            if (valueCount > 0)
            {
                for (int i = 0; i < valueCount; i++)
                {
                    for (int k = 0; k < valuesPerEntry; k++)
                    {
                        (int consumed, long value) = ReadVar(data, dataStart, endPos);
                        dataStart += consumed;
                        values.Add(value);
                    }
                }
            }
            else
            {
                int consumedTotal = 0;
                while (consumedTotal < valueBytes)
                {
                    (int consumed, long value) = ReadVar(data, dataStart, endPos);
                    dataStart += consumed;
                    consumedTotal += consumed;
                    values.Add(value);
                }
            }
            map[tag] = values.ToArray();
        }
        return map;
    }

    private static (int Consumed, long Value) ReadVar(byte[] data, int offset, int endPos = -1)
    {
        long value = 0;
        int consumed = 0;
        int limit = endPos < 0 ? data.Length : Math.Min(endPos, data.Length);
        while (true)
        {
            if (offset + consumed >= limit) throw new MobiFormatException("truncated variable-width value");
            byte v = data[offset + consumed];
            consumed++;
            value = (value << 7) | (long)(v & 0x7F);
            if ((v & 0x80) != 0) break;
            if (consumed >= 9) throw new MobiFormatException("invalid variable-width value");
        }
        return (consumed, value);
    }

    private static int PopCount(int value)
    {
        int count = 0;
        for (int i = 0; i < 32; i++)
        {
            if ((value & 1) != 0) count++;
            value >>= 1;
        }
        return count;
    }

    private static uint ReadU32(byte[] data, int offset)
    {
        if (offset < 0 || offset + 4 > data.Length) throw new MobiFormatException("truncated index header");
        return BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(offset));
    }

    private static bool HasTag(byte[] data, int offset, string tag)
    {
        if (offset < 0 || offset + 4 > data.Length) return false;
        return data[offset] == (byte)tag[0] && data[offset + 1] == (byte)tag[1] && data[offset + 2] == (byte)tag[2] && data[offset + 3] == (byte)tag[3];
    }
}

internal static class Kf8TextBuilder
{
    private sealed class SkeletonEntry
    {
        public string Name = "";
        public int FragCount;
        public long Start;
        public long Length;
    }

    private sealed class FragmentEntry
    {
        public long InsertPosition;
        public long FileNumber;
        public long SequenceNumber;
        public long Start;
        public long Length;
    }

    public static List<(string FileName, byte[] Data)> Rebuild(MobiPalmDatabase db, MobiHeaderInfo header, byte[] rawml)
    {
        if (header.FdstIndex < 0 || header.FdstIndex >= db.RecordCount) throw new MobiFormatException("missing FDST record");
        byte[] fdst = db.GetRecord(header.FdstIndex);
        if (fdst.Length < 12 || fdst[0] != (byte)'F' || fdst[1] != (byte)'D' || fdst[2] != (byte)'S' || fdst[3] != (byte)'T') throw new MobiFormatException("invalid FDST");
        int flowCount = (int)BinaryPrimitives.ReadUInt32BigEndian(fdst.AsSpan(8));
        if (flowCount <= 0 || flowCount > 2048 || 12 + flowCount * 8 > fdst.Length) throw new MobiFormatException("invalid FDST flow count");
        var flowStarts = new long[flowCount + 1];
        long previous = 0;
        for (int i = 0; i < flowCount; i++)
        {
            flowStarts[i] = BinaryPrimitives.ReadUInt32BigEndian(fdst.AsSpan(12 + i * 8));
            if (flowStarts[i] < previous || flowStarts[i] > rawml.LongLength) throw new MobiFormatException("invalid FDST offsets");
            previous = flowStarts[i];
        }
        flowStarts[flowCount] = rawml.LongLength;

        MobiIndexData skelData = MobiIndexReader.Read(db, header.SkelIndex);
        MobiIndexData fragData = MobiIndexReader.Read(db, header.FragIndex);
        if (skelData.Entries.Count == 0 || fragData.Entries.Count == 0) throw new MobiFormatException("missing skeleton or fragment index");

        var skeletons = new List<SkeletonEntry>();
        foreach (MobiIndexEntry entry in skelData.Entries)
        {
            if (!entry.Tags.TryGetValue(1, out long[]? fragCount) || fragCount.Length == 0) throw new MobiFormatException("skeleton missing fragment count");
            if (!entry.Tags.TryGetValue(6, out long[]? span) || span.Length < 2) throw new MobiFormatException("skeleton missing position");
            if (fragCount[0] < 0 || fragCount[0] > 100000) throw new MobiFormatException("invalid skeleton fragment count");
            skeletons.Add(new SkeletonEntry
            {
                Name = Encoding.ASCII.GetString(entry.TextBytes),
                FragCount = (int)fragCount[0],
                Start = span[0],
                Length = span[1]
            });
        }

        var fragments = new List<FragmentEntry>();
        foreach (MobiIndexEntry entry in fragData.Entries)
        {
            string positionText = Encoding.ASCII.GetString(entry.TextBytes).Trim();
            if (!long.TryParse(positionText, NumberStyles.None, CultureInfo.InvariantCulture, out long insertPosition)) throw new MobiFormatException("invalid fragment position");
            long fileNumber = 0;
            long sequenceNumber = 0;
            if (entry.Tags.TryGetValue(3, out long[]? t3) && t3.Length > 0) fileNumber = t3[0];
            if (entry.Tags.TryGetValue(4, out long[]? t4) && t4.Length > 0) sequenceNumber = t4[0];
            if (!entry.Tags.TryGetValue(6, out long[]? span) || span.Length < 2) throw new MobiFormatException("fragment missing position");
            if (span[0] < 0 || span[1] < 0) throw new MobiFormatException("invalid fragment span");
            fragments.Add(new FragmentEntry
            {
                InsertPosition = insertPosition,
                FileNumber = fileNumber,
                SequenceNumber = sequenceNumber,
                Start = span[0],
                Length = span[1]
            });
        }

        var parts = new List<(string FileName, byte[] Data)>();
        int fragmentPointer = 0;
        string currentFile = "part0000.xhtml";
        for (int s = 0; s < skeletons.Count; s++)
        {
            SkeletonEntry skeleton = skeletons[s];
            if (skeleton.Start < 0 || skeleton.Length < 0 || skeleton.Start + skeleton.Length > rawml.LongLength) throw new MobiFormatException("skeleton out of range");
            long basePointer = skeleton.Start + skeleton.Length;
            var bytes = new byte[skeleton.Length];
            Buffer.BlockCopy(rawml, (int)skeleton.Start, bytes, 0, (int)skeleton.Length);

            for (int i = 0; i < skeleton.FragCount; i++)
            {
                if (fragmentPointer >= fragments.Count) throw new MobiFormatException("fragment table exhausted");
                FragmentEntry fragment = fragments[fragmentPointer++];
                if (i == 0) currentFile = $"part{fragment.FileNumber:D4}.xhtml";
                if (fragment.Length < 0 || basePointer + fragment.Length > rawml.LongLength) throw new MobiFormatException("fragment out of range");
                long insert = fragment.InsertPosition - skeleton.Start;
                if (insert < 0) insert = 0;
                if (insert > bytes.LongLength) insert = bytes.LongLength;
                var slice = new byte[fragment.Length];
                Buffer.BlockCopy(rawml, (int)basePointer, slice, 0, (int)fragment.Length);
                var next = new byte[bytes.Length + slice.Length];
                int head = (int)insert;
                Buffer.BlockCopy(bytes, 0, next, 0, head);
                Buffer.BlockCopy(slice, 0, next, head, slice.Length);
                Buffer.BlockCopy(bytes, head, next, head + slice.Length, bytes.Length - head);
                bytes = next;
                basePointer += fragment.Length;
            }
            parts.Add((currentFile, bytes));
        }

        return parts.OrderBy(p => p.FileName, StringComparer.Ordinal).ToList();
    }
}
