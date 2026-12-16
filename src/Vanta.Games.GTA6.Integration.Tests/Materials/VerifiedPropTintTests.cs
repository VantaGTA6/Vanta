using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.Integration.Materials;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class VerifiedPropTintTests
{
    [SkippableFact]
    public void EcolaBottlePreservesMaterialAlbedosAndAuthoredPaletteIndices()
    {
        TestEnv.RequireGame();
        TestEnv.RequireDumps();
        Skip.IfNot(File.Exists(Path.Combine(TestEnv.DumpsDir, "shader_effects.json")), "Bindings missing.");
        new MaterialsIntegration { DumpsDir = TestEnv.DumpsDir }.Register(null);
        var (system, graphics) = TestEnv.OpenArchive("levels.rpf").LoadResourceSegments(0xfe26e2010L);
        var drawable = Gta6DrawableDecoder.DecodeDrawable(system, graphics, "prop_am_soda_ecola_bottle_01c");
        var albedos = new Dictionary<ulong, Texture>
        {
            [0x7A77BFFFD57301D8UL] = new Texture { Width = 256, Height = 256, Format = TextureFormat.BC1 },
            [0x7DAFC848630424AFUL] = new Texture { Width = 512, Height = 512, Format = TextureFormat.BC7 },
            [0xBDD5994B03E7048DUL] = new Texture { Width = 4, Height = 4, Format = TextureFormat.BC3 },
        };
        ulong[] materialColourHashes = [0x7A77BFFFD57301D8UL, 0x7DAFC848630424AFUL, 0xBDD5994B03E7048DUL];
        var palette = drawable.EmbeddedTextures[0xCB1D8F3A56C4DAA8UL];
        Assert.Equal(37, palette.Width);
        Assert.Equal(new byte[] { 35, 20, 7, 255, 204, 6, 6, 255, 170, 208, 230, 255, 255, 255, 255, 255 },
            palette.Rgba.AsSpan(0, 16).ToArray());
        var piece = Gta6DrawableDecoder.BuildPiece(drawable, hash => albedos.GetValueOrDefault(hash), previewPropTint: false);
        var hd = drawable.Geometries.Where(g => g.LodIndex == 0).ToArray();
        Assert.Equal(new[] { 0, 1, 2 }, hd.Select(g => (int)g.ShaderIndex).Distinct().OrderBy(i => i));
        foreach (var geometry in hd)
        {
            var mesh = piece.AllModels.SelectMany(m => m.Meshes).First(m => m.Name == geometry.Name);
            Assert.Same(albedos[materialColourHashes[geometry.ShaderIndex]], mesh.Textures[0]);
            Assert.Equal(geometry.ShaderIndex == 1, mesh.ShaderBucket == Vanta.Core.Shaders.ShaderBucket.Decal1);
            Assert.Equal(1u, mesh.ShaderInputs.GetUInt32(JenkHash.GenHash("ColourTintMode")));
            Assert.Equal(5, mesh.Textures.Length);
            var tint = mesh.Textures[4];
            for (int i = 0; i < geometry.Colors0.Length; i++)
            {
                uint source = geometry.Colors0[i];
                uint packed = BitConverter.ToUInt32(mesh.VertexData, i * mesh.VertexStride + 28);
                Assert.Equal((source >> 16) & 255u, (packed >> 16) & 255u);
                int texel = (int)((source >> 16) & 255u) * 4;
                Assert.Equal(palette.Rgba[texel + 2], tint.Data[texel]);
                Assert.Equal(palette.Rgba[texel + 1], tint.Data[texel + 1]);
                Assert.Equal(palette.Rgba[texel], tint.Data[texel + 2]);
            }
        }
    }

    [SkippableFact]
    public void EcolaBottle_BindsDeclaredLinearBc7BumpOnTheBody()
    {
        TestEnv.RequireGame();
        TestEnv.RequireDumps();
        Skip.IfNot(File.Exists(Path.Combine(TestEnv.DumpsDir, "shader_effects.json")), "Bindings missing.");
        new MaterialsIntegration { DumpsDir = TestEnv.DumpsDir }.Register(null);
        var (system, graphics) = TestEnv.OpenArchive("levels.rpf").LoadResourceSegments(0xfe26e2010L);
        const ulong normalHash = 0x20EAC7121280F80CUL;
        const ulong albedoHash = 0x7A77BFFFD57301D8UL;
        const string name = "prop_am_soda_ecola_bottle_01c";
        var archive = TestEnv.OpenArchive(Path.Combine("data", "ttdb", "maps", "ttdb_maps_4_7.ttpf"));
        var entry = archive.AllEntries.OfType<Vanta.Games.GTA6.RPF9.Rpf9FileEntry>()
            .Single(texture => texture.TextureInfo?.Hash64 == normalHash);
        Assert.Equal(98u, entry.TextureInfo.DxgiFormat);
        var bump = DDSIO.GetTexture(archive.ExtractEtpfTextureWithMips(entry));
        Assert.Equal(TextureFormat.BC7, bump.Format);
        Assert.Equal(512, bump.Width);
        Assert.Equal(512, bump.Height);
        Assert.True(bump.MipLevels > 1);
        var albedo = new Texture { Width = 256, Height = 256, Format = TextureFormat.BC1 };
        var entries = new Dictionary<ulong, Vanta.Games.GTA6.RPF9.Rpf9FileEntry> { [normalHash] = entry };

        Mesh Build(string modelName) => Gta6DrawableDecoder.BuildPiece(
                Gta6DrawableDecoder.DecodeDrawable(system, graphics, modelName),
                hash => hash == normalHash ? bump : hash == albedoHash ? albedo : null, entries)
            .AllModels.SelectMany(m => m.Meshes).Single(m => m.Name == modelName + "_g00_sh00");

        var original = Build(name);
        Assert.Same(bump, original.Textures[1]);
        Assert.Same(albedo, original.Textures[0]);
        Assert.NotNull(original.Textures[4]);
        Assert.Null(Build("unverified_bottle").Textures[1]);
        entries[normalHash] = new()
        {
            TextureInfo = new() { Width = 512, Height = 512, FormatCode = 99, W1 = 99u << 3 }
        };
        var incompatible = Build(name);
        Assert.Null(incompatible.Textures[1]);
        Assert.Same(original.Textures[0], incompatible.Textures[0]);
        Assert.Equal(original.Textures[4].Data, incompatible.Textures[4].Data);
        Assert.Equal(original.VertexData, incompatible.VertexData);
        Assert.Equal(original.ShaderBucket, incompatible.ShaderBucket);
    }

    [SkippableTheory]
    [InlineData("prop_am_roadcone_01a", 0x105a5d3010L, 3, 0xE5E07D1D154DC1ADUL, true)]
    [InlineData("prop_am_ld_roadcone_airtruck_01a", 0x103c471010L, 1, 0xE212772FF45998E2UL, false)]
    public void CompactPropTint_UsesOriginalColourWhenSupported(string name, long offset, int tintIndex,
        ulong paletteHash, bool verifiedDefault)
    {
        TestEnv.RequireGame();
        TestEnv.RequireDumps();
        Skip.IfNot(File.Exists(Path.Combine(TestEnv.DumpsDir, "shader_effects.json")), "Bindings missing.");
        new MaterialsIntegration { DumpsDir = TestEnv.DumpsDir }.Register(null);
        var arc = TestEnv.OpenArchive("levels.rpf");
        var (v, p) = arc.LoadResourceSegments(offset);
        var drawable = Gta6DrawableDecoder.DecodeDrawable(v, p, name);
        var palette = drawable.EmbeddedTextures[paletteHash];
        Assert.Equal(37, palette.Width);
        var geometry = drawable.Geometries.First(g => g.LodIndex == 0 && g.ShaderIndex == 0);
        int index = Array.FindIndex(geometry.Colors0, color => ((color >> 16) & 255u) == (uint)tintIndex);
        Assert.True(index >= 0);
        var albedo = new Texture { Width = 1024, Height = 1024, Format = TextureFormat.BC1 };
        Mesh Build(bool enabled) => Gta6DrawableDecoder.BuildPiece(drawable, _ => albedo, previewPropTint: enabled)
            .AllModels.SelectMany(model => model.Meshes).First(mesh => mesh.Name == geometry.Name);

        var baseline = Build(false);
        Assert.Equal(verifiedDefault, baseline.Textures.Length == 5);
        var mesh = verifiedDefault ? baseline : Build(true);
        Assert.Equal(1u, mesh.ShaderInputs.GetUInt32(JenkHash.GenHash("ColourTintMode")));
        Assert.Equal((uint)tintIndex, (BitConverter.ToUInt32(mesh.VertexData, index * mesh.VertexStride + 28) >> 16) & 255u);
        int texel = tintIndex * 4;
        Assert.Equal(palette.Rgba[texel + 2], mesh.Textures[4].Data[texel]);
        Assert.Equal(palette.Rgba[texel + 1], mesh.Textures[4].Data[texel + 1]);
        Assert.Equal(palette.Rgba[texel], mesh.Textures[4].Data[texel + 2]);

        if (!verifiedDefault)
        {
            var packed = new byte[1024 * 4];
            palette.Rgba.CopyTo(packed, 0);
            drawable.EmbeddedTextures[paletteHash] = palette with { Width = 1024, Rgba = packed };
            Assert.True(Build(true).Textures.Length < 5);
        }
    }

    [SkippableTheory]
    [InlineData("prop_am_roadcone_02a",0x105a5ef010L,0,0xE212772FF45998E2UL,0xFF2452FDu)]
    [InlineData("prop_am_roadcone_02b",0x105a5fb010L,0,0xE129EC9E16E17D5BUL,0xFF2654FFu)]
    [InlineData("prop_am_roadcone_02c",0x105a603010L,1,0xD40BCDD679540015UL,0xFF2452FDu)]
    [InlineData("prop_am_roadcone_light_01a",0x105a621010L,1,0x9529390E8C1073E8UL,0xFF2553FEu)]
    [InlineData("prop_am_punching_bag_01a",0x1048686010L,0,0xA10CFF910231B7F1UL,0xFF373737u)]
    [InlineData("prop_am_punching_bag_yardsale_01a",0x10486dc010L,0,0xA10CFF910231B7F1UL,0xFF373737u)]
    public void OriginalPalette_ReachesShaderWithVertexIndex(string name,long offset,int index,ulong paletteHash,uint expectedRgba)
    {
        Skip.IfNot(File.Exists(Path.Combine(TestEnv.DumpsDir,"shader_effects.json")), "Bindings missing.");
        new MaterialsIntegration { DumpsDir = TestEnv.DumpsDir }.Register(null);
        var arc=TestEnv.OpenArchive("levels.rpf");
        var (v,p)=arc.LoadResourceSegments(offset);
        var d=Gta6DrawableDecoder.DecodeDrawable(v,p,name);
        Assert.NotNull(d);
        var pal=d.EmbeddedTextures[paletteHash];
        Assert.Equal(expectedRgba,BitConverter.ToUInt32(pal.Rgba,index*4));
        var g=d.Geometries.First(x=>x.LodIndex==0 && x.ShaderIndex==0);
        int vertex=Array.FindIndex(g.Colors0,c=>((c>>16)&255u)==index);
        Assert.True(vertex>=0);
        var tex=new Texture {Format=TextureFormat.BC1,Width=1024,Height=1024};
        var piece=Gta6DrawableDecoder.BuildPiece(d,_=>tex);
        var mesh=piece.AllModels.SelectMany(m=>m.Meshes).First(m=>m.Name==g.Name);
        Assert.Equal(56,mesh.VertexStride);
        Assert.Equal((uint)index,(BitConverter.ToUInt32(mesh.VertexData,vertex*mesh.VertexStride+28)>>16)&255u);
        Assert.Equal(1u,mesh.ShaderInputs.GetUInt32(JenkHash.GenHash("ColourTintMode")));
        Assert.Equal(5,mesh.Textures.Length);
        Assert.NotNull(mesh.Textures[4]);
        Assert.Equal(256,mesh.Textures[4].Width);
        var bytes=mesh.Textures[4].Data;
        Assert.Equal(pal.Rgba[index*4+2],bytes[index*4]);
        Assert.Equal(pal.Rgba[index*4+1],bytes[index*4+1]);
        Assert.Equal(pal.Rgba[index*4],bytes[index*4+2]);
    }
}
