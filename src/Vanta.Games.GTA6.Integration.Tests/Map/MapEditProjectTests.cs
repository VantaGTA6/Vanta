using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using Vanta.Games.GTA6.Integration.Map;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Map;

public sealed class MapEditProjectTests : IDisposable
{
    private static readonly MapEditPlacement Original = new("levels.rpf@3629e6010#0", "levels.rpf@35a818010#model", "Ponte",
        new Vector3(-38.25f, -511f, 10f), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.5f), new Vector3(1f, 2f, 3f), false);
    private const string CreatedKey = "new:6da1dc413f0e4955a0a38fff78967e25";
    private readonly string _directory = Directory.CreateTempSubdirectory("vanta-map-edit-").FullName;
    private string ProjectPath => Path.Combine(_directory, "placas.vantamap");
    // Saving over a project keeps the previous version as <project>.bak; nothing else may be left behind.
    private string[] ProjectFiles() => Directory.GetFiles(_directory).Where(f => !f.EndsWith(".bak", StringComparison.Ordinal)).ToArray();

    [Fact]
    public void SaveAndLoad_RoundTripsOriginalCreatedAndDeletedPlacements()
    {
        MapEditPlacement[] placements =
        [
            Original,
            Original with { Key = CreatedKey, ModelId = "packs.rpf/props.rpf@ab", Name = "Placa da estação", Scale = Vector3.One },
            Original with { Key = "levels.rpf@3629e6010#1", Name = null, Deleted = true },
        ];

        MapEditProject.Save(ProjectPath, placements);

        Assert.Equal(placements, MapEditProject.Load(ProjectPath));
        using var document = JsonDocument.Parse(File.ReadAllText(ProjectPath));
        Assert.Equal(1, document.RootElement.GetProperty("version").GetInt32());
        Assert.Equal(3, document.RootElement.GetProperty("placements").GetArrayLength());
        Assert.Single(ProjectFiles());
    }

    [Fact]
    public void SaveAndLoad_LargeMixedProjectPreservesTheVersionOneDocument()
    {
        var placements = Enumerable.Range(0, 12000).Select(i => Original with
        {
            Key = i % 3 == 0 ? $"new:{i:x32}" : $"levels.rpf@3629e6010#{i}",
            Name = i % 3 == 0 ? "Placa da estação" : null,
            Position = new Vector3(i * .125f, -499.25f, i % 211),
            Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, i * .01f),
            Scale = new Vector3(1f, -.5f, i % 5),
            Deleted = i % 3 == 2,
        }).ToArray();
        var previousFormat = JsonSerializer.SerializeToUtf8Bytes(new
        {
            version = 1,
            placements = placements.Select(p => new
            {
                key = p.Key, modelId = p.ModelId, name = p.Name,
                position = new[] { p.Position.X, p.Position.Y, p.Position.Z },
                rotation = new[] { p.Rotation.X, p.Rotation.Y, p.Rotation.Z, p.Rotation.W },
                scale = new[] { p.Scale.X, p.Scale.Y, p.Scale.Z }, deleted = p.Deleted,
            }).ToArray(),
        }, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllBytes(ProjectPath, previousFormat);
        var reopened = MapEditProject.Load(ProjectPath);
        Assert.Equal(placements, reopened);

        using var reader = new FileStream(ProjectPath, FileMode.Open, FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete);
        MapEditProject.Save(ProjectPath, reopened);
        Assert.Equal(previousFormat, File.ReadAllBytes(ProjectPath));
        Assert.Equal(placements, MapEditProject.Load(ProjectPath));

        var edited = reopened[^1] with { Deleted = false, Position = Vector3.Zero };
        reopened[^1] = edited;
        MapEditProject.Save(ProjectPath, reopened);
        Assert.Equal(edited, MapEditProject.Load(ProjectPath)[^1]);
        using var oldSnapshot = new MemoryStream();
        reader.CopyTo(oldSnapshot);
        Assert.Equal(previousFormat, oldSnapshot.ToArray());
        Assert.Single(ProjectFiles());
    }

    [Theory]
    [InlineData("{", "JSON")]
    [InlineData("{\"version\":2,\"placements\":[]}", "version 2")]
    [InlineData("{\"version\":1,\"placements\":[null]}", "Placement 1")]
    public void Load_RejectsBadDocuments(string json, string error)
    {
        File.WriteAllText(ProjectPath, json);
        Assert.Contains(error, Assert.Throws<InvalidDataException>(() => MapEditProject.Load(ProjectPath)).Message);
    }

    [Fact]
    public void Load_RejectsNonFiniteTransformFromJson()
    {
        File.WriteAllText(ProjectPath, """
            {"version":1,"placements":[{"key":"levels.rpf@11#0","modelId":"levels.rpf@11",
            "position":[1e100,0,0],"rotation":[0,0,0,1],"scale":[1,1,1]}]}
            """);

        Assert.Contains("finite position", Assert.Throws<InvalidDataException>(() => MapEditProject.Load(ProjectPath)).Message);
    }

    [Theory]
    [InlineData("levels.rpf@abc#-1", "levels.rpf@abc", "key")]
    [InlineData("new:abc", "levels.rpf@abc", "key")]
    [InlineData(CreatedKey, "../levels.rpf@abc", "model ID")]
    [InlineData(CreatedKey, "levels.rpf@abc#", "model ID")]
    [InlineData(CreatedKey, "lev#els.rpf@abc#member", "model ID")]
    [InlineData(CreatedKey, "levels.rpf@maybe", "model ID")]
    public void Save_RejectsInvalidKeyOrModelId(string key, string modelId, string error)
    {
        var placement = Original with { Key = key, ModelId = modelId };
        Assert.Contains(error, Assert.Throws<InvalidDataException>(() => MapEditProject.Save(ProjectPath, [placement])).Message);
        Assert.Empty(Directory.GetFiles(_directory));
    }

    [Fact]
    public void Save_ValidatesBeforeReplacingAnExistingProject()
    {
        MapEditProject.Save(ProjectPath, [Original]);
        string previous = File.ReadAllText(ProjectPath);

        Assert.Throws<InvalidDataException>(() => MapEditProject.Save(ProjectPath, [Original with { Scale = new Vector3(float.NaN) }]));
        Assert.Throws<InvalidDataException>(() => MapEditProject.Save(ProjectPath, [Original with { Rotation = default }]));
        var duplicate = Original with { Key = Original.Key.ToUpperInvariant() };
        Assert.Contains("Duplicate", Assert.Throws<InvalidDataException>(() => MapEditProject.Save(ProjectPath, [Original, duplicate])).Message);
        Assert.Equal(previous, File.ReadAllText(ProjectPath));
        Assert.Single(ProjectFiles());

        MapEditProject.Save(ProjectPath, []);
        Assert.Empty(MapEditProject.Load(ProjectPath));
        Assert.Single(ProjectFiles());
    }

    [Fact]
    public void Save_ReplacesProjectWhileAnotherReaderKeepsThePriorSnapshot()
    {
        MapEditProject.Save(ProjectPath, [Original]);
        using var open = new StreamReader(File.Open(ProjectPath, FileMode.Open, FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete));
        var edited = Original with { Position = Original.Position + Vector3.One };

        MapEditProject.Save(ProjectPath, [edited]);

        using var previous = JsonDocument.Parse(open.ReadToEnd());
        var oldPosition = previous.RootElement.GetProperty("placements")[0].GetProperty("position");
        Assert.Equal(Original.Position.X, oldPosition[0].GetSingle());
        Assert.Equal(edited, Assert.Single(MapEditProject.Load(ProjectPath)));
        Assert.Single(ProjectFiles());
    }

    [Fact]
    public void Save_CleansUpTemporaryFileWhenExistingProjectIsLocked()
    {
        MapEditProject.Save(ProjectPath, [Original]);
        using (File.Open(ProjectPath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var error = Record.Exception(() => MapEditProject.Save(ProjectPath, []));
            Assert.True(error is IOException or UnauthorizedAccessException, $"Expected an I/O error, got {error}.");
            Assert.Equal(Original, Assert.Single(MapEditProject.Load(ProjectPath)));
            Assert.Single(ProjectFiles());
        }
    }

    [Fact]
    public void EquivalentNumericSourceIndicesCannotBeSavedOrLoadedAsDistinctPlacements()
    {
        var original = Original with { Key = "fixture.rpf@1#0", ModelId = "fixture.rpf@100" };
        var alias = original with { Key = "fixture.rpf@1#000", Name = "different" };
        MapEditProject.Save(ProjectPath, [original]);
        string previous = File.ReadAllText(ProjectPath);

        Assert.Contains("Duplicate", Assert.Throws<InvalidDataException>(() =>
            MapEditProject.Save(ProjectPath, [original, alias])).Message);
        Assert.Equal(previous, File.ReadAllText(ProjectPath));

        File.WriteAllText(ProjectPath, """
            {"version":1,"placements":[
              {"key":"fixture.rpf@1#0","modelId":"fixture.rpf@100","position":[0,0,0],"rotation":[0,0,0,1],"scale":[1,1,1]},
              {"key":"fixture.rpf@1#000","modelId":"fixture.rpf@100","position":[1,0,0],"rotation":[0,0,0,1],"scale":[1,1,1]}
            ]}
            """);
        Assert.Contains("Duplicate", Assert.Throws<InvalidDataException>(() => MapEditProject.Load(ProjectPath)).Message);

        // Existing files with a single non-canonical spelling remain readable.
        MapEditProject.Save(ProjectPath, [alias]);
        Assert.Equal(alias, Assert.Single(MapEditProject.Load(ProjectPath)));
    }

    [Fact]
    public void SourceMapLookupRejectsMismatchedEmbeddedIdentityBeforeProjectApplication()
    {
        var dump = new MapDump(_directory, "fixture");
        Directory.CreateDirectory(Path.GetDirectoryName(dump.IndexPath)!);
        const string id = "fixture.rpf@1";
        string sourcePath = dump.PlacementPath(id);
        var edit = Original with { Key = id + "#0", ModelId = "fixture.rpf@100" };
        MapEditProject.Save(ProjectPath, [edit]);
        var snapshot = File.ReadAllBytes(ProjectPath);

        File.WriteAllText(sourcePath, """
            {"id":"fixture.rpf@2","space":"world","entities":[{"model_id":"fixture.rpf@100"}]}
            """);
        var error = Assert.Throws<InvalidDataException>(() => dump.ReadMapFile(id));
        Assert.Contains(id, error.Message);
        Assert.Contains("fixture.rpf@2", error.Message);
        Assert.Null(dump.ReadMapFileIfAvailable(id));
        Assert.Equal(snapshot, File.ReadAllBytes(ProjectPath));

        File.WriteAllText(sourcePath, """
            {"id":"Fixture.rpf@1","space":"world","entities":[{"model_id":"fixture.rpf@100"}]}
            """);
        Assert.Equal(edit.ModelId, Assert.Single(dump.ReadMapFile(id).Entities).ModelId);
        Assert.NotNull(dump.ReadMapFileIfAvailable(id));
        File.WriteAllText(sourcePath, """{"space":"world","entities":[]}""");
        Assert.Equal(id, dump.ReadMapFile(id).Id);
        Assert.Equal(edit, Assert.Single(MapEditProject.Load(ProjectPath)));
    }

    [Fact]
    public void TerrainReferences_RoundTripWithPortablePathsAndSaveAs()
    {
        var terrainDir = Directory.CreateDirectory(Path.Combine(_directory, "terrain")).FullName;
        var copyDir = Directory.CreateDirectory(Path.Combine(_directory, "alternate")).FullName;
        string first = Path.Combine(terrainDir, "first.vanta-terrain.json");
        string second = Path.Combine(_directory, "second.vanta-terrain.json");
        MapEditProject.Save(ProjectPath, [Original], [first, second]);

        using (var json = JsonDocument.Parse(File.ReadAllText(ProjectPath)))
        {
            Assert.Equal(2, json.RootElement.GetProperty("version").GetInt32());
            Assert.Equal("terrain/first.vanta-terrain.json", json.RootElement.GetProperty("terrainPreviews")[0].GetString());
        }
        var complete = MapEditProject.LoadComplete(ProjectPath);
        Assert.Equal(Original, Assert.Single(complete.Placements));
        Assert.Equal(new[] { first, second }, complete.TerrainPreviewPaths);
        Assert.Throws<InvalidDataException>(() => MapEditProject.Load(ProjectPath));

        string saveAsPath = Path.Combine(copyDir, "another.vanta-map.json");
        MapEditProject.Save(saveAsPath, complete.Placements, complete.TerrainPreviewPaths);
        Assert.Equal(complete.TerrainPreviewPaths, MapEditProject.LoadComplete(saveAsPath).TerrainPreviewPaths);
        using (var json = JsonDocument.Parse(File.ReadAllText(saveAsPath)))
            Assert.Equal("../terrain/first.vanta-terrain.json", json.RootElement.GetProperty("terrainPreviews")[0].GetString());

        MapEditProject.Save(ProjectPath, complete.Placements, []);
        Assert.Empty(MapEditProject.LoadComplete(ProjectPath).TerrainPreviewPaths);
        Assert.Equal(Original, Assert.Single(MapEditProject.Load(ProjectPath)));
    }

    [Theory]
    [InlineData("arbitrary.json")]
    [InlineData("https://server/test.vanta-terrain.json")]
    [InlineData("//server/share/test.vanta-terrain.json")]
    [InlineData("C:relative.vanta-terrain.json")]
    [InlineData("alternate:stream.vanta-terrain.json")]
    public void TerrainReferences_InvalidReferenceCannotOverwritePriorProject(string reference)
    {
        MapEditProject.Save(ProjectPath, [Original]);
        byte[] previous = File.ReadAllBytes(ProjectPath);
        Assert.Throws<InvalidDataException>(() => MapEditProject.Save(ProjectPath, [], [reference]));
        Assert.Equal(previous, File.ReadAllBytes(ProjectPath));
        File.WriteAllText(ProjectPath, JsonSerializer.Serialize(new
        {
            version = 2, placements = Array.Empty<object>(), terrainPreviews = new[] { reference }
        }));
        Assert.Throws<InvalidDataException>(() => MapEditProject.LoadComplete(ProjectPath));
    }

    [Fact]
    public void TerrainReferences_RejectCanonicalDuplicatesAndVersionMismatches()
    {
        MapEditProject.Save(ProjectPath, [Original]);
        var old = File.ReadAllBytes(ProjectPath);
        Assert.Throws<InvalidDataException>(() => MapEditProject.Save(ProjectPath, [],
            ["first.vanta-terrain.json", "./FIRST.vanta-terrain.json"]));
        Assert.Throws<InvalidDataException>(() => MapEditProject.Save(ProjectPath, [],
            Enumerable.Range(0, 65).Select(i => $"terrain-{i}.vanta-terrain.json")));
        Assert.Equal(old, File.ReadAllBytes(ProjectPath));

        File.WriteAllText(ProjectPath, """{"version":1,"placements":[],"terrainPreviews":["first.vanta-terrain.json"]}""");
        Assert.Throws<InvalidDataException>(() => MapEditProject.LoadComplete(ProjectPath));
        File.WriteAllText(ProjectPath, """{"version":2,"placements":[],"terrainPreviews":[]}""");
        Assert.Throws<InvalidDataException>(() => MapEditProject.LoadComplete(ProjectPath));
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);
}
