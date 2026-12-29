using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Vanta.Games.GTA6.Integration.Index;

namespace Vanta.Games.GTA6.Integration.Audio;

/// <summary>
/// The audio banks of an archive. Banks are stored as they are (no zlib), so the archive scan does not see them: they are
/// found by their magic at a 16-byte step and checked by their header, which also gives the size. File names are only in
/// the archive table, which Vanta does not read; a bank is named by its offset. Table: <c>&lt;stem&gt;.audiobanks.json</c>.
/// </summary>
public static class AudioBankIndex
{
    public const int FormatVersion = 1;
    const int Window = 32 << 20;
    const int MaxHeader = 8 << 20;

    public static string FileName(string archiveId) => IndexStore.Stem(archiveId) + ".audiobanks.json";

    /// <summary>
    /// Size of the bank whose header starts <paramref name="b"/>: the end of its last chunk. Zero when it is not a bank;
    /// minus the header length when the header runs past the data.
    /// </summary>
    public static long BankSize(ReadOnlySpan<byte> b)
    {
        if (b.Length < 16 || BitConverter.ToUInt32(b) != AwcBank.Magic) return 0;
        uint flags = BitConverter.ToUInt32(b[4..]), n = BitConverter.ToUInt32(b[8..]), hl = BitConverter.ToUInt32(b[12..]);
        if (flags >> 24 != 0xFF || (flags & 0xFFFF) != 1 || n == 0 || n > 20000 || hl < 16 || hl > MaxHeader) return 0;
        if (hl > b.Length) return -(long)hl;
        long p = 16;
        if ((flags & 0x0040_0000) != 0) p += 4;
        if ((flags & 0x0001_0000) != 0) p += 2L * n;
        if ((flags & 0x0020_0000) != 0) p += 4L * (n + 1);
        if (p + 4L * n > hl) return 0;
        long chunks = 0;
        for (int i = 0; i < n; i++) chunks += BitConverter.ToUInt32(b[(int)(p + 4 * i)..]) >> 29;
        p += 4L * n;
        if (p + 8 * chunks != hl) return 0;
        long end = hl;
        for (long k = 0; k < chunks; k++)
        {
            ulong r = BitConverter.ToUInt64(b[(int)(p + 8 * k)..]);
            long size = (long)((r >> 28) & 0x0FFF_FFFF), off = (long)(r & 0x0FFF_FFFF);
            if (size > 0 && off < hl) return 0;
            end = Math.Max(end, off + size);
        }
        return end;
    }

    /// <summary>Offset and size of every bank, by offset.</summary>
    public static List<(long Offset, long Size)> Scan(string archivePath, Action<long, long> progress = null, CancellationToken cancel = default)
    {
        long length = new FileInfo(archivePath).Length, done = 0;
        var found = new ConcurrentBag<(long Offset, long Size)>();
        int windows = (int)((length + Window - 1) / Window);
        Parallel.For(0, windows, new ParallelOptions { CancellationToken = cancel, MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount, 1, 8) },
            () => (File: new FileStream(archivePath, FileMode.Open, FileAccess.Read, FileShare.Read, 1, FileOptions.RandomAccess), Buffer: new byte[Window]),
            (w, _, state) =>
            {
                long start = (long)w * Window;
                state.File.Position = start;
                int n = state.File.ReadAtLeast(state.Buffer, Window, throwOnEndOfStream: false);
                var span = state.Buffer.AsSpan(0, n);
                for (int at = 0; at < n;)
                {
                    int hit = span[at..].IndexOf("ADAT"u8);
                    if (hit < 0) break;
                    at += hit;
                    if (at % 16 == 0)
                    {
                        long size = BankSize(span[at..]);
                        if (size < 0 || n - at < 16)
                        {
                            // the header crosses the end of the window
                            var head = new byte[size < 0 ? -size : MaxHeader];
                            state.File.Position = start + at;
                            int got = state.File.ReadAtLeast(head, head.Length, throwOnEndOfStream: false);
                            size = BankSize(head.AsSpan(0, got));
                        }
                        if (size > 0 && start + at + size <= length) found.Add((start + at, size));
                    }
                    at += 4;
                }
                progress?.Invoke(Interlocked.Add(ref done, n), length);
                return state;
            }, state => state.File.Dispose());
        // a magic inside another bank is sample data
        var list = new List<(long Offset, long Size)>();
        foreach (var b in found.OrderBy(b => b.Offset))
            if (list.Count == 0 || b.Offset >= list[^1].Offset + list[^1].Size) list.Add(b);
        return list;
    }

    /// <summary>The bank of each of the <paramref name="wanted"/> sounds (29-bit ids), from the headers of the banks. A sound in several banks: the first.</summary>
    public static Dictionary<uint, (long Offset, long Size)> Find(string archivePath, IReadOnlyList<(long Offset, long Size)> banks, IReadOnlySet<uint> wanted,
        Action<int, int> progress = null, CancellationToken cancel = default)
    {
        const int Usual = 4096;
        var found = new Dictionary<uint, (long Offset, long Size)>();
        int done = 0;
        Parallel.ForEach(Partitioner.Create(0, banks.Count, 256), new ParallelOptions { CancellationToken = cancel, MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount * 2 / 3, 1, 8) },
            () => (File: new FileStream(archivePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1, FileOptions.RandomAccess), Buffer: new byte[Usual]),
            (range, _, state) =>
            {
                var here = new List<(uint Id, (long, long) Bank)>();
                for (int k = range.Item1; k < range.Item2; k++)
                {
                    cancel.ThrowIfCancellationRequested();
                    var (offset, size) = banks[k];
                    int got = Read(offset, (int)Math.Min(Usual, size));
                    if (got < 16 || BitConverter.ToUInt32(state.Buffer, 0) != AwcBank.Magic) continue;
                    uint flags = BitConverter.ToUInt32(state.Buffer, 4), n = BitConverter.ToUInt32(state.Buffer, 8);
                    if (n > 20000) continue;
                    long at = 16 + ((flags & 0x0040_0000) != 0 ? 4 : 0) + ((flags & 0x0001_0000) != 0 ? 2L * n : 0) + ((flags & 0x0020_0000) != 0 ? 4L * (n + 1) : 0);
                    if (at + 4 * n > size) continue;
                    if (at + 4 * n > got && Read(offset, (int)(at + 4 * n)) < at + 4 * n) continue;
                    for (int i = 0; i < n; i++)
                        if ((BitConverter.ToUInt32(state.Buffer, (int)at + 4 * i) & 0x1FFF_FFFF) is var id && wanted.Contains(id)) here.Add((id, banks[k]));
                }
                lock (found)
                    foreach (var (id, bank) in here)
                        if (!found.TryGetValue(id, out var known) || bank.Item1 < known.Offset) found[id] = bank;
                progress?.Invoke(Interlocked.Add(ref done, range.Item2 - range.Item1), banks.Count);
                return state;

                int Read(long from, int count)
                {
                    if (state.Buffer.Length < count) state.Buffer = new byte[count];
                    state.File.Position = from;
                    return state.File.ReadAtLeast(state.Buffer.AsSpan(0, count), count, throwOnEndOfStream: false);
                }
            }, state => state.File.Dispose());
        return found;
    }

    public static void Save(string path, string archiveId, IReadOnlyList<(long Offset, long Size)> banks)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string tmp = path + ".tmp";
        using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16))
        using (var w = new Utf8JsonWriter(fs))
        {
            w.WriteStartObject();
            w.WriteNumber("vanta_audiobanks", FormatVersion);
            w.WriteString("archive", archiveId);
            w.WriteStartArray("banks");
            foreach (var (offset, size) in banks)
            {
                w.WriteStartArray();
                w.WriteNumberValue(offset);
                w.WriteNumberValue(size);
                w.WriteEndArray();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        File.Move(tmp, path, overwrite: true);
    }

    public static List<(long Offset, long Size)> Load(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllBytes(path));
        return doc.RootElement.GetProperty("banks").EnumerateArray().Select(b => (b[0].GetInt64(), b[1].GetInt64())).ToList();
    }
}

/// <summary>Index step: the bank tables of audio.rpf and of the story pack (dialogue, the sound of the cutscenes and what is said in the missions).</summary>
public sealed class AudioBankStep : IIndexStep
{
    const string ArchiveId = "audio.rpf";

    public string Name => "audio banks";
    public string Output => AudioBankIndex.FileName(ArchiveId);
    public IReadOnlyList<string> Archives { get; } = new[] { ArchiveId };

    public void Build(IndexContext ctx)
    {
        const string story = Anim.CutsceneCatalog.StoryArchive;
        string pack = ctx.ArchivePath(story);
        if (File.Exists(pack))
        {
            var banks = AudioBankIndex.Scan(pack, (d, t) => ctx.Report(Name, d, t), ctx.Cancel);
            AudioBankIndex.Save(ctx.OutputPath(AudioBankIndex.FileName(story)), story, banks);
            CutsceneSounds.Save(ctx.OutputPath(CutsceneSounds.FileName()), CutsceneSounds.Scan(pack, banks, ctx.Cancel));
            string index = ctx.OutputPath(IndexStore.Stem(story) + ".json"), scenes = ctx.OutputPath(Anim.CutsceneCatalog.FileName());
            if (File.Exists(index) && File.Exists(scenes))
                MissionSpeech.Save(ctx.OutputPath(MissionSpeech.FileName()), MissionSpeech.Scan(pack, ArchiveIndex.Load(index), banks,
                    Anim.Cutscenes.LoadCatalog(scenes).SelectMany(c => c.Clips).Select(Anim.Cutscenes.ClipModel).Distinct(),
                    (_, part) => ctx.Report(Name, (long)(part * 100f), 100), ctx.Cancel));
        }
        AudioBankIndex.Save(ctx.OutputPath(Output), ArchiveId, AudioBankIndex.Scan(ctx.ArchivePath(ArchiveId), (d, t) => ctx.Report(Name, d, t), ctx.Cancel));
    }
}
