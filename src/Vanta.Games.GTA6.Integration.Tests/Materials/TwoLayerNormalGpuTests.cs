using System;
using System.Collections.Generic;
using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using Vanta.Core.Engine;
using Vanta.Core.Rendering;
using Vanta.Core.Shaders;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;
using SharpDX.DXGI;
using Xunit;
using Device = SharpDX.Direct3D11.Device;
using Buffer = SharpDX.Direct3D11.Buffer;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

/// <summary>Two-layer preview tested with an authored, independent constant-material fixture.</summary>
public class TwoLayerNormalGpuTests
{
    [Fact]
    public void Warp_BumpScaleAndFrameFallbackKeepUnitNormal_AndAlbedoUnchanged()
    {
        const string vertex = """
            cbuffer Fixture : register(b0) { float4 n; float4 t; float4 b; };
            struct Out {
                float4 pos : SV_POSITION; float3 n : NORMAL0;
                float4 tint : COLOR0; float4 control : COLOR1; float4 rawColor : COLOR2;
                float2 uv0 : TEXCOORD0; float2 uv1 : TEXCOORD1; float2 uv2 : TEXCOORD2;
                float4 tangent : TEXCOORD3; float3 bitangent : TEXCOORD4;
            };
            Out Main(uint id : SV_VertexID) {
                Out o; float2 p=id==0 ? float2(-1,-1) : id==1 ? float2(-1,3) : float2(3,-1);
                o.pos=float4(p,0,1); o.n=n.xyz; o.tint=1; o.control=float4(.5,0,0,0); o.rawColor=1;
                o.uv0=o.uv1=float2(.5,.5); o.uv2=0; o.tangent=t; o.bitangent=b.xyz;
                return o;
            }
            """;
        using var device=new Device(DriverType.Warp);
        var ctx=device.ImmediateContext;
        var compile=typeof(VantaTwoLayerShader).GetMethod("CompileSource",BindingFlags.NonPublic|BindingFlags.Static);
        using var vs=new VertexShader(device,(byte[])compile.Invoke(null,new object[]{vertex,"TwoLayerNormalFixtureVS","vs_4_0"}));
        using var ps=new PixelShader(device,VantaTwoLayerShader.Bytecode);
        using var sampler=new SamplerState(device,new SamplerStateDescription
        {
            Filter=Filter.MinMagMipPoint,AddressU=TextureAddressMode.Clamp,AddressV=TextureAddressMode.Clamp,
            AddressW=TextureAddressMode.Clamp,MaximumLod=0,ComparisonFunction=Comparison.Never,MaximumAnisotropy=1
        });
        using var raster=new RasterizerState(device,new RasterizerStateDescription
        {CullMode=CullMode.None,FillMode=FillMode.Solid,IsDepthClipEnabled=true});
        var desc=new Texture2DDescription
        {
            Width=4,Height=4,ArraySize=1,MipLevels=1,Format=Format.R32G32B32A32_Float,
            SampleDescription=new SampleDescription(1,0),BindFlags=BindFlags.RenderTarget,Usage=ResourceUsage.Default
        };
        using var albedoTarget=new Texture2D(device,desc);
        using var normalTarget=new Texture2D(device,desc);
        using var albedoView=new RenderTargetView(device,albedoTarget);
        using var normalView=new RenderTargetView(device,normalTarget);
        desc.BindFlags=BindFlags.None;desc.Usage=ResourceUsage.Staging;desc.CpuAccessFlags=CpuAccessFlags.Read;
        using var staging=new Texture2D(device,desc);
        var resources=new List<RenderableTexture>();
        void Bind(int slot, params float[] values)
        {
            var data=new byte[values.Length*4];
            System.Buffer.BlockCopy(values,0,data,0,data.Length);
            var tex=Texture.Create($"two-layer-fixture-{slot}",1,1,TextureFormat.R32G32B32A32F,data,false,TextureSamplerPreset.PointClamp);
            var gpu=new RenderableTexture();resources.Add(gpu);gpu.Init(tex);gpu.Load(device);
            Assert.NotNull(gpu.ShaderResourceView);
            ctx.PixelShader.SetShaderResource(slot,gpu.ShaderResourceView);
            ctx.PixelShader.SetSampler(slot,sampler);
        }
        try
        {
            ctx.Rasterizer.State=raster;ctx.Rasterizer.SetViewport(0,0,4,4);
            ctx.InputAssembler.PrimitiveTopology=PrimitiveTopology.TriangleList;
            ctx.VertexShader.Set(vs);ctx.PixelShader.Set(ps);
            Bind(0,.2f,.3f,.4f,1);
            Bind(6,.6f,.7f,.8f,1);
            Bind(3,0,0,0,0);
            Bind(1,.5f,1,0,1);
            Vector4 Read(Texture2D rt)
            {
                ctx.CopyResource(rt,staging);
                var m=ctx.MapSubresource(staging,0,MapMode.Read,SharpDX.Direct3D11.MapFlags.None);
                var value=new float[4];Marshal.Copy(m.DataPointer,value,0,4);
                ctx.UnmapSubresource(staging,0);
                return new Vector4(value[0],value[1],value[2],value[3]);
            }
            (Vector4 albedo,Vector4 normal) Draw(uint status,float scale,Vector3 geo,Vector3 tangent,Vector3 bitangent)
            {
                var words=new uint[56];words[0]=status;
                words[11]=BitConverter.SingleToUInt32Bits(scale);
                words[16]=BitConverter.SingleToUInt32Bits(1);
                words[17]=BitConverter.SingleToUInt32Bits(1);
                var vals=new[]{geo.X,geo.Y,geo.Z,0,tangent.X,tangent.Y,tangent.Z,1,
                    bitangent.X,bitangent.Y,bitangent.Z,0};
                using var mesh=Buffer.Create(device,BindFlags.ConstantBuffer,words);
                using var fx=Buffer.Create(device,BindFlags.ConstantBuffer,vals);
                ctx.VertexShader.SetConstantBuffer(0,fx);
                ctx.PixelShader.SetConstantBuffer(4,mesh);
                ctx.OutputMerger.SetRenderTargets((DepthStencilView)null,new[]{albedoView,normalView});
                ctx.Draw(3,0);
                ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);
                return (Read(albedoTarget),Read(normalTarget));
            }
            const uint bump=2;
            var flat=new Vector4(.5f,.5f,1,1);
            var colour=new Vector4(.4f,.5f,.6f,1);
            bool Near(Vector4 a,Vector4 b)=>Vector4.Distance(a,b)<1e-5f;
            var disabled=Draw(0,1,Vector3.UnitZ,Vector3.UnitX,Vector3.UnitY);
            var zeroScale=Draw(bump,0,Vector3.UnitZ,Vector3.UnitX,Vector3.UnitY);
            var collapsed=Draw(bump,1,Vector3.UnitZ,Vector3.Zero,Vector3.Zero);
            var collinear=Draw(bump,1,Vector3.UnitZ,Vector3.UnitX,Vector3.UnitX);
            var zeroGeo=Draw(0,1,Vector3.Zero,Vector3.UnitX,Vector3.UnitY);
            var skewed=Draw(bump,1,Vector3.UnitZ,Vector3.UnitX,new Vector3(.8f,.6f,0));
            var mirrored=Draw(bump,1,Vector3.UnitZ,Vector3.UnitX,new Vector3(.8f,-.6f,0));
            var valid=Draw(bump,1,Vector3.UnitZ,Vector3.UnitX,Vector3.UnitY);
            System.Console.WriteLine($"TWO-LAYER WARP albedo={disabled.albedo}; normals disabled={disabled.normal}, zeroScale={zeroScale.normal}, collapsed={collapsed.normal}, collinear={collinear.normal}, zeroGeo={zeroGeo.normal}, skewed={skewed.normal}, mirrored={mirrored.normal}, valid={valid.normal}");
            foreach(var pair in new[]{disabled,zeroScale,collapsed,collinear,zeroGeo,skewed,mirrored,valid})
                Assert.True(Near(colour,pair.albedo));
            foreach(var pair in new[]{disabled,zeroScale,collapsed,collinear,zeroGeo})
                Assert.True(Near(flat,pair.normal),$"Expected geometric fallback; got {pair.normal}");
            Assert.True(Near(new Vector4(.5f,1,.5f,1),skewed.normal));
            Assert.True(Near(new Vector4(.5f,0,.5f,1),mirrored.normal));
            Assert.Equal(valid.normal,skewed.normal);
        }
        finally{ctx.ClearState();foreach(var r in resources)r.Unload();}
    }
}
