using System;
using System.Numerics;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using Vanta.Core.Engine;
using Vanta.Core.Rendering;
using Vanta.Core.Shaders;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;
using Xunit;
using Device=SharpDX.Direct3D11.Device;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

/// <summary>SSAO's configured integer values may also come from settings files.
/// No game files or meshes; GPU checks the product constants and allocated buffers.</summary>
public class AmbientOcclusionSettingsTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(-4)]
    public void InvalidDownscaleUsesOneWithoutZeroSizedBuffers(int downscale)
    {
        var setting=DeferredScene.SSAODownscale;
        int previous=setting.GetInt();
        using var device=new Device(DriverType.Warp);
        try
        {
            setting.Set(1);
            long expected=DeferredScene.EstimateVramUsage(24,18,1,1);
            setting.Set(downscale);
            Assert.Equal(expected,DeferredScene.EstimateVramUsage(24,18,1,1));
            var scene=new DeferredScene(device,24,18,1,1);
            try
            {
                Assert.Equal(24,scene.SSAOMain.Texture.Description.Width);
                Assert.Equal(18,scene.SSAOMain.Texture.Description.Height);
                Assert.Equal(expected,scene.VramUsage);
            }
            finally{scene.Dispose();}
        }
        finally{setting.Set(previous);}
    }

    [Theory]
    [InlineData(0,1)]
    [InlineData(-2,1)]
    [InlineData(128,64)]
    [InlineData(int.MaxValue,64)]
    [InlineData(1,1)]
    [InlineData(32,32)]
    [InlineData(64,64)]
    public void WarpPassUsesBoundedSampleCountAndReciprocal(int requested,int effective)
    {
        var count=DeferredScene.SSAOSampleCount;
        var enabled=DeferredScene.SSAOEnable;
        int previous=count.GetInt(); bool priorEnabled=enabled.GetBool();
        using var device=new Device(DriverType.Warp);
        var ctx=device.ImmediateContext;
        var renderer=new Renderer{Device=device,RenderStates=new RenderStates(device),RenderShapes=new RenderShapes(device)};
        renderer.RenderableCache.Shaders.Device=device;
        renderer.CommonShaders.Load(device);
        var scene=new DeferredScene(device,24,18,1,2);
        try
        {
            count.Set(requested);enabled.Set(true);
            var view=new RenderableSceneView{DeferredScene=scene,Params=new SceneViewParams{Width=24,Height=18,SampleCount=2,
                Type=SceneViewType.Screen,Shading=SceneViewShading.Deferred}};
            view.LocalProjection.Params=new SceneViewProjectionParams{ViewMatrix=Matrix4x4.Identity,ProjMatrix=Matrix4x4.Identity,
                ProjInvMatrix=Matrix4x4.Identity,ViewProjMatrix=Matrix4x4.Identity,ViewProjInvMatrix=Matrix4x4.Identity};
            scene.Clear(ctx);
            scene.LightingPrePass(renderer,ctx,view);
            var shader=scene.EnsureShader(renderer);
            Assert.NotNull(shader);
            var vars=shader.SSAOVars;
            Assert.Equal(effective,BitConverter.ToInt32(vars.Data,vars.SampleCount.Offset));
            Assert.Equal(1f/effective,BitConverter.ToSingle(vars.Data,vars.SampleMult.Offset));
            AssertKernel(shader,effective);
        }
        finally
        {
            count.Set(previous);enabled.Set(priorEnabled);
            ctx.ClearState();scene.Dispose();
            renderer.RenderableCache.Shaders.RenderThreadSync(0);renderer.RenderableCache.OnDeviceDestroyed();
            renderer.CommonShaders.Unload();renderer.RenderShapes.Dispose();renderer.RenderStates.Dispose();
        }
    }

    [Theory]
    [InlineData(2,12,9)]
    [InlineData(3,8,6)]
    [InlineData(24,1,1)]
    [InlineData(int.MaxValue,1,1)]
    public void PositiveDownscaleKeepsEstimateAndBuffersConsistent(int factor,int width,int height)
    {
        var setting=DeferredScene.SSAODownscale;
        int previous=setting.GetInt();
        using var device=new Device(DriverType.Warp);
        try
        {
            setting.Set(factor);
            var scene=new DeferredScene(device,24,18,1,2);
            try
            {
                Assert.Equal(width,scene.SSAOMain.Texture.Description.Width);
                Assert.Equal(height,scene.SSAOBlur.Texture.Description.Height);
                Assert.Equal(DeferredScene.EstimateVramUsage(24,18,1,2),scene.VramUsage);
                Assert.Equal(new Vector2(.5f/width,.5f/height),scene.SSAOOffset);
            }
            finally{scene.Dispose();}
        }
        finally{setting.Set(previous);}
    }

    [Fact]
    public void WarpSharedKernelAndAllocatedDownscaleRemainConsistentDuringSettingChanges()
    {
        var count=DeferredScene.SSAOSampleCount;
        var downscale=DeferredScene.SSAODownscale;
        var enabled=DeferredScene.SSAOEnable;
        int previous=count.GetInt(),priorDownscale=downscale.GetInt();
        bool priorEnabled=enabled.GetBool();
        using var device=new Device(DriverType.Warp);
        var ctx=device.ImmediateContext;
        var renderer=new Renderer{Device=device,RenderStates=new RenderStates(device),RenderShapes=new RenderShapes(device)};
        renderer.RenderableCache.Shaders.Device=device;
        renderer.CommonShaders.Load(device);
        var compile=typeof(VantaTwoLayerShader).GetMethod("CompileSource",BindingFlags.Static|BindingFlags.NonPublic);
        using var fixturePS=new PixelShader(device,(byte[])compile.Invoke(null,new object[]{"""
            struct Out {float4 normal:SV_Target1;float depth:SV_Depth;};
            Out Main(float4 pixel:SV_Position)
            {
                Out o;
                bool ridge=(pixel.x>=8 && pixel.x<12 && pixel.y>=3 && pixel.y<15);
                o.depth=ridge ? 0.7 : 0.4;
                o.normal=float4(0.5,0.5,1.0,1.0);
                return o;
            }
            ""","AmbientOcclusionOriginalRidgeFixture","ps_5_0"}));
        using var fixtureRaster=new RasterizerState(device,new RasterizerStateDescription{
            CullMode=CullMode.None,FillMode=FillMode.Solid,IsDepthClipEnabled=true});
        using var fixtureDepth=new DepthStencilState(device,new DepthStencilStateDescription{
            IsDepthEnabled=true,DepthWriteMask=DepthWriteMask.All,DepthComparison=Comparison.Always});
        DeferredScene first=null,second=null;
        try
        {
            enabled.Set(true);
            downscale.Set(2);
            first=new DeferredScene(device,24,18,1,2);
            downscale.Set(1);
            second=new DeferredScene(device,24,18,1,2);

            DeferredShader Draw(DeferredScene scene,int requested,int expected,int expectedDownscale)
            {
                count.Set(requested);
                var view=new RenderableSceneView{DeferredScene=scene,Params=new SceneViewParams{Width=24,Height=18,
                    SampleCount=2,Type=SceneViewType.Screen,Shading=SceneViewShading.Deferred}};
                view.LocalProjection.Params=new SceneViewProjectionParams{ViewMatrix=Matrix4x4.Identity,ProjMatrix=Matrix4x4.Identity,
                    ProjInvMatrix=Matrix4x4.Identity,ViewProjMatrix=Matrix4x4.Identity,ViewProjInvMatrix=Matrix4x4.Identity};
                scene.Clear(ctx);
                scene.SetGBuffers(ctx);
                ctx.Rasterizer.State=fixtureRaster;
                ctx.OutputMerger.SetDepthStencilState(fixtureDepth);
                var quad=renderer.RenderShapes.FullscreenQuad;
                ctx.VertexShader.Set(renderer.CommonShaders.EmptyVS.Shader);
                ctx.PixelShader.Set(fixturePS);
                ctx.InputAssembler.InputLayout=renderer.CommonShaders.EmptyVS.GetInputLayout(device,quad.VertexLayout);
                quad.Render(ctx);
                scene.LightingPrePass(renderer,ctx,view);
                var shader=scene.EnsureShader(renderer);
                Assert.NotNull(shader);
                Assert.Equal(expectedDownscale,BitConverter.ToInt32(shader.SSAOVars.Data,shader.SSAOVars.Downscale.Offset));
                Assert.Equal(expected,BitConverter.ToInt32(shader.SSAOVars.Data,shader.SSAOVars.SampleCount.Offset));
                AssertKernel(shader,expected);
                return shader;
            }

            var shader1=Draw(first,1,1,2);
            var original=(byte[])shader1.SSAOConsts.Data.Clone();
            byte[] originalPixels=ReadR8(ctx,device,first.SSAOBlur.Texture);
            var shader2=Draw(second,128,64,1);
            Assert.Same(shader1,shader2);
            // The cached 1-sample first view must restore its own constants over the shared 64-sample buffer.
            downscale.Set(int.MaxValue);
            Draw(first,0,1,2);
            Assert.Equal(original,shader1.SSAOConsts.Data);
            Assert.Equal(originalPixels,ReadR8(ctx,device,first.SSAOBlur.Texture));
            // A legitimate sample count change must regenerate the first view's cached kernel.
            Draw(first,64,64,2);
            byte[] maxPixels=ReadR8(ctx,device,first.SSAOBlur.Texture);
            System.Console.WriteLine($"SSAO authored ridge: one sample={originalPixels.Min()}..{originalPixels.Max()}, 64 samples={maxPixels.Min()}..{maxPixels.Max()}");
            Assert.True(maxPixels.Max()>0);
            Assert.False(originalPixels.SequenceEqual(maxPixels));
            string dir=Environment.GetEnvironmentVariable("VANTA_SSAO_QA");
            if(!string.IsNullOrWhiteSpace(dir)&&System.IO.Directory.Exists(dir))
            {
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir,"ridge-1.gray"),originalPixels);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir,"ridge-64.gray"),maxPixels);
            }
            Draw(first,int.MaxValue,64,2);
            Assert.Equal(maxPixels,ReadR8(ctx,device,first.SSAOBlur.Texture));
            Draw(first,1,1,2);
            Assert.Equal(original,shader1.SSAOConsts.Data);
        }
        finally
        {
            count.Set(previous);downscale.Set(priorDownscale);enabled.Set(priorEnabled);
            ctx.ClearState();first?.Dispose();second?.Dispose();
            renderer.RenderableCache.Shaders.RenderThreadSync(0);renderer.RenderableCache.OnDeviceDestroyed();
            renderer.CommonShaders.Unload();renderer.RenderShapes.Dispose();renderer.RenderStates.Dispose();
        }
    }

    private static void AssertKernel(DeferredShader shader,int effective)
    {
        var consts=shader.SSAOConsts;
        for(int i=0;i<64;i++)
        {
            var v=Enumerable.Range(0,4).Select(k=>BitConverter.ToSingle(consts.Data,consts.Samples.Offset+16*i+4*k)).ToArray();
            Assert.All(v,f=>Assert.True(float.IsFinite(f)));
            if(i<effective)
                Assert.True(v[0]*v[0]+v[1]*v[1]+v[2]*v[2]>0f);
            else
                Assert.All(v,f=>Assert.Equal(0f,f));
        }
    }

    private static byte[] ReadR8(DeviceContext ctx,Device device,Texture2D source)
    {
        var desc=source.Description;
        desc.Usage=ResourceUsage.Staging;
        desc.BindFlags=BindFlags.None;
        desc.CpuAccessFlags=CpuAccessFlags.Read;
        desc.OptionFlags=ResourceOptionFlags.None;
        using var staging=new Texture2D(device,desc);
        ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);
        ctx.CopyResource(source,staging);
        var mapped=ctx.MapSubresource(staging,0,MapMode.Read,SharpDX.Direct3D11.MapFlags.None);
        try
        {
            var pixels=new byte[desc.Width*desc.Height];
            for(int y=0;y<desc.Height;y++)
                Marshal.Copy(mapped.DataPointer+y*mapped.RowPitch,pixels,y*desc.Width,desc.Width);
            return pixels;
        }
        finally{ctx.UnmapSubresource(staging,0);}
    }
}
