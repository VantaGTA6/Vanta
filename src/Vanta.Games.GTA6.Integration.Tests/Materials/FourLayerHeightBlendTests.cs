using System;
using System.Linq;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Shaders;
using Vanta.Games.GTA6.Integration.Materials;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class FourLayerHeightBlendTests
{
    [Fact]
    public void DisabledLeavesWeightsUnchanged()
    {
        var b=new FourLayerHeightBlend(Vector4.Zero,Vector4.One,new(.4f),Vector4.Zero);
        var w=new Vector4(.1f,.2f,.3f,.4f);
        Assert.Equal(w,b.ApplyNear(w,Vector4.One));
    }

    [Fact]
    public void HigherSurfaceWinsNearCamera()
    {
        var b=new FourLayerHeightBlend(Vector4.Zero,Vector4.One,new(.2f),Vector4.One);
        var w=b.ApplyNear(new(.5f,.5f,0,0),new(.9f,.1f,0,0));
        Assert.InRange(w.X,.99f,1f);
        Assert.InRange(w.Y,0,.01f);
        Assert.Equal(0,w.Z);
        Assert.Equal(0,w.W);
    }

    [Fact]
    public void ResourceSetIsAtomic_AndPreservesFloatConstants()
    {
        var b=new FourLayerHeightBlend(new(.1f,.2f,.3f,.4f),new(1,2,3,4),new(.4f),new(1,0,1,0));
        var bindings=new LayeredMaterialBindings.Inputs(Enumerable.Range(1,4)
            .Select(k=>new LayeredMaterialBindings.Layer(0,0,(ulong)k,0)).ToArray(),0,0,0);
        var maps=Enumerable.Range(1,4).Select(k=>new Texture {Width=64,Height=64,Format=TextureFormat.BC7}).ToArray();
        Texture Resolve(ulong h)=>maps[(int)h-1];
        var res=b.TryCreateGpuResources(bindings,Resolve,"test");
        Assert.NotNull(res);
        Assert.Equal(5,res.Length);
        for(int k=0;k<4;k++) Assert.Same(maps[k],res[k]);
        Assert.Equal(TextureFormat.R32G32B32A32F,res[4].Format);
        Assert.Equal(4,res[4].Width);
        Assert.Equal(64,res[4].Data.Length);
        var expected=new[]{b.Offset,b.Scale,b.Softness,b.Enabled};
        for(int j=0;j<4;j++) for(int k=0;k<4;k++) Assert.Equal(expected[j][k],BitConverter.ToSingle(res[4].Data,j*16+k*4));
        Assert.Null(b.TryCreateGpuResources(bindings,h=>h==2?null:Resolve(h),"test"));
        Assert.Null((b with {Enabled=Vector4.Zero}).TryCreateGpuResources(bindings,_=>throw new Exception("disabled must not resolve"),"test"));
        maps[1].Format=TextureFormat.BC7SRGB;
        Assert.Null(b.TryCreateGpuResources(bindings,Resolve,"test"));
    }

    [Fact]
    public void HeightShaderCompilesAndUsesOnlyLegalResourceSlots()
    {
        Assert.NotNull(VantaFourLayerShader.Bytecode);
        var s=new DefaultShader();
        Assert.NotNull(s.VantaFourLayerDeferred);
        // All extra resources are in unused slots of the custom PS; no sampler >=16.
        Assert.Contains("HeightConstants : register(t13)",VantaFourLayerShader.Source);
        Assert.Contains("0x1F000u",VantaFourLayerShader.Source);
    }

    [Fact]
    public void ZeroWeightsStayFinite()
    {
        var b=new FourLayerHeightBlend(Vector4.Zero,Vector4.One,new(.2f),Vector4.One);
        Assert.Equal(Vector4.Zero,b.ApplyNear(Vector4.Zero,Vector4.Zero));
    }
}
