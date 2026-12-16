using System;
using System.Reflection;
using System.Runtime.InteropServices;
using Vanta.Core.Engine;
using Vanta.Core.Rendering;
using Vanta.Core.Shaders;
using SharpDX;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;
using SharpDX.DXGI;
using Xunit;
using Device = SharpDX.Direct3D11.Device;
using Buffer = SharpDX.Direct3D11.Buffer;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class StandardDirtGpuTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Warp_DrawUsesIndependentUvAndSecondaryStatus(bool nativeVertexShader)
    {
        // Synthetic VS isolates the new PS from the existing renderer and camera.
        const string vsSource = """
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
                float2 p = id == 0 ? float2(-1,-1) : id == 1 ? float2(-1,3) : float2(3,-1);
                o.pos=float4(p,0,1); o.n=float3(0,0,1); o.tint=1;
                o.uv0=float2(0.25,0.5); o.uv1=float2(0.75,0.5);
                o.tangent=float4(1,0,0,1); o.bitangent=float3(0,1,0);
                o.control=1; o.rawColor=1; o.uv2=0; o.extra=0;
                return o;
            }
            """;
        var compiler=typeof(VantaTwoLayerShader).GetMethod("CompileSource",BindingFlags.Static|BindingFlags.NonPublic);
        var vsCode=(byte[])compiler.Invoke(null,new object[]{vsSource,"StandardDirtGpuTestVS","vs_4_0"});
        if(nativeVertexShader) vsCode=CoreShaders.GetCode<ShaderCodeVS>("DefaultVSDEx").Bytecode;
        Assert.NotNull(vsCode);
        using var device=new Device(DriverType.Warp);
        var ctx=device.ImmediateContext;
        using var vs=new VertexShader(device,vsCode);
        using var ps=new PixelShader(device,VantaStandardDirtShader.Bytecode);
        var primary=Texture.Create("primary",2,1,TextureFormat.A8B8G8R8,new byte[]{200,100,50,255,10,20,30,255},false,TextureSamplerPreset.PointClamp);
        var secondary=Texture.Create("secondary",2,1,TextureFormat.A8B8G8R8,new byte[]{255,255,255,0,0,0,0,255},false,TextureSamplerPreset.PointClamp);
        var a=new RenderableTexture(); a.Init(primary); a.Load(device);
        var b=new RenderableTexture(); b.Init(secondary); b.Load(device);
        var normal=Texture.Create("normal",2,1,TextureFormat.R8G8U,new byte[]{191,128,128,128},false,TextureSamplerPreset.PointClamp);
        var n=new RenderableTexture(); n.Init(normal); n.Load(device);
        var properties=Texture.Create("properties",2,1,TextureFormat.A8B8G8R8,new byte[]{64,192,11,255,240,16,222,0},false,TextureSamplerPreset.PointClamp);
        var pr=new RenderableTexture(); pr.Init(properties); pr.Load(device);
        var paletteBytes=new byte[256*4];
        paletteBytes[68*4]=128;paletteBytes[68*4+1]=64;paletteBytes[68*4+2]=192;paletteBytes[68*4+3]=255;
        var palette=Texture.Create("palette",256,1,TextureFormat.A8B8G8R8,paletteBytes,false,TextureSamplerPreset.PointClamp);
        var pal=new RenderableTexture();pal.Init(palette);pal.Load(device);
        var ctrl=new RenderableTexture();ctrl.Init(Texture.Create("control",2,1,TextureFormat.A8B8G8R8,new byte[]{0,255,0,128,255,0,255,0},false,TextureSamplerPreset.PointClamp));ctrl.Load(device);
        try
        {
            Assert.NotNull(a.ShaderResourceView);
            Assert.NotNull(b.ShaderResourceView);
            Assert.NotNull(n.ShaderResourceView);
            Assert.NotNull(pr.ShaderResourceView);
            using var sampler=new SamplerState(device,new SamplerStateDescription {
                Filter=Filter.MinMagMipPoint,AddressU=TextureAddressMode.Clamp,
                AddressV=TextureAddressMode.Clamp,AddressW=TextureAddressMode.Clamp,
                ComparisonFunction=Comparison.Never,MaximumLod=float.MaxValue,MaximumAnisotropy=1
            });
            var desc=new Texture2DDescription { Width=4,Height=4,ArraySize=1,MipLevels=1,
                Format=Format.R8G8B8A8_UNorm,SampleDescription=new SampleDescription(1,0),
                BindFlags=BindFlags.RenderTarget,Usage=ResourceUsage.Default };
            using var target=new Texture2D(device,desc);
            using var rtv=new RenderTargetView(device,target);
            using var normalTarget=new Texture2D(device,desc);
            using var normalRtv=new RenderTargetView(device,normalTarget);
            using var materialTarget=new Texture2D(device,desc);
            using var materialRtv=new RenderTargetView(device,materialTarget);
            desc.BindFlags=BindFlags.None; desc.Usage=ResourceUsage.Staging; desc.CpuAccessFlags=CpuAccessFlags.Read;
            using var staging=new Texture2D(device,desc);
            using var raster=new RasterizerState(device,new RasterizerStateDescription {
                CullMode=CullMode.None,FillMode=FillMode.Solid,IsDepthClipEnabled=true
            });
            ctx.Rasterizer.State=raster;
            ctx.Rasterizer.SetViewport(0,0,4,4);
            ctx.InputAssembler.PrimitiveTopology=PrimitiveTopology.TriangleList;
            using var layout=nativeVertexShader?new InputLayout(device,vsCode,new[]{
                new InputElement("POSITION",0,Format.R32G32B32A32_Float,0,0),
                new InputElement("NORMAL",0,Format.R32G32B32_Float,16,0),
                new InputElement("COLOR",0,Format.R8G8B8A8_UNorm,28,0),
                new InputElement("COLOR",1,Format.R8G8B8A8_UNorm,32,0),
                new InputElement("COLOR",2,Format.R8G8B8A8_UNorm,36,0),
                new InputElement("TEXCOORD",0,Format.R32G32_Float,40,0),
                new InputElement("TEXCOORD",1,Format.R32G32_Float,48,0),
                new InputElement("TEXCOORD",2,Format.R32G32_Float,56,0),
                new InputElement("TANGENT",0,Format.R32G32B32A32_Float,64,0)
            }):null;
            var vertices=new uint[60];
            void F(int i,float f)=>vertices[i]=BitConverter.SingleToUInt32Bits(f);
            for(int v=0;v<3;v++){
                int o=v*20;
                F(o,v==2?3:-1); F(o+1,v==1?3:-1); F(o+3,1); F(o+6,1);
                vertices[o+7]=0xFF44FFFFu;vertices[o+8]=vertices[o+9]=uint.MaxValue;
                F(o+10,.25f); F(o+11,.5f); F(o+12,.75f); F(o+13,.5f);
                F(o+16,1); F(o+19,1);
            }
            var inst=new float[92];
            for(int m=0;m<4;m++) for(int j=0;j<4;j++)inst[m*16+j*5]=1;
            inst[64]=inst[69]=inst[74]=1;inst[79]=.5f;
            using var vb=Buffer.Create(device,BindFlags.VertexBuffer,vertices);
            using var ib=Buffer.Create(device,BindFlags.ConstantBuffer,inst);
            using var scene=Buffer.Create(device,BindFlags.ConstantBuffer,new uint[64]);
            if(nativeVertexShader){
                ctx.InputAssembler.InputLayout=layout;
                ctx.InputAssembler.SetVertexBuffers(0,new VertexBufferBinding(vb,80,0));
                ctx.VertexShader.SetConstantBuffer(0,ib);
                ctx.VertexShader.SetConstantBuffer(3,scene);
                ctx.VertexShader.SetShaderResource(5,pal.ShaderResourceView);
                ctx.VertexShader.SetSampler(5,sampler);
            }
            ctx.VertexShader.Set(vs);
            ctx.PixelShader.Set(ps);
            ctx.PixelShader.SetShaderResource(0,a.ShaderResourceView);
            ctx.PixelShader.SetShaderResource(6,b.ShaderResourceView);
            ctx.PixelShader.SetShaderResource(1,n.ShaderResourceView);
            ctx.PixelShader.SetShaderResource(8,pr.ShaderResourceView);
            ctx.PixelShader.SetShaderResource(7,ctrl.ShaderResourceView);
            ctx.PixelShader.SetSampler(7,sampler);
            ctx.PixelShader.SetSampler(8,sampler);
            ctx.PixelShader.SetSampler(1,sampler);
            ctx.PixelShader.SetSampler(0,sampler);
            ctx.PixelShader.SetSampler(6,sampler);
            byte[] Draw(uint status,float bumpScale=1,bool readNormal=false,bool readMaterial=false,bool tint=false,bool vertexMask=false)
            {
                var words=new uint[56]; words[0]=status;words[9]=tint?1u:0u;words[16]=BitConverter.SingleToUInt32Bits(vertexMask?1f:0f);
                words[11]=BitConverter.SingleToUInt32Bits(bumpScale);
                words[13]=BitConverter.SingleToUInt32Bits(0.4f);
                words[14]=BitConverter.SingleToUInt32Bits(0.1f);
                using var constants=Buffer.Create(device,BindFlags.ConstantBuffer,words);
                ctx.PixelShader.SetConstantBuffer(4,constants);
                if(nativeVertexShader)ctx.VertexShader.SetConstantBuffer(4,constants);
                ctx.OutputMerger.SetRenderTargets((DepthStencilView)null,new[]{rtv,normalRtv,materialRtv});
                ctx.ClearRenderTargetView(rtv,new SharpDX.Mathematics.Interop.RawColor4(0,0,0,0));
                ctx.ClearRenderTargetView(normalRtv,new SharpDX.Mathematics.Interop.RawColor4(0,0,0,0));
                ctx.Draw(3,0);
                ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);
                ctx.CopyResource(readMaterial?materialTarget:readNormal?normalTarget:target,staging);
                var mapped=ctx.MapSubresource(staging,0,MapMode.Read,SharpDX.Direct3D11.MapFlags.None);
                var result=new byte[4];
                Marshal.Copy(mapped.DataPointer,result,0,4);
                ctx.UnmapSubresource(staging,0);
                return result;
            }
            Assert.Equal(new byte[]{200,100,50,255},Draw(1));
            var dirt=Draw(1|32);
            Assert.InRange(dirt[0],69,71);
            Assert.InRange(dirt[1],34,36);
            Assert.InRange(dirt[2],17,18);
            Assert.Equal(255,dirt[3]);
            System.Console.WriteLine($"WARP draw: base 200/100/50, secondary at UV1 -> {dirt[0]}/{dirt[1]}/{dirt[2]}");
            if(nativeVertexShader){
                Assert.NotNull(pal.ShaderResourceView);
                var tinted=Draw(1,tint:true);
                var tintedDirt=Draw(1|32,tint:true);
                Assert.InRange(tinted[0],99,101);Assert.InRange(tinted[1],24,26);Assert.InRange(tinted[2],37,39);
                Assert.InRange(tintedDirt[0],34,36);Assert.InRange(tintedDirt[1],8,10);Assert.InRange(tintedDirt[2],12,14);
                var masked=Draw(1|64,tint:true);
                var maskedDirt=Draw(1|32|64,tint:true);
                Assert.InRange(masked[0],149,151);Assert.InRange(masked[1],62,63);Assert.InRange(masked[2],43,45);
                Assert.InRange(maskedDirt[0],52,53);Assert.InRange(maskedDirt[1],21,23);Assert.InRange(maskedDirt[2],15,16);
                Assert.Equal(Draw(1),Draw(1|64));
                Assert.Equal(Draw(3,readNormal:true,tint:true),Draw(3|64,readNormal:true,tint:true));
                Assert.Equal(Draw(1|128,readMaterial:true,tint:true),Draw(1|64|128,readMaterial:true,tint:true));
                System.Console.WriteLine($"WARP SECONDARY TINT UV0 alpha128: {masked[0]}/{masked[1]}/{masked[2]}, dirt={maskedDirt[0]}/{maskedDirt[1]}/{maskedDirt[2]}");
                Assert.Equal(Draw(3,readNormal:true),Draw(3,readNormal:true,tint:true));
                Assert.Equal(Draw(1,readMaterial:true),Draw(1|32,readMaterial:true,tint:true));
                System.Console.WriteLine($"WARP PALETTE index68 base={tinted[0]}/{tinted[1]}/{tinted[2]} dirt={tintedDirt[0]}/{tintedDirt[1]}/{tintedDirt[2]}");
            }
            var flat=Draw(3,0,true);
            var quarter=Draw(3,0.25f,true);
            var full=Draw(3,1,true);
            Assert.InRange(flat[0],127,128);
            Assert.InRange(flat[2],254,255);
            Assert.InRange(quarter[0],144,147);
            Assert.InRange(full[0],190,192);
            Assert.True(quarter[2]>full[2]);
            Assert.Equal(flat,Draw(1,1,true));
            System.Console.WriteLine($"WARP bump normal X: 0={flat[0]}, 0.25={quarter[0]}, 1={full[0]}");
            var fallback=Draw(1,readMaterial:true);
            Assert.InRange(fallback[0],101,103); Assert.InRange(fallback[1],25,26);
            var mappedProperties=Draw(1|128,readMaterial:true);
            Assert.InRange(mappedProperties[0],62,64); Assert.InRange(mappedProperties[1],63,65);
            Assert.Equal(255,mappedProperties[2]); Assert.Equal(255,mappedProperties[3]);
            Assert.Equal(Draw(1),Draw(1|128));
            System.Console.WriteLine($"WARP properties: fallback={fallback[0]}/{fallback[1]}, RG->smoothness/metal={mappedProperties[0]}/{mappedProperties[1]}");
            if(nativeVertexShader){
                var n0=Draw(3|32,readNormal:true);
                var pMask=Draw(1|128,readMaterial:true);
                foreach(int alpha in new[]{0,128,255}){
                    for(int v=0;v<3;v++)vertices[v*20+9]=(uint)alpha<<24|0x00FFFFFFu;
                    using var maskVb=Buffer.Create(device,BindFlags.VertexBuffer,vertices);
                    ctx.InputAssembler.SetVertexBuffers(0,new VertexBufferBinding(maskVb,80,0));
                    Assert.Equal(dirt,Draw(1|32));
                    var masked=Draw(1|32,vertexMask:true);
                    for(int i=0;i<3;i++){
                        float expected=new[]{200,100,50}[i]*(1-.65f*alpha/255f);
                        Assert.InRange((float)masked[i],expected-1,expected+1);
                    }
                    Assert.Equal(n0,Draw(3|32,readNormal:true,vertexMask:true));
                    Assert.Equal(pMask,Draw(1|32|128,readMaterial:true,vertexMask:true));
                    System.Console.WriteLine($"WARP VERTEX MASK A={alpha} RGB={masked[0]}/{masked[1]}/{masked[2]}");
                }
                ctx.InputAssembler.SetVertexBuffers(0,new VertexBufferBinding(vb,80,0));
                var p0=Draw(1|32|128,readMaterial:true);
                var uv=Vanta.Games.GTA6.Integration.Materials.StandardDirtParameters.TransformSecondaryUv(
                    new System.Numerics.Vector2(.75f,.5f),new System.Numerics.Vector4(1,1,-.5f,0));
                for(int v=0;v<3;v++){F(v*20+12,uv.X);F(v*20+13,uv.Y);}
                using var transformed=Buffer.Create(device,BindFlags.VertexBuffer,vertices);
                ctx.InputAssembler.SetVertexBuffers(0,new VertexBufferBinding(transformed,80,0));
                var shifted=Draw(1|32);
                Assert.Equal(new byte[]{200,100,50,255},shifted);
                Assert.Equal(n0,Draw(3|32,readNormal:true));
                Assert.Equal(p0,Draw(1|32|128,readMaterial:true));
                Assert.Equal(Draw(1|64,tint:true),Draw(1|32|64,tint:true));
                System.Console.WriteLine($"WARP DIRT UV offset -0.5: {dirt[0]}/{dirt[1]}/{dirt[2]} -> {shifted[0]}/{shifted[1]}/{shifted[2]}");
                ctx.InputAssembler.SetVertexBuffers(0,new VertexBufferBinding(vb,80,0));
            }
        }
        finally { ctx.ClearState(); a.Unload(); b.Unload(); n.Unload(); pr.Unload(); pal.Unload(); ctrl.Unload(); }
    }
}
