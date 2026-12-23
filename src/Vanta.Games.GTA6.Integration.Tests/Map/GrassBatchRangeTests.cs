using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Map;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Map;

public sealed class GrassBatchRangeTests
{
    [Theory]
    [InlineData("veg_bush_test", 230f, 2500f, 230f)]
    [InlineData("veg_tree_test", 230f, 100f, 100f)]
    [InlineData("veg_crop_test", 225f, 2500f, 225f)]
    [InlineData("veg_grass_test", 230f, 2500f, 45f)]
    [InlineData("veg_debris_test", 27f, 2500f, 27f)]
    [InlineData(null, 230f, 2500f, 45f)]
    [InlineData("veg_bush_test", float.NaN, 2500f, 45f)]
    [InlineData("veg_tree_test", float.PositiveInfinity, 2500f, 45f)]
    public void Streaming_UsesAuthoredRangeForSupportedVegetation(string name, float lodDistance,
        float maxDrawDistance, float expected)
    {
        var batch = new MapBatch { Name = name, LodDistance = lodDistance };
        Assert.Equal(expected, GTA6Map.GetGrassBatchRange(batch, maxDrawDistance));
    }

    [SkippableFact]
    public void KeyLentoCropBatch_UsesAuthoredRangeAndSelectsLodFromWorldBounds()
    {
        var dump = new MapDump(MapTestData.MapDir());
        var region = Path.Combine(dump.BatchRegionsPath, "key-lento");
        Skip.IfNot(File.Exists(Path.Combine(region, "batch_grass.bin")), "batch_grass.bin de Key Lento ausente");
        var batch = Assert.Single(dump.ReadBatches(requireData: true), item =>
            item.Kind == "grass" && item.Map == "levels.rpf@715d5a010" &&
            item.ModelId == "levels.rpf@10a24f4010" && item.Name == "veg_crop_strawberry_lrg_02");
        var instances = dump.ReadGrass(batch);
        Assert.Equal(6, instances.Length);
        Assert.Equal(225f, GTA6Map.GetGrassBatchRange(batch, 2500f));

        var piece = new Piece { Lods = [new PieceLod { LodDist = 30f }, new PieceLod { LodDist = 225f }] };
        var entity = GTA6Map.CreateGrassEntity(batch, piece, instances);
        Assert.Equal(Vector3.Zero, entity.Position);
        var view = new SceneView { Params = new SceneViewParams { Type = SceneViewType.Screen } };
        var projection = new SceneViewProjection(view);

        projection.Params.Position = entity.Batch.Box.Center;
        projection.CullOrAddEntity(entity, 0);
        Assert.Equal(0f, entity.CurrentDistance);
        Assert.Equal((0, 0), Assert.Single(projection.EntityInds));

        projection.Clear();
        projection.Params.Position = new Vector3(entity.Batch.Box.Maximum.X + 60f,
            entity.Batch.Box.Center.Y, entity.Batch.Box.Center.Z);
        projection.CullOrAddEntity(entity, 0);
        Assert.Equal(60f, entity.CurrentDistance);
        Assert.Equal((0, 1), Assert.Single(projection.EntityInds));
    }

    [SkippableFact]
    public void PegassiFicusBatch_UsesItsAuthoredRangeOutsideTheGrassRadius()
    {
        var dump = new MapDump(MapTestData.MapDir());
        Skip.IfNot(File.Exists(dump.GrassBinPath), "batch_grass.bin ausente");
        var batch = Assert.Single(dump.ReadBatches(requireData: true), item =>
            item.Kind == "grass" && item.Map == "levels.rpf@20b3cc010" &&
            item.ModelId == "levels.rpf@109d460010" && item.Name == "veg_bush_ficus_low_01");
        var camera = new Vector3(-58f, -945f, 10.2f);
        float batchDistance = Vector3.Distance(camera, Vector3.Clamp(camera, batch.BoundsMin, batch.BoundsMax));
        Assert.InRange(batchDistance, 46.39f, 46.42f);
        Assert.Equal(230f, GTA6Map.GetGrassBatchRange(batch, 2500f));
        Assert.Equal(15, batch.Count);
        Assert.InRange(dump.ReadGrass(batch).Min(instance => Vector3.Distance(camera, instance.Position)), 55.5f, 55.6f);
    }

    [SkippableFact]
    public void PegassiMangrove_SelectsOriginalDetailedMeshNearItsWorldBatch()
    {
        TestEnv.RequireGame();
        var dump = new MapDump(MapTestData.MapDir());
        Skip.IfNot(File.Exists(dump.GrassBinPath), "batch_grass.bin ausente");
        // the batch of this model nearest the camera (its place in the instance file depends on who wrote it)
        var camera = new Vector3(264.98911f, -1266.58f, 3.29341f);
        var batch = dump.ReadBatches(requireData: true).Where(item =>
            item.Kind == "grass" && item.Map == "levels.rpf@ce99f1010" && item.ModelId == "levels.rpf@10aea90010")
            .MinBy(item => Vector3.Distance(camera, Vector3.Clamp(camera, item.BoundsMin, item.BoundsMax)));
        Assert.NotNull(batch);
        var archive = TestEnv.OpenArchive("levels.rpf");
        var (system, graphics) = archive.LoadResourceSegments(0x10aea90010L);
        var drawable = Gta6DrawableDecoder.DecodeDrawable(system, graphics, batch.Name);
        Assert.Equal(new[] { 12f, 30f, 50f, 9998f }, drawable.LodDists);
        var piece = Gta6DrawableDecoder.BuildPiece(drawable);
        Assert.NotNull(piece);
        Assert.Equal(12f, piece.Lods[0].LodDist);
        Assert.Equal(30f, piece.Lods[1].LodDist);
        var entity = GTA6Map.CreateGrassEntity(batch, piece, dump.ReadGrass(batch));
        var projection = new SceneViewProjection(new SceneView { Params = new SceneViewParams { Type = SceneViewType.Screen } });

        projection.Params.Position = camera;
        projection.CullOrAddEntity(entity, 0);
        Assert.InRange(entity.CurrentDistance, 8.18f, 8.20f);
        Assert.Equal((0, 0), Assert.Single(projection.EntityInds));

        projection.Clear();
        projection.Params.Position = new Vector3(252.98911f, -1266.58f, 3.29341f);
        projection.CullOrAddEntity(entity, 0);
        Assert.InRange(entity.CurrentDistance, 20.07f, 20.09f);
        Assert.Equal((0, 1), Assert.Single(projection.EntityInds));
    }
}
