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

public class AlphaCutoutClipGpuTests
{
    [Fact]
    public void ClipRoutingRejectsInstancedSkinAndShadowPasses()
    {
        var view = new RenderableSceneView { Params = new SceneViewParams { Type=SceneViewType.Texture, Shading=SceneViewShading.Deferred, SampleCount=1 } };
        var mesh = new RenderableMesh { Mesh=new Mesh { PreviewSingleSampleCutoutClip=true }, TextureCount=5 };
        var inst = new RenderableMeshInst { Mesh=mesh };
        Assert.True(DefaultShader.UsesSingleSampleCutoutClip(view, ref inst,1));
        Assert.False(DefaultShader.UsesSingleSampleCutoutClip(view, ref inst,4));
        view.Params.Shading=SceneViewShading.Forward;
        Assert.True(DefaultShader.UsesSingleSampleCutoutClip(view, ref inst,1));
        view.Params.Shading=SceneViewShading.DepthOnly;
        Assert.False(DefaultShader.UsesSingleSampleCutoutClip(view, ref inst,1));
        view.Params.Shading=SceneViewShading.Forward;
        mesh.IsSkin=true;
        Assert.False(DefaultShader.UsesSingleSampleCutoutClip(view, ref inst,1));
        mesh.IsSkin=false;
        mesh.Model=new RenderableModel { Batch=new RenderableBatch() };
        Assert.False(DefaultShader.UsesSingleSampleCutoutClip(view, ref inst,1));
        mesh.Model=null;
        mesh.TextureCount=6;
        Assert.False(DefaultShader.UsesSingleSampleCutoutClip(view, ref inst,1));
        mesh.TextureCount=5;
        mesh.Mesh.PreviewSingleSampleCutoutClip=false;
        Assert.False(DefaultShader.UsesSingleSampleCutoutClip(view, ref inst,1));
    }

    [SkippableTheory]
    [InlineData("ttdb_props_1_3",0xC7645DF8D09CC7C9UL)]
    [InlineData("ttdb_maps_2_7",0xDB6157B258193CE2UL)]
    [InlineData("ttdb_props_3_3",0xD4E670685E794A97UL)]
    [InlineData("ttdb_props_0_3",0x88BDCA8CBBD358A8UL)]
    [InlineData("ttdb_maps_5_7",0xB20AB44C90329495UL)]
    public void RealAlpha_ColorCoverageDepthAndProjectedReceiver(string store,ulong hash)
    {
        TestEnv.RequireGame();
        var arc=TestEnv.OpenArchive(TestEnv.FindTtpf(store));
        var entry=Assert.Single(arc.AllEntries.OfType<Rpf9FileEntry>(),x=>x.TextureInfo?.Hash64==hash);
        var texture=DDSIO.GetTexture(arc.ExtractEtpfTextureWithMips(entry));
        const int size=128;
        using var device=new Device(DriverType.Warp);
        var ctx=device.ImmediateContext;
        var compiler=typeof(VantaTwoLayerShader).GetMethod("CompileSource",BindingFlags.NonPublic|BindingFlags.Static);
        byte[] Compile(string src,string profile)=>(byte[])compiler.Invoke(null,new object[]{src,"CutoutClipFixture",profile});
        // Exact original base VS-to-PS register packing, with controlled orthographic camera.
        const string vertex="""
        cbuffer P:register(b0){float z;}
        struct O {float4 p:SV_POSITION;float3 n:NORMAL0;float4 c:COLOR0;float2 uv:TEXCOORD0;
        float4 t:TEXCOORD1;float3 b:TEXCOORD2;float4 d:TEXCOORD3;float4 w:TEXCOORD4;};
        O Main(uint id:SV_VertexID){O o;float2 uv=float2(id==2?2:0,id==1?2:0);
        o.p=float4(uv.x*2-1,1-uv.y*2,z,1);o.n=float3(0,0,1);o.c=float4(.8,.6,.4,1);
        o.uv=uv;o.t=float4(1,0,0,1);o.b=float3(0,1,0);o.d=float4(0,0,1,1);
        o.w=float4(uv,1,1);return o;}
        """;
        using var vs=new VertexShader(device,Compile(vertex,"vs_4_0"));
        using var uvVs=new VertexShader(device,Compile("cbuffer P:register(b0){float z;} struct O{float4 p:SV_POSITION;float2 uv:TEXCOORD0;}; O Main(uint id:SV_VertexID){O o;o.uv=float2(id==2?2:0,id==1?2:0);o.p=float4(o.uv.x*2-1,1-o.uv.y*2,z,1);return o;}","vs_4_0"));
        using var sample=new PixelShader(device,Compile("Texture2D A:register(t0);SamplerState S:register(s0);float4 Main(float4 p:SV_POSITION,float2 uv:TEXCOORD0):SV_Target{return A.SampleLevel(S,uv,0);}","ps_4_0"));
        using var shadow=new PixelShader(device,CoreShaders.GetCode<ShaderCodePS>("DefaultPSS").Bytecode);
        using var receiver=new PixelShader(device,Compile("Texture2D<float> D:register(t0);SamplerComparisonState S:register(s0);float4 Main(float4 p:SV_POSITION,float2 uv:TEXCOORD0):SV_Target{float v=D.SampleCmpLevelZero(S,uv+float2(.125,0),.5);return float4(.2+.6*v,.3+.5*v,.4+.4*v,1);}","ps_4_0"));
        var gpu=new RenderableTexture();gpu.Init(texture);gpu.Load(device);
        Assert.NotNull(gpu.ShaderResourceView);
        try{
            using var sampler=new SamplerState(device,new SamplerStateDescription{Filter=Filter.MinMagMipPoint,AddressU=TextureAddressMode.Clamp,AddressV=TextureAddressMode.Clamp,AddressW=TextureAddressMode.Clamp,MaximumLod=0,ComparisonFunction=Comparison.Never,MaximumAnisotropy=1});
            using var cmp=new SamplerState(device,new SamplerStateDescription{Filter=Filter.ComparisonMinMagMipPoint,AddressU=TextureAddressMode.Clamp,AddressV=TextureAddressMode.Clamp,AddressW=TextureAddressMode.Clamp,MaximumLod=0,ComparisonFunction=Comparison.GreaterEqual,MaximumAnisotropy=1});
            using var raster=new RasterizerState(device,new RasterizerStateDescription{CullMode=CullMode.None,FillMode=FillMode.Solid,IsDepthClipEnabled=true});
            using var depthState=new DepthStencilState(device,new DepthStencilStateDescription{IsDepthEnabled=true,DepthWriteMask=DepthWriteMask.All,DepthComparison=Comparison.GreaterEqual});
            var dd=new Texture2DDescription{Width=size,Height=size,ArraySize=1,MipLevels=1,Format=Format.R32_Typeless,SampleDescription=new SampleDescription(1,0),BindFlags=BindFlags.DepthStencil|BindFlags.ShaderResource,Usage=ResourceUsage.Default};
            using var lightDepth=new Texture2D(device,dd);using var depth=new Texture2D(device,dd);
            var dv=new DepthStencilViewDescription{Format=Format.D32_Float,Dimension=DepthStencilViewDimension.Texture2D};
            using var lightDsv=new DepthStencilView(device,lightDepth,dv);using var dsv=new DepthStencilView(device,depth,dv);
            using var lightSrv=new ShaderResourceView(device,lightDepth,new ShaderResourceViewDescription{Format=Format.R32_Float,Dimension=ShaderResourceViewDimension.Texture2D,Texture2D=new ShaderResourceViewDescription.Texture2DResource{MipLevels=1}});
            dd.BindFlags=BindFlags.None;dd.Usage=ResourceUsage.Staging;dd.CpuAccessFlags=CpuAccessFlags.Read;
            using var depthStage=new Texture2D(device,dd);
            var cd=new Texture2DDescription{Width=size,Height=size,ArraySize=1,MipLevels=1,Format=Format.R8G8B8A8_UNorm,SampleDescription=new SampleDescription(1,0),BindFlags=BindFlags.RenderTarget,Usage=ResourceUsage.Default};
            var targets=Enumerable.Range(0,4).Select(_=>new Texture2D(device,cd)).ToArray();
            var views=targets.Select(x=>new RenderTargetView(device,x)).ToArray();
            cd.BindFlags=BindFlags.None;cd.Usage=ResourceUsage.Staging;cd.CpuAccessFlags=CpuAccessFlags.Read;
            using var colorStage=new Texture2D(device,cd);
            byte[] ReadColor(){ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);ctx.CopyResource(targets[0],colorStage);var m=ctx.MapSubresource(colorStage,0,MapMode.Read,SharpDX.Direct3D11.MapFlags.None);var p=new byte[size*size*4];for(int y=0;y<size;y++)Marshal.Copy(m.DataPointer+y*m.RowPitch,p,y*size*4,size*4);ctx.UnmapSubresource(colorStage,0);return p;}
            float[] ReadDepth(Texture2D source){ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);ctx.CopyResource(source,depthStage);var m=ctx.MapSubresource(depthStage,0,MapMode.Read,SharpDX.Direct3D11.MapFlags.None);var p=new float[size*size];for(int y=0;y<size;y++)Marshal.Copy(m.DataPointer+y*m.RowPitch,p,y*size,size);ctx.UnmapSubresource(depthStage,0);return p;}
            var words=new uint[56];words[0]=1;words[8]=1;words[9]=1;words[12]=BitConverter.SingleToUInt32Bits(1f);words[13]=BitConverter.SingleToUInt32Bits(.25f);words[15]=BitConverter.SingleToUInt32Bits(1f);
            for(int i=24;i<32;i++)words[i]=BitConverter.SingleToUInt32Bits(1f);
            using var mesh=Buffer.Create(device,BindFlags.ConstantBuffer,words);
            using var inst=Buffer.Create(device,BindFlags.ConstantBuffer,new uint[92]);
            var scene=new float[52];scene[10]=1;scene[12]=scene[13]=scene[14]=.7f;for(int k=16;k<36;k++)scene[k]=.3f;scene[36]=scene[41]=scene[46]=1;
            using var lights=Buffer.Create(device,BindFlags.ConstantBuffer,scene);
            using var shadowVars=Buffer.Create(device,BindFlags.ConstantBuffer,new uint[148]);
            using var far=Buffer.Create(device,BindFlags.ConstantBuffer,new[]{.5f,0,0,0});
            using var near=Buffer.Create(device,BindFlags.ConstantBuffer,new[]{.75f,0,0,0});
            ctx.Rasterizer.State=raster;ctx.Rasterizer.SetViewport(0,0,size,size);
            ctx.OutputMerger.SetDepthStencilState(depthState);
            ctx.InputAssembler.PrimitiveTopology=PrimitiveTopology.TriangleList;
            ctx.VertexShader.Set(vs);ctx.PixelShader.SetConstantBuffer(0,inst);ctx.PixelShader.SetConstantBuffer(3,lights);ctx.PixelShader.SetConstantBuffer(4,mesh);ctx.PixelShader.SetConstantBuffer(5,shadowVars);
            void Draw(PixelShader ps,Buffer z,ShaderResourceView tex,SamplerState ss){ctx.VertexShader.Set(ps==sample||ps==shadow||ps==receiver?uvVs:vs);ctx.VertexShader.SetConstantBuffer(0,z);ctx.PixelShader.Set(ps);ctx.PixelShader.SetShaderResource(0,tex);ctx.PixelShader.SetSampler(0,ss);ctx.Draw(3,0);ctx.PixelShader.SetShaderResource(0,null);}
            ctx.OutputMerger.SetRenderTargets(dsv,views[0]);ctx.ClearDepthStencilView(dsv,DepthStencilClearFlags.Depth,0,0);
            Draw(sample,near,gpu.ShaderResourceView,sampler);var sampled=ReadColor();
            ctx.OutputMerger.SetRenderTargets(lightDsv,Array.Empty<RenderTargetView>());ctx.ClearDepthStencilView(lightDsv,DepthStencilClearFlags.Depth,0,0);
            Draw(shadow,near,gpu.ShaderResourceView,sampler);var shadowDepth=ReadDepth(lightDepth);
            int shadowed=0;for(int i=0;i<shadowDepth.Length;i++){Assert.Equal(sampled[i*4+3]>=64?.75f:0f,shadowDepth[i],5);if(shadowDepth[i]>0)shadowed++;}
            void Receiver(){ctx.OutputMerger.SetRenderTargets(dsv,views);ctx.ClearDepthStencilView(dsv,DepthStencilClearFlags.Depth,0,0);foreach(var v in views)ctx.ClearRenderTargetView(v,new SharpDX.Mathematics.Interop.RawColor4(0,0,0,0));Draw(receiver,far,lightSrv,cmp);}
            Receiver();var background=ReadColor();int receiverLit=0,receiverShadow=0;
            for(int y=0;y<size;y++)for(int x=0;x<size;x++){int i=y*size+x;bool occluded=shadowDepth[y*size+Math.Min(x+16,size-1)]>.5f;Assert.InRange(background[i*4],occluded?50:203,occluded?52:205);if(occluded)receiverShadow++;else receiverLit++;}
            foreach(bool forward in new[]{false,true}){
                using var original=new PixelShader(device,CoreShaders.GetCode<ShaderCodePS>(forward?"DefaultPSF":"DefaultPSD").Bytecode);
                using var clipped=new PixelShader(device,DefaultShader.ReadCutoutClipBytecode(forward?"VantaCutoutClipForward":"VantaCutoutClipDeferred"));
                Receiver();Draw(original,near,gpu.ShaderResourceView,sampler);var old=ReadColor();
                Receiver();Draw(clipped,near,gpu.ShaderResourceView,sampler);var result=ReadColor();var z=ReadDepth(depth);
                int covered=0,holes=0,changed=0,shadowThrough=0;
                for(int i=0;i<z.Length;i++){
                    bool pass=sampled[i*4+3]>=64;Assert.Equal(pass?.75f:.5f,z[i],5);
                    if(pass){covered++;Assert.True(old.AsSpan(i*4,4).SequenceEqual(result.AsSpan(i*4,4)));}
                    else{holes++;Assert.True(background.AsSpan(i*4,4).SequenceEqual(result.AsSpan(i*4,4)));if(background[i*4]<100)shadowThrough++;}
                    if(!old.AsSpan(i*4,4).SequenceEqual(result.AsSpan(i*4,4)))changed++;
                }
                Assert.True(covered>0);Assert.True(holes>0);
                System.Console.WriteLine($"CLIP_SCENE {hash:X16} forward={forward} solid={covered} holes={holes} changed={changed} projectedShadow={receiverShadow} lit={receiverLit} shadowThroughHoles={shadowThrough}");
            }
            foreach(var v in views)v.Dispose();foreach(var t in targets)t.Dispose();
        }finally{ctx.ClearState();gpu.Unload();}
    }
}
