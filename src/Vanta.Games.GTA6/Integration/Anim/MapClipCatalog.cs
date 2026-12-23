using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.Integration.Toc;

namespace Vanta.Games.GTA6.Integration.Anim;

/// <summary>One clip dictionary of a map archive with its clip names (offset = resource offset, size = bytes it spans).</summary>
public sealed record MapClipDictionary(string Archive, string Name, long Offset, long StoredSize, IReadOnlyList<string> Clips);

/// <summary>A clip found for a model: dictionary and clip index in it.</summary>
public sealed record MapClipHit(MapClipDictionary Dictionary, int ClipIndex, string ClipName);

/// <summary>
/// Clip dictionaries that live among the map resources (levels.rpf has ~170: fans, wind pumps, doors, vehicle roofs,
/// destruction sets). Their clips are named after the model they move (GTA V's archetype clip dictionary convention:
/// clip hash == joaat(model name)), so a placed prop finds its own animation by name. The dictionaries and clip names
/// come from the clip dictionary table of the archive index (<see cref="ClipDictionaryIndex"/>); with only an imported
/// table of contents, names are read once from the archive (its type 67 resources) and kept in a small text cache.
/// </summary>
public sealed class MapClipCatalog
{
    const int CacheVersion = 1;
    public const uint ClipDictionaryResourceType = 67;

    readonly Dictionary<uint, List<MapClipHit>> _byClipHash = new();
    public IReadOnlyList<MapClipDictionary> Dictionaries { get; }

    public MapClipCatalog(IEnumerable<MapClipDictionary> dictionaries)
    {
        Dictionaries = dictionaries.OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase).ThenBy(d => d.Offset).ToList();
        foreach (var d in Dictionaries)
            for (int i = 0; i < d.Clips.Count; i++)
            {
                uint h = NameHash.Joaat((d.Clips[i] ?? "").ToLowerInvariant());
                if (!_byClipHash.TryGetValue(h, out var list)) _byClipHash[h] = list = new List<MapClipHit>();
                list.Add(new MapClipHit(d, i, d.Clips[i]));
            }
    }

    /// <summary>Clips named after <paramref name="modelName"/> (case-insensitive; the <c>_lod</c>/<c>_slod</c> suffixes are ignored).</summary>
    public IReadOnlyList<MapClipHit> FindModelClips(string modelName)
    {
        if (string.IsNullOrWhiteSpace(modelName)) return Array.Empty<MapClipHit>();
        string n = ModelKey(modelName);
        return _byClipHash.TryGetValue(NameHash.Joaat(n), out var hits) ? hits : Array.Empty<MapClipHit>();
    }

    /// <summary>Lower-case model name without extension or LOD suffix.</summary>
    public static string ModelKey(string modelName)
    {
        string n = Path.GetFileNameWithoutExtension(modelName.Trim()).ToLowerInvariant();
        foreach (var suffix in new[] { "_slod", "_lod" })
            if (n.EndsWith(suffix, StringComparison.Ordinal)) return n[..^suffix.Length];
        return n;
    }

    /// <summary>The dictionaries of an archive from its clip dictionary table.</summary>
    public static List<MapClipDictionary> FromIndex(string archiveName, IEnumerable<IndexedClipDictionary> dicts) =>
        dicts.Select(d => new MapClipDictionary(archiveName, d.Name, d.Offset, d.Span, d.Clips)).ToList();

    /// <summary>Type-67 resources of <paramref name="toc"/>: (resource offset, stored size). Resource offset = table base + entry offset + 0x10.</summary>
    public static List<(long Offset, long Size)> ClipResources(TocArchive toc) =>
        toc?.Tables?.SelectMany(t => t.Entries.Where(e => e.ResourceType == ClipDictionaryResourceType && !e.IsProtected)
            .Select(e => ((long)(t.Base + e.Offset) + 0x10, (long)e.StoredSize))).Distinct().ToList() ?? new();

    /// <summary>Reads the names of every clip dictionary of an archive (in parallel; unreadable ones are skipped).</summary>
    public static List<MapClipDictionary> Scan(string archivePath, IEnumerable<(long Offset, long Size)> resources)
    {
        string archive = Path.GetFileName(archivePath);
        var found = new ConcurrentBag<MapClipDictionary>();
        Parallel.ForEach(resources, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) }, r =>
        {
            try
            {
                var d = ClipDictionaryLoader.Load(archivePath, r.Offset, r.Size);
                if (string.IsNullOrEmpty(d?.Name)) return;
                found.Add(new MapClipDictionary(archive, d.Name, r.Offset, r.Size, d.Clips.Select(c => c.ShortName ?? $"0x{c.Hash:x8}").ToList()));
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or IndexOutOfRangeException) { }
        });
        return found.OrderBy(x => x.Offset).ToList();
    }

    /// <summary>
    /// Dictionaries of one archive, from the cache when it matches (same TOC entries, same archive size and time),
    /// otherwise scanned and saved. <paramref name="cacheDir"/> null disables the cache.
    /// </summary>
    public static List<MapClipDictionary> LoadArchive(string archivePath, TocArchive toc, string cacheDir)
    {
        var resources = ClipResources(toc);
        if (resources.Count == 0 || !File.Exists(archivePath)) return new();
        string cachePath = cacheDir == null ? null : CachePath(cacheDir, archivePath, resources);
        if (cachePath != null && File.Exists(cachePath))
        {
            try { return Read(File.ReadAllLines(cachePath, Encoding.UTF8), Path.GetFileName(archivePath)); }
            catch (Exception ex) when (ex is IOException or FormatException or InvalidDataException) { }
        }
        var list = Scan(archivePath, resources);
        if (cachePath != null)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(cachePath)!);
                string tmp = cachePath + ".tmp";
                File.WriteAllLines(tmp, Write(list), Encoding.UTF8);
                File.Move(tmp, cachePath, true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        return list;
    }

    /// <summary>Default cache folder: beside the TOC cache (…\Vanta\cache\clips), or null when caching is off.</summary>
    public static string DefaultCacheDirectory() =>
        TocCache.Directory == null ? null : Path.Combine(Path.GetDirectoryName(TocCache.Directory) ?? TocCache.Directory, "clips");

    static string CachePath(string dir, string archivePath, List<(long Offset, long Size)> resources)
    {
        var info = new FileInfo(archivePath);
        var sb = new StringBuilder($"{CacheVersion}|{info.Length}|{info.LastWriteTimeUtc.Ticks}");
        foreach (var r in resources.OrderBy(r => r.Offset)) sb.Append('|').Append(r.Offset.ToString("x")).Append(':').Append(r.Size);
        string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString())), 0, 8).ToLowerInvariant();
        return Path.Combine(dir, Path.GetFileNameWithoutExtension(archivePath) + "_" + hash + ".txt");
    }

    /// <summary>Cache text: one dictionary per line, <c>offset_hex size name clip,clip,...</c>.</summary>
    public static IEnumerable<string> Write(IEnumerable<MapClipDictionary> list)
    {
        yield return $"vanta-map-clips {CacheVersion}";
        foreach (var d in list)
            yield return $"{d.Offset:x} {d.StoredSize} {d.Name} {string.Join(",", d.Clips)}";
    }

    public static List<MapClipDictionary> Read(IReadOnlyList<string> lines, string archive)
    {
        if (lines.Count == 0 || lines[0] != $"vanta-map-clips {CacheVersion}") throw new InvalidDataException("old clip cache");
        var list = new List<MapClipDictionary>();
        foreach (var line in lines.Skip(1))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            var p = line.Split(' ', 4);
            if (p.Length < 3) throw new FormatException("bad clip cache line");
            var clips = p.Length == 4 && p[3].Length > 0 ? p[3].Split(',') : Array.Empty<string>();
            list.Add(new MapClipDictionary(archive, p[2], long.Parse(p[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture),
                long.Parse(p[1], CultureInfo.InvariantCulture), clips));
        }
        return list;
    }
}
