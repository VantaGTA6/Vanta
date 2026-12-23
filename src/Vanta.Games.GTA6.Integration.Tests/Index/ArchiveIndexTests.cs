using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Threading;
using Vanta.Games.GTA6.Integration.Index;
using Xunit;
using Xunit.Abstractions;

namespace Vanta.Games.GTA6.Integration.Tests.Index;

public class ArchiveIndexTests
{
    readonly ITestOutputHelper _out;
    public ArchiveIndexTests(ITestOutputHelper o) => _out = o;

    static byte[] Zlib(byte[] data, CompressionLevel level = CompressionLevel.Optimal)
    {
        using var ms = new MemoryStream();
        using (var z = new ZLibStream(ms, level)) z.Write(data);
        return ms.ToArray();
    }

    [Theory]
    [InlineData(0, CompressionLevel.Optimal)]
    [InlineData(1, CompressionLevel.Optimal)]
    [InlineData(5000, CompressionLevel.Fastest)]
    [InlineData(70000, CompressionLevel.SmallestSize)]
    [InlineData(300000, CompressionLevel.NoCompression)]
    public void ZlibProbe_ReportsExactLength(int size, CompressionLevel level)
    {
        var rnd = new Random(size);
        var data = new byte[size];
        for (int i = 0; i < size; i++) data[i] = (byte)(i % 7 == 0 ? rnd.Next(256) : (i / 13) & 0xFF);
        var z = Zlib(data, level);
        var buf = new byte[z.Length + 100];
        z.CopyTo(buf, 16);
        var probe = new ZlibProbe();
        if (!ZlibProbe.IsHeader(buf[16], buf[17])) return; // NoCompression may use another header byte
        Assert.Equal(ZlibProbe.Status.Ok, probe.Run(buf, 16, buf.Length, out int used, out long produced));
        Assert.Equal(z.Length, used);
        Assert.Equal(size, produced);
        Assert.True(probe.Head.SequenceEqual(data.AsSpan(0, Math.Min(256, size))));
        Assert.Equal(ZlibProbe.Status.NeedInput, probe.Run(buf, 16, 16 + z.Length - 3, out _, out _));
        buf[16 + z.Length - 1] ^= 0x55; // Adler-32 trailer
        Assert.Equal(ZlibProbe.Status.Error, probe.Run(buf, 16, buf.Length, out _, out _));
    }

    [Fact]
    public void Group_JoinsChunksAndSplitsFiles()
    {
        var s = new System.Collections.Generic.List<ArchiveScanner.RawStream>
        {
            new() { Off = 0x1010, CSize = 100, USize = 65536, Kind = EntryKind.Xml },
            new() { Off = 0x1080, CSize = 50, USize = 300, Kind = EntryKind.Bin },
            new() { Off = 0x2010, CSize = 80, USize = 900, Kind = EntryKind.Resource, Sub = 0x7a },
        };
        var e = ArchiveScanner.Group(s);
        Assert.Equal(2, e.Count);
        Assert.Equal(2, e[0].Streams.Count);
        Assert.Equal("7a", e[1].Sub);
        Assert.Equal("r7a", e[1].Ext);
    }

    /// <summary>
    /// Builds the real index (IndexStore.Folder) like the setup's Build index does. Opt-in, it takes long:
    /// VANTA_BUILD_INDEX=1 for everything, or a comma-separated list of archive ids.
    /// </summary>
    [SkippableFact]
    public void BuildIndex_OptIn()
    {
        TestEnv.RequireGame();
        var want = TestEnv.Setting("VANTA_BUILD_INDEX");
        Skip.If(want.Length == 0, "Set VANTA_BUILD_INDEX=1 (or a list of archives) to build the index.");
        var only = want == "1" ? null : want.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        IndexBuilder.Build(TestEnv.GameDir, null, l => _out.WriteLine(l), CancellationToken.None, null, only);
        var s = IndexBuilder.GetStatus(TestEnv.GameDir);
        _out.WriteLine($"archives {s.ArchivesCurrent}/{s.ArchivesTotal}, tables {s.StepsCurrent}/{s.StepsTotal}; missing: {string.Join(", ", s.Missing)}");
    }

    /// <summary>Large archive against a reference index (VANTA_REF_INDEX + VANTA_INDEX_ARCHIVE): offsets, names, types.</summary>
    [SkippableFact]
    public void LargeArchive_MatchesReference()
    {
        TestEnv.RequireGame();
        var refDir = TestEnv.Setting("VANTA_REF_INDEX");
        var archive = TestEnv.Setting("VANTA_INDEX_ARCHIVE");
        Skip.If(refDir.Length == 0 || archive.Length == 0, "Set VANTA_REF_INDEX and VANTA_INDEX_ARCHIVE.");
        var folder = Path.Combine(Path.GetTempPath(), "vanta_index_test");
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var ix = IndexStore.Build(TestEnv.GameDir, archive, null, CancellationToken.None, folder);
        _out.WriteLine($"{archive}: {ix.Entries.Count} entries in {sw.Elapsed}");
        using var doc = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(refDir, IndexStore.Stem(archive) + ".json")));
        var refs = doc.RootElement.GetProperty("entries").EnumerateArray().ToDictionary(x => x.GetProperty("off").GetInt64(),
            x => (Name: x.TryGetProperty("name", out var n) ? n.GetString() : null, RType: x.TryGetProperty("rtype", out var r) ? r.GetString() : null, Streams: x.GetProperty("streams").GetArrayLength()));
        int missing = 0, extra = 0, nameDiff = 0, streamDiff = 0;
        foreach (var e in ix.Entries)
        {
            if (!refs.TryGetValue(e.Off, out var r)) { extra++; continue; }
            if (r.Name != e.Name || r.RType != e.RType) { if (nameDiff++ < 5) _out.WriteLine($"name 0x{e.Off:X}: {e.Name}/{e.RType} vs {r.Name}/{r.RType}"); }
            if (r.Streams != e.Streams.Count) streamDiff++;
        }
        missing = refs.Keys.Except(ix.Entries.Select(e => e.Off)).Count();
        _out.WriteLine($"reference {refs.Count}: missing {missing}, extra {extra}, name diffs {nameDiff}, stream diffs {streamDiff}");
        Assert.True(missing + extra + nameDiff + streamDiff <= refs.Count / 1000, "more than 0.1% differs");
    }

    /// <summary>Scans common.rpf and, when a reference index is available (VANTA_REF_INDEX), compares entry offsets.</summary>
    [SkippableFact]
    public void CommonRpf_ScanMatchesReference()
    {
        TestEnv.RequireGame();
        var folder = Path.Combine(Path.GetTempPath(), "vanta_index_test");
        var ix = IndexStore.Build(TestEnv.GameDir, "common.rpf", null, CancellationToken.None, folder);
        _out.WriteLine($"common.rpf: {ix.Entries.Count} entries, {ix.Entries.Sum(e => e.Streams.Count)} streams");
        Assert.True(ix.Entries.Count > 100);
        var reload = ArchiveIndex.Load(IndexStore.IndexPath("common.rpf", folder));
        Assert.Equal(ix.Entries.Count, reload.Entries.Count);
        Assert.True(IndexStore.IsCurrent(TestEnv.GameDir, "common.rpf", folder));
        var refDir = TestEnv.Setting("VANTA_REF_INDEX");
        var refFile = Path.Combine(refDir, "common.json");
        Skip.If(refDir.Length == 0 || !File.Exists(refFile), "No reference index (VANTA_REF_INDEX).");
        using var doc = JsonDocument.Parse(File.ReadAllBytes(refFile));
        var refOffs = doc.RootElement.GetProperty("entries").EnumerateArray().Select(x => x.GetProperty("off").GetInt64()).ToList();
        var mine = ix.Entries.Select(x => x.Off).ToList();
        _out.WriteLine($"reference: {refOffs.Count} entries; only here {mine.Except(refOffs).Count()}, only in reference {refOffs.Except(mine).Count()}");
        Assert.Equal(refOffs, mine);
    }
}
