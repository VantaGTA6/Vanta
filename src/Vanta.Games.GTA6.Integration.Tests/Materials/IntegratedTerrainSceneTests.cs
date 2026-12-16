using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using Vanta.Core.Engine;
using Vanta.Core.Rendering;
using Vanta.Core.Rendering.DirectX;
using Vanta.Core.Shaders;
using Vanta.Core.Utilities;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;
using SharpDX.DXGI;
using SharpDX.Mathematics.Interop;
using Xunit;
using Device = SharpDX.Direct3D11.Device;
using Buffer = SharpDX.Direct3D11.Buffer;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

/// <summary>Original geometric scene. The authored VS only supplies deterministic clip positions
/// and UVs. All terrain, decal, deferred light and reflection pixel/compute stages are product code.</summary>
public class IntegratedTerrainSceneTests
{

    static Texture FloatTexture(string name,int width,int height,params float[] f)
    {
        var bytes=new byte[f.Length*4];System.Buffer.BlockCopy(f,0,bytes,0,bytes.Length);
        return Texture.Create(name,(ushort)width,(ushort)height,TextureFormat.R32G32B32A32F,bytes,false,TextureSamplerPreset.PointClamp);
    }
    static Texture Solid(float r,float g,float b,float a=1)=>FloatTexture("original solid",1,1,r,g,b,a);
    static Mesh Terrain(DefaultShader shader,bool pages)
    {
        var inputs=shader.CreateShaderInputs();
        inputs.SetUInt32(JenkHash.GenHash("MeshPadding1"),VantaFourLayerShader.Marker);
        inputs.SetFloat4(JenkHash.GenHash("NoiseSettings"),new Vector4(1,1,0,0));
        inputs.SetFloat4(JenkHash.GenHash("DecalMasks"),new Vector4(1,1,0,0));
        inputs.SetFloat4(JenkHash.GenHash("ParamsMasks"),Vector4.One);
        inputs.SetFloat(JenkHash.GenHash("MeshSmoothness"),.85f);
        inputs.SetFloat(JenkHash.GenHash("MeshMetallicity"),.5f);
        var t=new Texture[17];
        t[0]=Solid(.12f,.23f,.34f);t[3]=Solid(.25f,.25f,.25f);
        t[5]=Solid(.2f,.3f,.2f);t[6]=Solid(.36f,.28f,.12f);t[7]=Solid(.6f,.2f,.1f);
        for(int i=0;i<4;i++)t[12+i]=Solid(0,0,i==2?1:.01f);
        t[16]=FloatTexture("height params",4,1,0,0,0,0,1,1,1,1,.2f,.2f,.2f,.2f,1,1,1,1);
        var mesh=new Mesh{Shader=shader,ShaderInputs=inputs,Textures=t};
        if(pages)
        {
            Vector4[] Fill(Vector4 c)=>Enumerable.Repeat(c,16).ToArray();
            var set=new TerrainPreviewPages(4,2,4,[new TerrainPreviewPage(0,0,Fill(new(.12f,.55f,.8f,1))),
                new TerrainPreviewPage(2,0,Fill(new(.7f,.28f,.06f,1))),
                new TerrainPreviewPage(3,1,Fill(new(.05f,.72f,.2f,1)),.65f)]);
            set.Attach(mesh);
        }
        return mesh;
    }
    static byte[] Compile(string src,string name,string profile)
        => (byte[])typeof(VantaTwoLayerShader).GetMethod("CompileSource",BindingFlags.NonPublic|BindingFlags.Static)
            .Invoke(null,new object[]{src,name,profile});
    const string TerrainVS="""
        struct Out {float4 pos:SV_POSITION;float3 n:NORMAL0;float4 tint:COLOR0;
        float4 control:COLOR1;float4 rawColor:COLOR2;float2 uv0:TEXCOORD0;float2 uv1:TEXCOORD1;
        float2 uv2:TEXCOORD2;float4 tangent:TEXCOORD3;float3 bitangent:TEXCOORD4;};
        Out Main(uint id:SV_VertexID) {
            Out o;
            uint j=id%6;bool left=id<6;
            float2 q=float2(j==2||j==3||j==5?1:0,j==1||j==4||j==5?1:0);
            float2 uv=float2(q.x*.5+(left?0:.5),q.y);
            o.pos=float4(uv.x*2-1,1-uv.y*2,left?.5:1.0/3.0,1);
            o.n=left?float3(.9238795,0,.3826834):float3(0,0,1);
            o.tint=1;o.control=float4(.25,.25,.25,1);o.rawColor=1;
            o.uv0=o.uv1=uv;o.uv2=0;o.tangent=left?float4(.3826834,0,-.9238795,1):float4(1,0,0,1);o.bitangent=float3(0,1,0);
            return o;
        }
        """;
    const string DecalVS="""
        struct O{float4 p:SV_POSITION;float3 n:NORMAL0;float4 c:COLOR0;float2 uv:TEXCOORD0;
        float4 t:TEXCOORD1;float3 b:TEXCOORD2;float4 d:TEXCOORD3;float4 w:TEXCOORD4;};
        O Main(uint id:SV_VertexID){O o;float2 uv=float2(id==2?1:0,id==1?1:0);
        float2 screen=float2(.57+uv.x*.35,.20+uv.y*.60);
        o.p=float4(screen.x*2-1,1-screen.y*2,.34,1);o.n=float3(0,0,1);o.c=float4(1,1,1,1);
        o.uv=uv;o.t=float4(1,0,0,1);o.b=float3(0,1,0);o.d=float4(0,0,1,1);o.w=float4(uv,1,1);return o;}
        """;
    const string OccluderVS="""
        struct Out {float4 pos:SV_POSITION;float3 n:NORMAL0;float4 tint:COLOR0;
        float4 control:COLOR1;float4 rawColor:COLOR2;float2 uv0:TEXCOORD0;float2 uv1:TEXCOORD1;
        float2 uv2:TEXCOORD2;float4 tangent:TEXCOORD3;float3 bitangent:TEXCOORD4;};
        Out Main(uint id:SV_VertexID) {
            Out o;uint j=id%6;float2 q=float2(j==2||j==3||j==5?1:0,j==1||j==4||j==5?1:0);
            float2 screen=float2(.62+q.x*.08,.28+q.y*.12);
            o.pos=float4(screen.x*2-1,1-screen.y*2,.8,1);
            o.n=float3(0,0,1);o.tint=1;o.control=float4(.25,.25,.25,1);o.rawColor=1;
            o.uv0=o.uv1=q;o.uv2=0;o.tangent=float4(1,0,0,1);o.bitangent=float3(0,1,0);
            return o;
        }
        """;    static float[] ReadFloat(Device device,DeviceContext ctx,Texture2D input)
    {
        var d=input.Description;
        Assert.Equal(Format.R32G32B32A32_Float,d.Format);
        Assert.Equal(1,d.SampleDescription.Count);
        d.CpuAccessFlags=CpuAccessFlags.Read;d.BindFlags=BindFlags.None;d.Usage=ResourceUsage.Staging;d.OptionFlags=ResourceOptionFlags.None;
        using var stage=new Texture2D(device,d);
        ctx.CopyResource(input,stage);
        var mapped=ctx.MapSubresource(stage,0,MapMode.Read,SharpDX.Direct3D11.MapFlags.None);
        try{var a=new float[d.Width*d.Height*4];for(int y=0;y<d.Height;y++)Marshal.Copy(mapped.DataPointer+y*mapped.RowPitch,a,y*d.Width*4,d.Width*4);return a;}
        finally{ctx.UnmapSubresource(stage,0);}
    }
    static byte[] ReadAlbedo(Device device,DeviceContext ctx,Texture2D input)
    {
        var d=input.Description;
        Assert.Equal(Format.R8G8B8A8_UNorm,d.Format);
        d.SampleDescription=new SampleDescription(1,0);d.BindFlags=BindFlags.None;d.CpuAccessFlags=CpuAccessFlags.None;d.Usage=ResourceUsage.Default;
        using var resolved=new Texture2D(device,d);
        ctx.ResolveSubresource(input,0,resolved,0,d.Format);
        d.CpuAccessFlags=CpuAccessFlags.Read;d.Usage=ResourceUsage.Staging;
        using var stage=new Texture2D(device,d);ctx.CopyResource(resolved,stage);
        var mapped=ctx.MapSubresource(stage,0,MapMode.Read,SharpDX.Direct3D11.MapFlags.None);
        try{var a=new byte[d.Width*d.Height*4];for(int y=0;y<d.Height;y++)Marshal.Copy(mapped.DataPointer+y*mapped.RowPitch,a,y*d.Width*4,d.Width*4);return a;}
        finally{ctx.UnmapSubresource(stage,0);}
    }

    [Theory]
    [InlineData(64,64,false,1,2)]
    [InlineData(128,128,false,1,2)]
    [InlineData(128,128,false,2,2)]
    [InlineData(128,128,true,1,4)]
    [InlineData(256,128,false,1,2)]
    [InlineData(256,128,true,1,2)]
    [InlineData(640,360,false,1,2)]
    public void WARP_AuthoredTerrainPagesDecalDeferredLightAndReflectionCompose(int W,int H,bool warmLight,int ssaa,int msaa)
        => RunFixture(W,H,warmLight,ssaa,msaa);

    [Fact]
    public void WARP_IntegratedSceneSamePhysicalViewportProducesIdenticalSsaaReadbacks()
    {
        var normal=RunFixture(128,128,false,1,2);
        var supersampled=RunFixture(128,128,false,2,2);
        Assert.Equal(normal.Albedo,supersampled.Albedo);
        Assert.Equal(normal.Lit,supersampled.Lit);
        Assert.Equal(normal.Reflection,supersampled.Reflection);
        Assert.Equal(normal.StreamLeft,supersampled.StreamLeft);
        Assert.Equal(normal.StreamRight,supersampled.StreamRight);
        Assert.Equal(normal.StreamEvicted,supersampled.StreamEvicted);
        Assert.Equal(normal.OccludedLight,supersampled.OccludedLight);
        Assert.Equal(normal.OccludedReflection,supersampled.OccludedReflection);
    }

    // Deliberately opt in: CI may only expose WARP, and routine tests must not use
    // the workstation GPU or contend with an interactive editor session.
    [SkippableTheory]
    [InlineData(128,128,true,1,4)]
    [InlineData(640,360,false,1,2)]
    public void Hardware_AuthoredTerrainDecalLightingAndReflectionCompose(int W,int H,bool warmLight,int ssaa,int msaa)
    {
        Skip.If(Environment.GetEnvironmentVariable("VANTA_WORLD_GPU_QA")!="1","Isolated hardware QA is opt-in.");
        RunFixture(W,H,warmLight,ssaa,msaa,DriverType.Hardware);
    }

    private sealed record Capture(byte[] Albedo,float[] Lit,float[] Reflection,float[] StreamLeft,
        float[] StreamRight,float[] StreamEvicted,float[] OccludedLight,float[] OccludedReflection);

    private static Capture RunFixture(int W,int H,bool warmLight,int ssaa,int msaa,DriverType driver=DriverType.Warp)
    {
        // Test assembly disables parallelism; restore the private diagnostic override in finally.
        var overrides=typeof(VantaDiagnostics).GetField("renderOverrides",BindingFlags.Static|BindingFlags.NonPublic);
        object previous=overrides.GetValue(null);
        var overrideType=previous.GetType();
        void Override(bool reflect)=>overrides.SetValue(null,Activator.CreateInstance(overrideType,
            BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance,null,
            new object[]{reflect,false,false,true,null,null,null,null,false},null));
        using var device=new Device(driver);var ctx=device.ImmediateContext;
        var renderer=new Renderer{Device=device,RenderStates=new RenderStates(device),RenderShapes=new RenderShapes(device)};
        renderer.RenderableCache.Shaders.Device=device;renderer.CommonShaders.Load(device);
        var shader=new DefaultShader();var lightShader=new LightShader();
        lightShader.Init(renderer);lightShader.Load(device);
        var terrainPS=shader.VantaFourLayerDeferred.Passes[0].PS;
        terrainPS.EnsureShader(device);shader.MeshVars.Create(device);
        using var terrainVS=new VertexShader(device,Compile(TerrainVS,"OriginalTerrainScene","vs_4_0"));
        using var decalVS=new VertexShader(device,Compile(DecalVS,"OriginalDecalScene","vs_4_0"));
        using var occluderVS=new VertexShader(device,Compile(OccluderVS,"OriginalOccluderScene","vs_4_0"));
        using var decalPS=new PixelShader(device,CoreShaders.GetCode<ShaderCodePS>("DefaultPSD").Bytecode);
        using var raster=new RasterizerState(device,new RasterizerStateDescription{CullMode=CullMode.None,FillMode=FillMode.Solid,IsDepthClipEnabled=true});
        using var depthWrite=new DepthStencilState(device,new DepthStencilStateDescription{IsDepthEnabled=true,DepthWriteMask=DepthWriteMask.All,DepthComparison=Comparison.GreaterEqual});
        using var depthRead=new DepthStencilState(device,new DepthStencilStateDescription{IsDepthEnabled=true,DepthWriteMask=DepthWriteMask.Zero,DepthComparison=Comparison.GreaterEqual});
        using var sampler=new SamplerState(device,new SamplerStateDescription{Filter=Filter.MinMagMipPoint,AddressU=TextureAddressMode.Clamp,AddressV=TextureAddressMode.Clamp,AddressW=TextureAddressMode.Clamp,MaximumLod=0,MaximumAnisotropy=1,ComparisonFunction=Comparison.Never});
        var resources=new Dictionary<Texture,RenderableTexture>();
        RenderableTexture Upload(Texture t)
        {
            if(resources.TryGetValue(t,out var existing))return existing;
            var g=new RenderableTexture();g.Init(t);g.Load(device);g.IsLoaded=true;g.Sampler=sampler;
            Assert.NotNull(g.ShaderResourceView);resources.Add(t,g);return g;
        }
        RenderableMesh Prepare(Mesh m)
        {
            return new RenderableMesh{ShaderConfig=m.ShaderConfig,TextureCount=m.Textures.Length,Textures=m.Textures.Select(t=>t==null?null:Upload(t)).ToArray()};
        }
        var bare=Prepare(Terrain(shader,false));var pages=Prepare(Terrain(shader,true));
        var occluderMesh=Terrain(shader,false);
        foreach(int slot in new[]{0,5,6,7})occluderMesh.Textures[slot]=Solid(.08f,.07f,.17f);
        occluderMesh.ShaderInputs.SetFloat(JenkHash.GenHash("MeshSmoothness"),.2f);
        var occluder=Prepare(occluderMesh);
        // Original checker/striped cutout, no game asset or archived data.
        float[] pixels=new float[4*4*4];
        for(int i=0;i<16;i++){pixels[i*4]=.92f;pixels[i*4+1]=.76f;pixels[i*4+2]=.15f;pixels[i*4+3]=(i%4)%2==0?.75f:0;}
        var decalTexture=Upload(FloatTexture("original yellow mark",4,4,pixels));
        var decalInputs=shader.CreateShaderInputs();
        decalInputs.SetUInt32(JenkHash.GenHash("DecalMode"),1);
        decalInputs.SetFloat(JenkHash.GenHash("AlphaScale"),1);
        decalInputs.SetFloat4(JenkHash.GenHash("DecalMasks"),new Vector4(1,0,0,0));
        decalInputs.SetUInt32(JenkHash.GenHash("ColourTintMode"),0);
        var decalWords=(byte[])decalInputs.Data.Clone();System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(decalWords,1);
        using var decalCB=Buffer.Create(device,BindFlags.ConstantBuffer,decalWords);
        using var sceneCB=Buffer.Create(device,BindFlags.ConstantBuffer,new float[52]);
        using var instanceCB=Buffer.Create(device,BindFlags.ConstantBuffer,new uint[92]);
        var proj=new Matrix4x4(1,0,0,0,0,1,0,0,0,0,0,-1,0,0,1,0);
        Assert.True(Matrix4x4.Invert(proj,out var inv));

        (byte[] albedo,float[] light,float[] final) Draw(bool usePages,bool useDecal,bool useReflection,RenderableMesh residency = null,bool occlude=false)
        {
            Override(useReflection);
            var scene=new DeferredScene(device,W/ssaa,H/ssaa,ssaa,msaa);
            try
            {
                var view=new RenderableSceneView{DeferredScene=scene,Params=new SceneViewParams{Width=W/ssaa,Height=H/ssaa,SampleCount=msaa,Type=SceneViewType.Screen,Shading=SceneViewShading.Deferred}};
                view.LocalProjection.Params=new SceneViewProjectionParams{ViewMatrix=Matrix4x4.Identity,ViewProjMatrix=proj,ViewProjInvMatrix=inv,ProjMatrix=proj,ProjInvMatrix=inv,Position=Vector3.Zero};
                scene.Clear(ctx);scene.SetGBuffers(ctx);
                ctx.Rasterizer.State=raster;ctx.OutputMerger.SetDepthStencilState(depthWrite);ctx.OutputMerger.SetBlendState(renderer.RenderStates.BSDefault);
                ctx.InputAssembler.PrimitiveTopology=PrimitiveTopology.TriangleList;ctx.InputAssembler.InputLayout=null;
                ctx.VertexShader.Set(terrainVS);
                Assert.True(shader.UpdateMeshVars(residency??(usePages?pages:bare)));
                Assert.Equal(usePages,(BitConverter.ToUInt32(shader.MeshVars.Data,0)&TerrainPreviewPages.ResourceMask)==TerrainPreviewPages.ResourceMask);
                Assert.Equal(0x1f000u,BitConverter.ToUInt32(shader.MeshVars.Data,0)&0x1f000u);
                terrainPS.Begin(ctx);ctx.Draw(12,0);terrainPS.End(ctx);
                if(occlude)
                {
                    ctx.VertexShader.Set(occluderVS);
                    Assert.True(shader.UpdateMeshVars(occluder));
                    terrainPS.Begin(ctx);ctx.Draw(6,0);terrainPS.End(ctx);
                }                if(useDecal)
                {
                    ctx.VertexShader.Set(decalVS);ctx.PixelShader.Set(decalPS);
                    ctx.PixelShader.SetConstantBuffer(0,instanceCB);ctx.PixelShader.SetConstantBuffer(3,sceneCB);ctx.PixelShader.SetConstantBuffer(4,decalCB);
                    ctx.PixelShader.SetShaderResource(0,decalTexture.ShaderResourceView);ctx.PixelShader.SetSampler(0,sampler);
                    ctx.OutputMerger.SetBlendState(renderer.RenderStates.BSDefault);
                    ctx.OutputMerger.SetDepthStencilState(depthRead);
                    ctx.Draw(3,0);ctx.PixelShader.SetShaderResource(0,null);
                }
                ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);
                var albedo=ReadAlbedo(device,ctx,scene.GBuffers.Textures[0]);
                scene.LightingPrePass(renderer,ctx,view);
                renderer.SetShaderState(ctx,in ShaderState.Lighting,true);
                Assert.True(lightShader.UpdateSceneVars(view));
                var inst=new RenderableMeshInst{Mesh=renderer.RenderShapes.FullscreenQuad,
                    Light=new RenderableLight{Params=new LightParams{Type=LightType.Directional,
                    Direction=warmLight?Vector3.Normalize(new Vector3(-.25f,.1f,-.96f)):new Vector3(0,0,-1),
                    Colour1=warmLight?new(.8f,.46f,.25f):new(.85f,.9f,1),
                    Colour2=warmLight?new(.1f,.08f,.055f):new(.14f,.14f,.14f)}}};
                Assert.True(lightShader.Render(ctx,view,ref inst));
                lightShader.EndBucket(ctx,view);
                ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);
                var lit=ReadFloat(device,ctx,scene.SceneColour.Texture);
                scene.TranslucencyPrePass(renderer,ctx,view);
                ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);
                bool applied=(bool)typeof(DeferredScene).GetProperty("ScreenSpaceReflectionsApplied",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(scene);
                Assert.Equal(useReflection,applied);
                return (albedo,lit,ReadFloat(device,ctx,scene.SceneColour.Texture));
            }
            finally{ctx.ClearState();scene.Dispose();}
        }

        try
        {
            var a=Draw(false,false,false);var b=Draw(true,false,false);
            var c=Draw(true,true,false);var d=Draw(true,true,true);var e=Draw(true,true,true);
            int[] Diff<T>(T[] x,T[] y) where T:IEquatable<T> => Enumerable.Range(0,W*H).Where(i=>!x.AsSpan(i*4,4).SequenceEqual(y.AsSpan(i*4,4))).ToArray();
            var pageMask=Diff(a.albedo,b.albedo);var decalMask=Diff(b.albedo,c.albedo);
            var litPageMask=Diff(a.light,b.light);var litDecalMask=Diff(b.light,c.light);var reflectionMask=Diff(d.light,d.final);
            int pagePixels=pageMask.Length,decalPixels=decalMask.Length,litPages=litPageMask.Length,litDecal=litDecalMask.Length,
                reflected=reflectionMask.Length,leftReflection=reflectionMask.Count(i=>i%W<W/2);
            Assert.InRange(pagePixels,W*H/9,W*H-W*H/9);
            Assert.InRange(decalPixels,W*H/400,W*H/8);
            // With identical normal, depth and material attributes in each pair, each changed
            // albedo pixel must survive exactly to the product directional light pass.
            Assert.Equal(pageMask,litPageMask);
            Assert.Equal(decalMask,litDecalMask);
            Assert.Equal(c.albedo,d.albedo);Assert.Equal(c.light,d.light);Assert.Equal(c.light,c.final);
            Assert.InRange(reflected,W*H/400,W*H-W*H/400);
            // The left receiver has a deliberately angled normal aimed at the neighbouring plane.
            Assert.True(leftReflection>reflected*.9);
            Assert.Equal(d.final,e.final);Assert.Equal(d.albedo,e.albedo);
            Assert.All(d.final,x=>Assert.True(float.IsFinite(x)&&x>=0));
            // Actual demand controller, one resident/request per synchronized frame. No
            // source mutation, no native association; each replacement uses the product mesh
            // snapshot, with its textures uploaded for the same integrated passes as above.
            var moving=Terrain(shader,false);
            var sourceAddresses=new List<(int X,int Y)>();
            var streamer=new TerrainPreviewPageStreamer(moving,4,2,4,1,(x,y,token)=>
            {
                token.ThrowIfCancellationRequested();sourceAddresses.Add((x,y));
                Vector4 color=x==0&&y==0?new(.12f,.55f,.8f,1):new(.7f,.28f,.06f,1);
                return new TerrainPreviewPage(x,y,Enumerable.Repeat(color,16).ToArray());
            });
            var s0=Draw(true,true,true,Prepare(moving));
            var requestA=streamer.Update(new Vector2(.12f,.23f),new Vector2(.13f,.27f),1);
            Assert.Equal(1,requestA.LoadedPages);Assert.Equal(0,requestA.EvictedPages);
            Assert.Equal(new[]{(0,0)},streamer.ResidentAddresses);
            var s1=Draw(true,true,true,Prepare(moving));
            var requestB=streamer.Update(new Vector2(.62f,.23f),new Vector2(.63f,.27f),1);
            Assert.Equal(1,requestB.LoadedPages);Assert.Equal(1,requestB.EvictedPages);
            Assert.Equal(new[]{(2,0)},streamer.ResidentAddresses);
            var s2=Draw(true,true,true,Prepare(moving));
            var requestOutside=streamer.Update(new Vector2(2,2),new Vector2(3,3),0);
            Assert.Equal(0,requestOutside.LoadedPages);Assert.Equal(1,requestOutside.EvictedPages);
            Assert.Empty(streamer.ResidentAddresses);
            var s3=Draw(true,true,true,Prepare(moving));
            Assert.Equal(new[]{(0,0),(2,0)},sourceAddresses);
            var leftResident=Diff(s0.albedo,s1.albedo);var rightResident=Diff(s0.albedo,s2.albedo);
            Assert.NotEmpty(leftResident);Assert.NotEmpty(rightResident);
            Assert.All(leftResident,i=>Assert.True(i%W<W/2));
            // Virtual bilinear sampling extends up to half a logical texel across the edge.
            Assert.All(rightResident,i=>Assert.True(i%W>=W/2-W/32));
            Assert.Equal(leftResident,Diff(s0.light,s1.light));
            Assert.Equal(rightResident,Diff(s0.light,s2.light));
            int streamedReflections=Diff(s0.final,s2.final).Count(i=>i%W<W/2-W/32);
            // No albedo/light change beyond the right page bilinear footprint; its reflected color is
            // nevertheless propagated to the left receiver through the same product SSR.
            Assert.True(streamedReflections>0);
            Assert.Equal(s0.albedo,s3.albedo);
            Assert.Equal(s0.light,s3.light);
            Assert.Equal(s0.final,s3.final);
            // An independently authored opaque quad is closer than both the terrain and the
            // translucent decal. The exact interior must be unaffected by either material feature.
            var opaqueBase=Draw(false,false,false,occlude:true);
            var opaquePages=Draw(true,false,false,occlude:true);
            var opaqueDecal=Draw(true,true,false,occlude:true);
            var opaqueReflection=Draw(true,true,true,occlude:true);
            var occludedPixels=Enumerable.Range(0,W*H).Where(i=>
            {
                float x=(i%W+.5f)/W,y=(i/W+.5f)/H;
                return x>.62f+1f/W&&x<.70f-1f/W&&y>.28f+1f/H&&y<.40f-1f/H;
            }).ToArray();
            Assert.NotEmpty(occludedPixels);
            // The control draw actually contains an opaque blocker, rather than a vacuous
            // equality over clear pixels; it was not there before the blocker was rendered.
            Assert.All(occludedPixels,i=>
            {
                Assert.False(a.albedo.AsSpan(i*4,4).SequenceEqual(opaqueBase.albedo.AsSpan(i*4,4)));
                Assert.True(opaqueBase.albedo.AsSpan(i*4,4).SequenceEqual(opaquePages.albedo.AsSpan(i*4,4)));
                Assert.True(opaquePages.albedo.AsSpan(i*4,4).SequenceEqual(opaqueDecal.albedo.AsSpan(i*4,4)));
                Assert.True(opaqueBase.light.AsSpan(i*4,4).SequenceEqual(opaquePages.light.AsSpan(i*4,4)));
                Assert.True(opaquePages.light.AsSpan(i*4,4).SequenceEqual(opaqueDecal.light.AsSpan(i*4,4)));
            });
            var visibleDecalMask=Diff(opaquePages.albedo,opaqueDecal.albedo);
            Assert.NotEmpty(visibleDecalMask);Assert.True(visibleDecalMask.Length<decalPixels);
            Assert.Equal(visibleDecalMask,Diff(opaquePages.light,opaqueDecal.light));
            Assert.Equal(opaqueDecal.albedo,opaqueReflection.albedo);
            Assert.Equal(opaqueDecal.light,opaqueReflection.light);
            Assert.All(opaqueReflection.final,x=>Assert.True(float.IsFinite(x)&&x>=0));            System.Console.WriteLine($"Integrated fixture {W}x{H}, warm={warmLight}, ssaa={ssaa}, msaa={msaa}, pagePixels={pagePixels}, decalPixels={decalPixels}, litPages={litPages}, litDecals={litDecal}, reflected={reflected}, leftReflection={leftReflection}, streamedLeft={leftResident.Length}, streamedRight={rightResident.Length}, streamedReflections={streamedReflections}, evictionExact=true, repeatedIdentical=true, occludedPixels={occludedPixels.Length}, visibleDecal={visibleDecalMask.Length}");
            if(Environment.GetEnvironmentVariable("VANTA_INTEGRATED_SCENE_QA") is {Length:>0} outdir)
            {
                outdir=Path.Combine(outdir,driver==DriverType.Hardware?"hardware":"warp",$"{W}x{H}-{(warmLight?"warm":"day")}-ssaa{ssaa}-msaa{msaa}");
                Directory.CreateDirectory(outdir);
                void Save(string name,float[] data){byte[] buf=new byte[data.Length*4];System.Buffer.BlockCopy(data,0,buf,0,buf.Length);File.WriteAllBytes(Path.Combine(outdir,name+".rgba32f"),buf);}
                Save("terrain-base-light",a.light);Save("terrain-pages-light",b.light);Save("terrain-decal-light",c.light);Save("terrain-decal-reflection",d.final);
                Save("occlusion-pages-light",opaquePages.light);Save("occlusion-decal-light",opaqueDecal.light);Save("occlusion-ssr",opaqueReflection.final);
                Save("streaming-empty",s0.final);Save("streaming-left",s1.final);Save("streaming-right",s2.final);Save("streaming-evicted",s3.final);
                File.WriteAllBytes(Path.Combine(outdir,"terrain-pages-decal-albedo.rgba"),c.albedo);
                File.WriteAllText(Path.Combine(outdir,"metrics.txt"),$"{W}x{H}; warm={warmLight}; ssaa={ssaa}; msaa={msaa}; pagePixels={pagePixels}; decalPixels={decalPixels}; litPages={litPages}; litDecals={litDecal}; reflected={reflected}; leftReflection={leftReflection}; exact same page/decal masks in G-buffer and pre-SSR lighting; repeated frame identical; streaming left={leftResident.Length}, right={rightResident.Length}, cross-reflection={streamedReflections}, eviction exact; opaqueInterior={occludedPixels.Length}; visibleDecal={visibleDecalMask.Length}.");
            }
            return new(c.albedo,c.light,d.final,s1.final,s2.final,s3.final,opaqueDecal.light,opaqueReflection.final);
        }
        finally
        {
            overrides.SetValue(null,previous);
            ctx.ClearState();foreach(var r in resources.Values)r.Unload();
            terrainPS.Dispose();shader.MeshVars.Dispose();lightShader.Unload();
            renderer.RenderableCache.Shaders.RenderThreadSync(0);renderer.RenderableCache.OnDeviceDestroyed();
            renderer.CommonShaders.Unload();renderer.RenderShapes.Dispose();renderer.RenderStates.Dispose();
        }
    }
}
