using System;
using System.Collections.Generic;
using System.Linq;
using Vanta.Core.Engine;
using Vanta.Core.Rendering;
using Vanta.Core.Shaders;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.Integration.Materials;
using Vanta.Games.GTA6.RPF9;
using SharpDX.Direct3D;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class StandardDirtPreviewTests
{
    [Fact]
    public void Bindings_UseParameterHashesNotSlotNumbers()
    {
        var record=new ShaderRecord(0,0x512937B5,new uint[]{0x739E3D0D,0x0DF47048,0x1E77BF4C,0xC8E8C282,0xC6F46E79,0x2C8D7182});
        var map=new Dictionary<int,ulong>{{0,21},{1,22},{2,23},{3,24},{4,25},{5,26}};
        Assert.Equal(new StandardDirtBindings(24,22,26,23,25,21),StandardDirtBindings.Resolve(record,map).Value);
        Assert.Null(StandardDirtBindings.Resolve(record with {EffectHash=0},map));
        map.Remove(1);
        Assert.Equal(0UL,StandardDirtBindings.Resolve(record,map).Value.Secondary);
    }

    [Fact]
    public void DeferredShader_CompilesAndRegisters()
    {
        Assert.NotNull(VantaStandardDirtShader.Bytecode);
        Assert.Equal("DXBC",System.Text.Encoding.ASCII.GetString(VantaStandardDirtShader.Bytecode,0,4));
        Assert.NotNull(new DefaultShader().VantaStandardDirtDeferred);
        using var d=new SharpDX.Direct3D11.Device(DriverType.Warp);
        using var ps=new SharpDX.Direct3D11.PixelShader(d,VantaStandardDirtShader.Bytecode);
    }

    [SkippableFact]
    public void RealMaterials_IndependentUvAndPreservedPrimary()
    {
        TestEnv.RequireGame();
        TestEnv.RequireDumps();
        new MaterialsIntegration { DumpsDir=TestEnv.DumpsDir }.Register(null);
        using var probe=new TextureUploadInspection(DriverType.Warp);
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
            Assert.NotNull(secondary);
            Texture Resolve(ulong h)=>h==sample.Primary?primary:h==sample.Secondary?secondary:null;
            var baseline=Gta6DrawableDecoder.BuildPiece(d,Resolve,index,previewBowlingWear:false,previewStandardDirt:false);
            var experiment=Gta6DrawableDecoder.BuildPiece(d,Resolve,index,previewBowlingWear:false,previewStandardDirt:true);
            var before=baseline.AllModels.SelectMany(m=>m.Meshes).ToArray();
            var after=experiment.AllModels.SelectMany(m=>m.Meshes).Where(m=>m.ShaderInputs?.GetUInt32(JenkHash.GenHash("MeshPadding1"))==VantaStandardDirtShader.Marker).ToArray();
            Assert.NotEmpty(after);
            foreach(var mesh in after)
            {
                var old=Assert.Single(before,m=>m.Name==mesh.Name);
                var geom=Assert.Single(d.Geometries,m=>m.Name==mesh.Name);
                Assert.Equal(80,mesh.VertexStride);
                Assert.Same(old.Textures[0],mesh.Textures[0]);
                Assert.Same(secondary,mesh.Textures[5]);
                Assert.Null(mesh.Textures[2]);
                Assert.Null(mesh.Textures[7]);
                Assert.Equal(old.Indices,mesh.Indices);
                for(int v=0;v<mesh.VertexCount;v++)
                {
                    int o=v*mesh.VertexStride;
                    Assert.Equal(geom.Uv0[v].X,BitConverter.ToSingle(mesh.VertexData,o+40));
                    Assert.Equal(geom.Uv0[v].Y,BitConverter.ToSingle(mesh.VertexData,o+44));
                    Assert.Equal(geom.Uv1[v].X,BitConverter.ToSingle(mesh.VertexData,o+48));
                    Assert.Equal(geom.Uv1[v].Y,BitConverter.ToSingle(mesh.VertexData,o+52));
                }
            }
            var row=new MaterialInspectionRow(0,"standard_dirt","secondary","SecondaryAlbedo","","","","","Prepared",()=>secondary);
            var upload=probe.Check(row);
            Assert.True(upload.State=="D3D11 upload OK",upload.Detail);
            var missing=Gta6DrawableDecoder.BuildPiece(d,h=>h==sample.Primary?primary:null,index,previewBowlingWear:false,previewStandardDirt:true);
            Assert.DoesNotContain(missing.AllModels.SelectMany(m=>m.Meshes),m=>m.ShaderInputs?.GetUInt32(JenkHash.GenHash("MeshPadding1"))==VantaStandardDirtShader.Marker);
            System.Console.WriteLine($"{sample.Name}: {after.Length} dual-UV meshes, {upload.Detail}");
        }
    }
}
