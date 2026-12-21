#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Nodes;
using Vanta.Games.GTA6.Integration.Tests.Text;
using Vanta.Games.GTA6.Integration.Tests.Timecycle;
using Vanta.Games.GTA6.Integration.Timecycle;
using Vanta.Games.GTA6.Integration.Toc;
using Vanta.Games.GTA6.Integration.Water;
using Xunit;
using Xunit.Abstractions;

namespace Vanta.Games.GTA6.Integration.Tests.Water;

/// <summary>
/// Feature World/Water (leitor de grade e posicionamento por celulas, sem pixels) contra o SixNG (9a248114, `sixng water`).
/// Referencias pequenas em Data\; o dump inteiro fica fora do repositorio (variavel WATER_DUMP, ou a mesma chave em TestEnv.local.json).
/// </summary>
[Trait("Category", "World")]
public class WaterTests
{
    readonly ITestOutputHelper _out;
    public WaterTests(ITestOutputHelper o) => _out = o;

    /// <summary>Piso estatistico do posicionamento: o proprio SixNG so garante 98,6% das costuras da nevoa (water.rs, cabecalho).</summary>
    const double PlacementFloor = 0.98;

    static string DataDir([CallerFilePath] string p = "") => TestEnv.FixtureDir(p);
    static JsonNode Ref(string name) => JsonNode.Parse(File.ReadAllText(Path.Combine(DataDir(), name), Encoding.UTF8))!;
    static string BigDir => TestEnv.Setting("WATER_DUMP");

    const string GridXml = "<GridAtlasInfo><clientSystemName>g</clientSystemName><tileTextureNamePrefix>g-</tileTextureNamePrefix><tileTextureNameSuffix>t</tileTextureNameSuffix><globalFallbackTextureName>t_gfb</globalFallbackTextureName><origin x=\"-5120.0\" y=\"7680.0\" z=\"0.0\" /><width value=\"16384\" /><height value=\"33792\" /><tileSize value=\"512\" /></GridAtlasInfo>";

    static WaterGrid Grid() => WaterGrid.FromNode(XmlReaderLite.Parse(GridXml)!)!;

    // ---- sem jogo: portados de water.rs:1256-1330 ----

    [Fact]
    public void GridGeometry()
    {
        var g = Grid();
        Assert.Equal((32, 66, 2112), (g.Cols, g.Rows, g.Cells));
        Assert.Equal(new[] { -13312f, -9216f, 3072f, 24576f }, g.WorldBox());
        // a celula 0 e o canto noroeste, a 33 fica uma linha ao sul e uma coluna a leste
        Assert.Equal(new[] { -13312f, 24064f, -12800f, 24576f }, g.CellBox(0));
        Assert.Equal(new[] { -12800f, 23552f, -12288f, 24064f }, g.CellBox(33));
        Assert.Equal(33, g.CellAt(-12500f, 23600f));
        Assert.Null(g.CellAt(3072.5f, 0f));
        Assert.Null(WaterGrid.FromNode(XmlReaderLite.Parse("<Other/>")!));
        Assert.Null(WaterGrid.FromNode(XmlReaderLite.Parse(GridXml.Replace("<tileSize value=\"512\" />", "<tileSize value=\"0\" />"))!));
    }

    [Fact]
    public void DecimalStringOrder()
    {
        var o = WaterGrid.StringOrder(2112);
        Assert.Equal(new[] { 0, 1, 10, 100, 1000, 1001 }, o.Take(6).ToArray());
        Assert.Equal(212, o[Array.IndexOf(o, 2111) + 1]);
        Assert.Equal(999, o[^1]);
    }

    [Fact]
    public void ShoreChannelB()
    {
        Assert.Equal((0, false, 0f), WaterMath.ShoreB(0));
        Assert.Equal((1, false, 1f), WaterMath.ShoreB(64 + 63));
        Assert.Equal((3, false, 1f), WaterMath.ShoreB(192 + 31));
        Assert.Equal((3, true, 0f), WaterMath.ShoreB(192 + 32));
    }

    [Fact]
    public void HeightScale()
    {
        Assert.Equal(0f, WaterMath.HeightM(0.5f));
        Assert.Equal(-300f, WaterMath.HeightM(0.3125f));
        Assert.True(MathF.Abs(WaterMath.HeightM(0.5011f) - 1.76f) < 1e-3f);
    }

    [Fact]
    public void WaterKeysOnly()
    {
        var cyc = "<timecycle_keyframe_data><cycle name=\"Sunny\"><region name=\"GLOBAL\"><water_ocean_fetch>100.0</water_ocean_fetch><fog_density>0.1</fog_density></region></cycle></timecycle_keyframe_data>";
        var mods = "<timecycle_modifier_data><modifier name=\"a\"><water_ocean_fetch>200.0 0.0</water_ocean_fetch></modifier><modifier name=\"b\"><fog_density>1.0 0.0</fog_density></modifier></timecycle_modifier_data>";
        var d = TimecycleDecoder.Decode(new[] { ("common.rpf@1000", Encoding.UTF8.GetBytes(mods)), ("common.rpf@2000", Encoding.UTF8.GetBytes(cyc)) });
        var k = WaterData.TimecycleKeys(d);
        Assert.Null(TimecycleTests.Diff(k["cycles"]![0]!["regions"]!["GLOBAL"], JsonNode.Parse("{\"water_ocean_fetch\":[100.0]}")));
        Assert.Single(k["modifiers"]!.AsArray());
        Assert.Equal(new[] { "water_ocean_fetch" }, k["variables"]!.AsArray().Select(x => (string)x!).ToArray());
    }

    [Fact]
    public void XmlDocs_FindGridsAndSettings_InPastedDocuments()
    {
        var a = "<?xml version=\"1.0\"?>" + GridXml + "<?xml version=\"1.0\"?><PatchConstants><NoWashDistanceOffset value=\"0.4\"/></PatchConstants>";
        var docs = WaterData.XmlDocs(new[] { ("common.rpf@1b4000", Encoding.UTF8.GetBytes(a)) });
        Assert.Equal(new[] { "common.rpf@1b4000", "common.rpf@1b4000#1" }, docs.Select(d => d.Source).ToArray());
        var w = WaterData.FromDocs(docs);
        Assert.Single(w.Grids);
        Assert.Equal("common.rpf@1b4000", w.Grids[0].Source);
        Assert.Equal("PatchConstants", w.Settings.Single().Root);
        Assert.Equal(0.4, (double)w.Settings[0].Json!["NoWashDistanceOffset"]!, 6);
    }

    [Fact]
    public void Monotone_DetectsOutOfOrderTiles()
    {
        var g = Grid();
        // "1000" < "1001" < "800" na ordem de string
        Assert.True(WaterData.IsMonotoneInStringOrder(g, new[] { new WaterTile(0, "a", 1000), new WaterTile(1, "b", 1001), new WaterTile(2, "c", 800) }));
        Assert.False(WaterData.IsMonotoneInStringOrder(g, new[] { new WaterTile(0, "a", 800), new WaterTile(1, "b", 1000) }));
        Assert.True(WaterData.IsMonotoneInStringOrder(g, new[] { new WaterTile(0, "a", 1000), new WaterTile(1, "x", null), new WaterTile(2, "c", 1001) }));
    }

    // ---- posicionamento por celulas contra o SixNG (referencia commitada, sem jogo) ----

    static List<WaterTile> Layer(string key) => WaterData.ParseTiles(new JsonArray(Ref("placement_ref.json")[key]!.AsArray().Select(t =>
        (JsonNode?)new JsonObject { ["stored_index"] = (long)t![0]!, ["entry"] = (string)t[1]!, ["cell"] = t[2] == null ? null : (long)t[2]! }).ToArray()));

    /// <summary>Nevoa: 1.312 tiles, estaticos na faixa de celulas 800..2111; o tile i vai para a i-esima celula da faixa em ordem de string.</summary>
    [SkippableTheory]
    [InlineData("fog_scattering")]
    [InlineData("fog_extinction")]
    public void FogPlacement_StringOrderRule_AgreesWithSixng(string layer)
    {
        var g = Grid();
        var tiles = Layer(layer).OrderBy(t => t.StoredIndex).ToList();
        var run = WaterData.StringOrderRun(g, 800, 2111);
        Assert.Equal(1312, run.Length);
        var placed = tiles.Where(t => t.Cell != null).ToList();
        Assert.Equal(1312, placed.Count);
        Assert.Single(tiles, t => t.Cell == null);                  // o tile guardado por ultimo (nome com sufixo tblux-) fica sem celula
        Assert.Equal(1312, tiles.First(t => t.Cell == null).StoredIndex);
        int agree = placed.Count(t => run[t.StoredIndex] == t.Cell);
        double frac = (double)agree / placed.Count;
        _out.WriteLine($"{layer}: {agree}/{placed.Count} tiles na celula da regra ({frac:P2})");
        Assert.True(frac >= PlacementFloor, $"{frac:P2} < {PlacementFloor:P0}");
        Assert.True(WaterData.IsMonotoneInStringOrder(g, tiles));
    }

    [SkippableTheory]
    [InlineData("fog_scattering", 1313)]
    [InlineData("fog_extinction", 1313)]
    [InlineData("height", 738)]
    [InlineData("shore", 268)]
    public void Placement_CountsAndMonotone(string layer, int tiles)
    {
        var t = Layer(layer);
        Assert.Equal(tiles, t.Count);
        Assert.Equal(t.Count, t.Select(x => x.Entry).Distinct().Count());
        var g = Grid();
        Assert.True(WaterData.IsMonotoneInStringOrder(g, t), "ordem guardada x ordem de string das celulas");
        Assert.All(t.Where(x => x.Cell != null), x => Assert.InRange(x.Cell!.Value, 0, g.Cells - 1));
        Assert.Equal(t.Count(x => x.Cell != null), t.Where(x => x.Cell != null).Select(x => x.Cell).Distinct().Count()); // uma celula por tile
    }

    // ---- com jogo ----

    static (string Archive, TocArchive Toc) Common()
    {
        TestEnv.RequireGame();
        TestEnv.RequireDumps();
        var path = Path.Combine(TestEnv.GameDir, "common.rpf");
        Skip.IfNot(File.Exists(path), "common.rpf ausente");
        var toc = new JsonTocProvider(TestEnv.DumpsDir).Get("common.rpf");
        Skip.If(toc == null, "toc_common.json ausente nos dumps");
        return (path, toc!);
    }

    static WaterData? _data;
    static List<(string, byte[])>? _entries;
    static WaterData Data()
    {
        if (_data != null) return _data;
        _entries = TimecycleTests.CommonXml().Select(x => (x.Id, x.Data)).ToList();
        var w = WaterData.FromDocs(WaterData.XmlDocs(_entries));
        w.Keys = WaterData.TimecycleKeys(TimecycleDecoder.Decode(_entries));
        return _data = w;
    }

    [SkippableFact]
    public void Grids_MatchSixng()
    {
        var w = Data();
        var want = Ref("grids.json").AsArray();
        Assert.Equal(want.Count, w.Grids.Count);   // 4
        foreach (var x in want)
        {
            var g = w.Grid((string)x!["client"]!);
            Assert.NotNull(g);
            Assert.Equal((string)x["tile_prefix"]!, g!.Prefix);
            Assert.Equal((string)x["tile_texture"]!, g.Suffix);
            Assert.Equal((string)x["fallback_texture"]!, g.Fallback);
            Assert.Equal((double)x["origin_centre"]![0]!, g.Origin[0]);
            Assert.Equal((double)x["origin_centre"]![1]!, g.Origin[1]);
            Assert.Equal((double)x["width_m"]!, g.Width);
            Assert.Equal((double)x["height_m"]!, g.Height);
            Assert.Equal((double)x["cell_m"]!, g.Tile);
            Assert.Equal((double)x["stream_radius_m"]!, g.StreamRadius);
            Assert.Equal((int)(long)x["cols"]!, g.Cols);
            Assert.Equal((int)(long)x["rows"]!, g.Rows);
            var b = g.WorldBox();
            Assert.Equal(new[] { (double)x["world_box"]!["min"]![0]!, (double)x["world_box"]!["min"]![1]!, (double)x["world_box"]!["max"]![0]!, (double)x["world_box"]!["max"]![1]! }, b.Select(v => (double)v).ToArray());
        }
    }

    [SkippableFact]
    public void Settings_MatchSixng()
    {
        var w = Data();
        Assert.Equal(5, w.Settings.Count);
        foreach (var (root, file) in new[] { ("OceanSimPresets", "ocean_sim_presets.json"), ("OceanWaveCalmingCurves", "ocean_wave_calming_curves.json"), ("PatchConstants", "patch_constants.json"), ("EnvironmentalWaterDisturbManager", "environmental_water_disturb_manager.json") })
        {
            var mine = w.Settings.Single(s => s.Root == root);
            var diff = TimecycleTests.Diff(mine.Json, Ref(file)["data"], root);
            Assert.True(diff == null, diff);
        }
    }

    [SkippableFact]
    public void TimecycleWaterKeys_MatchSixng()
    {
        var w = Data();
        var r = Ref("timecycle_water_ref.json");
        var k = w.Keys!;
        Assert.Equal(r["variables"]!.AsArray().Select(x => (string)x!).ToArray(), k["variables"]!.AsArray().Select(x => (string)x!).ToArray()); // 71 variaveis
        Assert.Equal((int)(long)r["cycles"]!, k["cycles"]!.AsArray().Count);                                                                      // 27
        Assert.Equal((int)(long)r["modifiers"]!, k["modifiers"]!.AsArray().Count);                                                                // 302
        Assert.Equal(r["cycleNames"]!.AsArray().Select(x => (string)x!).ToArray(), k["cycles"]!.AsArray().Select(x => (string)x!["name"]!).ToArray());
        Assert.Equal(r["modifierNames"]!.AsArray().Select(x => (string)x!).ToArray(), k["modifiers"]!.AsArray().Select(x => (string)x!["name"]!).ToArray());
        Assert.Null(TimecycleTests.Diff(k["cycles"]![0], r["firstCycle"], "cycle0"));
        Assert.Null(TimecycleTests.Diff(k["modifiers"]![0], r["firstModifier"], "mod0"));
        Assert.Equal(((JsonArray)r["hours"]!).Count, k["hours"]!.AsArray().Count);
    }

    /// <summary>Todas as celulas das quatro grades: a caixa de cada celula do SixNG (fog/cells.json, 2.112 celulas) sai igual de CellBox e CellAt devolve a celula.</summary>
    [SkippableFact]
    public void AllCells_BoxesMatchSixngDump()
    {
        var p = Path.Combine(BigDir, "fog", "cells.json");
        Skip.IfNot(File.Exists(p), $"dump grande ausente em {BigDir} (WATER_DUMP)");
        var g = Data().Grid("waterfogatlas")!;
        var cells = JsonNode.Parse(File.ReadAllText(p))!["cells"]!.AsArray();
        Assert.Equal(g.Cells, cells.Count);
        foreach (var c in cells)
        {
            int n = (int)(long)c!["cell"]!;
            var want = c["world_box"]!.AsArray().Select(x => (float)x!).ToArray();
            Assert.Equal(want, g.CellBox(n));
            Assert.Equal((int)(long)c["col"]!, g.ColRow(n).Col);
            Assert.Equal((int)(long)c["row"]!, g.ColRow(n).Row);
            Assert.Equal(n, g.CellAt((want[0] + want[2]) / 2, (want[1] + want[3]) / 2));
        }
        _out.WriteLine($"{cells.Count} celulas iguais ao SixNG");
    }

    /// <summary>Ajustes de costa (2,5 MB) e as chaves de agua inteiras contra o dump em E:.</summary>
    [SkippableFact]
    public void BigDumps_ShoreSettingsAndWaterKeys()
    {
        var dir = BigDir;
        var sp = Path.Combine(dir, "settings", "shore_wave_placement_data.json");
        var tp = Path.Combine(dir, "timecycle_water.json");
        Skip.IfNot(File.Exists(sp) && File.Exists(tp), $"dump grande ausente em {dir} (WATER_DUMP)");
        var w = Data();
        var d1 = TimecycleTests.Diff(w.Settings.Single(s => s.Root == "ShoreWavePlacementData").Json, JsonNode.Parse(File.ReadAllText(sp))!["data"], "ShoreWavePlacementData");
        Assert.True(d1 == null, d1);
        var d2 = TimecycleTests.Diff(w.Keys, JsonNode.Parse(File.ReadAllText(tp)), "timecycle_water");
        Assert.True(d2 == null, d2);
    }

    /// <summary>Os dicionarios de tile do SixNG existem como recursos do TOC (textures.rpf: nevoa; levels.rpf: altura e costa).</summary>
    [SkippableFact]
    public void TileEntries_ExistInToc()
    {
        TestEnv.RequireGame();
        TestEnv.RequireDumps();
        var prov = new JsonTocProvider(TestEnv.DumpsDir);
        int total = 0;
        foreach (var (arc, layers) in new[] { ("textures.rpf", new[] { "fog_scattering", "fog_extinction" }), ("levels.rpf", new[] { "height", "shore" }) })
        {
            if (arc == "levels.rpf" && Environment.GetEnvironmentVariable("WATER_LEVELS_TOC") != "1") continue; // toc_levels.json tem 250 MB
            var toc = prov.Get(arc);
            Skip.If(toc == null, $"toc_{arc} ausente");
            var offs = toc!.Tables.SelectMany(t => t.Entries.Where(e => e.ResourceType != null).Select(e => (long)(t.Base + e.Offset) + 0x10)).ToHashSet();
            foreach (var l in layers)
                foreach (var t in Layer(l))
                {
                    long off = Convert.ToInt64(t.Entry[(t.Entry.IndexOf('@') + 1)..], 16);
                    Assert.True(offs.Contains(off), $"{t.Entry} ({l}) nao esta no TOC de {arc}");
                    total++;
                }
        }
        _out.WriteLine($"{total} entradas de tile achadas no TOC");
    }

    /// <summary>The whole-world MHIU height map of common.rpf is found from the archive index (no dumps folder).</summary>
    [SkippableFact]
    public void WaterMask_MhiuFromArchiveIndex()
    {
        TestEnv.RequireGame();
        var common = Path.Combine(TestEnv.GameDir, "common.rpf");
        Skip.If(Vanta.Games.GTA6.Integration.Index.ArchiveIndexes.Get("common.rpf", common) == null, "No archive index of common.rpf");
        var patches = Gta6WaterMaskBuilder.BuildMaskedPatches(null, true, TestEnv.GameDir, null, out var source);
        _out.WriteLine($"{source}: {patches?.Length} patches");
        Assert.Equal("common.rpf MHIU heightmap", source);
        Assert.InRange(patches!.Length, 1, 15000);
    }

    /// <summary>Fiacao: o gerenciador sai de GTA6Game.CreateFileManager e a feature se registra nele.</summary>
    [SkippableFact]
    public void Wiring_CreateFileManager_RegistersWater()
    {
        var m = WorldBoot.Manager();
        var f = new WaterIntegration { DumpsDir = TestEnv.DumpsDir, GameDir = TestEnv.GameDir };
        f.Register(m);
        Assert.Equal("Water", f.Name);
        var d = f.Load();
        Assert.NotNull(d);
        Assert.Same(d, WaterIntegration.Data);
        Assert.Equal(4, d!.Grids.Count);
        Assert.Equal(5, d.Settings.Count);
        Assert.NotNull(d.Keys);
    }
}
