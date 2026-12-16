using System;
using System.Reflection;
using System.Runtime.InteropServices;
using Vanta.Core.Shaders;
using Vanta.Core.Rendering;
using Vanta.Core.Engine;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;
using SharpDX.DXGI;
using SharpDX.Mathematics.Interop;
using Xunit;
using Device=SharpDX.Direct3D11.Device;
using Buffer=SharpDX.Direct3D11.Buffer;
using Mat=System.Numerics.Matrix4x4;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class StandardDirtSsrTraceTests
{
    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void NativeHiZAndTrace_TwoDepthRegions(int samples)
    {
        const int size=64;
        using var device=new Device(DriverType.Warp);
        var ctx=device.ImmediateContext;
        var vsCode=CoreShaders.GetCode<ShaderCodeVS>("DeferredSSRMainVS").Bytecode;
        using var vs=new VertexShader(device,vsCode);
        using var layout=new InputLayout(device,vsCode,new[]{new InputElement("POSITION",0,Format.R32G32B32A32_Float,0,0)});
        using var quad=Buffer.Create(device,BindFlags.VertexBuffer,new float[]{-1,-1,0,1,-1,3,0,1,3,-1,0,1});
        using var raster=new RasterizerState(device,new RasterizerStateDescription{CullMode=CullMode.None,FillMode=FillMode.Solid,IsDepthClipEnabled=true});
        var desc=new Texture2DDescription{Width=size,Height=size,ArraySize=1,MipLevels=1,
            Format=Format.R32_Float,SampleDescription=new SampleDescription(samples,0),
            BindFlags=BindFlags.RenderTarget|BindFlags.ShaderResource,Usage=ResourceUsage.Default};
        using var depth=new Texture2D(device,desc);
        using var depthRtv=new RenderTargetView(device,depth);
        using var depthSrv=new ShaderResourceView(device,depth);
        desc.Format=Format.R16G16B16A16_UNorm;
        using var normal=new Texture2D(device,desc);
        using var normalRtv=new RenderTargetView(device,normal);
        using var normalSrv=new ShaderResourceView(device,normal);
        desc.Format=Format.R32_Float;desc.SampleDescription=new SampleDescription(1,0);desc.MipLevels=3;
        using var hiz=new Texture2D(device,desc);
        using var hizSrv=new ShaderResourceView(device,hiz);
        desc.MipLevels=1;desc.Format=Format.R32G32B32A32_Float;
        using var trace=new Texture2D(device,desc);
        using var traceRtv=new RenderTargetView(device,trace);
        desc.BindFlags=BindFlags.None;desc.Usage=ResourceUsage.Staging;desc.CpuAccessFlags=CpuAccessFlags.Read;
        using var staging=new Texture2D(device,desc);
        // Two depth regions at view-space z=-2 and -3, projection near=1, reversed infinite Z.
        // Left normal directs reflected rays across the boundary; right region is the receiver.
        const string fixture="""
            struct O {float depth:SV_Target0;float4 normal:SV_Target1;};
            O Main(float4 p:SV_Position) {
                O o; bool left=p.x<32;
                o.depth=left?0.5:1.0/3.0;
                float3 n=left?float3(0.9238795,0,0.3826834):float3(0,0,1);
                o.normal=float4(n*.5+.5,1);return o;
            }
            """;
        var compile=typeof(VantaTwoLayerShader).GetMethod("CompileSource",BindingFlags.Static|BindingFlags.NonPublic);
        var fixtureCode=(byte[])compile.Invoke(null,new object[]{fixture,"SsrDepthFixture","ps_5_0"});
        using var fixturePs=new PixelShader(device,fixtureCode);
        using var lin=new PixelShader(device,CoreShaders.GetCode<ShaderCodePS>("DeferredHiZLinPS").Bytecode);
        using var mip=new PixelShader(device,CoreShaders.GetCode<ShaderCodePS>("DeferredHiZMipPS").Bytecode);
        using var tracePs=new PixelShader(device,CoreShaders.GetCode<ShaderCodePS>("DeferredSSRMainPS").Bytecode);
        var proj=new Mat(1,0,0,0,0,1,0,0,0,0,0,-1,0,0,1,0);
        Assert.True(Mat.Invert(proj,out var inv));
        float[] Words(Mat m)=>new[]{m.M11,m.M12,m.M13,m.M14,m.M21,m.M22,m.M23,m.M24,m.M31,m.M32,m.M33,m.M34,m.M41,m.M42,m.M43,m.M44};
        var h=new float[20];Words(inv).CopyTo(h,0);h[16]=BitConverter.UInt32BitsToSingle((uint)samples);h[18]=h[19]=1f/size;
        using var hc=Buffer.Create(device,BindFlags.ConstantBuffer,h);
        var t=new float[88];Words(Mat.Identity).CopyTo(t,0);Words(inv).CopyTo(t,48);Words(proj).CopyTo(t,64);
        t[80]=BitConverter.UInt32BitsToSingle((uint)samples);t[81]=BitConverter.UInt32BitsToSingle(3);
        t[84]=t[85]=BitConverter.UInt32BitsToSingle(size);t[86]=t[87]=1f/size;
        using var tc=Buffer.Create(device,BindFlags.ConstantBuffer,t);
        ctx.Rasterizer.State=raster;ctx.InputAssembler.InputLayout=layout;
        ctx.InputAssembler.PrimitiveTopology=PrimitiveTopology.TriangleList;
        ctx.InputAssembler.SetVertexBuffers(0,new VertexBufferBinding(quad,16,0));ctx.VertexShader.Set(vs);
        ctx.Rasterizer.SetViewport(0,0,size,size);
        ctx.PixelShader.Set(fixturePs);
        ctx.OutputMerger.SetRenderTargets((DepthStencilView)null,new[]{depthRtv,normalRtv});
        ctx.Draw(3,0);ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);
        for(int i=0;i<3;i++){
            using var rt=new RenderTargetView(device,hiz,new RenderTargetViewDescription{Format=Format.R32_Float,
                Dimension=RenderTargetViewDimension.Texture2D,Texture2D=new RenderTargetViewDescription.Texture2DResource{MipSlice=i}});
            using var prior=i==0?null:new ShaderResourceView(device,hiz,new ShaderResourceViewDescription{Format=Format.R32_Float,
                Dimension=ShaderResourceViewDimension.Texture2D,Texture2D=new ShaderResourceViewDescription.Texture2DResource{MostDetailedMip=i-1,MipLevels=1}});
            ctx.Rasterizer.SetViewport(0,0,size>>i,size>>i);
            ctx.OutputMerger.SetRenderTargets(rt);
            ctx.PixelShader.Set(i==0?lin:mip);
            ctx.PixelShader.SetConstantBuffer(0,hc);
            ctx.PixelShader.SetShaderResource(0,i==0?depthSrv:prior);
            ctx.Draw(3,0);ctx.PixelShader.SetShaderResource(0,null);
            ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);
        }
        ctx.Rasterizer.SetViewport(0,0,size,size);
        ctx.OutputMerger.SetRenderTargets(traceRtv);ctx.PixelShader.Set(tracePs);
        ctx.PixelShader.SetConstantBuffer(0,tc);ctx.PixelShader.SetShaderResources(0,depthSrv,normalSrv,hizSrv);
        ctx.Draw(3,0);ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);
        ctx.CopyResource(trace,staging);
        var map=ctx.MapSubresource(staging,0,MapMode.Read,SharpDX.Direct3D11.MapFlags.None);
        int hits=0,cross=0;float[] pix=new float[4];
        var hitPixels=new System.Collections.Generic.List<(int X,int Y,float U,float V)>();
        for(int y=0;y<size;y++)for(int x=0;x<size/2;x++){
            Marshal.Copy(map.DataPointer+y*map.RowPitch+x*16,pix,0,4);
            Assert.True(float.IsFinite(pix[0])&&float.IsFinite(pix[1])&&float.IsFinite(pix[2]));
            if(pix[2]>.5f){hits++;if(pix[0]>=.5f&&pix[0]<1&&pix[1]>=0&&pix[1]<1){cross++;hitPixels.Add((x,y,pix[0],pix[1]));}}
        }
        ctx.UnmapSubresource(staging,0);
        System.Console.WriteLine($"SSR_NATIVE_TRACE {samples}x leftHits={hits} crossBoundary={cross}");
        Assert.True(cross>0,$"No native trace hits across depth regions; hits={hits}");
        // Feed the native trace output directly to the current production composite.
        var colourDesc=new Texture2DDescription{Width=size,Height=size,ArraySize=1,MipLevels=1,
            Format=Format.R32G32B32A32_Float,SampleDescription=new SampleDescription(1,0),
            BindFlags=BindFlags.RenderTarget|BindFlags.ShaderResource,Usage=ResourceUsage.Default};
        using var output=new Texture2D(device,colourDesc);
        using var outputRtv=new RenderTargetView(device,output);
        using var traceSrv=new ShaderResourceView(device,trace);
        colourDesc.Format=Format.R8G8B8A8_UNorm;colourDesc.SampleDescription=new SampleDescription(samples,0);
        using var material=new Texture2D(device,colourDesc);
        using var materialRtv=new RenderTargetView(device,material);
        using var materialSrv=new ShaderResourceView(device,material);
        var rgba=new byte[size*size*4];
        for(int y=0;y<size;y++)for(int x=0;x<size;x++){
            int i=(y*size+x)*4;
            rgba[i]=rgba[i+1]=rgba[i+2]=(byte)(x<size/2?64:192);rgba[i+3]=255;
        }
        var texture=Texture.Create("SSR native receiver",size,size,TextureFormat.A8B8G8R8,rgba,false,TextureSamplerPreset.PointClamp);
        var gpu=new RenderableTexture();gpu.Init(texture);gpu.Load(device);
        var field=typeof(DeferredScene).GetField("ReflectionCompositeBytecode",BindingFlags.Static|BindingFlags.NonPublic);
        using var composite=new PixelShader(device,((Lazy<byte[]>)field.GetValue(null)).Value);
        using var sampler=new SamplerState(device,new SamplerStateDescription{
            Filter=Filter.MinMagMipPoint,AddressU=TextureAddressMode.Clamp,AddressV=TextureAddressMode.Clamp,
            AddressW=TextureAddressMode.Clamp,ComparisonFunction=Comparison.Never,MaximumLod=float.MaxValue,MaximumAnisotropy=1});
        try{
            ctx.PixelShader.SetShaderResources(0,new ShaderResourceView[3]);
            Assert.NotNull(gpu.ShaderResourceView);
            float[] Composite(float smooth){
                ctx.PixelShader.SetShaderResources(0,new ShaderResourceView[3]);
                ctx.ClearRenderTargetView(materialRtv,new RawColor4(smooth,1,1,1));
                ctx.OutputMerger.SetRenderTargets(outputRtv);
                ctx.PixelShader.Set(composite);ctx.PixelShader.SetSampler(0,sampler);
                ctx.PixelShader.SetShaderResources(0,traceSrv,gpu.ShaderResourceView,materialSrv);
                ctx.Draw(3,0);ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);
                ctx.CopyResource(output,staging);
                var data=ctx.MapSubresource(staging,0,MapMode.Read,SharpDX.Direct3D11.MapFlags.None);
                var result=new float[size*size*4];
                for(int y=0;y<size;y++)Marshal.Copy(data.DataPointer+y*data.RowPitch,result,y*size*4,size*4);
                ctx.UnmapSubresource(staging,0);
                return result;
            }
            var rough=Composite(0);var polished=Composite(1);
            int visible=0;
            foreach(var hit in hitPixels){
                int i=(hit.Y*size+hit.X)*4;
                float weight=.60f*Math.Clamp(Math.Min(Math.Min(hit.U,1-hit.U),Math.Min(hit.V,1-hit.V))*20,0,1);
                Assert.InRange(rough[i],64/255f-.001f,64/255f+.001f);
                Assert.InRange(polished[i],(64+128*weight)/255f-.003f,(64+128*weight)/255f+.003f);
                Assert.Equal(1f,polished[i+3]);
                if(polished[i]-rough[i]>.01f)visible++;
            }
            Assert.True(visible>0);
            System.Console.WriteLine($"SSR_NATIVE_COMPOSITE {samples}x brightReceiverVisible={visible}/{cross}");
        }finally{ctx.ClearState();gpu.Unload();}
    }
}
