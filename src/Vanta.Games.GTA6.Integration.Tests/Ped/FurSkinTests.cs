using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Vanta.Games.GTA6.Integration.Ped;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Ped;

public class FurSkinTests
{
    /// <summary>A strip of skin 10 cm apart by vertex along X, its picture from 0 to 1.</summary>
    static Gta6DecodedDrawable Strip()
    {
        const int n = 12;
        var d = new Gta6DecodedDrawable { Name = "strip" };
        d.Geometries.Add(new Gta6DecodedGeometry { Name = "stand-in", Positions = new Vector3[3] });
        d.Geometries.Add(new Gta6DecodedGeometry
        {
            Name = "skin", Positions = Enumerable.Range(0, n).Select(i => new Vector3(i * 0.1f, 1f, 0f)).ToArray(),
            Normals = Enumerable.Repeat(new Vector3(0, 0, 2f), n).ToArray(), Uv0 = Enumerable.Range(0, n).Select(i => new Vector2(i * 0.01f, 0f)).ToArray(),
        });
        return d;
    }

    static Groom Guides(params Vector3[] roots) => new()
    {
        Strands = roots.Length, PointsPerStrand = 2, Points = roots.SelectMany(r => new[] { r, r + Vector3.UnitZ * 0.02f }).ToArray(),
    };

    [Fact]
    public void AGroomIsOfTheSkinItsGuidesStartOn()
    {
        var skin = new FurSkin(Strip());
        Assert.Equal(new[] { 2, 0, 5 }, skin.Roots(Guides(new(0.2f, 1f, 0f), new(0f, 1f, 0.004f), new(0.5f, 1f, 0f))));
        Assert.Null(skin.Roots(Guides(new(0.2f, 1.02f, 0f), new(0f, 1.02f, 0f), new(0.5f, 1.02f, 0f)))); // near, but all off the skin
        Assert.Null(skin.Roots(Guides(new(0.2f, 1f, 0f), new(0f, 3f, 0f), new(0.5f, 3f, 0f))));
        Assert.Null(skin.Roots(Guides()));
        Assert.Null(skin.Roots(Guides(Vector3.Zero))); // the stand-in of a strand part is no skin
    }

    [Fact]
    public void AStrandTakesTheColourAndTheVertexItGrowsFrom()
    {
        var skin = new FurSkin(Strip());
        var g = Guides(new(0.2f, 1f, 0f), new(0.4f, 1f, 0f), new(1.1f, 1f, 0f));
        var coat = new GroomCoat { K = 2 };
        coat.Guides.Add((new uint[] { 0, 1, 2 }, new[] { 0.6f, 0.4f, 0f }));
        coat.Guides.Add((new uint[] { 0, 1, 2 }, new[] { 0.3f, 0f, 0.7f }));
        for (int i = 0; i < 4; i++) coat.Points.Add(Vector3.Zero);
        var piece = new HairPiece { K = 2, Points = coat.Points };
        skin.Grow(piece, coat, skin.Roots(g)!, new Func<Vector2, Vector4>?[] { null, uv => new Vector4(uv.X, 0, 0, 1) });
        Assert.Equal(new[] { (1, 2), (1, 11) }, piece.Skin!.ToArray());
        Assert.All(piece.Normals!, n => Assert.Equal(Vector3.UnitZ, n));
        Assert.Equal(0.028f, piece.PointColours![0].X, 4);
        Assert.Equal(0.028f, piece.PointColours[1].X, 4);
        Assert.Equal(0.11f, piece.PointColours[2].X, 4); // the other corner is across a seam of the picture
    }

    [Theory]
    [InlineData("crm_dog_boxer_m_00_fur_body_short_00", true)]
    [InlineData("crm_dog_boxer_m_00_body_00", false)]
    [InlineData("hairlob_fr1_018_straight_l08_non_sm_n", true)]
    [InlineData("hatcapcasual_mr1_000_regular_ws02", false)]
    public void FurIsMadeOfStrands(string drawable, bool strands) => Assert.Equal(strands, PedLook.IsStrands(drawable));
}
