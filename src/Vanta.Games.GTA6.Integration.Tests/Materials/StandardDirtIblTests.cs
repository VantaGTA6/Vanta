using System;
using System.Runtime.InteropServices;
using Vanta.Core.Shaders;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;
using SharpDX.DXGI;
using SharpDX.Mathematics.Interop;
using Xunit;
using Device=SharpDX.Direct3D11.Device;
using Buffer=SharpDX.Direct3D11.Buffer;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class StandardDirtIblTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    public void NativeAmbientShader_CubemapMipsMetalAndOcclusion(int samples)
    {
        const int size=8;
        using var device=new Device(DriverType.Warp);
        var ctx=device.ImmediateContext;
        var vsCode=CoreShaders.GetCode<ShaderCodeVS>("LightAmbientVS").Bytecode;
        using var vs=new VertexShader(device,vsCode);
        using var ps=new PixelShader(device,CoreShaders.GetCode<ShaderCodePS>(samples==1?"LightAmbientPS":"LightAmbientPSMS").Bytecode);
        using var layout=new InputLayout(device,vsCode,new[]{new InputElement("POSITION",0,Format.R32G32B32A32_Float,0,0)});
        using var quad=Buffer.Create(device,BindFlags.VertexBuffer,new float[]{-1,-1,0,1,-1,3,0,1,3,-1,0,1});
        using var raster=new RasterizerState(device,new RasterizerStateDescription{CullMode=CullMode.None,FillMode=FillMode.Solid,IsDepthClipEnabled=true});
        using var sampler=new SamplerState(device,new SamplerStateDescription{
            Filter=Filter.MinMagMipLinear,AddressU=TextureAddressMode.Clamp,AddressV=TextureAddressMode.Clamp,
            AddressW=TextureAddressMode.Clamp,ComparisonFunction=Comparison.Never,MaximumLod=4,MaximumAnisotropy=1});
        var desc=new Texture2DDescription{Width=size,Height=size,ArraySize=1,MipLevels=1,
            Format=Format.R32G32B32A32_Float,SampleDescription=new SampleDescription(1,0),
            BindFlags=BindFlags.RenderTarget|BindFlags.ShaderResource,Usage=ResourceUsage.Default};
        desc.SampleDescription=new SampleDescription(samples,0);
        using var depth=new Texture2D(device,desc);using var depthRt=new RenderTargetView(device,depth);using var depthSrv=new ShaderResourceView(device,depth);
        using var albedo=new Texture2D(device,desc);using var albedoRt=new RenderTargetView(device,albedo);using var albedoSrv=new ShaderResourceView(device,albedo);
        using var normal=new Texture2D(device,desc);using var normalRt=new RenderTargetView(device,normal);using var normalSrv=new ShaderResourceView(device,normal);
        using var material=new Texture2D(device,desc);using var materialRt=new RenderTargetView(device,material);using var materialSrv=new ShaderResourceView(device,material);
        using var extra=new Texture2D(device,desc);using var extraRt=new RenderTargetView(device,extra);using var extraSrv=new ShaderResourceView(device,extra);
        desc.SampleDescription=new SampleDescription(1,0);
        using var ssao=new Texture2D(device,desc);using var ssaoRt=new RenderTargetView(device,ssao);using var ssaoSrv=new ShaderResourceView(device,ssao);
        using var lut=new Texture2D(device,desc);using var lutRt=new RenderTargetView(device,lut);using var lutSrv=new ShaderResourceView(device,lut);
        using var output=new Texture2D(device,desc);using var outputRt=new RenderTargetView(device,output);
        var cubeDesc=desc;cubeDesc.Width=cubeDesc.Height=16;cubeDesc.ArraySize=6;
        cubeDesc.OptionFlags=ResourceOptionFlags.TextureCube;
        using var diffuse=new Texture2D(device,cubeDesc);using var diffuseSrv=new ShaderResourceView(device,diffuse);
        cubeDesc.MipLevels=5;
        using var specular=new Texture2D(device,cubeDesc);using var specularSrv=new ShaderResourceView(device,specular);
        void FillCube(Texture2D t,int mip,float value){
            using var rt=new RenderTargetView(device,t,new RenderTargetViewDescription{
                Format=Format.R32G32B32A32_Float,Dimension=RenderTargetViewDimension.Texture2DArray,
                Texture2DArray=new RenderTargetViewDescription.Texture2DArrayResource{MipSlice=mip,FirstArraySlice=0,ArraySize=6}});
            ctx.ClearRenderTargetView(rt,new RawColor4(value,value,value,1));
        }
        FillCube(diffuse,0,.25f);
        for(int i=0;i<5;i++)FillCube(specular,i,1-i*.2f);
        desc.BindFlags=BindFlags.None;desc.Usage=ResourceUsage.Staging;desc.CpuAccessFlags=CpuAccessFlags.Read;
        using var staging=new Texture2D(device,desc);
        ctx.ClearRenderTargetView(depthRt,new RawColor4(.5f,0,0,1));
        ctx.ClearRenderTargetView(albedoRt,new RawColor4(.5f,.25f,.125f,1));
        ctx.ClearRenderTargetView(normalRt,new RawColor4(.5f,.5f,1,1));
        ctx.ClearRenderTargetView(extraRt,new RawColor4(1,0,0,0));
        ctx.ClearRenderTargetView(lutRt,new RawColor4(1,0,0,0));
        ctx.Rasterizer.State=raster;ctx.Rasterizer.SetViewport(0,0,size,size);
        ctx.InputAssembler.InputLayout=layout;ctx.InputAssembler.PrimitiveTopology=PrimitiveTopology.TriangleList;
        ctx.InputAssembler.SetVertexBuffers(0,new VertexBufferBinding(quad,16,0));
        ctx.VertexShader.Set(vs);ctx.PixelShader.Set(ps);
        for(int i=5;i<=8;i++)ctx.PixelShader.SetSampler(i,sampler);
        // Constant reconstructed view vector (0,0,-1) isolates BRDF and mip response at NdotV=1.
        // This is deliberately not a camera/projection integration test.
        var words=new float[72];words[30]=-1;words[31]=1;words[42]=BitConverter.UInt32BitsToSingle((uint)samples);words[43]=1f/samples;
        float[] Draw(float smooth,float metal,float ao=1,float occlusion=0,bool env=true,bool irr=true,bool spec=true,bool useExistingMaterial=false){
            ctx.PixelShader.SetShaderResources(0,new ShaderResourceView[9]);
            if(!useExistingMaterial)ctx.ClearRenderTargetView(materialRt,new RawColor4(smooth,metal,ao,1));
            ctx.ClearRenderTargetView(ssaoRt,new RawColor4(occlusion,0,0,1));
            words[37]=BitConverter.UInt32BitsToSingle(env?1u:0u);
            using var cb=Buffer.Create(device,BindFlags.ConstantBuffer,words);
            ctx.PixelShader.SetConstantBuffer(0,cb);
            ctx.OutputMerger.SetRenderTargets(outputRt);
            ctx.ClearRenderTargetView(outputRt,new RawColor4(0,0,0,0));
            ctx.PixelShader.SetShaderResources(0,depthSrv,albedoSrv,normalSrv,materialSrv,extraSrv,ssaoSrv,
                irr?diffuseSrv:null,spec?specularSrv:null,lutSrv);
            ctx.Draw(3,0);ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);
            ctx.CopyResource(output,staging);
            var map=ctx.MapSubresource(staging,0,MapMode.Read,SharpDX.Direct3D11.MapFlags.None);
            var result=new float[4];Marshal.Copy(map.DataPointer+4*map.RowPitch+4*16,result,0,4);
            ctx.UnmapSubresource(staging,0);return result;
        }
        void Check(string name,float[] actual,float r,float g,float b){
            float[] expected={r,g,b,1};
            for(int i=0;i<4;i++){Assert.True(float.IsFinite(actual[i]));Assert.InRange(actual[i],expected[i]-.002f,expected[i]+.002f);}
            System.Console.WriteLine($"IBL {samples}x {name}: {actual[0]:F5}/{actual[1]:F5}/{actual[2]:F5}");
        }
        try{
            for(int i=0;i<5;i++){
                float v=1-i*.2f;
                Check($"metal mip{i}",Draw(1-i/4f,1),.5f*v,.25f*v,.125f*v);
            }
            Check("fractional mip",Draw(.875f,1),.45f,.225f,.1125f);
            Check("dielectric",Draw(1,0),.16f,.10f,.07f);
            Check("diffuse only",Draw(1,0,spec:false),.12f,.06f,.03f);
            Check("specular only",Draw(1,0,irr:false),.04f,.04f,.04f);
            Check("metal diffuse only",Draw(1,1,spec:false),0,0,0);
            Check("AO and SSAO",Draw(1,1,.5f,.25f),.1875f,.09375f,.046875f);
            Check("AO zero",Draw(1,1,0),0,0,0);
            Check("environment disabled",Draw(1,1,env:false),0,0,0);
            if(samples>1){
                // Force independent per-sample material/depth values using SV_SampleIndex.
                const string source="""
                    cbuffer Fixture : register(b0) { uint HalfCovered; float3 padding; };
                    struct O {float4 depth:SV_Target0;float4 material:SV_Target1;};
                    O Main(float4 p:SV_Position,uint sampleIndex:SV_SampleIndex){
                        O o;bool even=(sampleIndex%2)==0;
                        o.depth=float4((HalfCovered==0 || even)?0.5:0,0,0,1);
                        o.material=float4(even?1:0,1,1,1);return o;
                    }
                    """;
                var compile=typeof(VantaTwoLayerShader).GetMethod("CompileSource",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
                using var fixture=new PixelShader(device,(byte[])compile.Invoke(null,new object[]{source,"IblMsaaFixture","ps_5_0"}));
                void Populate(uint partial){
                    ctx.PixelShader.SetShaderResources(0,new ShaderResourceView[9]);
                    using var fc=Buffer.Create(device,BindFlags.ConstantBuffer,new uint[]{partial,0,0,0});
                    ctx.PixelShader.Set(fixture);ctx.PixelShader.SetConstantBuffer(0,fc);
                    ctx.OutputMerger.SetRenderTargets((DepthStencilView)null,new[]{depthRt,materialRt});
                    ctx.Draw(3,0);ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);ctx.PixelShader.Set(ps);
                }
                Populate(0);
                Check("mixed smooth/rough samples",Draw(0,0,useExistingMaterial:true),.30f,.15f,.075f);
                Populate(1);
                var half=Draw(0,0,useExistingMaterial:true);
                float[] halfExpected={.25f,.125f,.0625f,.5f};
                for(int i=0;i<4;i++)Assert.InRange(half[i],halfExpected[i]-.002f,halfExpected[i]+.002f);
                System.Console.WriteLine($"IBL {samples}x partial coverage RGB/A={half[0]:F5}/{half[1]:F5}/{half[2]:F5}/{half[3]:F5}");
            }
        }finally{ctx.ClearState();}
    }
}
