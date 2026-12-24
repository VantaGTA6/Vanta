using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using Microsoft.Win32.SafeHandles;
using Vanta.Games.GTA6.Integration.Index;

namespace Vanta.Games.GTA6.Integration.Ped;

/// <summary>
/// Reads carved entries of an archive through their index streams. A stream whose compressed and decompressed
/// sizes are equal is stored as is; any other is one zlib stream. Thread-safe: reads go through
/// <see cref="RandomAccess"/> on one shared handle.
/// </summary>
public sealed class PackEntries : IDisposable
{
    readonly SafeFileHandle _h;
    readonly long _length;

    public PackEntries(string archivePath)
    {
        _h = File.OpenHandle(archivePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, FileOptions.RandomAccess);
        _length = RandomAccess.GetLength(_h);
    }

    public void Dispose() => _h.Dispose();

    byte[] ReadRaw(long off, long len)
    {
        len = Math.Max(0, Math.Min(len, _length - off));
        var b = new byte[len];
        int n = 0;
        while (n < b.Length)
        {
            int k = RandomAccess.Read(_h, b.AsSpan(n), off + n);
            if (k <= 0) break;
            n += k;
        }
        return n == b.Length ? b : b[..n];
    }

    /// <summary>One stream [offset, compressed size, size], decompressed.</summary>
    public byte[] Stream(long[] st)
    {
        long off = st[0], cs = st[1], us = st[2];
        var raw = ReadRaw(off, cs);
        if (cs == us && cs > 0) return raw;
        var o = new byte[us];
        int n = 0;
        try
        {
            using var z = new ZLibStream(new MemoryStream(raw), CompressionMode.Decompress);
            while (n < o.Length)
            {
                int k = z.Read(o, n, o.Length - n);
                if (k <= 0) break;
                n += k;
            }
        }
        catch (InvalidDataException) { }
        return n == o.Length ? o : o[..n];
    }

    /// <summary>The first <paramref name="count"/> bytes of the entry's first stream (fewer when it is shorter).</summary>
    public byte[] Head(IndexEntry e, int count)
    {
        if (e.Streams.Count == 0 || count <= 0) return Array.Empty<byte>();
        long off = e.Streams[0][0], cs = e.Streams[0][1], us = e.Streams[0][2];
        if (cs == us) return ReadRaw(off, Math.Min(count, cs));
        var o = new byte[Math.Min(count, us)];
        // packed bytes to read: enough for data that hardly shrinks, all of them when that was not enough
        for (long take = Math.Min(cs, o.Length + 4096L); ; take = cs)
        {
            int n = 0;
            try
            {
                using var z = new ZLibStream(new MemoryStream(ReadRaw(off, take)), CompressionMode.Decompress);
                while (n < o.Length && z.Read(o, n, o.Length - n) is var k && k > 0) n += k;
            }
            catch (InvalidDataException) { }
            if (n == o.Length) return o;
            if (take == cs) return o[..n];
        }
    }

    /// <summary>Every stream of the entry, back to back.</summary>
    public byte[] Read(IndexEntry e)
    {
        using var ms = new MemoryStream((int)Math.Min(e.USize, int.MaxValue));
        foreach (var st in e.Streams) ms.Write(Stream(st));
        return ms.ToArray();
    }

    /// <summary>
    /// The system page of a resource and how many streams it took. The first stream is system memory; more streams
    /// follow while the page map pointer (+8) lies past what is read, then while 8-aligned system pointers land densely
    /// in the next stream (or one lands exactly at the start of a small next stream).
    /// </summary>
    public (byte[] Sys, int Streams) ReadSys(IndexEntry e)
    {
        if (e.Streams.Count == 0) throw new InvalidDataException("entry has no streams");
        var sys = new MemoryStream();
        sys.Write(Stream(e.Streams[0]));
        int n = 1;
        var buf = sys.GetBuffer();
        ulong pm = sys.Length >= 16 ? BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan(8, 8)) : 0;
        if (pm >> 28 == 5)
        {
            long need = (long)(pm & 0x0FFFFFFF) + 8;
            while (sys.Length < need && n < e.Streams.Count) sys.Write(Stream(e.Streams[n++]));
        }
        while (n < e.Streams.Count)
        {
            long len = sys.Length, next = e.Streams[n][2];
            var d = sys.GetBuffer().AsSpan(0, (int)len);
            int targets = 0;
            bool exactStart = false;
            for (int p = 0; p + 8 <= d.Length; p += 8)
            {
                ulong v = BinaryPrimitives.ReadUInt64LittleEndian(d.Slice(p, 8));
                if (v >> 28 != 5 || (v & 3) != 0) continue;
                long t = (long)(v & 0x0FFFFFFF);
                if (t >= len && t < len + next) { targets++; if (t == len) exactStart = true; }
            }
            exactStart &= next <= 1 << 20;
            if (targets < Math.Max(2, next / 65536) && !exactStart) break;
            sys.Write(Stream(e.Streams[n++]));
        }
        return (sys.ToArray(), n);
    }

    /// <summary>Only the system page (graphics pages can be tens of MB).</summary>
    public PedResource LoadSys(IndexEntry e) => new() { Sys = ReadSys(e).Sys };

    /// <summary>Raw bytes right after the entry's last stream (16-byte aligned), where small pages lie uncompressed.</summary>
    public byte[] After(IndexEntry e, int count) => ReadRaw((e.Streams[^1][0] + e.Streams[^1][1] + 15) & ~15L, count);

    /// <summary>
    /// A meta (0x7a) resource: system page and graphics pages. Small graphics pages are stored uncompressed right after
    /// the last stream (16-byte aligned), where the stream index does not see them; when the last stream fills whole
    /// 64 KiB chunks the page is compressed on its own a little further on instead. Either is read as far as the
    /// instance blocks reach.
    /// </summary>
    public PedResource LoadMeta(IndexEntry e)
    {
        var (sys, n) = ReadSys(e);
        var gfx = new MemoryStream();
        for (int i = n; i < e.Streams.Count; i++) gfx.Write(Stream(e.Streams[i]));
        var r = new PedResource { Sys = sys, Gfx = gfx.ToArray() };
        if (r.Gfx.Length == 0 && Meta7a.IsMeta(r))
        {
            int need = MetaGfxExtent(r);
            if (need > 0 && need <= 64 << 20)
            {
                var last = e.Streams[^1];
                long pos = (last[0] + last[1] + 15) & ~15L;
                bool fullChunk = last[2] > 0 && last[2] % 0x10000 == 0;
                int window = fullChunk ? PageSearch + need + need / 8 + 1024 : need;
                var b = ReadRaw(pos, window);
                byte[] page = (fullChunk ? FindPageStream(b, need) : null) ?? b[..Math.Min(need, b.Length)];
                r.Gfx = page;
            }
        }
        return r;
    }

    const int PageSearch = 256 << 10;

    /// <summary>Bytes of graphics page the meta block table reaches.</summary>
    static int MetaGfxExtent(PedResource r)
    {
        if (r.SysOff(r.U64(0x38)) is not int it) return 0;
        long max = 0;
        for (int i = 0; i < r.U16(0x4C); i++)
        {
            ulong p = r.U64(it + 16 * i + 8);
            if (p >> 28 == 6) max = Math.Max(max, (long)(p & 0x0FFFFFFF) + r.U32(it + 16 * i + 4));
        }
        return (int)Math.Min(max, int.MaxValue);
    }

    /// <summary>The first zlib stream at a 16-byte aligned offset that inflates to between <paramref name="need"/> and that rounded up to 64 KiB.</summary>
    static byte[]? FindPageStream(byte[] buf, int need)
    {
        int max = (need + 0xFFFF) & ~0xFFFF;
        for (int at = 0; at + 2 <= Math.Min(buf.Length, PageSearch + 2); at += 16)
        {
            byte a = buf[at], b = buf[at + 1];
            if (a != 0x78 || ((a << 8) | b) % 31 != 0) continue;
            try
            {
                using var z = new ZLibStream(new MemoryStream(buf, at, buf.Length - at), CompressionMode.Decompress);
                var o = new byte[max + 1];
                int n = 0;
                while (n < o.Length)
                {
                    int k = z.Read(o, n, o.Length - n);
                    if (k <= 0) break;
                    n += k;
                }
                if (n >= need && n <= max) return o[..n];
            }
            catch (InvalidDataException) { }
        }
        return null;
    }
}
