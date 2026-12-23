#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6.Integration.Particles;

/// <summary>A particle dictionary found in an archive: where it is, its name and its effects.</summary>
public sealed record ParticleCatalogEntry(string Archive, long Offset, string Name, IReadOnlyList<string> Effects)
{
    public string Id => $"{Archive}@{Offset:x}";
}

/// <summary>
/// Finds the particle dictionaries of the game. They are unnamed resources (no type tag): the candidates are the
/// untyped resources of an archive's entry list, and a candidate is one when its first compressed stream holds the
/// "keyframeTexture" name or a valid dictionary root. Hits are decoded once and kept in a small cache per archive
/// (%LOCALAPPDATA%\Vanta\GTA6\particles), keyed by the archive's size and time, so later listings are instant.
/// </summary>
public static class ParticleCatalog
{
    static readonly byte[] KeyframeTexture = Encoding.ASCII.GetBytes("keyframeTexture");

    public static string CacheFolder { get; set; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vanta", "GTA6", "particles");

    /// <summary>Archives scanned by default: data.rpf holds the base game's 147 dictionaries.</summary>
    public static bool IsDefaultArchive(Rpf9File a) => string.Equals(Path.GetFileName(a.Path), "data.rpf", StringComparison.OrdinalIgnoreCase);

    /// <summary>Content packs (pack/...): scanned on request, they have tens of thousands of untyped resources.</summary>
    public static bool IsPackArchive(Rpf9File a) => a.Path.Replace('\\', '/').Contains("pack/", StringComparison.OrdinalIgnoreCase);

    sealed class CacheFile
    {
        public int Version { get; set; } = 2;
        public long Size { get; set; }
        public long Time { get; set; }
        public List<CacheItem> Items { get; set; } = new();
    }

    sealed class CacheItem
    {
        public long Offset { get; set; }
        public string Name { get; set; } = "";
        public List<string> Effects { get; set; } = new();
    }

    static string CachePath(Rpf9File a) =>
        Path.Combine(CacheFolder, string.Concat(a.Path.Select(c => char.IsLetterOrDigit(c) || c == '.' ? c : '_')) + ".json");

    /// <summary>Dictionaries of one archive, from the cache or by scanning its untyped resources.</summary>
    public static List<ParticleCatalogEntry> Scan(Rpf9File archive, Action<string>? progress = null, CancellationToken cancel = default)
    {
        string file = archive.GetPhysicalFilePath();
        var info = new FileInfo(file);
        long size = info.Exists ? info.Length : 0, time = info.Exists ? info.LastWriteTimeUtc.Ticks : 0;
        string cache = CachePath(archive);
        try
        {
            if (File.Exists(cache) && JsonSerializer.Deserialize<CacheFile>(File.ReadAllText(cache)) is { Version: 2 } c && c.Size == size && c.Time == time)
                return c.Items.Select(i => new ParticleCatalogEntry(archive.Path, i.Offset, i.Name, i.Effects)).ToList();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { }

        // Untyped resources of an index are few: they are loaded whole. Tree entries are checked on the start of the first stream.
        var indexed = IndexCandidates(archive).ToHashSet();
        var candidates = (archive.AllEntries ?? new()).OfType<Rpf9FileEntry>()
            .Where(e => e.IsResource && e.TextureInfo == null && e.Name.EndsWith(".rsc.bin", StringComparison.OrdinalIgnoreCase))
            .Select(e => (long)e.Offset).Concat(indexed).Distinct().OrderBy(o => o).ToList();
        var found = new List<ParticleCatalogEntry>();
        using (var fs = File.Open(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            for (int i = 0; i < candidates.Count; i++)
            {
                cancel.ThrowIfCancellationRequested();
                if (i % 200 == 0) progress?.Invoke($"{Path.GetFileName(archive.Path)}: {i:N0} / {candidates.Count:N0} resources, {found.Count} particle dictionaries");
                long off = candidates[i];
                if (!indexed.Contains(off))
                {
                    var head = FirstStream(fs, archive.StartPos + off);
                    if (head == null || !(head.AsSpan().IndexOf(KeyframeTexture) >= 0 || ParticleDictionary.LooksLike(head))) continue;
                }
                try
                {
                    var (sys, _) = archive.LoadResourceSegments(off);
                    if (!ParticleDictionary.LooksLike(sys)) continue;
                    var d = ParticleDictionary.Load(sys);
                    if (d.Effects.Count == 0 && d.Emitters.Count == 0 && d.Particles.Count == 0) continue;
                    found.Add(new ParticleCatalogEntry(archive.Path, off, d.Name.Length > 0 ? d.Name : $"ptfx_0x{off:X}", d.Effects.Select(e => e.Name).ToList()));
                }
                catch (Exception ex) when (ex is InvalidDataException or IOException or ArgumentException) { }
            }
        }
        try
        {
            Directory.CreateDirectory(CacheFolder);
            File.WriteAllText(cache, JsonSerializer.Serialize(new CacheFile
            {
                Size = size, Time = time,
                Items = found.Select(f => new CacheItem { Offset = f.Offset, Name = f.Name, Effects = f.Effects.ToList() }).ToList(),
            }));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return found;
    }

    /// <summary>Folders searched for an archive index (&lt;stem&gt;.json, entries {off, kind, rtype}): these first, then the ones of <see cref="Index.IndexStore"/>.</summary>
    public static List<string> IndexFolders { get; } = new()
    {
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vanta", "GTA6", "index"),
    };

    /// <summary>
    /// Untyped resources (kind "rageobj", no rtype) listed by an index of the archive. The Explorer tree only shows every
    /// entry when an index tree is active; without one it carves the first 64 MB, which misses the dictionaries.
    /// </summary>
    static IEnumerable<long> IndexCandidates(Rpf9File archive)
    {
        var folders = IndexFolders.ToList();
        foreach (var dir in Index.IndexStore.SearchDirs(GTA6Game.DumpsFolder))
            if (!folders.Contains(dir, StringComparer.OrdinalIgnoreCase)) folders.Add(dir);
        string rel = archive.Path.Replace('\\', '/').ToLowerInvariant();
        string stem = Path.ChangeExtension(rel, null)!.Replace("/", "__");
        string name = Path.GetFileNameWithoutExtension(rel);
        foreach (var folder in folders.Where(Directory.Exists))
            foreach (var file in new[] { stem, name }.Distinct().Select(s => Path.Combine(folder, s + ".json")).Where(File.Exists))
            {
                var list = new List<long>();
                try
                {
                    var bytes = Toc.JsonTocProvider.ReadUtf8(file);
                    var reader = new Utf8JsonReader(bytes);
                    while (reader.Read())
                    {
                        if (reader.TokenType != JsonTokenType.PropertyName || reader.CurrentDepth != 1 || !reader.ValueTextEquals("entries")) continue;
                        reader.Read();
                        while (reader.Read() && reader.TokenType == JsonTokenType.StartObject)
                        {
                            using var doc = JsonDocument.ParseValue(ref reader);
                            var o = doc.RootElement;
                            if (o.TryGetProperty("kind", out var k) && k.ValueEquals("rageobj")
                                && !(o.TryGetProperty("rtype", out var t) && t.ValueKind == JsonValueKind.String)
                                && o.TryGetProperty("off", out var off) && off.TryGetInt64(out long v))
                                list.Add(v);
                        }
                    }
                }
                catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { continue; }
                if (list.Count > 0) return list;
            }
        return Array.Empty<long>();
    }

    /// <summary>Inflate the zlib stream at <paramref name="pos"/> (at most 256 KiB); null when there is none.</summary>
    static byte[]? FirstStream(FileStream fs, long pos)
    {
        try
        {
            if (pos < 0 || pos + 2 > fs.Length) return null;
            fs.Position = pos;
            if (fs.ReadByte() != 0x78) return null;
            fs.Position = pos;
            var raw = new byte[Math.Min(256 * 1024, fs.Length - pos)];
            int n = fs.Read(raw, 0, raw.Length);
            using var z = new ZLibStream(new MemoryStream(raw, 0, n), CompressionMode.Decompress);
            using var outMs = new MemoryStream();
            var tmp = new byte[16384];
            try
            {
                int r;
                while ((r = z.Read(tmp, 0, tmp.Length)) > 0 && outMs.Length < 256 * 1024) outMs.Write(tmp, 0, r);
            }
            catch (InvalidDataException) { } // the window ends inside a long stream: keep what inflated
            return outMs.Length > 0 ? outMs.ToArray() : null;
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException) { return null; }
    }

    /// <summary>Decode the dictionary at <paramref name="offset"/> of <paramref name="archive"/>.</summary>
    public static ParticleDictionary Load(Rpf9File archive, long offset)
    {
        var (sys, _) = archive.LoadResourceSegments(offset);
        return ParticleDictionary.Load(sys);
    }
}
