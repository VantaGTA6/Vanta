using System;
using System.Collections.Generic;
using System.IO;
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

/// <summary>Active four-term approximation, with authored procedural textures only.</summary>
public class FourLayerHeightActiveGpuTests
{
    [Fact]
    public void Warp_HeightToggleSelectsFourDistinctMaterialsAcrossAnOriginalSurface()
    {
        const int size=64;
        const string vertex="""
            struct Out {
                float4 pos : SV_POSITION; float3 n : NORMAL0;
                float4 tint : COLOR0; float4 control : COLOR1; float4 rawColor : COLOR2;
                float2 uv0 : TEXCOORD0; float2 uv1 : TEXCOORD1; float2 uv2 : TEXCOORD2;
                float4 tangent : TEXCOORD3; float3 bitangent : TEXCOORD4;
            };
            Out Main(uint id : SV_VertexID) {
                Out o;
                float2 uv=float2(id==2?2:0,id==1?2:0);
                o.pos=float4(uv.x*2-1,1-uv.y*2,0,1); o.n=float3(0,0,1);
                o.tint=1; o.control=float4(.25,.25,.25,1); o.rawColor=1;
                o.uv0=uv; o.uv1=uv; o.uv2=0; o.tangent=float4(1,0,0,1); o.bitangent=float3(0,1,0);
                return o;
            }
            """;
        // Four different pigment families and checker/rib patterns. No external texture assets.
        var colours=new[]{new Vector3(.75f,.48f,.23f),new Vector3(.17f,.64f,.28f),
            new Vector3(.23f,.40f,.78f),new Vector3(.65f,.19f,.16f)};
        var texels=new float[4][];
        var packed=new float[4][];
        for(int i=0;i<4;i++){texels[i]=new float[size*size*4];packed[i]=new float[size*size*4];}
        for(int y=0;y<size;y++)for(int x=0;x<size;x++)
        {
            float u=(x+.5f)/size,v=(y+.5f)/size;
            var fields=new Vector4((1-u)*(1-v),u*(1-v),(1-u)*v,u*v);
            float Pattern(int i)=>i switch {
                0=>((x/4+y/4)&1)==0?.84f:1f, // sand checks
                1=>(x/3&1)==0?.84f:1f,       // green ribs
                2=>(y/3&1)==0?.84f:1f,       // slate ribs
                _=>((x+y)/4&1)==0?.84f:1f     // diagonal clay
            };
            int o=(y*size+x)*4;
            for(int i=0;i<4;i++)
            {
                var c=colours[i]*Pattern(i);
                texels[i][o]=c.X;texels[i][o+1]=c.Y;texels[i][o+2]=c.Z;texels[i][o+3]=1;
                packed[i][o+2]=.06f+.94f*fields[i]; // blue channel only, height source in this preview
                packed[i][o+3]=1;
            }
        }
        var parameters=new FourLayerHeightBlend(Vector4.Zero,Vector4.One,new Vector4(.45f),Vector4.One);
        var blendVectors=new[]{parameters.Offset,parameters.Scale,parameters.Softness,parameters.Enabled};
        var constants=new float[16];
        for(int i=0;i<4;i++)for(int c=0;c<4;c++)constants[i*4+c]=blendVectors[i][c];

        using var device=new Device(DriverType.Warp);
        var ctx=device.ImmediateContext;
        var compile=typeof(VantaTwoLayerShader).GetMethod("CompileSource",BindingFlags.NonPublic|BindingFlags.Static);
        using var vs=new VertexShader(device,(byte[])compile.Invoke(null,new object[]{vertex,"TerrainActiveHeightVS","vs_4_0"}));
        using var ps=new PixelShader(device,VantaFourLayerShader.Bytecode);
        using var sampler=new SamplerState(device,new SamplerStateDescription
        {
            Filter=Filter.MinMagMipPoint,AddressU=TextureAddressMode.Clamp,AddressV=TextureAddressMode.Clamp,
            AddressW=TextureAddressMode.Clamp,MaximumLod=0,ComparisonFunction=Comparison.Never,MaximumAnisotropy=1
        });
        using var raster=new RasterizerState(device,new RasterizerStateDescription
        {CullMode=CullMode.None,FillMode=FillMode.Solid,IsDepthClipEnabled=true});
        var desc=new Texture2DDescription
        {
            Width=size,Height=size,ArraySize=1,MipLevels=1,Format=Format.R32G32B32A32_Float,
            SampleDescription=new SampleDescription(1,0),BindFlags=BindFlags.RenderTarget,Usage=ResourceUsage.Default
        };
        using var target=new Texture2D(device,desc);
        using var view=new RenderTargetView(device,target);
        desc.BindFlags=BindFlags.None;desc.Usage=ResourceUsage.Staging;desc.CpuAccessFlags=CpuAccessFlags.Read;
        using var staging=new Texture2D(device,desc);
        var resources=new List<RenderableTexture>();
        void Bind(int slot,int width,int height,float[] values)
        {
            var data=new byte[values.Length*4];
            System.Buffer.BlockCopy(values,0,data,0,data.Length);
            var texture=Texture.Create($"active-height-fixture-{slot}",(ushort)width,(ushort)height,
                TextureFormat.R32G32B32A32F,data,false,TextureSamplerPreset.PointClamp);
            var gpu=new RenderableTexture();resources.Add(gpu);gpu.Init(texture);gpu.Load(device);
            Assert.NotNull(gpu.ShaderResourceView);
            ctx.PixelShader.SetShaderResource(slot,gpu.ShaderResourceView);
        }
        try
        {
            ctx.Rasterizer.State=raster;ctx.Rasterizer.SetViewport(0,0,size,size);
            ctx.InputAssembler.PrimitiveTopology=PrimitiveTopology.TriangleList;
            ctx.VertexShader.Set(vs);ctx.PixelShader.Set(ps);
            for(int i=0;i<16;i++)ctx.PixelShader.SetSampler(i,sampler);
            int[] colourSlots={0,6,7,8},heightSlots={1,2,4,5};
            for(int i=0;i<4;i++){Bind(colourSlots[i],size,size,texels[i]);Bind(heightSlots[i],size,size,packed[i]);}
            Bind(3,1,1,new float[]{.25f,.25f,.25f,1});
            Bind(13,4,1,constants);
            float[] Draw(uint status)
            {
                var words=new uint[56];words[0]=status;
                foreach(int i in new[]{16,17,24,25,28,29,30,31})words[i]=BitConverter.SingleToUInt32Bits(1f);
                using var mesh=Buffer.Create(device,BindFlags.ConstantBuffer,words);
                ctx.PixelShader.SetConstantBuffer(4,mesh);
                ctx.OutputMerger.SetRenderTargets(view);
                ctx.Draw(3,0);
                ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);
                ctx.CopyResource(target,staging);
                var m=ctx.MapSubresource(staging,0,MapMode.Read,SharpDX.Direct3D11.MapFlags.None);
                var pixels=new float[size*size*4];
                for(int y=0;y<size;y++)Marshal.Copy(m.DataPointer+y*m.RowPitch,pixels,y*size*4,size*4);
                ctx.UnmapSubresource(staging,0);
                return pixels;
            }
            var disabled=Draw(0);
            var enabled=Draw(0x1F000);
            var missing=Draw(0x0F000); // Missing constants bit: all-or-nothing path
            double meanDelta=0;
            float maxEnabledError=0,maxOffError=0,maxColorDelta=0;
            int changed=0;
            int[] dominated=new int[4];
            var equal=new Vector4(.25f);
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                int o=(y*size+x)*4;
                var h=new Vector4(packed[0][o+2],packed[1][o+2],packed[2][o+2],packed[3][o+2]);
                var w=parameters.ApplyNear(equal,h);
                Vector3 Expected(Vector4 weights)
                {
                    Vector3 c=Vector3.Zero;
                    for(int i=0;i<4;i++)c+=new Vector3(texels[i][o],texels[i][o+1],texels[i][o+2])*weights[i];
                    return c;
                }
                var off=new Vector3(disabled[o],disabled[o+1],disabled[o+2]);
                var on=new Vector3(enabled[o],enabled[o+1],enabled[o+2]);
                maxOffError=Math.Max(maxOffError,Vector3.Distance(off,Expected(equal)));
                maxEnabledError=Math.Max(maxEnabledError,Vector3.Distance(on,Expected(w)));
                float delta=Vector3.Distance(off,on);
                meanDelta+=delta;maxColorDelta=Math.Max(maxColorDelta,delta);if(delta>.05f)changed++;
                Assert.Equal(1f,disabled[o+3],6);Assert.Equal(1f,enabled[o+3],6);
                for(int i=0;i<4;i++)if(w[i]>.9f)dominated[i]++;
            }
            meanDelta/=size*size;
            Assert.True(maxOffError<1e-5f,$"Disabled RGB error {maxOffError}");
            Assert.True(maxEnabledError<2e-4f,$"Enabled RGB error {maxEnabledError}");
            Assert.Equal(disabled,missing);
            Assert.True(changed>size*size/2,$"Changed pixels {changed}");
            Assert.All(dominated,n=>Assert.True(n>size*size/10));
            Assert.True(meanDelta>.1);
            System.Console.WriteLine($"ACTIVE HEIGHT {size}x{size} | changed RGB distance>0.05={changed}; mean RGB delta={meanDelta:G9}; max RGB delta={maxColorDelta:G9}; CPU max error disabled={maxOffError:G9}; CPU max error enabled={maxEnabledError:G9}; dominance>90% pixels per layer={string.Join(',',dominated)}; missing resource status matches disabled=1");
            string output=Environment.GetEnvironmentVariable("VANTA_TERRAIN_ACTIVE_QA_ARTIFACT_DIR");
            if(!string.IsNullOrWhiteSpace(output))
            {
                Directory.CreateDirectory(output);
                void Save(string name,float[] pixels)
                {
                    using var stream=File.Create(Path.Combine(output,name));
                    stream.Write(System.Text.Encoding.ASCII.GetBytes($"P6\n{size} {size}\n255\n"));
                    byte[] rgb=new byte[size*size*3];
                    for(int i=0;i<size*size;i++)for(int c=0;c<3;c++)rgb[i*3+c]=(byte)Math.Clamp(MathF.Round(pixels[i*4+c]*255),0,255);
                    stream.Write(rgb);
                }
                Save("height-disabled-linear.ppm",disabled);
                Save("height-enabled-linear.ppm",enabled);
            }
        }
        finally{ctx.ClearState();foreach(var r in resources)r.Unload();}
    }
}
