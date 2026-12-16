using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.Integration.Materials;
using Vanta.Games.GTA6.RPF9;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class StandardDirtParameterTests
{
    [Fact]
    public void Scalars_PreserveMissingAndRejectInvalidValues()
    {
        var v=new Dictionary<uint,float[]> {
            [0xF6712B81]=new[]{0.25f}, [0xB5FE3ACB]=new[]{0.04f},
            [0x8B8582AC]=new[]{float.NaN}, [0xE9437406]=new[]{1f,2f},
            [0x381999F3]=new[]{0f}
        };
        var p=StandardDirtParameters.FromConstants(v);
        Assert.Equal(0.25f,p.PreviewBumpScale);
        Assert.Equal(0.04f,p.Fresnel);
        Assert.Null(p.Translucency);
        Assert.Null(p.HardAlphaBlend);
        Assert.Null(p.PuddleHeightBias);
        Assert.Equal(0f,p.Unknown381999F3);
        Assert.Null((p with { Bumpiness=-1 }).PreviewBumpScale);
        Assert.Null((p with { Bumpiness=100 }).PreviewBumpScale);
        Assert.Equal(0f,(p with { Bumpiness=0 }).PreviewBumpScale);
        Assert.Null(StandardDirtParameters.Read(new byte[40],new ShaderRecord(0,0,new uint[0])));
    }

    [Fact]
    public void SecondaryUv_AuthoredHashPairAndPivot()
    {
        var v=new Dictionary<uint,float[]>{{0xDC50E20B,new[]{2f,3f}},{0x90F20D1D,new[]{.25f,-.5f}}};
        var p=StandardDirtParameters.FromConstants(v);
        Assert.Equal(new Vector4(2,3,.25f,-.5f),p.PreviewSecondaryUv);
        Assert.Equal(new Vector2(.75f,-1),StandardDirtParameters.TransformSecondaryUv(new Vector2(.25f,.5f),p.PreviewSecondaryUv.Value));
        Assert.Equal(new Vector2(.75f,.5f),StandardDirtParameters.TransformSecondaryUv(new Vector2(.75f,.5f),new Vector4(1,1,0,0)));
        v.Remove(0x90F20D1D);
        Assert.Null(StandardDirtParameters.FromConstants(v).PreviewSecondaryUv);
        v[0x90F20D1D]=new[]{float.PositiveInfinity,0f};
        Assert.Null(StandardDirtParameters.FromConstants(v).PreviewSecondaryUv);
        Assert.Null((p with {SecondaryUv=new Vector4(129,1,0,0)}).PreviewSecondaryUv);
    }

    [SkippableFact]
    public void SecondaryUv_InspectNonIdentityCandidates()
    {
        TestEnv.RequireGame();TestEnv.RequireDumps();
        new MaterialsIntegration{DumpsDir=TestEnv.DumpsDir}.Register(null);
        foreach(var (name,offset) in new[]{
            ("prop_am_bowling_ball_01a",0x104a6d6010L),
            ("prop_am_container_flatrack_lowered",0x1077708010L),
            ("prop_am_chair_stadium_nm38_01c",0x100b010010L),
            ("prop_am_roof_vent_15a",0xfc2c0e010L),
            ("prop_am_construction_chute_01b",0x1056490010L),
            ("prop_am_door_comind_11a_r",0x1007bd9010L),
            ("prop_am_billboard_pontoon_adverts_01a",0x104efcf010L),
            ("prop_am_dumpster_biohazard_01a",0x1050a9f010L)
        }){
            var (s,g)=TestEnv.OpenArchive("levels.rpf").LoadResourceSegments(offset);
            var d=Gta6DrawableDecoder.DecodeDrawable(s,g,name);
            Assert.NotEmpty(d.StandardDirtConstants);
            foreach(var (slot,v) in d.StandardDirtConstants)
                System.Console.WriteLine($"DIRT_UV_CANDIDATE {name} slot={slot} uv={v.SecondaryUv} static={d.Geometries.Count(x=>x.ShaderIndex==slot&&!x.HasSkinning)}");
        }
    }

    [SkippableFact]
    public void SecondaryUv_RealFamiliesAndLodsPreserveOtherStreams()
    {
        TestEnv.RequireGame();TestEnv.RequireDumps();
        new MaterialsIntegration{DumpsDir=TestEnv.DumpsDir}.Register(null);
        foreach(var (name,offset,primaryStore,primary,secondaryStore,secondary,batch) in new[]{
            ("prop_am_electricbox_18a",0x105acc2010L,"ttdb_maps_1_7",0xC33F5CA647462889UL,"ttdb_maps_7_7",0xDB2635325AEB9947UL,false),
            ("prop_am_gate_res_02a_frame",0x1061a69010L,"ttdb_props_0_3",0xBF4399816A1FAF88UL,"ttdb_maps_3_7",0x528C40CA9226D2BBUL,true),
            ("prop_am_roof_vent_01a",0xfc2a9e010L,"ttdb_props_0_3",0x99FB3D3B32E225D0UL,"ttdb_maps_6_7",0xD4E567B875244CD6UL,false)
        }){
            var (s,g)=TestEnv.OpenArchive("levels.rpf").LoadResourceSegments(offset);
            var d=Gta6DrawableDecoder.DecodeDrawable(s,g,name);
            var index=new Dictionary<ulong,Rpf9FileEntry>();var textures=new Dictionary<ulong,Texture>();
            foreach(var (store,hash) in new[]{(primaryStore,primary),(secondaryStore,secondary)}){
                var arc=TestEnv.OpenArchive(TestEnv.FindTtpf(store));var e=Assert.Single(arc.AllEntries.OfType<Rpf9FileEntry>(),x=>x.TextureInfo?.Hash64==hash);
                index[hash]=e;textures[hash]=DDSIO.GetTexture(arc.ExtractEtpfTextureWithMips(e));
            }
            Piece Build(bool on,bool dirt=true,bool vertexMask=false)=>Gta6DrawableDecoder.BuildPiece(d,h=>textures.GetValueOrDefault(h),index,
                previewStandardDirt:dirt,previewBatchDirt:batch,previewDirtUv:on,previewBowlingWear:false,previewDirtVertexMask:vertexMask);
            var before=Build(false).AllModels.SelectMany(m=>m.Meshes).ToArray();
            var maskOn=Build(false,vertexMask:true).AllModels.SelectMany(m=>m.Meshes).ToArray();
            foreach(var m in maskOn.Where(m=>m.ShaderInputs?.GetUInt32(JenkHash.GenHash("MeshPadding1"))==Vanta.Core.Shaders.VantaStandardDirtShader.Marker)){
                var old=Assert.Single(before,x=>x.Name==m.Name);
                var geom=d.Geometries.First(x=>x.Name==m.Name);
                Assert.Equal(0f,BitConverter.ToSingle(old.ShaderInputs.Data,64));
                Assert.Equal(!batch&&geom.Colors0?.Length==m.VertexCount?1f:0f,BitConverter.ToSingle(m.ShaderInputs.Data,64));
                Assert.Equal(old.VertexData,m.VertexData);
                if(geom.Colors0!=null)for(int v=0;v<m.VertexCount;v++)
                    Assert.Equal(geom.Colors0[v],BitConverter.ToUInt32(m.VertexData,v*80+36));
            }
            var originals=d.Geometries.Where(x=>x.Uv1!=null).ToDictionary(x=>x.Name,x=>x.Uv1.ToArray());
            var authored=d.StandardDirtConstants.ToDictionary(k=>k.Key,k=>k.Value);
            foreach(var (slot,v) in authored)System.Console.WriteLine($"DIRT_UV_AUTHORED {name} slot={slot} {v.SecondaryUv}");
            void Verify(bool controlled){
                int count=0,changed=0;
                foreach(var m in Build(true).AllModels.SelectMany(m=>m.Meshes).Where(m=>m.ShaderInputs?.GetUInt32(JenkHash.GenHash("MeshPadding1"))==Vanta.Core.Shaders.VantaStandardDirtShader.Marker)){
                    var geom=d.Geometries.First(x=>x.Name==m.Name);
                    var old=Assert.Single(before,x=>x.Name==m.Name);
                    var transform=d.StandardDirtConstants[geom.ShaderIndex].PreviewSecondaryUv;
                    Assert.NotNull(transform);
                    Assert.Equal(old.Indices,m.Indices);
                    Assert.Equal(old.Textures,m.Textures);
                    for(int v=0;v<m.VertexCount;v++){
                        var at=v*80;
                        var expected=StandardDirtParameters.TransformSecondaryUv(originals[m.Name][v],transform.Value);
                        Assert.Equal(expected.X,BitConverter.ToSingle(m.VertexData,at+48));
                        Assert.Equal(expected.Y,BitConverter.ToSingle(m.VertexData,at+52));
                        Assert.True(old.VertexData.AsSpan(at,48).SequenceEqual(m.VertexData.AsSpan(at,48)));
                        Assert.True(old.VertexData.AsSpan(at+56,24).SequenceEqual(m.VertexData.AsSpan(at+56,24)));
                        if(!old.VertexData.AsSpan(at+48,8).SequenceEqual(m.VertexData.AsSpan(at+48,8)))changed++;
                    }
                    Assert.Equal(originals[m.Name],geom.Uv1);
                    count++;
                }
                Assert.True(count>0);
                if(controlled)Assert.True(changed>0);
                System.Console.WriteLine($"DIRT_UV_BIND {name} controlled={controlled} meshes={count} changedVertices={changed}");
            }
            Verify(false);
            foreach(var (slot,v) in authored)d.StandardDirtConstants[slot]=v with {SecondaryUv=new Vector4(2,3,.25f,-.5f)};
            Verify(true);
            foreach(var (slot,v) in authored)d.StandardDirtConstants[slot]=v with {SecondaryUv=null};
            var fallback=Build(true).AllModels.SelectMany(m=>m.Meshes).ToArray();
            foreach(var m in fallback)Assert.Equal(Assert.Single(before,x=>x.Name==m.Name).VertexData,m.VertexData);
        }
    }

    [SkippableFact]
    public void RealMaterials_AuthoredScalarsAndControlledNormalBinding()
    {
        TestEnv.RequireGame();
        TestEnv.RequireDumps();
        new MaterialsIntegration { DumpsDir=TestEnv.DumpsDir }.Register(null);
        var samples=new (string Name,long Offset,string PrimaryStore,ulong Primary,string SecondaryStore,ulong Secondary)[]
        {
            ("prop_am_bowling_ball_01a",0x104a6d6010L,null,0xB9F80AF0614A9AC6UL,"ttdb_props_1_3",0x5A9724764444D0D1UL),
            ("prop_am_electricbox_18a",0x105acc2010L,"ttdb_maps_1_7",0xC33F5CA647462889UL,"ttdb_maps_7_7",0xDB2635325AEB9947UL),
            ("prop_am_roof_vent_01a",0xfc2a9e010L,"ttdb_props_0_3",0x99FB3D3B32E225D0UL,"ttdb_maps_6_7",0xD4E567B875244CD6UL)
        };
        foreach(var sample in samples)
        {
            var (s,g)=TestEnv.OpenArchive("levels.rpf").LoadResourceSegments(sample.Offset);
            var d=Gta6DrawableDecoder.DecodeDrawable(s,g,sample.Name);
            Assert.NotEmpty(d.StandardDirtConstants);
            foreach(var (slot,p) in d.StandardDirtConstants)
                System.Console.WriteLine($"{sample.Name} shader={slot} {p}");
            if(sample.Name=="prop_am_bowling_ball_01a")
            {
                var p=Assert.Single(d.StandardDirtConstants).Value;
                Assert.Equal(1f,p.Bumpiness);
                Assert.Equal(0f,p.Translucency);
                Assert.Equal(0f,p.HardAlphaBlend);
                Assert.Equal(0f,p.Unknown381999F3);
                Assert.Equal(-1f,p.Unknown98C98378);
            }
            var index=new Dictionary<ulong,Rpf9FileEntry>();
            Texture Load(string store,ulong hash)
            {
                if(store==null)return null;
                var arc=TestEnv.OpenArchive(TestEnv.FindTtpf(store));
                var e=Assert.Single(arc.AllEntries.OfType<Rpf9FileEntry>(),e=>e.TextureInfo?.Hash64==hash);
                index[hash]=e;
                return DDSIO.GetTexture(arc.ExtractEtpfTextureWithMips(e));
            }
            var primary=Load(sample.PrimaryStore,sample.Primary);
            var secondary=Load(sample.SecondaryStore,sample.Secondary);
            var rgNormal=Texture.Create("synthetic RG normal",16,16,TextureFormat.R8G8U,new byte[512],false,TextureSamplerPreset.PointClamp);
            var bcNormal=Texture.Create("synthetic BC1 normal",16,16,TextureFormat.BC1,new byte[128],false,TextureSamplerPreset.PointClamp);
            var normalHashes=d.ShaderRecords.Where(x=>d.ShaderSamplers.ContainsKey(x.Key))
                .Select(x=>StandardDirtBindings.Resolve(x.Value,d.ShaderSamplers[x.Key])?.Normal ?? 0)
                .Where(x=>x!=0).ToHashSet();
            Texture Resolve(ulong h,Texture n)=>h==sample.Primary?primary:h==sample.Secondary?secondary:normalHashes.Contains(h)?n:null;
            // Controlled non-default value isolates the new binding from the authored sample distribution.
            foreach(var key in d.StandardDirtConstants.Keys.ToArray())
                d.StandardDirtConstants[key]=d.StandardDirtConstants[key] with { Bumpiness=0.25f };
            Piece Build(Texture n,bool on)=>Gta6DrawableDecoder.BuildPiece(d,h=>Resolve(h,n),index,previewBowlingWear:false,previewStandardDirt:true,previewAuthoredBump:on);
            var before=Build(rgNormal,false).AllModels.SelectMany(m=>m.Meshes).ToArray();
            var after=Build(rgNormal,true).AllModels.SelectMany(m=>m.Meshes).Where(m=>m.ShaderInputs?.GetUInt32(JenkHash.GenHash("MeshPadding1"))==Vanta.Core.Shaders.VantaStandardDirtShader.Marker && ReferenceEquals(m.Textures[1],rgNormal)).ToArray();
            Assert.NotEmpty(after);
            foreach(var mesh in after)
            {
                var old=Assert.Single(before,m=>m.Name==mesh.Name);
                Assert.Equal(0.25f,mesh.ShaderInputs.GetFloat(JenkHash.GenHash("BumpScale")));
                Assert.NotEqual(0.25f,old.ShaderInputs.GetFloat(JenkHash.GenHash("BumpScale")));
                Assert.Equal(old.VertexData,mesh.VertexData);
                Assert.Equal(old.Indices,mesh.Indices);
                Assert.Null(mesh.Textures[2]);
            }
            var unsupported=Build(bcNormal,true).AllModels.SelectMany(m=>m.Meshes).ToArray();
            foreach(var mesh in after)
                Assert.NotEqual(0.25f,Assert.Single(unsupported,m=>m.Name==mesh.Name).ShaderInputs.GetFloat(JenkHash.GenHash("BumpScale")));
        }
    }
}
