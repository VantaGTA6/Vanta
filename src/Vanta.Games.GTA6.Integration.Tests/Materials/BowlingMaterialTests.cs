using System;
using System.Linq;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.Integration.Materials;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class BowlingMaterialTests
{
    [SkippableTheory]
    [InlineData("prop_am_bowling_ball_01a", false)]
    [InlineData("independent_preview_name", true)]
    public void StandardDirt_UsesAuthoredPaletteWithOrWithoutDiffuse(string name, bool diffuseAvailable)
    {
        TestEnv.RequireGame();
        TestEnv.RequireDumps();
        new MaterialsIntegration { DumpsDir = TestEnv.DumpsDir }.Register(null);
        var (sys, gfx) = TestEnv.OpenArchive("levels.rpf").LoadResourceSegments(0x104a6d6010L);
        var d = Gta6DrawableDecoder.DecodeDrawable(sys, gfx, name);
        Assert.NotNull(d);
        Assert.Equal(0x512937B5u, d.ShaderRecords[0].EffectHash);
        var pbr = Gta6ShaderResolver.ClassifyByEffect(d.ShaderRecords[0], d.ShaderSamplers[0]).Value;
        Assert.Equal(0xB9F80AF0614A9AC6UL, pbr.AlbedoHash);
        var palette = d.EmbeddedTextures[0x3F5F4D96F56969B1UL];
        Assert.Equal(133, palette.Width);
        Assert.Equal("292929FF9B4500FFFF7709FFE8812DFF", Convert.ToHexString(palette.Rgba.AsSpan(0, 16)));
        var original = new Texture { Width = 512, Height = 512, Format = TextureFormat.BC1 };
        Texture Resolve(ulong hash) => diffuseAvailable && hash == pbr.AlbedoHash ? original : null;
        var piece = Gta6DrawableDecoder.BuildPiece(d, Resolve, previewPropTint: false);
        Assert.Equal(2, d.Geometries.Count);
        var previewPack = new PiecePack { Piece = piece, Pieces = new() { [new JenkHash(name)] = piece } };
        var inputs = PreviewTextureInspection.Describe(previewPack);
        Assert.Equal(2, inputs.Count(x => x.Parameter == "[0] AlbedoMap" && x.Status == "Prepared CPU input"));
        Assert.Equal(2, inputs.Count(x => x.Parameter == "[4] TintMap" && x.LoadTexture != null));
        Assert.Equal(2, inputs.Count(x => x.Parameter == "[2] ParamsMap" && x.Status == "Empty CPU slot"));
        foreach (var g in d.Geometries)
        {
            var mesh = piece.AllModels.SelectMany(m => m.Meshes).Single(m => m.Name == g.Name);
            Assert.Equal(5, mesh.Textures.Length);
            if (diffuseAvailable) Assert.Same(original, mesh.Textures[0]);
            else
            {
                Assert.Equal(1, mesh.Textures[0].Width);
                Assert.Equal(new byte[] {255,255,255,255}, mesh.Textures[0].Data);
            }
            Assert.Equal(1u, mesh.ShaderInputs.GetUInt32(JenkHash.GenHash("ColourTintMode")));
            Assert.Equal(new[] { 0, 1, 2, 3 }, g.Colors0.Select(c => (int)((c >> 16) & 255)).Distinct().OrderBy(i => i));
            for (int v = 0; v < g.Colors0.Length; v++)
            {
                uint index = (g.Colors0[v] >> 16) & 255u;
                Assert.Equal(index, (BitConverter.ToUInt32(mesh.VertexData, v * mesh.VertexStride + 28) >> 16) & 255u);
                int o = (int)index * 4;
                Assert.Equal(palette.Rgba[o + 2], mesh.Textures[4].Data[o]);
                Assert.Equal(palette.Rgba[o + 1], mesh.Textures[4].Data[o + 1]);
                Assert.Equal(palette.Rgba[o], mesh.Textures[4].Data[o + 2]);
            }
        }
        if (!diffuseAvailable)
        {
            var record = d.ShaderRecords[0];
            var originalSamplers = d.ShaderSamplers[0];
            var secondarySlot = Array.IndexOf(record.ParamHashes, 0x0DF47048u);
            var tintSlot = Array.IndexOf(record.ParamHashes, 0x2C8D7182u);
            const ulong secondaryHash = 0x5A9724764444D0D1UL;
            Assert.Equal(secondaryHash, originalSamplers[secondarySlot]);
            // A record with only the secondary diffuse and palette must keep the neutral base.
            d.ShaderSamplers[0] = new() { [secondarySlot] = secondaryHash, [tintSlot] = palette.Hash };
            var secondary = new Texture { Width = 512, Height = 512, Format = TextureFormat.BC3 };
            var missingPrimary = Gta6DrawableDecoder.BuildPiece(d,
                hash => hash == secondaryHash ? secondary : null, previewPropTint: false);
            Assert.Equal(2, missingPrimary.AllModels.SelectMany(m => m.Meshes).Count());
            Assert.All(missingPrimary.AllModels.SelectMany(m => m.Meshes), mesh =>
            {
                Assert.Equal(1, mesh.Textures[0].Width);
                Assert.NotNull(mesh.Textures[4]);
            });
            d.ShaderSamplers[0] = originalSamplers;
        }
        // Invalid indices must not activate the neutral-base fallback.
        d.Geometries[0].Colors0[0] |= 0x00FF0000u;
        var invalid = Gta6DrawableDecoder.BuildPiece(d, _ => null, previewPropTint: false);
        var rejected = invalid.AllModels.SelectMany(m => m.Meshes).Single(m => m.Name == d.Geometries[0].Name);
        Assert.True(rejected.Textures == null || rejected.Textures.Length < 5);
    }
}
