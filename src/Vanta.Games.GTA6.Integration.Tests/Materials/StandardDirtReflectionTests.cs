using System;
using System.Reflection;
using System.Runtime.InteropServices;
using Vanta.Core.Engine;
using Vanta.Core.Rendering;
using Vanta.Core.Shaders;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;
using SharpDX.DXGI;
using SharpDX.Mathematics.Interop;
using Xunit;
using Device=SharpDX.Direct3D11.Device;
using Buffer=SharpDX.Direct3D11.Buffer;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class StandardDirtReflectionTests
{
    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void ExistingComposite_WeightsMaterialAndPreservesMisses(int samples)
    {
        using var device=new Device(DriverType.Warp);
        Assert.True(device.CheckMultisampleQualityLevels(Format.R8G8B8A8_UNorm,samples)>0);
        var ctx=device.ImmediateContext;
        const int size=8;
        var field=typeof(DeferredScene).GetField("ReflectionCompositeBytecode",BindingFlags.NonPublic|BindingFlags.Static);
        Assert.NotNull(field);
        var bytecode=((Lazy<byte[]>)field.GetValue(null)).Value;
        Assert.NotNull(bytecode);
        using var ps=new PixelShader(device,bytecode);
        var vsCode=CoreShaders.GetCode<ShaderCodeVS>("DeferredSSRMainVS").Bytecode;
        using var vs=new VertexShader(device,vsCode);
        using var layout=new InputLayout(device,vsCode,new[]{new InputElement("POSITION",0,Format.R32G32B32A32_Float,0,0)});
        using var quad=Buffer.Create(device,BindFlags.VertexBuffer,new float[]{-1,-1,0,1,-1,3,0,1,3,-1,0,1});
        using var raster=new RasterizerState(device,new RasterizerStateDescription{
            CullMode=CullMode.None,FillMode=FillMode.Solid,IsDepthClipEnabled=true});
        using var sampler=new SamplerState(device,new SamplerStateDescription{
            Filter=Filter.MinMagMipLinear,AddressU=TextureAddressMode.Clamp,AddressV=TextureAddressMode.Clamp,
            AddressW=TextureAddressMode.Clamp,ComparisonFunction=Comparison.Never,MaximumLod=float.MaxValue,MaximumAnisotropy=1});
        var desc=new Texture2DDescription{Width=size,Height=size,ArraySize=1,MipLevels=1,
            Format=Format.R32G32B32A32_Float,SampleDescription=new SampleDescription(1,0),
            BindFlags=BindFlags.RenderTarget|BindFlags.ShaderResource,Usage=ResourceUsage.Default};
        using var trace=new Texture2D(device,desc);
        using var traceRtv=new RenderTargetView(device,trace);
        using var traceSrv=new ShaderResourceView(device,trace);
        using var output=new Texture2D(device,desc);
        using var outputRtv=new RenderTargetView(device,output);
        var msDesc=desc;msDesc.Format=Format.R8G8B8A8_UNorm;msDesc.SampleDescription=new SampleDescription(samples,0);
        using var material=new Texture2D(device,msDesc);
        using var materialRtv=new RenderTargetView(device,material);
        using var materialSrv=new ShaderResourceView(device,material);
        desc.BindFlags=BindFlags.None;desc.Usage=ResourceUsage.Staging;desc.CpuAccessFlags=CpuAccessFlags.Read;
        using var staging=new Texture2D(device,desc);
        var pixels=new byte[size*size*4];
        for(int y=0;y<size;y++)for(int x=0;x<size;x++){
            int i=(y*size+x)*4;
            pixels[i]=(byte)(x<size/2?64:192);
            pixels[i+1]=(byte)(x<size/2?96:160);
            pixels[i+2]=(byte)(x<size/2?128:224);
            pixels[i+3]=128;
        }
        var scene=Texture.Create("SSR controlled scene",size,size,TextureFormat.A8B8G8R8,pixels,false,TextureSamplerPreset.PointClamp);
        var gpu=new RenderableTexture();gpu.Init(scene);gpu.Load(device);
        try{
            Assert.NotNull(gpu.ShaderResourceView);
            ctx.Rasterizer.State=raster;ctx.Rasterizer.SetViewport(0,0,size,size);
            ctx.InputAssembler.InputLayout=layout;
            ctx.InputAssembler.PrimitiveTopology=PrimitiveTopology.TriangleList;
            ctx.InputAssembler.SetVertexBuffers(0,new VertexBufferBinding(quad,16,0));
            ctx.VertexShader.Set(vs);ctx.PixelShader.Set(ps);
            ctx.PixelShader.SetSampler(0,sampler);
            float[] Read(Texture2D src){
                ctx.CopyResource(src,staging);
                var map=ctx.MapSubresource(staging,0,MapMode.Read,SharpDX.Direct3D11.MapFlags.None);
                var result=new float[4];
                Marshal.Copy(map.DataPointer+4*map.RowPitch+16,result,0,4);
                ctx.UnmapSubresource(staging,0);
                return result;
            }
            float[] Draw(int smooth,int metal,float u,float hit){
                ctx.PixelShader.SetShaderResources(0,new ShaderResourceView[3]);
                ctx.ClearRenderTargetView(traceRtv,new RawColor4(u,.5f,hit,1));
                ctx.ClearRenderTargetView(materialRtv,new RawColor4(smooth/255f,metal/255f,1,1));
                ctx.OutputMerger.SetRenderTargets(outputRtv);
                ctx.ClearRenderTargetView(outputRtv,new RawColor4(0,0,0,0));
                ctx.PixelShader.SetShaderResources(0,traceSrv,gpu.ShaderResourceView,materialSrv);
                ctx.Draw(3,0);
                ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);
                return Read(output);
            }
            var cases=new (string Name,int Smooth,int Metal,float U,float Hit)[]{
                ("miss",255,255,.75f,0),("rough",0,255,.75f,1),
                ("dielectric",255,0,.75f,1),("halfSmooth",128,255,.75f,1),
                ("metal",255,255,.75f,1),("edge",255,255,.975f,1),
                ("outside",255,255,1.1f,1)};
            foreach(var c in cases){
                var value=Draw(c.Smooth,c.Metal,c.U,c.Hit);
                double w=c.Hit<=0?0:Math.Pow(c.Smooth/255.0,2)*(0.04+0.56*c.Metal/255.0)*Math.Clamp(Math.Min(c.U,1-c.U)*20,0,1);
                double[] a={64,96,128},b={192,160,224};
                for(int i=0;i<3;i++)Assert.InRange(value[i],(float)((a[i]+w*(b[i]-a[i]))/255-.003),(float)((a[i]+w*(b[i]-a[i]))/255+.003));
                Assert.InRange(value[3],128/255f-.001f,128/255f+.001f);
                System.Console.WriteLine($"SSR_COMPOSITE {samples}x {c.Name} weight={w:F5} RGB={value[0]:F5}/{value[1]:F5}/{value[2]:F5}");
            }
            // Run the original trace PS against an empty multisampled depth buffer.
            // This verifies the documented zero-depth miss, not a geometric hit.
            ctx.PixelShader.SetShaderResources(0,new ShaderResourceView[3]);
            msDesc.Format=Format.R32_Float;
            using var depth=new Texture2D(device,msDesc);
            using var depthRtv=new RenderTargetView(device,depth);
            using var depthSrv=new ShaderResourceView(device,depth);
            ctx.ClearRenderTargetView(depthRtv,new RawColor4(0,0,0,0));
            using var tracePs=new PixelShader(device,CoreShaders.GetCode<ShaderCodePS>("DeferredSSRMainPS").Bytecode);
            using var constants=Buffer.Create(device,BindFlags.ConstantBuffer,new uint[88]);
            ctx.OutputMerger.SetRenderTargets(traceRtv);
            ctx.PixelShader.Set(tracePs);ctx.PixelShader.SetConstantBuffer(0,constants);
            ctx.PixelShader.SetShaderResource(0,depthSrv);
            ctx.Draw(3,0);
            ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);
            var miss=Read(trace);
            Assert.Equal(new float[]{0,0,0,1},miss);
            System.Console.WriteLine($"SSR_TRACE_EMPTY {samples}x hit={miss[2]}");
        }finally{ctx.ClearState();gpu.Unload();}
    }
}
