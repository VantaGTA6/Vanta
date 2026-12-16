using System;
using System.Runtime.InteropServices;
using Vanta.Core.Engine;
using Vanta.Core.Rendering;
using Vanta.Core.Rendering.DirectX;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;
using SharpDX.DXGI;
using SharpDX.Mathematics.Interop;
using Xunit;
using Device=SharpDX.Direct3D11.Device;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class CubeMapCaptureLifecycleTests
{
    [Fact]
    public void MissingFaceDoesNotWriteOrCompleteCapture()
    {
        using var device=new Device(DriverType.Warp);
        var ctx=device.ImmediateContext;
        var renderer=CreateRenderer(device);
        var cube=new CubeMap(device,4,Format.R32G32B32A32_Float);
        var source=new DeferredScene(device,4,4,1,1);
        try
        {
            cube.Clear(ctx);
            var authored=new RawColor4(.2f,.4f,.6f,1);
            ctx.ClearRenderTargetView(source.SceneColour.RTV,authored);
            for(int i=0;i<5;i++)
                cube.CubeMapFaceCompleted(renderer,ctx,Face(i,source));
            // The last face carries the previous frame's valid color.
            ctx.ClearRenderTargetView(cube.PrimaryCube.RTVs[5],new RawColor4(.7f,.3f,.1f,1));
            cube.CubeMapFaceCompleted(renderer,ctx,Face(5,null));
            // Record both previously lost face and premature completion before asserting.
            var received=ReadFace(device,ctx,cube.PrimaryCube,5);
            System.Console.WriteLine($"INCOMPLETE_CUBEMAP flags={cube.CubeFaceFlags} rgba={string.Join("/",received)}");
            Assert.Equal(31u,cube.CubeFaceFlags);
            Assert.False(cube.AllFacesCompleted);
            Assert.Equal(new[]{.7f,.3f,.1f,1f},received);
            cube.CubeMapFaceCompleted(renderer,ctx,Face(5,source));
            Assert.True(cube.AllFacesCompleted);
            for(int i=0;i<6;i++)
                Assert.Equal(new[]{.2f,.4f,.6f,1f},ReadFace(device,ctx,cube.PrimaryCube,i));
        }
        finally {ctx.ClearState();source.Dispose();cube.Dispose();DestroyRenderer(renderer);}
    }

    [Fact]
    public void ClearAndRecreateInvalidateCaptureCompletion()
    {
        using var device=new Device(DriverType.Warp);
        var ctx=device.ImmediateContext;
        var renderer=CreateRenderer(device);
        var cube=new CubeMap(device,4,Format.R32G32B32A32_Float);
        var source=new DeferredScene(device,4,4,1,1);
        try
        {
            ctx.ClearRenderTargetView(source.SceneColour.RTV,new RawColor4(.1f,.2f,.3f,1));
            for(int i=0;i<6;i++)cube.CubeMapFaceCompleted(renderer,ctx,Face(i,source));
            Assert.True(cube.AllFacesCompleted);
            cube.Clear(ctx);
            Assert.False(cube.AllFacesCompleted);
            Assert.Equal(0u,cube.CubeFaceFlags);
            Assert.Equal(new float[4],ReadFace(device,ctx,cube.PrimaryCube,0));
            for(int i=0;i<6;i++)cube.CubeMapFaceCompleted(renderer,ctx,Face(i,source));
            Assert.True(cube.AllFacesCompleted);
            cube.CreateBuffers();
            Assert.False(cube.AllFacesCompleted);
            Assert.Equal(0u,cube.CubeFaceFlags);
        }
        finally {ctx.ClearState();source.Dispose();cube.Dispose();DestroyRenderer(renderer);}
    }

    [Fact]
    public void IncompleteEnvironmentMapPreservesPriorIrradianceAndRoughReflection()
    {
        using var device=new Device(DriverType.Warp);
        var ctx=device.ImmediateContext;
        var renderer=CreateRenderer(device);
        var env=new EnvironmentMap(device);
        try
        {
            // Seed previously computed environment resources with an independent color;
            // a missing final face must not trigger convolution of an invalid cube.
            ctx.ClearRenderTargetView(env.IrradianceCube.RTVs[0],new RawColor4(.2f,.3f,.4f,1));
            ctx.ClearRenderTargetView(env.SplitSumCube.MipRTVs[2][0],new RawColor4(.6f,.7f,.8f,1));
            // Completion of first five faces is covered by the plain cubemap test.
            env.CubeFaceFlags=31;
            env.CubeMapFaceCompleted(renderer,ctx,Face(5,null));
            Assert.Equal(31u,env.CubeFaceFlags);
            Assert.False(env.AllFacesCompleted);
            Assert.False(env.BRDFInitialised);
            Assert.Equal(new[]{.2f,.3f,.4f,1f},ReadFace(device,ctx,env.IrradianceCube,0));
            Assert.Equal(new[]{.6f,.7f,.8f,1f},ReadFace(device,ctx,env.SplitSumCube,0,2));
        }
        finally {ctx.ClearState();env.Dispose();DestroyRenderer(renderer);}
    }

    private static Renderer CreateRenderer(Device device)
    {
        var renderer=new Renderer{Device=device,RenderStates=new RenderStates(device),RenderShapes=new RenderShapes(device)};
        renderer.RenderableCache.Shaders.Device=device;
        renderer.CommonShaders.Load(device);
        return renderer;
    }

    private static void DestroyRenderer(Renderer r)
    {
        r.RenderableCache.Shaders.RenderThreadSync(0);r.RenderableCache.OnDeviceDestroyed();
        r.CommonShaders.Unload();r.RenderShapes.Dispose();r.RenderStates.Dispose();
    }

    private static RenderableSceneView Face(int i,DeferredScene scene)=>new()
    {
        Params=new SceneViewParams{Type=SceneViewType.CubeMap,Cascade=i,Width=4,Height=4},
        DeferredScene=scene
    };

    private static float[] ReadFace(Device device,DeviceContext ctx,GpuCubeTexture texture,int face,int mip=0)
    {
        var d=texture.Texture.Description;d.BindFlags=BindFlags.None;d.OptionFlags=ResourceOptionFlags.None;d.Usage=ResourceUsage.Staging;d.CpuAccessFlags=CpuAccessFlags.Read;
        using var stage=new Texture2D(device,d);
        ctx.CopyResource(texture.Texture,stage);
        int index=face*d.MipLevels+mip;
        var b=ctx.MapSubresource(stage,index,MapMode.Read,SharpDX.Direct3D11.MapFlags.None);
        var result=new float[4];
        try{Marshal.Copy(b.DataPointer,result,0,4);}
        finally{ctx.UnmapSubresource(stage,index);}
        return result;
    }
}
