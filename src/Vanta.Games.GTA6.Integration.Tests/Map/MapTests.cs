using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Map;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Map;

/// <summary>
/// Feature 06 (mapa). Valores esperados vem da referencia: saida das exportacoes de referencia
/// (contagens do JSON de resumo) e leitura independente em Python dos mesmos arquivos (coordenadas, celula de 60 m).
/// Sem a pasta map dos dumps ou sem o jogo, os testes viram Skip.
/// </summary>
public class MapTests
{
    static MapDump Open()
    {
        var dir = MapTestData.MapDir();
        Skip.IfNot(File.Exists(Path.Combine(dir, "placements", "levels", "index.jsonl")), $"Sem dados de mapa em '{dir}'");
        return new MapDump(dir);
    }

    [SkippableFact]
    public void Streaming_RepairsMislinkedSingleChildLods()
    {
        var streamer = new MapStreamer(Open()) { RadiusCells = 4, FarLodDistance = 2500f };

        streamer.Update(new Vector3(-38f, -511f, 10f));
        var bridge = streamer.Files.Single(file => file.Id == "levels.rpf@3629e6010").Entities[4];
        Assert.Equal("po_road_bascule", bridge.Name);
        Assert.Equal(("levels.rpf@362a28010", 0), streamer.GetLodParentKey(bridge));

        streamer.Update(new Vector3(-80f, -930f, 60f));
        var tower = streamer.Files.Single(file => file.Id == "levels.rpf@20b37b010").Entities[39];
        Assert.Equal("bk_04_building_02", tower.Name);
        Assert.Equal(("levels.rpf@20b4a9010", 0), streamer.GetLodParentKey(tower));

        var pegassi = streamer.Files.Single(file => file.Id == "levels.rpf@20b0d2010").Entities[0];
        Assert.Equal(("levels.rpf@20b535010", 2), streamer.GetLodParentKey(pegassi));
        var skyline = streamer.Files.Single(file => file.Id == "levels.rpf@20b535010").Entities;
        Assert.Equal(("levels.rpf@20b535010", 1), streamer.GetLodParentKey(skyline[2]));
        Assert.Equal(("levels.rpf@20b535010", 0), streamer.GetLodParentKey(skyline[1]));
    }

    [SkippableFact]
    public void Streaming_PreviewsOneJasonHouseStateNearAndFar()
    {
        var dump = Open();
        var streamer = new MapStreamer(dump) { RadiusCells = 4, FarLodDistance = 2500f };
        streamer.Update(new Vector3(-2324.507f, -5552.559f, 9.499f));

        var house = streamer.Files.Single(file => file.Id == "levels.rpf@716465010").Entities[115];
        Assert.Equal("ky_35_playerhousec_01", house.Name);
        Assert.Equal(("levels.rpf@716473010", 3), streamer.GetLodParentKey(house));
        Assert.Contains(streamer.Files, file => file.Id == "levels.rpf@7164d9010"); // Separate nearby trailer and props.
        Assert.DoesNotContain(streamer.Files, file =>
            file.Id is "levels.rpf@716479010" or "levels.rpf@716486010" or "levels.rpf@71648b010");
        Assert.True(streamer.IsPreviewExcluded("levels.rpf@716486010")); // Also owns regional prop batches.
        Assert.True(streamer.IsPreviewExcluded("levels.rpf@716481010")); // Fire state's batch-only indoor debris.
        Assert.False(streamer.IsPreviewExcluded("levels.rpf@716431010")); // Neighbourhood vegetation and props.
        Assert.False(streamer.IsPreviewExcluded("levels.rpf@716473010"));
        Assert.False(streamer.IsPreviewExcluded("levels.rpf@7164d9010"));

        streamer.Update(new Vector3(-3100f, -5528f, 30f));
        Assert.DoesNotContain(streamer.Files, file => file.Id == "levels.rpf@716465010");
        var slod = streamer.Files.Single(file => file.Id == "levels.rpf@716477010");
        Assert.Equal("ky_35_playerhouse_slod", Assert.Single(slod.Entities).Name);
        Assert.DoesNotContain(streamer.Files, file => file.Id == "levels.rpf@71648b010");

        var burned = dump.ReadMapFile("levels.rpf@716479010").Entities[167];
        Assert.Equal("ky_35_playerhouse_fire_01", burned.Name);
        Assert.Equal("levels.rpf@6ff319010", burned.ModelId);
    }

    [SkippableFact]
    public void Streaming_LoadsDowntownLodsWithinTheirRenderRange()
    {
        var streamer = new MapStreamer(Open()) { RadiusCells = 4, FarLodDistance = 2500f };
        var camera = new Vector3(-80f, -930f, 60f);
        streamer.Update(camera);

        var downtown = streamer.Files.Single(file => file.Id == "levels.rpf@23de08010");
        var block = Assert.Single(downtown.Entities);
        Assert.Equal("dn_fw_03_block_c_slod", block.Name);
        Assert.Equal("SLOD1", block.Lod.Level);
        float distance = Vector2.Distance(new Vector2(camera.X, camera.Y), new Vector2(block.Position.X, block.Position.Y));
        Assert.InRange(distance, block.Lod.EffectiveLodDist + 180f, block.Lod.EffectiveLodDist * 1.20f);

        Assert.False(streamer.Update(new Vector3(-119f, -959f, camera.Z)));
        Assert.Contains(downtown, streamer.Files);
    }

    [SkippableFact]
    public void WaterMask_UsesFourMetreMosaicInViceCityAndKeys()
    {
        var dumps = TestEnv.DumpsDir;
        var mosaic = Path.GetFullPath(Path.Combine(dumps, "..", "refs", "sixng_world", "water", "water", "height", "height.png"));
        Skip.IfNot(File.Exists(mosaic), $"Sem mosaico de água em {mosaic}");

        var patches = Gta6WaterMaskBuilder.BuildMaskedPatches(null, true, null, dumps, out var source);
        Assert.StartsWith("height.png (4m/px", source);
        Assert.InRange(patches.Length, 1, 15000);
        Assert.Contains(patches, patch => patch.Min.X % 16f != 0f || patch.Min.Y % 16f != 0f);

        // Mixed 16 m land/sea cells at the Key Lento dock used to lose their submerged parts.
        bool HasWater(float x, float y) => patches.Any(patch =>
            x > patch.Min.X && x < patch.Max.X && y > patch.Min.Y && y < patch.Max.Y);
        Assert.True(HasWater(-2358f, -5506f));
        Assert.True(HasWater(-2374f, -5530f));
        Assert.False(HasWater(-2350f, -5530f));
    }

    [SkippableFact]
    public void Index_Counts_MatchSixng()
    {
        var idx = Open().ReadIndex();
        Assert.Equal(30789, idx.Count);                                   // "map_files"; exportacao de placements
        Assert.Equal(2250722, idx.Sum(i => i.Entities));                  // "entities"
        Assert.Equal(2249327, idx.Sum(i => i.Resolved));                  // "resolved"
        Assert.Equal(1670435, idx.Where(i => i.Space == MapSpace.World).Sum(i => i.Entities));
        Assert.Equal(540665, idx.Where(i => i.Space == MapSpace.Interior).Sum(i => i.Entities));
        Assert.Equal(39622, idx.Where(i => i.Space == MapSpace.Group).Sum(i => i.Entities));
    }

    [SkippableFact]
    public void MapFile_Entities_Coordinates()
    {
        var f = Open().ReadMapFile("levels.rpf@20b19c010");
        Assert.Equal(MapSpace.World, f.Space);
        Assert.Equal(610, f.Entities.Count);
        Assert.Equal(0xd8d746aau, f.NameHash);
        Assert.Equal(0x5253b3dcu, f.ParentHash);

        var e0 = f.Entities[0];
        Assert.Equal("bk_04_ext_ph_cladding_balcb_dmg", e0.Name);
        Assert.Equal(4997020u, e0.Archetype);
        Assert.Equal("levels.rpf@1ecb29010", e0.ModelId);
        Near(new Vector3(-20.59557342529297f, -934.907958984375f, 187.85092163085938f), e0.Position);
        Assert.Equal("ORPHAN_HD", e0.Lod.Level);
        Assert.Equal(68f, e0.Lod.EffectiveLodDist);

        var e100 = f.Entities[100];
        Assert.Equal("mint_sprinkler_concealed_01a", e100.Name);
        Near(new Vector3(2.8632049560546875f, -924.1756591796875f, 192.330810546875f), e100.Position);
        Assert.Equal(-0.22069700062274933f, e100.Rotation.Z, 5);
        Assert.Equal(0.9753419756889343f, e100.Rotation.W, 5);

        var e609 = f.Entities[609];
        Assert.Equal("prop_am_wood_planks_01a", e609.Name);
        Near(new Vector3(-157.9096221923828f, -928.475341796875f, 8.575202941894531f), e609.Position);
        Assert.Equal("HD", e609.Lod.Level);
    }

    [SkippableFact]
    public void Sector60m_Cell_PlacementCount()
    {
        var dump = Open();
        var grid = dump.ReadSectorGrid();
        var (cx, cy) = grid.CellOf(-20.59557f, -934.90796f);              // entidade 0 do arquivo acima
        Assert.Equal((-1, -16), (cx, cy));
        Assert.True(grid.Contains(cx, cy));

        var (x0, y0, x1, y1) = grid.WorldBox(cx, cy);
        var files = dump.ReadIndex().Where(i => i.Space == MapSpace.World && i.Intersects(x0, y0, x1, y1)).ToList();
        Assert.Equal(210, files.Count);
        int n = 0;
        foreach (var fi in files)
            foreach (var e in dump.ReadMapFile(fi.Id).Entities)
                if (grid.CellOf(e.Position.X, e.Position.Y) == (cx, cy)) n++;
        Assert.Equal(5120, n);
    }

    [SkippableFact]
    public void SectorGrid_Dimensions()
    {
        var g = Open().ReadSectorGrid();
        Assert.Equal(60f, g.CellM);
        Assert.Equal(26212, g.CellCount);
        Assert.Equal(26212, g.Cells.Count);
        Assert.Equal(5313, g.BundleCount);
        Assert.Equal((-200, -140, 79, 172), (g.MinX, g.MinY, g.MaxX, g.MaxY));
        Assert.Equal(new SectorCell(0, 0, 2052268147u, 0), g.Cells[0]);
        Assert.Equal((-1, 0), g.CellOf(-0.5f, 0.5f));                     // floor, nao truncamento
        Assert.True(g.Cells.All(c => c.X >= g.MinX && c.X <= g.MaxX && c.Y >= g.MinY && c.Y <= g.MaxY));
    }

    [SkippableFact]
    public void Interiors_Count_MatchSixng()
    {
        var its = Open().ReadInteriors();
        Assert.Equal(2590, its.Count);                                    // "instances"; exportacao de interiors
        Assert.Equal(453463, its.Sum(i => i.EntityCount));
        var i0 = its[0];
        Assert.Equal(0x5c573267u, i0.Archetype);
        Assert.Equal("levels.rpf@1e1c8f010", i0.InteriorFile);
        Assert.Equal("levels.rpf@1e0c32010", i0.Map);
        Near(new Vector3(-2820.419921875f, -823.35791015625f, 4.129683017730713f), i0.Position);
    }

    [SkippableFact]
    public void LodLinks_Counts_MatchSixng()
    {
        var dump = Open();
        Assert.Equal(278174, dump.ReadArchetypeLods().Count);             // "archetypes"; exportacao de lod-links
        // The per-file parent table is an optional import; Vanta's own build keeps the parents in the placements.
        var parents = dump.ReadLodParents().ToList();
        if (parents.Count > 0)
        {
            Assert.Equal(1266660, parents.Count);
            Assert.Equal(1052090, parents.Count(p => p.Kind == "batch"));     // resolved 1.040.754 + ambiguous_resolved 11.336
            Assert.Equal(214570, parents.Count(p => p.Kind == "entity"));     // by_parent_hash 6.949 + by_position 14.535 + by_region 193.086

            var p0 = parents[0];
            Assert.Equal("levels.rpf@1e0bed010", p0.ChildMap);
            Assert.Equal("levels.rpf@1e0bee010", p0.ParentMap);
            Assert.Equal((0, 0, 4), (p0.ChildIndex, p0.Batch, p0.Instance));
        }

        // o mesmo vinculo, fundido na entidade
        var child = dump.ReadMapFile("levels.rpf@1e0bed010").Entities[0];
        Assert.Equal("batch_instance", child.Lod.ParentLink);
        Assert.Equal(4, child.Lod.ParentInstance);
        Assert.Equal("levels.rpf@1e0bee010", child.Lod.Parent.ParentMap);
    }

    [SkippableFact]
    public void Batches_BinaryRoundTrip()
    {
        var dump = Open();
        Skip.IfNot(File.Exists(dump.BatchesPath) && File.Exists(dump.PropsBinPath), "batches.jsonl nao gerado");
        var batches = dump.ReadBatches().ToList();
        Assert.NotEmpty(batches);
        var prop = batches.First(b => b.Kind == "prop" && b.Count > 0);
        var inst = dump.ReadProps(prop);
        Assert.Equal(prop.Count, inst.Length);
        // as instancias de um batch caem na caixa dele (com folga de 1 m) e a escala e finita
        foreach (var i in inst)
        {
            Assert.InRange(i.Position.X, prop.BoundsMin.X - 1, prop.BoundsMax.X + 1);
            Assert.InRange(i.Position.Y, prop.BoundsMin.Y - 1, prop.BoundsMax.Y + 1);
            Assert.True(float.IsFinite(i.Scale.X));
        }
        var grass = batches.FirstOrDefault(b => b.Kind == "grass" && b.Count > 0);
        if (grass != null)
        {
            var g = dump.ReadGrass(grass);
            Assert.Equal(grass.Count, g.Length);
            Assert.All(g, x => Assert.True(x.Normal.Z >= 0));
        }
    }

    [Fact]
    public void Streaming_PrioritizesNearbyDetailOverTheSkyline()
    {
        int distantSkyline = MapStreamer.GetLoadPriority(2, 800f, 2500f);
        int nearbyDetail = MapStreamer.GetLoadPriority(0, 15f, 30f);
        Assert.True(MapStreamer.GetLoadPriority(0, 115f, 100f) < nearbyDetail);
        Assert.True(nearbyDetail < distantSkyline);
        Assert.True(MapStreamer.GetLoadPriority(0, 40f, 0f) < distantSkyline);
        Assert.True(MapStreamer.GetLoadPriority(0, 160f, 60f) > distantSkyline);
        // Coarse ground closes the hole in the sea before the nearby detail; finer ground keeps its place.
        Assert.True(MapStreamer.GetLoadPriority(4, 900f, 2500f, terrain: true) < nearbyDetail);
        Assert.Equal(distantSkyline, MapStreamer.GetLoadPriority(3, 800f, 2500f, terrain: true));
    }

    [SkippableFact]
    public void Streaming_PacksGrassForGpuInstancingAtWorldPositions()
    {
        var dump = Open();
        Skip.IfNot(File.Exists(dump.GrassBinPath), "batch_grass.bin ausente");
        var source = dump.ReadBatches().First(batch => batch.Name == "veg_grass_lux_cut_01" && batch.Kind == "grass");
        var instances = dump.ReadGrass(source);
        var entity = GTA6Map.CreateGrassEntity(source, new Piece(), instances);
        var batch = entity.Batch;

        Assert.True(entity.EditorLocked);
        Assert.True(entity.NeedsRenderable);
        Assert.Equal(2, batch.InstanceLayout);
        Assert.Equal(source.Count, batch.InstanceCount);
        Assert.Equal(source.Count * 16, batch.Data.Length);
        var positions = batch.GetInstancePositions();
        for (int i = 0; i < instances.Length; i++)
        {
            Assert.InRange(Vector3.Distance(instances[i].Position, positions[i]), 0f, 0.005f);
            var packed = Assert.IsType<EntityBatchInstance2>(batch.GetInstance(i));
            Assert.Equal(instances[i].Scale, packed.Scale);
            Assert.Equal(instances[i].Ao, packed.ParamX);
        }
    }

    [Fact]
    public void MapCache_ParseModelId_And_LodFiltering()
    {
        Assert.True(GTA6MapFileCache.TryParseModelId("levels.rpf@1ecb29010", out var arch, out var off));
        Assert.Equal("levels.rpf", arch);
        Assert.Equal(0x1ecb29010L, off);
        Assert.True(GTA6MapFileCache.TryParseModelId("levels.rpf@204cf3010#bk_04_highrise_lod", out var dArch, out var dOff, out var dMem));
        Assert.Equal("levels.rpf", dArch);
        Assert.Equal(0x204cf3010L, dOff);
        Assert.Equal("bk_04_highrise_lod", dMem);
        Assert.Equal(0x204cf3010L, MapStreamer.ModelOffset("levels.rpf@204cf3010#bk_04_highrise_lod"));
        Assert.False(GTA6MapFileCache.TryParseModelId("invalid_no_at", out _, out _));

        var hd = new MapEntity { ModelId = "levels.rpf@1ecb29010", Render = true, Lod = new EntityLod { Level = "HD", EffectiveLodDist = 120f } };
        Assert.True(GTA6Map.ShouldRenderAtDistance(hd, 50f, 350f, out var eff));
        Assert.Equal(120f, eff);
        Assert.False(GTA6Map.ShouldRenderAtDistance(hd, 130f, 350f, out _));

        var lod = new MapEntity { ModelId = "levels.rpf@1ecb29010", Render = true, Lod = new EntityLod { Level = "LOD", EffectiveLodDist = 400f, ChildLodDist = 100f } };
        Assert.False(GTA6Map.ShouldRenderAtDistance(lod, 40f, 350f, out _));   // inside HD child range -> hidden
        Assert.True(GTA6Map.ShouldRenderAtDistance(lod, 120f, 350f, out _));   // outside HD child range -> shown
        Assert.False(GTA6Map.ShouldRenderAtDistance(lod, 360f, 350f, out _));  // beyond maxDrawDist -> culled
    }

    static void Near(Vector3 expected, Vector3 actual)
    {
        Assert.Equal(expected.X, actual.X, 4);
        Assert.Equal(expected.Y, actual.Y, 4);
        Assert.Equal(expected.Z, actual.Z, 4);
    }
}
