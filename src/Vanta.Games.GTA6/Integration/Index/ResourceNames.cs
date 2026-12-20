using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Vanta.Games.GTA6.Integration.Index;

/// <summary>
/// Names carved resources from their own bytes: a resource keeps its name as "&lt;name&gt;.#&lt;tag&gt;" in its system
/// page (dr, ft, dd, bn ...), a texture dictionary keeps it after its page map, and a drawable dictionary lists its
/// members as "&lt;member&gt;.#dr" strings referenced by their drawable roots.
/// </summary>
public static class ResourceNames
{
    /// <summary>Fills <see cref="IndexEntry.Name"/>, <see cref="IndexEntry.RType"/> and members for every resource entry.</summary>
    public static void Recover(string archivePath, ArchiveIndex ix, Action<long, long> progress, CancellationToken cancel)
    {
        var todo = Enumerable.Range(0, ix.Entries.Count).Where(i => ix.Entries[i].Kind is EntryKind.Resource or EntryKind.RageObj).ToList();
        long total = todo.Count;
        long done = 0;
        var parts = Partitioner(todo, 256);
        Parallel.ForEach(parts, new ParallelOptions { CancellationToken = cancel, MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount) }, chunk =>
        {
            using var f = new FileStream(archivePath, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16, FileOptions.RandomAccess);
            foreach (int i in chunk)
            {
                var e = ix.Entries[i];
                try
                {
                    var sys = ReadSys(f, e, out _);
                    if (sys != null) Name(e, sys);
                }
                catch (Exception) when (!cancel.IsCancellationRequested)
                {
                    // A damaged or misgrouped entry keeps no name.
                }
                long d = Interlocked.Increment(ref done);
                if (d % 2000 == 0) progress?.Invoke(d, total);
            }
        });
        progress?.Invoke(total, total);
        ix.NamesDone = true;
    }

    static IEnumerable<List<int>> Partitioner(List<int> all, int size)
    {
        for (int i = 0; i < all.Count; i += size) yield return all.GetRange(i, Math.Min(size, all.Count - i));
    }

    static void Name(IndexEntry e, byte[] sys)
    {
        if (FindResourceName(sys) is { } found)
        {
            e.Name = found.Name;
            e.RType = found.Tag;
            var members = DictionaryMembers(sys);
            e.Members = members.Count > 0 ? members : null;
        }
        else if (LooksLikeTxd(sys))
        {
            e.RType = "txd";
            e.Name = TxdName(sys);
        }
    }

    /// <summary>Reads and decompresses one stream (or copies a stored chunk).</summary>
    public static byte[] ReadStream(FileStream f, long[] st)
    {
        long off = st[0], csize = st[1], usize = st[2];
        var raw = new byte[csize];
        f.Position = off;
        f.ReadExactly(raw);
        if (csize == usize) return raw;
        var output = new byte[usize];
        using var z = new ZLibStream(new MemoryStream(raw), CompressionMode.Decompress);
        int n = 0;
        while (n < output.Length)
        {
            int r = z.Read(output, n, output.Length - n);
            if (r <= 0) break;
            n += r;
        }
        if (n != output.Length) throw new InvalidDataException($"stream at 0x{off:X} inflated to {n} bytes, expected {usize}");
        return output;
    }

    /// <summary>
    /// The system page of a resource entry. Usually stream 0, but large resources split it over several streams:
    /// streams are appended until the page-map pointer (u64 at +0x08) falls inside, and then while the next stream
    /// is referenced densely by aligned system pointers (a small second system stream, or the vertex array of a
    /// bound that only one pointer reaches).
    /// </summary>
    public static byte[] ReadSys(FileStream f, IndexEntry e, out int used)
    {
        used = 0;
        if (e.Streams.Count == 0) return null;
        var parts = new List<byte[]> { ReadStream(f, e.Streams[0]) };
        long len = parts[0].Length;
        int n = 1;
        ulong pm = parts[0].Length >= 16 ? BinaryPrimitives.ReadUInt64LittleEndian(parts[0].AsSpan(8)) : 0;
        if (pm >> 28 == 5)
        {
            long need = (long)(pm & 0x0FFFFFFF) + 8;
            while (len < need && n < e.Streams.Count)
            {
                var p = ReadStream(f, e.Streams[n++]);
                parts.Add(p);
                len += p.Length;
            }
        }
        var sys = Concat(parts, len);
        while (n < e.Streams.Count)
        {
            long next = e.Streams[n][2];
            int targets = 0;
            bool exactStart = false;
            for (int o = 0; o + 8 <= sys.Length; o += 8)
            {
                ulong p = BinaryPrimitives.ReadUInt64LittleEndian(sys.AsSpan(o));
                if (p >> 28 != 5 || (p & 3) != 0) continue;
                long t = (long)(p & 0x0FFFFFFF);
                if (t >= sys.Length && t < sys.Length + next)
                {
                    targets++;
                    if (t == sys.Length) exactStart = true;
                }
            }
            exactStart &= next <= 1 << 20;
            if (targets < Math.Max(2, next / 65536) && !exactStart) break;
            var more = ReadStream(f, e.Streams[n++]);
            sys = Concat(new List<byte[]> { sys, more }, sys.Length + more.Length);
        }
        used = n;
        return sys;
    }

    static byte[] Concat(List<byte[]> parts, long len)
    {
        if (parts.Count == 1) return parts[0];
        var b = new byte[len];
        int at = 0;
        foreach (var p in parts)
        {
            Buffer.BlockCopy(p, 0, b, at, p.Length);
            at += p.Length;
        }
        return b;
    }

    static bool IsNameChar(byte c) => (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_' || c == '-';

    static bool IsLower(byte c) => c >= 'a' && c <= 'z';

    /// <summary>
    /// Finds "&lt;name&gt;.#&lt;tag&gt;" by its ".#" and walks back over name characters. Where a system pointer of the
    /// page points into the walked-back run, the name starts there (the byte in front may be the tail of other data).
    /// </summary>
    public static (string Name, string Tag)? FindResourceName(byte[] sys)
    {
        var span = sys.AsSpan();
        int i = 0;
        while (true)
        {
            int p = span.Slice(i).IndexOf(".#"u8);
            if (p < 0) return null;
            int at = i + p;
            if (at + 4 > sys.Length) return null;
            if (IsLower(sys[at + 2]) && IsLower(sys[at + 3]))
            {
                int s = at;
                while (s > 0 && IsNameChar(sys[s - 1])) s--;
                if (s < at)
                {
                    int pointed = int.MaxValue;
                    for (int o = 0; o + 8 <= sys.Length; o += 8)
                    {
                        ulong ptr = BinaryPrimitives.ReadUInt64LittleEndian(span.Slice(o));
                        if (ptr >> 28 != 5) continue;
                        long t = (long)(ptr & 0x0FFFFFFF);
                        if (t >= s && t < at && t < pointed) pointed = (int)t;
                    }
                    if (pointed != int.MaxValue) s = pointed;
                }
                if (at - s >= 2)
                    return (System.Text.Encoding.ASCII.GetString(sys, s, at - s), System.Text.Encoding.ASCII.GetString(sys, at + 2, 2));
            }
            i = at + 2;
        }
    }

    static ulong U64(byte[] b, long o) => o >= 0 && o + 8 <= b.Length ? BinaryPrimitives.ReadUInt64LittleEndian(b.AsSpan((int)o)) : 0;

    static ushort U16(byte[] b, long o) => o >= 0 && o + 2 <= b.Length ? BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan((int)o)) : (ushort)0;

    static long SysOff(byte[] sys, ulong ptr) => ptr >> 28 == 5 && (long)(ptr & 0x0FFFFFFF) < sys.Length ? (long)(ptr & 0x0FFFFFFF) : -1;

    static bool HasLodModels(byte[] sys, long root, int lod)
    {
        long entry = SysOff(sys, U64(sys, root + 0x50 + 8 * lod));
        if (entry < 0 || entry + 16 > sys.Length) return false;
        long array = SysOff(sys, U64(sys, entry));
        int count = U16(sys, entry + 8);
        if (array < 0 || count < 1 || count >= 64 || array + 8 * count > sys.Length) return false;
        for (int k = 0; k < count; k++)
            if (SysOff(sys, U64(sys, array + 8 * k)) < 0) return false;
        return true;
    }

    /// <summary>
    /// Named drawable roots with valid LOD tables. A single drawable, a fragment or a root with its own LOD table is
    /// not a dictionary (other named drawables are then its embedded parts).
    /// </summary>
    public static List<string> DictionaryMembers(byte[] sys)
    {
        var none = new List<string>();
        if (FindResourceName(sys) is { Tag: "ft" }) return none;
        for (int lod = 0; lod < 4; lod++)
            if (HasLodModels(sys, 0, lod)) return none;
        var names = new List<(int Start, string Name)>();
        var span = sys.AsSpan();
        int from = 0;
        while (true)
        {
            int p = span.Slice(from).IndexOf(".#dr"u8);
            if (p < 0) break;
            int at = from + p;
            from = at + 1;
            if (at + 4 >= sys.Length || sys[at + 4] != 0) continue;
            int start = at;
            while (start > 0 && IsNameChar(sys[start - 1])) start--;
            if (at - start >= 2) names.Add((start, System.Text.Encoding.ASCII.GetString(sys, start, at - start)));
        }
        if (names.Count < 2) return none;
        var refs = names.Select(n => n.Start).Distinct().ToDictionary(s => (long)s, _ => new List<long>());
        for (long loc = 0xA8; loc + 8 <= sys.Length; loc += 8)
        {
            long t = SysOff(sys, U64(sys, loc));
            if (t >= 0 && refs.TryGetValue(t, out var l)) l.Add(loc);
        }
        var seen = new HashSet<string>();
        var members = new List<string>();
        foreach (var (start, name) in names)
        {
            foreach (long loc in refs[start])
            {
                long root = loc - 0xA8;
                bool lods = false;
                for (int lod = 0; lod < 4 && !lods; lod++) lods = HasLodModels(sys, root, lod);
                if (lods && seen.Add(name)) members.Add(name);
            }
        }
        return members.Count < 2 ? none : members;
    }

    /// <summary>Heuristic for a texture dictionary system page (pgDictionary of textures).</summary>
    public static bool LooksLikeTxd(byte[] sys)
    {
        if (sys.Length < 0x40) return false;
        return U64(sys, 0x10) == 0 && U64(sys, 0x20) >> 28 == 5 && U64(sys, 0x30) >> 28 == 5
            && U16(sys, 0x28) > 0 && U16(sys, 0x28) == U16(sys, 0x38) && U16(sys, 0x2A) == U16(sys, 0x3A);
    }

    /// <summary>Name of a texture dictionary: the first string after its page map, if any.</summary>
    public static string TxdName(byte[] sys)
    {
        long pm = SysOff(sys, U64(sys, 8));
        if (pm < 0) return null;
        for (long o = pm + 16; o < sys.Length && o < pm + 0x200; o++)
        {
            if (sys[o] == 0) continue;
            int end = Array.IndexOf(sys, (byte)0, (int)o);
            if (end < 0) return null;
            int len = end - (int)o;
            if (len == 0 || len > 256) return null;
            for (long k = o; k < end; k++)
                if (sys[k] < 0x20 || sys[k] >= 0x7F) return null;
            return System.Text.Encoding.ASCII.GetString(sys, (int)o, len);
        }
        return null;
    }
}
