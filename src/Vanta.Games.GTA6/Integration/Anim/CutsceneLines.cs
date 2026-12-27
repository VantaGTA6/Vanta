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

/// <summary>A spoken line of a scene: when it is on screen (seconds of the scene), its label, who speaks (joaat of the name) and its text.</summary>
public sealed record CutsceneLine(float Start, float End, string Label, uint Speaker, string English = null, string Portuguese = null);

/// <summary>
/// What is said in each story cutscene. The scene file plays its parts one after the other; each part has a few layers
/// (cameras, what the actors do, ...), a layer being a list of events with a start and an end in seconds of that part.
/// The lines are among the events: label, speaker and time. The
/// text is in the text tables of the same archive, by the joaat of the label, one set of tables for each language.
/// </summary>
public static class CutsceneLines
{
    const uint State = 0xdd71c9b4, Layer = 0x64e8ac67, Line = 0x2e338a28, Shot = 0x6e62c4cd, Placement = 0x0cb4f193;
    const int LayerEvents = 0x48, EventStart = 0x28, EventEnd = 0x2c, LineLabel = 0x48, LineSpeaker = 0x58;

    public static string FileName(string archiveId = CutsceneCatalog.StoryArchive) => IndexStore.Stem(archiveId) + ".scene_lines.json";

    /// <summary>The scenes (joaat of the name) a scene file describes and their lines without text; null when it has none.</summary>
    public static (uint[] Scenes, List<CutsceneLine> Lines)? Read(Meta7a m)
    {
        if (m == null || !m.Structs.TryGetValue(State, out var state) || !m.Structs.ContainsKey(Layer) || !m.Structs.ContainsKey(Line)) return null;
        var name = state.Members.FirstOrDefault(x => x.Hash == NameHash.Joaat("name"));
        if (name == null) return null;
        var r = m.Resource;
        var known = m.Objects(Line).ToHashSet();
        var shots = new List<float>(); // the length of each part, from the layer of its cameras
        var spoken = new List<(float Length, List<CutsceneLine> Lines)>();
        foreach (int layer in m.Objects(Layer))
        {
            uint count = r.U32(layer + LayerEvents);
            if (count is 0 or > 10000 || m.Ptr(r.U64(layer + LayerEvents + 8)) is not { } list) continue;
            float length = 0f;
            bool camera = false, content = false;
            var said = new List<CutsceneLine>();
            for (int i = 0; i < count; i++)
            {
                if (m.Ptr(r.U64(list.Item2 + 8 * i)) is not { } e || e.Item1 == 0) continue;
                int o = e.Item2;
                if (!m.Structs.TryGetValue(e.Item1, out var def) || def.Size < EventEnd + 4) continue;
                float from = r.F32(o + EventStart), to = r.F32(o + EventEnd);
                if (!(from >= 0f && to >= from && to < 3600f)) continue;
                length = Math.Max(length, to);
                camera |= e.Item1 == Shot;
                content |= e.Item1 is Placement or Line;
                if (known.Contains(o) && m.Ptr(r.U64(o + LineLabel)) is { } text && Label(r, text.Item2) is { } label)
                    said.Add(new CutsceneLine(from, to, label, r.U32(o + LineSpeaker)));
            }
            if (camera) shots.Add(length);
            else if (content) spoken.Add((length, said));
        }
        // both layers go through the parts in order; one with nothing in it is skipped
        var lines = new List<CutsceneLine>();
        int at = 0;
        foreach (var (length, said) in spoken)
        {
            int part = shots.FindIndex(at, l => MathF.Abs(l - length) < 0.05f);
            if (part < 0) continue;
            float start = shots.Take(part).Sum();
            lines.AddRange(said.Select(l => l with { Start = start + l.Start, End = start + l.End }));
            at = part + 1;
        }
        if (lines.Count == 0) return null;
        var scenes = m.Objects(State).Select(o => r.U32(o + (int)name.Off)).Where(h => h != 0).Distinct().ToArray();
        return scenes.Length == 0 ? null : (scenes, lines.OrderBy(l => l.Start).ToList());
    }

    static string Label(PedResource r, int at)
    {
        int end = at;
        while (end < r.Sys.Length && end - at < 64 && r.Sys[end] is >= 0x20 and < 0x7f) end++;
        return end == at || end >= r.Sys.Length || r.Sys[end] != 0 ? null : System.Text.Encoding.ASCII.GetString(r.Sys, at, end - at);
    }

    /// <summary>Reads the lines of every scene of the story pack with their text (some seconds). A file for one scene wins over one that lists several.</summary>
    public static Dictionary<uint, List<CutsceneLine>> Scan(string archivePath, ArchiveIndex index, Action<long, long> progress = null, CancellationToken cancel = default)
    {
        using var entries = new PackEntries(archivePath);
        var todo = index.Entries.Where(e => e.Kind == EntryKind.Resource && e.Sub == "7a" && e.Streams.Count > 0).ToList();
        var found = new ConcurrentBag<(long Offset, uint[] Scenes, List<CutsceneLine> Lines)>();
        long done = 0;
        Parallel.ForEach(todo, new ParallelOptions { CancellationToken = cancel, MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount * 2 / 3, 1, 8) }, e =>
        {
            try
            {
                if (Read(Meta7a.Parse(entries.LoadMeta(e))) is { } hit) found.Add((e.Off, hit.Scenes, hit.Lines));
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or IndexOutOfRangeException) { }
            long n = Interlocked.Increment(ref done);
            if (n % 2000 == 0) progress?.Invoke(n, todo.Count);
        });
        var labels = found.SelectMany(f => f.Lines).Select(l => NameHash.Joaat(l.Label)).ToHashSet();
        cancel.ThrowIfCancellationRequested();
        var (english, portuguese) = Texts(new TextCatalog(archivePath, index).ReadAll(out _).Select(t => (IReadOnlyDictionary<uint, string>)t.Strings), labels);
        var lines = new Dictionary<uint, List<CutsceneLine>>();
        foreach (var (_, scenes, said) in found.OrderBy(f => f.Scenes.Length).ThenBy(f => f.Offset))
        {
            var full = said.Select(l => l with
            {
                English = english.GetValueOrDefault(NameHash.Joaat(l.Label)),
                Portuguese = portuguese.GetValueOrDefault(NameHash.Joaat(l.Label)),
            }).Where(l => l.English != null || l.Portuguese != null).ToList();
            if (full.Count > 0) foreach (uint scene in scenes) lines.TryAdd(scene, full);
        }
        return lines;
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

    public static void Save(string path, IReadOnlyDictionary<uint, List<CutsceneLine>> scenes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string tmp = path + ".tmp";
        using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16))
            JsonSerializer.Serialize(fs, scenes.OrderBy(s => s.Key).ToDictionary(s => s.Key.ToString("x8"), s => s.Value));
        File.Move(tmp, path, true);
    }

    public static Dictionary<uint, List<CutsceneLine>> Load(string path)
    {
        using var fs = File.OpenRead(path);
        var read = JsonSerializer.Deserialize<Dictionary<string, List<CutsceneLine>>>(fs) ?? throw new InvalidDataException($"{path}: no scenes");
        return read.ToDictionary(s => Convert.ToUInt32(s.Key, 16), s => s.Value);
    }

    /// <summary>The lines of a scene, by the name of its dictionary; empty when nothing is said.</summary>
    public static IReadOnlyList<CutsceneLine> Find(IReadOnlyDictionary<uint, List<CutsceneLine>> scenes, string dictionary) =>
        CutsceneCatalog.ParseDictName(dictionary)?.Scene is { } scene && scenes.TryGetValue(NameHash.Joaat(scene), out var lines) ? lines : Array.Empty<CutsceneLine>();
}
