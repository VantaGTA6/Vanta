using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.Integration.Ped;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Ped;

/// <summary>Offline tests of the native ped assembly logic: synthetic skeletons and drawables, no game files.</summary>
public class PedAssemblyTests
{
    static Matrix4x4 InvAt(Vector3 p) => Matrix4x4.CreateTranslation(-p); // inverse bind of a bone at p (row vectors)

    static Gta6DecodedSkeleton Master()
    {
        var s = new Gta6DecodedSkeleton { Name = "ambient_femalebody" };
        void Add(string n, int parent, Vector3 at) => s.Bones.Add(new Gta6DecodedBone { Index = s.Bones.Count, Name = n, Hash32 = NameHash.Joaat(n), ParentIndex = parent, BindPoseInv = InvAt(at) });
        Add("SKEL_ROOT", -1, Vector3.Zero);
        Add("SKEL_Pelvis", 0, new Vector3(0, 0, 1));
        Add("SKEL_Spine0", 1, new Vector3(0, 0, 1.1f));
        Add("PH_GroundReference", -1, Vector3.Zero);
        return s;
    }

    static Gta6DecodedGeometry Tri(string name, int shader, uint[] palette, ushort joint = 0) => new()
    {
        Name = name, ShaderIndex = shader, Positions = new[] { Vector3.Zero, Vector3.UnitX, Vector3.UnitY },
        Indices = new ushort[] { 0, 1, 2 }, BonePalette = palette,
        Joints0 = new ushort[] { joint, 0, 0, 0, joint, 0, 0, 0, joint, 0, 0, 0 }, Weights0 = new byte[] { 255, 0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0 },
    };

    static Gta6DecodedDrawable Part(string name, params Gta6DecodedGeometry[] g)
    {
        var d = new Gta6DecodedDrawable { Name = name, LayoutKind = "ped" };
        d.Geometries.AddRange(g);
        foreach (var x in g.Select(x => x.ShaderIndex).Distinct()) d.ShaderSamplers[x] = new Dictionary<int, ulong> { [0] = 0x1000UL + (ulong)x };
        return d;
    }

    static PedComponent Comp(string drawable, string foundBy = "name", int candidates = 1)
    {
        var p = new LookPart { Slot = PedLook.SlotOfDrawable(drawable), Drawable = drawable, FoundBy = foundBy };
        return new PedComponent(p, Enumerable.Range(0, candidates).Select(i => new PedPartCandidate($"packs.rpf@{i + 1:x}", "packs.rpf", i + 1, drawable)));
    }

    static uint J(string n) => NameHash.Joaat(n);

    [Fact]
    public void Evidence_FollowsTheIdentityPolicy()
    {
        Assert.Equal(PartEvidence.Confirmed, Comp("a_head_fr1_000", "name").Evidence);
        Assert.Equal(PartEvidence.Confirmed, Comp("a_head_fr1_000", "asset id (name)").Evidence);
        Assert.Equal(PartEvidence.Provisional, Comp("hand_fr1_000_nude_cull", "textures").Evidence);
        Assert.Equal(PartEvidence.Unresolved, Comp("x_head_fr1_000", "name", 0).Evidence);

        var c = Comp("a_head_fr1_000", "name", 3);
        Assert.Equal(PartEvidence.Ambiguous, c.Evidence);
        c.ChooseByRank(c.Candidates[0], "LOD rank 1 of 3");
        Assert.Equal(PartEvidence.Provisional, c.Evidence); // a ranking is never proof, even for a named item
        Assert.Contains("LOD rank 1 of 3", c.EvidenceText);
        c.Choose(c.Candidates[2]);
        Assert.Equal(PartEvidence.UserChosen, c.Evidence);
        c.ClearChoice();
        Assert.Equal(PartEvidence.Ambiguous, c.Evidence);
    }

    [Fact]
    public void Assemble_MergesGeometryAndShadersOnTheMasterSkeleton()
    {
        var head = Part("ped_head_fr1_000", Tri("g0", 0, new[] { J("SKEL_Spine0") }));
        var pants = Part("pantscargo_fr1_000", Tri("g0", 0, new[] { J("SKEL_Pelvis") }), Tri("g1", 1, new[] { J("SKEL_Pelvis") }));
        var r = PedAssembler.Assemble("ped", Master(), new[] { new PedPartInput(Comp(head.Name), head), new PedPartInput(Comp(pants.Name), pants) });
        var d = r.Drawable;
        Assert.Equal(4, d.Skeleton!.Bones.Count);
        Assert.Equal(3, d.Geometries.Count);
        Assert.Equal(new[] { "ped_head_fr1_000/geom00", "pantscargo_fr1_000/geom00", "pantscargo_fr1_000/geom01" }, d.Geometries.Select(g => g.Name));
        Assert.Equal(new[] { 0, 1, 2 }, d.Geometries.Select(g => g.ShaderIndex));
        Assert.Equal(3, d.ShaderSamplers.Count);
        Assert.Equal(0x1001UL, d.ShaderSamplers[2][0]); // pants shader 1 kept its texture
        Assert.Equal(J("SKEL_Spine0"), d.Geometries[0].BonePalette![0]);
        Assert.Equal(0, r.UnresolvedInfluences);
        Assert.Empty(r.AddedBones);
    }

    [Fact]
    public void HelperBones_AttachUnderTheSharedParentWithParentRelativeBind()
    {
        // own tree GM_A (root, hangs from SKEL_Pelvis) -> GM_B; stored binds are relative to SKEL_Pelvis
        var own = new List<PedOwnBone>
        {
            new("GM_A", -1, J("SKEL_Pelvis"), InvAt(new Vector3(0.1f, 0, 0))),
            new("GM_B", 0, 0, InvAt(new Vector3(0.2f, 0, 0))),
        };
        var shirt = Part("shirt_fr1_000", Tri("g0", 0, new[] { J("SKEL_Pelvis"), J("GM_B") }, joint: 1));
        var r = PedAssembler.Assemble("ped", Master(), new[] { new PedPartInput(Comp(shirt.Name), shirt, own) });
        var sk = r.Drawable.Skeleton!;
        Assert.Equal(6, sk.Bones.Count);
        var a = sk.Bones.Single(b => b.Name == "GM_A");
        var b = sk.Bones.Single(b => b.Name == "GM_B");
        Assert.Equal("SKEL_Pelvis", sk.Bones[a.ParentIndex].Name);
        Assert.Equal(a.Index, b.ParentIndex);
        // model-space position = pelvis (0,0,1) + stored local offset
        Matrix4x4.Invert(a.BindPoseInv, out var ab);
        Matrix4x4.Invert(b.BindPoseInv, out var bb);
        Assert.Equal(new Vector3(0.1f, 0, 1), ab.Translation);
        Assert.Equal(new Vector3(0.2f, 0, 1), bb.Translation);
        Assert.Equal(J("GM_B"), r.Drawable.Geometries[0].BonePalette![1]);
        Assert.Equal(0, r.UnresolvedInfluences);
        Assert.Equal(2, r.AddedBones.Count);
        // at rest an added bone moves the vertices exactly as its parent does: its place under the parent matches its bind
        var added = r.Drawable.Skeleton.ToEngineSkeleton().Bones.Where(x => x.Name.StartsWith("GM_")).ToList();
        Assert.Equal(2, added.Count);
        Assert.All(added, x => Assert.True(System.Numerics.Vector3.Distance(x.SkinTransform.Translation, x.Parent.SkinTransform.Translation) < 1e-4f, x.Name));
        Assert.Contains("GM_A < SKEL_Pelvis", r.AddedBones[0]);
    }

    [Fact]
    public void HelperBones_SameNameDifferentBind_IsRenamedPerPart_AndIdenticalIsShared()
    {
        var ownA = new List<PedOwnBone> { new("GM_X", -1, J("SKEL_Pelvis"), InvAt(new Vector3(0.1f, 0, 0))) };
        var ownB = new List<PedOwnBone> { new("GM_X", -1, J("SKEL_Pelvis"), InvAt(new Vector3(0.3f, 0, 0))) };
        var ownC = new List<PedOwnBone> { new("GM_X", -1, J("SKEL_Pelvis"), InvAt(new Vector3(0.1f, 0, 0))) };
        var p0 = Part("top_fr1_000", Tri("g", 0, new[] { J("GM_X") }));
        var p1 = Part("pants_fr1_000", Tri("g", 0, new[] { J("GM_X") }));
        var p2 = Part("coat_fr1_000", Tri("g", 0, new[] { J("GM_X") }));
        var r = PedAssembler.Assemble("ped", Master(), new[]
        {
            new PedPartInput(Comp(p0.Name), p0, ownA), new PedPartInput(Comp(p1.Name), p1, ownB), new PedPartInput(Comp(p2.Name), p2, ownC),
        });
        var names = r.Drawable.Skeleton!.Bones.Select(b => b.Name).ToList();
        Assert.Contains("GM_X", names);
        Assert.Contains("GM_X.1", names);
        Assert.Equal(6, names.Count); // master 4 + GM_X + GM_X.1 (coat shares GM_X)
        Assert.Equal(J("GM_X"), r.Drawable.Geometries[0].BonePalette![0]);
        Assert.Equal(J("GM_X.1"), r.Drawable.Geometries[1].BonePalette![0]);
        Assert.Equal(J("GM_X"), r.Drawable.Geometries[2].BonePalette![0]);
    }

    [Fact]
    public void UnknownPaletteBones_AreCountedAsUnresolved_AndUnattachedRootsKeepTheirBind()
    {
        var own = new List<PedOwnBone> { new("ACC_Watch", -1, J("NoSuchBone"), InvAt(new Vector3(5, 0, 0))) };
        var watch = Part("watch_fr1_000", Tri("g", 0, new[] { J("Missing_Bone") }));
        var r = PedAssembler.Assemble("ped", Master(), new[] { new PedPartInput(Comp(watch.Name), watch, own) });
        Assert.Equal(3, r.UnresolvedInfluences);
        Assert.Equal(0u, r.Drawable.Geometries[0].BonePalette![0]);
        var w = r.Drawable.Skeleton!.Bones.Single(b => b.Name == "ACC_Watch");
        Assert.Equal(-1, w.ParentIndex);
        Matrix4x4.Invert(w.BindPoseInv, out var bind);
        Assert.Equal(new Vector3(5, 0, 0), bind.Translation);
        Assert.Contains(r.Parts[0].Notes, n => n.Contains("unattached"));
    }

    [Fact]
    public void DisabledAndUnchosenParts_AreLeftOut()
    {
        var a = Part("a_fr1_000", Tri("g", 0, new[] { J("SKEL_ROOT") }));
        var b = Part("b_fr1_000", Tri("g", 0, new[] { J("SKEL_ROOT") }));
        var ca = Comp(a.Name); ca.Enabled = false;
        var r = PedAssembler.Assemble("ped", Master(), new[] { new PedPartInput(ca, a), new PedPartInput(Comp(b.Name), b) });
        Assert.Single(r.Parts);
        Assert.Equal("b_fr1_000", r.Parts[0].Drawable);
    }

    [Fact]
    public void TextureRemap_AndTintRow_AreApplied()
    {
        var d = Part("shirt_fr1_000", Tri("g", 0, new[] { J("SKEL_ROOT") }));
        d.ShaderSamplers[0][1] = 0xABCDUL; // palette slot
        var rgba = new byte[2 * 3 * 4];
        for (int i = 0; i < rgba.Length; i++) rgba[i] = (byte)(i / 8); // row r filled with r
        d.EmbeddedTextures[0xABCDUL] = new Gta6EmbeddedTexture(0xABCDUL, 2, 3, rgba);
        var c = Comp(d.Name);
        c.Part.TexRemap.Add(("0000000000001000", "00000000000099aa"));
        c.TintRow = 2;
        var r = PedAssembler.Assemble("ped", Master(), new[] { new PedPartInput(c, d) });
        Assert.Equal(0x99AAUL, r.Drawable.ShaderSamplers[0][0]);
        Assert.Equal(2, r.Drawable.EmbeddedTextures[0xABCDUL].Rgba[0]);
        Assert.Equal(3, r.Parts[0].TintRows);
        Assert.Equal(0, d.EmbeddedTextures[0xABCDUL].Rgba[0]); // the source is not modified
    }

    [Fact]
    public void AssembledDrawable_ExportsAsOneSkinnedGlb()
    {
        var own = new List<PedOwnBone> { new("GM_A", -1, J("SKEL_Pelvis"), InvAt(new Vector3(0.1f, 0, 0))) };
        var p = Part("shirt_fr1_000", Tri("g", 0, new[] { J("SKEL_Pelvis"), J("SKEL_Spine0"), J("GM_A") }, joint: 2));
        var r = PedAssembler.Assemble("ped", Master(), new[] { new PedPartInput(Comp(p.Name), p, own) });
        var path = Path.Combine(Path.GetTempPath(), "vanta_ped_unit", "ped.glb");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var stats = Gta6GltfConverter.ExportGlb(r.Drawable, path, new Gta6GltfConverter.GlbExportOptions { Skin = true });
        Assert.Equal(5, stats.Joints);
        Assert.Equal(1, stats.SkinnedMeshes);
    }

    [Fact]
    public void SkeletonSource_FollowsTheBodyFit()
    {
        Assert.Equal("ambient_femalebody", PedSkeletonSource.BodyFor("fr1"));
        Assert.Equal("ambient_femalebody", PedSkeletonSource.BodyFor(null));
        Assert.Equal("ambient_malebody", PedSkeletonSource.BodyFor("mr1"));
        Assert.Equal("ambient_kidbody", PedSkeletonSource.BodyFor("mk1"));
        Assert.Equal("ambient_infantbody", PedSkeletonSource.BodyFor("fi1"));
    }

    [Theory]
    [InlineData("crm_dog_boxer_m_00", null, "crm_dog_boxer_m_00")]
    [InlineData("CRB_Crow_American_M_00", null, "crb_crow_american_m_00")]
    [InlineData("a_somebody", "mr1", "ambient_malebody")]
    [InlineData("a_somebody", null, "ambient_femalebody")]
    public void SkeletonSource_AnAnimalHasItsOwn(string model, string? fit, string source) => Assert.Equal(source, PedSkeletonSource.For(model, fit));
}

public class PedCatalogTests
{
    [Fact]
    public void ModelOf_TakesTheTokensBeforeItemAndFit()
    {
        Assert.Equal("player_story000_00", PedCatalog.ModelOf("player_story000_00_head_fr1_lat_000_m"));
        Assert.Equal("cs_ali_00", PedCatalog.ModelOf("cs_ali_00_jacket_mr1_000.ydr"));
        Assert.Null(PedCatalog.ModelOf("braceletchain_fr1_004_small_ws00_full")); // shared clothing, no model
        Assert.Null(PedCatalog.ModelOf("char_head_fr1_000"));
        Assert.Null(PedCatalog.ModelOf("prop_bin_01"));
        // the parts of an animal have no body fit
        Assert.Equal("crm_dog_boxer_m_00", PedCatalog.ModelOf("crm_dog_boxer_m_00_fur_head_00"));
        Assert.Equal("crr_snake_corn_m_00", PedCatalog.ModelOf("crr_snake_corn_m_00_body_00"));
        Assert.Null(PedCatalog.ModelOf("crm_dog_collar_00"));
        Assert.Equal("fur head", PedLook.SlotOfDrawable("crm_dog_boxer_m_00_fur_head_blood_00"));
        Assert.Equal("collar", PedLook.SlotOfDrawable("crm_dog_poodlestandard_m_00_collar_06_salon"));
        Assert.Equal("head", PedLook.SlotOfDrawable("crm_cat_shorthairamerican_m_head_12_discoaf"));
        Assert.Equal("body", PedLook.SlotOfDrawable("crr_snake_corn_m_00_body_00"));
    }

    [Fact]
    public void Build_ListsModelsWithAHeadOrAnOutfitRow_Grouped()
    {
        var names = new[]
        {
            "player_story000_00_head_fr1_lat_000_m", "player_story000_00_hairbob_fr1_000",
            "cs_ali_00_head_mr1_000", "a_f_y_beach_01_head_fr1_000",
            "u_m_y_x_01_jacket_mr1_000", // no head, no row: not listed
            "crb_eagle_bald_m_00_head_ma1_000", "zz_odd_00_head_mr1_000",
        };
        var rows = new Dictionary<uint, PedModelRow> { [NameHash.Joaat("cs_ali_00")] = new PedModelRow(1, new() { (1u, 2u, 1f), (3u, 4u, 1f) }) };
        var cat = PedCatalog.Build(names, rows);
        Assert.Equal(new[] { "player_story000_00", "cs_ali_00", "a_f_y_beach_01", "crb_eagle_bald_m_00", "zz_odd_00" }, cat.Select(c => c.Model));
        Assert.Equal(PedGroup.Protagonist, cat[0].Group);
        Assert.Equal(2, cat[0].DrawableCount);
        Assert.True(cat[1].HasOutfitList);
        Assert.Equal(2, cat[1].OutfitCount);
        Assert.Equal(PedGroup.Animal, cat[3].Group);
        Assert.Equal(PedGroup.Other, cat[4].Group);
    }

    [Fact]
    public void Search_MatchesEveryWordInNameOrGroup()
    {
        var cat = PedCatalog.Build(new[] { "player_story000_00_head_fr1_000", "player_story001_00_head_mr1_000", "cs_ali_00_head_mr1_000" });
        Assert.Equal(2, PedCatalog.Search(cat, "protagonists").Count());
        Assert.Single(PedCatalog.Search(cat, "PLAYER 001"));
        Assert.Single(PedCatalog.Search(cat, "ali story"));
        Assert.Equal(3, PedCatalog.Search(cat, "  ").Count());
    }
}

public class HairGlbTests
{
    [Fact]
    public void Write_LineSegmentsNeverCrossStrands_AndConvertsToYUp()
    {
        var piece = new HairPiece
        {
            Name = "hair_1000", Slot = "hair", GroomOffset = 0x1000, K = 3,
            Points = new[] { new Vector3(0, 1, 2), new Vector3(0, 1, 3), new Vector3(0, 1, 4), new Vector3(1, 0, 0), new Vector3(1, 0, 1), new Vector3(1, 0, 2) },
            RootUv = new[] { new Vector2(0.1f, 0.2f), new Vector2(0.3f, 0.4f) },
            Width = Enumerable.Repeat(0.0003f, 6).ToArray(), Variant = new byte[] { 0, 2 }, Clump = new uint[] { 7, 7 },
        };
        var path = Path.Combine(Path.GetTempPath(), "vanta_ped_unit", "x.hair.glb");
        Assert.Equal(6, HairGlb.Write(path, "ped", new[] { piece }));
        var b = File.ReadAllBytes(path);
        Assert.Equal(0x46546C67u, BitConverter.ToUInt32(b, 0));
        int jl = BitConverter.ToInt32(b, 12);
        using var doc = JsonDocument.Parse(b.AsMemory(20, jl));
        var j = doc.RootElement;
        int bin = 20 + jl + 8;
        var prim = j.GetProperty("meshes")[0].GetProperty("primitives")[0];
        Assert.Equal(1, prim.GetProperty("mode").GetInt32());
        var attrs = prim.GetProperty("attributes");
        foreach (var a in new[] { "POSITION", "TEXCOORD_0", "_WIDTH", "_CLUMP", "_VARIANT", "COLOR_0" }) Assert.True(attrs.TryGetProperty(a, out _), a);
        int Off(int acc) { var v = j.GetProperty("bufferViews")[j.GetProperty("accessors")[acc].GetProperty("bufferView").GetInt32()]; return bin + v.GetProperty("byteOffset").GetInt32(); }
        int ix = Off(prim.GetProperty("indices").GetInt32());
        var idx = Enumerable.Range(0, 8).Select(i => BitConverter.ToUInt32(b, ix + i * 4)).ToArray();
        Assert.Equal(new uint[] { 0, 1, 1, 2, 3, 4, 4, 5 }, idx);
        int px = Off(attrs.GetProperty("POSITION").GetInt32());
        // rage (0, 1, 2) -> glTF (0, 2, -1)
        Assert.Equal(new[] { 0f, 2f, -1f }, Enumerable.Range(0, 3).Select(i => BitConverter.ToSingle(b, px + i * 4)));
        Assert.Equal("ped_hair", j.GetProperty("nodes")[1].GetProperty("name").GetString());
    }

    [Fact]
    public void HairLinks_ResolveByGuidThenFitThenPlaceholder()
    {
        var path = Path.Combine(Path.GetTempPath(), "vanta_ped_unit", "hair_links.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, """
        {"version":5,"exact":true,"links":{
          "00000000000000aa":[{"placeholder":"x_hair_mr1_000_full","fit":"mr1","part":"hair","confidence":1,"grooms":[1,2]},
                              {"placeholder":"x_hair_fr1_000_full","fit":"fr1","part":"hair","confidence":1,"grooms":[3]}],
          "00000000000000bb":[{"placeholder":"y_fur_fr1_000_full","fit":"fr1","part":"garment","confidence":0.2,"grooms":[9]}]},
         "lods":[]}
        """);
        var h = HairLinks.Load(path);
        Assert.Equal(new long[] { 3 }, h.Resolve("00000000000000AA", "x", "fr1")!.Value.Link.Grooms);
        Assert.Equal(new long[] { 1, 2 }, h.Resolve("00000000000000aa", "x", "zz1")!.Value.Link.Grooms);
        Assert.Equal("placeholder name", h.Resolve(null, "x_hair_fr1_000", "fr1")!.Value.By);
        Assert.Null(h.Resolve("00000000000000bb", "y_fur_fr1_000_full", "fr1")); // garment fur below 0.5
    }
}
