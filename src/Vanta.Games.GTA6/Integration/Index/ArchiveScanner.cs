using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Vanta.Games.GTA6.Integration.Index;

/// <summary>
/// Finds every zlib stream in the data area of an RPF9 archive and groups them into entries, without the
/// (encrypted) table of contents. Entries are 16-byte aligned. A large entry is either one zlib stream or a run of
/// back-to-back streams that each inflate to exactly 64 KiB (the last one shorter); a 64 KiB chunk that does not
/// compress is stored raw instead (exactly 65,536 bytes, no zlib header) and the chunk after it is zlib again.
/// <para>
/// The archive is split in 256 MiB segments that are scanned in parallel; each finished segment is saved next to
/// the index (<c>&lt;stem&gt;.segs</c>), so an interrupted scan resumes where it stopped.
/// </para>
/// </summary>
public static class ArchiveScanner
{
    public const long Segment = 256L << 20;
    public const int Chunk = 65536;
    const int Window = 32 << 20;
    const int HeadLength = 256;
    const int MaxRawRun = 8;
    const int MaxRunChunks = 16 << 10;
    const int SegmentFormat = 1;

    /// <summary>One stream found by the scan, already classified from its first bytes.</summary>
    public struct RawStream
    {
        public long Off;
        public long CSize;
        public long USize;
        public EntryKind Kind;
        /// <summary>Resource type id (PRD0) or the first u32 of a binary entry.</summary>
        public uint Sub;
        /// <summary>u64 at +0x08 of the stream (the page-map pointer of a resource).</summary>
        public ulong PageMap;

        public bool IsRaw => CSize == USize && CSize > 0;
    }

    /// <summary>Scans (or reloads the saved segments of) an archive. <paramref name="progress"/> gets bytes done / total.</summary>
    public static List<RawStream> Scan(string archivePath, string segmentDir, long dataStart, Action<long, long> progress, CancellationToken cancel)
    {
        var fi = new FileInfo(archivePath);
        long size = fi.Length;
        long mtime = IndexStore.MTime(fi);
        Directory.CreateDirectory(segmentDir);
        int nseg = (int)((size + Segment - 1) / Segment);
        var results = new List<RawStream>[nseg];
        long done = 0;
        using var timer = progress == null ? null : new Timer(_ => progress(Math.Min(Interlocked.Read(ref done), size), size), null, 0, 500);
        Parallel.For(0, nseg, new ParallelOptions { CancellationToken = cancel, MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount) }, i =>
        {
            long s = Math.Max(i * Segment, dataStart);
            long e = Math.Min((i + 1) * Segment, size);
            long span = Math.Max(0, e - i * Segment);
            string cp = Path.Combine(segmentDir, $"{i:D5}_{size}_{mtime}_v{SegmentFormat}.bin");
            if (TryReadSegment(cp) is { } saved)
            {
                results[i] = saved;
                Interlocked.Add(ref done, span);
                return;
            }
            if (s >= e)
            {
                results[i] = new List<RawStream>();
                Interlocked.Add(ref done, span);
                return;
            }
            Interlocked.Add(ref done, s - i * Segment);
            var v = ScanSegment(archivePath, s, e, ref done, cancel);
            WriteSegment(cp, v);
            results[i] = v;
        });
        progress?.Invoke(size, size);
        var all = new List<RawStream>(results.Sum(r => r.Count));
        foreach (var r in results) all.AddRange(r);
        return all;
    }

    static List<RawStream> TryReadSegment(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            using var br = new BinaryReader(File.OpenRead(path));
            int n = br.ReadInt32();
            var list = new List<RawStream>(n);
            for (int k = 0; k < n; k++)
                list.Add(new RawStream { Off = br.ReadInt64(), CSize = br.ReadInt64(), USize = br.ReadInt64(), Kind = (EntryKind)br.ReadByte(), Sub = br.ReadUInt32(), PageMap = br.ReadUInt64() });
            return br.ReadInt32() == n ? list : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    static void WriteSegment(string path, List<RawStream> v)
    {
        string tmp = path + ".tmp";
        using (var bw = new BinaryWriter(File.Create(tmp)))
        {
            bw.Write(v.Count);
            foreach (var s in v)
            {
                bw.Write(s.Off); bw.Write(s.CSize); bw.Write(s.USize); bw.Write((byte)s.Kind); bw.Write(s.Sub); bw.Write(s.PageMap);
            }
            bw.Write(v.Count);
        }
        File.Move(tmp, path, overwrite: true);
    }

    sealed class Reader : IDisposable
    {
        public readonly FileStream File;
        public readonly ZlibProbe Probe = new(HeadLength);
        byte[] _big = Array.Empty<byte>();

        public Reader(string path) => File = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1, FileOptions.RandomAccess);

        public void Dispose() => File.Dispose();

        public int ReadAt(long pos, byte[] buf, int count)
        {
            File.Position = pos;
            int n = 0;
            while (n < count)
            {
                int r = File.Read(buf, n, count - n);
                if (r <= 0) break;
                n += r;
            }
            return n;
        }

        /// <summary>Inflates the stream at <paramref name="pos"/>, reading from the file when it runs past <paramref name="pre"/>.</summary>
        public RawStream? InflateAt(long pos, byte[] pre, int preStart, int preEnd)
        {
            var st = Probe.Run(pre, preStart, preEnd, out int used, out long produced);
            if (st == ZlibProbe.Status.NeedInput)
            {
                long left = File.Length - pos;
                for (long want = Math.Max(4L << 20, (preEnd - preStart) * 2L); ; want *= 4)
                {
                    int n = (int)Math.Min(Math.Min(want, left), 1L << 30);
                    if (_big.Length < n) _big = new byte[n];
                    n = ReadAt(pos, _big, n);
                    st = Probe.Run(_big, 0, n, out used, out produced);
                    if (st != ZlibProbe.Status.NeedInput || n >= left || n >= 1 << 30) break;
                }
            }
            if (st != ZlibProbe.Status.Ok || produced == 0) return null;
            return Make(pos, used, produced, Probe.Head);
        }
    }

    static RawStream Make(long off, long csize, long usize, ReadOnlySpan<byte> head)
    {
        var (kind, sub) = Classify(head);
        return new RawStream
        {
            Off = off, CSize = csize, USize = usize, Kind = kind, Sub = sub,
            PageMap = head.Length >= 16 ? BinaryPrimitives.ReadUInt64LittleEndian(head.Slice(8)) : 0,
        };
    }

    static long Align16(long v) => (v + 15) & ~15L;

    static List<RawStream> ScanSegment(string path, long start, long end, ref long done, CancellationToken cancel)
    {
        using var rd = new Reader(path);
        var res = new List<RawStream>();
        long pos = Align16(start);
        var win = new byte[Window];
        long winOff = -1;
        int winLen = 0;
        long lastReport = pos;
        long chunkEnd = -1;
        while (pos < end)
        {
            if (winOff < 0 || pos < winOff || pos + 2 > winOff + winLen)
            {
                cancel.ThrowIfCancellationRequested();
                winLen = rd.ReadAt(pos, win, Window);
                if (winLen < 2) break;
                winOff = pos;
            }
            int i = (int)(pos - winOff);
            RawStream? z = null;
            if (ZlibProbe.IsHeader(win[i], win[i + 1]))
            {
                // A stream that runs past the window: move the window to it first (cheaper than the big read).
                var st = rd.Probe.Run(win, i, winLen, out int used, out long produced);
                if (st == ZlibProbe.Status.NeedInput && i > 0 && winLen == Window)
                {
                    winLen = rd.ReadAt(pos, win, Window);
                    winOff = pos;
                    i = 0;
                    st = rd.Probe.Run(win, 0, winLen, out used, out produced);
                }
                if (st == ZlibProbe.Status.Ok && produced > 0) z = Make(pos, used, produced, rd.Probe.Head);
                else if (st == ZlibProbe.Status.NeedInput) z = rd.InflateAt(pos, win, i, winLen);
            }
            long? next = null;
            if (z is { } s)
            {
                long n = Align16(pos + s.CSize);
                chunkEnd = s.USize == Chunk ? n : -1;
                res.Add(s);
                next = n;
            }
            else if (pos == chunkEnd)
            {
                chunkEnd = -1;
                var run = RawRun(rd, pos);
                if (run != null)
                {
                    var last = run[^1];
                    res.AddRange(run);
                    next = Align16(last.Off + last.CSize);
                }
            }
            pos = next ?? pos + 16;
            if (pos - lastReport > (8 << 20))
            {
                Interlocked.Add(ref done, pos - lastReport);
                lastReport = pos;
            }
        }
        long fin = Math.Max(end, lastReport);
        Interlocked.Add(ref done, Math.Max(0, Math.Min(fin - lastReport, end - lastReport)));
        return res;
    }

    /// <summary>
    /// Follows a chunked entry from <paramref name="pos"/>, the aligned end of a chunk that inflated to exactly 64 KiB,
    /// when the bytes there are not a zlib stream. The run counts only when it holds a stored chunk and ends in a
    /// zlib chunk shorter than 64 KiB.
    /// </summary>
    static List<RawStream> RawRun(Reader rd, long pos)
    {
        var run = new List<RawStream>();
        long p = pos;
        int rawInRow = 0;
        var buf = new byte[2 * Chunk + 64];
        while (run.Count < MaxRunChunks)
        {
            int n = rd.ReadAt(p, buf, buf.Length);
            if (n < 2) return null;
            RawStream? z = null;
            if (ZlibProbe.IsHeader(buf[0], buf[1]) && rd.Probe.Run(buf, 0, n, out int used, out long produced) == ZlibProbe.Status.Ok && produced > 0)
                z = Make(p, used, produced, rd.Probe.Head);
            if (z is { } s)
            {
                if (s.USize > Chunk) return null;
                run.Add(s);
                if (s.USize < Chunk) return run.Any(r => r.IsRaw) ? run : null;
                rawInRow = 0;
                p = Align16(p + s.CSize);
                continue;
            }
            if (rawInRow >= MaxRawRun || n < Chunk) return null;
            if (HoldsCompleteStream(rd.Probe, buf, Chunk)) return null;
            run.Add(Make(p, Chunk, Chunk, buf.AsSpan(0, HeadLength)));
            rawInRow++;
            p += Chunk;
        }
        return null;
    }

    /// <summary>True when a zlib stream that ends inside the first <paramref name="len"/> bytes starts at an aligned offset of them.</summary>
    static bool HoldsCompleteStream(ZlibProbe probe, byte[] buf, int len)
    {
        for (int at = 0; at + 2 <= len; at += 16)
            if (ZlibProbe.IsHeader(buf[at], buf[at + 1]) && probe.Run(buf, at, len, out _, out long produced) == ZlibProbe.Status.Ok && produced > 0)
                return true;
        return false;
    }

    /// <summary>Kind and sub type from the first bytes of a stream.</summary>
    public static (EntryKind Kind, uint Sub) Classify(ReadOnlySpan<byte> h)
    {
        var body = h.Length >= 3 && h[0] == 0xEF && h[1] == 0xBB && h[2] == 0xBF ? h.Slice(3) : h;
        if (body.StartsWith("<?xml"u8) || (body.Length > 1 && body[0] == '<' && char.IsAsciiLetter((char)body[1])))
            return (EntryKind.Xml, 0);
        if (h.StartsWith("RBF0"u8)) return (EntryKind.Rbf, 0);
        if (h.StartsWith("PSIN"u8)) return (EntryKind.Pso, 0);
        if (h.StartsWith("GFX"u8) || h.StartsWith("CFX"u8)) return (EntryKind.Gfx, 0);
        if (h.StartsWith("DDS "u8)) return (EntryKind.Dds, 0);
        if (h.StartsWith("\x89PNG"u8)) return (EntryKind.Png, 0);
        if (h.Length >= 0x18 && h.Slice(0x10, 4).SequenceEqual("0DRP"u8))
            return (EntryKind.Resource, BinaryPrimitives.ReadUInt32LittleEndian(h.Slice(0x14)));
        uint p = U32(h, 8);
        if (h.Length >= 16 && (p & 0xF0000000) == 0x50000000 && U32(h, 12) == 0) return (EntryKind.RageObj, 0);
        int take = Math.Min(128, h.Length);
        int printable = 0;
        for (int k = 0; k < take; k++)
        {
            byte c = h[k];
            if (c == '\n' || c == '\r' || c == '\t' || (c >= 0x20 && c < 0x7F)) printable++;
        }
        if (h.Length >= 32 && printable * 100 / take > 95) return (EntryKind.Text, 0);
        return (EntryKind.Bin, U32(h, 0));
    }

    static uint U32(ReadOnlySpan<byte> b, int o) => b.Length >= o + 4 ? BinaryPrimitives.ReadUInt32LittleEndian(b.Slice(o)) : 0;

    static bool StartsNewFile(EntryKind k) => k is EntryKind.Resource or EntryKind.RageObj or EntryKind.Pso or EntryKind.Rbf or EntryKind.Gfx or EntryKind.Dds or EntryKind.Png;

    /// <summary>System-page bytes a resource needs: its page-map pointer (+0x08) plus the 8-byte map header.</summary>
    static long SysNeed(in RawStream s) =>
        s.Kind == EntryKind.RageObj && s.PageMap >> 28 == 5 ? (long)(s.PageMap & 0x0FFFFFFF) + 8 : 0;

    /// <summary>
    /// Merges streams into entries: streams right after one that inflated to exactly 64 KiB continue the same file;
    /// other back-to-back streams are more pages of the same resource unless the stream itself starts a new file.
    /// </summary>
    public static List<IndexEntry> Group(List<RawStream> streams)
    {
        streams.Sort((a, b) => a.Off.CompareTo(b.Off));
        var clean = new List<RawStream>(streams.Count);
        foreach (var s in streams)
        {
            if (clean.Count > 0 && s.Off < clean[^1].Off + clean[^1].CSize) continue;
            clean.Add(s);
        }
        var output = new List<IndexEntry>();
        long nextOff = long.MinValue;
        long lastU = 0;
        long sysNeed = 0;
        foreach (var s in clean)
        {
            long alignedEnd = Align16(s.Off + s.CSize);
            bool contiguous = s.Off == nextOff;
            // Resources start on a 4 KiB boundary + 0x10: a contiguous resource stream that does not is a later
            // system-page group of the previous resource.
            bool misalignedObj = s.Kind == EntryKind.RageObj && s.Off % 4096 != 0x10;
            // A later system-page group can also land on such a boundary while the previous entry's page map
            // still lies past the bytes it has.
            bool sysShort = output.Count > 0 && output[^1].USize < sysNeed;
            bool cont = contiguous && output.Count > 0 && (lastU == Chunk || !StartsNewFile(s.Kind) || misalignedObj || sysShort);
            if (!cont) sysNeed = SysNeed(s);
            if (cont)
            {
                var e = output[^1];
                e.CSize += s.CSize;
                e.USize += s.USize;
                e.Streams.Add(new[] { s.Off, s.CSize, s.USize });
            }
            else
            {
                var (sub, ext) = SubAndExt(s.Kind, s.Sub);
                output.Add(new IndexEntry
                {
                    Off = s.Off, CSize = s.CSize, USize = s.USize, Kind = s.Kind, Sub = sub, Ext = ext,
                    Streams = { new[] { s.Off, s.CSize, s.USize } },
                });
            }
            nextOff = alignedEnd;
            lastU = s.USize;
        }
        return output;
    }

    static (string Sub, string Ext) SubAndExt(EntryKind kind, uint sub) => kind switch
    {
        EntryKind.Resource => (sub.ToString("x"), "r" + sub.ToString("x")),
        EntryKind.RageObj => ("", "rsc"),
        EntryKind.Xml => ("", "xml"),
        EntryKind.Rbf => ("", "rbf"),
        EntryKind.Pso => ("", "pso"),
        EntryKind.Gfx => ("", "gfx"),
        EntryKind.Dds => ("", "dds"),
        EntryKind.Png => ("", "png"),
        EntryKind.Text => ("", "txt"),
        _ => (sub.ToString("x8"), "bin"),
    };
}
