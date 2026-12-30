using System.Buffers.Binary;

namespace ZhiYu.Services.Documents;

internal sealed class MobiFormatException : Exception
{
    public MobiFormatException(string message) : base(message)
    {
    }
}

internal static class PalmDocDecompressor
{
    public static byte[] Decompress(byte[] input, int maxOutputBytes)
    {
        var output = new MemoryStream(Math.Min(Math.Max(input.Length * 2, 64), 1024 * 1024));
        int p = 0;
        while (p < input.Length)
        {
            int c = input[p++];
            if (c >= 1 && c <= 8)
            {
                int count = Math.Min(c, input.Length - p);
                output.Write(input, p, count);
                p += count;
            }
            else if (c < 128)
            {
                output.WriteByte((byte)c);
            }
            else if (c >= 192)
            {
                output.WriteByte(0x20);
                output.WriteByte((byte)(c ^ 0x80));
            }
            else
            {
                if (p >= input.Length) break;
                int pair = (c << 8) | input[p++];
                int distance = (pair >> 3) & 0x07FF;
                int length = (pair & 7) + 3;
                if (distance <= 0 || distance > output.Length) continue;
                for (int k = 0; k < length; k++)
                {
                    long index = output.Length - distance;
                    if (index < 0) break;
                    byte value = output.GetBuffer()[index];
                    output.WriteByte(value);
                    if (output.Length > maxOutputBytes) throw new MobiFormatException("text too large");
                }
            }
            if (output.Length > maxOutputBytes) throw new MobiFormatException("text too large");
        }
        return output.ToArray();
    }
}

internal sealed class HuffCdicDecompressor
{
    private readonly (int CodeLen, bool Term, ulong MaxCode)[] _dict1 = new (int, bool, ulong)[256];
    private readonly ulong[] _minCode = new ulong[33];
    private readonly ulong[] _maxCode = new ulong[33];
    private readonly List<byte[]?> _entries = new();
    private readonly List<bool> _ready = new();
    private int _maxOutputBytes = 96 * 1024 * 1024;

    public void LoadHuff(byte[] huff)
    {
        if (huff.Length < 16 || huff[0] != (byte)'H' || huff[1] != (byte)'U' || huff[2] != (byte)'F' || huff[3] != (byte)'F')
        {
            throw new MobiFormatException("invalid huff header");
        }
        int off1 = BinaryPrimitives.ReadInt32BigEndian(huff.AsSpan(8));
        int off2 = BinaryPrimitives.ReadInt32BigEndian(huff.AsSpan(12));
        if (off1 < 0 || off2 < 0 || off1 + 256 * 4 > huff.Length || off2 + 64 * 4 > huff.Length)
        {
            throw new MobiFormatException("invalid huff offsets");
        }

        for (int i = 0; i < 256; i++)
        {
            uint v = BinaryPrimitives.ReadUInt32BigEndian(huff.AsSpan(off1 + i * 4));
            int codeLen = (int)(v & 0x1f);
            bool term = (v & 0x80) != 0;
            uint maxCode = v >> 8;
            if (codeLen == 0 || codeLen > 32) throw new MobiFormatException("invalid huff code length");
            if (codeLen <= 8 && !term) throw new MobiFormatException("invalid huff code table");
            ulong expandedMax = (((ulong)maxCode + 1) << (32 - codeLen)) - 1;
            _dict1[i] = (codeLen, term, expandedMax);
        }

        _minCode[0] = 0;
        _maxCode[0] = 0xFFFFFFFF;
        for (int codeLen = 1; codeLen <= 32; codeLen++)
        {
            uint min = BinaryPrimitives.ReadUInt32BigEndian(huff.AsSpan(off2 + (codeLen - 1) * 8));
            uint max = BinaryPrimitives.ReadUInt32BigEndian(huff.AsSpan(off2 + (codeLen - 1) * 8 + 4));
            _minCode[codeLen] = (ulong)min << (32 - codeLen);
            _maxCode[codeLen] = (((ulong)max + 1) << (32 - codeLen)) - 1;
        }
    }

    public void LoadCdic(byte[] cdic)
    {
        if (cdic.Length < 16 || cdic[0] != (byte)'C' || cdic[1] != (byte)'D' || cdic[2] != (byte)'I' || cdic[3] != (byte)'C')
        {
            throw new MobiFormatException("invalid cdic header");
        }
        int phrases = BinaryPrimitives.ReadInt32BigEndian(cdic.AsSpan(8));
        int bits = BinaryPrimitives.ReadInt32BigEndian(cdic.AsSpan(12));
        if (bits < 0 || bits > 16) throw new MobiFormatException("invalid cdic bits");
        int capacity = 1 << bits;
        int n = Math.Min(capacity, phrases - _entries.Count);
        if (n <= 0) return;
        if (16 + n * 2 > cdic.Length) throw new MobiFormatException("invalid cdic table");

        for (int i = 0; i < n; i++)
        {
            int offset = BinaryPrimitives.ReadUInt16BigEndian(cdic.AsSpan(16 + i * 2));
            int lengthPosition = 16 + offset;
            if (lengthPosition < 0 || lengthPosition + 2 > cdic.Length) throw new MobiFormatException("invalid cdic entry");
            int lengthField = BinaryPrimitives.ReadUInt16BigEndian(cdic.AsSpan(lengthPosition));
            int length = lengthField & 0x7fff;
            int dataPosition = lengthPosition + 2;
            if (dataPosition + length > cdic.Length) throw new MobiFormatException("invalid cdic entry length");
            byte[] slice = new byte[length];
            Buffer.BlockCopy(cdic, dataPosition, slice, 0, length);
            _entries.Add(slice);
            _ready.Add((lengthField & 0x8000) != 0);
        }
    }

    public byte[] Decompress(byte[] data)
    {
        return DecompressCore(data, 0);
    }

    private byte[] DecompressCore(byte[] input, int depth)
    {
        if (depth > 64) throw new MobiFormatException("huff dictionary nesting too deep");
        if (input.Length == 0) return Array.Empty<byte>();

        byte[] data = new byte[input.Length + 16];
        Buffer.BlockCopy(input, 0, data, 0, input.Length);
        int bitsLeft = input.Length * 8;
        int pos = 0;
        ulong x = BinaryPrimitives.ReadUInt64BigEndian(data.AsSpan(0, 8));
        int n = 32;
        var output = new MemoryStream(Math.Min(Math.Max(input.Length * 2, 64), 1024 * 1024));

        while (true)
        {
            if (n <= 0)
            {
                pos += 4;
                if (pos + 8 > data.Length) throw new MobiFormatException("truncated huff stream");
                x = BinaryPrimitives.ReadUInt64BigEndian(data.AsSpan(pos, 8));
                n += 32;
            }
            ulong code = (x >> n) & 0xFFFFFFFFUL;
            (int codeLen, bool term, ulong maxCode) = _dict1[(int)(code >> 24)];
            if (!term)
            {
                while (codeLen < 32 && code < _minCode[codeLen]) codeLen++;
                if (codeLen > 32) throw new MobiFormatException("invalid huff code");
                maxCode = _maxCode[codeLen];
            }
            n -= codeLen;
            bitsLeft -= codeLen;
            if (bitsLeft < 0) break;
            if (codeLen <= 0) throw new MobiFormatException("invalid huff code length");

            ulong r = (maxCode - code) >> (32 - codeLen);
            if (r >= (ulong)_entries.Count) throw new MobiFormatException("invalid huff dictionary reference");
            byte[] slice = Expand((int)r, depth);
            output.Write(slice, 0, slice.Length);
            if (output.Length > _maxOutputBytes) throw new MobiFormatException("text too large");
        }
        return output.ToArray();
    }

    private byte[] Expand(int index, int depth)
    {
        if (index < 0 || index >= _entries.Count) throw new MobiFormatException("invalid huff dictionary index");
        byte[]? slice = _entries[index];
        if (_ready[index]) return slice ?? Array.Empty<byte>();
        if (slice == null) throw new MobiFormatException("cyclic huff dictionary");
        if (depth > 64) throw new MobiFormatException("huff dictionary nesting too deep");
        _entries[index] = null;
        byte[] expanded = DecompressCore(slice, depth + 1);
        _entries[index] = expanded;
        _ready[index] = true;
        return expanded;
    }
}
