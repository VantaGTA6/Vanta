using System;

namespace Vanta.Games.GTA6.Integration.Index;

/// <summary>
/// Inflates one zlib stream held in memory and reports exactly how many input bytes it used, how many bytes it
/// produced and its first bytes. The archive carver needs the exact compressed length (the next stream starts at
/// the next 16-byte boundary after it), which <see cref="System.IO.Compression.ZLibStream"/> does not report.
/// The Adler-32 trailer is checked, so a false zlib header in other data is rejected.
/// </summary>
public sealed class ZlibProbe
{
    public enum Status
    {
        Ok,
        /// <summary>The stream runs past the end of the bytes given: retry with more input.</summary>
        NeedInput,
        Error,
    }

    const int WindowSize = 1 << 15;
    const int WindowMask = WindowSize - 1;
    const int PrimaryBits = 10;
    // Primary table plus one sub-table per long code at most (286 literal/length codes, 32 entries each).
    const int TableSize = (1 << PrimaryBits) + 288 * (1 << (15 - PrimaryBits));

    static readonly ushort[] LengthBase = { 3, 4, 5, 6, 7, 8, 9, 10, 11, 13, 15, 17, 19, 23, 27, 31, 35, 43, 51, 59, 67, 83, 99, 115, 131, 163, 195, 227, 258 };
    static readonly byte[] LengthExtra = { 0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 2, 2, 2, 2, 3, 3, 3, 3, 4, 4, 4, 4, 5, 5, 5, 5, 0 };
    static readonly ushort[] DistBase = { 1, 2, 3, 4, 5, 7, 9, 13, 17, 25, 33, 49, 65, 97, 129, 193, 257, 385, 513, 769, 1025, 1537, 2049, 3073, 4097, 6145, 8193, 12289, 16385, 24577 };
    static readonly byte[] DistExtra = { 0, 0, 0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6, 7, 7, 8, 8, 9, 9, 10, 10, 11, 11, 12, 12, 13, 13 };
    static readonly byte[] CodeLengthOrder = { 16, 17, 18, 0, 8, 7, 9, 6, 10, 5, 11, 4, 12, 3, 13, 2, 14, 1, 15 };

    static readonly int[] FixedLit;
    static readonly int[] FixedDist;

    readonly byte[] _window = new byte[WindowSize];
    readonly int[] _lit = new int[TableSize];
    readonly int[] _dist = new int[TableSize];
    readonly byte[] _lens = new byte[320];
    readonly byte[] _head;

    byte[] _src;
    int _pos;
    int _end;
    ulong _bits;
    int _count;
    long _out;
    uint _s1;
    uint _s2;
    int _adlerPending;

    static ZlibProbe()
    {
        var lens = new byte[288];
        for (int i = 0; i < 144; i++) lens[i] = 8;
        for (int i = 144; i < 256; i++) lens[i] = 9;
        for (int i = 256; i < 280; i++) lens[i] = 7;
        for (int i = 280; i < 288; i++) lens[i] = 8;
        FixedLit = new int[TableSize];
        Build(lens, 288, FixedLit);
        var d = new byte[30];
        for (int i = 0; i < 30; i++) d[i] = 5;
        FixedDist = new int[TableSize];
        Build(d, 30, FixedDist);
    }

    public ZlibProbe(int headLength = 256) => _head = new byte[headLength];

    /// <summary>First output bytes of the last stream (up to the head length given to the constructor).</summary>
    public ReadOnlySpan<byte> Head => _head.AsSpan(0, (int)Math.Min(_out, _head.Length));

    /// <summary>True when the two bytes are a zlib header with deflate and a 32 KiB window or less.</summary>
    public static bool IsHeader(byte a, byte b) => a == 0x78 && (b == 0x01 || b == 0x5E || b == 0x9C || b == 0xDA) && ((a << 8) | b) % 31 == 0;

    /// <summary>
    /// Inflates the zlib stream at <paramref name="start"/>; <paramref name="end"/> bounds the input.
    /// On <see cref="Status.Ok"/>, <paramref name="consumed"/> is the stream length including header and trailer.
    /// </summary>
    public Status Run(byte[] src, int start, int end, out int consumed, out long produced)
    {
        consumed = 0;
        produced = 0;
        if (end - start < 6 || !IsHeader(src[start], src[start + 1])) return Status.Error;
        _src = src;
        _pos = start + 2;
        _end = end;
        _bits = 0;
        _count = 0;
        _out = 0;
        _s1 = 1;
        _s2 = 0;
        _adlerPending = 0;
        try
        {
            bool last;
            do
            {
                last = Take(1) == 1;
                int type = (int)Take(2);
                switch (type)
                {
                    case 0: Stored(); break;
                    case 1: Codes(FixedLit, FixedDist); break;
                    case 2: Dynamic(); break;
                    default: return Status.Error;
                }
            }
            while (!last);
            // Byte-align, then the big-endian Adler-32 of the output.
            Take(_count & 7);
            uint adler = (Take(8) << 24) | (Take(8) << 16) | (Take(8) << 8) | Take(8);
            _s1 %= 65521;
            _s2 %= 65521;
            if (adler != ((_s2 << 16) | _s1)) return Status.Error;
            consumed = _pos - (_count >> 3) - start;
            produced = _out;
            return Status.Ok;
        }
        catch (NeedInputException)
        {
            return Status.NeedInput;
        }
        catch (BadDataException)
        {
            return Status.Error;
        }
    }

    sealed class NeedInputException : Exception { }
    sealed class BadDataException : Exception { }

    static readonly NeedInputException NeedInput = new();
    static readonly BadDataException Bad = new();

    void Fill()
    {
        while (_count <= 56 && _pos < _end)
        {
            _bits |= (ulong)_src[_pos++] << _count;
            _count += 8;
        }
    }

    uint Take(int n)
    {
        if (n == 0) return 0;
        if (_count < n)
        {
            Fill();
            if (_count < n) throw NeedInput;
        }
        uint v = (uint)(_bits & ((1UL << n) - 1));
        _bits >>= n;
        _count -= n;
        return v;
    }

    void Emit(byte b)
    {
        _window[(int)(_out & WindowMask)] = b;
        if (_out < _head.Length) _head[_out] = b;
        _out++;
        _s1 += b;
        _s2 += _s1;
        if (++_adlerPending == 5552)
        {
            _s1 %= 65521;
            _s2 %= 65521;
            _adlerPending = 0;
        }
    }

    void Stored()
    {
        Take(_count & 7);
        int len = (int)(Take(8) | (Take(8) << 8));
        int nlen = (int)(Take(8) | (Take(8) << 8));
        if ((len ^ 0xFFFF) != nlen) throw Bad;
        // Whole bytes may still sit in the bit buffer.
        while (len > 0 && _count >= 8)
        {
            Emit((byte)Take(8));
            len--;
        }
        if (_pos + len > _end) throw NeedInput;
        for (int i = 0; i < len; i++) Emit(_src[_pos++]);
    }

    void Dynamic()
    {
        int nlen = (int)Take(5) + 257;
        int ndist = (int)Take(5) + 1;
        int ncode = (int)Take(4) + 4;
        if (nlen > 286 || ndist > 30) throw Bad;
        Array.Clear(_lens, 0, 19);
        for (int i = 0; i < ncode; i++) _lens[CodeLengthOrder[i]] = (byte)Take(3);
        var codeTable = _dist; // reused: built again below
        if (!Build(_lens, 19, codeTable)) throw Bad;
        int n = 0;
        var all = new byte[nlen + ndist];
        while (n < nlen + ndist)
        {
            int sym = Decode(codeTable);
            if (sym < 16)
            {
                all[n++] = (byte)sym;
                continue;
            }
            int rep;
            byte val = 0;
            if (sym == 16)
            {
                if (n == 0) throw Bad;
                val = all[n - 1];
                rep = 3 + (int)Take(2);
            }
            else if (sym == 17) rep = 3 + (int)Take(3);
            else rep = 11 + (int)Take(7);
            if (n + rep > nlen + ndist) throw Bad;
            while (rep-- > 0) all[n++] = val;
        }
        if (all[256] == 0) throw Bad;
        Array.Copy(all, 0, _lens, 0, nlen);
        if (!Build(_lens, nlen, _lit)) throw Bad;
        var dl = new byte[ndist];
        Array.Copy(all, nlen, dl, 0, ndist);
        if (!Build(dl, ndist, _dist)) throw Bad;
        Codes(_lit, _dist);
    }

    void Codes(int[] lit, int[] dist)
    {
        while (true)
        {
            int sym = Decode(lit);
            if (sym < 256)
            {
                Emit((byte)sym);
                continue;
            }
            if (sym == 256) return;
            sym -= 257;
            if (sym >= 29) throw Bad;
            int len = LengthBase[sym] + (int)Take(LengthExtra[sym]);
            int ds = Decode(dist);
            if (ds >= 30) throw Bad;
            int d = DistBase[ds] + (int)Take(DistExtra[ds]);
            if (d > _out) throw Bad;
            long from = _out - d;
            for (int i = 0; i < len; i++) Emit(_window[(int)((from + i) & WindowMask)]);
        }
    }

    int Decode(int[] table)
    {
        if (_count < 15) Fill();
        int e = table[(int)(_bits & ((1 << PrimaryBits) - 1))];
        if (e < 0)
        {
            int sub = e & 0xFFFFFF;
            int subBits = (e >> 24) & 0x1F;
            e = table[sub + (int)((_bits >> PrimaryBits) & ((1UL << subBits) - 1))];
        }
        int len = e >> 16;
        if (len == 0) throw Bad;
        if (len > _count) throw (_pos >= _end ? NeedInput : Bad);
        _bits >>= len;
        _count -= len;
        return e & 0xFFFF;
    }

    /// <summary>
    /// Canonical Huffman decode table: entry = symbol | length &lt;&lt; 16; codes longer than the primary bits go
    /// through a sub-table (entry &lt; 0: bit 31 set, sub-table bits in 24..28, offset in 0..23).
    /// An incomplete code is allowed (zlib allows it for a single distance code); oversubscribed is not.
    /// </summary>
    static bool Build(byte[] lengths, int n, int[] table)
    {
        Span<int> count = stackalloc int[16];
        Span<int> next = stackalloc int[16];
        int maxLen = 0;
        for (int i = 0; i < n; i++)
        {
            count[lengths[i]]++;
            if (lengths[i] > maxLen) maxLen = lengths[i];
        }
        count[0] = 0;
        int left = 1;
        for (int l = 1; l < 16; l++)
        {
            left = (left << 1) - count[l];
            if (left < 0) return false;
        }
        int code = 0;
        for (int l = 1; l < 16; l++)
        {
            code = (code + count[l - 1]) << 1;
            next[l] = code;
        }
        Array.Clear(table, 0, table.Length);
        int primary = 1 << PrimaryBits;
        int subBits = Math.Max(0, maxLen - PrimaryBits);
        int subSize = 1 << subBits;
        int nextSub = primary;
        for (int sym = 0; sym < n; sym++)
        {
            int len = lengths[sym];
            if (len == 0) continue;
            int c = next[len]++;
            int rev = 0;
            for (int b = 0; b < len; b++) rev |= ((c >> b) & 1) << (len - 1 - b);
            int entry = sym | (len << 16);
            if (len <= PrimaryBits)
            {
                for (int i = rev; i < primary; i += 1 << len) table[i] = entry;
                continue;
            }
            int prefix = rev & (primary - 1);
            int p = table[prefix];
            int off;
            if (p < 0) off = p & 0xFFFFFF;
            else
            {
                off = nextSub;
                nextSub += subSize;
                if (nextSub > table.Length) return false;
                table[prefix] = unchecked((int)0x80000000) | (subBits << 24) | off;
            }
            int step = 1 << (len - PrimaryBits);
            for (int j = rev >> PrimaryBits; j < subSize; j += step) table[off + j] = entry;
        }
        return true;
    }
}
