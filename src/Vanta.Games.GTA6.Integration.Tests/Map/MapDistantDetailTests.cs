using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Map;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Map;

/// <summary>From a simplified model seen from afar to the object it stands for. Authored fixtures, no game installation.</summary>
public sealed class MapDistantDetailTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("vanta-distant-").FullName;
    private readonly MapDump _dump;

    public MapDistantDetailTests()
    {
        _dump = new MapDump(_root, "fixture");
        Directory.CreateDirectory(Path.GetDirectoryName(_dump.IndexPath)!);
        Directory.CreateDirectory(Path.GetDirectoryName(_dump.SectorGridPath)!);
        File.WriteAllText(_dump.SectorGridPath, """{"cell_m":60}""");
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private static string Entity(string name, string level, int children, string parentMap = null, int parentIndex = 0) =>
        $$"""{"archetype":1,"name":"{{name}}","model_id":"fixture.rpf@m#{{name}}","position":[1000,10,0],"rotation":[0,0,0,1],"rotation_world":[0,0,0,1],"scale_xy":1,"scale_z":1,"lod":{"level":"{{level}}","num_children":{{children}},"effective_lod_dist":100"""
        + (parentMap == null ? "}}" : $$""","parent":{"kind":"entity","map":"{{parentMap}}","parent_index":{{parentIndex}},"confidence":"high"}""" + "}}");

    private MapFile Write(string id, params string[] entities)
    {
        File.AppendAllText(_dump.IndexPath, $$"""{"id":"{{id}}","entities":{{entities.Length}},"bbox":[[1000,10,0],[1000,10,0]],"space":"world"}""" + "\n");
        File.WriteAllText(_dump.PlacementPath(id), $$"""{"id":"{{id}}","space":"world","entities":[{{string.Join(",", entities)}}]}""");
        return _dump.ReadMapFile(id);
    }

    [Fact]
    public void TheChainEndsAtTheOnlyObject()
    {
        Write("fixture.rpf@1", Entity("other", "HD", 0), Entity("house", "HD", 0, "fixture.rpf@2", 1));
        var lod = Write("fixture.rpf@2", Entity("other_lod", "LOD", 1), Entity("house_lod", "LOD", 1, "fixture.rpf@3"));
        var slod = Write("fixture.rpf@3", Entity("house_slod", "SLOD1", 1));
        // The camera is at the other end of the map: no file near the house is loaded.
        var streamer = new MapStreamer(_dump) { RadiusCells = 0 };
        streamer.Update(new Vector3(-5000, -5000, 0));
        Assert.DoesNotContain(streamer.Files, file => file.Id == "fixture.rpf@1");

        foreach (var (file, index) in new[] { (lod, 1), (slod, 0) })
        {
            var found = streamer.FindDetail(file, index);
            Assert.NotNull(found);
            Assert.Equal("house", found.Value.File.Entities[found.Value.Index].Name);
            Assert.Equal(("fixture.rpf@1", 1), (found.Value.File.Id, found.Value.Index));
        }
    }

    [Fact]
    public void SeveralObjectsOrNoneGiveNothing()
    {
        Write("fixture.rpf@1", Entity("a", "HD", 0, "fixture.rpf@2"), Entity("b", "HD", 0, "fixture.rpf@2"));
        var lods = Write("fixture.rpf@2", Entity("block_lod", "LOD", 1), Entity("lonely_lod", "LOD", 1));
        var streamer = new MapStreamer(_dump);
        Assert.Null(streamer.FindDetail(lods, 0));
        Assert.Null(streamer.FindDetail(lods, 1));
    }

    [Theory]
    [InlineData("HD", 0, DistantModel.None)]
    [InlineData("ORPHAN_HD", 0, DistantModel.None)]
    [InlineData("LOD", 1, DistantModel.OneObject)]
    [InlineData("LOD", 0, DistantModel.OneObject)]
    [InlineData("LOD", 4, DistantModel.ManyObjects)]
    [InlineData("SLOD1", 1, DistantModel.OneObject)]
    [InlineData("SLOD1", 0, DistantModel.ManyObjects)]
    [InlineData("SLOD3", 7, DistantModel.ManyObjects)]
    public void SimplifiedModelsAreToldApart(string level, int children, DistantModel expected) =>
        Assert.Equal(expected, MapStreamer.GetDistantModel(new EntityLod { Level = level, NumChildren = children }));
}
