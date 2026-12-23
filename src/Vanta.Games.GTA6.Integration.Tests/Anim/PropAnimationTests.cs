using System;
using System.Buffers.Binary;
using System.IO;
using System.Linq;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Anim;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.Integration.Toc;
using Vanta.Games.GTA6.RPF9;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Anim;

/// <summary>Drawable-to-bone link, rigid preview meshes and the map clip catalog (props that play their own clip).</summary>
[Trait("Category", "Anim")]
public class PropAnimationTests
{
    static Gta6DecodedSkeleton ThreeBones()
    {
        var s = new Gta6DecodedSkeleton { Name = "prop_skel" };
        s.Bones.Add(new Gta6DecodedBone { Index = 0, Name = "root", Hash32 = NameHash.Joaat("root"), ParentIndex = -1 });
        s.Bones.Add(new Gta6DecodedBone { Index = 1, Name = "blade", Hash32 = NameHash.Joaat("blade"), ParentIndex = 0, Position = new Vector3(0, 0, 1), BindPoseInv = Matrix4x4.CreateTranslation(0, 0, -1) });
        s.Bones.Add(new Gta6DecodedBone { Index = 2, Name = "tail", Hash32 = NameHash.Joaat("tail"), ParentIndex = 0, Position = new Vector3(1, 0, 0), BindPoseInv = Matrix4x4.CreateTranslation(-1, 0, 0) });
        return s;
    }

    static Gta6DecodedGeometry Triangle(string name, ushort[] joints = null)
    {
        var g = new Gta6DecodedGeometry
        {
            HasSkinning = joints != null,
            Name = name, LodIndex = 0, GeomIndex = 0, ShaderIndex = 0, RenderBucket = 1,
            Positions = new[] { new Vector3(0, 0, 1), new Vector3(1, 0, 1), new Vector3(0, 1, 1) },
            Normals = new[] { Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ },
            Uv0 = new Vector2[3], Colors0 = new[] { 0xffffffffu, 0xffffffffu, 0xffffffffu },
            Indices = new ushort[] { 0, 1, 2 },
        };
        if (joints != null)
        {
            g.Joints0 = joints;
            g.Weights0 = new byte[joints.Length];
            for (int v = 0; v < joints.Length / 4; v++) g.Weights0[v * 4] = 255;
        }
        return g;
    }

    // ---- model bone mask (+0x14 count == skeleton bones, +0x28 pointer to the bit mask) ----

    static byte[] ModelWithMask(int skeletonBones, ushort count, uint mask)
    {
        var d1 = new byte[0x80];
        BinaryPrimitives.WriteUInt16LittleEndian(d1.AsSpan(0x14), count);
        BinaryPrimitives.WriteUInt64LittleEndian(d1.AsSpan(0x28), 0x50000000UL + 0x40);
        BinaryPrimitives.WriteUInt32LittleEndian(d1.AsSpan(0x40), mask);
        return d1;
    }

    [Fact]
    public void BoneMask_ReadWhenCountIsTheSkeletonCount()
    {
        Assert.Equal(new uint[] { 0b100 }, Gta6DrawableDecoder.ReadModelBoneMask(ModelWithMask(3, 3, 0b100), 0, 3));
        Assert.Null(Gta6DrawableDecoder.ReadModelBoneMask(ModelWithMask(3, 2, 0b100), 0, 3)); // a ped palette, not a mask
        Assert.Null(Gta6DrawableDecoder.ReadModelBoneMask(ModelWithMask(3, 3, 0b1000), 0, 3)); // bit past the skeleton
        Assert.Null(Gta6DrawableDecoder.ReadModelBoneMask(ModelWithMask(3, 3, 0b100), 0, 0)); // no skeleton
    }

    [Fact]
    public void BoneMask_SingleBitBindsAJointlessGeometryToThatBone()
    {
        Assert.Equal(2, Gta6DrawableDecoder.SingleMaskBone(new uint[] { 0b100 }));
        Assert.Equal(33, Gta6DrawableDecoder.SingleMaskBone(new uint[] { 0, 0b10 }));
        Assert.Equal(-1, Gta6DrawableDecoder.SingleMaskBone(new uint[] { 0b110 }));
        Assert.Equal(-1, Gta6DrawableDecoder.SingleMaskBone(new uint[] { 0 }));

        var g = Triangle("rigid");
        g.ModelBoneMask = new uint[] { 0b100 };
        Gta6DrawableDecoder.BindRigidToMaskBone(g);
        Assert.Equal(2, g.RigidMaskBone);
        Assert.False(g.HasSkinning);
        Assert.All(Enumerable.Range(0, 3), v => { Assert.Equal(2, g.Joints0[v * 4]); Assert.Equal(255, g.Weights0[v * 4]); });

        var several = Triangle("several");
        several.ModelBoneMask = new uint[] { 0b110 };
        Gta6DrawableDecoder.BindRigidToMaskBone(several);
        Assert.Null(several.Joints0);
        Assert.Equal(-1, several.RigidMaskBone);
    }

    // ---- preview: a mesh on one bone keeps its layout and is drawn on that bone ----

    [Fact]
    public void SkinPreview_MeshOnOneBoneIsDrawnRigidlyOnIt()
    {
        var d = new Gta6DecodedDrawable { Name = "prop_test_fan", Skeleton = ThreeBones() };
        d.Geometries.Add(Triangle("blade", new ushort[] { 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0 }));
        var piece = Gta6DrawableDecoder.BuildPiece(d);
        string layout = piece.AllModels.SelectMany(m => m.Meshes).Single().VertexLayout.SemanticsString;
        var r = NativeSkinPreview.Apply(d, piece);
        Assert.True(r.RigidMeshes == 1, string.Join("; ", r.Notes));
        Assert.Equal(0, r.StaticMeshes);
        var mesh = piece.AllModels.SelectMany(m => m.Meshes).Single();
        Assert.False(mesh.IsSkin);
        Assert.Equal(0, mesh.BoneIndex);
        Assert.Equal(MeshRigMode.MeshRig, mesh.RigMode);
        Assert.True(mesh.Rig.IsSkin); // model-space vertices: the skin matrix leaves them in place at rest
        Assert.Equal(new[] { 1 }, mesh.Rig.BoneIndexes);
        Assert.Equal(layout, mesh.VertexLayout.SemanticsString);
    }

    [Fact]
    public void SkinPreview_MeshOnSeveralBonesIsSkinned()
    {
        var d = new Gta6DecodedDrawable { Name = "prop_test_pump", Skeleton = ThreeBones() };
        d.Geometries.Add(Triangle("parts", new ushort[] { 1, 0, 0, 0, 2, 0, 0, 0, 2, 0, 0, 0 }));
        var piece = Gta6DrawableDecoder.BuildPiece(d);
        var r = NativeSkinPreview.Apply(d, piece);
        Assert.True(r.SkinnedMeshes == 1, string.Join("; ", r.Notes));
        var mesh = piece.AllModels.SelectMany(m => m.Meshes).Single();
        Assert.True(mesh.IsSkin);
        Assert.Equal(new[] { 1, 2 }, mesh.Rig.BoneIndexes);
    }

    [Fact]
    public void SkinPreview_KnowsTheRichLayout()
    {
        Assert.True(NativeSkinPreview.SupportsLayout("PNCTX"));
        Assert.True(NativeSkinPreview.SupportsLayout("PNCCCTTTX"));
        Assert.False(NativeSkinPreview.SupportsLayout("PNTX"));
    }

    // ---- map clip catalog ----

    [Fact]
    public void Catalog_FindsClipsByModelName()
    {
        var a = new MapClipDictionary("levels.rpf", "am_fixtures_clip", 0x1010, 4096, new[] { "prop_am_fan_ceiling_01a", "prop_am_fan_wall_01a" });
        var b = new MapClipDictionary("levels.rpf", "am_farm_clip", 0x2010, 2048, new[] { "prop_am_windpump_01a" });
        var catalog = new MapClipCatalog(new[] { b, a });
        Assert.Equal("am_farm_clip", catalog.Dictionaries[0].Name);
        var hit = Assert.Single(catalog.FindModelClips("PROP_AM_FAN_WALL_01A"));
        Assert.Same(a, hit.Dictionary);
        Assert.Equal(1, hit.ClipIndex);
        Assert.Single(catalog.FindModelClips("prop_am_windpump_01a_lod.ydr"));
        Assert.Empty(catalog.FindModelClips("prop_am_bench_01a"));
        Assert.Empty(catalog.FindModelClips(""));
    }

    [Fact]
    public void Catalog_CacheTextRoundTrips()
    {
        var list = new[]
        {
            new MapClipDictionary("levels.rpf", "am_fixtures_clip", 0xfc0c16010, 123456, new[] { "a", "b_c" }),
            new MapClipDictionary("levels.rpf", "empty_clip", 0x10, 16, Array.Empty<string>()),
        };
        var back = MapClipCatalog.Read(MapClipCatalog.Write(list).ToList(), "levels.rpf");
        Assert.Equal(2, back.Count);
        Assert.Equal(list[0].Offset, back[0].Offset);
        Assert.Equal(list[0].StoredSize, back[0].StoredSize);
        Assert.Equal(list[0].Clips, back[0].Clips);
        Assert.Empty(back[1].Clips);
        Assert.Throws<InvalidDataException>(() => MapClipCatalog.Read(new[] { "vanta-map-clips 0" }, "levels.rpf"));
    }

    [Fact]
    public void Catalog_ResourcesAreTypedEntriesOfEveryTable()
    {
        var toc = new TocArchive
        {
            Archive = "levels.rpf",
            Tables = new[]
            {
                new TocTable { Base = 0, Entries = new[] { new TocEntry { Offset = 0x100, StoredSize = 32, ResourceType = 67 }, new TocEntry { Offset = 0x200, ResourceType = 2 } } },
                new TocTable { Base = 0x10000, Entries = new[] { new TocEntry { Offset = 0x300, StoredSize = 64, ResourceType = 67 }, new TocEntry { Offset = 0x400, ResourceType = 67, KeyId = 1 } } },
            },
        };
        var r = MapClipCatalog.ClipResources(toc);
        Assert.Equal(new[] { (0x110L, 32L), (0x10310L, 64L) }, r.ToArray());
    }

    // ---- game files: the farm wind pump plays its own clip ----

    [SkippableFact]
    public void Game_WindPumpPlaysItsOwnClip()
    {
        TestEnv.RequireGame();
        TestEnv.RequireDumps();
        string path = Path.Combine(TestEnv.GameDir, "levels.rpf");
        var toc = new JsonTocProvider(TestEnv.DumpsDir).Get("levels.rpf");
        Skip.If(toc == null, "no levels.rpf TOC dump");
        var catalog = new MapClipCatalog(MapClipCatalog.LoadArchive(path, toc, MapClipCatalog.DefaultCacheDirectory()));
        Assert.True(catalog.Dictionaries.Count > 100, $"{catalog.Dictionaries.Count} clip dictionaries");
        var hit = Assert.Single(catalog.FindModelClips("prop_am_windpump_01a"));
        Assert.Equal("am_farm_clip", hit.Dictionary.Name);

        var rpf = new Rpf9File(path, "levels.rpf") { IsConsoleTiled = true };
        var (d1, d2) = rpf.LoadResourceSegments(0x106e54b010L);
        var decoded = Gta6DrawableDecoder.DecodeDrawable(d1, d2, "prop_am_windpump_01a");
        Assert.NotNull(decoded?.Skeleton);
        var piece = Gta6DrawableDecoder.BuildPiece(decoded);
        var skin = NativeSkinPreview.Apply(decoded, piece);
        Assert.True(skin.StaticMeshes == 0, string.Join("; ", skin.Notes));
        Assert.True(skin.SkinnedMeshes + skin.RigidMeshes > 0);

        var dict = ClipDictionaryLoader.Load(path, hit.Dictionary.Offset, hit.Dictionary.StoredSize);
        var clip = NativeClipPlayback.ClipAt(dict, hit.ClipIndex);
        Assert.Equal(NameHash.Joaat("prop_am_windpump_01a"), clip.Hash);
        var m = NativeClipPlayback.Match(dict, clip, decoded.Skeleton);
        Assert.Equal(m.ClipBones, m.MatchedBones);
        var info = NativeClipPlayback.CreatePreview(dict, clip, piece, decoded.Skeleton);
        var entity = new Entity(piece);
        var anim = info.CreateAnimator(entity);
        entity.Animator = anim;
        anim.Playing = true;
        anim.Update(0);
        var before = entity.Skeleton.Bones.Select(b => b.AnimTransform).ToArray();
        anim.Update(Math.Min(0.5f, info.Duration / 3));
        var after = entity.Skeleton.Bones.Select(b => b.AnimTransform).ToArray();
        Assert.Contains(Enumerable.Range(0, before.Length), i => !before[i].Equals(after[i]));
    }
}
