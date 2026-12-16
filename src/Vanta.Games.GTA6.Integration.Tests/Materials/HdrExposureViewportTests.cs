using System;
using System.Reflection;
using System.Runtime.InteropServices;
using Vanta.Core.Numerics;
using Vanta.Core.Rendering;
using Vanta.Core.Rendering.DirectX;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;
using SharpDX.DXGI;
using Xunit;
using Xunit.Abstractions;
using Device = SharpDX.Direct3D11.Device;
using Buffer = SharpDX.Direct3D11.Buffer;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

/// <summary>Uniform original HDR target, actual reduction passes and WARP readback.</summary>
public class HdrExposureViewportTests
{
    private readonly ITestOutputHelper output;
    public HdrExposureViewportTests(ITestOutputHelper output) => this.output=output;

    [Theory]
    [InlineData(64,64)]
    [InlineData(48,160)]
    [InlineData(128,128)]
    public void Warp_FixedGridExposureMatchesUniformInputAtAnyViewport(int width,int height)
    {
        using var device=new Device(DriverType.Warp);
        var ctx=device.ImmediateContext;
        var scene=new HDRScene(device,width,height,sampleCount:1,sampleQuality:0);
        var shader=new HDRShader();
        const BindingFlags binding=BindingFlags.Instance|BindingFlags.NonPublic;
        GpuDBuffer<float> ReadBuffer(string name) => (GpuDBuffer<float>)typeof(HDRScene).GetField(name,binding).GetValue(scene);
        var reduction0=ReadBuffer("Reduction0");
        var reduction1=ReadBuffer("Reduction1");
        try
        {
            shader.Load(device);
            // Set blend to 1 without sleeping or involving time-dependent state.
            typeof(HDRScene).GetField("ElapsedTime",binding).SetValue(scene,1000000f);
            scene.Primary.Clear(ctx,new ColourF(.25f,.25f,.25f,1));
            typeof(HDRScene).GetMethod("ProcessLuminance",binding).Invoke(scene,new object[]{ctx,shader});
            var lum=ReadBuffer("LumBlendResult").Buffer;
            using var staging=new Buffer(device,new BufferDescription {
                SizeInBytes=4,Usage=ResourceUsage.Staging,BindFlags=BindFlags.None,CpuAccessFlags=CpuAccessFlags.Read
            });
            ctx.CopyResource(lum,staging);
            var mapped=ctx.MapSubresource(staging,0,MapMode.Read,SharpDX.Direct3D11.MapFlags.None);
            var result=new float[1];
            Marshal.Copy(mapped.DataPointer,result,0,1);
            ctx.UnmapSubresource(staging,0);
            const float expected=.25f*81*81;
            output.WriteLine($"HDR {width}x{height} reductionSlots={reduction0.StructCount}/{reduction1.StructCount} sum={result[0]:F6} expected={expected:F6}");
            // Run the existing final tonal pass with the actual reduction SRV, and with
            // an independent correct scalar, to verify that brightness also agrees.
            var colour=ToneMap(device,ctx,scene,shader,ReadBuffer("LumBlendResult").SRV);
            var referenceExposure=new GpuDBuffer<float>(device,1,new[]{expected});
            try
            {
                var reference=ToneMap(device,ctx,scene,shader,referenceExposure.SRV);
                output.WriteLine($"HDR {width}x{height} display={colour:F6} reference={reference:F6}");
                Assert.InRange(MathF.Abs(colour-reference),0,.0001f);
                if(width==64 && height==64)
                {
                    // Replay the numeric scalar observed in baseline.log through the
                    // same final shader. This isolates its visual effect, not the old renderer.
                    var baselineExposure=new GpuDBuffer<float>(device,1,new[]{954f});
                    try
                    {
                        var oldColour=ToneMap(device,ctx,scene,shader,baselineExposure.SRV);
                        output.WriteLine($"HDR historic scalar replay display={oldColour:F6}, corrected={colour:F6}");
                        Assert.True(MathF.Abs(oldColour-colour)>.02f);
                    }
                    finally { baselineExposure.Dispose(); }
                }
            }
            finally { referenceExposure.Dispose(); }
            Assert.InRange(result[0],expected-.02f,expected+.02f);
            Assert.True(reduction0.StructCount>=121 && reduction1.StructCount>=121);
            Assert.Equal(HDRScene.EstimateVramUsage(width,height,1),scene.VramUsage);
        }
        finally
        {
            ctx.ClearState();
            shader.Unload();
            scene.Dispose();
        }
    }
    private static float ToneMap(Device device,DeviceContext ctx,HDRScene scene,HDRShader shader,ShaderResourceView exposure)
    {
        using var input=new InputLayout(device,shader.FinalVS.Bytecode,new[]{new InputElement("POSITION",0,Format.R32G32B32A32_Float,0,0)});
        using var quad=Buffer.Create(device,BindFlags.VertexBuffer,new float[]{-1,-1,0,1,-1,3,0,1,3,-1,0,1});
        using var raster=new RasterizerState(device,new RasterizerStateDescription{CullMode=CullMode.None,FillMode=FillMode.Solid,IsDepthClipEnabled=true});
        using var sampler=new SamplerState(device,new SamplerStateDescription{
            Filter=Filter.MinMagMipPoint,AddressU=TextureAddressMode.Clamp,AddressV=TextureAddressMode.Clamp,AddressW=TextureAddressMode.Clamp,
            ComparisonFunction=Comparison.Never,MaximumLod=float.MaxValue,MaximumAnisotropy=1});
        var desc=new Texture2DDescription{
            Width=4,Height=4,ArraySize=1,MipLevels=1,Format=Format.R32G32B32A32_Float,
            SampleDescription=new SampleDescription(1,0),BindFlags=BindFlags.RenderTarget,Usage=ResourceUsage.Default};
        using var target=new Texture2D(device,desc);using var rtv=new RenderTargetView(device,target);
        desc.BindFlags=BindFlags.None;desc.Usage=ResourceUsage.Staging;desc.CpuAccessFlags=CpuAccessFlags.Read;
        using var staging=new Texture2D(device,desc);
        var vars=shader.FinalVars;
        vars.InvPixelCount.Set(1f/6561);vars.LuminanceMin.Set(.01f);vars.LuminanceMax.Set(1000f);
        vars.TonemapMode.Set(0u);vars.BloomAmount.Set(0f);vars.FlareCount.Set(0u);vars.Update(ctx);
        ctx.Rasterizer.State=raster;ctx.Rasterizer.SetViewport(0,0,4,4);
        ctx.InputAssembler.InputLayout=input;ctx.InputAssembler.PrimitiveTopology=PrimitiveTopology.TriangleList;
        ctx.InputAssembler.SetVertexBuffers(0,new VertexBufferBinding(quad,16,0));
        ctx.VertexShader.Set(shader.FinalVS.Shader);ctx.PixelShader.Set(shader.FinalPS.Shader);
        ctx.PixelShader.SetConstantBuffer(0,vars.Buffer);ctx.PixelShader.SetShaderResources(0,scene.Primary.SRV,exposure,null);
        ctx.PixelShader.SetSampler(0,sampler);ctx.PixelShader.SetSampler(1,sampler);
        ctx.OutputMerger.SetRenderTargets(rtv);ctx.Draw(3,0);
        ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);
        ctx.PixelShader.SetShaderResources(0,new ShaderResourceView[3]);
        ctx.CopyResource(target,staging);
        var mapped=ctx.MapSubresource(staging,0,MapMode.Read,SharpDX.Direct3D11.MapFlags.None);
        var pixel=new float[4];Marshal.Copy(mapped.DataPointer+2*mapped.RowPitch+32,pixel,0,4);
        ctx.UnmapSubresource(staging,0);
        Assert.True(float.IsFinite(pixel[0]));
        Assert.InRange(MathF.Abs(pixel[0]-pixel[1]),0,.0001f);
        Assert.InRange(MathF.Abs(pixel[0]-pixel[2]),0,.0001f);
        return pixel[0];
    }

}
