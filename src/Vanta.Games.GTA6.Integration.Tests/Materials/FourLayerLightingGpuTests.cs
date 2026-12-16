using System;
using System.Collections.Generic;
using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using Vanta.Core.Engine;
using Vanta.Core.Rendering;
using Vanta.Core.Shaders;
using Vanta.Games.GTA6.Integration.Materials;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;
using SharpDX.DXGI;
using Xunit;
using Device = SharpDX.Direct3D11.Device;
using Buffer = SharpDX.Direct3D11.Buffer;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

/// <summary>Original synthetic four-layer terrain material fixtures; no archive or game data.</summary>
public class FourLayerLightingGpuTests
{
    [Fact]
    public void HeightWeightsConserveEnergyAtEqualAndMixedTransitions()
    {
        var cases = new[]
        {
            (new Vector4(.5f,.5f,0,0), new Vector4(.65f), Vector4.One, new Vector4(.2f)),
            (new Vector4(.4f,.3f,.2f,.1f), new Vector4(.7f,.4f,.8f,.2f), new Vector4(1,0,1,0), new Vector4(.2f,.4f,.7f,.5f)),
            (new Vector4(.25f), new Vector4(.2f,.9f,.5f,.1f), Vector4.One, new Vector4(.6f)),
        };
        foreach(var (w,h,enabled,softness) in cases)
        {
            var blend = new FourLayerHeightBlend(Vector4.Zero, Vector4.One, softness, enabled);
            var result = blend.ApplyNear(w,h);
            Assert.All(new[]{result.X,result.Y,result.Z,result.W}, x => Assert.InRange(x,0,1));
            Assert.InRange(Vector4.Dot(result, Vector4.One),.999999f,1.000001f);
            System.Console.WriteLine($"HEIGHT {w}: sum={Vector4.Dot(result,Vector4.One):F8}, weights={result}");
        }
    }

    [Fact]
    public void Warp_HeightAndNormalTransitionsKeepFiniteUnitLengthAndBrightness()
    {
        const string vertex = """
            cbuffer Fixture : register(b0) {
                float4 control; float4 n; float4 t; float4 b;
            };
            struct Out {
                float4 pos : SV_POSITION; float3 n : NORMAL0;
                float4 tint : COLOR0; float4 control : COLOR1; float4 rawColor : COLOR2;
                float2 uv0 : TEXCOORD0; float2 uv1 : TEXCOORD1; float2 uv2 : TEXCOORD2;
                float4 tangent : TEXCOORD3; float3 bitangent : TEXCOORD4;
            };
            Out Main(uint id : SV_VertexID) {
                Out o; float2 p=id==0 ? float2(-1,-1) : id==1 ? float2(-1,3) : float2(3,-1);
                o.pos=float4(p,0,1); o.n=n.xyz; o.tint=1; o.control=control; o.rawColor=1;
                o.uv0=o.uv1=float2(.5,.5); o.uv2=0; o.tangent=t; o.bitangent=b.xyz;
                return o;
            }
            """;
        using var device = new Device(DriverType.Warp);
        var ctx = device.ImmediateContext;
        var compiler = typeof(VantaTwoLayerShader).GetMethod("CompileSource",BindingFlags.Static|BindingFlags.NonPublic);
        using var vs = new VertexShader(device,(byte[])compiler.Invoke(null,new object[]{vertex,"TerrainFixtureVS","vs_4_0"}));
        using var ps = new PixelShader(device,VantaFourLayerShader.Bytecode);
        using var sampler = new SamplerState(device,new SamplerStateDescription
        {
            Filter=Filter.MinMagMipPoint,AddressU=TextureAddressMode.Clamp,AddressV=TextureAddressMode.Clamp,
            AddressW=TextureAddressMode.Clamp,MaximumLod=0,ComparisonFunction=Comparison.Never,MaximumAnisotropy=1
        });
        using var raster = new RasterizerState(device,new RasterizerStateDescription
        {CullMode=CullMode.None,FillMode=FillMode.Solid,IsDepthClipEnabled=true});
        var desc = new Texture2DDescription
        {
            Width=4,Height=4,ArraySize=1,MipLevels=1,Format=Format.R32G32B32A32_Float,
            SampleDescription=new SampleDescription(1,0),BindFlags=BindFlags.RenderTarget,Usage=ResourceUsage.Default
        };
        using var albedoTarget = new Texture2D(device,desc);
        using var normalTarget = new Texture2D(device,desc);
        using var albedoRtv = new RenderTargetView(device,albedoTarget);
        using var normalRtv = new RenderTargetView(device,normalTarget);
        desc.BindFlags=BindFlags.None; desc.Usage=ResourceUsage.Staging; desc.CpuAccessFlags=CpuAccessFlags.Read;
        using var staging = new Texture2D(device,desc);
        var resources = new List<RenderableTexture>();
        void Bind(int slot, params float[] values)
        {
            var pixels = new byte[values.Length*4];
            System.Buffer.BlockCopy(values,0,pixels,0,pixels.Length);
            var texture = Texture.Create($"terrain-fixture-{slot}", (ushort)(values.Length/4),1,
                TextureFormat.R32G32B32A32F,pixels,false,TextureSamplerPreset.PointClamp);
            var gpu = new RenderableTexture(); resources.Add(gpu); gpu.Init(texture); gpu.Load(device);
            Assert.NotNull(gpu.ShaderResourceView);
            ctx.PixelShader.SetShaderResource(slot,gpu.ShaderResourceView);
        }
        try
        {
            ctx.Rasterizer.State=raster; ctx.Rasterizer.SetViewport(0,0,4,4);
            ctx.InputAssembler.PrimitiveTopology=PrimitiveTopology.TriangleList;
            ctx.VertexShader.Set(vs); ctx.PixelShader.Set(ps);
            for(int slot=0;slot<16;slot++)ctx.PixelShader.SetSampler(slot,sampler);
            foreach(int slot in new[]{0,6,7,8})Bind(slot,.4f,.5f,.6f,1);
            foreach(int slot in new[]{1,2,4,5})Bind(slot,.5f,.5f,.65f,1);
            Bind(3,.5f,.5f,0,1);
            Bind(9,1,.5f,0,1); Bind(10,0,.5f,0,1); Bind(11,.5f,1,0,1);
            Bind(13,0,0,0,0,1,1,1,1,.2f,.2f,.2f,.2f,1,1,1,1);
            Vector4 Read(Texture2D rt)
            {
                ctx.CopyResource(rt,staging);
                var map=ctx.MapSubresource(staging,0,MapMode.Read,SharpDX.Direct3D11.MapFlags.None);
                var pixel=new float[4]; Marshal.Copy(map.DataPointer,pixel,0,4);
                ctx.UnmapSubresource(staging,0);
                return new Vector4(pixel[0],pixel[1],pixel[2],pixel[3]);
            }
            (Vector4 albedo,Vector4 normal) Draw(uint status,Vector4 control,Vector3 geo,Vector3 tangent,Vector3 bitangent)
            {
                var words=new uint[56]; words[0]=status;
                foreach(int i in new[]{16,17,24,25,28,29,30,31})words[i]=BitConverter.SingleToUInt32Bits(1f);
                var vars=new[]{control.X,control.Y,control.Z,control.W,
                    geo.X,geo.Y,geo.Z,0,tangent.X,tangent.Y,tangent.Z,1,
                    bitangent.X,bitangent.Y,bitangent.Z,0};
                using var mesh=Buffer.Create(device,BindFlags.ConstantBuffer,words);
                using var fx=Buffer.Create(device,BindFlags.ConstantBuffer,vars);
                ctx.VertexShader.SetConstantBuffer(0,fx);
                ctx.PixelShader.SetConstantBuffer(4,mesh);
                ctx.OutputMerger.SetRenderTargets((DepthStencilView)null,new[]{albedoRtv,normalRtv});
                ctx.Draw(3,0);
                ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);
                return (Read(albedoTarget),Read(normalTarget));
            }
            bool Near(Vector4 a,Vector4 b)=>Vector4.Distance(a,b)<1e-5f;
            const uint height=0x1F000;
            var control=new Vector4(.5f,.5f,0,1);
            var albedo=Draw(0,control,Vector3.UnitZ,Vector3.UnitX,Vector3.UnitY).albedo;
            var blended=Draw(height,control,Vector3.UnitZ,Vector3.UnitX,Vector3.UnitY).albedo;
            var flat=new Vector4(.5f,.5f,1,1);
            var cancelled=Draw(256|512,control,Vector3.UnitZ,Vector3.UnitX,Vector3.UnitY).normal;
            var degenerate=Draw(256,new Vector4(1,0,0,1),Vector3.UnitZ,Vector3.Zero,Vector3.Zero).normal;
            var collinear=Draw(256,new Vector4(1,0,0,1),Vector3.UnitZ,Vector3.UnitX,Vector3.UnitX).normal;
            var zeroGeo=Draw(0,control,Vector3.Zero,Vector3.UnitX,Vector3.UnitY).normal;
            var valid=Draw(256,new Vector4(1,0,0,1),Vector3.UnitZ,Vector3.UnitX,Vector3.UnitY).normal;
            var skewed=Draw(1024,new Vector4(0,0,1,1),Vector3.UnitZ,Vector3.UnitX,new Vector3(.8f,.6f,0)).normal;
            var mirrored=Draw(1024,new Vector4(0,0,1,1),Vector3.UnitZ,Vector3.UnitX,new Vector3(.8f,-.6f,0)).normal;
            System.Console.WriteLine($"WARP albedo {albedo} / height {blended}; normals cancelled={cancelled}, degenerate={degenerate}, collinear={collinear}, zeroGeo={zeroGeo}, valid={valid}, skewed={skewed}, mirrored={mirrored}");
            Assert.True(Near(albedo,new Vector4(.4f,.5f,.6f,1)));
            Assert.True(Near(albedo,blended),$"Height changed constant material brightness: {albedo} -> {blended}");
            Assert.True(Near(flat,cancelled));
            Assert.True(Near(flat,degenerate));
            Assert.True(Near(flat,collinear));
            Assert.True(Near(flat,zeroGeo));
            Assert.True(Near(new Vector4(1,.5f,.5f,1),valid));
            Assert.True(Near(new Vector4(.5f,1,.5f,1),skewed));
            Assert.True(Near(new Vector4(.5f,0,.5f,1),mirrored));
        }
        finally { ctx.ClearState(); foreach(var r in resources)r.Unload(); }
    }
}
