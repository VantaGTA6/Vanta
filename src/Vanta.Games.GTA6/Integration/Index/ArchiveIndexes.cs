using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;

namespace Vanta.Games.GTA6.Integration.Index;

/// <summary>
/// Archive indices for the features that read the game at run time: the index of an archive, found with
/// <see cref="IndexStore.Find"/> and loaded once, and the bytes of one of its entries.
/// </summary>
public static class ArchiveIndexes
{
    static readonly ConcurrentDictionary<string, (DateTime Stamp, ArchiveIndex Index)> Loaded = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The index of <paramref name="archiveId"/> ("data.rpf", "pack/story000/story000.rpf"), or null when no index folder
    /// has it. When <paramref name="archivePath"/> is given, an index recorded for an archive of another size is ignored.
    /// </summary>
    public static ArchiveIndex Get(string archiveId, string archivePath = null, string dumpsDir = null)
    {
        string path = IndexStore.Find(IndexStore.Stem(archiveId) + ".json", dumpsDir);
        if (path == null) return null;
        ArchiveIndex ix;
        try
        {
            var stamp = File.GetLastWriteTimeUtc(path);
            if (Loaded.TryGetValue(path, out var hit) && hit.Stamp == stamp) ix = hit.Index;
            else
            {
                ix = ArchiveIndex.Load(path);
                Loaded[path] = (stamp, ix);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            return null;
        }
        if (archivePath != null && ix.Size > 0 && File.Exists(archivePath) && new FileInfo(archivePath).Length != ix.Size) return null;
        return ix;
    }

    /// <summary>Forgets the loaded indices (after a rebuild).</summary>
    public static void Clear() => Loaded.Clear();

    /// <summary>Every stream of an entry inflated and joined (system page, then graphics pages).</summary>
    public static byte[] Read(string archivePath, IndexEntry e)
    {
        using var f = new FileStream(archivePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1 << 16, FileOptions.RandomAccess);
        return Read(f, e);
    }

    public static byte[] Read(FileStream f, IndexEntry e)
    {
        if (e.Streams.Count == 1) return ResourceNames.ReadStream(f, e.Streams[0]);
        var parts = e.Streams.Select(s => ResourceNames.ReadStream(f, s)).ToList();
        var b = new byte[parts.Sum(p => (long)p.Length)];
        int at = 0;
        foreach (var p in parts)
        {
            Buffer.BlockCopy(p, 0, b, at, p.Length);
            at += p.Length;
        }
        return b;
    }

    /// <summary>Bytes from the entry offset to the 16-byte aligned end of its last stream (what a reader scanning streams may read).</summary>
    public static long Span(IndexEntry e) =>
        e.Streams.Count == 0 ? e.CSize : ((e.Streams[^1][0] + e.Streams[^1][1] + 15) & ~15L) - e.Off;
}
