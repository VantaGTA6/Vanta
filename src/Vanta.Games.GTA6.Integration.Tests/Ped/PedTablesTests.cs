using System;
using System.IO;
using System.Linq;
using System.Threading;
using Vanta.Games.GTA6.Integration.Index;
using Vanta.Games.GTA6.Integration.Ped;
using Xunit;
using Xunit.Abstractions;

namespace Vanta.Games.GTA6.Integration.Tests.Ped;

/// <summary>
/// The ped tables built from Vanta's own packs.rpf index. <c>PedTables_Build</c> builds them (minutes) only when
/// VANTA_PED_TABLES_BUILD=1, into VANTA_PED_TABLES_OUT or a temp folder; the other tests read the tables from the index
/// search folders and skip without them.
/// </summary>
public class PedTablesTests
{
    readonly ITestOutputHelper _out;
    public PedTablesTests(ITestOutputHelper o) => _out = o;

    [SkippableFact]
    public void PedTables_Build()
    {
        TestEnv.RequireGame();
        Skip.IfNot(TestEnv.Setting("VANTA_PED_TABLES_BUILD") == "1", "set VANTA_PED_TABLES_BUILD=1 to build the ped tables");
        var src = IndexStore.IndexPath("packs.rpf");
        Skip.IfNot(File.Exists(src) && IndexStore.IsCurrent(TestEnv.GameDir, "packs.rpf"), "packs.rpf is not indexed by Vanta");
        var folder = TestEnv.Setting("VANTA_PED_TABLES_OUT") is { Length: > 0 } o ? o : Path.Combine(Path.GetTempPath(), "vanta_ped_tables");
        Directory.CreateDirectory(folder);
        var dst = IndexStore.IndexPath("packs.rpf", folder);
        if (!string.Equals(Path.GetFullPath(src), Path.GetFullPath(dst), StringComparison.OrdinalIgnoreCase)
            && (!File.Exists(dst) || File.GetLastWriteTimeUtc(dst) < File.GetLastWriteTimeUtc(src)))
            File.Copy(src, dst, true);
        IndexBuilder.Build(TestEnv.GameDir, null, l => _out.WriteLine(l), CancellationToken.None, folder, Array.Empty<string>());
        foreach (var s in PedTables.Steps) Assert.True(IndexBuilder.StepCurrent(s, TestEnv.GameDir, folder), s.Name);
        var models = PedLook.LoadModels(Path.Combine(folder, "ped_models.json"));
        _out.WriteLine($"models {models.Count}, outfits {models.Values.Sum(r => r.Outfits.Count)}");
        Assert.True(models.Count > 2000);
        var tu = TexUsers.Load(Path.Combine(folder, "texture_users.jsonl.gz"));
        _out.WriteLine($"texture users: {tu.Models.Count} models, {tu.Materials.Count} materials");
        Assert.True(tu.Models.Count > 10000);
        var ad = AssetDrawables.Load(Path.Combine(folder, "asset_drawables.json"));
        _out.WriteLine($"asset drawables: {ad.ByGuid.Count} guids");
        Assert.True(ad.ByGuid.Count > 1000);
    }

    [SkippableFact]
    public void PedTables_LuciaLookFromVantaIndex()
    {
        TestEnv.RequireGame();
        var ped = new PedIntegration { GameDir = TestEnv.GameDir, DumpsDir = null };
        Skip.If(ped.IndexFile("ped_models.json") is null || ped.IndexFile("packs.json") is null || ped.IndexFile("data.json") is null, "ped tables not built");
        var look = ped.LoadLook("player_story000_00");
        _out.WriteLine($"{look.Outfits.Count} outfits; first: {look.Outfits[0].Label} ({look.Outfits[0].Parts.Count} parts)");
        Assert.True(look.Outfits.Count >= 10);
        Assert.Contains(look.Outfits[0].Parts, p => p.Slot == "head");
        Assert.True(look.Outfits.Count(o => o.Parts.Any(p => p.Slot is "top" or "outer" or "full")) >= 5);
    }
}
