using System;
using System.Reflection;
using System.Runtime.InteropServices;
using Vanta.Core.Shaders;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;
using SharpDX.DXGI;
using SharpDX.Mathematics.Interop;
using Xunit;
using Xunit.Abstractions;
using Device = SharpDX.Direct3D11.Device;
using Buffer = SharpDX.Direct3D11.Buffer;
using Vector3 = System.Numerics.Vector3;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

/// <summary>Original constant normal-map and tangent basis fixtures; no archive or game materials.</summary>
public class StandardDirtNormalFrameGpuTests
{
    private readonly ITestOutputHelper output;
    public StandardDirtNormalFrameGpuTests(ITestOutputHelper output) => this.output = output;

    [Theory]
    [InlineData("zero-strength-horizon")]
    [InlineData("skewed-frame")]
    [InlineData("mirrored-frame")]
    [InlineData("missing-tangent")]
    [InlineData("degenerate-frame")]
    [InlineData("degenerate-normal")]
    [InlineData("valid-frame")]
    public void Warp_EncodesUnitNormalsWithConservativeFrameFallback(string test)
    {
        const string vsSource = """
            cbuffer Frame : register(b0) { float4 N; float4 T; float4 B; };
            struct Out {
                float4 pos : SV_POSITION;
                float3 n : NORMAL0;
                float4 tint : COLOR0;
                float4 control : COLOR1;
                float4 rawColor : COLOR2;
                float2 uv0 : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
                float2 uv2 : TEXCOORD2;
                float4 tangent : TEXCOORD3;
                float3 bitangent : TEXCOORD4;
                float4 extra : TEXCOORD5;
            };
            Out Main(uint id : SV_VertexID) {
                Out o;
                float2 p=id == 0 ? float2(-1,-1) : id == 1 ? float2(-1,3) : float2(3,-1);
                o.pos=float4(p,0,1); o.n=N.xyz; o.tint=1; o.control=1; o.rawColor=1;
                o.uv0=o.uv1=o.uv2=float2(0.5,0.5); o.tangent=T; o.bitangent=B.xyz; o.extra=0;
                return o;
            }
            """;
        Vector3 n = Vector3.UnitZ, t = Vector3.UnitX, b = Vector3.UnitY;
        float handedness=1, x=.6f, y=.4f, bump=1;
        uint status=3;
        Vector3 expected = new(x,y,MathF.Sqrt(1-x*x-y*y));
        switch (test)
        {
            case "zero-strength-horizon":
                x = y = 1; bump = 0; expected = n;
                break;
            case "skewed-frame":
                t = new Vector3(1,0,2); b = new Vector3(.6f,1,3);
                break;
            case "mirrored-frame":
                t = new Vector3(1,0,2); b = new Vector3(.6f,-1,3); handedness=-1;
                expected.Y = -expected.Y;
                break;
            case "missing-tangent":
                t = n; handedness=-1; b = -Vector3.UnitY; expected.Y = -expected.Y;
                break;
            case "degenerate-frame":
                t = n; b = Vector3.Zero; expected=n;
                break;
            case "degenerate-normal":
                n = Vector3.Zero; status = 1; expected=Vector3.UnitZ;
                break;
        }
        var compiler = typeof(VantaTwoLayerShader).GetMethod("CompileSource", BindingFlags.Static | BindingFlags.NonPublic);
        var vsCode = (byte[])compiler.Invoke(null, new object[] { vsSource, "StandardDirtNormalFrameVS", "vs_4_0" });
        Assert.NotNull(vsCode);
        using var device=new Device(DriverType.Warp);
        var ctx=device.ImmediateContext;
        using var vs=new VertexShader(device,vsCode);
        using var ps=new PixelShader(device,VantaStandardDirtShader.Bytecode);
        var desc=new Texture2DDescription {
            Width=4,Height=4,ArraySize=1,MipLevels=1,Format=Format.R32G32B32A32_Float,
            SampleDescription=new SampleDescription(1,0), BindFlags=BindFlags.RenderTarget|BindFlags.ShaderResource,
            Usage=ResourceUsage.Default};
        using var colour=new Texture2D(device,desc); using var colourRtv=new RenderTargetView(device,colour);
        using var normals=new Texture2D(device,desc); using var normalRtv=new RenderTargetView(device,normals);
        using var normalMap=new Texture2D(device,desc); using var normalMapRtv=new RenderTargetView(device,normalMap);
        using var normalMapSrv=new ShaderResourceView(device,normalMap);
        using var albedo=new Texture2D(device,desc); using var albedoRtv=new RenderTargetView(device,albedo);
        using var albedoSrv=new ShaderResourceView(device,albedo);
        ctx.ClearRenderTargetView(normalMapRtv,new RawColor4(x*.5f+.5f,y*.5f+.5f,0,1));
        ctx.ClearRenderTargetView(albedoRtv,new RawColor4(.2f,.4f,.6f,1));
        desc.BindFlags=BindFlags.None; desc.Usage=ResourceUsage.Staging; desc.CpuAccessFlags=CpuAccessFlags.Read;
        using var staging=new Texture2D(device,desc);
        using var raster=new RasterizerState(device,new RasterizerStateDescription{
            CullMode=CullMode.None,FillMode=FillMode.Solid,IsDepthClipEnabled=true});
        using var sampler=new SamplerState(device,new SamplerStateDescription{
            Filter=Filter.MinMagMipPoint,AddressU=TextureAddressMode.Clamp,AddressV=TextureAddressMode.Clamp,
            AddressW=TextureAddressMode.Clamp,ComparisonFunction=Comparison.Never,MaximumLod=float.MaxValue,MaximumAnisotropy=1});
        var frameWords=new float[]{n.X,n.Y,n.Z,0,t.X,t.Y,t.Z,handedness,b.X,b.Y,b.Z,0};
        using var frame=Buffer.Create(device,BindFlags.ConstantBuffer,frameWords);
        var meshWords=new uint[56];meshWords[0]=status;meshWords[11]=BitConverter.SingleToUInt32Bits(bump);
        using var mesh=Buffer.Create(device,BindFlags.ConstantBuffer,meshWords);
        ctx.Rasterizer.State=raster;ctx.Rasterizer.SetViewport(0,0,4,4);
        ctx.InputAssembler.PrimitiveTopology=PrimitiveTopology.TriangleList;
        ctx.VertexShader.Set(vs);ctx.VertexShader.SetConstantBuffer(0,frame);
        ctx.PixelShader.Set(ps);ctx.PixelShader.SetConstantBuffer(4,mesh);
        ctx.PixelShader.SetShaderResources(0,albedoSrv,normalMapSrv);
        ctx.PixelShader.SetSampler(0,sampler);ctx.PixelShader.SetSampler(1,sampler);
        ctx.OutputMerger.SetRenderTargets((DepthStencilView)null,new[]{colourRtv,normalRtv});
        ctx.Draw(3,0);
        ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);
        ctx.CopyResource(normals,staging);
        var mapped=ctx.MapSubresource(staging,0,MapMode.Read,SharpDX.Direct3D11.MapFlags.None);
        var sample=new float[4];
        Marshal.Copy(mapped.DataPointer+2*mapped.RowPitch+32,sample,0,4);
        ctx.UnmapSubresource(staging,0);ctx.ClearState();
        var actual=new Vector3(sample[0],sample[1],sample[2])*2-Vector3.One;
        output.WriteLine($"{test}: expected={expected}; actual={actual}; length={actual.Length():F6}; normal-buffer={string.Join(",",sample)}");
        Assert.InRange(Vector3.Distance(expected,actual),0,0.0005f);
        Assert.InRange(actual.Length(),.9995f,1.0005f);
        Assert.Equal(1f,sample[3]);
    }
}
