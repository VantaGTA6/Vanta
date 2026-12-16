using System;
using System.Collections.Generic;
using System.Linq;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.Integration.Materials;
using Vanta.Games.GTA6.RPF9;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class StandardPrimaryPbrPreviewTests
{
    [SkippableTheory]
    [InlineData("prop_am_camera_action_01a",0x1008580010L,"ttdb_props_1_3",0xE4311782DAE8CAB1UL,"ttdb_props_1_3",0x4F0E7BD68C5AD561UL,"ttdb_props_2_3",0xFB9893DAE764618EUL)]
    [InlineData("prop_am_shelf_plastic_02b",0x107b105010L,"ttdb_props_3_3",0xC3CFF4B42708454BUL,"ttdb_props_1_3",0xC5C2D5DC8C5CF81DUL,"ttdb_props_1_3",0x85545ECF10B028B5UL)]
    public void RealControl_AllLodsAndMissingSource(string name,long offset,string albStore,ulong alb,string normStore,ulong norm,string propStore,ulong prop)
    {
        TestEnv.RequireGame();TestEnv.RequireDumps();
        new MaterialsIntegration{DumpsDir=TestEnv.DumpsDir}.Register(null);
        var(s,g)=TestEnv.OpenArchive("levels.rpf").LoadResourceSegments(offset);
        var d=Gta6DrawableDecoder.DecodeDrawable(s,g,name);
        Assert.NotEmpty(d.StandardPrimaryPbrControls);
        var index=new Dictionary<ulong,Rpf9FileEntry>();var textures=new Dictionary<ulong,Texture>();
        foreach(var(store,h) in new[]{(albStore,alb),(normStore,norm),(propStore,prop),("ttdb_weapons",StandardPrimaryPbrPreview.FlatSecondary)}){
            var archive=TestEnv.OpenArchive(TestEnv.FindTtpf(store));
            var e=Assert.Single(archive.AllEntries.OfType<Rpf9FileEntry>(),x=>x.TextureInfo?.Hash64==h);
            index[h]=e;textures[h]=DDSIO.GetTexture(archive.ExtractEtpfTextureWithMips(e));
        }
        Mesh[] Build(bool on)=>Gta6DrawableDecoder.BuildPiece(d,h=>textures.GetValueOrDefault(h),index,
            previewAlbedoSrgb:true,previewStandardPrimaryPbr:on).AllModels.SelectMany(m=>m.Meshes).ToArray();
        var b=Build(false);var a=Build(true);int count=0;
        foreach(var m in a){
            var old=Assert.Single(b,x=>x.Name==m.Name);
            Assert.Equal(old.VertexData,m.VertexData);Assert.Equal(old.Indices,m.Indices);
            Assert.Null(old.Textures[2]);
            if(m.Textures[2]==null)continue;
            Assert.Same(textures[prop],m.Textures[2]);
            Assert.Equal(10u,m.ShaderInputs.GetUInt32(JenkHash.GenHash("ParamsMapConfig")));
            Assert.Equal(old.Textures[0].Data,m.Textures[0].Data);
            Assert.Same(old.Textures[1],m.Textures[1]);
            count++;
        }
        Assert.True(count>=4,$"{name} bound {count}");
        foreach(var h in new[]{prop,StandardPrimaryPbrPreview.FlatSecondary,norm,alb}){
            var t=textures[h];textures.Remove(h);
            Assert.All(Build(true),m=>Assert.True(m.Textures?.Length<=2||m.Textures?[2]==null));
            textures[h]=t;
        }
        var other=Gta6DrawableDecoder.DecodeDrawable(s,g,"prop_am_unverified");
        Assert.Empty(other.StandardPrimaryPbrControls);
        System.Console.WriteLine($"STANDARD_PRIMARY_CONTROL {name} bound={count} missing negatives=4");
    }
}
