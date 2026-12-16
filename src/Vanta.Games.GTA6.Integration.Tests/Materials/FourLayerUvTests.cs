using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Materials;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class FourLayerUvTests
{
    [Fact]
    public void Transform_UsesScaleOffsetAndSelectedStream_WithoutMutatingInputs()
    {
        var uv0=new[]{new Vector2(.25f,.5f)};
        var uv1=new[]{new Vector2(2,3)};
        var p=new FourLayerUvParameters(new(128,128,4,8),new(2,3,1,-1),Vector4.One,false);
        Assert.Equal(new Vector2(36,72),p.TryLayerZero(uv0,uv1,1)[0]);
        Assert.Equal(new Vector2(.25f,.5f),uv0[0]);
        p=p with { Selectors=new Vector4(2,1,1,1) };
        Assert.Equal(new Vector2(5,8),p.TryLayerZero(uv0,uv1,1)[0]);
        Assert.Null(p.TryLayerZero(uv0,null,1));
        Assert.Null((p with { FixedUv1=true }).TryLayerZero(uv0,uv1,1));
        Assert.Null((p with { Second=Vector4.Zero }).TryLayerZero(uv0,uv1,1));
    }

    [SkippableTheory]
    [InlineData("s11_w05_012_hd",0xf01484010L)]
    [InlineData("s11_w05_013_hd",0xf0157d010L)]
    [InlineData("s02_w01_016_hd",0xd37492010L)]
    public void RealTile_PreviewWritesVerifiedLayerZeroUv_AndBaselineUnchanged(string name,long offset)
    {
        TestEnv.RequireGame();
        TestEnv.RequireDumps();
        Skip.IfNot(File.Exists(Path.Combine(TestEnv.DumpsDir,"shader_effects.json")), "Bindings missing.");
        new MaterialsIntegration { DumpsDir=TestEnv.DumpsDir }.Register(null);
        var arc=TestEnv.OpenArchive("levels.rpf");
        var (v,p)=arc.LoadResourceSegments(offset);
        var d=Gta6DrawableDecoder.DecodeDrawable(v,p,name);
        Assert.NotNull(d);
        Assert.NotEmpty(d.FourLayerUv);
        var tex=new Texture {Width=1024,Height=1024,Format=TextureFormat.BC1};
        var a=Gta6DrawableDecoder.BuildPiece(d,_=>tex,previewGroundUv:false);
        var b=Gta6DrawableDecoder.BuildPiece(d,_=>tex,previewGroundUv:true);
        var meshesA=a.AllModels.SelectMany(m=>m.Meshes).ToArray();
        var meshesB=b.AllModels.SelectMany(m=>m.Meshes).ToArray();
        Assert.Equal(meshesA.Length,meshesB.Length);
        int changes=0;
        foreach(var g in d.Geometries.Where(g=>g.LodIndex==0 && d.FourLayerUv.ContainsKey(g.ShaderIndex)))
        {
            var ma=meshesA.FirstOrDefault(m=>m.Name==g.Name);
            var mb=meshesB.FirstOrDefault(m=>m.Name==g.Name);
            if(ma==null || mb==null || ma.VertexData.SequenceEqual(mb.VertexData)) continue;
            var uv=d.FourLayerUv[g.ShaderIndex].TryLayerZero(g.Uv0,g.Uv1,g.Positions.Length);
            Assert.NotNull(uv);
            Assert.Equal(56,mb.VertexStride);
            Assert.Equal(g.Uv0[0].X,BitConverter.ToSingle(ma.VertexData,32));
            Assert.Equal(g.Uv0[0].Y,BitConverter.ToSingle(ma.VertexData,36));
            Assert.Equal(uv[0].X,BitConverter.ToSingle(mb.VertexData,32));
            Assert.Equal(uv[0].Y,BitConverter.ToSingle(mb.VertexData,36));
            changes++;
        }
        Assert.True(changes>0);
    }
}
