using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Vanta.Games.GTA6.Integration.Map;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Map;

public class InteriorEntityPreviewTests
{
    [Fact]
    public void AuthoredDefaultsDistinguishOldDumpsAndSelectOnlyRenderableGroups()
    {
        var directory = Directory.CreateTempSubdirectory("vanta-interior-defaults-");
        try
        {
            var dump = new MapDump(directory.FullName);
            Directory.CreateDirectory(Path.GetDirectoryName(dump.InteriorsPath)!);
            File.WriteAllLines(dump.InteriorsPath,
            [
                """{"interior_file":"example","entity_set_entities":[0,1]}""",
                """{"interior_file":"example","entity_set_entities":[0,1],"authored_entity_sets":[]}""",
                """{"interior_file":"example","entity_set_entities":[0,1],"authored_entity_sets":[106,30,40]}""",
                """{"interior_file":"example","entity_set_entities":[0,1],"authored_entity_sets":[106,"invalid"]}"""
            ]);
            var interiors = dump.ReadInteriors();
            Assert.Null(interiors[0].AuthoredEntitySets);
            Assert.Empty(interiors[1].AuthoredEntitySets);
            Assert.Equal(new[] { "0000006a", "0000001e", "00000028" }, interiors[2].AuthoredEntitySets);
            Assert.Null(interiors[3].AuthoredEntitySets);

            var file = new MapFile { Id = "example" };
            file.Entities.Add(new MapEntity { ModelId = "visible", EntitySetHash = "0000006a" });
            file.Entities.Add(new MapEntity { ModelId = "hidden", EntitySetHash = "0000001e", Render = false });
            Assert.Empty(InteriorEntityPreview.SelectAuthoredGroups(interiors[1], file));
            Assert.Equal(new[] { 0 }, InteriorEntityPreview.SelectAuthoredGroups(interiors[2], file));
            Assert.Throws<ArgumentException>(() => InteriorEntityPreview.SelectGroups(interiors[2], file,
                interiors[2].AuthoredEntitySets));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void MissingOrInvalidInteriorFilesLeaveOtherGroupsAvailable()
    {
        var directory = Directory.CreateTempSubdirectory("vanta-interior-preview-");
        try
        {
            var dump = new MapDump(directory.FullName);
            Directory.CreateDirectory(Path.GetDirectoryName(dump.InteriorsPath)!);
            File.WriteAllText(dump.PlacementPath("invalid"), "{");
            File.WriteAllText(dump.PlacementPath("incorrect-shape"), """{"entities":{}}""");
            File.WriteAllText(dump.PlacementPath("available"),
                """{"entities":[{"name":"chair","model_id":"levels.rpf@123","interior":{"entity_set":"f001"}}]}""");
            File.WriteAllText(dump.PlacementPath("mismatch"),
                """{"id":"unrelated","entities":[{"name":"chair","model_id":"fixture.rpf@123","interior":{"entity_set":"f002"}}]}""");
            Assert.Null(dump.ReadMapFileIfAvailable("mismatch"));
            var files = new[] { "missing", "invalid", "incorrect-shape", "mismatch", "available" };
            var groups = files.SelectMany(id => InteriorEntityPreview.GetGroups(
                new InteriorInstance { InteriorFile = id, EntitySetIndices = [0] }, dump.ReadMapFileIfAvailable(id)));
            Assert.Equal("f001", Assert.Single(groups).Hash);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void InvalidLocalRotationKeepsTheInteriorOrientation()
    {
        var rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 1.4f);
        var position = new Vector3(10, 20, 3);
        var source = new MapEntity
        {
            Name = "chair", ModelId = "levels.rpf@123", ScaleXY = 2f, ScaleZ = .5f,
            RotationWorld = new Quaternion(float.PositiveInfinity, 0f, 0f, 0f),
        };
        var world = GTA6Map.CreateInteriorWorldPlacement(source, position, rotation);

        Assert.Equal(position, world.Position);
        Assert.Equal(source.ModelId, world.ModelId);
        Assert.Equal(source.Name, world.Name);
        Assert.Equal(source.ScaleXY, world.ScaleXY);
        Assert.Equal(source.ScaleZ, world.ScaleZ);
        Assert.InRange(Quaternion.Dot(rotation, world.RotationWorld), .99999f, 1.00001f);
    }

    [Fact]
    public void GroupsUseOnlyUniqueRenderableMembersOfTheCurrentInterior()
    {
        var file = new MapFile { Id = "levels.rpf@123" };
        file.Entities.AddRange([
            new MapEntity { ModelId = "base" },
            new MapEntity { EntitySetHash = "01", ModelId = "intact" },
            new MapEntity { EntitySetHash = "02", ModelId = "broken" },
            new MapEntity { EntitySetHash = "01", ModelId = "hidden", Render = false },
            new MapEntity { EntitySetHash = "01" },
            new MapEntity { EntitySetHash = "01", ModelId = "unlisted" }
        ]);
        var instance = new InteriorInstance
        {
            InteriorFile = file.Id, EntityIndices = [0], EntitySetIndices = [0, 1, 1, 2, 3, 4, -1, 10]
        };

        Assert.Equal(new[] { "01", "02" }, InteriorEntityPreview.GetGroups(instance, file).Select(group => group.Hash));
        Assert.Equal(new[] { 0 }, InteriorEntityPreview.Select(instance, file, false));
        Assert.Equal(new[] { 1 }, InteriorEntityPreview.SelectGroup(instance, file, "01"));
        Assert.Equal(new[] { 2 }, InteriorEntityPreview.SelectGroup(instance, file, "02"));
        Assert.Empty(InteriorEntityPreview.SelectGroup(instance, file, "03"));
        var selection = InteriorEntityPreview.SelectGroups(instance, file, ["02", "01", "02"]);
        Assert.Equal(new[] { "01", "02" }, selection.Hashes);
        Assert.Equal(new[] { 1, 2 }, selection.Indices);
        Assert.Throws<ArgumentException>(() => InteriorEntityPreview.SelectGroups(instance, file, ["01", "03"]));
        Assert.Empty(InteriorEntityPreview.SelectGroups(instance, null, []).Indices);

        instance.InteriorFile = "levels.rpf@456";
        Assert.Empty(InteriorEntityPreview.GetGroups(instance, file));
        Assert.Empty(InteriorEntityPreview.SelectGroup(instance, file, "01"));
    }

    [Fact]
    public void BaseAndOptionalSelectionsRejectUnrelatedOrMissingInteriorFiles()
    {
        var instance = new InteriorInstance { InteriorFile = "fixture.rpf@1", EntityIndices = [0], EntitySetIndices = [1] };
        var file = new MapFile { Id = "fixture.rpf@2" };
        file.Entities.Add(new MapEntity { ModelId = "fixture.rpf@100" });
        file.Entities.Add(new MapEntity { ModelId = "fixture.rpf@101", EntitySetHash = "01" });

        Assert.Empty(InteriorEntityPreview.Select(instance, file, false));
        Assert.Empty(InteriorEntityPreview.Select(instance, null, true));
        Assert.Empty(InteriorEntityPreview.GetGroups(instance, file));
        Assert.Empty(InteriorEntityPreview.SelectGroup(instance, null, "01"));

        file.Id = "Fixture.rpf@1";
        Assert.Equal(new[] { 0 }, InteriorEntityPreview.Select(instance, file, false));
        Assert.Equal(new[] { 1 }, InteriorEntityPreview.SelectGroup(instance, file, "01"));
    }

    [Fact]
    public void GroupSelectionPreservesVisuallyDistinctTintRowsAndWorldPlacementCarriesTint()
    {
        var instance = new InteriorInstance { InteriorFile = "fixture.rpf@3", EntitySetIndices = [0, 1, 2] };
        var file = new MapFile { Id = instance.InteriorFile };
        file.Entities.AddRange([
            new MapEntity { Name = "panel", ModelId = "fixture.rpf@100", EntitySetHash = "01", TintPaletteRow = 4 },
            new MapEntity { Name = "panel", ModelId = "fixture.rpf@100", EntitySetHash = "02", TintPaletteRow = 7 },
            new MapEntity { Name = "panel", ModelId = "fixture.rpf@100", EntitySetHash = "03", TintPaletteRow = 4 },
        ]);

        var selection = InteriorEntityPreview.SelectGroups(instance, file, ["01", "02", "03"]);
        Assert.Equal(new[] { "01", "02", "03" }, selection.Hashes);
        // Matching tint, model and transform may deduplicate; a different tint must survive.
        Assert.Equal(new[] { 0, 1 }, selection.Indices);
        var world = GTA6Map.CreateInteriorWorldPlacement(file.Entities[1], Vector3.One, Quaternion.Identity);
        Assert.Equal(7u, world.TintPaletteRow);
    }

    [SkippableFact]
    public void JasonHouse_CombinesOptionalGroupsWithoutSubmittingIdenticalPlacementsTwice()
    {
        var dump = new MapDump(Path.Combine(TestEnv.DumpsDir, "map"));
        Skip.IfNot(File.Exists(dump.InteriorsPath), "Interior dumps absent.");
        var instance = Assert.Single(dump.ReadInteriors(), x =>
            x.Map == "levels.rpf@7164cf010" && x.InteriorFile == "levels.rpf@14c545010");
        var file = dump.ReadMapFile(instance.InteriorFile);
        var first = InteriorEntityPreview.SelectGroups(instance, file, ["9521a742"]);
        var second = InteriorEntityPreview.SelectGroups(instance, file, ["4e123323"]);
        Assert.Contains(507, first.Indices.Concat(second.Indices));
        Assert.Contains(512, first.Indices.Concat(second.Indices));
        Assert.Equal(8, first.Indices.Length + second.Indices.Length);

        var combined = InteriorEntityPreview.SelectGroups(instance, file, ["9521a742", "4e123323"]);
        var reversed = InteriorEntityPreview.SelectGroups(instance, file, ["4e123323", "9521a742"]);
        Assert.Equal(new[] { "4e123323", "9521a742" }, combined.Hashes);
        Assert.Equal(combined.Indices, reversed.Indices);
        Assert.Equal(6, combined.Indices.Length);
        Assert.Single(combined.Indices, i => i is 507 or 512);

        file.Entities[512].Position += Vector3.UnitX;
        var relocated = InteriorEntityPreview.SelectGroups(instance, file, combined.Hashes);
        Assert.Contains(507, relocated.Indices);
        Assert.Contains(512, relocated.Indices);
        Assert.Equal(7, relocated.Indices.Length);
    }

    [SkippableFact]
    public void JasonHouse_OnlyIntactTankAdded_AndNeverDestructionPieces()
    {
        var dir = Path.Combine(TestEnv.DumpsDir, "map");
        var dump = new MapDump(dir);
        Skip.IfNot(File.Exists(dump.InteriorsPath), "Interior dumps absent.");
        var inst = Assert.Single(dump.ReadInteriors(), x => x.Map == "levels.rpf@7164cf010" && x.InteriorFile == "levels.rpf@14c545010");
        Assert.Equal(204, inst.EntityIndices.Length);
        Assert.Equal(602, inst.EntitySetIndices.Length);
        var file = dump.ReadMapFile(inst.InteriorFile);
        Assert.True(InteriorEntityPreview.IsJasonHouse(inst, file));
        var baseline = InteriorEntityPreview.Select(inst, file, false);
        var preview = InteriorEntityPreview.Select(inst, file, true);
        int extra = Assert.Single(preview.Except(baseline));
        Assert.Equal("prop_am_tank_reptile_01b", file.Entities[extra].Name);
        Assert.Equal("4f0fab8b", file.Entities[extra].EntitySetHash);
        Assert.Empty(baseline.Except(preview));
        Assert.DoesNotContain(preview, i => file.Entities[i].EntitySetHash is "06884c7b" or "d70191c4");
        Assert.Throws<ArgumentException>(() => InteriorEntityPreview.SelectGroups(inst, file, ["4F0FAB8B", "06884c7b"]));
        Assert.Throws<ArgumentException>(() => InteriorEntityPreview.SelectGroups(inst, file, ["d70191c4", "4f0fab8b"]));
        inst.Map = "levels.rpf@other";
        Assert.Equal(baseline, InteriorEntityPreview.Select(inst, file, true));
    }
}
