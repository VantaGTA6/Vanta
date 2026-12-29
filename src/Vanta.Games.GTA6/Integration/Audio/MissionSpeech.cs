using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Anim;
using Vanta.Games.GTA6.Integration.Index;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.Integration.Ped;
using Vanta.Games.GTA6.Integration.Text;

namespace Vanta.Games.GTA6.Integration.Audio;

/// <summary>
/// The spoken lines of the missions. The story pack has one conversation file (PSO) for each mission: conversations with
/// their speakers and lines, a line being a voice code (<c>AIR_BEACHAU_AALK</c>), the label of its text
/// (<c>AIR_BEACH_IG3_GREET_BUYER_2</c>) and the number of its take. Its sound is the stream named
/// <c>&lt;voice code&gt;_&lt;take&gt;</c> (<c>air_beachau_aalk_01</c>) in the audio banks of the same pack.
/// </summary>
public static class MissionSpeech
{
    const uint Conversation = 0xedaf33b4, Speaker = 0x1638fdaa, Line = 0x06a04d25, Subtitle = 0x7622c7f9;
    const int Speakers = 0x10, Lines = 0x20, Name = 0x30, Mission = 0x34;
    const int SpeakerSize = 20, LineSize = 64, SubtitleSize = 40;
    const int LineSpeaker = 0x18, LineTake = 0x3c;

    /// <summary>A line as its file has it; the speaker is the joaat of the name (0: nobody).</summary>
    public sealed record Entry(string Voice, string Label, int Take, uint Speaker, uint Conversation, uint Mission);

    public static string FileName(string archiveId = CutsceneCatalog.StoryArchive) => IndexStore.Stem(archiveId) + ".speech.json.gz";

    /// <summary>The id of the stream with the sound of a take.</summary>
    public static uint SoundId(string voice, int take) => NameHash.Joaat($"{voice}_{take:00}") & 0x1FFF_FFFF;

    /// <summary>The lines of a conversation file in their order; empty when the file is something else.</summary>
    public static List<Entry> Read(Meta7a m)
    {
        var lines = new List<Entry>();
        if (m == null || !m.Structs.TryGetValue(Conversation, out var conversation) || conversation.Size < Mission + 4
            || Size(m, Speaker) != SpeakerSize || Size(m, Line) != LineSize || Size(m, Subtitle) != SubtitleSize) return lines;
        var r = m.Resource;
        IEnumerable<int> List(int at, uint of, int size)
        {
            int count = (int)(r.U32(at + 8) & 0xffff);
            if (count == 0 || m.Ptr(r.U64(at)) is not { } list || list.Item1 != of || list.Item2 + (long)size * count > r.Sys.Length) return Enumerable.Empty<int>();
            return Enumerable.Range(0, count).Select(i => list.Item2 + size * i);
        }
        string Text(int at)
        {
            if (m.Ptr(r.U64(at)) is not { } p) return null;
            int end = p.Item2;
            while (end < r.Sys.Length && end - p.Item2 < 128 && r.Sys[end] is > 0x20 and < 0x7f) end++;
            return end == p.Item2 || end >= r.Sys.Length || r.Sys[end] != 0 ? null : System.Text.Encoding.ASCII.GetString(r.Sys, p.Item2, end - p.Item2);
        }
        foreach (int c in m.Objects(Conversation))
        {
            // a line gives its speaker by the number it has in the conversation
            var who = new Dictionary<uint, uint>();
            foreach (int s in List(c + Speakers, Speaker, SpeakerSize)) who.TryAdd(r.U32(s + 4) & 0xffff, r.U32(s));
            foreach (int l in List(c + Lines, Line, LineSize))
                foreach (int s in List(l, Subtitle, SubtitleSize))
                    if (Text(s) is { } voice && Text(s + 8) is { } label)
                        lines.Add(new Entry(voice, label, (int)(r.U32(l + LineTake) & 0xffff), who.GetValueOrDefault(r.U32(l + LineSpeaker)), r.U32(c + Name), r.U32(c + Mission)));
        }
        return lines;
    }

    static uint Size(Meta7a m, uint of) => m.Structs.TryGetValue(of, out var s) ? s.Size : 0;

    /// <summary>
    /// The names of the missions. A file gives the joaat of the beginning of its voice codes (<c>AIR_BEACHAU</c>); without
    /// the ending of audio names (<c>AU</c>, <c>AUD</c>) it is the name of the mission. A file for which no code fits gets the one most used.
    /// </summary>
    public static Dictionary<uint, string> Missions(IEnumerable<Entry> lines)
    {
        static string Start(string voice) => voice.LastIndexOf('_') is > 0 and var at ? voice[..at] : voice;
        return lines.GroupBy(l => l.Mission).ToDictionary(g => g.Key, g =>
        {
            var starts = g.GroupBy(l => Start(l.Voice)).OrderByDescending(s => s.Count()).ThenBy(s => s.Key, StringComparer.Ordinal).Select(s => s.Key).ToList();
            return Regex.Replace(starts.FirstOrDefault(s => NameHash.Joaat(s) == g.Key) ?? starts[0], "(?<=.)AUD?$", "");
        });
    }

    /// <summary>
    /// Names for the speakers, whose files only have the joaat: the handles of the actors of the scenes (<c>cts_brian_heder</c>)
    /// first, then the names said in the texts, one word or two together (<c>Judd Beaven</c>).
    /// </summary>
    public static Dictionary<uint, string> SpeakerNames(IReadOnlySet<uint> speakers, IEnumerable<string> handles, IEnumerable<string> texts)
    {
        var names = new Dictionary<uint, string>();
        void Try(string name, string shown)
        {
            uint hash = NameHash.Joaat(name);
            if (hash != 0 && speakers.Contains(hash)) names.TryAdd(hash, shown.ToLowerInvariant());
        }
        foreach (string handle in handles)
        {
            string plain = Regex.Replace(handle, "^(cts|cs|ig)_", "", RegexOptions.IgnoreCase);
            foreach (string way in new[] { plain, handle, "cts_" + plain, "cs_" + plain }) Try(way, plain);
        }
        var known = new HashSet<string>(StringComparer.Ordinal);
        foreach (string text in texts)
        {
            var words = Regex.Matches(text, @"[A-Za-z][A-Za-z'’]*").Select(w => (Word: w.Value.Replace("'", "").Replace("’", ""), At: w.Index, End: w.Index + w.Length)).ToList();
            for (int i = 0; i < words.Count; i++)
            {
                if (words[i].Word.Length < 3 || !char.IsUpper(words[i].Word[0])) continue;
                if (known.Add(words[i].Word)) Try(words[i].Word, words[i].Word);
                if (i + 1 >= words.Count || words[i + 1].At - words[i].End != 1 || !char.IsUpper(words[i + 1].Word[0])) continue;
                string both = words[i].Word + "_" + words[i + 1].Word;
                if (known.Add(both)) Try(both, both);
            }
        }
        return names;
    }

    /// <summary>A minor character is named after its mission: <c>ie_lgtow_manny</c>, of <c>IE_LGTOW</c>, is <c>manny</c>.</summary>
    public static string WithoutMission(string name, IEnumerable<string> missions) =>
        missions.Where(m => name.StartsWith(m + "_", StringComparison.OrdinalIgnoreCase)).OrderByDescending(m => m.Length).FirstOrDefault() is { } own ? name[(own.Length + 1)..] : name;

    /// <summary>Reads every line of the story pack with its text, and finds its sound (about a minute). <paramref name="handles"/>: names of actors.</summary>
    public static List<SpeechLine> Scan(string archivePath, ArchiveIndex index, IReadOnlyList<(long Offset, long Size)> banks, IEnumerable<string> handles,
        Action<string, float> progress = null, CancellationToken cancel = default)
    {
        progress?.Invoke("Reading the conversations...", 0f);
        var files = new ConcurrentBag<(long Offset, List<Entry> Lines)>();
        using (var entries = new PackEntries(archivePath))
            Parallel.ForEach(index.Entries.Where(e => e.Kind == EntryKind.Pso && e.Streams.Count > 0), Few(cancel), e =>
            {
                try
                {
                    if (Read(Meta7a.ParsePso(entries.Read(e))) is { Count: > 0 } lines) files.Add((e.Off, lines));
                }
                catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or IndexOutOfRangeException) { }
            });
        // conversations are repeated in the files of missions that share them
        var all = files.OrderBy(f => f.Offset).SelectMany(f => f.Lines).DistinctBy(l => (l.Label, l.Voice, l.Take)).ToList();
        var missions = Missions(all);

        progress?.Invoke("Reading the texts...", 0.05f);
        var (english, portuguese) = CutsceneLines.Texts(new TextCatalog(archivePath, index).ReadAll(out _).Select(t => (IReadOnlyDictionary<uint, string>)t.Strings),
            all.Select(l => NameHash.Joaat(l.Label)).ToHashSet());
        cancel.ThrowIfCancellationRequested();
        var names = SpeakerNames(all.Select(l => l.Speaker).ToHashSet(), handles, english.Values).ToDictionary(n => n.Key, n => WithoutMission(n.Value, missions.Values));

        var wanted = all.Select(l => SoundId(l.Voice, l.Take)).ToHashSet();
        var sounds = AudioBankIndex.Find(archivePath, banks, wanted, (done, total) => progress?.Invoke("Finding the sounds...", 0.3f + 0.7f * done / total), cancel);
        return all.Select(l =>
        {
            uint label = NameHash.Joaat(l.Label), sound = SoundId(l.Voice, l.Take);
            var bank = sounds.GetValueOrDefault(sound);
            return new SpeechLine(l.Label, missions[l.Mission], names.GetValueOrDefault(l.Speaker), l.Conversation, english.GetValueOrDefault(label), portuguese.GetValueOrDefault(label), bank.Offset, (int)bank.Size, sound);
        }).ToList();
    }

    static ParallelOptions Few(CancellationToken cancel) => new() { CancellationToken = cancel, MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount * 2 / 3, 1, 8) };

    public static void Save(string path, IReadOnlyList<SpeechLine> lines)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string tmp = path + ".tmp";
        using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16))
        using (var gz = new GZipStream(fs, CompressionLevel.Fastest))
            JsonSerializer.Serialize(gz, lines);
        File.Move(tmp, path, true);
    }

    public static List<SpeechLine> Load(string path)
    {
        using var fs = File.OpenRead(path);
        using var gz = new GZipStream(fs, CompressionMode.Decompress);
        var read = JsonSerializer.Deserialize<List<SpeechLine>>(gz) ?? throw new InvalidDataException($"{path}: no lines");
        // the same few names are in many lines
        var once = new Dictionary<string, string>();
        string Once(string s) => s == null ? null : once.TryGetValue(s, out var o) ? o : once[s] = s;
        for (int i = 0; i < read.Count; i++) read[i] = read[i] with { Mission = Once(read[i].Mission), Speaker = Once(read[i].Speaker) };
        return read;
    }

    /// <summary>The sound of a line, read from its bank; null when it has none.</summary>
    public static AwcAudio Open(string archivePath, SpeechLine line)
    {
        if (!line.HasSound) return null;
        var data = new byte[line.BankSize];
        using (var fs = new FileStream(archivePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            fs.Position = line.Bank;
            fs.ReadExactly(data);
        }
        var sound = AwcAudio.FromBank(AwcBank.Parse(data)).FirstOrDefault(a => (a.Stream.Id & 0x1FFF_FFFF) == line.Sound);
        if (sound != null) sound.Name = line.Label;
        return sound;
    }
}
