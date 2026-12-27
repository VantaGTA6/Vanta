using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Vanta.Games.GTA6.Integration.Index;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.Integration.Ped;
using Vanta.Games.GTA6.Integration.Text;

namespace Vanta.Games.GTA6.Integration.Anim;

/// <summary>A spoken line of a scene: when it is on screen (seconds of its piece, or of the scene in <see cref="CutsceneLines.Find"/>), its label, who speaks (joaat of the name) and its text.</summary>
public sealed record CutsceneLine(float Start, float End, string Label, uint Speaker, string English = null, string Portuguese = null);

/// <summary>
/// What is said in each story cutscene. The scene file plays its pieces one after the other; each piece has a few layers
/// (cameras, what the actors do, ...), a layer being a list of events with a start and an end in seconds of that piece.
/// The lines are among the events: label, speaker and time. The
/// text is in the text tables of the same archive, by the joaat of the label, one set of tables for each language.
/// </summary>
public static class CutsceneLines
{
    const uint State = 0xdd71c9b4, Layer = 0x64e8ac67, Line = 0x2e338a28;
    const int LayerEvents = 0x48, EventStart = 0x28, EventEnd = 0x2c, LineLabel = 0x48, LineSpeaker = 0x58;

    public static string FileName(string archiveId = CutsceneCatalog.StoryArchive) => IndexStore.Stem(archiveId) + ".scene_pieces.json";

    /// <summary>The scenes (joaat of the name) a scene file describes and their pieces, the lines without text; null when it has none.</summary>
    public static (uint[] Scenes, List<Piece> Pieces)? Read(Meta7a m)
    {
        if (m == null || !m.Structs.TryGetValue(State, out var state) || Pieces(m) is not { } pieces) return null;
        var name = state.Members.FirstOrDefault(x => x.Hash == NameHash.Joaat("name"));
        if (name == null) return null;
        var scenes = m.Objects(State).Select(o => m.Resource.U32(o + (int)name.Off)).Where(h => h != 0).Distinct().ToArray();
        return scenes.Length == 0 ? null : (scenes, pieces);
    }

    /// <summary>A stretch of a scene with its own cameras: its seconds and what is said in it (seconds of the piece).</summary>
    public sealed record Piece(float Length, List<CutsceneLine> Lines);

    /// <summary>
    /// The pieces of a scene in playing order. The scene file has a list of nodes (by the hash of their names), each with its
    /// layers; a scene plays its nodes one after the other. Null when the file has no such list.
    /// </summary>
    public static List<Piece> Pieces(Meta7a m)
    {
        const uint Node = 0xc8d51b9e, Track = 0xa90b7f7e;
        const int NodeLayers = 0x40, TrackNodes = 0x08;
        if (m == null || !m.Structs.ContainsKey(Node) || !m.Structs.ContainsKey(Track) || !m.Structs.ContainsKey(Layer)) return null;
        var r = m.Resource;
        var layers = m.Objects(Layer).ToHashSet();
        var nodes = m.Objects(Node).ToHashSet();
        var known = m.Structs.ContainsKey(Line) ? m.Objects(Line).ToHashSet() : new();
        // the maps from name to object: the hash in 8 bytes, then the pointer
        var named = new Dictionary<uint, int>();
        for (int at = 0; at + 16 <= r.Sys.Length; at += 8)
            if (r.U32(at) is var hash && hash != 0 && r.U32(at + 4) == 0 && m.Ptr(r.U64(at + 8)) is { } to && (to.Item1 == Layer && layers.Contains(to.Item2) || to.Item1 == Node && nodes.Contains(to.Item2)))
                named.TryAdd(hash, to.Item2);

        List<int> List(int at, HashSet<int> of)
        {
            int count = (int)(r.U32(at + 8) & 0xffff);
            if (count is 0 or > 1000 || m.Ptr(r.U64(at)) is not { } list || list.Item2 + 4 * count > r.Sys.Length) return new();
            return Enumerable.Range(0, count).Select(i => named.TryGetValue(r.U32(list.Item2 + 4 * i), out int o) && of.Contains(o) ? o : -1).ToList();
        }

        var order = m.Objects(Track).Select(t => List(t + TrackNodes, nodes)).Where(l => l.Count > 0 && !l.Contains(-1)).OrderByDescending(l => l.Count).FirstOrDefault();
        if (order == null) return null;
        var pieces = new List<Piece>();
        foreach (int node in order)
        {
            float length = 0f;
            var said = new List<CutsceneLine>();
            foreach (int layer in List(node + NodeLayers, layers).Where(o => o >= 0))
            {
                uint count = r.U32(layer + LayerEvents);
                if (count is 0 or > 10000 || m.Ptr(r.U64(layer + LayerEvents + 8)) is not { } events) continue;
                for (int i = 0; i < count; i++)
                {
                    if (m.Ptr(r.U64(events.Item2 + 8 * i)) is not { } e || e.Item1 == 0) continue;
                    int o = e.Item2;
                    if (!m.Structs.TryGetValue(e.Item1, out var def) || def.Size < EventEnd + 4) continue;
                    float from = r.F32(o + EventStart), to = r.F32(o + EventEnd);
                    if (!(from >= 0f && to >= from && to < 3600f)) continue;
                    length = Math.Max(length, to);
                    if (known.Contains(o) && m.Ptr(r.U64(o + LineLabel)) is { } text && Label(r, text.Item2) is { } label)
                        said.Add(new CutsceneLine(from, to, label, r.U32(o + LineSpeaker)));
                }
            }
            pieces.Add(new Piece(length, said.OrderBy(l => l.Start).ToList()));
        }
        return pieces;
    }

    static string Label(PedResource r, int at)
    {
        int end = at;
        while (end < r.Sys.Length && end - at < 64 && r.Sys[end] is >= 0x20 and < 0x7f) end++;
        return end == at || end >= r.Sys.Length || r.Sys[end] != 0 ? null : System.Text.Encoding.ASCII.GetString(r.Sys, at, end - at);
    }

    /// <summary>Reads the pieces of every scene of the story pack and their lines with their text (some seconds). A file for one scene wins over one that lists several.</summary>
    public static Dictionary<uint, List<Piece>> Scan(string archivePath, ArchiveIndex index, Action<long, long> progress = null, CancellationToken cancel = default)
    {
        using var entries = new PackEntries(archivePath);
        var todo = index.Entries.Where(e => e.Kind == EntryKind.Resource && e.Sub == "7a" && e.Streams.Count > 0).ToList();
        var found = new ConcurrentBag<(long Offset, uint[] Scenes, List<Piece> Pieces)>();
        long done = 0;
        Parallel.ForEach(todo, new ParallelOptions { CancellationToken = cancel, MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount * 2 / 3, 1, 8) }, e =>
        {
            try
            {
                if (Read(Meta7a.Parse(entries.LoadMeta(e))) is { } hit) found.Add((e.Off, hit.Scenes, hit.Pieces));
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or IndexOutOfRangeException) { }
            long n = Interlocked.Increment(ref done);
            if (n % 2000 == 0) progress?.Invoke(n, todo.Count);
        });
        var labels = found.SelectMany(f => f.Pieces).SelectMany(p => p.Lines).Select(l => NameHash.Joaat(l.Label)).ToHashSet();
        cancel.ThrowIfCancellationRequested();
        var (english, portuguese) = Texts(new TextCatalog(archivePath, index).ReadAll(out _).Select(t => (IReadOnlyDictionary<uint, string>)t.Strings), labels);
        var all = new Dictionary<uint, List<Piece>>();
        foreach (var (_, scenes, pieces) in found.OrderBy(f => f.Scenes.Length).ThenBy(f => f.Offset))
        {
            var full = pieces.Select(p => p with
            {
                Lines = p.Lines.Select(l => l with
                {
                    English = english.GetValueOrDefault(NameHash.Joaat(l.Label)),
                    Portuguese = portuguese.GetValueOrDefault(NameHash.Joaat(l.Label)),
                }).ToList(),
            }).ToList();
            foreach (uint scene in scenes) all.TryAdd(scene, full);
        }
        return all;
    }

    static readonly string[] EnglishWords = { "the", "you", "and", "what", "this" }, PortugueseWords = { "você", "não", "uma", "isso", "pra" };

    /// <summary>
    /// The texts of <paramref name="labels"/> in English and Portuguese. The archive has the same tables once for each language,
    /// always in the same order, and does not say which is which: the words tell.
    /// </summary>
    internal static (Dictionary<uint, string> English, Dictionary<uint, string> Portuguese) Texts(IEnumerable<IReadOnlyDictionary<uint, string>> tables, IReadOnlySet<uint> labels)
    {
        var languages = new List<Dictionary<uint, string>>();
        foreach (var table in tables)
        {
            var wanted = table.Where(t => labels.Contains(t.Key) && t.Value.Length > 0).ToList();
            if (wanted.Count == 0) continue;
            int language = languages.FindIndex(l => !l.ContainsKey(wanted[0].Key));
            if (language < 0) { languages.Add(new()); language = languages.Count - 1; }
            foreach (var (label, text) in wanted) languages[language].TryAdd(label, Clean(text));
        }
        Dictionary<uint, string> Best(string[] words) => languages.Select(l => (Language: l, Hits: l.Values.Sum(t => Words(t).Count(w => words.Contains(w)))))
            .Where(l => l.Hits > 0).OrderByDescending(l => l.Hits).Select(l => l.Language).FirstOrDefault() ?? new();
        return (Best(EnglishWords), Best(PortugueseWords));
    }

    static IEnumerable<string> Words(string text) => Regex.Matches(text.ToLowerInvariant(), @"\p{L}+").Select(m => m.Value);

    static string Clean(string text) => TextTable.Plain(text.Replace("~n~", "\n")).Trim();

    public static void Save(string path, IReadOnlyDictionary<uint, List<Piece>> scenes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string tmp = path + ".tmp";
        using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16))
            JsonSerializer.Serialize(fs, scenes.OrderBy(s => s.Key).ToDictionary(s => s.Key.ToString("x8"), s => s.Value));
        File.Move(tmp, path, true);
    }

    public static Dictionary<uint, List<Piece>> Load(string path)
    {
        using var fs = File.OpenRead(path);
        var read = JsonSerializer.Deserialize<Dictionary<string, List<Piece>>>(fs) ?? throw new InvalidDataException($"{path}: no scenes");
        return read.ToDictionary(s => Convert.ToUInt32(s.Key, 16), s => s.Value);
    }

    /// <summary>The lines of a scene that have a text, by the name of its dictionary, in seconds of the scene; empty when nothing is said.</summary>
    public static IReadOnlyList<CutsceneLine> Find(IReadOnlyDictionary<uint, List<Piece>> scenes, string dictionary)
    {
        if (CutsceneCatalog.ParseDictName(dictionary)?.Scene is not { } scene || !scenes.TryGetValue(NameHash.Joaat(scene), out var pieces)) return Array.Empty<CutsceneLine>();
        var lines = new List<CutsceneLine>();
        float at = 0f;
        foreach (var piece in pieces)
        {
            float start = at;
            lines.AddRange(piece.Lines.Where(l => l.English != null || l.Portuguese != null).Select(l => l with { Start = start + l.Start, End = start + l.End }));
            at += piece.Length;
        }
        return lines;
    }
}
