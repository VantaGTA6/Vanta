using System;
using System.Collections.Generic;
using System.Linq;
using Vanta.Core.Engine;
using Vanta.Core.Rendering;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.Integration.Materials;
using Vanta.Games.GTA6.RPF9;
using SharpDX.Direct3D;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class AlbedoColorSpacePreviewTests
{
    [Theory]
    [InlineData(TextureFormat.BC1,72u,TextureFormat.BC1SRGB)]
    [InlineData(TextureFormat.BC2,75u,TextureFormat.BC2SRGB)]
    [InlineData(TextureFormat.BC3,78u,TextureFormat.BC3SRGB)]
    [InlineData(TextureFormat.BC7,99u,TextureFormat.BC7SRGB)]
    [InlineData(TextureFormat.A8B8G8R8,29u,TextureFormat.A8B8G8R8SRGB)]
    [InlineData(TextureFormat.A8R8G8B8,91u,TextureFormat.A8R8G8B8SRGB)]
    public void Restore_UsesSeparateResourceWithoutChangingBytes(TextureFormat linear,uint dxgi,TextureFormat srgb)
    {
        var source = Texture.Create("source",4,4,linear,new byte[64],false,TextureSamplerPreset.PointClamp);
        var info = new EtpfTextureInfo { Width=4,Height=4,W1=dxgi<<3 };
        var result = AlbedoColorSpacePreview.RestoreSrgb(source,info);
        Assert.NotSame(source,result);
        Assert.Equal(srgb,result.Format);
        Assert.Equal(linear,source.Format);
        Assert.Same(source.Data,result.Data);
        Assert.Equal(source.Sampler,result.Sampler);
        Assert.Same(result,AlbedoColorSpacePreview.RestoreSrgb(result,info));
        Assert.Same(source,AlbedoColorSpacePreview.RestoreSrgb(source,new EtpfTextureInfo { Width=4,Height=4,W1=(uint)linear<<3 }));
        Assert.Same(source,AlbedoColorSpacePreview.RestoreSrgb(source,new EtpfTextureInfo { Width=8,Height=4,W1=dxgi<<3 }));
        source.IsCube=true;
        Assert.Same(source,AlbedoColorSpacePreview.RestoreSrgb(source,info));
    }

    [SkippableFact]
    public void RealStandardMaterials_CompareBaselineAndOptIn()
    {
        TestEnv.RequireGame();
        TestEnv.RequireDumps();
        new MaterialsIntegration { DumpsDir=TestEnv.DumpsDir }.Register(null);
        using var probe = new TextureUploadInspection(DriverType.Warp);
        var samples = new (string Name,long Offset,string Store,ulong Hash,TextureFormat Expected)[]
        {
            ("prop_am_camera_action_01a",0x1008580010L,"ttdb_props_1_3",0xE4311782DAE8CAB1UL,TextureFormat.BC1SRGB),
            ("prop_am_cs_jewel_tray_01a",0x1031e05010L,"ttdb_props_1_3",0xD5768CF4F8CB08D9UL,TextureFormat.BC3SRGB),
            ("prop_am_shelf_metal_06b",0x107aecc010L,"ttdb_maps_2_7",0x4141D9BAA69DAF6AUL,TextureFormat.BC7SRGB),
            ("prop_am_chair_gaming_01a",0x100bcd1010L,"ttdb_props_1_3",0x7187A76421DB98F9UL,TextureFormat.BC1SRGB),
            ("prop_am_shelf_plastic_02b",0x107b105010L,"ttdb_props_3_3",0xC3CFF4B42708454BUL,TextureFormat.BC1SRGB)
        };
        foreach(var sample in samples)
        {
            var (s,g)=TestEnv.OpenArchive("levels.rpf").LoadResourceSegments(sample.Offset);
            var d=Gta6DrawableDecoder.DecodeDrawable(s,g,sample.Name);
            var arc=TestEnv.OpenArchive(TestEnv.FindTtpf(sample.Store));
            var entry=Assert.Single(arc.AllEntries.OfType<Rpf9FileEntry>(),e=>e.TextureInfo?.Hash64==sample.Hash);
            var source=DDSIO.GetTexture(arc.ExtractEtpfTextureWithMips(entry));
            Assert.NotNull(source);
            var index=new Dictionary<ulong,Rpf9FileEntry>{{sample.Hash,entry}};
            Texture Resolve(ulong h)=>h==sample.Hash?source:null;
            var baseline=Gta6DrawableDecoder.BuildPiece(d,Resolve,index,previewAlbedoSrgb:false);
            var experiment=Gta6DrawableDecoder.BuildPiece(d,Resolve,index,previewAlbedoSrgb:true);
            var before=baseline.AllModels.SelectMany(m=>m.Meshes).Where(m=>ReferenceEquals(m.Textures?[0],source)).ToArray();
            Assert.NotEmpty(before);
            var after=experiment.AllModels.SelectMany(m=>m.Meshes).Where(m=>m.Textures?[0]?.Format==sample.Expected).ToArray();
            // Jewel tray and shelf panels are cutout; the tray and chair are skinned.
            if (sample.Name is "prop_am_cs_jewel_tray_01a" or "prop_am_shelf_metal_06b" or "prop_am_chair_gaming_01a")
            {
                Assert.Empty(after);
                Assert.All(before,m=>Assert.Same(source,Assert.Single(experiment.AllModels.SelectMany(x=>x.Meshes),x=>x.Name==m.Name).Textures[0]));
                var restored=AlbedoColorSpacePreview.RestoreSrgb(source,entry.TextureInfo);
                Assert.Equal(sample.Expected,restored.Format);
                var excludedUpload=probe.Check(new MaterialInspectionRow(0,"standard","preview","Albedo","","","","","Prepared",()=>restored));
                Assert.True(excludedUpload.State=="D3D11 upload OK",excludedUpload.Detail);
                System.Console.WriteLine($"{sample.Name}: excluded from mesh preview (skinned/cutout), isolated {restored.Format} upload OK");
                continue;
            }
            Assert.True(after.Length>0,$"{sample.Name}: source={source.Format}/{source.Width}x{source.Height}/depth {source.Depth}/mips {source.MipLevels}/autogen {source.AutoGenMips}; original={entry.TextureInfo.DxgiFormat}/{entry.TextureInfo.Width}x{entry.TextureInfo.Height}/slices {entry.TextureInfo.Slices}; restore={AlbedoColorSpacePreview.RestoreSrgb(source,entry.TextureInfo).Format}; geometries={string.Join(";",d.Geometries.Select(g=>$"{g.Name}:shader {g.ShaderIndex},bucket {g.RenderBucket},skin {g.HasSkinning}"))}; before={string.Join(",",before.Select(m=>m.Name))}; after={string.Join(";",experiment.AllModels.SelectMany(m=>m.Meshes).Select(m=>$"{m.Name}:{m.Textures?[0]?.Format}"))}");
            foreach(var mesh in after)
            {
                var old=Assert.Single(before,m=>m.Name==mesh.Name);
                Assert.Equal(old.VertexData,mesh.VertexData);
                Assert.Equal(old.Indices,mesh.Indices);
                Assert.Same(source.Data,mesh.Textures[0].Data);
                Assert.NotSame(source,mesh.Textures[0]);
                var row=new MaterialInspectionRow(0,"standard","preview","Albedo","","","","","Prepared",()=>mesh.Textures[0]);
                var result=probe.Check(row);
                Assert.True(result.State=="D3D11 upload OK",result.Detail);
                System.Console.WriteLine($"{sample.Name}: {source.Format} -> {mesh.Textures[0].Format}, {result.Detail}");
            }
        }
    }
}
