using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Ped;
using Vanta.Games.GTA6.RPF9;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests;

public class SurfaceColoursTests
{
    static readonly byte[] Steel = { 36, 37, 40 }, Wood = { 143, 76, 32 };
    static uint Sub(int id) => (uint)(4 * id + 2) << 8;

    static Gta6DecodedGeometry Quads(params int[] subs) => new()
    {
        Name = "w_test/geom00", ShaderIndex = 3,
        Positions = subs.SelectMany((_, q) => Enumerable.Range(0, 3).Select(i => new Vector3(q, i, 0))).ToArray(),
        Colors0 = subs.SelectMany(s => Enumerable.Repeat(Sub(s), 3)).ToArray(),
        Joints0 = Enumerable.Range(0, subs.Length * 12).Select(i => (ushort)i).ToArray(),
        Indices = Enumerable.Range(0, subs.Length * 3).Select(i => (ushort)i).ToArray(),
    };

    [Fact]
    public void BodyHairIsDrawnNearItsOwnWidth()
    {
        Assert.Equal(0.0012f, Vanta.Games.GTA6.NativePedPreview.HalfWidth("hair", 0.0003f), 6);
        Assert.True(Vanta.Games.GTA6.NativePedPreview.HalfWidth("leghairfull", 0.0003f) < 0.0003f);
        Assert.True(Vanta.Games.GTA6.NativePedPreview.HalfWidth("beard", 0.0001f) > 0f);
    }

    [Fact]
    public void Split_CutsByColour_AndKeepsVertexData()
    {
        // sub-materials 0 and 1 share a colour, 2 has its own, 5 has none and takes 0's
        var subs = new byte[]?[] { Steel, (byte[])Steel.Clone(), Wood, null, null, null, null, null };
        var g = Quads(0, 2, 1, 5);
        var pieces = SurfaceColours.Split(g, subs);
        Assert.Equal(new[] { 0, 2 }, pieces.Select(p => p.Sub));
        var wood = pieces[1].Geometry;
        Assert.Equal(new[] { 3, 4, 5 }.Select(i => g.Positions[i]), wood.Indices.Select(i => wood.Positions[i]));
        Assert.Equal(g.Joints0.Skip(12).Take(12), wood.Joints0);
        Assert.Equal(3, wood.ShaderIndex);
        Assert.Equal(9, pieces[0].Geometry.Positions.Length);
    }

    [Fact]
    public void GenericCleanRow_CountsOnlyWhenItIsTheTaggedColour()
    {
        uint clean = Vanta.Games.GTA6.Integration.Names.NameHash.Joaat("ped_tint_generic_clean");
        var black = new byte[] { 25, 25, 25 };
        Assert.True(SurfaceColours.RowCounts(clean, black, null));
        Assert.True(SurfaceColours.RowCounts(clean, black, "black"));
        Assert.False(SurfaceColours.RowCounts(clean, black, "white"));
        Assert.True(SurfaceColours.RowCounts(clean + 1, black, "white"));
    }

    [Fact]
    public void LinearBasePicture_IsAShadeMap_AndAPaintedOneIsTheColour()
    {
        const ulong Map = 0x1234;
        Dictionary<string, Texture> Run(uint dxgi, string slot)
        {
            var d = new Gta6DecodedDrawable();
            d.ShaderRecords[3] = new Vanta.Games.GTA6.Integration.Materials.ShaderRecord(0, 0, new[] { SurfaceColours.DiffuseParam });
            d.ShaderSamplers[3] = new Dictionary<int, ulong> { [0] = Map };
            d.Geometries.Add(Quads(0));
            var bgra = Enumerable.Range(0, 256).SelectMany(_ => new byte[] { 0, 125, 0, 255 }).ToArray();
            var tex = Texture.Create("map", 16, 16, TextureFormat.A8R8G8B8, bgra, genmips: false, TextureSamplerPreset.PointClamp);
            var files = new Dictionary<ulong, Rpf9FileEntry> { [Map] = new Rpf9FileEntry { TextureInfo = new EtpfTextureInfo { Width = 16, Height = 16, W1 = dxgi << 3 } } };
            return new SurfaceColours(_ => tex, files).Ped(d, new Dictionary<int, LookPart> { [3] = new() { Slot = slot, Drawable = "watch", Colour = Wood } });
        }
        var px = Vanta.Core.Utilities.DDSIO.GetPixels(Assert.Single(Run(98, "watch")).Value, 0);
        Assert.Equal(new byte[] { 32, 76, 143, 255 }, px.Take(4)); // BGRA
        Assert.Empty(Run(99, "watch"));
        Assert.Empty(Run(98, "head"));
    }

    [Fact]
    public void Coat_TakesTheToneFromGreen_AndPutsTheOtherColoursWhereRedAndBlueSay()
    {
        // three rows of one colour each: 10, 20 and 30
        var pal = new Palette { W = 64, H = 3, Rgba = Enumerable.Range(0, 3).SelectMany(y => Enumerable.Range(0, 64).SelectMany(_ => new byte[] { (byte)(10 * (y + 1)), 0, 0, 255 })).ToArray() };
        var map = new SurfaceColours.Pixels(4, 1, new byte[] { 0, 90, 0, 0, 255, 90, 0, 0, 0, 90, 255, 0, 51, 90, 0, 0 });
        byte[] Red(params byte[] rows) => SurfaceColours.Coat(map, pal, rows).Rgba.Where((_, i) => i % 4 == 0).ToArray();
        Assert.Equal(new byte[] { 10, 20, 30, 12 }, Red(0, 1, 2));
        Assert.Equal(new byte[] { 10, 10, 30, 10 }, Red(0, 255, 2)); // 255: no such colour
    }

    [Fact]
    public void LendCoats_OnlyToTheSamePartWithoutAColour()
    {
        var tint = new PartTint("c1713805:1.2.3", "c1713805", null, new byte[] { 1, 2, 3 }, "", false);
        LookOutfit Of(params LookPart[] parts) => new() { Parts = parts.ToList() };
        var outfits = new[] { Of(new LookPart { Drawable = "a_body" }, new LookPart { Drawable = "a_eye" }), Of(new LookPart { Drawable = "a_body", Tint = tint }) };
        PedLook.LendCoats(outfits);
        Assert.Equal(tint.Spec, outfits[0].Parts[0].Tint!.Spec);
        Assert.True(outfits[0].Parts[0].Tint!.OfAnotherOutfit);
        Assert.Null(outfits[0].Parts[1].Tint);
        Assert.False(outfits[1].Parts[0].Tint!.OfAnotherOutfit);
    }

    [Fact]
    public void Split_OneColour_ReturnsTheGeometryItself()
    {
        var g = Quads(1, 1);
        Assert.Same(g, Assert.Single(SurfaceColours.Split(g, new byte[]?[] { Steel, Wood })).Geometry);
    }

    [Fact]
    public void Bake_ColoursPlainCloth_ByMaterialId()
    {
        var shade = new SurfaceColours.Pixels(2, 1, new byte[] { 0, 125, 0, 9, 0, 125, 0, 9 });
        var ids = new SurfaceColours.Pixels(2, 1, new byte[] { 0, 0, 0, 255, 8, 0, 0, 255 }); // red x 63 -> 0 and 2
        var o = SurfaceColours.Bake(shade, new byte[]?[] { Steel, null, Wood }, ids, alpha: true).Rgba;
        Assert.Equal(new byte[] { 36, 37, 40, 9, 143, 76, 32, 9 }, o);
    }

    [Fact]
    public void WeaponColours_IgnoreTheLodSuffix_AndUseTheBaseMaterial()
    {
        var lib = new MatLib();
        lib.Base[7] = new MatRecord { Colours = { new(MatLib.Colour_, 0, 255, 0xFF204C8F) } };
        lib.Presets[9] = new MatRecord { Bases = new uint[] { 7, 0, 0, 0, 0, 0, 0, 0 } };
        lib.WeaponModels[Vanta.Games.GTA6.Integration.Names.NameHash.Joaat("w_ar_test_01_stock_01")] = new() { 9 };
        Assert.Equal(Wood, lib.WeaponColours("w_ar_test_01_stock_01_hi")![0]);
        Assert.Null(lib.WeaponColours("w_ar_test_01_stock_01")![1]);
        Assert.Null(lib.WeaponColours("w_other"));
    }
}
