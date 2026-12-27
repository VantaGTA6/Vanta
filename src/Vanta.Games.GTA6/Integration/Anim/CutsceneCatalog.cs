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

/// <summary>One base scene dictionary of the catalog (<c>cin@&lt;scene&gt;</c>) with its section dictionaries.</summary>
public sealed class CutsceneCatalogDict
{
    public string Name = "";
    /// <summary>"&lt;archive&gt;@&lt;offset hex&gt;" of the base dictionary.</summary>
    public string Id = "";
    /// <summary>Clip short names as stored (<c>lucia</c>, <c>lucia_face</c>, <c>prop_x^2</c>).</summary>
    public List<string> Clips = new();
    public List<string> SectionIds = new();
    /// <summary>Section dictionaries named after a longer scene name with no base dictionary of its own, listed last.</summary>
    public int AdoptedSections;
    /// <summary>Clips with at least one window streamed in section dictionaries.</summary>
    public List<string> Streamed = new();
    /// <summary>Clips with windows whose animation is in none of the section dictionaries.</summary>
    public List<string> Unjoined = new();
    public int WindowsStreamed, WindowsMissing;
}

/// <summary>
/// The story cutscene catalog, built from the archive index of the story pack. A cutscene is a base clip dictionary
/// named <c>cin@&lt;scene&gt;</c> (<c>cine@&lt;scene&gt;</c> for crowd layers) holding one clip per animated object,
/// plus section dictionaries <c>cin@&lt;scene&gt;-&lt;N&gt;</c> holding the streamed animations the clips' windows name
/// by key. The catalog lists every base dictionary with its clips and section dictionaries; it is the file
/// <see cref="Cutscenes.LoadCatalog"/> reads (dicts: name, id, clips, section_ids).
/// Not included: the scene description files (meta resources with the scene state machine, cast and props) and the
/// mission / story arc names, which live in files this index cannot read; <c>files</c> is written empty.
/// </summary>
public static class CutsceneCatalog
{
    public const string StoryArchive = "pack/story000/story000.rpf";
    public const int Version = 4;

    public static string FileName(string archiveId = StoryArchive) => IndexStore.Stem(archiveId) + ".cutscenes.json";

    /// <summary>
    /// A scene dictionary name split up: <c>cin@air_beach_ext_p1_t05_x1-3</c> -&gt; (<c>air_beach_ext_p1_t05_x1</c>, 3).
    /// Only the first <c>cin@</c> / <c>cine@</c> prefix is removed. Null when the name is not a scene dictionary.
    /// </summary>
    public static (string Scene, int? Section)? ParseDictName(string n)
    {
        if (n == null) return null;
        string rest = n.StartsWith("cin@", StringComparison.Ordinal) ? n[4..] : n.StartsWith("cine@", StringComparison.Ordinal) ? n[5..] : null;
        if (string.IsNullOrEmpty(rest)) return null;
        int dash = rest.LastIndexOf('-');
        if (dash > 0 && dash < rest.Length - 1 && rest[(dash + 1)..].All(char.IsAsciiDigit))
            return (rest[..dash], int.TryParse(rest[(dash + 1)..], out int s) ? s : null);
        return (rest, null);
    }

    sealed record Base(string Name, string Id, List<string> Clips, List<(string Clip, List<uint> Keys)> Pending);

    /// <summary>Reads every untagged resource of the archive once and builds the catalog (the story pack: a minute or two).</summary>
    public static List<CutsceneCatalogDict> Scan(string archivePath, ArchiveIndex index, Action<long, long> progress = null, CancellationToken cancel = default)
    {
        string archive = index.Archive.Length > 0 ? index.Archive : StoryArchive;
        // every untagged resource, named ones too: a recovered name can be wrong for a dictionary
        var todo = index.Entries.Where(e => e.Kind == EntryKind.RageObj && e.Streams.Count > 0).ToList();
        var bases = new ConcurrentBag<Base>();
        var sectionHits = new ConcurrentBag<(string Scene, string Id, List<uint> Keys)>();
        long done = 0;
        var chunks = Enumerable.Range(0, (todo.Count + 127) / 128).Select(i => todo.GetRange(i * 128, Math.Min(128, todo.Count - i * 128)));
        Parallel.ForEach(chunks, new ParallelOptions { CancellationToken = cancel, MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount) }, chunk =>
        {
            using var f = new FileStream(archivePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1 << 16, FileOptions.RandomAccess);
            foreach (var e in chunk)
            {
                try
                {
                    var sys = ResourceNames.ReadSys(f, e, out _);
                    string name = sys == null ? null : ClipDictionaryParser.DictionaryName(sys);
                    if (ParseDictName(name) is { } p)
                    {
                        string id = $"{archive}@{e.Off:x}";
                        if (p.Section != null) sectionHits.Add((p.Scene, id, ClipDictionaryParser.MapKeys(sys)));
                        else
                        {
                            var d = ClipDictionaryParser.Parse(ArchiveIndexes.Read(f, e));
                            bases.Add(new Base(name, id, d.Clips.Select(c => c.ShortName).ToList(),
                                d.Clips.Where(c => c.Pending.Count > 0).Select(c => (c.ShortName, c.Pending.Select(w => w.Animation).ToList())).ToList()));
                        }
                    }
                }
                catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or IndexOutOfRangeException) { }
                long n = Interlocked.Increment(ref done);
                if (n % 2000 == 0) progress?.Invoke(n, todo.Count);
            }
        });
        progress?.Invoke(todo.Count, todo.Count);

        var sections = new Dictionary<string, List<(string Id, List<uint> Keys)>>(StringComparer.Ordinal);
        foreach (var (scene, id, keys) in sectionHits)
        {
            if (!sections.TryGetValue(scene, out var l)) sections[scene] = l = new();
            l.Add((id, keys));
        }
        var baseScenes = bases.Select(b => ParseDictName(b.Name)!.Value.Scene).ToHashSet(StringComparer.Ordinal);
        var adopted = AdoptSections(baseScenes, sections);

        var dicts = new List<CutsceneCatalogDict>();
        foreach (var b in bases)
        {
            string scene = ParseDictName(b.Name)!.Value.Scene;
            var secs = sections.TryGetValue(scene, out var own) ? own.OrderBy(x => x.Id, StringComparer.Ordinal).ToList() : new();
            var extra = adopted.TryGetValue(scene, out var ad) ? ad : new();
            secs.AddRange(extra);
            var d = new CutsceneCatalogDict { Name = b.Name, Id = b.Id, Clips = b.Clips, AdoptedSections = extra.Count, SectionIds = secs.Select(x => x.Id).ToList() };
            var have = secs.SelectMany(x => x.Keys).ToHashSet();
            foreach (var (clip, keys) in b.Pending)
            {
                int missing = keys.Count(k => !have.Contains(k));
                d.WindowsStreamed += keys.Count;
                d.WindowsMissing += missing;
                if (missing > 0) d.Unjoined.Add(clip);
                d.Streamed.Add(clip);
            }
            d.Streamed.Sort(StringComparer.Ordinal);
            d.Unjoined.Sort(StringComparer.Ordinal);
            dicts.Add(d);
        }
        return dicts.OrderBy(d => d.Name, StringComparer.Ordinal).ThenBy(d => d.Id, StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// Section groups with no base dictionary of their own go to the scene whose name is the longest prefix of theirs
    /// (<c>cin@mtl_mont_int_p0l_t01fixme-N</c> to <c>cin@mtl_mont_int_p0l_t01</c>); they are removed from
    /// <paramref name="sections"/> and returned by that scene, after its own sections.
    /// </summary>
    static Dictionary<string, List<(string Id, List<uint> Keys)>> AdoptSections(HashSet<string> bases, Dictionary<string, List<(string Id, List<uint> Keys)>> sections)
    {
        var adopted = new Dictionary<string, List<(string, List<uint>)>>(StringComparer.Ordinal);
        foreach (var orphan in sections.Keys.Where(k => !bases.Contains(k)).OrderBy(k => k, StringComparer.Ordinal).ToList())
        {
            var b = bases.Where(x => orphan.StartsWith(x, StringComparison.Ordinal)).OrderByDescending(x => x.Length).ThenBy(x => x, StringComparer.Ordinal).FirstOrDefault();
            if (b == null) continue;
            var v = sections[orphan].OrderBy(x => x.Id, StringComparer.Ordinal).ToList();
            sections.Remove(orphan);
            if (!adopted.TryGetValue(b, out var l)) adopted[b] = l = new();
            l.AddRange(v);
        }
        return adopted;
    }

    public static void Save(string path, string archiveId, IReadOnlyList<CutsceneCatalogDict> dicts)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string tmp = path + ".tmp";
        using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16))
        using (var w = new Utf8JsonWriter(fs))
        {
            void Strings(string prop, IEnumerable<string> values)
            {
                w.WriteStartArray(prop);
                foreach (var v in values) w.WriteStringValue(v);
                w.WriteEndArray();
            }
            w.WriteStartObject();
            w.WriteNumber("version", Version);
            w.WriteString("archive", archiveId);
            w.WriteStartArray("dicts");
            foreach (var d in dicts)
            {
                w.WriteStartObject();
                w.WriteString("name", d.Name);
                w.WriteString("id", d.Id);
                Strings("clips", d.Clips);
                w.WriteNumber("sections", d.SectionIds.Count);
                Strings("section_ids", d.SectionIds);
                w.WriteNumber("adopted_sections", d.AdoptedSections);
                Strings("streamed", d.Streamed);
                Strings("unjoined", d.Unjoined);
                w.WriteNumber("windows_streamed", d.WindowsStreamed);
                w.WriteNumber("windows_missing", d.WindowsMissing);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteStartArray("files");
            w.WriteEndArray();
            w.WriteEndObject();
        }
        File.Move(tmp, path, overwrite: true);
    }
}

/// <summary>Index step: the story cutscene catalog (<c>pack__story000__story000.cutscenes.json</c>).</summary>
public sealed class CutsceneCatalogStep : IIndexStep
{
    public string Name => "cutscene catalog";
    public string Output => CutsceneCatalog.FileName();
    public IReadOnlyList<string> Archives => new[] { CutsceneCatalog.StoryArchive };

    public void Build(IndexContext ctx)
    {
        var ix = ctx.Index(CutsceneCatalog.StoryArchive);
        if (ix == null) return;
        var dicts = CutsceneCatalog.Scan(ctx.ArchivePath(CutsceneCatalog.StoryArchive), ix, (d, t) => ctx.Report(Name, d, t), ctx.Cancel);
        CutscenePlaces.Save(ctx.OutputPath(CutscenePlaces.FileName()), CutscenePlaces.Scan(ctx.ArchivePath(CutsceneCatalog.StoryArchive), ix, (d, t) => ctx.Report(Name, d, t), ctx.Cancel));
        CutsceneLines.Save(ctx.OutputPath(CutsceneLines.FileName()), CutsceneLines.Scan(ctx.ArchivePath(CutsceneCatalog.StoryArchive), ix, (d, t) => ctx.Report(Name, d, t), ctx.Cancel));
        CutsceneCatalog.Save(ctx.OutputPath(Output), CutsceneCatalog.StoryArchive, dicts);
    }
}
