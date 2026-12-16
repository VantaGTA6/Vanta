using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using Vanta.Core.Engine;
using Vanta.Core.Rendering;
using Vanta.Core.Rendering.DirectX;
using Vanta.Core.Shaders;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;
using SharpDX.DXGI;
using SharpDX.Mathematics.Interop;
using Xunit;
using Device = SharpDX.Direct3D11.Device;
using Buffer = SharpDX.Direct3D11.Buffer;
using Mat = System.Numerics.Matrix4x4;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class DeferredReflectionDimensionsTests
{
    [Fact]
    public void PhysicalSizeDeterminesHiZAndReflectionMipAllocation()
    {
        using var device = new Device(DriverType.Warp);
        var scene = new DeferredScene(device, 32, 32, 2, 2);
        try
        {
            Assert.Equal(64, scene.Width);
            Assert.Equal(64, scene.Height);
            Assert.Equal(7, scene.SSRBlur.Mips);
            Assert.Equal(7, scene.SSRBlur.Texture.Description.MipLevels);
            Assert.Equal(GpuTexture.GetMipChainSize(64,64,4), scene.SceneHiZ.Mips);
            Assert.Equal(DeferredScene.EstimateVramUsage(32,32,2,2), scene.VramUsage);
        }
        finally { scene.Dispose(); }
    }

    [Fact]
    public void SingleMipTargetWritesToRequestedTextureNotPreviousTarget()
    {
        using var device = new Device(DriverType.Warp);
        var ctx = device.ImmediateContext;
        var previous = new GpuTexture(device, 4, 4, Format.R32G32B32A32_Float);
        var requested = new GpuTexture(device, 4, 4, Format.R32G32B32A32_Float);
        try
        {
            ctx.ClearRenderTargetView(previous.RTV, new RawColor4(1,0,0,1));
            ctx.ClearRenderTargetView(requested.RTV, new RawColor4(0,0,0,1));
            var compile = typeof(VantaTwoLayerShader).GetMethod("CompileSource", BindingFlags.Static | BindingFlags.NonPublic);
            byte[] Compile(string src,string profile) => (byte[])compile.Invoke(null,new object[]{src,"ReflectionMipFixture",profile});
            using var vs = new VertexShader(device,Compile("float4 Main(uint i:SV_VertexID):SV_Position{float2 p=float2(i==2?3:-1,i==1?3:-1);return float4(p,0,1);}","vs_4_0"));
            using var ps = new PixelShader(device,Compile("float4 Main():SV_Target{return float4(0,1,0,1);}","ps_4_0"));
            using var raster = new RasterizerState(device,new RasterizerStateDescription {CullMode=CullMode.None,FillMode=FillMode.Solid,IsDepthClipEnabled=true});
            ctx.Rasterizer.State=raster;
            ctx.Rasterizer.SetViewport(0,0,4,4);
            ctx.InputAssembler.PrimitiveTopology=PrimitiveTopology.TriangleList;
            ctx.VertexShader.Set(vs);ctx.PixelShader.Set(ps);
            previous.SetRenderTarget(ctx);
            requested.SetMipRenderTarget(ctx,0);
            ctx.Draw(3,0);
            ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);
            var before=Read(device,ctx,previous.Texture);
            var after=Read(device,ctx,requested.Texture);
            System.Console.WriteLine($"MIP0 previous={before[0]},{before[1]} requested={after[0]},{after[1]}");
            Assert.Equal(new[]{1f,0f,0f,1f},before[..4]);
            Assert.Equal(new[]{0f,1f,0f,1f},after[..4]);
        }
        finally { ctx.ClearState();requested.Dispose();previous.Dispose(); }
    }

    [Fact]
    public void SupersampledTrace_MatchesNativeSizeForSamePhysicalGBuffer()
    {
        using var device = new Device(DriverType.Warp);
        var ctx = device.ImmediateContext;
        var renderer = new Renderer { Device=device, RenderStates=new RenderStates(device), RenderShapes=new RenderShapes(device) };
        renderer.RenderableCache.Shaders.Device=device;
        renderer.CommonShaders.Load(device);
        var compile = typeof(VantaTwoLayerShader).GetMethod("CompileSource", BindingFlags.Static | BindingFlags.NonPublic);
        var fixtureCode=(byte[])compile.Invoke(null,new object[]{"""
            struct O {float4 normal:SV_Target1;float depth:SV_Depth;};
            O Main(float4 p:SV_Position){O o;bool left=p.x<32;
                o.depth=left?0.5:1.0/3.0;
                float3 n=left?float3(0.9238795,0,0.3826834):float3(0,0,1);
                o.normal=float4(n*.5+.5,1);return o;}
            ""","SupersampledTraceFixture","ps_5_0"});
        using var fixturePs=new PixelShader(device,fixtureCode);
        using var raster=new RasterizerState(device,new RasterizerStateDescription{CullMode=CullMode.None,FillMode=FillMode.Solid,IsDepthClipEnabled=true});
        using var depthState=new DepthStencilState(device,new DepthStencilStateDescription{IsDepthEnabled=true,DepthWriteMask=DepthWriteMask.All,DepthComparison=Comparison.Always});
        var projection=new Mat(1,0,0,0,0,1,0,0,0,0,0,-1,0,0,1,0);
        Assert.True(Mat.Invert(projection,out var inverse));
        var traceMethod=typeof(DeferredScene).GetMethod("SSRMainPass",BindingFlags.Instance|BindingFlags.NonPublic);
        float[] Draw(int logicalSize,int ssaa)
        {
            var scene=new DeferredScene(device,logicalSize,logicalSize,ssaa,2);
            try
            {
                var view=new RenderableSceneView{Params=new SceneViewParams{Width=logicalSize,Height=logicalSize,SampleCount=2,Type=SceneViewType.Screen}};
                view.LocalProjection.Params=new SceneViewProjectionParams{ViewMatrix=Mat.Identity,ViewProjMatrix=projection,ViewProjInvMatrix=inverse,ProjMatrix=projection,ProjInvMatrix=inverse};
                scene.Clear(ctx);scene.SetGBuffers(ctx);
                ctx.Rasterizer.State=raster;ctx.OutputMerger.SetDepthStencilState(depthState);
                var quad=renderer.RenderShapes.FullscreenQuad;
                ctx.VertexShader.Set(renderer.CommonShaders.EmptyVS.Shader);
                ctx.PixelShader.Set(fixturePs);
                ctx.InputAssembler.InputLayout=renderer.CommonShaders.EmptyVS.GetInputLayout(device,quad.VertexLayout);
                quad.Render(ctx);
                ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);
                scene.HiZPass(renderer,ctx,view);
                Assert.True((bool)traceMethod.Invoke(scene,new object[]{renderer,ctx,view}));
                ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);
                // Composite into fp32 for direct readback (trace target itself is fp16).
                var copy=new GpuTexture(device,64,64,Format.R32G32B32A32_Float);
                try
                {
                    copy.SetRenderTarget(ctx);
                    ctx.Rasterizer.SetViewport(0,0,64,64);
                    renderer.CopyDirect(ctx,scene.SSRMain.SRV);
                    ctx.PixelShader.SetShaderResource(0,null);
                    ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);
                    return Read(device,ctx,copy.Texture);
                }
                finally { ctx.ClearState();copy.Dispose(); }
            }
            finally { ctx.ClearState();scene.Dispose(); }
        }
        try
        {
            var native=Draw(64,1);
            var supersampled=Draw(32,2);
            int Hits(float[] values)
            {
                int hits=0;
                for(int y=0;y<64;y++)for(int x=0;x<32;x++)
                { int i=(y*64+x)*4;if(values[i+2]>.5f&&values[i]>=.5f&&values[i]<1&&values[i+1]>=0&&values[i+1]<1)hits++; }
                return hits;
            }
            int baselineHits=Hits(native), supersampledHits=Hits(supersampled);
            int changed=Enumerable.Range(0,64*64).Count(i=>!native.AsSpan(i*4,4).SequenceEqual(supersampled.AsSpan(i*4,4)));
            System.Console.WriteLine($"REFLECTION_SSAA native={baselineHits} ssaa={supersampledHits} changed={changed}");
            string dir=Environment.GetEnvironmentVariable("VANTA_REFLECTION_SSAA_QA");
            if(!string.IsNullOrWhiteSpace(dir)&&Directory.Exists(dir))
            {
                byte[] Mask(float[] values)=>Enumerable.Range(0,64*64).Select(i=>(byte)(values[i*4+2]>.5f?255:0)).ToArray();
                File.WriteAllBytes(Path.Combine(dir,"native.gray"),Mask(native));
                File.WriteAllBytes(Path.Combine(dir,"ssaa.gray"),Mask(supersampled));
            }
            Assert.True(baselineHits>0);
            Assert.Equal(baselineHits,supersampledHits);
            Assert.Equal(0,changed);
        }
        finally
        {
            ctx.ClearState();renderer.RenderableCache.Shaders.RenderThreadSync(0);renderer.RenderableCache.OnDeviceDestroyed();
            renderer.CommonShaders.Unload();renderer.RenderShapes.Dispose();renderer.RenderStates.Dispose();
        }
    }

    [Fact]
    public void NarrowViewport_RefractionCopiesBaseAndResetsAcrossFrames()
    {
        using var device=new Device(DriverType.Warp);
        var ctx=device.ImmediateContext;
        var renderer=new Renderer {Device=device,RenderStates=new RenderStates(device),RenderShapes=new RenderShapes(device)};
        renderer.RenderableCache.Shaders.Device=device;
        renderer.CommonShaders.Load(device);
        var scene=new DeferredScene(device,1,8,1,2);
        try
        {
            Assert.Equal(1,scene.SSRBlur.Mips);
            Assert.Equal(1,scene.SceneHiZ.Mips);
            Assert.Equal(1,scene.SSRTemp.Width);
            Assert.Equal(DeferredScene.EstimateVramUsage(1,8,1,2),scene.VramUsage);
            var view=new RenderableSceneView{Params=new SceneViewParams{Width=1,Height=8,SampleCount=2,Type=SceneViewType.Texture}};
            scene.Clear(ctx);
            ctx.ClearRenderTargetView(scene.SceneColour.RTV,new RawColor4(.25f,.5f,.75f,1));
            scene.BlurSceneColour(renderer,ctx,view);
            Assert.Same(scene.SSRBlur.SRV,scene.RefractionSceneColour);
            var copy=Read(device,ctx,scene.SSRBlur.Texture);
            for(int i=0;i<8;i++)Assert.Equal(new[]{.25f,.5f,.75f,1f},copy.AsSpan(i*4,4).ToArray());
            scene.Clear(ctx);
            Assert.Same(scene.SceneColour.SRV,scene.RefractionSceneColour);
            scene.BlurSceneColour(renderer,ctx,view);
            Assert.Same(scene.SSRBlur.SRV,scene.RefractionSceneColour);
            scene.CreateBuffers(2,8);
            Assert.Same(scene.SceneColour.SRV,scene.RefractionSceneColour);
        }
        finally
        {
            ctx.ClearState();scene.Dispose();
            renderer.RenderableCache.Shaders.RenderThreadSync(0);renderer.RenderableCache.OnDeviceDestroyed();
            renderer.CommonShaders.Unload();renderer.RenderShapes.Dispose();renderer.RenderStates.Dispose();
        }
    }
    private static float[] Read(Device device,DeviceContext ctx,Texture2D source)
    {
        var d=source.Description;d.BindFlags=BindFlags.None;d.Usage=ResourceUsage.Staging;d.CpuAccessFlags=CpuAccessFlags.Read;
        using var stage=new Texture2D(device,d);
        ctx.CopyResource(source,stage);
        var p=ctx.MapSubresource(stage,0,MapMode.Read,SharpDX.Direct3D11.MapFlags.None);
        var data=new float[d.Width*d.Height*4];
        try {for(int y=0;y<d.Height;y++)Marshal.Copy(p.DataPointer+y*p.RowPitch,data,y*d.Width*4,d.Width*4);}
        finally{ctx.UnmapSubresource(stage,0);}
        return data;
    }
}
