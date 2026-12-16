using System;
using System.Collections.Generic;
using System.Linq;
using Vanta.Core.Engine;
using Vanta.Core.Rendering;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.Integration.Materials;
using Vanta.Games.GTA6.RPF9;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class AlphaCutoutPreviewTests
{
    const ulong MaskHash=0xC7645DF8D09CC7C9UL;
    [Fact]
    public void SingleSampleDepth_OnlyMarkedCutoutChangesHistoricFallback()
    {
        var cutout=Vanta.Core.Shaders.ShaderState.Cutout;
        var legacy=cutout.ForSampleCount(1,false);
        var preview=cutout.ForSampleCount(1,true);
        Assert.Equal(Vanta.Core.Shaders.ShaderState.Blend.Default,preview.BlendState);
        Assert.Equal(Vanta.Core.Shaders.ShaderState.Depth.Enabled,preview.DepthState);
        Assert.Equal(Vanta.Core.Shaders.ShaderState.Depth.DisableWrite,legacy.DepthState);
        Assert.Equal(cutout.RasterState,preview.RasterState);
        Assert.Equal(cutout.PackedVal,cutout.ForSampleCount(4,true).PackedVal);
        foreach(var state in new[]{Vanta.Core.Shaders.ShaderState.Decal,Vanta.Core.Shaders.ShaderState.Solid,Vanta.Core.Shaders.ShaderState.Alpha})
            Assert.Equal(state.PackedVal,state.ForSampleCount(1,true).PackedVal);
    }
    [Fact]
    public void Eligibility_RequiresAuthoredPrimaryAndExactAlphaFormat()
    {
        var effect=AlphaCutoutPreview.Effect;
        var rec=new ShaderRecord(0,effect,new[]{0x0DF47048u,AlphaCutoutPreview.PrimaryParameter});
        var samplers=new Dictionary<int,ulong>{{0,2},{1,MaskHash}};
        var info=new EtpfTextureInfo{Hash64=MaskHash,Width=4,Height=4,W1=65u<<3};
        bool Check(string model,uint fx,bool cutout,ShaderRecord record,ulong hash,EtpfTextureInfo i)=>
            AlphaCutoutPreview.IsEligible(model,fx,cutout,record,samplers,hash,i);
        Assert.True(Check("prop_am_test",effect,true,rec,MaskHash,info));
        Assert.False(Check("prop_am_test",effect,false,rec,MaskHash,info));
        Assert.False(Check("ped_test",effect,true,rec,MaskHash,info));
        Assert.False(Check("prop_am_test",1,true,rec,MaskHash,info));
        Assert.False(Check("prop_am_test",effect,true,rec,2,info));
        Assert.False(Check("prop_am_test",effect,true,rec,MaskHash,new EtpfTextureInfo{Hash64=MaskHash,Width=4,Height=4,W1=61u<<3}));
        Assert.False(Check("prop_am_test",effect,true,rec,MaskHash,new EtpfTextureInfo{Hash64=MaskHash,Width=4,Height=4,W1=65u<<3,Slices=2}));
        samplers.Remove(1);
        Assert.False(Check("prop_am_test",effect,true,rec,MaskHash,info));
    }

    [Fact]
    public void ExpandedMask_RequiresCompleteNeutralPayload()
    {
        var info=new EtpfTextureInfo{Width=4,Height=4,W1=65u<<3};
        var data=Enumerable.Repeat((byte)255,64).ToArray();data[3]=0;data[7]=127;
        var t=Texture.Create("mask",4,4,TextureFormat.A8B8G8R8,data,false,TextureSamplerPreset.PointClamp);
        Assert.Same(t,AlphaCutoutPreview.ValidateExpanded(t,info));
        t.Data[0]=254;Assert.Null(AlphaCutoutPreview.ValidateExpanded(t,info));t.Data[0]=255;
        t.Data=t.Data[..^1];Assert.Null(AlphaCutoutPreview.ValidateExpanded(t,info));
        Assert.Null(AlphaCutoutPreview.ValidateExpanded(null,info));
    }
    [SkippableFact]
    public void RealCutout_RecoversAuthoredMaskOnEveryLod()
    {
        TestEnv.RequireGame();TestEnv.RequireDumps();
        new MaterialsIntegration{DumpsDir=TestEnv.DumpsDir}.Register(null);
        var manager=new Rpf9FileManager(new GTA6Game());
        foreach(var file in System.IO.Directory.EnumerateFiles(TestEnv.GameDir,"*.ttpf",System.IO.SearchOption.AllDirectories))
            manager.AllArchives.Add(TestEnv.OpenArchive(System.IO.Path.GetRelativePath(TestEnv.GameDir,file)));
        manager.InitArchivesComplete();
        var mask=manager.TryLoadTextureByHash(MaskHash);
        Assert.NotNull(mask);
        var entry=manager.TexturesByHash[MaskHash];
        var dds=((Rpf9File)entry.Archive).ExtractEtpfTextureWithMips(entry);
        Assert.Equal(65u,entry.TextureInfo.DxgiFormat);
        Assert.Equal(28u,BitConverter.ToUInt32(dds,128));
        Assert.Same(mask,AlphaCutoutPreview.ValidateExpanded(mask,entry.TextureInfo));
        var alpha=mask.Data.Where((_,i)=>i%4==3).ToArray();
        Assert.Contains((byte)0,alpha);
        Assert.Contains((byte)255,alpha);
        var original=(byte[])mask.Data.Clone();
        using var upload=new TextureUploadInspection(SharpDX.Direct3D.DriverType.Warp);
        var checkedUpload=upload.Check(new MaterialInspectionRow(0,"prop_batch_dirt_cutout","diffusetex","Albedo",MaskHash.ToString("X16"),"ETPF","","","Prepared",()=>mask));
        Assert.True(checkedUpload.State=="D3D11 upload OK",checkedUpload.Detail);
        System.Console.WriteLine($"MASK {mask.Format} {mask.Width}x{mask.Height} mips={mask.MipLevels} bytes={mask.Data.Length} alpha0={alpha.Count(x=>x==0)} alpha255={alpha.Count(x=>x==255)} {checkedUpload.Detail}");
        foreach(var (name,offset) in new[]{("prop_am_fence_chainlink_01c_nc",0x105c7fe010L),("prop_am_fence_wire_01a",0x105da68010L),("prop_am_gate_compound_02b_r_nc",0x1062030010L)})
        {
            var (s,g)=TestEnv.OpenArchive("levels.rpf").LoadResourceSegments(offset);
            var d=Gta6DrawableDecoder.DecodeDrawable(s,g,name);
            var geoms=d.Geometries.Where(x=>d.ShaderRecords.TryGetValue(x.ShaderIndex,out var rec)
                && rec.EffectHash==JenkHash.GenHash("prop_batch_dirt_cutout")
                && Gta6ShaderResolver.ClassifyByEffect(rec,d.ShaderSamplers[x.ShaderIndex])?.AlbedoHash==MaskHash).ToArray();
            Assert.NotEmpty(geoms);
            foreach(var g0 in d.Geometries.Where(x=>x.LodIndex==0))
            {
                var lo=g0.Positions.Aggregate(System.Numerics.Vector3.Min);
                var hi=g0.Positions.Aggregate(System.Numerics.Vector3.Max);
                var uv0=g0.Uv0?.Aggregate(System.Numerics.Vector2.Min);
                var uv1=g0.Uv0?.Aggregate(System.Numerics.Vector2.Max);
                System.Console.WriteLine($"GEOM {name} {g0.Name} shader={g0.ShaderIndex} bucket={g0.RenderBucket} V={g0.Positions.Length} T={g0.Indices.Length/3} bounds={lo}..{hi} UV={uv0}..{uv1} bones={string.Join(",",g0.BonePalette??Array.Empty<uint>())}");
            }
            var cache=new Dictionary<ulong,Texture>{{MaskHash,mask}};
            Texture Resolve(ulong h){if(!cache.TryGetValue(h,out var t))cache[h]=t=manager.TryLoadTextureByHash(h);return t;}
            Mesh[] Build(bool enabled)=>Gta6DrawableDecoder.BuildPiece(d,Resolve,manager.TexturesByHash,previewAlphaCutout:enabled)
                .AllModels.SelectMany(x=>x.Meshes).ToArray();
            var before=Build(false);
            var after=Build(true);
            Assert.All(geoms,x=>Assert.DoesNotContain(before,m=>m.Name==x.Name));
            Assert.Equal(before.Length+geoms.Length,after.Length);
            foreach(var g0 in geoms)
            {
                var m=Assert.Single(after,x=>x.Name==g0.Name);
                Assert.Equal(g0.Indices,m.Indices);
                Assert.Equal(g0.Positions.Length,m.VertexCount);
                Assert.Equal(Vanta.Core.Shaders.ShaderBucket.Alpha1,m.ShaderBucket);
                Assert.Equal(Vanta.Core.Shaders.ShaderState.Cutout,m.ShaderState);
                Assert.Same(mask,m.Textures[0]);
            }
            foreach(var b in before)
            {
                var a=Assert.Single(after,m=>m.Index==b.Index);
                Assert.Equal(b.VertexData,a.VertexData);Assert.Equal(b.Indices,a.Indices);
                Assert.Equal(b.Textures?.Select(x=>x?.Name),a.Textures?.Select(x=>x?.Name));
            }
            Piece Split(bool alpha=true,bool singleSample=false,bool clip=false)=>Gta6DrawableDecoder.BuildPiece(d,Resolve,manager.TexturesByHash,
                previewAlphaCutout:alpha,previewCutoutPassSplit:true,previewCutoutSingleSampleDepth:singleSample,previewCutoutSingleSampleClip:clip);
            var split=Split();
            foreach(var gr in d.Geometries.GroupBy(x=>(x.LodIndex,x.NativeModelIndex)))
            {
                var points=gr.SelectMany(x=>x.Positions).ToArray();
                System.Console.WriteLine($"PASS_GROUP {name} {gr.Key} T={gr.Sum(x=>x.Indices.Length/3)} min={points.Aggregate(System.Numerics.Vector3.Min)} max={points.Aggregate(System.Numerics.Vector3.Max)}");
            }
            System.Console.WriteLine($"PASS_LAYOUT {name} layout={d.LayoutKind} groups={string.Join(";",d.Geometries.GroupBy(x=>(x.LodIndex,x.NativeModelIndex,x.NativeModelMask,x.NativeModelGeometryCount)).Select(x=>$"{x.Key}:{x.Count()}"))}");
            var splitMeshes=split.AllModels.SelectMany(x=>x.Meshes).ToDictionary(m=>m.Index);
            Assert.Equal(after.Length,splitMeshes.Count);
            foreach(var m in after)
            {
                var other=splitMeshes[m.Index];
                Assert.Equal(m.VertexData,other.VertexData);Assert.Equal(m.Indices,other.Indices);
                Assert.Equal(m.Textures?.Select(t=>t?.Name),other.Textures?.Select(t=>t?.Name));
            }
            int splitCount=0;
            foreach(var lod in split.Lods)
            {
                if(lod.Models.Length!=2)continue;
                var main=Assert.Single(lod.Models,x=>x.RenderInMainView);
                var shadow=Assert.Single(lod.Models,x=>!x.RenderInMainView);
                Assert.True(main.RenderInEnvmapView);Assert.False(main.RenderInShadowView);
                Assert.True(shadow.RenderInShadowView);Assert.False(shadow.RenderInEnvmapView);
                Assert.All(main.Meshes,m=>Assert.Equal((byte)0xED,d.Geometries[m.Index].NativeModelMask));
                Assert.All(shadow.Meshes,m=>Assert.Equal((byte)0x82,d.Geometries[m.Index].NativeModelMask));
                Assert.Contains(shadow.Meshes,m=>ReferenceEquals(m.Textures?[0],mask));
                splitCount++;
            }
            System.Console.WriteLine($"PASS_SPLIT {name} {splitCount}/{geoms.Length} paired LODs");
            Assert.Equal(geoms.Length,splitCount);
            Assert.DoesNotContain(splitMeshes.Values,m=>m.PreviewSingleSampleCutoutDepth);
            var single=Split(singleSample:true);
            var singleMeshes=single.AllModels.SelectMany(x=>x.Meshes).ToDictionary(m=>m.Index);
            Assert.Equal(splitMeshes.Count,singleMeshes.Count);
            int marked=0;
            foreach(var l in single.Lods)
            foreach(var model0 in l.Models)
            foreach(var m in model0.Meshes){
                var other=splitMeshes[m.Index];
                Assert.Equal(other.VertexData,m.VertexData);Assert.Equal(other.Indices,m.Indices);
                Assert.Equal(other.ShaderState.PackedVal,m.ShaderState.PackedVal);
                bool expected=model0.RenderInMainView && d.Geometries[m.Index].NativeModelMask==0xED &&
                    m.ShaderState.PackedVal==Vanta.Core.Shaders.ShaderState.Cutout.PackedVal;
                Assert.Equal(expected,m.PreviewSingleSampleCutoutDepth);
                if(expected)marked++;
            }
            Assert.True(marked>0);
            var clipped=Split(singleSample:true,clip:true).AllModels.SelectMany(x=>x.Meshes).ToDictionary(m=>m.Index);
            Assert.Equal(singleMeshes.Count,clipped.Count);
            foreach(var (i,m) in clipped){
                var previous=singleMeshes[i];
                Assert.Equal(previous.VertexData,m.VertexData);Assert.Equal(previous.Indices,m.Indices);
                Assert.Equal(previous.Textures?.Select(t=>t?.Name),m.Textures?.Select(t=>t?.Name));
                Assert.False(m.PreviewSingleSampleCutoutDepth);
                Assert.Equal(previous.PreviewSingleSampleCutoutDepth,m.PreviewSingleSampleCutoutClip);
            }
            Assert.DoesNotContain(Split(false,clip:true).AllModels.SelectMany(m=>m.Meshes),m=>m.PreviewSingleSampleCutoutClip);
            System.Console.WriteLine($"MSAA1_CLIP_MARKED {name} {clipped.Values.Count(m=>m.PreviewSingleSampleCutoutClip)}/{clipped.Count}");
            System.Console.WriteLine($"MSAA1_DEPTH_MARKED {name} {marked}/{singleMeshes.Count}");
            Assert.DoesNotContain(Split(false,true).AllModels.SelectMany(m=>m.Meshes),m=>m.PreviewSingleSampleCutoutDepth);
            Assert.All(Split(false).Lods,l=>Assert.Single(l.Models));
            var savedMask=geoms[0].NativeModelMask;
            geoms[0].NativeModelMask=0xFF;
            Assert.Single(Split().Lods[geoms[0].LodIndex].Models);
            geoms[0].NativeModelMask=savedMask;
            cache[MaskHash]=null;
            Assert.All(geoms,x=>Assert.DoesNotContain(Build(true),m=>m.Name==x.Name));
            Assert.All(Split().Lods,l=>Assert.Single(l.Models));
            cache[MaskHash]=mask;
            Assert.Equal(original,mask.Data);
            System.Console.WriteLine($"{name} before={before.Length} after={after.Length} restored={geoms.Length} targetLODs={string.Join(",",geoms.Select(g=>g.LodIndex))}");
        }
    }
}
