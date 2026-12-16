using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using Vanta.Core.Engine;
using Vanta.Core.Rendering;
using Vanta.Core.Shaders;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.RPF9;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;
using SharpDX.DXGI;
using Xunit;
using Device=SharpDX.Direct3D11.Device;
using Buffer=SharpDX.Direct3D11.Buffer;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class StaticCascadeProjectedMaskTests
{
    [SkippableFact]
    public void RealA8Mesh_ActualCascadeMatricesWithoutSceneOccluders()
    {
        TestEnv.RequireGame();
        string directory=Environment.GetEnvironmentVariable("VANTA_CSM_CAPTURE_DIR");
        Skip.IfNot(!string.IsNullOrEmpty(directory)&&Directory.Exists(directory),"Opt-in captured CSM matrices.");
        var(s,g)=TestEnv.OpenArchive("levels.rpf").LoadResourceSegments(0x105da68010L);
        var d=Gta6DrawableDecoder.DecodeDrawable(s,g,"prop_am_fence_wire_01a");
        var geom=Assert.Single(d.Geometries,x=>x.Name=="prop_am_fence_wire_01a_g01_sh06");
        Assert.Equal(0,geom.LodIndex);Assert.Equal(8,geom.Positions.Length);Assert.Equal(geom.Positions.Length,geom.Uv0.Length);
        var arc=TestEnv.OpenArchive(TestEnv.FindTtpf("ttdb_props_1_3"));
        var e=Assert.Single(arc.AllEntries.OfType<Rpf9FileEntry>(),x=>x.TextureInfo?.Hash64==0xC7645DF8D09CC7C9UL);
        var tex=DDSIO.GetTexture(arc.ExtractEtpfTextureWithMips(e));
        System.Console.WriteLine($"A8_GEOM_UV {geom.Uv0.Min(x=>x.X)}..{geom.Uv0.Max(x=>x.X)} {geom.Uv0.Min(x=>x.Y)}..{geom.Uv0.Max(x=>x.Y)}");
        const int size=1024;
        using var device=new Device(DriverType.Warp);var ctx=device.ImmediateContext;
        var compiler=typeof(VantaTwoLayerShader).GetMethod("CompileSource",BindingFlags.NonPublic|BindingFlags.Static);
        var vsCode=(byte[])compiler.Invoke(null,new object[]{"struct O{float4 p:SV_POSITION;float2 uv:TEXCOORD0;}; O Main(float4 p:POSITION,float2 uv:TEXCOORD0){O o;o.p=p;o.uv=uv;return o;}","A8CascadeProjection","vs_4_0"});
        using var vs=new VertexShader(device,vsCode);
        using var ps=new PixelShader(device,CoreShaders.GetCode<ShaderCodePS>("DefaultPSS").Bytecode);
        using var layout=new InputLayout(device,vsCode,new[]{new InputElement("POSITION",0,Format.R32G32B32A32_Float,0,0),new InputElement("TEXCOORD",0,Format.R32G32_Float,16,0)});
        using var indices=Buffer.Create(device,BindFlags.IndexBuffer,geom.Indices);
        var gpu=new RenderableTexture();gpu.Init(tex);gpu.Load(device);Assert.NotNull(gpu.ShaderResourceView);
        try{
            SamplerState SS(Filter filter,float max,int aniso)=>new(device,new SamplerStateDescription{Filter=filter,AddressU=TextureAddressMode.Wrap,AddressV=TextureAddressMode.Wrap,AddressW=TextureAddressMode.Wrap,MaximumLod=max,ComparisonFunction=Comparison.Never,MaximumAnisotropy=aniso});
            using var tri=SS(Filter.MinMagMipLinear,float.MaxValue,1);
            using var aniso=SS(Filter.Anisotropic,float.MaxValue,8);
            using var mip0=SS(Filter.MinMagMipPoint,0,1);
            var desc=new Texture2DDescription{Width=size,Height=size,ArraySize=1,MipLevels=1,Format=Format.R32_Typeless,SampleDescription=new SampleDescription(1,0),BindFlags=BindFlags.DepthStencil,Usage=ResourceUsage.Default};
            using var depth=new Texture2D(device,desc);
            using var dsv=new DepthStencilView(device,depth,new DepthStencilViewDescription{Format=Format.D32_Float,Dimension=DepthStencilViewDimension.Texture2D});
            desc.BindFlags=BindFlags.None;desc.Usage=ResourceUsage.Staging;desc.CpuAccessFlags=CpuAccessFlags.Read;
            using var staging=new Texture2D(device,desc);
            using var raster=new RasterizerState(device,new RasterizerStateDescription{CullMode=CullMode.None,FillMode=FillMode.Solid,IsDepthClipEnabled=false});
            using var ds=new DepthStencilState(device,new DepthStencilStateDescription{IsDepthEnabled=true,DepthWriteMask=DepthWriteMask.All,DepthComparison=Comparison.Less});
            uint[] words=new uint[56];words[0]=1;words[8]=1;words[12]=BitConverter.SingleToUInt32Bits(1f);
            using var masked=Buffer.Create(device,BindFlags.ConstantBuffer,words);words[0]=0;words[8]=0;
            using var opaque=Buffer.Create(device,BindFlags.ConstantBuffer,words);
            ctx.Rasterizer.State=raster;ctx.Rasterizer.SetViewport(0,0,size,size);ctx.OutputMerger.SetDepthStencilState(ds);
            ctx.InputAssembler.PrimitiveTopology=PrimitiveTopology.TriangleList;ctx.InputAssembler.InputLayout=layout;ctx.InputAssembler.SetIndexBuffer(indices,Format.R16_UInt,0);
            ctx.VertexShader.Set(vs);ctx.PixelShader.Set(ps);ctx.PixelShader.SetShaderResource(0,gpu.ShaderResourceView);
            int Draw(Buffer cb,SamplerState sampler){
                ctx.OutputMerger.SetRenderTargets(dsv,Array.Empty<RenderTargetView>());
                ctx.ClearDepthStencilView(dsv,DepthStencilClearFlags.Depth,1,0);
                ctx.PixelShader.SetConstantBuffer(4,cb);ctx.PixelShader.SetSampler(0,sampler);
                ctx.DrawIndexed(geom.Indices.Length,0,0);ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);ctx.CopyResource(depth,staging);
                var m=ctx.MapSubresource(staging,0,MapMode.Read,SharpDX.Direct3D11.MapFlags.None);
                var vals=new float[size*size];for(int y=0;y<size;y++)Marshal.Copy(m.DataPointer+y*m.RowPitch,vals,y*size,size);
                ctx.UnmapSubresource(staging,0);return vals.Count(v=>v<1f);
            }
            using var manifest=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory,"csm-captures.json")));
            int count=0;
            foreach(var pose in manifest.RootElement.GetProperty("poses").EnumerateObject()){
                var id=pose.Value.GetProperty("captureSets").GetProperty("a8").GetProperty("lit").GetProperty("atlas").GetString();
                using var meta=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory,"atlas",id+".json")));
                var ori=meta.RootElement.GetProperty("Origin");var origin=new Vector3(ori.GetProperty("X").GetSingle(),ori.GetProperty("Y").GetSingle(),ori.GetProperty("Z").GetSingle());
                int k=0;
                foreach(var cascade in meta.RootElement.GetProperty("Cascades").EnumerateArray()){
                    var matrix=cascade.GetProperty("Matrix");float M(string n)=>matrix.GetProperty(n).GetSingle();
                    var mat=new Matrix4x4(M("M11"),M("M12"),M("M13"),M("M14"),M("M21"),M("M22"),M("M23"),M("M24"),M("M31"),M("M32"),M("M33"),M("M34"),M("M41"),M("M42"),M("M43"),M("M44"));
                    var vertices=new float[geom.Positions.Length*6];
                    for(int i=0;i<geom.Positions.Length;i++){
                        var v=Vector4.Transform(new Vector4(geom.Positions[i]+new Vector3(-81,-930,300.08f)-origin,1),mat);
                        new[]{v.X,v.Y,v.Z,v.W,geom.Uv0[i].X,geom.Uv0[i].Y}.CopyTo(vertices,i*6);
                    }
                    using var vb=Buffer.Create(device,BindFlags.VertexBuffer,vertices);ctx.InputAssembler.SetVertexBuffers(0,new VertexBufferBinding(vb,24,0));
                    int full=Draw(opaque,tri),a=Draw(masked,tri),b=Draw(masked,aniso),c=Draw(masked,mip0);
                    Assert.InRange(a,0,full);Assert.InRange(b,0,full);Assert.InRange(c,0,full);
                    System.Console.WriteLine($"A8_CASCADE_PROJECT {pose.Name} cascade={k++} opaque={full} trilinear={a} anisotropic={b} mip0={c}");
                    count++;
                }
            }
            Assert.Equal(16,count);
        }finally{ctx.ClearState();gpu.Unload();}
    }
}
