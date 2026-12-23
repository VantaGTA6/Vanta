using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.Integration.Ped;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Ped;

public class GroomTests
{
    static Groom Load(long off)
    {
        TestEnv.RequireGame();
        var r = PedResource.Load(System.IO.Path.Combine(TestEnv.GameDir, "packs.rpf"), off);
        return Groom.Parse(r.Sys, r.Gfx);
    }

    // ---- sem jogo: aritmetica do hairgen (vetores de referencia) ----

    [Fact]
    public void HairGen_TrianglePick_MatchesReference()
    {
        var density = new byte[] { 10, 200, 0, 255, 90, 30, 60 };
        var want = new (uint s, int tri, uint v20)[] { (0, 5, 10186703), (1, 3, 5667830), (2, 3, 2705055), (77, 1, 8628155), (1000, 3, 2750504), (123456, 6, 6949998) };
        foreach (var (s, tri, v20) in want)
            Assert.Equal((tri, v20), HairGen.Pick(s, density, 1f / 255f));
    }

    [Fact]
    public void HairGen_SeedAndDraws_MatchReference()
    {
        var cases = new (uint tri, uint gs, uint v20, uint seed, float[] w, float[] d)[]
        {
            (0, 0, 0, 0, new[] { 0.228777503f, 0.304961914f, 0.466260584f }, new[] { 0.731199384f, 0.713725805f, 0.964366019f }),
            (5, 305419896, 11259375, 138727118, new[] { 0.316025671f, 0.624082725f, 0.0598916039f }, new[] { 0.862997115f, 0.89719373f, 0.238004327f }),
            (1000, 7, 99, 4926272, new[] { 0.431437525f, 0.428319536f, 0.140242938f }, new[] { 0.816430628f, 0.526370287f, 0.491015673f }),
        };
        foreach (var c in cases)
        {
            var (seed, w) = HairGen.SeedBary(c.tri, c.gs, c.v20);
            Assert.Equal(c.seed, seed);
            for (int i = 0; i < 3; i++) Assert.True(MathF.Abs(w[i] - c.w[i]) < 1e-6f, $"w[{i}]");
            var dr = new HairGen.Draws(seed);
            for (int i = 0; i < 3; i++) Assert.True(MathF.Abs(dr.Next() - c.d[i]) < 1e-7f, $"d[{i}]");
        }
    }

    [Fact]
    public void HairGen_Grow_StopsAtLength()
    {
        float[][][] g =
        {
            new[] { new[] { -0.0105f, 0.0018f, 0.0015f }, new[] { 0.0042f, 0.005f, 0.0303f }, new[] { -0.0195f, 0.0135f, 0.061f }, new[] { -0.0106f, 0.0198f, 0.0919f }, new[] { 0.0135f, -0.0009f, 0.1226f }, new[] { -0.014f, 0.0054f, 0.1535f } },
            new[] { new[] { 0.0109f, 0.0097f, 0.0027f }, new[] { -0.0074f, 0.0103f, 0.0324f }, new[] { 0.0021f, -0.0188f, 0.0635f }, new[] { 0.0089f, 0.0088f, 0.0935f }, new[] { 0.0186f, 0.0168f, 0.1216f }, new[] { 0.022f, -0.0022f, 0.1537f } },
            new[] { new[] { 0.0352f, -0.0161f, 0.0005f }, new[] { 0.0087f, 0.0186f, 0.0317f }, new[] { 0.0251f, -0.008f, 0.062f }, new[] { 0.0154f, -0.006f, 0.0923f }, new[] { 0.0234f, 0.0162f, 0.1227f }, new[] { 0.0372f, 0.0143f, 0.154f } },
        };
        float[] w = { 0.2f, 0.5f, 0.3f };
        Vector3 Blend(int j) => new(
            g[0][j][0] * w[0] + g[1][j][0] * w[1] + g[2][j][0] * w[2],
            g[0][j][1] * w[0] + g[1][j][1] * w[1] + g[2][j][1] * w[2],
            g[0][j][2] * w[0] + g[1][j][2] * w[1] + g[2][j][2] * w[2]);
        static bool Near(Vector3 a, float x, float y, float z) => MathF.Abs(a.X - x) < 2e-6f && MathF.Abs(a.Y - y) < 2e-6f && MathF.Abs(a.Z - z) < 2e-6f;
        var full = HairGen.Grow(6, 1f, Blend);
        Assert.True(Near(full[0], 0.013910f, 0.000380f, 0.001800f) && Near(full[2], 0.004680f, -0.009100f, 0.062550f) && Near(full[5], 0.019360f, 0.004270f, 0.153750f));
        var cut = HairGen.Grow(6, 0.07f, Blend);
        Assert.True(Near(cut[1], -0.000250f, 0.011730f, 0.031770f) && Near(cut[2], 0.004348f, -0.007696f, 0.060475f) && cut[3] == cut[2] && cut[5] == cut[2]);
        Assert.Equal(new byte[] { 0, 1, 3 }, new[] { HairGen.Variant(0.1f, new[] { 0.25f, 0.5f, 0.75f }), HairGen.Variant(0.3f, new[] { 0.25f, 0.5f, 0.75f }), HairGen.Variant(0.9f, new[] { 0.25f, 0.5f, 0.75f }) });
    }

    [Fact]
    public void Groom_F16_AndStyleSampling()
    {
        Assert.Equal(1f, Groom.F16(0x3C00));
        Assert.Equal(-2f, Groom.F16(0xC000));
        Assert.Equal(0.5f, Groom.F16(0x3800));
        Assert.True(float.IsInfinity(Groom.F16(0x7C00)));
        var s = new GroomStyle { Lo = new[] { 0f, 0f }, Hi = new[] { 1f, 1f }, Samples = new() { 0u, (1023u) | (1023u << 10) | (4095u << 20) } };
        var mid = s.At(0.5f);
        Assert.True(MathF.Abs(mid.X - 0.5f) < 1e-5f && MathF.Abs(mid.Z - 0.5f) < 1e-3f);
    }

    // ---- contra o jogo e a referencia ----

    [SkippableFact]
    public void Lucia_HasEightHairPieces_And27268Strands()
    {
        PedRef.Require("outfit.log");
        var pieces = PedRef.LuciaHair();
        Assert.Equal(8, pieces.Count);
        Assert.Equal(6, pieces.Count(p => p.Slot == "hair"));
        Assert.Equal(27268, pieces.Sum(p => p.Written));
        int total = 0;
        foreach (var p in pieces)
        {
            var g = Load(p.Offset);
            Assert.Equal(p.Guides, g.Strands);
            Assert.Equal(p.PointsPerStrand, g.PointsPerStrand);
            Assert.Equal(p.Stored, g.StoredStrands);
            var coat = g.Coat(1f);
            Assert.Equal(p.Written, coat.Strands);
            Assert.Equal(p.Written * g.PointsPerStrand, coat.Points.Count);
            total += coat.Strands;
        }
        Assert.Equal(27268, total);
    }

    [SkippableFact]
    public void Lucia_Grooms_MatchTheReferenceIndex_RootsAndBones()
    {
        PedRef.Require("outfit.log");
        var index = PedRef.GroomIndex();
        foreach (var p in PedRef.LuciaHair())
        {
            var g = Load(p.Offset);
            var e = index[p.Offset];
            Assert.Equal(e.GetProperty("strands").GetInt32(), g.Strands);
            Assert.Equal(e.GetProperty("root_triangles").GetInt32(), g.Roots.Count);
            var names = e.GetProperty("bones").EnumerateArray().Select(b => b.GetString()!).ToList();
            // ossos ligados: mesmos hashes (joaat do nome em minusculas), na mesma ordem
            Assert.Equal(names.Count, g.Bones.Length);
            Assert.Equal(names.Select(NameHash.Joaat).ToArray(), g.Bones);
            var box = e.GetProperty("root_box");
            Assert.True(MathF.Abs(box[0][0].GetSingle() - g.RootBox[0].X) < 1e-5f);
            Assert.True(MathF.Abs(box[1][2].GetSingle() - g.RootBox[1].Z) < 1e-5f);
            Assert.Equal(e.GetProperty("category").GetString(), Groom.Category(names, g.RootBox));
            Assert.True(g.RootsInBox() > 0.99f);
        }
    }

    [SkippableFact]
    public void Lucia_Hair_TaperWidthAndClumps_AreRead()
    {
        PedRef.Require("outfit.log");
        var g = Load(PedRef.LuciaHair().First(p => p.Slot == "hair").Offset);
        Assert.Equal(16, g.Taper.Length);
        Assert.True(g.Width >= 0f && g.Width < 0.01f);
        Assert.True(g.WidthAt(0, g.PointsPerStrand) >= g.WidthAt(g.PointsPerStrand - 1, g.PointsPerStrand) || g.Taper.All(b => b == 0));
        Assert.True(g.Roots.Count > 0 && g.TriCounts.Count == g.Roots.Count);
        var coat = g.Coat(1f);
        Assert.Equal(coat.Strands, coat.Clumps.Count);
        Assert.Equal(coat.Strands, coat.Variants.Count);
        Assert.True(coat.Variants.All(v => v <= 3));
        Assert.True(coat.Points.All(v => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z)));
    }
}

