using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using Vanta.Games.GTA6.Integration.Index;
using Vanta.Games.GTA6.Integration.Ped;

namespace Vanta.Games.GTA6.Integration.Map.Build;

/// <summary>
/// Reading the self-describing metadata resources (PRD0 type 0x7a) of levels.rpf that hold the map: struct hashes,
/// loading (system page alone, or with the graphics pages that some instance blocks live in) and member access by hash.
/// </summary>
public static class MapMeta
{
    /// <summary>Map data root (one per map file): name +0x08, parent +0x68, instanced batches +0x140.</summary>
    public const uint MapData = 0xd3593fa6;
    /// <summary>Placed entity, 0x90 bytes.</summary>
    public const uint Entity = 0xce501483;
    /// <summary>Archetype definition, 184 bytes.</summary>
    public const uint Archetype = 0x82d6fc83;
    /// <summary>Interior archetype.</summary>
    public const uint MloArchetype = 0x10506455;
    /// <summary>Interior instance placed in a map file.</summary>
    public const uint MloInstance = 0x09cc28be;
    public const uint EntitySet = 0xd6a799f9;
    /// <summary>Named entity group: the file's entities are group-local.</summary>
    public const uint EntityGroup = 0x35abc248;
    public const uint PropBatch = 0xba049770;
    public const uint PropInstance = 0xea6b3a96;
    public const uint GrassBatch = 0x7c475b5d;
    public const uint GrassInstance = 0xed86f522;
    public const uint LightExtension = 0x27922c43;
    public const uint Light = 0xf54b227b;

    /// <summary>How far past the last indexed stream a graphics page compressed on its own is searched for.</summary>
    const int PageSearch = 256 << 10;

    public static bool IsMeta(byte[] sys) =>
        sys.Length >= 0x15 && sys[0x10] == (byte)'0' && sys[0x11] == (byte)'D' && sys[0x12] == (byte)'R' && sys[0x13] == (byte)'P' && sys[0x14] == (byte)'z';

    /// <summary>
    /// Graphics pages of a meta resource: the streams after the system page or, when the index has none, the bytes the
    /// block table reaches past the last stream. Small pages are stored raw right after the last zlib stream (16-byte
    /// aligned); when the last stream fills whole 64 KiB chunks the page is compressed on its own a little further on.
    /// </summary>
    public static byte[] ReadGfx(FileStream f, IndexEntry e, byte[] sys, int used)
    {
        if (used < e.Streams.Count)
        {
            var parts = new List<byte[]>();
            long len = 0;
            for (int i = used; i < e.Streams.Count; i++)
            {
                var p = ResourceNames.ReadStream(f, e.Streams[i]);
                parts.Add(p);
                len += p.Length;
            }
            if (parts.Count == 1) return parts[0];
            var all = new byte[len];
            int at = 0;
            foreach (var p in parts)
            {
                Buffer.BlockCopy(p, 0, all, at, p.Length);
                at += p.Length;
            }
            return all;
        }
        if (!IsMeta(sys) || e.Streams.Count == 0) return Array.Empty<byte>();
        long need = GfxExtent(sys);
        if (need <= 0 || need > 64 << 20) return Array.Empty<byte>();
        var last = e.Streams[^1];
        long pos = (last[0] + last[1] + 15) & ~15L;
        bool fullChunk = last[2] > 0 && last[2] % 0x10000 == 0;
        long window = fullChunk ? PageSearch + need + need / 8 + 1024 : need;
        window = Math.Max(0, Math.Min(window, f.Length - pos));
        var buf = new byte[window];
        f.Position = pos;
        int n = 0;
        while (n < buf.Length)
        {
            int k = f.Read(buf, n, buf.Length - n);
            if (k <= 0) break;
            n += k;
        }
        if (fullChunk && FindPageStream(buf, n, (int)need) is { } page) return page;
        int take = (int)Math.Min(need, n);
        if (take == buf.Length) return buf;
        return buf.AsSpan(0, take).ToArray();
    }

    /// <summary>Bytes of graphics page that the instance blocks of a meta resource reach.</summary>
    static long GfxExtent(byte[] sys)
    {
        ulong tab = U64(sys, 0x38);
        if (tab >> 28 != 5) return 0;
        long it = (long)(tab & 0x0FFFFFFF);
        int nbl = U16(sys, 0x4C);
        long max = 0;
        for (int i = 0; i < nbl; i++)
        {
            ulong p = U64(sys, it + 16 * i + 8);
            if (p >> 28 == 6) max = Math.Max(max, (long)(p & 0x0FFFFFFF) + U32(sys, it + 16 * i + 4));
        }
        return max;
    }

    /// <summary>First zlib stream at a 16-byte step that inflates to between need and need rounded up to 64 KiB.</summary>
    static byte[] FindPageStream(byte[] buf, int len, int need)
    {
        int max = (need + 0xFFFF) & ~0xFFFF;
        for (int at = 0; at + 2 <= Math.Min(len, PageSearch + 2); at += 16)
        {
            byte a = buf[at], b = buf[at + 1];
            if (a != 0x78 || ((a << 8) | b) % 31 != 0) continue;
            try
            {
                using var z = new ZLibStream(new MemoryStream(buf, at, len - at), CompressionMode.Decompress);
                var outp = new byte[max + 1];
                int n = 0;
                while (n < outp.Length)
                {
                    int r = z.Read(outp, n, outp.Length - n);
                    if (r <= 0) break;
                    n += r;
                }
                if (n >= need && n <= max) return outp.AsSpan(0, n).ToArray();
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException) { }
        }
        return null;
    }

    static ushort U16(byte[] b, long o) => o >= 0 && o + 2 <= b.Length ? BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan((int)o)) : (ushort)0;
    static uint U32(byte[] b, long o) => o >= 0 && o + 4 <= b.Length ? BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan((int)o)) : 0;
    static ulong U64(byte[] b, long o) => o >= 0 && o + 8 <= b.Length ? BinaryPrimitives.ReadUInt64LittleEndian(b.AsSpan((int)o)) : 0;

    // ---------------- members ----------------

    public static Meta7a.Member FindMember(Meta7a m, uint structHash, uint memberHash)
    {
        if (!m.Structs.TryGetValue(structHash, out var sd)) return null;
        foreach (var x in sd.Members)
            if (x.Hash == memberHash) return x;
        return null;
    }

    /// <summary>
    /// An integer member read as a signed number (8/16-bit signed and unsigned, 32-bit unsigned); null when the member
    /// is absent or of another type. 32-bit signed members are not read here: the map fields that matter use the
    /// other widths, and a missing value keeps its "unset" meaning.
    /// </summary>
    public static long? Int(Meta7a m, Meta7a.Member x, int o)
    {
        if (x == null) return null;
        var r = m.Resource;
        int p = o + (int)x.Off;
        return x.Ty switch
        {
            0x10 => p < r.Sys.Length ? (sbyte)r.Sys[p] : null,
            0x11 or 0x60 => p < r.Sys.Length ? r.Sys[p] : null,
            0x12 => (short)r.U16(p),
            0x13 => r.U16(p),
            0x15 or 0x4a => r.U32(p),
            _ => null,
        };
    }

    /// <summary>A plain number member (the integer types of <see cref="Int"/> and 32-bit floats); null otherwise.</summary>
    public static double? Num(Meta7a m, Meta7a.Member x, int o)
    {
        if (x == null) return null;
        if (x.Ty == 0x21) return m.Resource.F32(o + (int)x.Off);
        return Int(m, x, o);
    }

    /// <summary>Any numeric member, also 32-bit signed and half floats (light records).</summary>
    public static double? AnyNum(Meta7a m, Meta7a.Member x, int o)
    {
        if (x == null) return null;
        var r = m.Resource;
        int p = o + (int)x.Off;
        return x.Ty switch
        {
            0x14 => (int)r.U32(p),
            0x20 => Meta7a.Half(r.U16(p)),
            _ => Num(m, x, o),
        };
    }

    /// <summary>Byte size of an array element member (0 when unknown).</summary>
    public static int ElemSize(Meta7a m, Meta7a.Member el) => el.Ty switch
    {
        0x01 or 0x10 or 0x11 or 0x60 => 1,
        0x12 or 0x13 => 2,
        0x14 or 0x15 or 0x4a or 0x21 => 4,
        0x31 or 0x32 or 0x33 or 0x34 => 16,
        0x08 or 0x4f or 0x07 or 0x4d => 8,
        0x52 => 16,
        0x05 => m.Structs.TryGetValue(el.Extra, out var s) ? (int)s.Size : 0,
        _ => 0,
    };

    /// <summary>
    /// Elements of an array member (type 0x52: u64 pointer, u16 count) of the object at <paramref name="o"/>: the
    /// element member and the offset of each element. Empty when the array does not resolve.
    /// </summary>
    public static (Meta7a.Member El, List<int> At) Array52(Meta7a m, uint structHash, Meta7a.Member x, int o)
    {
        var at = new List<int>();
        if (x == null || x.Ty != 0x52 || !m.Structs.TryGetValue(structHash, out var sd) || x.Reference >= sd.Members.Length) return (null, at);
        var el = sd.Members[x.Reference];
        var r = m.Resource;
        int p = o + (int)x.Off;
        int n = r.U16(p + 8);
        if (m.Ptr(r.U64(p)) is not { } bp) return (el, at);
        int esz = ElemSize(m, el);
        if (esz == 0 || n > 100_000) return (el, at);
        for (int i = 0; i < n; i++) at.Add(bp.Item2 + i * esz);
        return (el, at);
    }

    /// <summary>Struct objects of an array member: embedded structs or pointers to structs.</summary>
    public static List<(uint Hash, int Off)> StructArray(Meta7a m, uint structHash, uint memberHash, int o)
    {
        var res = new List<(uint, int)>();
        var (el, at) = Array52(m, structHash, FindMember(m, structHash, memberHash), o);
        if (el == null) return res;
        foreach (int a in at)
        {
            if (el.Ty == 0x05) res.Add((el.Extra, a));
            else if (el.Ty == 0x07 && m.Ptr(m.Resource.U64(a)) is { } pr) res.Add((el.Extra != 0 ? el.Extra : pr.Item1, pr.Item2));
        }
        return res;
    }

    /// <summary>Non-negative integers of an array member of integers.</summary>
    public static List<long> IntArray(Meta7a m, uint structHash, uint memberHash, int o)
    {
        var res = new List<long>();
        var (el, at) = Array52(m, structHash, FindMember(m, structHash, memberHash), o);
        if (el == null) return res;
        var r = m.Resource;
        foreach (int a in at)
        {
            long? v = el.Ty switch
            {
                0x10 => a < r.Sys.Length ? (sbyte)r.Sys[a] : null,
                0x11 or 0x60 => a < r.Sys.Length ? r.Sys[a] : null,
                0x12 => (short)r.U16(a),
                0x13 => r.U16(a),
                0x14 => (int)r.U32(a),
                0x15 or 0x4a => r.U32(a),
                _ => null,
            };
            if (v is >= 0) res.Add(v.Value);
        }
        return res;
    }
}
