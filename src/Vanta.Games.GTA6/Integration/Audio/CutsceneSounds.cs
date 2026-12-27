using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Anim;
using Vanta.Games.GTA6.Integration.Index;
using Vanta.Games.GTA6.Integration.Names;

namespace Vanta.Games.GTA6.Integration.Audio;

/// <summary>
/// The sound of the story cutscenes: one finished track (voices, effects and music together) for each cutscene, in the audio
/// banks of the story pack. Its channels are named <c>&lt;cutscene&gt;.l</c>, <c>.r</c> and <c>.c</c>, the last one with the
/// voices. A cutscene is cut into parts, each a scene of its own (<c>air_beach_ext</c>: <c>_p1_t05</c>, <c>_p1_t05_x1</c>,
/// <c>_p2_t02</c>, <c>_p3_t06</c>), and the track runs through them in the order of their names.
/// </summary>
public static class CutsceneSounds
{
    /// <summary>Where the track of a cutscene is.</summary>
    public sealed record Track(long Offset, long Size);

    public const int Rate = 48000, Hop = Rate / 50;
    /// <summary>How much longer than its parts a track may be: the sound fades out after the picture.</summary>
    const float Tail = 2.05f, Rounding = 0.1f;

    public static string FileName(string archiveId = CutsceneCatalog.StoryArchive) => IndexStore.Stem(archiveId) + ".scene_sounds.json";

    static uint Id(string name) => NameHash.Joaat(name) & 0x1FFF_FFFF;

    /// <summary>The banks that hold a track, by the ids of their channels. <paramref name="banks"/>: every bank of the archive.</summary>
    public static Dictionary<uint, Track> Scan(string archivePath, IEnumerable<(long Offset, long Size)> banks, CancellationToken cancel = default)
    {
        const uint Header = 0xFF25_0001; // the flags of streamed music and scenes
        var found = new Dictionary<uint, Track>();
        using var fs = new FileStream(archivePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1, FileOptions.RandomAccess);
        var head = new byte[4096];
        foreach (var (offset, size) in banks)
        {
            cancel.ThrowIfCancellationRequested();
            fs.Position = offset;
            int got = fs.ReadAtLeast(head, (int)Math.Min(head.Length, size), throwOnEndOfStream: false);
            if (got < 16 || BitConverter.ToUInt32(head, 0) != AwcBank.Magic || BitConverter.ToUInt32(head, 4) != Header) continue;
            int n = (int)BitConverter.ToUInt32(head, 8), at = 16 + 2 * n + 4 * (n + 1);
            if (n is < 4 or > 64 || at + 4 * n > got) continue;
            for (int i = 0; i < n; i++)
                if ((BitConverter.ToUInt32(head, at + 4 * i) & 0x1FFF_FFFF) is var id && id != 0) found.TryAdd(id, new Track(offset, size));
        }
        return found;
    }

    /// <summary>The cutscene a scene is a part of, by the longest beginning of its name that has a track; null when none has.</summary>
    public static string CutsceneOf(IReadOnlyDictionary<uint, Track> tracks, string dictionary)
    {
        if (CutsceneCatalog.ParseDictName(dictionary)?.Scene is not { } scene) return null;
        for (int end = scene.Length; end > 0; end = scene.LastIndexOf('_', end - 1))
            if (tracks.ContainsKey(Id(scene[..end] + ".l")) && tracks.ContainsKey(Id(scene[..end] + ".r"))) return scene[..end];
        return null;
    }

    public static Track Find(IReadOnlyDictionary<uint, Track> tracks, string cutscene) => tracks.GetValueOrDefault(Id(cutscene + ".l"));

    /// <summary>
    /// The part without what tells apart versions of the same moment, which share its place in the track:
    /// <c>p1m2_t03</c> is another <c>p1_t03</c>, and <c>p4_t00_b</c> another <c>p4_t00</c>.
    /// </summary>
    internal static string Moment(string part) => Regex.Replace(Regex.Replace(part, @"(?<=[a-z]\d*|\d)m\d+(?=a|_|$)", ""), "_[a-e]$", "");

    /// <summary>How loud the voice channel is, in decibels, 50 times a second.</summary>
    public static float[] Loudness(AwcPcm voice)
    {
        var db = new float[voice.Frames / Hop];
        for (int i = 0; i < db.Length; i++)
        {
            double sum = 0;
            for (int k = i * Hop * voice.Channels, end = k + Hop * voice.Channels; k < end; k++) sum += (double)voice.Samples[k] * voice.Samples[k];
            db[i] = MathF.Max(-60f, 10f * MathF.Log10((float)(sum / (Hop * voice.Channels) / (32768.0 * 32768.0)) + 1e-9f));
        }
        return db;
    }

    /// <summary>A stretch of a part with its own cameras: its seconds, when something is said in it and the numbers of the first and last of those lines (0: not known).</summary>
    public sealed record Piece(float Length, IReadOnlyList<(float Start, float End)> Lines, int First = 0, int Last = 0);

    /// <summary>
    /// The pieces of the parts of one cutscene from what their files say. The lines of a cutscene are numbered in the order they
    /// are spoken (<c>AIR_BEACH_EXT_12</c>); only the numbers after the most used name count.
    /// </summary>
    public static Dictionary<string, List<Piece>> Numbered(IEnumerable<KeyValuePair<string, List<CutsceneLines.Piece>>> parts)
    {
        static (string Name, int Number) Split(string label)
        {
            int at = label.LastIndexOf('_');
            return at > 0 && int.TryParse(label.AsSpan(at + 1), out int n) ? (label[..at], n) : (null, 0);
        }
        var list = parts.ToList();
        string name = list.SelectMany(p => p.Value).SelectMany(p => p.Lines).Select(l => Split(l.Label).Name).Where(n => n != null)
            .GroupBy(n => n).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).FirstOrDefault()?.Key;
        return list.ToDictionary(p => p.Key, p => p.Value.Select(piece =>
        {
            var numbers = piece.Lines.Select(l => Split(l.Label)).Where(x => x.Name != null && x.Name == name).Select(x => x.Number).ToList();
            return new Piece(piece.Length, piece.Lines.Select(l => (l.Start, l.End)).ToList(), numbers.DefaultIfEmpty(0).Min(), numbers.DefaultIfEmpty(0).Max());
        }).ToList());
    }

    /// <summary>Where a piece is: its seconds in the scene and in the track, and how well its lines match the voices there (1: nowhere better; NaN: nothing is said).
    /// <paramref name="Next"/>: its lines go on from the ones before it and into the ones after it.</summary>
    public readonly record struct Place(float Scene, float Track, float Length, float Fit, bool Next = false);

    sealed record State(State Before, UInt128 Used, int Tile, float Time, float Value, int Said);

    /// <summary>
    /// The place in the track of the pieces of each part (by the end of its name, <c>_p1_t05</c>). The pieces of all parts fill the
    /// track one after the other, those of one part with others between them (<c>_x1</c> has the ones cut out of the middle).
    /// The order is the one of the numbers of the lines, and the one in which there are voices while a line is on screen and
    /// none between lines. Empty when the pieces cannot fill the track.
    /// </summary>
    public static Dictionary<string, List<Place>> Arrange(IReadOnlyDictionary<string, List<Piece>> parts, float[] loudness, float track, CancellationToken cancel = default)
    {
        const float Slot = 0.25f;
        var moments = parts.Where(p => p.Value.Count > 0).GroupBy(p => Moment(p.Key)).OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => (Parts: g.ToList(), Lead: g.OrderByDescending(p => p.Value.Sum(x => x.Lines.Count)).ThenBy(p => p.Key, StringComparer.Ordinal).First().Value)).ToList();
        var tiles = moments.SelectMany((m, i) => m.Lead.Select((p, k) => (Moment: i, Index: k, Piece: p))).Where(t => t.Piece.Length > 0f).ToList();
        int real = tiles.Count;
        float missing = track - tiles.Sum(t => t.Piece.Length);
        // a stretch of the track with no part of its own
        if (missing > Tail) tiles.Add((-1, 0, new Piece(missing, Array.Empty<(float, float)>())));
        if (real == 0 || tiles.Count > 128) return new();
        var match = tiles.Select((t, i) => i < real ? Match(loudness, t.Piece) : null).ToArray();

        // a place where the voices fit much better than anywhere else is the right one nearly always
        var heard = match.Select(Heard).ToArray();

        float At(float[] values, float start)
        {
            if (values == null) return 0f;
            if (values.Length == 0) return -5f;
            int at = Math.Min((int)MathF.Round(start * 50f), values.Length - 1);
            float best = float.NegativeInfinity;
            for (int i = Math.Max(0, at - 3); i <= Math.Min(values.Length - 1, at + 3); i++) best = Math.Max(best, values[i]);
            return best;
        }

        // states with about the same time are compared with each other
        var slots = new Dictionary<(UInt128, int), State>[(int)((track + Rounding) / Slot) + 3];
        slots[0] = new() { [(0, -1)] = new State(null, 0, -1, 0f, 0f, 0) };
        State done = null;
        // the longest cutscenes have 340 seconds and some 60 pieces: keep the work about the same for all
        int width = (int)Math.Clamp(6_000_000L / ((long)slots.Length * tiles.Count), 60, 500);
        for (int slot = 0; slot < slots.Length; slot++)
        {
            if (slots[slot] == null) continue;
            cancel.ThrowIfCancellationRequested();
            foreach (var s in slots[slot].Values.OrderByDescending(s => s.Value).Take(width))
            {
                if (track - s.Time < Tail && (done == null || s.Value > done.Value)) done = s;
                for (int t = 0; t < tiles.Count; t++)
                {
                    if ((s.Used >> t & 1) != 0) continue;
                    var piece = tiles[t].Piece;
                    float end = s.Time + piece.Length;
                    if (end > track + Rounding) continue;
                    float value = s.Value + At(match[t], s.Time);
                    if (heard[t] is { } place) value += MathF.Abs(place - s.Time) < 0.15f ? 5f : -5f;
                    if (piece.First > 0 && s.Said > 0) value += piece.First >= s.Said ? 1.5f : -5f;
                    if (t == s.Tile + 1) value += 0.5f; // nothing else to go by: the order of the names
                    if (tiles[t].Index > 0 && (s.Used >> t - 1 & 1) == 0) value -= 2f; // a part seldom goes back
                    var next = new State(s, s.Used | (UInt128)1 << t, t, end, value, Math.Max(s.Said, piece.Last));
                    int into = Math.Min(Math.Max(slot + 1, (int)(end / Slot)), slots.Length - 1);
                    if (into == slot) continue;
                    var bucket = slots[into] ??= new();
                    if (!bucket.TryGetValue((next.Used, t), out var known) || known.Value < value) bucket[(next.Used, t)] = next;
                }
            }
            slots[slot] = null;
        }
        var places = new Dictionary<string, List<Place>>();
        // the pieces whose lines are numbered one after the other, as in 1-4, 5-9, 9-12
        var said = new List<int>();
        for (var s = done; s?.Before != null; s = s.Before)
            if (tiles[s.Tile].Piece.First > 0) said.Insert(0, s.Tile);
        bool Follows(int k) => k <= 0 || k >= said.Count || tiles[said[k]].Piece.First - tiles[said[k - 1]].Piece.Last is >= 0 and <= 2;
        var inOrder = said.Count < 2 ? new HashSet<int>() : said.Where((_, k) => Follows(k) && Follows(k + 1)).ToHashSet();
        for (var s = done; s?.Before != null; s = s.Before)
        {
            var (moment, index, piece) = tiles[s.Tile];
            if (moment < 0) continue;
            var lead = moments[moment].Lead;
            var values = match[s.Tile];
            float start = s.Time - piece.Length, top = values.Length > 0 ? values.Max() : 0f;
            var place = new Place(lead.Take(index).Sum(p => p.Length), start, piece.Length, piece.Lines.Count == 0 || top <= 0f ? float.NaN : At(values, start) / top, inOrder.Contains(s.Tile));
            foreach (var (name, own) in moments[moment].Parts)
            {
                if (own.Count != lead.Count || MathF.Abs(own[index].Length - piece.Length) > Rounding) continue;
                if (!places.TryGetValue(name, out var list)) places[name] = list = new();
                list.Add(place);
            }
        }
        foreach (var list in places.Values) list.Sort((x, y) => x.Scene.CompareTo(y.Scene));
        return places;
    }

    /// <summary>The second at which a piece fits clearly better than at any other (half a second away or more); null when there is no such place.</summary>
    static float? Heard(float[] values)
    {
        if (values == null || values.Length == 0) return null;
        int best = Array.IndexOf(values, values.Max());
        float other = 0f;
        for (int i = 0; i < values.Length; i++)
            if (Math.Abs(i - best) > 25) other = Math.Max(other, values[i]);
        return values[best] - other >= 2f ? best / 50f : null;
    }

    /// <summary>Whether a scene is where its lines say, by the voices or by the numbers: at least half of the time with lines. Null when nothing is said.</summary>
    public static bool? Fits(IReadOnlyList<Place> places)
    {
        var said = places.Where(p => !float.IsNaN(p.Fit)).ToList();
        return said.Count == 0 ? null : said.Where(p => p.Fit >= 0.5f || p.Next).Sum(p => p.Length) >= 0.5f * said.Sum(p => p.Length);
    }

    /// <summary>How well the piece fits at each fiftieth of a second of the track: loud while something is said, quiet otherwise.</summary>
    internal static float[] Match(float[] loudness, Piece part)
    {
        int n = (int)(part.Length * 50f), last = loudness.Length - n;
        if (last < 0 || n == 0) return Array.Empty<float>();
        float middle = loudness.OrderBy(x => x).ElementAt(loudness.Length / 2);
        var sum = new float[loudness.Length + 1];
        for (int i = 0; i < loudness.Length; i++) sum[i + 1] = sum[i] + Math.Clamp(loudness[i] - middle, -15f, 15f) / 15f / 50f;
        var said = new bool[n];
        foreach (var (from, to) in part.Lines)
            for (int i = Math.Max(0, (int)(from * 50f)); i < Math.Min(n, (int)(to * 50f)); i++) said[i] = true;
        var talk = new List<(int From, int To)>();
        for (int i = 0; i < n; i++)
            if (said[i]) { int from = i; while (i < n && said[i]) i++; talk.Add((from, i)); }
        var values = new float[last + 1];
        for (int at = 0; at <= last; at++)
        {
            float voices = 0f;
            foreach (var (from, to) in talk) voices += sum[at + to] - sum[at + from];
            values[at] = 2f * voices - (sum[at + n] - sum[at]);
        }
        return values;
    }

    /// <summary>The decoded channels of a track: left, right and voices (null when it has none).</summary>
    public static (AwcPcm Left, AwcPcm Right, AwcPcm Voice) Read(string archivePath, Track track, string cutscene)
    {
        var data = new byte[track.Size];
        using (var fs = new FileStream(archivePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            fs.Position = track.Offset;
            fs.ReadExactly(data);
        }
        var bank = AwcBank.Parse(data);
        var stream = bank.Streams.FirstOrDefault(s => s.Layout == AwcLayout.Music) ?? throw new InvalidDataException("The bank has no sound.");
        var channels = bank.MusicChannels(stream);
        var pcm = new AwcPcm[3];
        Parallel.For(0, 3, i =>
        {
            uint id = Id(cutscene + new[] { ".l", ".r", ".c" }[i]);
            if (channels.FirstOrDefault(c => c.Id == id && c.Packets.Count > 0) is { } c) pcm[i] = AwcCodec.DecodeOpus(c.Packets, c.Frames);
        });
        if (pcm[0] == null || pcm[1] == null) throw new InvalidDataException("The bank does not have the channels of the scene.");
        return (pcm[0], pcm[1], pcm[2]);
    }

    /// <summary>The stereo sound of a scene from its places in the track, the voices in the middle.</summary>
    public static AudioSamples Mix((AwcPcm Left, AwcPcm Right, AwcPcm Voice) track, IReadOnlyList<Place> places)
    {
        const int Fade = Rate / 200;
        var mixed = new short[places.Count == 0 ? 0 : 2 * (int)(places.Max(p => p.Scene + p.Length) * Rate)];
        static short At(AwcPcm p, int frame) => p != null && frame < p.Frames ? p.Samples[frame * p.Channels] : (short)0;
        for (int k = 0; k < places.Count; k++)
        {
            var place = places[k];
            int to = (int)(place.Scene * Rate), from = Math.Max(0, (int)(place.Track * Rate)), frames = Math.Min((int)(place.Length * Rate) + 1, mixed.Length / 2 - to);
            bool Joined(int a, int b) => a >= 0 && b < places.Count && MathF.Abs(places[a].Track + places[a].Length - places[b].Track) < 0.02f;
            bool fadeIn = !Joined(k - 1, k), fadeOut = !Joined(k, k + 1); // no click where the track jumps
            for (int i = 0; i < frames; i++)
            {
                float voice = At(track.Voice, from + i) * 0.7071f, gain = 1f;
                if (fadeIn && i < Fade) gain = i / (float)Fade;
                if (fadeOut && frames - i < Fade) gain *= (frames - i) / (float)Fade;
                mixed[2 * (to + i)] = (short)Math.Clamp((At(track.Left, from + i) + voice) * gain, short.MinValue, short.MaxValue);
                mixed[2 * (to + i) + 1] = (short)Math.Clamp((At(track.Right, from + i) + voice) * gain, short.MinValue, short.MaxValue);
            }
        }
        return new AudioSamples { Channels = 2, SampleRate = Rate, Samples = mixed };
    }

    public static void Save(string path, IReadOnlyDictionary<uint, Track> tracks)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string tmp = path + ".tmp";
        using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16))
            JsonSerializer.Serialize(fs, tracks.OrderBy(t => t.Key).ToDictionary(t => t.Key.ToString("x8"), t => t.Value));
        File.Move(tmp, path, true);
    }

    public static Dictionary<uint, Track> Load(string path)
    {
        using var fs = File.OpenRead(path);
        var read = JsonSerializer.Deserialize<Dictionary<string, Track>>(fs) ?? throw new InvalidDataException($"{path}: no tracks");
        return read.ToDictionary(t => Convert.ToUInt32(t.Key, 16), t => t.Value);
    }
}
