using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using Vanta.Games.GTA6.Integration.Index;
using Vanta.Games.GTA6.Integration.Names;
using Xunit;
using Xunit.Abstractions;

namespace Vanta.Games.GTA6.Integration.Tests.Names;

public class NamesStepTests
{
    readonly ITestOutputHelper _out;
    public NamesStepTests(ITestOutputHelper o) => _out = o;

    static string TempDir()
    {
        var d = Path.Combine(Path.GetTempPath(), "vanta_names_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(d);
        return d;
    }

    [Fact]
    public void Identifiers_KeepsWordsWithLetters()
    {
        var set = new HashSet<string>();
        NamesStep.Identifiers(Encoding.ASCII.GetBytes("<Item type=\"CPedModelInfo\">ab 123 _x9 a_very_long_name 9abc"), set);
        Assert.Contains("Item", set);
        Assert.Contains("type", set);
        Assert.Contains("CPedModelInfo", set);
        Assert.Contains("_x9", set);
        Assert.Contains("a_very_long_name", set);
        Assert.DoesNotContain("ab", set);
        Assert.DoesNotContain("123", set);
        Assert.DoesNotContain("9abc", set);
    }

    [Fact]
    public void MountPaths_FindsMountsAndVariables()
    {
        var set = new SortedSet<string>(StringComparer.Ordinal);
        NamesStep.MountPaths(Encoding.ASCII.GetBytes("x platform:/data/levels/w17.rpf. http://site $(common)/data/a.meta/ c:/"), set);
        Assert.Contains("platform:/data/levels/w17.rpf", set);
        Assert.Contains("$(common)/data/a.meta", set);
        Assert.DoesNotContain(set, p => p.StartsWith("http"));
        Assert.Equal(new[] { "platform:/data/levels/w17.rpf", "platform:/data/levels/w17", "w17.rpf" },
            NamesStep.PathNames("platform:/data/levels/w17.rpf").ToArray());
    }

    [Fact]
    public void FileCStrings_NeedsNulOnBothSides()
    {
        var dir = TempDir();
        try
        {
            var path = Path.Combine(dir, "blob.bin");
            File.WriteAllBytes(path, Encoding.ASCII.GetBytes("xx\0diffuse_tex\0AB\0BumpSampler\0ABCDEF\0tail_word"));
            var set = new HashSet<string>();
            NamesStep.FileCStrings(path, set);
            Assert.Equal(new[] { "BumpSampler", "diffuse_tex" }, set.OrderBy(s => s, StringComparer.Ordinal).ToArray());
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Register_MalformedNamesJson_DoesNotThrow()
    {
        var dir = TempDir();
        var old = Environment.GetEnvironmentVariable(IndexStore.FolderVariable);
        try
        {
            File.WriteAllText(Path.Combine(dir, NamesStep.FileName), "{\"names\":{\"0000000a\":[[1,");
            Environment.SetEnvironmentVariable(IndexStore.FolderVariable, dir);
            new NamesIntegration { DumpsDir = null, CachePath = Path.Combine(dir, "names.local.json") }.Register(null);
            Assert.Null(NamesIntegration.LoadedFrom);
        }
        finally
        {
            Environment.SetEnvironmentVariable(IndexStore.FolderVariable, old);
            // restore the normal dictionary for later tests
            new NamesIntegration { DumpsDir = TestEnv.DumpsDir }.Register(null);
            Directory.Delete(dir, true);
        }
    }

    static Dictionary<string, List<(string Name, string Source)>> Read(string path, string prop)
    {
        using var doc = JsonDocument.Parse(File.ReadAllBytes(path));
        var map = new Dictionary<string, List<(string, string)>>();
        foreach (var p in doc.RootElement.GetProperty(prop).EnumerateObject())
            map[p.Name] = p.Value.EnumerateArray().Select(x => (x[0].GetString()!, x[1].GetString()!)).ToList();
        return map;
    }

    /// <summary>
    /// Builds names.json from the real common.rpf index (Vanta's index folder, or a fresh one in a temp folder) and
    /// compares it with a names.json from an imported dumps folder (SIXNG_DUMPS).
    /// </summary>
    [SkippableFact]
    public void Build_MatchesImportedReference()
    {
        TestEnv.RequireGame();
        TestEnv.RequireDumps();
        var reference = Path.Combine(TestEnv.DumpsDir, NamesStep.FileName);
        Skip.IfNot(File.Exists(reference), "No names.json in the dumps folder.");
        var dir = TempDir();
        try
        {
            string game = TestEnv.GameDir;
            var indexFolder = IndexStore.IsCurrent(game, "common.rpf") ? IndexStore.Folder : dir;
            if (indexFolder == dir) IndexStore.Build(game, "common.rpf", null, CancellationToken.None, dir);
            var ix = ArchiveIndex.Load(IndexStore.IndexPath("common.rpf", indexFolder));
            var outPath = Path.Combine(dir, NamesStep.FileName);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var r = NamesStep.Build(ix, Path.Combine(game, "common.rpf"), Path.Combine(game, "shaders.rpf"), outPath);
            _out.WriteLine($"built in {sw.Elapsed.TotalSeconds:F1} s: {r}");

            // the file reads back through the dictionary
            var dict = NameDictionary.Load(outPath);
            Assert.Equal(r.Hashes, dict.NameCount);
            Assert.Equal(r.ExactHashes, dict.ExactCount);

            foreach (var prop in new[] { "names", "exact" })
            {
                var mine = Read(outPath, prop);
                var theirs = Read(reference, prop);
                int both = theirs.Keys.Count(mine.ContainsKey);
                double overlap = theirs.Count == 0 ? 1 : (double)both / theirs.Count;
                int sameFirst = theirs.Count(kv => mine.TryGetValue(kv.Key, out var m) && m.SequenceEqual(kv.Value));
                var srcMine = mine.Values.SelectMany(v => v).GroupBy(x => x.Source).ToDictionary(g => g.Key, g => g.Count());
                var srcTheirs = theirs.Values.SelectMany(v => v).GroupBy(x => x.Source).ToDictionary(g => g.Key, g => g.Count());
                _out.WriteLine($"{prop}: mine {mine.Count:N0}, reference {theirs.Count:N0}, shared {both:N0} ({overlap:P2}), " +
                    $"identical name lists {sameFirst:N0}, only mine {mine.Keys.Count(k => !theirs.ContainsKey(k)):N0}");
                _out.WriteLine($"  sources mine: {string.Join(", ", srcMine.OrderBy(k => k.Key).Select(k => $"{k.Key} {k.Value:N0}"))}");
                _out.WriteLine($"  sources reference: {string.Join(", ", srcTheirs.OrderBy(k => k.Key).Select(k => $"{k.Key} {k.Value:N0}"))}");
                foreach (var miss in theirs.Where(kv => !mine.ContainsKey(kv.Key)).Take(10))
                    _out.WriteLine($"  missing {miss.Key}: {string.Join("; ", miss.Value)}");
                Assert.True(overlap >= 0.99, $"{prop}: only {overlap:P2} of the reference hashes");
            }
        }
        finally { Directory.Delete(dir, true); }
    }
}
