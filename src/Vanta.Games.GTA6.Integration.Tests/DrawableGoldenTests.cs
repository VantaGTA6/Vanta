using System;
using System.IO;
using System.Linq;
using Vanta.Core.Engine;
using Vanta.Core.Rendering;
using Vanta.Core.Shaders;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.Integration.Materials;
using Vanta.Games.GTA6.RPF9;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests;

[Trait("Category", "Golden")]
public class DrawableGoldenTests
{
    [Fact]
    public void DefaultShader_ClearsTintForTheNextMesh()
    {
        using var palette = new SharpDX.Direct3D11.ShaderResourceView(IntPtr.Zero);
        using var sampler = new SharpDX.Direct3D11.SamplerState(IntPtr.Zero);
        var shader = new DefaultShader();
        shader.TintMap.Update(palette, sampler);
        var mesh = new RenderableMesh { TextureCount = 3, Textures = new RenderableTexture[3] };

        Assert.True(shader.UpdateMeshVars(mesh));
        Assert.Null(shader.TintMap.ShaderResourceView);
        Assert.Null(shader.TintMap.SamplerState);
    }

    static Gta6DecodedDrawable Decode(string rpf, long offset, string name)
    {
        var arc = TestEnv.OpenArchive(rpf);
        var (d1, d2) = arc.LoadResourceSegments(offset);
        Assert.True(d1.Length > 0 || d2.Length > 0, $"{name}: segmentos vazios");
        return Gta6DrawableDecoder.DecodeDrawable(d1, d2, name);
    }

    [SkippableFact]
    public void FoodTrailer02a_Geometry()
    {
        var d = Decode("levels.rpf", 0x220E64010, "food_trailer_02a");
        Assert.Equal(33, d.Geometries.Count);
        Assert.Equal(53454, d.Geometries.Sum(g => g.Positions.Length));
        Assert.Equal(58601, d.Geometries.Sum(g => g.Indices.Length / 3));
        Assert.Equal(2, d.Geometries.Select(g => g.LodIndex).Distinct().Count());
    }

    [SkippableFact]
    public void RacingBarrier_GraphicsCanStartWithWhitePaletteTexels()
    {
        var archive = TestEnv.OpenArchive("levels.rpf");
        var (system, graphics) = archive.LoadResourceSegments(0x1044807010);
        Assert.Equal(5440, system.Length);
        Assert.Equal(4464, graphics.Length);
        Assert.All(graphics.Take(16), channel => Assert.Equal((byte)0xFF, channel));
        Assert.Contains(graphics, channel => channel != 0xFF);

        var drawable = Gta6DrawableDecoder.DecodeDrawable(system, graphics, "prop_am_racing_barrier_07b_batchlod");
        Assert.NotNull(drawable);
        Assert.Equal(2, drawable.Geometries.Count);
        Assert.Equal(65, drawable.Geometries.Sum(mesh => mesh.Positions.Length));
        Assert.Equal(36, drawable.Geometries.Sum(mesh => mesh.Indices.Length / 3));
    }

    [SkippableFact]
    public void UiPanel_UsesItsDeclaredLinearLuminanceAsDiffuse()
    {
        TestEnv.RequireDumps();
        new MaterialsIntegration { DumpsDir = TestEnv.DumpsDir }.Register(null);
        const ulong hash = 0x34DFA9CBBB6ED58AUL;
        const long offset = 0x1038C8F010;
        var archive = TestEnv.OpenArchive(TestEnv.FindTtpf("ttdb_props_2_3"));
        var original = archive.AllEntries.OfType<Rpf9FileEntry>().Single(e => e.TextureInfo?.Hash64 == hash);
        var luma = DDSIO.GetTexture(archive.ExtractEtpfTextureWithMips(original));
        Assert.Equal(TextureFormat.L8, luma.Format);
        Assert.All(luma.Data.Take(512 * 512), value => Assert.Equal((byte)29, value));
        var entries = new System.Collections.Generic.Dictionary<ulong, Rpf9FileEntry> { [hash] = original };
        Texture Resolve(ulong id) => id == hash ? luma : null;

        var panel = Decode("levels.rpf", offset, "prop_am_ld_ui_1mx1m");
        var piece = Gta6DrawableDecoder.BuildPiece(panel, Resolve, entries);
        var mesh = Assert.Single(piece.AllModels.SelectMany(model => model.Meshes));
        var diffuse = mesh.Textures[0];
        Assert.Equal(TextureFormat.A8B8G8R8, diffuse.Format);
        Assert.Equal(new byte[] { 29, 29, 29, 255 }, diffuse.Data.Take(4).ToArray());
        Assert.Equal(6, Assert.Single(panel.Geometries).Indices.Length);
        Assert.Null(Gta6DrawableDecoder.BuildPiece(panel, _ => null, entries));
        var other = Decode("levels.rpf", offset, "unverified_panel");
        Assert.Null(Gta6DrawableDecoder.BuildPiece(other, Resolve, entries));
    }

    [SkippableFact]
    public void PedTshirt_Geometry()
    {
        var d = Decode("packs.rpf", 0x0C89D2010, "ped_tshirt");
        Assert.Equal(7171, d.Geometries.Sum(g => g.Positions.Length));
        Assert.Equal(9370, d.Geometries.Sum(g => g.Indices.Length / 3));
    }

    [SkippableFact]
    public void OwlSkel_Skeleton()
    {
        var arc = TestEnv.OpenArchive("packs.rpf");
        var (d1, _) = arc.LoadResourceSegments(0x0456E9010);
        var sk = Gta6SkeletonDecoder.DecodeSkeleton(d1, "owl_skel");
        Assert.NotNull(sk);
        Assert.Equal(137, sk.Bones.Count);
        Assert.Equal("SKEL_ROOT", sk.Bones[0].Name);
    }

    [SkippableTheory]
    [InlineData(0x1eb9a9010L, "bk_04_building_02d", null)]
    [InlineData(0x203349010L, "bk_04_building_02d_lod", "bk_04_building_02d_lod")]
    public void Pegassi_InteriorLayerMasksDoNotControlOpacity(long offset, string name, string member)
    {
        Skip.IfNot(File.Exists(Path.Combine(TestEnv.DumpsDir, "shader_effects.json")), "Sem os bindings de materiais");
        new MaterialsIntegration { DumpsDir = TestEnv.DumpsDir }.Register(null);

        var arc = TestEnv.OpenArchive("levels.rpf");
        var (d1, d2) = arc.LoadResourceSegments(offset);
        var drawable = Gta6DrawableDecoder.DecodeDrawable(d1, d2, name, member);
        const ulong windowAtlasHash = 0x7CDA8CB6C3AAF33F;
        var windowAtlas = new Texture { Format = TextureFormat.BC7, Width = 1024, Height = 512 };
        var piece = Gta6DrawableDecoder.BuildPiece(drawable, hash => hash == windowAtlasHash ? windowAtlas : null);
        var windows = piece.AllModels.SelectMany(model => model.Meshes)
            .Where(mesh => ReferenceEquals(mesh.Textures?.FirstOrDefault(), windowAtlas)).ToArray();
        Assert.Equal(5, windows.Length);
        foreach (var mesh in windows)
        {
            Assert.Equal(ShaderBucket.Solid, mesh.ShaderBucket);
            Assert.Equal(0f, mesh.ShaderInputs.GetFloat(JenkHash.GenHash("AlphaScale")));
        }
    }

    [SkippableFact]
    public void Pegassi_WindowPreviewUsesRoomColourAndKeepsExterior()
    {
        Skip.IfNot(File.Exists(Path.Combine(TestEnv.DumpsDir, "shader_effects.json")), "Sem os bindings de materiais");
        new MaterialsIntegration { DumpsDir = TestEnv.DumpsDir }.Register(null);
        const ulong atlasHash = 0x7CDA8CB6C3AAF33F;
        const ulong interiorHash = 0x155D643E63A2E9C8;
        var atlas = LoadTexture("ttdb_maps_7_7", atlasHash);
        var interior = LoadTexture("ttdb_maps_0_7", interiorHash);
        var drawable = Decode("levels.rpf", 0x1eb9a9010L, "bk_04_building_02d");
        Texture Resolve(ulong hash) => hash == atlasHash ? atlas : hash == interiorHash ? interior : null;

        var piece = Gta6DrawableDecoder.BuildPiece(drawable, Resolve);
        var preview = piece.AllModels.SelectMany(model => model.Meshes).Single(mesh => mesh.Index == 10).Textures[0];
        Assert.NotSame(atlas, preview);
        Assert.True(preview.MipLevels > 1);

        byte[] original = DDSIO.GetPixels(atlas, 0);
        byte[] composited = DDSIO.GetPixels(preview, 0);
        Assert.Equal(original[..4], composited[..4]);
        int window = (125 * atlas.Width + 245) * 4;
        Assert.Equal(original[window + 3], composited[window + 3]);
        Assert.True(composited[window] + composited[window + 1] + composited[window + 2] > 30);
    }

    [SkippableFact]
    public void JasonHouse_TwoLayerGeometryKeepsBlendInputs()
    {
        var drawable = Decode("levels.rpf", 0x70015f010L, "ky_35_playerhousec_01_a");
        var geometry = Assert.Single(drawable.Geometries, g => g.LodIndex == 0 && g.ShaderIndex == 4);
        Assert.Equal(2564, geometry.Positions.Length);
        Assert.Equal(geometry.Positions.Length, geometry.Colors1.Length);
        Assert.Equal(0u, geometry.Colors1.Min(color => color & 0xFFu));
        Assert.Equal(254u, geometry.Colors1.Max(color => color & 0xFFu));
        Assert.Equal(geometry.Positions.Length, geometry.Uv1.Length);
        Assert.Contains(Enumerable.Range(0, geometry.Uv1.Length), vertex => geometry.Uv0[vertex] != geometry.Uv1[vertex]);
    }

    [SkippableFact]
    public void JasonHouse_SidingKeepsItsEmbeddedTintPalette()
    {
        Skip.IfNot(File.Exists(Path.Combine(TestEnv.DumpsDir, "shader_effects.json")), "Sem os bindings de materiais");
        new MaterialsIntegration { DumpsDir = TestEnv.DumpsDir }.Register(null);
        var drawable = Decode("levels.rpf", 0x70015f010L, "ky_35_playerhousec_01_a");
        var geometry = Assert.Single(drawable.Geometries, g => g.LodIndex == 0 && g.GeomIndex == 19);
        const ulong sidingHash = 0xB557C96E42DFE103UL;
        var siding = new Texture { Format = TextureFormat.BC1, Width = 1024, Height = 1024 };
        var piece = Gta6DrawableDecoder.BuildPiece(drawable, hash => hash == sidingHash ? siding : null);
        var mesh = Assert.Single(piece.AllModels.SelectMany(model => model.Meshes), m => m.Name == geometry.Name);
        Assert.Same(siding, mesh.Textures[0]);
        Assert.Equal(1u, mesh.ShaderInputs.GetUInt32(JenkHash.GenHash("ColourTintMode")));

        var tint = mesh.Textures[4];
        Assert.Equal(256, tint.Width);
        Assert.Equal(1, tint.Height);
        const byte tealIndex = 42;
        int vertex = Array.FindIndex(geometry.Colors0, color => ((color >> 16) & 0xFFu) == tealIndex);
        Assert.True(vertex >= 0);
        Assert.Equal(tealIndex, mesh.VertexData[vertex * mesh.VertexStride + 30]);
        Assert.Equal(new byte[] { 0xAA, 0xAE, 0x80 }, tint.Data.AsSpan(tealIndex * 4, 3).ToArray());
    }

    [SkippableFact]
    public void MarquisPreview_UsesAuthoredHullColoursAndKeepsDecalCoverage()
    {
        Skip.IfNot(File.Exists(Path.Combine(TestEnv.DumpsDir, "shader_effects.json")), "Sem os bindings de materiais");
        new MaterialsIntegration { DumpsDir = TestEnv.DumpsDir }.Register(null);
        var arc = TestEnv.OpenArchive("levels.rpf");
        var palette = Gta6VehicleMaterialPreview.LoadPalette(arc, Gta6VehicleMaterialPreview.MarquisOffset);
        Assert.NotNull(palette);
        Assert.Null(Gta6VehicleMaterialPreview.LoadPalette(arc, Gta6VehicleMaterialPreview.MarquisOffset + 16));
        var drawable = Decode("levels.rpf", Gta6VehicleMaterialPreview.MarquisOffset, "prop_am_boat_marquis_brians_01a");

        const ulong deckHash = 0xAAEFABEDD120FC08UL;
        const ulong decalHash = 0x33473A34F7B740E2UL;
        const ulong dirtHash = 0xE93DB60252E83ED4UL;
        var deck = LoadTexture("ttdb_vehicles", deckHash);
        var decal = LoadTexture("ttdb_props_2_3", decalHash);
        var dirt = new Texture { Format = TextureFormat.BC1, Width = 1024, Height = 1024 };
        Texture Resolve(ulong hash) => hash switch { deckHash => deck, decalHash => decal, dirtHash => dirt, _ => null };
        var piece = Gta6DrawableDecoder.BuildPiece(drawable, Resolve, vehiclePreviewPalette: palette);
        var model = piece.Lods[0].Models[0];

        Mesh hull = model.Meshes.Single(mesh => mesh.Name.Contains("_g00_", StringComparison.Ordinal));
        var hullGeometry = drawable.Geometries.Single(geometry => geometry.Name == hull.Name);
        int blueVertex = Array.FindIndex(hullGeometry.Colors0, color => (color >> 24) == 1u);
        int whiteVertex = Array.FindIndex(hullGeometry.Colors0, color => (color >> 24) == 0u);
        Assert.True(blueVertex >= 0 && whiteVertex >= 0);
        Assert.Equal(1u, hull.ShaderInputs.GetUInt32(JenkHash.GenHash("ColourTintMode")));
        Assert.Equal((byte)129, hull.VertexData[blueVertex * hull.VertexStride + 30]);
        Assert.Equal((byte)128, hull.VertexData[whiteVertex * hull.VertexStride + 30]);
        Assert.Equal(new byte[] { 0x9A, 0x5A, 0x29, 0xFF, 0xDC, 0xE0, 0xE3, 0xFF }, hull.Textures[4].Data[..8]);
        Assert.Equal(new byte[] { 0xD7, 0xD7, 0xD7, 0xFF, 0xC7, 0x6B, 0x1B, 0xFF }, hull.Textures[4].Data.AsSpan(128 * 4, 8).ToArray());

        Mesh deckMesh = model.Meshes.Single(mesh => mesh.Name.Contains("_g01_", StringComparison.Ordinal));
        Assert.NotSame(deck, deckMesh.Textures[0]);
        var detail = DDSIO.GetPixels(deckMesh.Textures[0], 0);
        Assert.Equal(detail[0], detail[1]);
        Assert.Equal(detail[1], detail[2]);
        Assert.True(deckMesh.Textures[0].MipLevels > 1);

        Mesh decalMesh = model.Meshes.Single(mesh => mesh.Name.Contains("_g11_", StringComparison.Ordinal));
        Assert.Equal(byte.MaxValue, decalMesh.VertexData[31]);
        var original = DDSIO.GetPixels(decal, 0);
        var preview = DDSIO.GetPixels(decalMesh.Textures[0], 0);
        Assert.Equal(original.Length, preview.Length);
        for (int alpha = 3; alpha < original.Length; alpha += 4)
            Assert.Equal(original[alpha], preview[alpha]);

        Mesh dirtMesh = model.Meshes.Single(mesh => mesh.Name.Contains("_g04_", StringComparison.Ordinal));
        Assert.Same(dirt, dirtMesh.Textures[0]);
    }

    [SkippableFact]
    public void UtilityPoleBatchSlod_UsesEmbeddedColoursInsteadOfSpecular()
    {
        var drawable = Decode("levels.rpf", 0xFBBA4A010L, "prop_am_utilitypole_01d_batchslod");
        var geometry = Assert.Single(drawable.Geometries);
        bool requestedSpecular = false;
        var piece = Gta6DrawableDecoder.BuildPiece(drawable, hash =>
        {
            requestedSpecular |= hash == 0x59932052CC65CBEEUL;
            return null;
        });
        var mesh = Assert.Single(piece.AllModels.SelectMany(model => model.Meshes));
        Assert.False(requestedSpecular);
        Assert.Equal(new byte[] { 255, 255, 255 }, mesh.Textures[0].Data[..3]);
        Assert.Equal(1u, mesh.ShaderInputs.GetUInt32(JenkHash.GenHash("ColourTintMode")));
        Assert.Equal(new byte[] { 0x50, 0x68, 0x7B, 0xFF }, mesh.Textures[4].Data.AsSpan(4, 4).ToArray());
        for (int i = 0; i < geometry.Colors0.Length; i++)
            Assert.Equal((byte)(geometry.Colors0[i] >> 16), mesh.VertexData[mesh.VertexStride * i + 30]);
    }

    [SkippableFact]
    public void WoodFenceBatchSlod_PreservesBakedVertexColours()
    {
        var drawable = Decode("levels.rpf", 0xFBB3F7010L, "prop_am_fence_wood_06b_batchslod");
        var geometry = Assert.Single(drawable.Geometries);
        var specular = new Texture { Format = TextureFormat.BC1, Width = 4, Height = 4 };
        var piece = Gta6DrawableDecoder.BuildPiece(drawable, hash => hash == 0x59932052CC65CBEEUL ? specular : null);
        var mesh = Assert.Single(piece.AllModels.SelectMany(model => model.Meshes));
        Assert.True(mesh.Textures == null || mesh.Textures.Length == 0 || mesh.Textures[0] == null);
        Assert.Equal(geometry.Colors0[0] | 0xFF000000u, BitConverter.ToUInt32(mesh.VertexData, 28));
    }

    private static Texture LoadTexture(string archive, ulong hash)
    {
        var file = TestEnv.OpenArchive(TestEnv.FindTtpf(archive));
        var entry = file.AllEntries.OfType<Rpf9FileEntry>().Single(item => item.TextureInfo?.Hash64 == hash);
        return DDSIO.GetTexture(file.ExtractEtpfTextureWithMips(entry));
    }
}
