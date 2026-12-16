using System;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using Vanta.Core.Engine;
using Vanta.Core.Rendering;
using Vanta.Core.Shaders;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.RPF9;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;
using SharpDX.DXGI;
using Xunit;
using Device = SharpDX.Direct3D11.Device;
using Buffer = SharpDX.Direct3D11.Buffer;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class AlphaCutoutDepthTests
{
    // Isolate the actual production shadow pixel shader using a known projection
    // and exact texel sampling; no claim about the original game shader.
    [SkippableFact]
    public void RealMask_ShadowDepthRespectsDiscardAndOpaqueOccluders()
    {
        TestEnv.RequireGame();
        var arc=TestEnv.OpenArchive(TestEnv.FindTtpf("ttdb_props_1_3"));
        var entry=Assert.Single(arc.AllEntries.OfType<Rpf9FileEntry>(),x=>x.TextureInfo?.Hash64==0xC7645DF8D09CC7C9UL);
        var mask=DDSIO.GetTexture(arc.ExtractEtpfTextureWithMips(entry));
        Assert.Equal(128,mask.Width);Assert.Equal(128,mask.Height);
        const int size=128;
        using var device=new Device(DriverType.Warp);
        var ctx=device.ImmediateContext;
        var compile=typeof(VantaTwoLayerShader).GetMethod("CompileSource",BindingFlags.NonPublic|BindingFlags.Static);
        var vsCode=(byte[])compile.Invoke(null,new object[]{
            "cbuffer P : register(b0) {float depth;} struct O {float4 p:SV_POSITION;float2 uv:TEXCOORD0;}; O Main(uint id:SV_VertexID){O o;float2 uv=float2((id==2)?2:0,(id==1)?2:0);o.p=float4(uv.x*2-1,1-uv.y*2,depth,1);o.uv=uv;return o;}",
            "AlphaCutoutDepthFixture","vs_4_0"});
        Assert.NotNull(vsCode);
        using var vs=new VertexShader(device,vsCode);
        using var ps=new PixelShader(device,CoreShaders.GetCode<ShaderCodePS>("DefaultPSS").Bytecode);
        var gpu=new RenderableTexture();
        gpu.Init(mask);gpu.Load(device);
        try {
            using var sampler=new SamplerState(device,new SamplerStateDescription{
                Filter=Filter.MinMagMipPoint,AddressU=TextureAddressMode.Clamp,AddressV=TextureAddressMode.Clamp,
                AddressW=TextureAddressMode.Clamp,MaximumLod=0,ComparisonFunction=Comparison.Never,MaximumAnisotropy=1});
            var desc=new Texture2DDescription{Width=size,Height=size,ArraySize=1,MipLevels=1,
                Format=Format.R32_Typeless,SampleDescription=new SampleDescription(1,0),BindFlags=BindFlags.DepthStencil|BindFlags.ShaderResource,Usage=ResourceUsage.Default};
            using var depth=new Texture2D(device,desc);
            using var dsv=new DepthStencilView(device,depth,new DepthStencilViewDescription{Format=Format.D32_Float,Dimension=DepthStencilViewDimension.Texture2D});
            desc.BindFlags=BindFlags.None;desc.Usage=ResourceUsage.Staging;desc.CpuAccessFlags=CpuAccessFlags.Read;
            using var staging=new Texture2D(device,desc);
            using var raster=new RasterizerState(device,new RasterizerStateDescription{CullMode=CullMode.None,FillMode=FillMode.Solid,IsDepthClipEnabled=true});
            using var state=new DepthStencilState(device,new DepthStencilStateDescription{IsDepthEnabled=true,DepthWriteMask=DepthWriteMask.All,DepthComparison=Comparison.GreaterEqual});
            ctx.Rasterizer.State=raster;ctx.Rasterizer.SetViewport(0,0,size,size);
            ctx.OutputMerger.SetDepthStencilState(state);
            ctx.InputAssembler.PrimitiveTopology=PrimitiveTopology.TriangleList;
            ctx.VertexShader.Set(vs);ctx.PixelShader.Set(ps);
            ctx.PixelShader.SetShaderResource(0,gpu.ShaderResourceView);ctx.PixelShader.SetSampler(0,sampler);
            using var far=Buffer.Create(device,BindFlags.ConstantBuffer,new[]{.25f,0,0,0});
            using var near=Buffer.Create(device,BindFlags.ConstantBuffer,new[]{.75f,0,0,0});
            var words=new uint[56];words[0]=1;words[8]=1;words[12]=BitConverter.SingleToUInt32Bits(1f);
            using var cutout=Buffer.Create(device,BindFlags.ConstantBuffer,words);
            words[0]=0;words[8]=0;
            using var opaque=Buffer.Create(device,BindFlags.ConstantBuffer,words);
            void Draw(Buffer z,Buffer material){ctx.VertexShader.SetConstantBuffer(0,z);ctx.PixelShader.SetConstantBuffer(4,material);ctx.Draw(3,0);}
            ctx.OutputMerger.SetRenderTargets(dsv,Array.Empty<RenderTargetView>());
            ctx.ClearDepthStencilView(dsv,DepthStencilClearFlags.Depth,0,0);
            Draw(far,opaque);Draw(near,cutout);
            ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);
            ctx.CopyResource(depth,staging);
            var map=ctx.MapSubresource(staging,0,MapMode.Read,SharpDX.Direct3D11.MapFlags.None);
            var values=new float[size*size];
            for(int y=0;y<size;y++)Marshal.Copy(map.DataPointer+y*map.RowPitch,values,y*size,size);
            ctx.UnmapSubresource(staging,0);
            int holes=0,solid=0;
            for(int i=0;i<values.Length;i++){
                bool pass=mask.Data[i*4+3]>=64;
                Assert.Equal(pass?.75f:.25f,values[i],5);
                if(pass)solid++;else holes++;
            }
            Assert.True(holes>0&&solid>0);
            System.Console.WriteLine($"REAL_MASK_SHADOW_DEPTH holes={holes} solid={solid} texels={values.Length} reverseZ=.25/.75");
            // Diagnostic minification control: same real alpha resource, same
            // DefaultPSS and alpha threshold, vary ONLY projected footprint and sampler.
            // Do not extrapolate an atlas tile's exact UV derivatives from this quad.
            for(int mip=0;mip<mask.MipLevels;mip++){
                var bytes=DDSIO.GetPixels(mask,mip);
                var alpha=Enumerable.Range(0,bytes.Length/4).Select(i=>bytes[i*4+3]).ToArray();
                System.Console.WriteLine($"A8_MIP {mip} size={Math.Max(1,mask.Width>>mip)}x{Math.Max(1,mask.Height>>mip)} above64={alpha.Count(x=>x>=64)}/{alpha.Length} mean={alpha.Average(x=>(double)x):F4} max={alpha.Max()}");
            }
            using(var triSampler=new SamplerState(device,new SamplerStateDescription{
                Filter=Filter.MinMagMipLinear,AddressU=TextureAddressMode.Clamp,AddressV=TextureAddressMode.Clamp,
                AddressW=TextureAddressMode.Clamp,MaximumLod=float.MaxValue,ComparisonFunction=Comparison.Never,MaximumAnisotropy=1})){
                int Count(int w,int h,SamplerState ss,Buffer material){
                    ctx.Rasterizer.SetViewport(0,0,w,h);
                    ctx.PixelShader.SetSampler(0,ss);
                    ctx.OutputMerger.SetRenderTargets(dsv,Array.Empty<RenderTargetView>());
                    ctx.ClearDepthStencilView(dsv,DepthStencilClearFlags.Depth,0,0);
                    Draw(near,material);
                    ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);
                    ctx.CopyResource(depth,staging);
                    var m=ctx.MapSubresource(staging,0,MapMode.Read,SharpDX.Direct3D11.MapFlags.None);
                    var vals=new float[size*size];
                    for(int y=0;y<size;y++)Marshal.Copy(m.DataPointer+y*m.RowPitch,vals,y*size,size);
                    ctx.UnmapSubresource(staging,0);
                    return vals.Count(x=>x>.5f);
                }
                foreach(var (w,h) in new[]{(128,128),(72,62),(22,19),(4,3)}){
                    int full=Count(w,h,triSampler,opaque),nativeMip=Count(w,h,triSampler,cutout),mip0=Count(w,h,sampler,cutout);
                    Assert.Equal(w*h,full);
                    Assert.InRange(nativeMip,0,full);Assert.InRange(mip0,0,full);
                    System.Console.WriteLine($"A8_FOOTPRINT {w}x{h} opaque={full} trilinear={nativeMip} pointMip0={mip0}");
                }
            }
            // Restore the original depth buffer and sampler before the receiver comparison.
            ctx.Rasterizer.SetViewport(0,0,size,size);
            ctx.PixelShader.SetSampler(0,sampler);
            ctx.OutputMerger.SetRenderTargets(dsv,Array.Empty<RenderTargetView>());
            ctx.ClearDepthStencilView(dsv,DepthStencilClearFlags.Depth,0,0);
            Draw(far,opaque);Draw(near,cutout);
            ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);
            // Project the depth result onto a receiver at z=.5. A comparison sampler
            // in reverse Z must light the holes and shadow the solid mask texels.
            // This tests the GPU projection contract, not a complete Explorer CSM scene.
            using var depthSrv=new ShaderResourceView(device,depth,new ShaderResourceViewDescription{
                Format=Format.R32_Float,Dimension=ShaderResourceViewDimension.Texture2D,
                Texture2D=new ShaderResourceViewDescription.Texture2DResource{MipLevels=1}});
            var receiverCode=(byte[])compile.Invoke(null,new object[]{
                "Texture2D<float> Depth:register(t0);SamplerComparisonState C:register(s0);float4 Main(float4 p:SV_POSITION,float2 uv:TEXCOORD0):SV_Target{float v=Depth.SampleCmpLevelZero(C,uv,.5);return float4(v,v,v,1);}",
                "AlphaCutoutReceiverFixture","ps_4_0"});
            Assert.NotNull(receiverCode);
            using var receiver=new PixelShader(device,receiverCode);
            using var compare=new SamplerState(device,new SamplerStateDescription{
                Filter=Filter.ComparisonMinMagMipPoint,AddressU=TextureAddressMode.Clamp,AddressV=TextureAddressMode.Clamp,
                AddressW=TextureAddressMode.Clamp,ComparisonFunction=Comparison.GreaterEqual,MaximumLod=0,MaximumAnisotropy=1});
            var resultDesc=new Texture2DDescription{Width=size,Height=size,ArraySize=1,MipLevels=1,
                Format=Format.R8G8B8A8_UNorm,SampleDescription=new SampleDescription(1,0),
                BindFlags=BindFlags.RenderTarget,Usage=ResourceUsage.Default};
            using var result=new Texture2D(device,resultDesc);
            using var rtv=new RenderTargetView(device,result);
            resultDesc.BindFlags=BindFlags.None;resultDesc.Usage=ResourceUsage.Staging;resultDesc.CpuAccessFlags=CpuAccessFlags.Read;
            using var resultStage=new Texture2D(device,resultDesc);
            using var noDepth=new DepthStencilState(device,new DepthStencilStateDescription{
                IsDepthEnabled=false,DepthWriteMask=DepthWriteMask.Zero,DepthComparison=Comparison.Always});
            ctx.OutputMerger.SetDepthStencilState(noDepth);
            ctx.OutputMerger.SetRenderTargets(rtv);
            ctx.PixelShader.Set(receiver);ctx.PixelShader.SetShaderResource(0,depthSrv);ctx.PixelShader.SetSampler(0,compare);
            ctx.Draw(3,0);ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);
            ctx.PixelShader.SetShaderResource(0,null);ctx.CopyResource(result,resultStage);
            var pixels=new byte[size*size*4];
            var read=ctx.MapSubresource(resultStage,0,MapMode.Read,SharpDX.Direct3D11.MapFlags.None);
            for(int y=0;y<size;y++)Marshal.Copy(read.DataPointer+y*read.RowPitch,pixels,y*size*4,size*4);
            ctx.UnmapSubresource(resultStage,0);
            for(int i=0;i<size*size;i++){
                byte expected=values[i]>.5f?(byte)0:(byte)255;
                Assert.Equal(expected,pixels[i*4]);Assert.Equal(expected,pixels[i*4+1]);
                Assert.Equal(expected,pixels[i*4+2]);Assert.Equal((byte)255,pixels[i*4+3]);
            }
            System.Console.WriteLine($"REAL_MASK_PROJECTED_RECEIVER lit={holes} shadowed={solid} texels={values.Length} comparison=GreaterEqual");
        } finally {gpu.Unload();}
    }
}
