#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.CompilerServices;
using Vanta.Games.GTA6.Integration.Anim;
using Vanta.Games.GTA6.Integration.Index;
using Xunit;
using Xunit.Abstractions;

namespace Vanta.Games.GTA6.Integration.Tests.Anim;

/// <summary>Clip dictionaries found from the archive index (no table of contents), against the reference name list.</summary>
[Trait("Category", "Anim")]
public class ClipDictionaryIndexTests
{
    readonly ITestOutputHelper _out;
    public ClipDictionaryIndexTests(ITestOutputHelper o) => _out = o;

    static string DataDir([CallerFilePath] string p = "") => TestEnv.FixtureDir(p);

    static string AnimRpf => Path.Combine(TestEnv.GameDir, "anim.rpf");

    static List<IndexedClipDictionary>? _anim;

    /// <summary>The table of anim.rpf: from the index folders when built, else scanned now from the archive index.</summary>
    internal static List<IndexedClipDictionary> Anim()
    {
        TestEnv.RequireGame();
        if (_anim != null) return _anim;
        var built = ClipDictionaryIndex.Find("anim.rpf");
        if (built != null) return _anim = built;
        var ix = ArchiveIndexes.Get("anim.rpf", AnimRpf);
        Skip.If(ix == null, "No archive index of anim.rpf");
        return _anim = ClipDictionaryIndex.Scan(AnimRpf, ix!);
    }

    [SkippableFact]
    public void Anim_MatchesReferenceNames()
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var got = Anim();
        _out.WriteLine($"{got.Count} clip dictionaries in {sw.Elapsed.TotalSeconds:F0} s");
        var reference = new Dictionary<long, string>();
        using (var gz = new GZipStream(File.OpenRead(Path.Combine(DataDir(), "dict_names.tsv.gz")), CompressionMode.Decompress))
        using (var sr = new StreamReader(gz))
            for (string? l; (l = sr.ReadLine()) != null;)
            {
                var p = l.Split('\t');
                reference[Convert.ToInt64(p[0][(p[0].IndexOf('@') + 1)..], 16)] = p[1];
            }
        var mine = got.ToDictionary(g => g.Offset, g => g.Name);
        int onlyMine = mine.Keys.Count(k => !reference.ContainsKey(k)), onlyRef = reference.Keys.Count(k => !mine.ContainsKey(k));
        int diffName = mine.Count(kv => reference.TryGetValue(kv.Key, out var n) && n != kv.Value);
        _out.WriteLine($"reference {reference.Count}; only here {onlyMine}; only in reference {onlyRef}; other names {diffName}");
        foreach (var k in reference.Keys.Where(k => !mine.ContainsKey(k)).Take(10)) _out.WriteLine($"missing anim.rpf@{k:x} {reference[k]}");
        Assert.Equal(0, diffName);
        Assert.Equal(0, onlyRef);
        Assert.Equal(0, onlyMine);
    }

    /// <summary>The clip names read from the system page alone are the ones the full decoder lists, in the same order.</summary>
    [SkippableFact]
    public void ClipNames_MatchFullDecode()
    {
        var got = Anim();
        var rnd = new Random(7);
        foreach (var d in got.OrderBy(_ => rnd.Next()).Take(60))
        {
            var full = ClipDictionaryLoader.Load(AnimRpf, d.Offset, d.Span);
            Assert.Equal(full.Name, d.Name);
            Assert.Equal(full.Clips.Select(c => c.ShortName), d.Clips);
        }
    }

    /// <summary>
    /// The Explorer tree of anim.rpf puts the clip dictionaries in their own folder as .ycd9 entries, and the Animation
    /// Viewer provider decodes them (entry offset + 0x10 = resource, size = what the resource spans).
    /// </summary>
    [SkippableFact]
    public void Tree_ListsYcdEntriesThatDecode()
    {
        var dicts = Anim();
        string animIndex = IndexStore.Find("anim.json")!;
        string dir = Path.Combine(Path.GetTempPath(), "vanta_cliptree_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            File.Copy(animIndex, Path.Combine(dir, "anim.json"));
            ClipDictionaryIndex.Save(Path.Combine(dir, ClipDictionaryIndex.FileName("anim.rpf")), "anim.rpf", dicts);
            var arc = new RPF9.Rpf9File(AnimRpf, "anim.rpf") { IsConsoleTiled = true, AllEntries = new List<Vanta.Core.Engine.GameArchiveEntry>() };
            var root = new RPF9.Rpf9DirectoryEntry { Archive = arc, Name = arc.Name, Path = arc.Path };
            arc.Root = root;
            Assert.True(new ArchiveIndexTree(new[] { dir }, null).TryReadToc(arc, null, root));
            var folder = root.Directories.Single(d => d.Name == "clip dictionaries (ycd)");
            Assert.Equal(dicts.Count, folder.Files.Count);
            var manager = new RPF9.Rpf9FileManager(new GTA6Game()) { Folder = TestEnv.GameDir };
            var rnd = new Random(3);
            foreach (var fe in folder.Files.OrderBy(_ => rnd.Next()).Take(20))
            {
                Assert.True(manager.IsClipDictionary(fe));
                var d = manager.LoadClipDictionary(fe);
                Assert.Equal(Path.GetFileNameWithoutExtension(fe.Name), d.Name);
            }
        }
        finally { Directory.Delete(dir, true); }
    }
}
