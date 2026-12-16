using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;
using Vanta.Core.Shaders;
using Vanta.Games.GTA6.Integration.Materials;
using Vanta.Games.GTA6.RPF9;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class StaticPropColorMatrixTests
{
    [SkippableFact]
    public void RealFamilyMatrix()
    {
        var output=Environment.GetEnvironmentVariable("VANTA_COLOR_MATRIX_DIR");
        Skip.IfNot(!string.IsNullOrWhiteSpace(output),"Opt-in real-resource colour matrix.");
        TestEnv.RequireGame();TestEnv.RequireDumps();
        Directory.CreateDirectory(output);
        new MaterialsIntegration{DumpsDir=TestEnv.DumpsDir}.Register(null);
        var repo=Directory.GetParent(TestEnv.DumpsDir).Parent.FullName;
        using var audit=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(repo,"export","diagnostics","static-rc2-refine-2026-12-04","audit-final","sample.json")));
        var selected=audit.RootElement.GetProperty("results").EnumerateArray().Select(m=>(Name:m.GetProperty("name").GetString(),Offset:m.GetProperty("offset").GetInt64(),Kind:m.GetProperty("kind").GetString())).ToList();
        foreach(var (name,offset) in new[]{("prop_am_construction_chute_01b",0x1056490010L),("prop_am_electricbox_18a",0x105acc2010L),("prop_am_roof_vent_01a",0xfc2a9e010L),("prop_am_gate_res_02a_frame",0x1061a69010L),("prop_am_camera_action_01a",0x1008580010L),("prop_am_shelf_plastic_02b",0x107b105010L)})
            if(!selected.Any(m=>m.Offset==offset))selected.Add((name,offset,"control"));
        var manager=new Rpf9FileManager(new GTA6Game());
        foreach(var file in Directory.EnumerateFiles(TestEnv.GameDir,"*.ttpf",SearchOption.AllDirectories))
            manager.AllArchives.Add(TestEnv.OpenArchive(Path.GetRelativePath(TestEnv.GameDir,file)));
        manager.InitArchivesComplete();
        var levels=TestEnv.OpenArchive("levels.rpf");
        var rows=new List<object>();
        foreach(var model in selected)
        {
            var(s,gfx)=levels.LoadResourceSegments(model.Offset);
            var d=Gta6DrawableDecoder.DecodeDrawable(s,gfx,model.Name);
            Assert.NotNull(d);
            var descriptors=EmbeddedTextureDescriptors.FindReferenced(s,gfx.Length,d.EmbeddedTextures.Keys.ToHashSet());
            var cache=new Dictionary<ulong,Texture>();
            Texture Resolve(ulong h){if(!cache.TryGetValue(h,out var t))cache[h]=t=manager.TryLoadTextureByHash(h);return t;}
            Piece Build(bool srgb,bool tint,bool dirtColor=false)=>Gta6DrawableDecoder.BuildPiece(d,Resolve,manager.TexturesByHash,
                previewStandardDirt:true,previewBatchDirt:true,previewPropTint:tint,previewAlbedoSrgb:srgb,
                previewDirtRgNormals:true,previewDirtProperties:true,previewAuthoredBump:true,previewDirtSecondaryTint:true,
                previewDirtUv:true,previewDirtVertexMask:true,previewBowlingWear:false,previewAlphaCutout:true,previewCutoutPassSplit:true,previewDirtColorSpace:dirtColor);
            var before=Build(false,true)?.AllModels.SelectMany(m=>m.Meshes).ToDictionary(m=>m.Index)??new();
            var after=Build(true,true)?.AllModels.SelectMany(m=>m.Meshes).ToDictionary(m=>m.Index)??new();
            var noTint=Build(true,false)?.AllModels.SelectMany(m=>m.Meshes).ToDictionary(m=>m.Index)??new();
            var colored=Build(true,true,true)?.AllModels.SelectMany(m=>m.Meshes).ToDictionary(m=>m.Index)??new();
            Assert.Equal(before.Keys.OrderBy(x=>x),after.Keys.OrderBy(x=>x));
            Assert.Equal(after.Keys.OrderBy(x=>x),colored.Keys.OrderBy(x=>x));
            var declared=DrawableMaterialInspection.Describe(d,manager.TexturesByHash).ToLookup(row=>row.Material);
            foreach(var (geom,i) in d.Geometries.Select((g,i)=>(g,i)))
            {
                if(!d.ShaderRecords.TryGetValue(geom.ShaderIndex,out var rec)||!d.ShaderSamplers.TryGetValue(geom.ShaderIndex,out var samplers))continue;
                ulong H(uint param){int slot=Array.IndexOf(rec.ParamHashes,param);return slot>=0&&samplers.TryGetValue(slot,out var h)?h:0;}
                var fx=MaterialsIntegration.Db?.Find(rec.EffectHash)?.Name??rec.EffectHash.ToString("X8");
                var primary=H(0xC8E8C282);var secondary=H(0x0DF47048);var palette=H(0x2C8D7182);
                var pInfo=manager.TexturesByHash.GetValueOrDefault(primary)?.TextureInfo;
                var sInfo=manager.TexturesByHash.GetValueOrDefault(secondary)?.TextureInfo;
                d.EmbeddedTextures.TryGetValue(palette,out var pal);
                var indices=geom.Colors0?.Select(c=>(int)((c>>16)&255)).Distinct().OrderBy(x=>x).ToArray()??Array.Empty<int>();
                before.TryGetValue(i,out var b);after.TryGetValue(i,out var a);noTint.TryGetValue(i,out var nt);
                Texture T(Mesh m,int slot)=>m?.Textures?.Length>slot?m.Textures[slot]:null;
                uint Mode(Mesh m)=>m?.ShaderInputs?.GetUInt32(JenkHash.GenHash("ColourTintMode"))??0u;
                bool SamePayload(Texture x,Texture y)=>x==null?y==null:y!=null&&x.Data.AsSpan().SequenceEqual(y.Data);
                if(a!=null){
                    Assert.Equal(b.VertexData,a.VertexData);Assert.Equal(b.Indices,a.Indices);
                    Assert.True(SamePayload(T(b,0),T(a,0)));
                    for(int slot=1;slot<(a.Textures?.Length??0);slot++)Assert.Same(T(b,slot),T(a,slot));
                }
                colored.TryGetValue(i,out var c);
                if(c!=null){
                    Assert.Equal(a.VertexData,c.VertexData);Assert.Equal(a.Indices,c.Indices);
                    Assert.Equal(a.ShaderInputs?.Data,c.ShaderInputs?.Data);
                    Assert.Equal(a.Textures?.Length,c.Textures?.Length);
                    for(int slot=0;slot<(c.Textures?.Length??0);slot++){
                        var oldTexture=T(a,slot);var newTexture=T(c,slot);
                        if(ReferenceEquals(oldTexture,newTexture) ||
                            (oldTexture!=null && newTexture!=null && oldTexture.Format==newTexture.Format &&
                            oldTexture.Name==newTexture.Name && ReferenceEquals(oldTexture.Data,newTexture.Data)))continue;
                        Assert.True(slot is 0 or 5);
                        Assert.True(a.ShaderInputs?.GetUInt32(JenkHash.GenHash("MeshPadding1"))==VantaStandardDirtShader.Marker);
                        Assert.NotEqual("prop_am_bowling_ball_01a",model.Name);
                        Assert.Same(T(a,slot).Data,T(c,slot).Data);
                        Assert.Contains("SRGB",T(c,slot).Format.ToString());
                        Assert.Equal((slot==0?primary:secondary).ToString("X16"),T(c,slot).Name.Split(' ')[0].Replace("0x",""));
                    }
                    if(model.Name=="prop_am_bowling_ball_01a")
                        for(int slot=0;slot<(a.Textures?.Length??0);slot++)Assert.Same(T(a,slot),T(c,slot));
                }
                var boundPal=T(a,4);
                bool indexed=Mode(a)==1&&pal!=null&&boundPal?.Name=="tintpalettetex_"+palette.ToString("X16");
                int checkedTexels=0;
                descriptors.TryGetValue(palette,out var paletteDescriptor);
                if(indexed){
                    Assert.Equal(256,boundPal.Width);Assert.Equal(1,boundPal.Height);
                    Assert.All(indices,k=>Assert.InRange(k,0,Math.Min(pal.Width,256)-1));
                    for(int v=0;v<geom.Colors0.Length;v++)
                        Assert.Equal((geom.Colors0[v]>>16)&255u,(BitConverter.ToUInt32(a.VertexData,v*a.VertexStride+28)>>16)&255u);
                    foreach(int k in indices){
                        int p=k*4;Assert.Equal(pal.Rgba[p],boundPal.Data[p+2]);Assert.Equal(pal.Rgba[p+1],boundPal.Data[p+1]);Assert.Equal(pal.Rgba[p+2],boundPal.Data[p]);Assert.Equal(pal.Rgba[p+3],boundPal.Data[p+3]);checkedTexels++;
                    }
                }
                var materialBindings=declared[geom.ShaderIndex].Select(row=>new {row.Parameter,row.Role,row.Hash,row.Source,row.Format,row.Status}).ToArray();
                var gpuSlots=(c?.Textures??Array.Empty<Texture>()).Select((t,k)=>new {slot=k,name=t?.Name,format=t?.Format.ToString(),width=t?.Width,height=t?.Height,mips=t?.MipLevels}).ToArray();
                rows.Add(new {model=model.Name,model.Kind,model.Offset,mesh=geom.Name,lod=geom.LodIndex,material=geom.ShaderIndex,effect=fx,geom.RenderBucket,geom.HasSkinning,
                    materialBindings,gpuSlots,shaderMarker=c?.ShaderInputs?.GetUInt32(JenkHash.GenHash("MeshPadding1")),
                    primary=primary.ToString("X16"),primaryDxgi=pInfo?.DxgiFormat,primaryFormat=T(a,0)?.Format.ToString(),primaryName=T(a,0)?.Name,primaryBefore=T(b,0)?.Format.ToString(),primaryRestored=!ReferenceEquals(T(a,0),T(b,0)),
                    secondary=secondary.ToString("X16"),secondaryDxgi=sInfo?.DxgiFormat,secondaryFormat=T(a,5)?.Format.ToString(),secondaryName=T(a,5)?.Name,
                    palette=palette.ToString("X16"),paletteWidth=pal?.Width,paletteDxgi=paletteDescriptor?.DxgiFormat,paletteIndices=indices,checkedTexels,indexed,paletteFormat=boundPal?.Format.ToString(),paletteMode=Mode(a),paletteModeWithoutFlag=Mode(nt),loaded=a!=null,
                    dirt=a?.ShaderInputs?.GetUInt32(JenkHash.GenHash("MeshPadding1"))==VantaStandardDirtShader.Marker,
                    dirtColorPrimary=T(c,0)?.Format.ToString(),dirtColorSecondary=T(c,5)?.Format.ToString(),dirtColorPrimaryChanged=T(a,0)?.Format!=T(c,0)?.Format,dirtColorSecondaryChanged=T(a,5)?.Format!=T(c,5)?.Format});
            }
        }
        File.WriteAllText(Path.Combine(output,"matrix.json"),JsonSerializer.Serialize(new{models=selected.Count,rows},new JsonSerializerOptions{WriteIndented=true}));
        System.Console.WriteLine($"COLOR_MATRIX models={selected.Count} meshes={rows.Count}");
        Assert.True(rows.Count>500);
    }
}
