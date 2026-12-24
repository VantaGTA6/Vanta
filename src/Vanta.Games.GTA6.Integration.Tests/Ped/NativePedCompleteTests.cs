using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Ped;
using Vanta.Games.GTA6.RPF9;
using Xunit;
using Xunit.Abstractions;

namespace Vanta.Games.GTA6.Integration.Tests.Ped;

/// <summary>
/// The completed native ped viewer: hide masks (parts under clothes), hair colour presets, hair in the preview,
/// variation picker and export with the chosen variation. The first tests are offline; the last ones need the game
/// and the imported index (skipped without them).
/// </summary>
public class NativePedCompleteTests
{
    readonly ITestOutputHelper _out;
    public NativePedCompleteTests(ITestOutputHelper o) => _out = o;

    static LookPart Part(string drawable, string? layer, (string, string)[] hides, (string, uint, string)[]? sub = null, string slot = "top") => new()
    {
        Drawable = drawable, Slot = slot, Layer = layer,
        Hides = hides.Select(h => (h.Item1, h.Item2)).ToList(),
        HidesSub = (sub ?? Array.Empty<(string, uint, string)>()).Select(h => (h.Item1, h.Item2, h.Item3)).ToList(),
    };

    // the hidden-masks and cull-twins case of the reference
    static List<LookPart> Outfit() => new()
    {
        Part("tshirt_mr1_000_full", "15793985", Array.Empty<(string, string)>()),
        Part("shirt_mr1_000_full", "752a6eba", new[] { ("15793985", "0a00"), (PedHides.SelfLayer, "0001") }, new[] { ("15793985", 1u, "0010"), ("15793985", 2u, "0020") }),
        Part("pants_mr1_000_full", "a9e764eb", new[] { ("15793985", "0000") }),
        Part("piercing_mr1_000_full", null, new[] { (PedHides.SelfLayer, "0400") }),
    };

    [Fact]
    public void Hides_MasksAndTwins_AsReference()
    {
        var parts = Outfit();
        var twins = PedHides.CullTwins(parts, n => n.EndsWith("_cull_00"));
        Assert.Single(twins);
        Assert.Equal("tshirt_mr1_000_cull_00", twins["tshirt_mr1_000_full"]);
        Assert.Empty(PedHides.CullTwins(parts, _ => false));
        var m0 = PedHides.MasksFor(parts, 0, 0);
        Assert.Equal(new[] { "0a00", "0000" }, m0.Cross);
        Assert.Empty(m0.Self);
        Assert.Empty(PedHides.MasksFor(parts, 1, 0).Cross);
        Assert.Equal(new[] { "0001" }, PedHides.MasksFor(parts, 1, 0).Self);
        Assert.Equal(new[] { "0400" }, PedHides.MasksFor(parts, 3, 0).Self);
        Assert.Equal(new[] { "0a00", "0000", "0010" }, PedHides.MasksFor(parts, 0, 1).Cross);
        Assert.Equal(new[] { "0a00", "0000", "0020" }, PedHides.MasksFor(parts, 0, 2).Cross);
        Assert.Equal(new[] { "0a00", "0000", "0020" }, PedHides.MasksFor(parts, 0, 3).Cross);
    }

    [Fact]
    public void Hides_UnderShirtNeckwearTwin_WhenBothChestRegionsHidden()
    {
        var neck = Part("necklace_fr1_000_full", PedHides.UnderShirtNeckwearLayer, Array.Empty<(string, string)>(), slot: "neck");
        var closed = Part("hoodie_fr1_000_full", "aaaaaaaa", new[] { (PedHides.UnderShirtNeckwearLayer, "60000") });
        var open = Part("tanktop_fr1_000_full", "bbbbbbbb", new[] { (PedHides.UnderShirtNeckwearLayer, "00003") });
        Assert.Equal("necklace_fr1_000_undertshirt", PedHides.CullTwins(new[] { neck, closed }, n => n.EndsWith("_undertshirt"))["necklace_fr1_000_full"]);
        Assert.Empty(PedHides.CullTwins(new[] { neck, open }, n => n.EndsWith("_undertshirt")));
    }

    [Fact]
    public void Hides_CullDropsOnlyFullyHiddenTriangles()
    {
        // regions: byte 0 = cross region, byte 1 = self region
        uint R(byte cross, byte self) => (uint)(cross | self << 8);
        var regions = new[] { R(10, 0), R(10, 0), R(10, 0), R(0, 0), R(10, 0), R(0, 3) };
        var idx = new ushort[] { 0, 1, 2, 0, 1, 3, 4, 2, 5 };
        var cross = PedHides.Table(new[] { "200" });   // region 10 = bit 9 = 0x200
        var self = PedHides.Table(new[] { "4" });      // region 3 = bit 2
        var kept = PedHides.Cull(idx, regions, cross, self, out int dropped);
        Assert.Equal(2, dropped);                       // (0,1,2) all region 10; (4,2,5) 10,10,self 3
        Assert.Equal(new ushort[] { 0, 1, 3 }, kept);
        Assert.False(PedHides.Table(new[] { "ffff" })[0]); // region 0 is never hidden
        Assert.Same(idx, PedHides.Cull(idx, null, cross, self, out int none));
        Assert.Equal(0, none);
    }

    [Fact]
    public void Assembler_HidesCoveredTrianglesByRegion()
    {
        Gta6DecodedDrawable Quad(string name) => new()
        {
            Name = name,
            Geometries =
            {
                new Gta6DecodedGeometry
                {
                    Name = name, Positions = new Vector3[4], Normals = new Vector3[4], Indices = new ushort[] { 0, 1, 2, 1, 3, 2 },
                    Regions = new uint[] { 5, 5, 5, 0 },
                },
            },
        };
        var body = Part("hand_fr1_000_nude_cull", "11111111", Array.Empty<(string, string)>(), slot: "body upper");
        var top = Part("hoodie_fr1_000_full", "22222222", new[] { ("11111111", "10") }); // region 5
        PedPartInput In(LookPart p) => new(new PedComponent(p, new[] { new PedPartCandidate("x", "packs.rpf", 1, p.Drawable) }), Quad(p.Drawable));
        var r = PedAssembler.Assemble("ped", null, new[] { In(body), In(top) });
        var hand = r.Parts.Single(p => p.Drawable == body.Drawable);
        Assert.Equal(1, hand.HiddenTriangles);
        Assert.Equal(1, hand.Triangles);
        Assert.Equal(new ushort[] { 1, 3, 2 }, r.Drawable.Geometries.First(g => g.Name.StartsWith(body.Drawable)).Indices);
        var off = PedAssembler.Assemble("ped", null, new[] { In(body), In(top) }, new PedAssemblyOptions { ApplyHides = false });
        Assert.Equal(0, off.Parts.Sum(p => p.HiddenTriangles));
    }

    static HairPresets Presets()
    {
        var t = new HairPresets();
        t.Presets[1] = new HairColourPreset(1, new byte[] { 19, 13, 10 }, new byte[] { 40, 30, 20 }, 0, false);
        t.Presets[2] = new HairColourPreset(2, new byte[] { 200, 150, 60 }, new byte[] { 230, 200, 120 }, 0, false);
        t.Presets[3] = new HairColourPreset(3, new byte[] { 255, 255, 255 }, new byte[] { 255, 255, 255 }, 0, true);
        t.Sets[1] = new uint[] { 1, 2, 1, 2 };
        return t;
    }

    [Fact]
    public void HairColour_SlotOrderVariantsAndRamp()
    {
        var t = Presets();
        var v = t.Variants(1)!;
        Assert.Equal(new uint[] { 1, 2, 1, 2 }, v.Select(p => p.Name));
        Assert.Equal(new uint[] { 2, 2, 2, 2 }, t.Variants(2)!.Select(p => p.Name));
        Assert.Null(t.Variants(99));

        var hair = new LookPart { Slot = "hair", Drawable = "hairlong_fr1_000_full", Strands = true, HairPreset = "00000002" };
        var outfit = new LookOutfit { Parts = { hair } };
        Assert.Equal(2u, t.ForSlot(outfit, "hair")!.Name);                     // item preset
        outfit.StrandColours.Add(("864b03ae", "00000001"));
        Assert.Equal(1u, t.ForSlot(outfit, "hair")!.Name);                     // outfit colour wins
        outfit.StrandColours[0] = ("864b03ae", "00000003");                    // white placeholder: skipped
        Assert.Equal(2u, t.ForSlot(outfit, "hair")!.Name);
        Assert.Null(t.ForSlot(outfit, "beard"));
        Assert.DoesNotContain(t.Choices(), c => c.Name == 3);

        var root = HairPresets.Ramp(new byte[] { 19, 13, 10 }, new byte[] { 40, 30, 20 }, 0);
        Assert.Equal(19 / 255f, root.X, 4);
        var tip = HairPresets.Ramp(new byte[] { 19, 13, 10 }, new byte[] { 40, 30, 20 }, 1);
        Assert.Equal(40 / 255f, tip.X, 4);
        Assert.Equal(new byte[] { 70, 58, 50 }, HairPresets.DisplayRgb(new byte[] { 19, 13, 10 }));
    }

    [Fact]
    public void HairColour_PerPointInGlb()
    {
        var piece = new HairPiece
        {
            Name = "hair_1", Slot = "hair", K = 3, Points = new[] { Vector3.Zero, Vector3.UnitZ, 2 * Vector3.UnitZ, Vector3.UnitX, Vector3.One, 2 * Vector3.One },
            Variant = new byte[] { 0, 1 },
        };
        piece.ApplyColour(Presets().Pick(1)!);
        Assert.Equal(6, piece.PointColours!.Length);
        Assert.Equal(19 / 255f, piece.PointColours[0].X, 4);       // strand 0 root: preset 1
        Assert.Equal(200 / 255f, piece.PointColours[3].X, 4);      // strand 1 root: variant 1 = preset 2
        Assert.StartsWith("hair preset 00000001", piece.ColourSource);
        var path = Path.Combine(Path.GetTempPath(), $"vanta_hair_{Guid.NewGuid():N}.glb");
        try
        {
            HairGlb.Write(path, "ped", new[] { piece });
            var b = File.ReadAllBytes(path);
            int jl = BitConverter.ToInt32(b, 12);
            using var doc = JsonDocument.Parse(b.AsMemory(20, jl));
            var r = doc.RootElement;
            var acc = r.GetProperty("accessors")[r.GetProperty("meshes")[0].GetProperty("primitives")[0].GetProperty("attributes").GetProperty("COLOR_0").GetInt32()];
            var view = r.GetProperty("bufferViews")[acc.GetProperty("bufferView").GetInt32()];
            int off = 20 + jl + 8 + view.GetProperty("byteOffset").GetInt32();
            Assert.Equal(200 / 255f, BitConverter.ToSingle(b, off + 3 * 16), 4);
            Assert.Equal("00000001", r.GetProperty("meshes")[0].GetProperty("extras").GetProperty("colour_preset").GetString());
        }
        finally { File.Delete(path); }
    }

    // ---- with the game -----------------------------------------------------------------------------

    static NativePedLoader Loader()
    {
        TestEnv.RequireGame();
        var idx = Vanta.Games.GTA6.Integration.Index.IndexStore.FindDir(TestEnv.DumpsDir, "packs.json");
        Skip.If(idx == null, "archive index not built");
        var loader = NativePedLoader.TryCreate(TestEnv.GameDir, idx, TestEnv.OpenArchive("packs.rpf"), out var why);
        Skip.If(loader == null, why);
        return loader!;
    }

    /// <summary>Parts with several shaders keep them in the shader group, so their first model sits where the inline shader usually is.</summary>
    [SkippableTheory]
    [InlineData("braceletchain_fr1_004_small_ws00_full")]
    [InlineData("bodicecorset_fr1_000_large_ws00_full")]
    [InlineData("piercingsdrop_fr1_002_ear_c_ws00_full")]
    public void PartsWithAShaderGroup_KeepTheirBonesAndShaders(string name)
    {
        var loader = Loader();
        var entries = loader.Index.Get(name, "dr");
        Skip.If(entries.Count == 0, name + " not in this build");
        foreach (var e in entries)
        {
            var d = loader.Decode(e.Offset, name).Drawable;
            Assert.Equal("ped", d.LayoutKind);
            Assert.All(d.Geometries, g =>
            {
                Assert.NotNull(g.BonePalette);
                Assert.True(d.ShaderSamplers.ContainsKey(g.ShaderIndex), $"{g.Name}: shader {g.ShaderIndex}");
            });
        }
    }

    [SkippableFact]
    public void Lucia_ClothesHideTheBodyUnderThem()
    {
        var loader = Loader();
        var look = loader.LoadLook("player_story000_00");
        var comps = loader.Components(look.Outfits[0], 0, strict: false);
        var r = loader.Assemble(look.Model, look.Fit, comps);
        _out.WriteLine(NativePedLoader.Report(r));
        Assert.Contains(r.Drawable.Geometries, g => g.Regions != null);
        int hidden = r.Parts.Sum(p => p.HiddenTriangles);
        Assert.True(hidden > 0, "no triangle hidden under the clothes");
        Assert.Contains(r.Parts, p => p.Slot.StartsWith("body") && p.HiddenTriangles > 0);
        var off = loader.Assemble(look.Model, look.Fit, comps, hides: false);
        Assert.Equal(0, off.Parts.Sum(p => p.HiddenTriangles));
        Assert.True(off.Parts.Sum(p => p.Triangles) > r.Parts.Sum(p => p.Triangles));
    }

    [SkippableFact]
    public void Lucia_HairColourPresetsAndPreviewHair()
    {
        var loader = Loader();
        var presets = loader.HairColours();
        Skip.If(presets == null, loader.HairPresetsError);
        _out.WriteLine($"{presets!.Presets.Count} hair presets, {presets.Sets.Count} sets");
        Assert.True(presets.Presets.Count > 50);
        var look = loader.LoadLook("player_story000_00");
        var outfit = look.Outfits[0];
        var comps = loader.Components(outfit, 0, strict: false);
        var (pieces, report) = loader.HairPieces(look, outfit, comps);
        foreach (var l in report) _out.WriteLine(l);
        Skip.If(pieces.Count == 0, "no groom linked for Lucia");
        var hair = pieces.FirstOrDefault(p => p.Slot == "hair");
        Assert.NotNull(hair);
        Assert.NotNull(hair!.PointColours);
        Assert.StartsWith("hair preset", hair.ColourSource);
        // stored hair colours are dark (hair tone: brown about 19, 13, 10)
        Assert.True(hair.PointColours![0].X < 0.5f);

        var r = loader.Assemble(look.Model, look.Fit, comps);
        var (pack, stats) = NativePedPreview.Build(r, null, null, pieces);
        _out.WriteLine($"hair strands shown {stats.HairStrandsShown} of {stats.HairStrands}");
        Assert.True(stats.HairStrandsShown > 0);
        var hairMeshes = pack.Piece.AllModels.SelectMany(m => m.Meshes).Where(m => m.Name.Contains("/hair")).ToList();
        Assert.NotEmpty(hairMeshes);
        Assert.All(hairMeshes, m => Assert.True(m.IsSkin && m.Rig?.BoneIndexes?.Length > 0));
        Assert.True(hairMeshes.Sum(m => m.Indices.Length / 3) <= NativePedPreview.MaxHairSegments * 4);
        // every mesh is skinned or explicitly unbound, as a clip player needs
        Assert.All(pack.Piece.AllModels.SelectMany(m => m.Meshes), m => Assert.True(m.IsSkin || (m.RigMode == MeshRigMode.MeshRig && m.Rig == null)));
    }

    [SkippableFact]
    public void Lucia_VariationPickerAndExport()
    {
        var loader = Loader();
        var session = new Gta6NativePedSession(loader, null!, "player_story000_00") { ShowHair = false };
        foreach (var p in session.Parts) _out.WriteLine($"part [{p.Slot}] {p.Drawable} {p.Evidence} strands={p.Strands}");
        Assert.All(session.Parts, p => Assert.False(string.IsNullOrEmpty(p.Slot) || string.IsNullOrEmpty(p.Drawable)));
        int top = session.Parts.ToList().FindIndex(p => p.Slot is "top" or "outer" or "full");
        Skip.If(top < 0, "first outfit has no top");
        var alts = session.Alternatives(top);
        _out.WriteLine($"{session.Parts[top].Drawable}: {alts.Count} alternatives; first {string.Join(", ", alts.Take(5))}");
        Assert.NotEmpty(alts);
        Assert.All(alts.Take(50), a => Assert.DoesNotContain("_cull", a));
        var acc = session.Accessories();
        _out.WriteLine($"{acc.Count} accessories; first {string.Join(", ", acc.Take(5))}");
        Assert.NotEmpty(acc);

        session.ReplacePart(top, alts[0]);
        Assert.Equal(alts[0], session.Parts[top].Drawable);
        Assert.Equal("replaced", session.Parts[top].Origin);
        var glasses = acc.FirstOrDefault(a => PedLook.SlotOfDrawable(a) == "glasses") ?? acc[0];
        session.AddPart(glasses);
        Assert.Equal("added", session.Parts[^1].Origin);
        var (pack, report) = session.Build();
        _out.WriteLine(report);
        Assert.Contains(alts[0], report);
        Assert.Contains(glasses, report);

        var dir = Path.Combine(Path.GetTempPath(), $"vanta_ped_{Guid.NewGuid():N}");
        try
        {
            var exp = session.Export(dir);
            _out.WriteLine(exp);
            var glb = Directory.GetFiles(dir, "*.glb", SearchOption.AllDirectories).Single(f => !f.EndsWith(".hair.glb"));
            var b = File.ReadAllBytes(glb);
            int jl = BitConverter.ToInt32(b, 12);
            using var doc = JsonDocument.Parse(b.AsMemory(20, jl));
            var parts = doc.RootElement.GetProperty("scenes")[0].GetProperty("extras").GetProperty("parts").EnumerateArray().Select(x => x.GetString()).ToList();
            Assert.Contains(alts[0], parts);
            Assert.Contains(glasses, parts);
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }
}
