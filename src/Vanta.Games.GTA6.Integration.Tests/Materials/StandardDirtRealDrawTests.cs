using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Runtime.InteropServices;
using Vanta.Core.Engine;
using Vanta.Core.Rendering;
using Vanta.Core.Shaders;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.Integration.Materials;
using Vanta.Games.GTA6.RPF9;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;
using SharpDX.DXGI;
using Xunit;
using Device = SharpDX.Direct3D11.Device;
using Buffer = SharpDX.Direct3D11.Buffer;
using Vec = System.Numerics.Vector3;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class StandardDirtRealDrawTests
{
    [SkippableFact]
    public void RealElectricBox_ActualVertexAndPixelShaderGBufferComparison() =>
        CompareModel("prop_am_electricbox_18a",0x105acc2010L,new[]{
            ("ttdb_maps_1_7",0xC33F5CA647462889UL),("ttdb_maps_7_7",0xDB2635325AEB9947UL),
            ("ttdb_maps_5_7",0xA34202D6E7F3309DUL),("ttdb_maps_3_7",0xD574CB454BAD8E3BUL)},true);

    [SkippableFact]
    public void RealRoofVent_ActualVertexAndPixelShaderAllEligibleLods() =>
        CompareModel("prop_am_roof_vent_01a",0xfc2a9e010L,new[]{
            ("ttdb_props_0_3",0x99FB3D3B32E225D0UL),("ttdb_maps_6_7",0xD4E567B875244CD6UL),
            ("ttdb_props_3_3",0x2AC0AC11C377F45BUL),("ttdb_props_2_3",0x9F0AE745F60F57B2UL),
            ("ttdb_props_0_3",0x57471F2B62FF52F4UL),("ttdb_props_0_3",0x1D8E79CF37CD6E38UL),
            ("ttdb_weapons",0x984614F3CA6C6FD5UL)},false);

    [SkippableFact]
    public void RealBatchGate_ActualVertexAndPixelShaderAllEligibleLods() =>
        CompareModel("prop_am_gate_res_02a_frame",0x1061a69010L,new[]{
            ("ttdb_props_0_3",0xBF4399816A1FAF88UL),("ttdb_maps_3_7",0x528C40CA9226D2BBUL),
            ("ttdb_props_0_3",0x6126C5485E22F110UL),("ttdb_props_0_3",0x1080AF53B199B62CUL)},false,true);

    [SkippableFact]
    public void RealBatchChute_PaletteAndDirtAcrossLods() =>
        CompareModel("prop_am_construction_chute_01b",0x1056490010L,new[]{
            ("ttdb_props_0_3",0x6E181D81D907C4C4UL),("ttdb_maps_3_7",0x528C40CA9226D2BBUL),
            ("ttdb_props_2_3",0x872F9E656E0DADC6UL),("ttdb_props_0_3",0xF7ACED72F82AD618UL)},false,true,true);

    [SkippableFact]
    public void RealContainer_SecondaryTintAcrossLods() =>
        CompareModel("prop_am_container_flatrack_lowered",0x1077708010L,new[]{
            ("ttdb_props_1_3",0x73E2EC86EF59FAB1UL),("ttdb_props_0_3",0x61FE038C0CFA3860UL),
            ("ttdb_maps_0_7",0x4E4E2F7736D060E0UL),("ttdb_props_1_3",0x348C74CDE6158E99UL),
            ("ttdb_props_3_3",0x05AC530020E73923UL)},false,false,true,true);

    private static void CompareModel(string name,long offset,(string Store,ulong Hash)[] resources,bool strict,bool batch=false,bool palette=false,bool secondaryTint=false)
    {
        TestEnv.RequireGame();
        TestEnv.RequireDumps();
        new MaterialsIntegration { DumpsDir=TestEnv.DumpsDir }.Register(null);
        var (s,g)=TestEnv.OpenArchive("levels.rpf").LoadResourceSegments(offset);
        var d=Gta6DrawableDecoder.DecodeDrawable(s,g,name);
        var index=new Dictionary<ulong,Rpf9FileEntry>();
        var textures=new Dictionary<ulong,Texture>();
        void Load(string store,ulong hash)
        {
            var arc=TestEnv.OpenArchive(TestEnv.FindTtpf(store));
            var e=Assert.Single(arc.AllEntries.OfType<Rpf9FileEntry>(),x=>x.TextureInfo?.Hash64==hash);
            index[hash]=e; textures[hash]=DDSIO.GetTexture(arc.ExtractEtpfTextureWithMips(e));
        }
        foreach(var (store,hash) in resources)Load(store,hash);
        var piece=Gta6DrawableDecoder.BuildPiece(d,h=>textures.GetValueOrDefault(h),index,
            previewStandardDirt:true,previewBowlingWear:false,previewAuthoredBump:true,
            previewDirtRgNormals:true,previewDirtProperties:true,previewBatchDirt:batch,previewPropTint:palette,previewDirtSecondaryTint:secondaryTint,
            previewDirtUv:true,previewDirtVertexMask:true,previewAlbedoSrgb:true,previewDirtColorSpace:false);
        var colorPiece=Gta6DrawableDecoder.BuildPiece(d,h=>textures.GetValueOrDefault(h),index,
            previewStandardDirt:true,previewBowlingWear:false,previewAuthoredBump:true,
            previewDirtRgNormals:true,previewDirtProperties:true,previewBatchDirt:batch,previewPropTint:palette,previewDirtSecondaryTint:secondaryTint,
            previewDirtUv:true,previewDirtVertexMask:true,previewAlbedoSrgb:true,previewDirtColorSpace:true);
        var meshes=piece.AllModels.SelectMany(m=>m.Meshes)
            .Where(m=>m.ShaderInputs?.GetUInt32(JenkHash.GenHash("MeshPadding1"))==VantaStandardDirtShader.Marker
                && m.Textures[0]!=null && m.Textures[1]!=null && (palette?m.Textures[4]!=null:m.Textures[4]==null) && m.Textures[5]!=null && (batch?m.Textures[7]==null:m.Textures[7]!=null) && (!secondaryTint||m.Textures[6]!=null))
            .OrderByDescending(m=>m.VertexCount).ToArray();
        Assert.NotEmpty(meshes);
        var selected=strict?meshes.Take(1):meshes.GroupBy(m=>d.Geometries.First(g=>g.Name==m.Name).LodIndex).Select(g=>g.First());
        var descriptors=EmbeddedTextureDescriptors.FindReferenced(s,g.Length,d.EmbeddedTextures.Keys.ToHashSet());
        foreach(var mesh in selected){
            bool authoredPaletteSrgb=false;
            if(mesh.Textures[4]!=null){
                var rec=d.ShaderRecords[d.Geometries[mesh.Index].ShaderIndex];
                int slot=Array.IndexOf(rec.ParamHashes,0x2C8D7182u);
                Assert.True(slot>=0);
                var hash=d.ShaderSamplers[d.Geometries[mesh.Index].ShaderIndex][slot];
                Assert.True(descriptors.TryGetValue(hash,out var descriptor));
                authoredPaletteSrgb=descriptor.DxgiFormat==29;
                Assert.True(authoredPaletteSrgb);
            }
            CompareMesh(mesh,name,d.Geometries.First(g=>g.Name==mesh.Name).LodIndex,strict,batch,
                Assert.Single(colorPiece.AllModels.SelectMany(m=>m.Meshes),m=>m.Index==mesh.Index),authoredPaletteSrgb);
        }
    }

    private static void CompareMesh(Mesh mesh,string name,int lod,bool strict,bool batch,Mesh colorMesh,bool authoredPaletteSrgb)
    {
        Assert.Equal(80,mesh.VertexStride);
        const int size=256;
        using var device=new Device(DriverType.Warp);
        var ctx=device.ImmediateContext;
        var vsCode=CoreShaders.GetCode<ShaderCodeVS>("DefaultVSDEx").Bytecode;
        using var vs=new VertexShader(device,vsCode);
        using var ps=new PixelShader(device,VantaStandardDirtShader.Bytecode);
        using var layout=new InputLayout(device,vsCode,new[]{
            new InputElement("POSITION",0,Format.R32G32B32A32_Float,0,0),
            new InputElement("NORMAL",0,Format.R32G32B32_Float,16,0),
            new InputElement("COLOR",0,Format.R8G8B8A8_UNorm,28,0),
            new InputElement("COLOR",1,Format.R8G8B8A8_UNorm,32,0),
            new InputElement("COLOR",2,Format.R8G8B8A8_UNorm,36,0),
            new InputElement("TEXCOORD",0,Format.R32G32_Float,40,0),
            new InputElement("TEXCOORD",1,Format.R32G32_Float,48,0),
            new InputElement("TEXCOORD",2,Format.R32G32_Float,56,0),
            new InputElement("TANGENT",0,Format.R32G32B32A32_Float,64,0)
        });
        using var vb=Buffer.Create(device,BindFlags.VertexBuffer,mesh.VertexData);
        using var indices=Buffer.Create(device,BindFlags.IndexBuffer,mesh.Indices);
        // Same actual geometry for every pass. Orthographic view with a fixed slight
        // rotation reveals the face and sides; this is a G-buffer comparison, not lighting.
        var right=Vec.Normalize(new Vec(1,-0.45f,0));
        var up=strict?Vec.UnitZ:Vec.Normalize(new Vec(.45f,1,1));
        var forward=Vec.Cross(right,up);
        float[] lo={float.MaxValue,float.MaxValue,float.MaxValue};
        float[] hi={float.MinValue,float.MinValue,float.MinValue};
        for(int i=0;i<mesh.VertexCount;i++){
            int o=i*mesh.VertexStride;
            var p=new Vec(BitConverter.ToSingle(mesh.VertexData,o),BitConverter.ToSingle(mesh.VertexData,o+4),BitConverter.ToSingle(mesh.VertexData,o+8));
            float[] q={Vec.Dot(p,right),Vec.Dot(p,up),Vec.Dot(p,forward)};
            for(int j=0;j<3;j++){lo[j]=Math.Min(lo[j],q[j]);hi[j]=Math.Max(hi[j],q[j]);}
        }
        float scale=1.8f/Math.Max(hi[0]-lo[0],hi[1]-lo[1]);
        float depth=-0.8f/Math.Max(hi[2]-lo[2],0.001f);
        var inst=new float[92];
        for(int m=0;m<4;m++) for(int j=0;j<4;j++)inst[m*16+j*5]=1;
        inst[64]=inst[69]=inst[74]=1;inst[79]=.5f;
        inst[0]=right.X*scale;inst[1]=up.X*scale;inst[2]=forward.X*depth;
        inst[4]=right.Y*scale;inst[5]=up.Y*scale;inst[6]=forward.Y*depth;
        inst[8]=right.Z*scale;inst[9]=up.Z*scale;inst[10]=forward.Z*depth;
        inst[12]=-(hi[0]+lo[0])*scale/2;inst[13]=-(hi[1]+lo[1])*scale/2;inst[14]=0.9f-lo[2]*depth;
        using var ib=Buffer.Create(device,BindFlags.ConstantBuffer,inst);
        using var scene=Buffer.Create(device,BindFlags.ConstantBuffer,new uint[64]);
        var gpu=new List<RenderableTexture>();
        var slots=batch?new[]{(0,0),(1,1),(5,6)}:new[]{(0,0),(1,1),(5,6),(7,8)};
        bool hasControl=mesh.Textures[6]!=null;
        if(hasControl)slots=slots.Append((6,7)).ToArray();
        try
        {
            using var sampler=new SamplerState(device,new SamplerStateDescription{
                Filter=Filter.MinMagMipLinear,AddressU=TextureAddressMode.Wrap,AddressV=TextureAddressMode.Wrap,
                AddressW=TextureAddressMode.Wrap,ComparisonFunction=Comparison.Never,MaximumLod=float.MaxValue,MaximumAnisotropy=1});
            foreach(var (slot,reg) in slots){
                var t=new RenderableTexture(); gpu.Add(t);t.Init(mesh.Textures[slot]);t.Load(device);
                Assert.NotNull(t.ShaderResourceView);
                ctx.PixelShader.SetShaderResource(reg,t.ShaderResourceView);
                ctx.PixelShader.SetSampler(reg,sampler);
            }
            bool hasPalette=mesh.Textures[4]!=null;
            using var pointSampler=new SamplerState(device,new SamplerStateDescription{
                Filter=Filter.MinMagMipPoint,AddressU=TextureAddressMode.Clamp,AddressV=TextureAddressMode.Clamp,
                AddressW=TextureAddressMode.Clamp,ComparisonFunction=Comparison.Never,MaximumLod=float.MaxValue,MaximumAnisotropy=1});
            if(hasPalette){
                var tintGpu=new RenderableTexture();gpu.Add(tintGpu);tintGpu.Init(mesh.Textures[4]);tintGpu.Load(device);
                Assert.NotNull(tintGpu.ShaderResourceView);
                ctx.VertexShader.SetShaderResource(5,tintGpu.ShaderResourceView);
                ctx.VertexShader.SetSampler(5,pointSampler);
            }
            var desc=new Texture2DDescription{Width=size,Height=size,ArraySize=1,MipLevels=1,
                Format=Format.R8G8B8A8_UNorm,SampleDescription=new SampleDescription(1,0),
                BindFlags=BindFlags.RenderTarget | BindFlags.ShaderResource,Usage=ResourceUsage.Default};
            using var a=new Texture2D(device,desc); using var av=new RenderTargetView(device,a);
            var normalDesc=desc;
            normalDesc.Format=Format.R16G16B16A16_UNorm;
            using var n=new Texture2D(device,normalDesc); using var nv=new RenderTargetView(device,n);
            using var e=new Texture2D(device,desc); using var ev=new RenderTargetView(device,e);
            using var p=new Texture2D(device,desc); using var pv=new RenderTargetView(device,p);
            var hdrDesc=desc;
            hdrDesc.Format=Format.R32G32B32A32_Float;
            using var lit=new Texture2D(device,hdrDesc); using var lv=new RenderTargetView(device,lit);
            using var litSrv=new ShaderResourceView(device,lit);
            using var display=new Texture2D(device,desc); using var displayRtv=new RenderTargetView(device,display);
            using var eSrv=new ShaderResourceView(device,e);
            using var aSrv=new ShaderResourceView(device,a);
            using var nSrv=new ShaderResourceView(device,n);
            using var pSrv=new ShaderResourceView(device,p);
            desc.Format=Format.R32_Typeless;desc.BindFlags=BindFlags.DepthStencil | BindFlags.ShaderResource;
            using var z=new Texture2D(device,desc);
            using var zv=new DepthStencilView(device,z,new DepthStencilViewDescription{
                Format=Format.D32_Float,Dimension=DepthStencilViewDimension.Texture2D});
            using var zSrv=new ShaderResourceView(device,z,new ShaderResourceViewDescription{
                Format=Format.R32_Float,Dimension=ShaderResourceViewDimension.Texture2D,
                Texture2D=new ShaderResourceViewDescription.Texture2DResource{MipLevels=1}});
            desc.Format=Format.R8G8B8A8_UNorm;desc.BindFlags=BindFlags.None;desc.Usage=ResourceUsage.Staging;desc.CpuAccessFlags=CpuAccessFlags.Read;
            using var staging=new Texture2D(device,desc);
            var normalStageDesc=desc;normalStageDesc.Format=normalDesc.Format;
            using var normalStaging=new Texture2D(device,normalStageDesc);
            var hdrStageDesc=desc;hdrStageDesc.Format=hdrDesc.Format;
            using var hdrStaging=new Texture2D(device,hdrStageDesc);
            using var raster=new RasterizerState(device,new RasterizerStateDescription{
                CullMode=CullMode.None,FillMode=FillMode.Solid,IsDepthClipEnabled=true});
            using var ds=new DepthStencilState(device,new DepthStencilStateDescription{
                IsDepthEnabled=true,DepthWriteMask=DepthWriteMask.All,DepthComparison=Comparison.GreaterEqual,IsStencilEnabled=false});
            ctx.Rasterizer.State=raster;ctx.Rasterizer.SetViewport(0,0,size,size);
            ctx.OutputMerger.SetDepthStencilState(ds);
            ctx.InputAssembler.PrimitiveTopology=PrimitiveTopology.TriangleList;
            ctx.InputAssembler.InputLayout=layout;ctx.InputAssembler.SetVertexBuffers(0,new VertexBufferBinding(vb,80,0));
            ctx.InputAssembler.SetIndexBuffer(indices,Format.R16_UInt,0);
            ctx.VertexShader.Set(vs);ctx.PixelShader.Set(ps);
            ctx.VertexShader.SetConstantBuffer(0,ib);ctx.VertexShader.SetConstantBuffer(3,scene);
            byte[] Read(Texture2D src,int bytesPerPixel=4){
                var stage=bytesPerPixel==16?hdrStaging:bytesPerPixel==8?normalStaging:staging;
                ctx.CopyResource(src,stage);
                var m=ctx.MapSubresource(stage,0,MapMode.Read,SharpDX.Direct3D11.MapFlags.None);
                var bytes=new byte[size*size*bytesPerPixel];
                for(int row=0;row<size;row++)Marshal.Copy(m.DataPointer+row*m.RowPitch,bytes,row*size*bytesPerPixel,size*bytesPerPixel);
                ctx.UnmapSubresource(stage,0);return bytes;
            }
            byte[][] Draw(uint status,bool tint=true,bool vertexMask=false){
                var words=(byte[])mesh.ShaderInputs.Data.Clone();
                BitConverter.GetBytes(status).CopyTo(words,0);
                if(!tint)BitConverter.GetBytes(0u).CopyTo(words,36);
                BitConverter.GetBytes(vertexMask?1f:0f).CopyTo(words,64);
                using var c=Buffer.Create(device,BindFlags.ConstantBuffer,words);
                ctx.VertexShader.SetConstantBuffer(4,c);ctx.PixelShader.SetConstantBuffer(4,c);
                ctx.OutputMerger.SetRenderTargets(zv,new[]{av,nv,pv,ev});
                foreach(var rt in new[]{av,nv,pv,ev})ctx.ClearRenderTargetView(rt,new SharpDX.Mathematics.Interop.RawColor4(0,0,0,0));
                ctx.ClearDepthStencilView(zv,DepthStencilClearFlags.Depth,0,0);
                ctx.DrawIndexed(mesh.Indices.Length,0,0);
                ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);
                return new[]{Read(a),Read(n,8),Read(p),Read(e)};
            }
            // Real Vanta directional pass with fixed camera and light, no shadows.
            var lightVsCode=CoreShaders.GetCode<ShaderCodeVS>("LightDirectionalVS").Bytecode;
            using var lightVs=new VertexShader(device,lightVsCode);
            using var lightPs=new PixelShader(device,CoreShaders.GetCode<ShaderCodePS>("LightDirectionalPS").Bytecode);
            using var lightLayout=new InputLayout(device,lightVsCode,new[]{
                new InputElement("POSITION",0,Format.R32G32B32A32_Float,0,0)});
            using var quad=Buffer.Create(device,BindFlags.VertexBuffer,new float[]{-1,-1,0,1,-1,3,0,1,3,-1,0,1});
            using var noDepth=new DepthStencilState(device,new DepthStencilStateDescription{
                IsDepthEnabled=false,DepthWriteMask=DepthWriteMask.Zero,DepthComparison=Comparison.Always});
            var lp=new float[56];
            for(int j=0;j<4;j++)lp[j*5]=1;
            var mat=new System.Numerics.Matrix4x4(inst[0],inst[1],inst[2],inst[3],inst[4],inst[5],inst[6],inst[7],
                inst[8],inst[9],inst[10],inst[11],inst[12],inst[13],inst[14],inst[15]);
            Assert.True(System.Numerics.Matrix4x4.Invert(mat,out var inv));
            var cam=right*((lo[0]+hi[0])/2)+up*((lo[1]+hi[1])/2)+forward*(lo[2]-3/scale);
            inv.M41-=cam.X;inv.M42-=cam.Y;inv.M43-=cam.Z;
            new float[]{inv.M11,inv.M12,inv.M13,inv.M14,inv.M21,inv.M22,inv.M23,inv.M24,
                inv.M31,inv.M32,inv.M33,inv.M34,inv.M41,inv.M42,inv.M43,inv.M44}.CopyTo(lp,16);
            lp[43]=1;
            var lightDir=Vec.Normalize(forward-right*0.15f-up*0.25f);
            lp[44]=lightDir.X;lp[45]=lightDir.Y;lp[46]=lightDir.Z;
            lp[48]=lp[49]=lp[50]=1;
            using var lc=Buffer.Create(device,BindFlags.ConstantBuffer,lp);
            using var ambientPs=new PixelShader(device,CoreShaders.GetCode<ShaderCodePS>("LightAmbientPS").Bytecode);
            // Non-IBL fallback, neutral SSAO (null t5 returns 0), fixed ambient coefficients.
            var ap=new float[72];
            Array.Copy(lp,ap,44);
            for(int j=0;j<3;j++){ap[44+j]=0.28f;ap[48+j]=0.28f;ap[52+j]=0.28f;ap[56+j]=0.28f;}
            using var ac=Buffer.Create(device,BindFlags.ConstantBuffer,ap);
            var iblAp=(float[])ap.Clone();iblAp[37]=BitConverter.UInt32BitsToSingle(1);
            using var iblAc=Buffer.Create(device,BindFlags.ConstantBuffer,iblAp);
            // Controlled environment fixture: actual cubemap resources and five
            // prefilled specular mips, not an authored or prefiltered game environment.
            var cubeDesc=new Texture2DDescription{Width=16,Height=16,ArraySize=6,MipLevels=1,
                Format=Format.R32G32B32A32_Float,SampleDescription=new SampleDescription(1,0),
                BindFlags=BindFlags.RenderTarget|BindFlags.ShaderResource,Usage=ResourceUsage.Default,
                OptionFlags=ResourceOptionFlags.TextureCube};
            using var irrCube=new Texture2D(device,cubeDesc);using var irrSrv=new ShaderResourceView(device,irrCube);
            cubeDesc.MipLevels=5;
            using var specCube=new Texture2D(device,cubeDesc);using var specSrv=new ShaderResourceView(device,specCube);
            void FillFace(Texture2D cube,int mip,int face,float r,float g,float b){
                using var rt=new RenderTargetView(device,cube,new RenderTargetViewDescription{
                    Format=Format.R32G32B32A32_Float,Dimension=RenderTargetViewDimension.Texture2DArray,
                    Texture2DArray=new RenderTargetViewDescription.Texture2DArrayResource{MipSlice=mip,FirstArraySlice=face,ArraySize=1}});
                ctx.ClearRenderTargetView(rt,new SharpDX.Mathematics.Interop.RawColor4(r,g,b,1));
            }
            for(int face=0;face<6;face++){
                FillFace(irrCube,0,face,.25f,.28f,.32f);
                for(int mip=0;mip<5;mip++){
                    float contrast=1-mip/4f;
                    float strength=.28f+contrast*(face==0||face==4?.9f:.08f);
                    FillFace(specCube,mip,face,strength*(face==0?1.25f:1),strength,strength*(face==4?1.35f:1));
                }
            }
            var lutDesc=new Texture2DDescription{Width=1,Height=1,ArraySize=1,MipLevels=1,
                Format=Format.R16G16_Float,SampleDescription=new SampleDescription(1,0),
                BindFlags=BindFlags.RenderTarget|BindFlags.ShaderResource,Usage=ResourceUsage.Default};
            using var lut=new Texture2D(device,lutDesc);using var lutRt=new RenderTargetView(device,lut);using var lutSrv=new ShaderResourceView(device,lut);
            ctx.ClearRenderTargetView(lutRt,new SharpDX.Mathematics.Interop.RawColor4(.75f,.025f,0,0));
            var blendDesc=new BlendStateDescription();
            blendDesc.RenderTarget[0]=new RenderTargetBlendDescription{
                IsBlendEnabled=true,SourceBlend=BlendOption.SourceAlpha,DestinationBlend=BlendOption.One,
                BlendOperation=BlendOperation.Add,SourceAlphaBlend=BlendOption.One,
                DestinationAlphaBlend=BlendOption.One,AlphaBlendOperation=BlendOperation.Add,
                RenderTargetWriteMask=ColorWriteMaskFlags.All};
            using var additive=new BlendState(device,blendDesc);
            using var hdrVs=new VertexShader(device,CoreShaders.GetCode<ShaderCodeVS>("HDRFinalVS").Bytecode);
            using var hdrPs=new PixelShader(device,CoreShaders.GetCode<ShaderCodePS>("HDRFinalPS").Bytecode);
            using var hdrLayout=new InputLayout(device,CoreShaders.GetCode<ShaderCodeVS>("HDRFinalVS").Bytecode,new[]{
                new InputElement("POSITION",0,Format.R32G32B32A32_Float,0,0)});
            using var exposure=Buffer.Create(device,BindFlags.ShaderResource,new[]{0.25f},4,
                ResourceUsage.Default,CpuAccessFlags.None,ResourceOptionFlags.BufferStructured,4);
            using var exposureSrv=new ShaderResourceView(device,exposure,new ShaderResourceViewDescription{
                Format=Format.Unknown,Dimension=ShaderResourceViewDimension.Buffer,
                Buffer=new ShaderResourceViewDescription.BufferResource{ElementCount=1}});
            var hp=new float[72];hp[0]=1;hp[1]=0.01f;hp[2]=1000; // mode 0; bloom/flares off
            using var hc=Buffer.Create(device,BindFlags.ConstantBuffer,hp);
            byte[] ToneMap(){
                ctx.OutputMerger.SetRenderTargets(displayRtv);
                ctx.OutputMerger.SetBlendState(null);
                ctx.InputAssembler.InputLayout=hdrLayout;
                ctx.VertexShader.Set(hdrVs);ctx.PixelShader.Set(hdrPs);
                ctx.PixelShader.SetConstantBuffer(0,hc);
                ctx.PixelShader.SetShaderResources(0,litSrv,exposureSrv,null);
                ctx.PixelShader.SetSampler(0,sampler);ctx.PixelShader.SetSampler(1,sampler);
                ctx.Draw(3,0);
                ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);
                ctx.PixelShader.SetShaderResources(0,new ShaderResourceView[3]);
                return Read(display);
            }
            (byte[] Direct,byte[] Combined,byte[] Hdr) Light(bool ibl=false){
                ctx.OutputMerger.SetDepthStencilState(noDepth);
                ctx.OutputMerger.SetRenderTargets(lv);
                ctx.ClearRenderTargetView(lv,new SharpDX.Mathematics.Interop.RawColor4(0,0,0,0));
                ctx.InputAssembler.InputLayout=lightLayout;
                ctx.InputAssembler.SetVertexBuffers(0,new VertexBufferBinding(quad,16,0));
                ctx.VertexShader.Set(lightVs);ctx.PixelShader.Set(lightPs);
                ctx.PixelShader.SetConstantBuffer(0,lc);
                ctx.PixelShader.SetShaderResources(0,zSrv,aSrv,nSrv,pSrv);
                ctx.Draw(3,0);
                ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);
                ctx.PixelShader.SetShaderResources(0,new ShaderResourceView[4]);
                var direct=ToneMap();
                ctx.OutputMerger.SetRenderTargets(lv);
                ctx.OutputMerger.SetBlendState(additive);
                ctx.InputAssembler.InputLayout=lightLayout;
                ctx.VertexShader.Set(lightVs);ctx.PixelShader.Set(ambientPs);
                ctx.PixelShader.SetConstantBuffer(0,ibl?iblAc:ac);
                ctx.PixelShader.SetShaderResources(0,zSrv,aSrv,nSrv,pSrv,eSrv,null,ibl?irrSrv:null,ibl?specSrv:null,ibl?lutSrv:null);
                for(int slot=5;slot<=8;slot++)ctx.PixelShader.SetSampler(slot,sampler);
                ctx.Draw(3,0);
                ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);
                ctx.OutputMerger.SetBlendState(null);
                ctx.PixelShader.SetShaderResources(0,new ShaderResourceView[9]);
                var linear=Read(lit,16);
                var combined=ToneMap();
                ctx.PixelShader.SetShaderResources(0,new ShaderResourceView[9]);
                for(int i=0;i<slots.Length;i++)ctx.PixelShader.SetShaderResource(slots[i].Item2,gpu[i].ShaderResourceView);
                ctx.OutputMerger.SetDepthStencilState(ds);
                ctx.InputAssembler.InputLayout=layout;
                ctx.InputAssembler.SetVertexBuffers(0,new VertexBufferBinding(vb,80,0));
                ctx.VertexShader.Set(vs);ctx.PixelShader.Set(ps);
                return (direct,combined,linear);
            }
            var untinted=hasPalette?Draw(1|2,false):null;
            var untintedIbl=hasPalette?Light(true).Combined:null;
            var baseline=Draw(1|2); var litBase=Light();var iblBase=Light(true);
            if(hasPalette){
                int tintedPixels=0;
                for(int i=0;i<baseline[0].Length;i+=4)
                    if(baseline[0][i+3]!=0&&!baseline[0].AsSpan(i,3).SequenceEqual(untinted[0].AsSpan(i,3)))tintedPixels++;
                Assert.True(tintedPixels>0);
                Assert.Equal(untinted[1],baseline[1]);Assert.Equal(untinted[2],baseline[2]);
                System.Console.WriteLine($"REAL_PALETTE {mesh.Name} tintedPixels={tintedPixels}");
            }
            var dirt=Draw(1|2|32); var litDirt=Light();var iblDirt=Light(true);
            var properties=Draw(batch?35u:163u); var litProperties=Light();var iblProperties=Light(true);
            Assert.Equal(litProperties.Direct,iblProperties.Direct);
            byte[] maskedIbl=null;
            if(hasControl){
                var masked=Draw(227u);maskedIbl=Light(true).Combined;
                int changed=0;
                for(int i=0;i<masked[0].Length;i+=4)
                    if(masked[0][i+3]!=0&&!masked[0].AsSpan(i,3).SequenceEqual(properties[0].AsSpan(i,3)))changed++;
                Assert.True(changed>0);
                Assert.Equal(properties[1],masked[1]);Assert.Equal(properties[2],masked[2]);Assert.Equal(properties[3],masked[3]);
                System.Console.WriteLine($"REAL_SECONDARY_TINT {mesh.Name} changed={changed}");
            }
            // Same actual texture and geometry. Isolate the preview's secondary
            // control channels, then independently perturb UV0, UV1 and vertex alpha.
            // This is a Vanta shader test, not native GTA material equivalence.
            if(hasControl && !batch){
                var source=mesh.Textures[6];
                var rgba=DDSIO.GetPixels(source,0); // BGRA
                Assert.Equal(source.Width*source.Height*4,rgba.Length);
                var original=gpu[Array.FindIndex(slots,x=>x.Item2==7)];
                RenderableTexture Upload(byte[] bytes){
                    var t=new RenderableTexture();
                    t.Init(Texture.Create("rc3_secondary_probe",source.Width,source.Height,TextureFormat.A8R8G8B8,bytes,false,TextureSamplerPreset.PointClamp));
                    t.Load(device);Assert.NotNull(t.ShaderResourceView);return t;
                }
                byte[][] Probe(byte[] bytes,bool tint=true,bool wear=true){
                    var t=Upload(bytes);
                    try{
                        ctx.PixelShader.SetShaderResource(7,t.ShaderResourceView);
                        return Draw(227u,tint,wear);
                    }finally{ctx.PixelShader.SetShaderResource(7,original.ShaderResourceView);t.Unload();}
                }
                int Changed(byte[] x,byte[] y)=>Enumerable.Range(0,x.Length/4).Count(i=>!x.AsSpan(4*i,3).SequenceEqual(y.AsSpan(4*i,3)));
                void SameAux(byte[][] x,byte[][] y){for(int k=1;k<4;k++)Assert.Equal(x[k],y[k]);}
                var sourceMip=Probe(rgba);var repeat=Probe(rgba);
                for(int k=0;k<4;k++)Assert.Equal(sourceMip[k],repeat[k]);
                var rgb=(byte[])rgba.Clone();var zero=(byte[])rgba.Clone();var one=(byte[])rgba.Clone();
                for(int i=0;i<rgba.Length;i+=4){
                    rgb[i]=(byte)(255-rgb[i]);rgb[i+1]=(byte)(255-rgb[i+1]);rgb[i+2]=(byte)(255-rgb[i+2]);
                    zero[i+3]=0;one[i+3]=255;
                }
                var rgbOnly=Probe(rgb);for(int k=0;k<4;k++)Assert.Equal(sourceMip[k],rgbOnly[k]);
                var a0=Probe(zero);var a1=Probe(one);SameAux(a0,a1);
                Assert.True(Changed(a0[0],a1[0])>0);
                var a0off=Probe(zero,tint:false);var a1off=Probe(one,tint:false);
                for(int k=0;k<4;k++)Assert.Equal(a0off[k],a1off[k]);
                // Each altered vertex buffer is compared as its own matched pair,
                // avoiding attributing changes in diffuse/normal UV0 to the secondary.
                foreach(string axis in new[]{"uv0","uv1","vertexAlpha"}){
                    var bytes=(byte[])mesh.VertexData.Clone();
                    for(int i=0;i<mesh.VertexCount;i++){
                        int o=i*80;
                        if(axis=="vertexAlpha"){bytes[o+39]=0;continue;}
                        int pos=o+(axis=="uv0"?40:48);
                        BitConverter.GetBytes(BitConverter.ToSingle(bytes,pos)+.375f).CopyTo(bytes,pos);
                    }
                    using var alternate=Buffer.Create(device,BindFlags.VertexBuffer,bytes);
                    ctx.InputAssembler.SetVertexBuffers(0,new VertexBufferBinding(alternate,80,0));
                    var lowProbe=Probe(zero);var highProbe=Probe(one);SameAux(lowProbe,highProbe);
                    var m0=Probe(zero,tint:false);var m1=Probe(one,tint:false);
                    for(int k=0;k<4;k++)Assert.Equal(m0[k],m1[k]);
                    ctx.InputAssembler.SetVertexBuffers(0,new VertexBufferBinding(vb,80,0));
                    System.Console.WriteLine($"RC3_SECONDARY_AXIS {mesh.Name} {axis} tintChanged={Changed(lowProbe[0],highProbe[0])} tintOff=0");
                }
                // Restore actual resource + authored input and check exact repeat.
                var restored=Draw(227u,vertexMask:true);var restored2=Draw(227u,vertexMask:true);
                for(int k=0;k<4;k++)Assert.Equal(restored[k],restored2[k]);
                System.Console.WriteLine($"RC3_SECONDARY_CHANNEL {mesh.Name} {source.Width}x{source.Height} rgbChanged=0 alphaChanged={Changed(a0[0],a1[0])} authoredVsZero={Changed(sourceMip[0],a0[0])} authoredVsOne={Changed(sourceMip[0],a1[0])} baselineNoise=0");
            }
            byte[] integratedIbl=null;
            if(hasControl && !batch){
                Assert.Equal(1f,BitConverter.ToSingle(mesh.ShaderInputs.Data,64));
                var combined=Draw(227u,vertexMask:true);
                integratedIbl=Light(true).Combined;
                int changed=0;
                for(int i=0;i<combined[0].Length;i+=4)
                    if(combined[0][i+3]!=0&&!combined[0].AsSpan(i,3).SequenceEqual(properties[0].AsSpan(i,3)))changed++;
                Assert.True(changed>0);
                Assert.Equal(properties[1],combined[1]);Assert.Equal(properties[2],combined[2]);Assert.Equal(properties[3],combined[3]);
                Assert.True(Enumerable.Range(0,integratedIbl.Length/4).Any(i=>!integratedIbl.AsSpan(i*4,3).SequenceEqual(iblProperties.Combined.AsSpan(i*4,3))));
                System.Console.WriteLine($"REAL_INTEGRATED_MASKS {mesh.Name} changed={changed}");
            }
            byte[] vertexMaskIbl=null;
            if(!batch){
                var vm=Draw(163u,vertexMask:true);vertexMaskIbl=Light(true).Combined;
                int changed=0;
                for(int i=0;i<vm[0].Length;i+=4)
                    if(vm[0][i+3]!=0&&!vm[0].AsSpan(i,3).SequenceEqual(properties[0].AsSpan(i,3)))changed++;
                Assert.Equal(properties[1],vm[1]);Assert.Equal(properties[2],vm[2]);Assert.Equal(properties[3],vm[3]);
                System.Console.WriteLine($"REAL_VERTEX_MASK {mesh.Name} changed={changed}");
            }
            // Same actual mesh, geometry, camera, tint and lighting. Only the two
            // authored diffuse SRVs differ. The full native colour equation is not claimed.
            Assert.Equal(mesh.VertexData,colorMesh.VertexData);Assert.Equal(mesh.Indices,colorMesh.Indices);
            var colorStatus=batch?35u:hasControl?227u:163u;
            var linearBase=Draw(colorStatus,vertexMask:!batch);var linearLit=Light(true).Combined;
            var replacements=new List<(int Index,RenderableTexture Old,RenderableTexture New)>();
            for(int k=0;k<slots.Length;k++){
                var (slot,reg)=slots[k];
                if(slot is not(0 or 5)||ReferenceEquals(mesh.Textures[slot],colorMesh.Textures[slot]))continue;
                Assert.Same(mesh.Textures[slot].Data,colorMesh.Textures[slot].Data);
                var t=new RenderableTexture();t.Init(colorMesh.Textures[slot]);t.Load(device);
                Assert.NotNull(t.ShaderResourceView);
                replacements.Add((k,gpu[k],t));gpu[k]=t;ctx.PixelShader.SetShaderResource(reg,t.ShaderResourceView);
            }
            var srgbDraw=Draw(colorStatus,vertexMask:!batch);var srgbLit=Light(true).Combined;
            for(int k=1;k<4;k++)Assert.Equal(linearBase[k],srgbDraw[k]);
            // Diagnostic only: compare vertex sampling of the same indexed
            // palette bytes in linear and sRGB views, holding diffuse views fixed.
            byte[] paletteSrgbLit=null;
            if(hasPalette && authoredPaletteSrgb){
                var oldPalette=mesh.Textures[4];
                Assert.Equal(TextureFormat.A8R8G8B8,oldPalette.Format);
                var candidate=Texture.Create(oldPalette.Name+"_SRGB_TEST",oldPalette.Width,oldPalette.Height,
                    TextureFormat.A8R8G8B8SRGB,oldPalette.Data,genmips:false,TextureSamplerPreset.PointClamp);
                Assert.Same(oldPalette.Data,candidate.Data);
                var tintView=new RenderableTexture();tintView.Init(candidate);tintView.Load(device);
                try {
                    Assert.NotNull(tintView.ShaderResourceView);
                    ctx.VertexShader.SetShaderResource(5,tintView.ShaderResourceView);
                    var paletteSrgb=Draw(colorStatus,vertexMask:!batch);
                    paletteSrgbLit=Light(true).Combined;
                    for(int k=1;k<4;k++)Assert.Equal(srgbDraw[k],paletteSrgb[k]);
                    int changed=0;
                    for(int i=0;i<srgbDraw[0].Length;i+=4){
                        Assert.Equal(srgbDraw[0][i+3],paletteSrgb[0][i+3]);
                        if(srgbDraw[0][i+3]!=0&&!srgbDraw[0].AsSpan(i,3).SequenceEqual(paletteSrgb[0].AsSpan(i,3)))changed++;
                    }
                    Assert.True(changed>0);
                    var noTintSrgb=Draw(colorStatus,tint:false,vertexMask:!batch);
                    ctx.VertexShader.SetShaderResource(5,gpu[^1].ShaderResourceView);
                    var noTintLinear=Draw(colorStatus,tint:false,vertexMask:!batch);
                    for(int k=0;k<4;k++)Assert.Equal(noTintLinear[k],noTintSrgb[k]);
                    System.Console.WriteLine($"REAL_PALETTE_SRGB {mesh.Name} changed={changed} originalDxgi=29 noTintEqual=true");
                }finally{ctx.VertexShader.SetShaderResource(5,gpu[^1].ShaderResourceView);tintView.Unload();}
            }
            int changedColor=0, changedLit=0;
            for(int i=0;i<linearBase[0].Length;i+=4){
                Assert.Equal(linearBase[0][i+3],srgbDraw[0][i+3]);
                if(linearBase[0][i+3]!=0&&!linearBase[0].AsSpan(i,3).SequenceEqual(srgbDraw[0].AsSpan(i,3)))changedColor++;
                if(!linearLit.AsSpan(i,3).SequenceEqual(srgbLit.AsSpan(i,3)))changedLit++;
            }
            foreach(var (k,old,t) in replacements){
                gpu[k]=old;ctx.PixelShader.SetShaderResource(slots[k].Item2,old.ShaderResourceView);t.Unload();
            }
            if(replacements.Count>0)Assert.True(changedColor>0,$"{mesh.Name}: no changed color pixels");
            else Assert.Equal(0,changedColor);
            System.Console.WriteLine($"REAL_COLORSPACE {mesh.Name} restored={replacements.Count} albedoChanged={changedColor} hdrChanged={changedLit}");
            int iblChanged=0,iblPbrChanged=0;
            int coverage=0,dirtChanged=0,propertiesChanged=0,litChanged=0,litNonzero=0,ambientChanged=0,finalChanged=0;
            double hdrSum=0, hdrMax=0;
            for(int i=0;i<baseline[0].Length;i+=4){
                if(baseline[0][i+3]==0)continue;
                coverage++;
                if(!litProperties.Combined.AsSpan(i,3).SequenceEqual(iblProperties.Combined.AsSpan(i,3)))iblChanged++;
                if(!iblDirt.Combined.AsSpan(i,3).SequenceEqual(iblProperties.Combined.AsSpan(i,3)))iblPbrChanged++;
                for(int c=0;c<3;c++){float v=BitConverter.ToSingle(iblProperties.Hdr,i*4+c*4);Assert.True(float.IsFinite(v)&&v>=0);}
                if(litProperties.Direct[i]+litProperties.Direct[i+1]+litProperties.Direct[i+2]>0)litNonzero++;
                if(!litDirt.Direct.AsSpan(i,3).SequenceEqual(litProperties.Direct.AsSpan(i,3)))litChanged++;
                if(!litProperties.Direct.AsSpan(i,3).SequenceEqual(litProperties.Combined.AsSpan(i,3)))ambientChanged++;
                if(!litDirt.Combined.AsSpan(i,3).SequenceEqual(litProperties.Combined.AsSpan(i,3)))finalChanged++;
                for(int c=0;c<3;c++){
                    float v=BitConverter.ToSingle(litProperties.Hdr,i*4+c*4);
                    Assert.True(float.IsFinite(v) && v>=0);
                    hdrSum+=v;hdrMax=Math.Max(hdrMax,v);
                }
                if(!baseline[0].AsSpan(i,3).SequenceEqual(dirt[0].AsSpan(i,3)))dirtChanged++;
                if(!dirt[2].AsSpan(i,2).SequenceEqual(properties[2].AsSpan(i,2)))propertiesChanged++;
            }
            Assert.True(coverage>(batch?100:1000),$"coverage={coverage}");
            System.Console.WriteLine($"MODEL_LOD {name} lod={lod} mesh={mesh.Name}");
            Assert.True(iblChanged>coverage/2,$"iblChanged={iblChanged}");
            if(batch)Assert.Equal(0,iblPbrChanged);else Assert.True(iblPbrChanged>coverage/2,$"iblPbrChanged={iblPbrChanged}");
            System.Console.WriteLine($"REAL_IBL coverage={coverage} environmentChanged={iblChanged} pbrChanged={iblPbrChanged}");
            Assert.True(litNonzero>coverage/2,$"litNonzero={litNonzero}");
            if(batch)Assert.Equal(0,litChanged);else Assert.True(litChanged>coverage/2,$"litChanged={litChanged}");
            Assert.True(ambientChanged>coverage/2,$"ambientChanged={ambientChanged}");
            if(batch)Assert.Equal(0,finalChanged);else Assert.True(finalChanged>coverage/2,$"finalChanged={finalChanged}");
            System.Console.WriteLine($"HDR_AMBIENT coverage={coverage} ambientChanged={ambientChanged} finalChanged={finalChanged} mean={hdrSum/(coverage*3):F5} max={hdrMax:F5}");
            System.Console.WriteLine($"DIRECTIONAL_LIGHT pixelsNonzero={litNonzero} propertiesChanged={litChanged} coverage={coverage}");
            if(strict||batch)Assert.True(dirtChanged>0,$"dirt pixels={dirtChanged}");
            if(batch)Assert.Equal(0,propertiesChanged);else Assert.True(propertiesChanged>0,$"properties pixels={propertiesChanged}");
            Assert.Equal(dirt[0],properties[0]);Assert.Equal(dirt[1],properties[1]);Assert.Equal(dirt[3],properties[3]);
            System.Console.WriteLine($"REAL_DRAW {mesh.Name} vertices={mesh.VertexCount} indices={mesh.Indices.Length} coverage={coverage} dirtChanged={dirtChanged} propertiesChanged={propertiesChanged}");
            var output=Environment.GetEnvironmentVariable("VANTA_TEST_MATERIAL_DRAW_DIR");
            if(!string.IsNullOrWhiteSpace(output)){
                Directory.CreateDirectory(output);
                void Save(string capture,byte[] rgba){
                    // Dependency-free 24-bit BMP (256px rows need no padding).
                    using var writer=new BinaryWriter(File.Create(Path.Combine(output,(strict?capture:mesh.Name+"-lod"+lod+"-"+capture.Replace("electricbox-",""))+".bmp")));
                    writer.Write((ushort)0x4d42);writer.Write(54+size*size*3);
                    writer.Write(0);writer.Write(54);writer.Write(40);
                    writer.Write(size);writer.Write(size);writer.Write((ushort)1);writer.Write((ushort)24);
                    writer.Write(0);writer.Write(size*size*3);writer.Write(0);writer.Write(0);writer.Write(0);writer.Write(0);
                    for(int y=size-1;y>=0;y--)for(int x=0;x<size;x++){
                        int i=(y*size+x)*4;
                        writer.Write(rgba[i+2]);writer.Write(rgba[i+1]);writer.Write(rgba[i]);
                    }
                }
                Save("electricbox-base-albedo",baseline[0]);Save("electricbox-dirt-albedo",dirt[0]);
                Save("electricbox-normal",Enumerable.Range(0,properties[1].Length/2).Select(i=>(byte)(BitConverter.ToUInt16(properties[1],2*i)/257)).ToArray());Save("electricbox-base-properties",dirt[2]);Save("electricbox-mapped-properties",properties[2]);
                Save("electricbox-lit-base",litBase.Direct);Save("electricbox-lit-dirt",litDirt.Direct);Save("electricbox-lit-pbr",litProperties.Direct);
                Save("electricbox-hdr-base",litBase.Combined);Save("electricbox-hdr-dirt",litDirt.Combined);Save("electricbox-hdr-pbr",litProperties.Combined);
                if(hasPalette)Save("electricbox-ibl-untinted",untintedIbl);
                if(hasControl)Save("electricbox-ibl-masked",maskedIbl);
                if(vertexMaskIbl!=null)Save("electricbox-ibl-vertexmask",vertexMaskIbl);
                if(integratedIbl!=null)Save("electricbox-ibl-integrated",integratedIbl);
                Save("electricbox-colorspace-linear",linearLit);Save("electricbox-colorspace-authored",srgbLit);
                Save("electricbox-colorspace-albedo-linear",linearBase[0]);Save("electricbox-colorspace-albedo-authored",srgbDraw[0]);
                if(paletteSrgbLit!=null){Save("electricbox-palette-linear",srgbLit);Save("electricbox-palette-srgb",paletteSrgbLit);}
                Save("electricbox-ibl-base",iblBase.Combined);Save("electricbox-ibl-dirt",iblDirt.Combined);Save("electricbox-ibl-pbr",iblProperties.Combined);
            }
        }
        finally {ctx.ClearState();foreach(var t in gpu)t.Unload();}
    }
}
