using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Vanta.Games.GTA6.Integration.Index;
using Vanta.Games.GTA6.Integration.Map;
using Vanta.Games.GTA6.Integration.Map.Build;
using Xunit;
using Xunit.Abstractions;

namespace Vanta.Games.GTA6.Integration.Tests.Map;

/// <summary>
/// The map data built from levels.rpf. The full build takes minutes, so it runs only when VANTA_MAP_BUILD_OUT names an
/// output folder (and the game and a current levels.rpf index exist); the other tests read Vanta's index folder.
/// </summary>
public class MapDataBuildTests
{
    readonly ITestOutputHelper _out;

    public MapDataBuildTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void Step_IsRegisteredForLevels()
    {
        var step = Assert.Single(IndexBuilder.Steps.OfType<MapDataStep>());
        Assert.Equal(new[] { "levels.rpf" }, step.Archives);
        Assert.Equal(Path.Combine("map", "placements", "levels", "index.jsonl"), step.Output);
    }

    [Fact]
    public void MissingTables_ReadAsEmpty()
    {
        var dir = Directory.CreateTempSubdirectory("vanta-map-empty");
        try
        {
            var dump = new MapDump(dir.FullName);
            Assert.Empty(dump.ReadArchetypeLods());
            Assert.Empty(dump.ReadInteriors());
            Assert.Empty(dump.ReadBatches());
            Assert.Empty(dump.ReadLodParents());
        }
        finally { dir.Delete(true); }
    }

    [SkippableFact]
    public void Build_WritesMapData()
    {
        TestEnv.RequireGame();
        string outDir = TestEnv.Setting("VANTA_MAP_BUILD_OUT");
        Skip.If(outDir.Length == 0, "Set VANTA_MAP_BUILD_OUT to an output folder to run the full map build.");
        string folder = IndexStore.Folder;
        Skip.IfNot(IndexStore.IsCurrent(TestEnv.GameDir, "levels.rpf", folder), "levels.rpf index not built yet.");
        Directory.CreateDirectory(outDir);
        var sw = Stopwatch.StartNew();
        var ix = ArchiveIndex.Load(IndexStore.IndexPath("levels.rpf", folder));
        _out.WriteLine($"index load {sw.Elapsed.TotalSeconds:F1}s");
        MapDataStep.Build(ix, Path.Combine(TestEnv.GameDir, "levels.rpf"), outDir, null, CancellationToken.None);
        _out.WriteLine($"build {sw.Elapsed.TotalSeconds:F1}s: {MapDataStep.LastSummary}");

        var dump = new MapDump(Path.Combine(outDir, "map"));
        var index = dump.ReadIndex();
        Assert.True(index.Count > 1000);
        Assert.NotNull(dump.ReadMapFile(index[0].Id));
        Assert.True(dump.ReadSectorGrid().Cells.Count > 1000);
        Assert.True(dump.ReadArchetypeLods().Count > 1000);
    }

    /// <summary>Vanta's built map data, when present, has the numbers of the game's map files.</summary>
    [SkippableFact]
    public void BuiltData_MatchesKnownCounts()
    {
        string dir = MapTestData.VantaMapDir();
        Skip.If(dir == null, "No map data in Vanta's index folder.");
        var dump = new MapDump(dir);
        var grid = dump.ReadSectorGrid();
        Assert.Equal(60f, grid.CellM);
        Assert.Equal(26212, grid.CellCount);
        Assert.Equal((-200, -140, 79, 172), (grid.MinX, grid.MinY, grid.MaxX, grid.MaxY));
        var index = dump.ReadIndex();
        Assert.True(index.Count > 30000);
        Assert.Contains(index, i => i.Space == MapSpace.Interior);
    }
}

/// <summary>Where the map tests find map data: Vanta's index folder first, then the dumps folder.</summary>
public static class MapTestData
{
    public static string VantaMapDir()
    {
        var dir = Path.Combine(IndexStore.Folder, "map");
        return File.Exists(Path.Combine(dir, "placements", "levels", "index.jsonl")) ? dir : null;
    }

    /// <summary>The map folder to test against, or "" when there is none.</summary>
    public static string MapDir() => MapIntegration.FindMapDir(TestEnv.DumpsDir) ?? "";
}
