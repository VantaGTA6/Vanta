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

public class StandardDirtPropertyPreviewTests
{
    [Fact]
    public void RejectsSrgbOrMismatchedFormats()
    {
        var t=Texture.Create("rg",1,1,TextureFormat.R8G8U,new byte[]{64,192},false,TextureSamplerPreset.PointClamp);
        Assert.True(StandardDirtPropertyPreview.IsCandidate(t,49));
        Assert.False(StandardDirtPropertyPreview.IsCandidate(t,71));
        Assert.False(StandardDirtPropertyPreview.IsCandidate(t,72));
        Assert.False(StandardDirtPropertyPreview.IsCandidate(null,49));
    }

    [SkippableFact]
    public void RealPrimarySpecular_OnlyBoundToOptInSecondaryParamsSlot()
    {
        TestEnv.RequireGame();
        TestEnv.RequireDumps();
        new MaterialsIntegration { DumpsDir=TestEnv.DumpsDir }.Register(null);
        using var probe=new TextureUploadInspection(DriverType.Warp);
        var (s,g)=TestEnv.OpenArchive("levels.rpf").LoadResourceSegments(0x105acc2010L);
        var d=Gta6DrawableDecoder.DecodeDrawable(s,g,"prop_am_electricbox_18a");
        var index=new Dictionary<ulong,Rpf9FileEntry>();
        var textures=new Dictionary<ulong,Texture>();
        void Load(string store,ulong hash)
        {
            var arc=TestEnv.OpenArchive(TestEnv.FindTtpf(store));
            var e=Assert.Single(arc.AllEntries.OfType<Rpf9FileEntry>(),x=>x.TextureInfo?.Hash64==hash);
            index[hash]=e; textures[hash]=DDSIO.GetTexture(arc.ExtractEtpfTextureWithMips(e));
        }
        Load("ttdb_maps_1_7",0xC33F5CA647462889UL);
        Load("ttdb_maps_7_7",0xDB2635325AEB9947UL);
        Load("ttdb_maps_5_7",0xA34202D6E7F3309DUL);
        Load("ttdb_weapons",0x59932052CC65CBEEUL);
        Texture Resolve(ulong h)=>textures.GetValueOrDefault(h);
        Piece Build(bool on,bool dirt=true)=>Gta6DrawableDecoder.BuildPiece(d,Resolve,index,
            previewStandardDirt:dirt,previewBowlingWear:false,previewDirtProperties:on);
        var baseline=Build(false).AllModels.SelectMany(m=>m.Meshes).ToArray();
        var after=Build(true).AllModels.SelectMany(m=>m.Meshes).Where(m=>m.ShaderInputs?.GetUInt32(JenkHash.GenHash("MeshPadding1"))==VantaStandardDirtShader.Marker).ToArray();
        Assert.NotEmpty(after);
        foreach(var mesh in after)
        {
            var old=Assert.Single(baseline,m=>m.Name==mesh.Name);
            Assert.Null(old.Textures[7]); Assert.Null(mesh.Textures[2]);
            Assert.Same(textures[0xA34202D6E7F3309DUL],mesh.Textures[7]);
            Assert.Equal(old.VertexData,mesh.VertexData);
            Assert.Equal(old.Indices,mesh.Indices);
            Assert.Same(old.Textures[0],mesh.Textures[0]);
            Assert.Same(old.Textures[5],mesh.Textures[5]);
            var upload=probe.Check(new MaterialInspectionRow(0,"standard_dirt","properties","Specular","","","","","Prepared",()=>mesh.Textures[7]));
            Assert.Equal("D3D11 upload OK",upload.State);
        }
        var stable=Build(true,false).AllModels.SelectMany(m=>m.Meshes);
        Assert.All(stable,m=>Assert.True(m.Textures==null || m.Textures.Length<8 || m.Textures[7]==null));
        textures.Remove(0xA34202D6E7F3309DUL);
        var missing=Build(true).AllModels.SelectMany(m=>m.Meshes);
        Assert.All(missing,m=>Assert.True(m.Textures==null || m.Textures.Length<8 || m.Textures[7]==null));
        System.Console.WriteLine($"PRIMARY PROPERTIES: {after.Length} real meshes; secondary specular never used");
    }
}
