using System;
using System.IO;
using System.Linq;
using Vanta.Core.Engine;
using Vanta.Core.Shaders;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.Integration.Materials;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class FourLayerRendererTests
{
    [Fact]
    public void ShaderCompiles()
    {
        Assert.NotNull(VantaFourLayerShader.Bytecode);
        Assert.Equal("DXBC",System.Text.Encoding.ASCII.GetString(VantaFourLayerShader.Bytecode,0,4));
    }

    [SkippableTheory]
    [InlineData("s11_w05_012_hd",0xf01484010L)]
    [InlineData("s11_w05_013_hd",0xf0157d010L)]
    [InlineData("s02_w01_016_hd",0xd37492010L)]
    public void Tile_PreservesRawStreamsAndBindsAllLayers_OrFallsBack(string name,long offset)
    {
        TestEnv.RequireGame();
        TestEnv.RequireDumps();
        Skip.IfNot(File.Exists(Path.Combine(TestEnv.DumpsDir,"shader_effects.json")), "Bindings missing.");
        new MaterialsIntegration { DumpsDir=TestEnv.DumpsDir }.Register(null);
        var arc=TestEnv.OpenArchive("levels.rpf");
        var (v,p)=arc.LoadResourceSegments(offset);
        var d=Gta6DrawableDecoder.DecodeDrawable(v,p,name);
        Assert.NotNull(d);
        var cache=new System.Collections.Generic.Dictionary<ulong,Texture>();
        Texture Tex(ulong h)
        {
            if(!cache.TryGetValue(h,out var t)) cache[h]=t=new Texture {Width=1024,Height=1024,Format=(h&1)==0?TextureFormat.BC1:TextureFormat.BC7};
            return t;
        }
        var a=Gta6DrawableDecoder.BuildPiece(d,Tex,previewGroundUv:false,previewFourLayer:false);
        var b=Gta6DrawableDecoder.BuildPiece(d,Tex,previewGroundUv:false,previewFourLayer:true,previewGroundNormals:false);
        var withNormals=Gta6DrawableDecoder.BuildPiece(d,Tex,previewGroundUv:false,previewFourLayer:true,previewGroundNormals:true);
        var normalMeshes=withNormals.AllModels.SelectMany(m=>m.Meshes).ToArray();
        int normalCount=0;
        var ma=a.AllModels.SelectMany(m=>m.Meshes).ToArray();
        var mb=b.AllModels.SelectMany(m=>m.Meshes).ToArray();
        Assert.Equal(ma.Length,mb.Length);
        int count=0;
        ulong missing=0;
        foreach(var m in mb.Where(m=>m.ShaderInputs?.GetUInt32(JenkHash.GenHash("MeshPadding1"))==VantaFourLayerShader.Marker))
        {
            var g=d.Geometries.Single(x=>x.Name==m.Name);
            var rec=d.ShaderRecords[g.ShaderIndex];
            var fx=MaterialsIntegration.Db.Find(rec.EffectHash);
            var bindings=LayeredMaterialBindings.Resolve(fx,rec.ParamHashes,d.ShaderSamplers[g.ShaderIndex]);
            Assert.Equal(80,m.VertexStride);
            Assert.Equal(g.Colors1[0],BitConverter.ToUInt32(m.VertexData,32));
            Assert.Equal(g.Uv0[0].X,BitConverter.ToSingle(m.VertexData,40));
            Assert.Equal(g.Uv1[0].X,BitConverter.ToSingle(m.VertexData,48));
            Assert.Same(Tex(bindings.Lookup),m.Textures[3]);
            Assert.Same(Tex(bindings.Layers[0].Albedo),m.Textures[0]);
            for(int i=1;i<4;i++) Assert.Same(Tex(bindings.Layers[i].Albedo),m.Textures[4+i]);
            Assert.Equal(56,ma.Single(x=>x.Name==m.Name).VertexStride);
            var nm=normalMeshes.Single(x=>x.Name==m.Name);
            var uv=d.FourLayerUv[g.ShaderIndex];
            Assert.Equal(8,m.Textures.Length);
            if (uv.First.X>0 && uv.First.Y>0)
            {
                Assert.Equal(12,nm.Textures.Length);
                for(int k=0;k<4;k++)
                {
                    if(uv.UsesFirst(k) && bindings.Layers[k].Normal!=0)
                    {
                        Assert.Same(Tex(bindings.Layers[k].Normal),nm.Textures[8+k]);
                        normalCount++;
                    }
                    else Assert.Null(nm.Textures[8+k]);
                }
            }
            count++;
            missing=bindings.Lookup;
        }
        Assert.True(count>0);
        Assert.True(normalCount>0);
        var f=Gta6DrawableDecoder.BuildPiece(d,h=>h==missing?null:Tex(h),previewGroundUv:false,previewFourLayer:true);
        foreach(var m in f.AllModels.SelectMany(m=>m.Meshes).Where(m=>m.ShaderInputs?.GetUInt32(JenkHash.GenHash("MeshPadding1"))==VantaFourLayerShader.Marker))
            Assert.NotSame(Tex(missing),m.Textures[3]);
    }
}
