using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Vanta.Games.GTA6.Integration.Index;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.Integration.Ped;
using Vanta.Games.GTA6.Integration.Tests;
using Xunit;
using Xunit.Abstractions;

namespace Vanta.Games.GTA6.Integration.Tests.Ped;

public class HairLinkerTests
{
    readonly ITestOutputHelper _out;
    public HairLinkerTests(ITestOutputHelper o) => _out = o;

    static HairLinker.GroomHead G(long off, int strands, float z, uint bone = 1) => new(off, strands, new Vector3(-0.1f, -0.1f, z), new Vector3(0.1f, 0.1f, z + 0.2f), new[] { bone });

    [Fact]
    public void Pieces_AreLodRunsOfOneBoxAndBones()
    {
        var p = HairLinker.Pieces(new[] { G(5, 90, 0.5f), G(1, 100, 0.5f), G(2, 60, 0.5f), G(3, 40, 0.51f), G(4, 30, 0.51f, 2), G(6, 50, 0.5f) });
        Assert.Equal(new long[] { 1, 3, 4, 5 }, p.Select(x => x.First.Off).ToArray());
        Assert.Equal(new[] { 2, 1, 1, 2 }, p.Select(x => x.Lods).ToArray());
    }

    [Theory]
    [InlineData("hairlob_fr1_018_straight_l08_non_sm_n", "hair")]
    [InlineData("cs_andres_beardgoatee_mr1_000_wavy_l02_m", "beard")]
    [InlineData("chingoatee_mr1_000_wavy_l05_m", "beard")]
    [InlineData("chesthairfull_mr1_002_straight_thick", "chesthair")]
    [InlineData("crm_pig_yorkshireamerican_m_00_fur_body_dirt_00", "animal")]
    [InlineData("hatcapcasual_mr1_000_regular_ws02", "other")]
    public void PartOf_ReadsTheWordBeforeTheFit(string name, string part) => Assert.Equal(part, HairLinker.PartOf(name));

    [Fact]
    public void Place_FollowsNameOrder_AndLeavesOutWhatIsNotThere()
    {
        var names = new[] { "hairbob_fr1_000_wavy_l05_non_sm_n_full", "hairbob_fr1_001_wavy_l05_non_sm_n_full", "hatcapcasual_mr1_000_regular_ws02_full" };
        ulong Id(string n) => NameHash.AssetId(n);
        string b0 = names[0][..^5], b1 = names[1][..^5];
        var table = new Dictionary<ulong, ulong[]>
        {
            [Id(names[0])] = new[] { Id(b0 + "_fringe"), Id(b0 + "_base") },
            [Id(names[1])] = new[] { Id(b1 + "_top"), Id(b1 + "_base"), Id(b0 + "_fringe") },
            [Id(names[2])] = new[] { 77UL },
        };
        var slots = HairLinker.Slots(table, names.ToDictionary(Id, n => n));
        Assert.Equal(new[] { "base", "fringe" }, slots[0].Named.Select(x => x.Word).ToArray());
        var pieces = HairLinker.Pieces(new[] { G(10, 100, 0.5f), G(20, 200, 0.51f), G(30, 100, 0.5f), G(40, 90, 0.52f) });
        var at = HairLinker.Place(slots, pieces);
        Assert.Equal(new[] { 0, 1, 2, 3 }, new[] { b0 + "_base", b0 + "_fringe", b1 + "_base", b1 + "_top" }.Select(n => at[Id(n)]).ToArray());
        Assert.False(at.ContainsKey(77));
    }

    [Theory]
    [InlineData("3 4", "3 4", "3 4")] // where they were said to be
    [InlineData("3 4", "8 9", "8 9")]
    [InlineData("3 4", "8 9 10", "8 9 10")] // and the piece beside them, which the names had missed
    [InlineData("3 4", "8 9 10 11 12 13", "8 9")] // too many for one animal: its kin have the same skin
    [InlineData("3 5", "1 3", "1 3")]
    [InlineData("3 4", "", null)]
    public void Around_FindsTheGroomsOfTheSkin(string deduced, string fits, string near)
    {
        static List<long> Of(string s) => s.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(long.Parse).ToList();
        var links = new HairLinks();
        links.Animals.AddRange(Enumerable.Range(0, 20).Select(i => (long)i));
        Assert.Equal(near == null ? null : Of(near), links.Around(Of(deduced), Of(fits).Contains));
    }

    [SkippableFact]
    public void Build_AgreesWithTheReferenceOnMostHair()
    {
        TestEnv.RequireGame();
        var idx = IndexStore.FindDir(TestEnv.DumpsDir, "packs.json");
        Skip.If(idx == null, "archive index not built");
        var time = System.Diagnostics.Stopwatch.StartNew();
        var got = HairLinker.Build(new IndexContext { GameDir = TestEnv.GameDir, Folder = idx }, ArchiveIndex.Load(Path.Combine(idx!, "packs.json")));
        _out.WriteLine($"{time.Elapsed.TotalSeconds:0.0} s, {got?.ByGuid.Count} assets");
        Assert.NotNull(got);
        Assert.False(got!.Exact);
        string? refPath = null;
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null && refPath is null; d = d.Parent)
            if (Path.Combine(d.FullName, "tools", "SixNG", "work", "index", "hair_links.json") is var f && File.Exists(f)) refPath = f;
        Skip.If(refPath is null, "no reference table");
        var want = HairLinks.Load(refPath!);
        Skip.IfNot(want.Exact, "the reference table is a deduction too");
        var both = want.ByGuid.Where(w => got.ByGuid.ContainsKey(w.Key)).Select(w => (Part: got.ByGuid[w.Key][0].Part,
            Same: got.ByGuid[w.Key][0].Grooms.ToHashSet().SetEquals(w.Value[0].Grooms.Concat(w.Value[0].Shared)))).ToList();
        foreach (var g in both.GroupBy(b => b.Part)) _out.WriteLine($"{g.Key}: {g.Count(b => b.Same)} of {g.Count()}");
        var hair = both.Where(b => b.Part == "hair").ToList();
        Assert.True(hair.Count(b => b.Same) >= 0.9 * hair.Count, $"{hair.Count(b => b.Same)} of {hair.Count}");
    }
}
