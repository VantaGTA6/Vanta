using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Vanta.Core.Numerics;
using Vanta.Games.GTA6.Integration.Map;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Map;

public sealed class MapBlenderSceneTests : IDisposable
{
    private const string Model = "levels.rpf@35a818010";
    private static readonly MapEditPlacement BaseA = new("levels.rpf@3629e6010#1", Model, "Poste",
        new Vector3(100f, 200f, 10f), Quaternion.Identity, Vector3.One, false);
    private static readonly MapEditPlacement BaseB = new("levels.rpf@3629e6010#2", Model, "Banco",
        new Vector3(105f, 200f, 10f), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 1f), Vector3.One, false);
    private static readonly MapEditPlacement Added = new("new:6da1dc413f0e4955a0a38fff78967e25", Model, "Placa",
        new Vector3(110f, 205f, 11f), Quaternion.Identity, new Vector3(2f, 2f, 2f), false);
    private readonly string _directory = Directory.CreateTempSubdirectory("vanta-blender-scene-").FullName;
    private string ScenePath => Path.Combine(_directory, "area.vanta-blender.json");

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private static Func<string, MapEditPlacement> Project(params MapEditPlacement[] placements)
    {
        var map = placements.ToDictionary(p => p.Key, StringComparer.OrdinalIgnoreCase);
        return key => map.GetValueOrDefault(key);
    }

    private static Func<string> Keys()
    {
        int next = 0;
        return () => $"new:{++next:x32}";
    }

    [Theory]
    [InlineData(0f, 95f, 5f, true)]   // the far end of a 100 m wall, turned to run along Y and doubled in height
    [InlineData(95f, 0f, 5f, false)]  // where the wall would be without its rotation
    [InlineData(0f, 0f, 27f, true)]   // 7 m above the 20 m top
    [InlineData(0f, 0f, 31f, false)]
    public void ALargeModelCountsByTheSpaceItTakes(float x, float y, float z, bool expected)
    {
        var wall = new MapEditPlacement("levels.rpf@1#0", Model, "Muro", new Vector3(1000f, 2000f, 50f),
            Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2f), new Vector3(1f, 1f, 2f), false);
        var box = new BoundingBox(new Vector3(0f, -1f, 0f), new Vector3(100f, 1f, 10f));
        Assert.Equal(expected, MapBlenderScene.Touches(wall, box, wall.Position + new Vector3(x, y, z), 10f));
    }

    /// <summary>Simulates the Blender add-on: read the export, edit the placements array, write it back.</summary>
    private JsonObject ReadExport() => JsonNode.Parse(File.ReadAllText(ScenePath))!.AsObject();

    private MapBlenderSceneDocument WriteBack(JsonObject root)
    {
        root["generator"] = "Blender";
        File.WriteAllText(ScenePath, root.ToJsonString());
        return MapBlenderScene.Read(ScenePath);
    }

    private static JsonObject Entry(string key, string model, Vector3 p, Quaternion q, Vector3 s, string name = "obj") => new()
    {
        ["key"] = key, ["modelId"] = model, ["name"] = name,
        ["position"] = new JsonArray(p.X, p.Y, p.Z),
        ["rotation"] = new JsonArray(q.X, q.Y, q.Z, q.W),
        ["scale"] = new JsonArray(s.X, s.Y, s.Z),
    };

    [Fact]
    public void Export_WritesScopeOriginAndPlacements()
    {
        MapBlenderScene.Write(ScenePath, @"C:\somewhere\meu.vanta-map.json", new Vector3(105f, 200f, 10f), [BaseA, BaseB, Added]);

        var root = ReadExport();
        Assert.Equal(MapBlenderScene.Format, (string)root["format"]);
        Assert.Equal(1, (int)root["version"]);
        Assert.Equal("meu.vanta-map.json", (string)root["project"]); // file name only, no machine path
        Assert.Equal(3, root["scope"]!.AsArray().Count);
        Assert.Equal(3, root["placements"]!.AsArray().Count);
        Assert.Equal(BaseB.Rotation.W, (float)root["placements"]![1]!["rotation"]![3]!, 5); // x, y, z, w order
        var document = MapBlenderScene.Read(ScenePath);
        Assert.Empty(document.Warnings);
        Assert.Equal(new Vector3(105f, 200f, 10f), document.Origin);
        Assert.Equal(BaseB.Rotation, document.Entries[1].Rotation);
    }

    [Fact]
    public void RoundTrip_WithoutEditsHasNoChanges()
    {
        MapBlenderScene.Write(ScenePath, null, Vector3.Zero, [BaseA, BaseB, Added]);
        var diff = MapBlenderScene.Compute(WriteBack(ReadExport()), Project(BaseA, BaseB, Added), Keys());
        Assert.Empty(diff.Changes);
        Assert.Equal(3, diff.Unchanged);
    }

    [Fact]
    public void RoundTrip_DetectsMoveAddDeleteAndDuplicate()
    {
        MapBlenderScene.Write(ScenePath, null, Vector3.Zero, [BaseA, BaseB, Added]);
        var root = ReadExport();
        var placements = root["placements"]!.AsArray();
        // Move A by 2 m, delete B (remove from the array), keep Added, duplicate Added (Blender copies custom props),
        // and add a brand-new object without a key.
        placements[0]!["position"] = new JsonArray(102f, 200f, 10f);
        placements.RemoveAt(1);
        placements.Add(Entry(Added.Key, Model, Added.Position + new Vector3(0f, 5f, 0f), Quaternion.Identity, Added.Scale, "Placa.001"));
        placements.Add(Entry(null, Model, new Vector3(1f, 2f, 3f), Quaternion.Identity, Vector3.One, "Nova"));

        var diff = MapBlenderScene.Compute(WriteBack(root), Project(BaseA, BaseB, Added), Keys());

        Assert.Equal(1, diff.Count(MapSceneChangeKind.Moved));
        Assert.Equal(1, diff.Count(MapSceneChangeKind.Deleted));
        Assert.Equal(2, diff.Count(MapSceneChangeKind.Added));
        Assert.Equal(1, diff.Unchanged); // the original "Placa" kept its key
        var moved = diff.Changes.Single(c => c.Kind == MapSceneChangeKind.Moved);
        Assert.Equal(BaseA.Key, moved.After.Key);
        Assert.Equal(new Vector3(102f, 200f, 10f), moved.After.Position);
        Assert.Equal("Poste", moved.After.Name);
        Assert.Equal(BaseB.Key, diff.Changes.Single(c => c.Kind == MapSceneChangeKind.Deleted).Before.Key);
        var additions = diff.Changes.Where(c => c.Kind == MapSceneChangeKind.Added).Select(c => c.After).ToArray();
        Assert.All(additions, a => Assert.StartsWith("new:", a.Key));
        Assert.Equal(2, additions.Select(a => a.Key).Distinct().Count());
        Assert.Contains(additions, a => a.Name == "Placa.001" && a.Position == Added.Position + new Vector3(0f, 5f, 0f));
        Assert.Equal(4, MapBlenderScene.Describe(diff).Count());
    }

    [Fact]
    public void RoundTrip_IgnoresFloatNoiseAndQuaternionSign()
    {
        MapBlenderScene.Write(ScenePath, null, Vector3.Zero, [BaseB]);
        var root = ReadExport();
        var q = BaseB.Rotation;
        root["placements"]![0] = Entry(BaseB.Key, Model, BaseB.Position + new Vector3(0.0004f, 0f, 0f),
            new Quaternion(-q.X, -q.Y, -q.Z, -q.W), BaseB.Scale + new Vector3(0.00005f));
        var diff = MapBlenderScene.Compute(WriteBack(root), Project(BaseB), Keys());
        Assert.Empty(diff.Changes);
    }

    [Fact]
    public void RoundTrip_ModelChangeIsDeletePlusAdd()
    {
        MapBlenderScene.Write(ScenePath, null, Vector3.Zero, [BaseA]);
        var root = ReadExport();
        root["placements"]![0]!["modelId"] = "levels.rpf@abc";
        var diff = MapBlenderScene.Compute(WriteBack(root), Project(BaseA), Keys());
        Assert.Equal(1, diff.Count(MapSceneChangeKind.Deleted));
        Assert.Equal("levels.rpf@abc", diff.Changes.Single(c => c.Kind == MapSceneChangeKind.Added).After.ModelId);
        Assert.NotEmpty(diff.Warnings);
    }

    [Fact]
    public void RoundTrip_KeysOutsideTheScopeOrGoneFromTheProjectBecomeAdditions()
    {
        MapBlenderScene.Write(ScenePath, null, Vector3.Zero, [BaseA, BaseB]);
        var root = ReadExport();
        root["placements"]!.AsArray().Add(Entry("levels.rpf@3629e6010#99", Model, Vector3.One, Quaternion.Identity, Vector3.One));
        // BaseB was deleted in Vanta after the export.
        var diff = MapBlenderScene.Compute(WriteBack(root), Project(BaseA), Keys());
        Assert.Equal(2, diff.Count(MapSceneChangeKind.Added));
        Assert.Equal(0, diff.Count(MapSceneChangeKind.Deleted));
        Assert.Equal(2, diff.Warnings.Count);
    }

    [Fact]
    public void Read_SkipsInvalidEntriesWithWarnings()
    {
        MapBlenderScene.Write(ScenePath, null, Vector3.Zero, [BaseA]);
        var root = ReadExport();
        var placements = root["placements"]!.AsArray();
        placements.Add(Entry(null, "../../evil", Vector3.One, Quaternion.Identity, Vector3.One));
        placements.Add(Entry(null, Model, Vector3.One, new Quaternion(0f, 0f, 0f, 0f), Vector3.One));
        placements.Add(Entry(null, Model, Vector3.One, Quaternion.Identity, Vector3.Zero));
        placements.Add(Entry("not-a-key", Model, Vector3.One, Quaternion.Identity, Vector3.One));
        var bad = Entry(null, Model, Vector3.One, Quaternion.Identity, Vector3.One);
        bad["position"] = new JsonArray(1f, 2f);
        placements.Add(bad);
        placements.Add("text");

        var document = WriteBack(root);
        Assert.Equal(2, document.Entries.Count); // BaseA and the invalid key turned into a new object
        Assert.Null(document.Entries[1].Key);
        Assert.Equal(6, document.Warnings.Count);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"format\":\"other\",\"version\":1,\"scope\":[],\"placements\":[]}")]
    [InlineData("{\"format\":\"vanta-blender-scene\",\"version\":2,\"scope\":[],\"placements\":[]}")]
    [InlineData("{\"format\":\"vanta-blender-scene\",\"version\":1,\"placements\":[]}")]
    [InlineData("{\"format\":\"vanta-blender-scene\",\"version\":1,\"scope\":[\"bad key\"],\"placements\":[]}")]
    [InlineData("not json")]
    public void Read_RejectsInvalidDocuments(string json)
    {
        File.WriteAllText(ScenePath, json, Encoding.UTF8);
        Assert.Throws<InvalidDataException>(() => MapBlenderScene.Read(ScenePath));
    }

    [Fact]
    public void Write_EnforcesThePlacementCap()
    {
        var many = Enumerable.Range(0, MapBlenderScene.MaxPlacements + 1)
            .Select(i => Added with { Key = $"new:{i:x32}" }).ToArray();
        Assert.Throws<InvalidDataException>(() => MapBlenderScene.Write(ScenePath, null, Vector3.Zero, many));
    }

    [Fact]
    public void SuggestOrigin_IsTheWholeMetreCentre()
    {
        Assert.Equal(new Vector3(102f, 200f, 10f), MapBlenderScene.SuggestOrigin([BaseA, BaseB]));
        Assert.Equal(Vector3.Zero, MapBlenderScene.SuggestOrigin([]));
    }
}
