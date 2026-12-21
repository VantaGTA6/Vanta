using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Vanta.Games.GTA6.Integration.Index;

namespace Vanta.Games.GTA6.Integration.Anim;

/// <summary>One clip dictionary of an archive: resource offset, bytes it spans, its own name and its clip names.</summary>
public sealed record IndexedClipDictionary(long Offset, long Span, string Name, IReadOnlyList<string> Clips);

/// <summary>
/// Clip dictionaries of an archive, found from its archive index. They are untagged resources (no "PRD0", no
/// "&lt;name&gt;.#xx" string), so the archive index leaves them unnamed: this table reads the system page of every such
/// resource once, keeps the ones whose header is a clip dictionary (name at +0x38, clip map at +0x48) and stores the
/// dictionary name and clip names. Written as <c>&lt;stem&gt;.clipdicts.json</c> in the index folder by
/// <see cref="ClipDictionaryStep"/>.
/// </summary>
public static class ClipDictionaryIndex
{
    public const int FormatVersion = 1;

    public static string FileName(string archiveId) => IndexStore.Stem(archiveId) + ".clipdicts.json";

    /// <summary>Scans the untagged resources of <paramref name="index"/> for clip dictionaries (in parallel).</summary>
    public static List<IndexedClipDictionary> Scan(string archivePath, ArchiveIndex index, Action<long, long> progress = null, CancellationToken cancel = default)
    {
        var todo = index.Entries.Where(e => e.Kind == EntryKind.RageObj && e.Streams.Count > 0).ToList();
        var found = new ConcurrentBag<IndexedClipDictionary>();
        long done = 0;
        Parallel.ForEach(Partition(todo, 256), new ParallelOptions { CancellationToken = cancel, MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount) }, chunk =>
        {
            using var f = new FileStream(archivePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1 << 16, FileOptions.RandomAccess);
            foreach (var e in chunk)
            {
                try
                {
                    var sys = ResourceNames.ReadSys(f, e, out _);
                    string name = sys == null ? null : ClipDictionaryParser.DictionaryName(sys);
                    if (!string.IsNullOrEmpty(name))
                        found.Add(new IndexedClipDictionary(e.Off, ArchiveIndexes.Span(e), name, ClipDictionaryParser.ClipNames(sys)));
                }
                catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or IndexOutOfRangeException) { }
                long d = Interlocked.Increment(ref done);
                if (d % 2000 == 0) progress?.Invoke(d, todo.Count);
            }
        });
        progress?.Invoke(todo.Count, todo.Count);
        return found.OrderBy(x => x.Offset).ToList();
    }

    static IEnumerable<List<IndexEntry>> Partition(List<IndexEntry> all, int size)
    {
        for (int i = 0; i < all.Count; i += size) yield return all.GetRange(i, Math.Min(size, all.Count - i));
    }

    public static void Save(string path, string archiveId, IReadOnlyList<IndexedClipDictionary> dicts)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string tmp = path + ".tmp";
        using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
        using (var w = new Utf8JsonWriter(fs))
        {
            w.WriteStartObject();
            w.WriteNumber("vanta_clipdicts", FormatVersion);
            w.WriteString("archive", archiveId);
            w.WriteStartArray("dicts");
            foreach (var d in dicts)
            {
                w.WriteStartObject();
                w.WriteNumber("off", d.Offset);
                w.WriteNumber("span", d.Span);
                w.WriteString("name", d.Name);
                w.WriteStartArray("clips");
                foreach (var c in d.Clips) w.WriteStringValue(c);
                w.WriteEndArray();
                w.WriteEndObject();
                if (w.BytesPending > 1 << 20) w.Flush();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        File.Move(tmp, path, overwrite: true);
    }

    public static List<IndexedClipDictionary> Load(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllBytes(path));
        var list = new List<IndexedClipDictionary>();
        if (!doc.RootElement.TryGetProperty("dicts", out var dicts) || dicts.ValueKind != JsonValueKind.Array) return list;
        foreach (var d in dicts.EnumerateArray())
        {
            var clips = d.TryGetProperty("clips", out var c) && c.ValueKind == JsonValueKind.Array
                ? c.EnumerateArray().Select(x => x.GetString() ?? "").ToList() : new List<string>();
            list.Add(new IndexedClipDictionary(d.GetProperty("off").GetInt64(), d.GetProperty("span").GetInt64(), d.GetProperty("name").GetString() ?? "", clips));
        }
        return list;
    }

    static readonly ConcurrentDictionary<string, (DateTime Stamp, List<IndexedClipDictionary> List)> Loaded = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The clip dictionaries of an archive from its table in the index folders, or null when there is none.</summary>
    public static List<IndexedClipDictionary> Find(string archiveId, string dumpsDir = null)
    {
        string path = IndexStore.Find(FileName(archiveId), dumpsDir);
        if (path == null) return null;
        try
        {
            var stamp = File.GetLastWriteTimeUtc(path);
            if (Loaded.TryGetValue(path, out var hit) && hit.Stamp == stamp) return hit.List;
            var list = Load(path);
            Loaded[path] = (stamp, list);
            return list;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return null;
        }
    }
}

/// <summary>Index step: the clip dictionary table of one archive (anim.rpf, and the map clips of levels.rpf).</summary>
public sealed class ClipDictionaryStep : IIndexStep
{
    readonly string _archive;

    public ClipDictionaryStep(string archiveId) => _archive = archiveId;

    public string Name => $"clip dictionaries of {_archive}";
    public string Output => ClipDictionaryIndex.FileName(_archive);
    public IReadOnlyList<string> Archives => new[] { _archive };

    public void Build(IndexContext ctx)
    {
        var ix = ctx.Index(_archive);
        if (ix == null) return;
        var list = ClipDictionaryIndex.Scan(ctx.ArchivePath(_archive), ix, (d, t) => ctx.Report(Name, d, t), ctx.Cancel);
        ClipDictionaryIndex.Save(ctx.OutputPath(Output), _archive, list);
    }
}
