using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Collections.Generic;
using Vanta.Core.Engine;
using Vanta.Core.Shaders;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.Integration.Materials;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class GroundPreviewIntegrationTests
{
    [SkippableFact]
    public void AuthoredHeightSwitchOutsideKeyLento_UsesFourLayersAndOptionalHeight()
    {
        TestEnv.RequireGame();
        TestEnv.RequireDumps();
        Skip.IfNot(File.Exists(Path.Combine(TestEnv.DumpsDir, "shader_effects.json")), "Bindings missing.");
        new MaterialsIntegration { DumpsDir = TestEnv.DumpsDir }.Register(null);
        var arc = TestEnv.OpenArchive("levels.rpf");
        var (virtualData, physicalData) = arc.LoadResourceSegments(0x7f45a0010L);
        var drawable = Gta6DrawableDecoder.DecodeDrawable(virtualData, physicalData, "n04_w05_001_hd");
        Assert.NotNull(drawable);
        var height = drawable.FourLayerHeight[0];
        Assert.NotEqual(Vector4.Zero, height.Enabled);
        var geometry = drawable.Geometries.First(g => g.ShaderIndex == 0 && g.LodIndex == 0);
        var resolver = new Texture { Width = 1024, Height = 1024, Format = TextureFormat.BC7 };

        Mesh Build(bool four, bool heights) => Gta6DrawableDecoder.BuildPiece(drawable, _ => resolver,
            previewFourLayer: four, previewGroundNormals: false, previewGroundHeight: heights)
            .AllModels.SelectMany(model => model.Meshes).Single(mesh => mesh.Name == geometry.Name);

        Assert.True(Build(false, true).Textures.Length < 8);
        Assert.Equal(8, Build(true, false).Textures.Length);
        var heightMesh = Build(true, true);
        Assert.Equal(17, heightMesh.Textures.Length);
        Assert.Equal(VantaFourLayerShader.Marker,
            heightMesh.ShaderInputs.GetUInt32(JenkHash.GenHash("MeshPadding1")));
    }

    static Gta6DecodedDrawable Load()
    {
        TestEnv.RequireGame();
        TestEnv.RequireDumps();
        Skip.IfNot(File.Exists(Path.Combine(TestEnv.DumpsDir,"shader_effects.json")), "Bindings missing.");
        new MaterialsIntegration { DumpsDir=TestEnv.DumpsDir }.Register(null);
        var arc=TestEnv.OpenArchive("levels.rpf");
        var (v,p)=arc.LoadResourceSegments(0xf01484010L);
        return Gta6DrawableDecoder.DecodeDrawable(v,p,"s11_w05_012_hd");
    }

    [SkippableFact]
    public void GroundTint_UsesAuthoredParametersAndSharesPackedLayerMaps()
    {
        var drawable = Load();
        int shader = 6;
        var geometry = drawable.Geometries.First(g => g.LodIndex == 0 && g.ShaderIndex == shader);
        Assert.True(drawable.FourLayerTint.TryGetValue(shader, out var tint));
        Assert.Equal(Vector4.One, tint.TextureMode);
        Assert.True(tint.MaskedAmount);

        var record = drawable.ShaderRecords[shader];
        var inputs = LayeredMaterialBindings.Resolve(MaterialsIntegration.Db.Find(record.EffectHash),
            record.ParamHashes, drawable.ShaderSamplers[shader]);
        Assert.Equal(0x9FFC4854DDB710F4UL, inputs.MacroTint);
        var sample = new Texture { Width = 1024, Height = 1024, Format = TextureFormat.BC7 };
        var macro = new Texture { Width = 1024, Height = 1024, Format = TextureFormat.BC1 };
        Mesh Build(bool enabled, bool hasMacro) => Gta6DrawableDecoder.BuildPiece(drawable,
            hash => hash == inputs.MacroTint ? (hasMacro ? macro : null) : sample,
            previewFourLayer: true, previewGroundNormals: false, previewGroundHeight: false, previewGroundTint: enabled)
            .AllModels.SelectMany(model => model.Meshes).First(mesh => mesh.Name == geometry.Name);

        Assert.Equal(8, Build(false, true).Textures.Length);
        Assert.Equal(8, Build(true, false).Textures.Length);
        var mesh = Build(true, true);
        Assert.Equal(19, mesh.Textures.Length);
        Assert.All(mesh.Textures.Skip(12).Take(4), texture => Assert.Same(sample, texture));
        Assert.Null(mesh.Textures[16]);
        Assert.Same(macro, mesh.Textures[17]);
        Assert.Equal(7, mesh.Textures[18].Width);
        Assert.Equal(0.75f, BitConverter.ToSingle(mesh.Textures[18].Data, 2 * 16));
    }

    [SkippableFact]
    public void GroundDecal_BindsVerifiedLinearBc7BumpByDefault()
    {
        var drawable = Load();
        const ulong normalHash = 0x65409E60A9245489UL;
        const string meshName = "s11_w05_012_hd_g74_sh66";
        var albedo = new Texture { Width = 1024, Height = 1024, Format = TextureFormat.BC1 };
        var bump = new Texture { Width = 1024, Height = 1024, Format = TextureFormat.BC7 };
        var entries = new Dictionary<ulong, Vanta.Games.GTA6.RPF9.Rpf9FileEntry>
        {
            [normalHash] = new()
            {
                TextureInfo = new()
                {
                    Width = 1024, Height = 1024, FormatCode = 98, W1 = 98u << 3
                }
            }
        };
        Mesh Build(bool? enabled) => Gta6DrawableDecoder.BuildPiece(drawable,
            hash => hash == normalHash ? bump : albedo, entries, previewFourLayer: false,
            previewGroundNormals: enabled, previewGroundDecalTint: false)
            .AllModels.SelectMany(model => model.Meshes).Single(mesh => mesh.Name == meshName);

        const string option = "VANTA_PREVIEW_GROUND_NORMALS";
        string original = Environment.GetEnvironmentVariable(option);
        try
        {
            Environment.SetEnvironmentVariable(option, null);
            var baseline = Build(false);
            var standard = Build(null);
            Assert.Same(albedo, standard.Textures[0]);
            Assert.Null(baseline.Textures[1]);
            Assert.Same(bump, standard.Textures[1]);
            Assert.Same(bump, Build(true).Textures[1]);
            Assert.Equal(ShaderBucket.Decal1, standard.ShaderBucket);
            Assert.Equal(baseline.VertexData, standard.VertexData);

            Environment.SetEnvironmentVariable(option, "0");
            Assert.Null(Build(null).Textures[1]);
        }
        finally
        {
            Environment.SetEnvironmentVariable(option, original);
        }
    }

    [SkippableFact]
    public void JasonFloorNormal_PreviewBindsAuthoredLinearBc7WithoutChangingGeometry()
    {
        TestEnv.RequireGame();
        TestEnv.RequireDumps();
        Skip.IfNot(File.Exists(Path.Combine(TestEnv.DumpsDir, "shader_effects.json")), "Bindings missing.");
        new MaterialsIntegration { DumpsDir = TestEnv.DumpsDir }.Register(null);
        var (system, graphics) = TestEnv.OpenArchive("levels.rpf").LoadResourceSegments(0x149011010L);
        var drawable = Gta6DrawableDecoder.DecodeDrawable(system, graphics, "ky35_hse1b_house_shell");
        const ulong normalHash = 0x7EBECA6CD5DF2763UL;
        const ulong albedoHash = 0x016E1BFAB769AC6DUL;
        var archive = TestEnv.OpenArchive(Path.Combine("data", "ttdb", "maps", "ttdb_maps_3_7.ttpf"));
        var entry = archive.AllEntries.OfType<Vanta.Games.GTA6.RPF9.Rpf9FileEntry>()
            .Single(texture => texture.TextureInfo?.Hash64 == normalHash);
        Assert.Equal(98u, entry.TextureInfo.DxgiFormat);
        var normal = DDSIO.GetTexture(archive.ExtractEtpfTextureWithMips(entry));
        Assert.Equal(TextureFormat.BC7, normal.Format);
        Assert.Equal(1024, normal.Width);
        Assert.Equal(1024, normal.Height);
        Assert.True(normal.MipLevels > 1);

        var albedo = new Texture { Width = 1024, Height = 1024, Format = TextureFormat.BC1 };
        var entries = new Dictionary<ulong, Vanta.Games.GTA6.RPF9.Rpf9FileEntry> { [normalHash] = entry };
        Mesh Build() => Gta6DrawableDecoder.BuildPiece(drawable,
                hash => hash == normalHash ? normal : hash == albedoHash ? albedo : null, entries,
                previewTwoLayer: false, previewFourLayer: false)
            .AllModels.SelectMany(model => model.Meshes)
            .Single(mesh => mesh.Name == "ky35_hse1b_house_shell_g06_sh06");

        const string option = "VANTA_PREVIEW_JASON_FLOOR_NORMAL";
        string previous = Environment.GetEnvironmentVariable(option);
        try
        {
            Environment.SetEnvironmentVariable(option, null);
            var baseline = Build();
            Environment.SetEnvironmentVariable(option, "1");
            var preview = Build();
            Assert.Null(baseline.Textures[1]);
            Assert.Same(normal, preview.Textures[1]);
            Assert.Same(albedo, preview.Textures[0]);
            Assert.Equal(baseline.ShaderBucket, preview.ShaderBucket);
            Assert.Equal(baseline.VertexData, preview.VertexData);
            Assert.Equal(baseline.Indices, preview.Indices);
        }
        finally
        {
            Environment.SetEnvironmentVariable(option, previous);
        }
    }

    [Fact]
    public void GroundDecalTintCoordinateReadsExportedAndLegacyPlacementFields()
    {
        const string mapId = "levels.rpf@ef095b010";
        var temporary = Directory.CreateTempSubdirectory("vanta-decal-row-");
        try
        {
            var dump = new Vanta.Games.GTA6.Integration.Map.MapDump(temporary.FullName);
            string path = dump.PlacementPath(mapId);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, """
                {"entities":[
                    {"tint_row":1,"fields":{"3c852527":3}},
                    {"fields":{"3c852527":2}},
                    {"fields":{"0dc5f270":255,"540ca436":255}},
                    {"tint_row":99},
                    {"tint_row":-1,"fields":{"3c852527":1}}
                ]}
                """);
            Assert.Equal(new[] { .375f, .625f, .125f, .875f, .375f }, dump.ReadMapFile(mapId).Entities
                .Select(e => Gta6DrawableDecoder.GroundDecalTintCoordinate(e.TintPaletteRow)).ToArray());
        }
        finally
        {
            temporary.Delete(recursive: true);
        }
    }

    [SkippableFact]
    public void RealGroundDecal_IndexedTintKeepsOriginalAlphaAndUv()
    {
        var d=Load();
        var g=d.Geometries.Single(x=>x.GeomIndex==74 && x.ShaderIndex==66 && x.LodIndex==0);
        var tex=new Texture {Width=1024,Height=1024,Format=TextureFormat.BC7};
        var a=Gta6DrawableDecoder.BuildPiece(d,_=>tex,previewGroundDecalTint:false,previewGroundUv:false,previewFourLayer:false);
        var b=Gta6DrawableDecoder.BuildPiece(d,_=>tex,previewGroundDecalTint:true,previewGroundUv:false,previewFourLayer:false);
        var ma=a.AllModels.SelectMany(m=>m.Meshes).Single(m=>m.Name==g.Name);
        var mb=b.AllModels.SelectMany(m=>m.Meshes).Single(m=>m.Name==g.Name);
        Assert.Equal(56,mb.VertexStride);
        Assert.Equal(ShaderBucket.Decal1,mb.ShaderBucket);
        Assert.Equal(5,mb.Textures.Length);
        Assert.NotNull(mb.Textures[4]);
        Assert.Equal(256,mb.Textures[4].Width);
        Assert.Equal(4,mb.Textures[4].Height);
        Assert.Equal(4 * 256 * 4,mb.Textures[4].Data.Length);
        Assert.Equal(1u,mb.ShaderInputs.GetUInt32(JenkHash.GenHash("ColourTintMode")));
        Assert.Same(ma.Textures[0],mb.Textures[0]);
        var pal=d.EmbeddedTextures[0x972A68A3CC40764FUL];
        for (int i = 0; i < pal.Rgba.Length; i += 4)
        {
            Assert.Equal(pal.Rgba[i + 2], mb.Textures[4].Data[i]);
            Assert.Equal(pal.Rgba[i + 1], mb.Textures[4].Data[i + 1]);
            Assert.Equal(pal.Rgba[i], mb.Textures[4].Data[i + 2]);
            Assert.Equal(pal.Rgba[i + 3], mb.Textures[4].Data[i + 3]);
        }
        for(int k=0;k<g.Positions.Length;k++)
        {
            int o=k*56;
            uint raw=g.Colors0[k], col=BitConverter.ToUInt32(mb.VertexData,o+28);
            Assert.Equal(raw & 0xFFFF0000u,col & 0xFFFF0000u);
            Assert.Equal(g.Uv0[k].X,BitConverter.ToSingle(mb.VertexData,o+32));
            Assert.Equal(g.Uv0[k].Y,BitConverter.ToSingle(mb.VertexData,o+36));
            int idx=(int)((raw>>16)&255u)*4;
            Assert.Equal(pal.Rgba[idx+2],mb.Textures[4].Data[idx]);
        }
        Assert.Equal(ma.Indices,mb.Indices);
    }

    [SkippableFact]
    public void HeightPreviewHonorsRealDisabledSwitch_AndWiresSyntheticActiveCase()
    {
        var d=Load();
        var g=d.Geometries.Single(x=>x.GeomIndex==2 && x.ShaderIndex==2 && x.LodIndex==0);
        var original=d.FourLayerHeight[g.ShaderIndex];
        Assert.Equal(Vector4.Zero,original.Enabled);
        var cache=new Dictionary<ulong,Texture>();
        Texture Resolve(ulong h)
        {
            if(!cache.TryGetValue(h,out var t)) cache[h]=t=new Texture {Width=1024,Height=1024,Format=TextureFormat.BC7};
            return t;
        }
        var a=Gta6DrawableDecoder.BuildPiece(d,Resolve,previewGroundUv:false,previewFourLayer:true,previewGroundNormals:false,previewGroundHeight:true);
        Assert.Equal(8,a.AllModels.SelectMany(m=>m.Meshes).Single(m=>m.Name==g.Name).Textures.Length);
        // Artificially enable only in this decoded test object; game and runtime assets stay untouched.
        d.FourLayerHeight[g.ShaderIndex]=original with {Enabled=Vector4.One};
        var b=Gta6DrawableDecoder.BuildPiece(d,Resolve,previewGroundUv:false,previewFourLayer:true,previewGroundNormals:false,previewGroundHeight:true);
        var m=b.AllModels.SelectMany(x=>x.Meshes).Single(x=>x.Name==g.Name);
        Assert.Equal(17,m.Textures.Length);
        Assert.Equal(VantaFourLayerShader.Marker,m.ShaderInputs.GetUInt32(JenkHash.GenHash("MeshPadding1")));
        Assert.Equal(TextureFormat.R32G32B32A32F,m.Textures[16].Format);
        var rec=d.ShaderRecords[g.ShaderIndex];
        var bindings=LayeredMaterialBindings.Resolve(MaterialsIntegration.Db.Find(rec.EffectHash),rec.ParamHashes,d.ShaderSamplers[g.ShaderIndex]);
        for(int k=0;k<4;k++) Assert.Same(Resolve(bindings.Layers[k].MaterialA),m.Textures[12+k]);
        var f=Gta6DrawableDecoder.BuildPiece(d,h=>h==bindings.Layers[1].MaterialA?null:Resolve(h),previewGroundUv:false,previewFourLayer:true,previewGroundNormals:false,previewGroundHeight:true);
        Assert.Equal(8,f.AllModels.SelectMany(x=>x.Meshes).Single(x=>x.Name==g.Name).Textures.Length);
    }
}
