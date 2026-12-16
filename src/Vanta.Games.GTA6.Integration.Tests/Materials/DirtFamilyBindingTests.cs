using System;
using System.Collections.Generic;
using System.Linq;
using Vanta.Core.Utilities;
using Vanta.Core.Engine;
using Vanta.Core.Shaders;
using Vanta.Games.GTA6.Integration.Materials;
using Vanta.Games.GTA6.RPF9;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class DirtFamilyBindingTests
{
    [Fact]
    public void BatchDirt_ExplicitSlotsNeverPromoteSecondary()
    {
        Assert.Equal(0xFB0D7769u,JenkHash.GenHash("prop_batch_dirt"));
        var rec=new ShaderRecord(0,0xFB0D7769,new uint[]{0x0DF47048,0xC6F46E79,0x1E77BF4C,0xC8E8C282});
        var samplers=new Dictionary<int,ulong>{{0,11},{1,22},{2,33},{3,44}};
        Assert.Equal(new Gta6PbrHashes(44,33,22),Gta6ShaderResolver.ClassifyByEffect(rec,samplers).Value);
        samplers.Remove(3);
        Assert.Equal(0UL,Gta6ShaderResolver.ClassifyByEffect(rec,samplers).Value.AlbedoHash);
        Assert.Null(StandardDirtBindings.Resolve(rec with {EffectHash=JenkHash.GenHash("prop_batch_dirt_cutout")},samplers));
    }

    [SkippableFact]
    public void BatchDirt_OptInDualUvPreviewPreservesFallback()
    {
        TestEnv.RequireGame();
        TestEnv.RequireDumps();
        new MaterialsIntegration{DumpsDir=TestEnv.DumpsDir}.Register(null);
        var samples=new[]{
            ("prop_am_construction_chute_01b",0x1056490010L,new[]{
                ("ttdb_props_0_3",0x6E181D81D907C4C4UL),("ttdb_maps_3_7",0x528C40CA9226D2BBUL),
                ("ttdb_props_2_3",0x872F9E656E0DADC6UL),("ttdb_props_0_3",0xF7ACED72F82AD618UL)}),
            ("prop_am_gate_res_02a_frame",0x1061a69010L,new[]{
                ("ttdb_props_0_3",0xBF4399816A1FAF88UL),("ttdb_maps_3_7",0x528C40CA9226D2BBUL),
                ("ttdb_props_0_3",0x6126C5485E22F110UL),("ttdb_props_0_3",0x1080AF53B199B62CUL)})
        };
        foreach(var (name,offset,resources) in samples){
            var (s,g)=TestEnv.OpenArchive("levels.rpf").LoadResourceSegments(offset);
            var d=Gta6DrawableDecoder.DecodeDrawable(s,g,name);
            var index=new Dictionary<ulong,Rpf9FileEntry>();
            var textures=new Dictionary<ulong,Texture>();
            foreach(var (store,hash) in resources){
                var arc=TestEnv.OpenArchive(TestEnv.FindTtpf(store));
                var e=Assert.Single(arc.AllEntries.OfType<Rpf9FileEntry>(),x=>x.TextureInfo?.Hash64==hash);
                index[hash]=e;textures[hash]=DDSIO.GetTexture(arc.ExtractEtpfTextureWithMips(e));
            }
            foreach(var (slot,rec) in d.ShaderRecords.Where(k=>k.Value.EffectHash==0xFB0D7769)){
                Assert.True(d.StandardDirtConstants.TryGetValue(slot,out var constants));
                Assert.NotNull(constants.Bumpiness);
                System.Console.WriteLine($"BATCH_AUTHORED {name} slot={slot} {constants}");
            }
            Piece Build(bool batch,bool dirt=true,bool palette=false)=>Gta6DrawableDecoder.BuildPiece(d,h=>textures.GetValueOrDefault(h),index,
                previewStandardDirt:dirt,previewBatchDirt:batch,previewPropTint:palette,previewDirtRgNormals:true,previewDirtProperties:true,previewAuthoredBump:true);
            bool IsDirt(Mesh m)=>m.ShaderInputs?.GetUInt32(JenkHash.GenHash("MeshPadding1"))==VantaStandardDirtShader.Marker;
            var before=Build(false).AllModels.SelectMany(m=>m.Meshes).ToArray();
            var after=Build(true).AllModels.SelectMany(m=>m.Meshes).Where(IsDirt).ToArray();
            Assert.DoesNotContain(before,IsDirt);
            Assert.DoesNotContain(Build(true,false).AllModels.SelectMany(m=>m.Meshes),IsDirt);
            bool hasPalette=name=="prop_am_construction_chute_01b";
            if(hasPalette){
                Assert.Empty(after);
                after=Build(true,palette:true).AllModels.SelectMany(m=>m.Meshes).Where(IsDirt).ToArray();
                Assert.NotEmpty(after);
                var palette=d.EmbeddedTextures[0x59AB5DF391A270FCUL];
                System.Console.WriteLine($"BATCH_PALETTE {name} width={palette.Width} height={palette.Height}");
                foreach(var m in after){
                    Assert.NotNull(m.Textures[4]);Assert.Equal(256,m.Textures[4].Width);
                    Assert.Equal(1,m.Textures[4].Height);
                    Assert.Equal(1u,m.ShaderInputs.GetUInt32(JenkHash.GenHash("ColourTintMode")));
                    var geom=d.Geometries.First(x=>x.Name==m.Name);
                    for(int v=0;v<m.VertexCount;v++){
                        Assert.Equal((geom.Colors0[v]>>16)&255u,(BitConverter.ToUInt32(m.VertexData,v*80+28)>>16)&255u);
                        Assert.Equal(geom.Colors0[v],BitConverter.ToUInt32(m.VertexData,v*80+36));
                    }
                }
                d.EmbeddedTextures.Remove(palette.Hash);
                Assert.DoesNotContain(Build(true,palette:true).AllModels.SelectMany(m=>m.Meshes),IsDirt);
                d.EmbeddedTextures[palette.Hash]=palette;
                var originals=d.Geometries.Select(x=>(Geometry:x,Colors:(uint[])x.Colors0?.Clone())).ToArray();
                foreach(var x in originals)if(x.Colors!=null)
                    for(int v=0;v<x.Colors.Length;v++)x.Geometry.Colors0[v]=(x.Colors[v]&0xFF00FFFFu)|0x00FF0000u;
                if(palette.Width<256)Assert.DoesNotContain(Build(true,palette:true).AllModels.SelectMany(m=>m.Meshes),IsDirt);
                foreach(var x in originals)if(x.Colors!=null)x.Colors.CopyTo(x.Geometry.Colors0,0);
            }
            Assert.NotEmpty(after);
            // Production resolver decodes new instances, unlike a dictionary fixture.
            var calls=new Dictionary<ulong,int>();
            Texture Fresh(ulong hash){
                calls[hash]=calls.GetValueOrDefault(hash)+1;
                if(!index.TryGetValue(hash,out var e))return null;
                return DDSIO.GetTexture(((Rpf9File)e.Archive).ExtractEtpfTextureWithMips(e));
            }
            var fresh=Gta6DrawableDecoder.BuildPiece(d,Fresh,index,previewStandardDirt:true,
                previewBatchDirt:true,previewPropTint:hasPalette,previewDirtRgNormals:true,
                previewDirtProperties:true,previewAuthoredBump:true).AllModels.SelectMany(m=>m.Meshes).Where(IsDirt).ToArray();
            Assert.Equal(after.Select(m=>m.Name),fresh.Select(m=>m.Name));
            Assert.All(calls.Values,c=>Assert.Equal(1,c));
            System.Console.WriteLine($"BATCH_FRESH_RESOLVER {name} meshes={fresh.Length} uniqueLookups={calls.Count}");
            foreach(var m in after){
                var old=Assert.Single(before,x=>x.Name==m.Name);
                Assert.Same(old.Textures[0],m.Textures[0]);
                Assert.Same(textures[resources[1].Item2],m.Textures[5]);
                Assert.Null(m.Textures[2]);Assert.Null(m.Textures[7]);
                Assert.Equal(old.Indices,m.Indices);Assert.Equal(old.VertexCount,m.VertexCount);
                Assert.Equal(80,m.VertexStride);
            }
            Assert.Equal(d.Geometries.Select(x=>x.LodIndex).Distinct().OrderBy(x=>x),
                after.Select(m=>d.Geometries.First(x=>x.Name==m.Name).LodIndex).Distinct().OrderBy(x=>x));
            textures.Remove(resources[1].Item2);
            Assert.DoesNotContain(Build(true,palette:hasPalette).AllModels.SelectMany(m=>m.Meshes),IsDirt);
            System.Console.WriteLine($"BATCH_PREVIEW {name} meshes={after.Length}");
        }
    }

    [SkippableFact]
    public void BatchDirt_RealDrawablesSeparatePrimaryAndSecondary()
    {
        TestEnv.RequireGame();
        TestEnv.RequireDumps();
        new MaterialsIntegration{DumpsDir=TestEnv.DumpsDir}.Register(null);
        foreach(var (name,offset) in new[]{("prop_am_aircon_cage_01a",0xfbcd81010L),("prop_am_construction_chute_01b",0x1056490010L),("prop_am_gate_res_02a_frame",0x1061a69010L)}){
            var (s,g)=TestEnv.OpenArchive("levels.rpf").LoadResourceSegments(offset);
            var d=Gta6DrawableDecoder.DecodeDrawable(s,g,name);
            var rows=DrawableMaterialInspection.Describe(d,new Dictionary<ulong,Rpf9FileEntry>());
            var secondary=rows.Where(r=>r.Effect=="prop_batch_dirt"&&r.Parameter=="diffusetex2").ToArray();
            Assert.NotEmpty(secondary);
            Assert.All(secondary,r=>Assert.Equal("SecondaryAlbedo",r.Role));
            int materials=0;
            foreach(var (slot,rec) in d.ShaderRecords.Where(k=>k.Value.EffectHash==0xFB0D7769)){
                var samplers=d.ShaderSamplers[slot];
                var bindings=StandardDirtBindings.Resolve(rec,samplers).Value;
                Assert.NotEqual(0UL,bindings.Primary);Assert.NotEqual(0UL,bindings.Secondary);
                Assert.NotEqual(bindings.Primary,bindings.Secondary);
                Assert.Equal(new Gta6PbrHashes(bindings.Primary,bindings.Normal,bindings.Specular),Gta6ShaderResolver.ClassifyByEffect(rec,samplers).Value);
                materials++;
            }
            Assert.True(materials>0);
            System.Console.WriteLine($"BATCH_BINDINGS {name} materials={materials} lods={string.Join(",",d.Geometries.Select(g=>g.LodIndex).Distinct())}");
        }
    }
}
