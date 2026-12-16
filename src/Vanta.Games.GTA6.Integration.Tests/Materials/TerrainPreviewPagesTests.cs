using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using Vanta.Core.Engine;
using Vanta.Core.Rendering;
using Vanta.Core.Shaders;
using Vanta.Core.Utilities;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;
using SharpDX.DXGI;
using Xunit;
using Device=SharpDX.Direct3D11.Device;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class TerrainPreviewPagesTests
{
    private static TerrainPreviewPage Page(int x,int y,int size,Vector4 value,float opacity=1)=>
        new(x,y,Enumerable.Repeat(value,size*size).ToArray(),opacity);

    [Fact]
    public void ValidatesSparseAddressesAndReturnsConservativeCpuDemand()
    {
        var p=Page(0,0,4,new(.7f,.3f,.2f,1));
        var set=new TerrainPreviewPages(3,2,4,[p]);
        Assert.Empty(set.MissingPages(new(.1f,.1f),new(.2f,.2f)));
        Assert.Contains((1,0),set.MissingPages(new(.32f,.1f),new(.32f,.1f)));
        Assert.Equal(5,set.MissingPages(Vector2.Zero,Vector2.One).Count());
        Assert.Empty(set.MissingPages(new(2,2),new(3,3)));
        Assert.Throws<ArgumentException>(()=>set.MissingPages(new(float.NaN,0),Vector2.One).ToArray());
        Assert.Throws<ArgumentException>(()=>new TerrainPreviewPages(3,2,4,[p,p]));
        Assert.Throws<ArgumentException>(()=>new TerrainPreviewPages(3,2,4,[p with {X=3}]));
        Assert.Throws<ArgumentException>(()=>new TerrainPreviewPages(3,2,4,[p with {Opacity=float.NaN}]));
        Assert.Throws<ArgumentException>(()=>new TerrainPreviewPages(3,2,4,[p with {Texels=[Vector4.One]}]));
        Assert.Throws<ArgumentException>(()=>new TerrainPreviewPages(3,2,4,[Page(0,0,4,new(float.NaN,0,0,1))]));
        Assert.Throws<ArgumentException>(()=>new TerrainPreviewPages(3,2,4,[p with {Opacity=2}]));
        Assert.Throws<ArgumentOutOfRangeException>(()=>new TerrainPreviewPages(129,2,4,[]));
    }

    [Fact]
    public void AtlasMipsStopAtOneTexelPerPageAndDoNotBlendPhysicalNeighbours()
    {
        var red=Page(0,0,4,new(1,0,0,1));
        red.Texels[0]=new(0,1,1,0);
        var blue=Page(1,0,4,new(0,0,1,1));
        var pages=new TerrainPreviewPages(2,1,4,[blue,red]);
        Assert.Equal(3,pages.MipLevels);
        Assert.Equal(8,pages.Atlas.Width);Assert.Equal(4,pages.Atlas.Height);
        int last=(8*4+4*2)*16;
        var vals=new float[8];System.Buffer.BlockCopy(pages.Atlas.Data,last,vals,0,32);
        Assert.Equal(new float[]{0,0,1,1,15f/16,0,0,15f/16},vals);
        Assert.Equal(1,new TerrainPreviewPages(1,1,3,[]).MipLevels);
        var sparse=new TerrainPreviewPages(2,1,4,[red]);
        Assert.Empty(sparse.MissingPages(new(.3f,.5f),new(.3f,.5f)));
        Assert.Contains((1,0),sparse.MissingPages(new(.3f,.5f),new(.3f,.5f),2));
    }
    private static Texture Solid(Vector4 colour)
    {
        var bytes=new byte[16];float[] vals=[colour.X,colour.Y,colour.Z,colour.W];
        System.Buffer.BlockCopy(vals,0,bytes,0,16);
        return Texture.Create("AuthoredBase",1,1,TextureFormat.R32G32B32A32F,bytes,false,TextureSamplerPreset.PointClamp);
    }

    private static Mesh MeshFor(DefaultShader shader,Vector4 colour)
    {
        var inputs=shader.CreateShaderInputs();
        inputs.SetUInt32(JenkHash.GenHash("MeshPadding1"),VantaFourLayerShader.Marker);
        inputs.SetFloat4(JenkHash.GenHash("NoiseSettings"),new Vector4(1,1,0,0));
        inputs.SetFloat4(JenkHash.GenHash("DecalMasks"),new Vector4(1,1,0,0));
        inputs.SetFloat4(JenkHash.GenHash("ParamsMasks"),Vector4.One);
        return new Mesh { Shader=shader, ShaderInputs=inputs,
            Textures=[Solid(colour),null,null,Solid(new(.25f,.25f,.25f,1)),null,Solid(colour),Solid(colour),Solid(colour)] };
    }

    [Fact]
    public void ExplicitAttachPreservesBaseSlotsAndRejectsNonPreviewMesh()
    {
        var set=new TerrainPreviewPages(1,1,2,[]);
        var shader=new DefaultShader();var mesh=MeshFor(shader,Vector4.One);
        var before=mesh.Textures;
        set.Attach(mesh);
        Assert.Equal(21,mesh.Textures.Length);
        Assert.Equal(before,mesh.Textures[..8]);
        Assert.Same(set.Table,mesh.Textures[19]);Assert.Same(set.Atlas,mesh.Textures[20]);
        Assert.Throws<ArgumentException>(()=>set.Attach(mesh));
        Assert.Throws<ArgumentException>(()=>set.Attach(new Mesh{Textures=before}));
    }

    [Theory]
    [InlineData(false,64,16)]
    [InlineData(false,8,4)]
    [InlineData(true,64,16)]
    [InlineData(true,8,4)]
    public void Warp_ProductPageBindingFallbackSeamsOpacityAndUvDomain(bool heightActive,int width,int height)
    {
        const int tile=4;
        Vector4 baseColour=new(.2f,.22f,.26f,1);
        var red=Page(0,0,tile,new(1,0,0,1));
        // Hidden bright RGB in one transparent texel must not bleed into a filtered result.
        red.Texels[5]=new(0,1,1,0);
        var blue=Page(2,0,tile,new(0,0,1,1),.5f);
        var green=Page(3,0,tile,new(0,1,0,1));
        TerrainPreviewPage[] authored=[green,red,blue]; // intentional physical/logical order mismatch
        var set=new TerrainPreviewPages(4,1,tile,authored);
        var empty=new TerrainPreviewPages(4,1,tile,[]);
        var shader=new DefaultShader();
        var baseMesh=MeshFor(shader,baseColour);
        var pageMesh=MeshFor(shader,baseColour);
        var emptyMesh=MeshFor(shader,baseColour);
        void AddHeight(Mesh mesh)
        {
            // Explicitly different base materials. The active height vectors select layer 2;
            // virtual pages must blend onto that height result, not replace any existing resource.
            Texture[] textures=new Texture[17];Array.Copy(mesh.Textures,textures,8);
            textures[0]=Solid(new(.9f,.4f,.1f,1));textures[5]=Solid(new(.1f,.7f,.1f,1));
            textures[6]=Solid(baseColour);textures[7]=Solid(new(.7f,.1f,.6f,1));
            for(int i=0;i<4;i++)textures[12+i]=Solid(new(0,0,i==2?1:.01f,1));
            float[] values=[0,0,0,0,1,1,1,1,.2f,.2f,.2f,.2f,1,1,1,1];
            var data=new byte[64];System.Buffer.BlockCopy(values,0,data,0,64);
            textures[16]=Texture.Create("OriginalHeightParams",4,1,TextureFormat.R32G32B32A32F,data,false,TextureSamplerPreset.PointClamp);
            mesh.Textures=textures;
        }
        if(heightActive)
        {
            AddHeight(baseMesh);AddHeight(pageMesh);AddHeight(emptyMesh);
        }
        set.Attach(pageMesh);empty.Attach(emptyMesh);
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
                o.uv0=float2(uv.x*1.25-.125,uv.y); o.uv1=uv; o.uv2=0;
                o.tangent=float4(1,0,0,1); o.bitangent=float3(0,1,0);
                return o;
            }
            """;
        using var device=new Device(DriverType.Warp);var ctx=device.ImmediateContext;
        var compile=typeof(VantaTwoLayerShader).GetMethod("CompileSource",BindingFlags.NonPublic|BindingFlags.Static);
        using var vs=new VertexShader(device,(byte[])compile.Invoke(null,new object[]{vertex,"OriginalPagePreviewVS","vs_4_0"}));
        var ps=shader.VantaFourLayerDeferred.Passes[0].PS;ps.EnsureShader(device);shader.MeshVars.Create(device);
        using var sampler=new SamplerState(device,new SamplerStateDescription{Filter=Filter.MinMagMipPoint,
            AddressU=TextureAddressMode.Clamp,AddressV=TextureAddressMode.Clamp,AddressW=TextureAddressMode.Clamp,
            MaximumLod=0,ComparisonFunction=Comparison.Never,MaximumAnisotropy=1});
        using var raster=new RasterizerState(device,new RasterizerStateDescription{CullMode=CullMode.None,
            FillMode=FillMode.Solid,IsDepthClipEnabled=true});
        var desc=new Texture2DDescription {Width=width,Height=height,ArraySize=1,MipLevels=1,
            Format=Format.R32G32B32A32_Float,SampleDescription=new SampleDescription(1,0),BindFlags=BindFlags.RenderTarget,Usage=ResourceUsage.Default};
        using var target=new Texture2D(device,desc);using var view=new RenderTargetView(device,target);
        desc.BindFlags=BindFlags.None;desc.Usage=ResourceUsage.Staging;desc.CpuAccessFlags=CpuAccessFlags.Read;
        using var staging=new Texture2D(device,desc);
        var resources=new Dictionary<Texture,RenderableTexture>();
        RenderableMesh Prepare(Mesh m)
        {
            var result=new RenderableMesh {ShaderConfig=m.ShaderConfig,TextureCount=m.Textures.Length,Textures=new RenderableTexture[m.Textures.Length]};
            for(int i=0;i<m.Textures.Length;i++)
            {
                var t=m.Textures[i];if(t==null)continue;
                if(!resources.TryGetValue(t,out var gpu))
                {
                    gpu=new RenderableTexture();gpu.Init(t);gpu.Load(device);gpu.IsLoaded=true;gpu.Sampler=sampler;
                    Assert.NotNull(gpu.ShaderResourceView);resources.Add(t,gpu);
                }
                result.Textures[i]=gpu;
            }
            return result;
        }
        try
        {
            ctx.Rasterizer.State=raster;ctx.Rasterizer.SetViewport(0,0,width,height);
            ctx.InputAssembler.PrimitiveTopology=PrimitiveTopology.TriangleList;ctx.VertexShader.Set(vs);
            var baseRenderable=Prepare(baseMesh);var pageRenderable=Prepare(pageMesh);var emptyRenderable=Prepare(emptyMesh);
            float[] Draw(RenderableMesh mesh,bool active)
            {
                Assert.True(shader.UpdateMeshVars(mesh));
                uint bits=BitConverter.ToUInt32(shader.MeshVars.Data,0);
                Assert.Equal(active,(bits&TerrainPreviewPages.ResourceMask)==TerrainPreviewPages.ResourceMask);
                Assert.Equal(heightActive,(bits&0x1F000u)==0x1F000u);
                ps.Begin(ctx);ctx.OutputMerger.SetRenderTargets(view);ctx.Draw(3,0);
                ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);ps.End(ctx);
                ctx.CopyResource(target,staging);
                var mapped=ctx.MapSubresource(staging,0,MapMode.Read,SharpDX.Direct3D11.MapFlags.None);
                var result=new float[width*height*4];
                try{for(int y=0;y<height;y++) Marshal.Copy(mapped.DataPointer+y*mapped.RowPitch,result,y*width*4,width*4);}
                finally{ctx.UnmapSubresource(staging,0);}return result;
            }
            var baseline=Draw(baseRenderable,false);var activePages=Draw(pageRenderable,true);
            Assert.All(Enumerable.Range(0,width*height), i=>Assert.InRange(Vector4.Distance(baseColour,new Vector4(baseline[4*i],baseline[4*i+1],baseline[4*i+2],baseline[4*i+3])),0,1e-6f));
            var emptyResult=Draw(emptyRenderable,true);Assert.Equal(baseline,emptyResult);
            int changed=0,outside=0,missing=0;float error=0,maxMipEffect=0;
            float footprint=Math.Max(1.25f*4*tile/width,(float)tile/height);
            float mip=Math.Clamp(MathF.Log2(Math.Max(1,footprint)),0,set.MipLevels-1);
            Vector4 Texel(int x,int y,int level)
            {
                int levelTile=tile>>level;
                if(x<0||x>=4*levelTile||y<0||y>=levelTile)return Vector4.Zero;
                var page=authored.SingleOrDefault(p=>p.X==x/levelTile);
                if(page==null)return Vector4.Zero;
                Vector4 sum=Vector4.Zero;int scale=1<<level;
                int bx=(x%levelTile)*scale,by=(y%levelTile)*scale;
                for(int ty=0;ty<scale;ty++)for(int tx=0;tx<scale;tx++)
                {
                    var c=page.Texels[(by+ty)*tile+bx+tx];
                    sum+=new Vector4(c.X*c.W,c.Y*c.W,c.Z*c.W,c.W);
                }
                return sum*(page.Opacity/(scale*scale));
            }
            Vector4 SampleLevel(float u,float v,int level)
            {
                int levelTile=tile>>level;
                float cx=u*4*levelTile,cy=v*levelTile,px=cx-.5f,py=cy-.5f;
                int ix=(int)MathF.Floor(px),iy=(int)MathF.Floor(py);
                var q=Vector4.Lerp(Vector4.Lerp(Texel(ix,iy,level),Texel(ix+1,iy,level),px-ix),
                    Vector4.Lerp(Texel(ix,iy+1,level),Texel(ix+1,iy+1,level),px-ix),py-iy);
                return q*MathF.Min(Math.Clamp(MathF.Min(cx,4*levelTile-cx),0,1),Math.Clamp(MathF.Min(cy,levelTile-cy),0,1));
            }
            for(int y=0;y<height;y++)for(int x=0;x<width;x++)
            {
                float u=(x+.5f)/width*1.25f-.125f,v=(y+.5f)/height;
                Vector4 expected=baseColour;
                if(u<0||u>1){outside++;}
                else
                {
                    int lo=(int)MathF.Floor(mip),hi=Math.Min(lo+1,set.MipLevels-1);
                    var q=Vector4.Lerp(SampleLevel(u,v,lo),SampleLevel(u,v,hi),mip-lo);
                    maxMipEffect=Math.Max(maxMipEffect,Vector4.Distance(q,SampleLevel(u,v,0)));
                    if(q.W==0)missing++;
                    expected=new Vector4(new Vector3(baseColour.X,baseColour.Y,baseColour.Z)*(1-q.W)+new Vector3(q.X,q.Y,q.Z),1);
                }
                int i=(y*width+x)*4;var actual=new Vector4(activePages[i],activePages[i+1],activePages[i+2],activePages[i+3]);
                error=Math.Max(error,Vector4.Distance(expected,actual));
                if(Vector4.Distance(baseColour,actual)>.01f)changed++;
            }
            Assert.True(error<1e-5f,$"CPU/GPU max error {error}");
            Assert.True(changed>width*height/3&&outside>0);
            if(mip==0)Assert.True(missing>0);else Assert.True(maxMipEffect>.05f);
            // Interruption of either upload must preserve exactly the same four-layer result.
            var atlasGpu=pageRenderable.Textures[20];pageRenderable.Textures[20]=null;
            Assert.Equal(baseline,Draw(pageRenderable,false));pageRenderable.Textures[20]=atlasGpu;
            pageRenderable.Textures[19]=null;Assert.Equal(baseline,Draw(pageRenderable,false));
            Assert.Equal(baseline,Draw(baseRenderable,false));
            System.Console.WriteLine($"PAGE PREVIEW height={heightActive} {width}x{height} changed={changed}; outside={outside}; missing={missing}; max CPU/GPU error={error:G9}; partial and empty snapshots match fallback");
            string output=Environment.GetEnvironmentVariable("VANTA_VIRTUAL_PAGES_QA_ARTIFACT_DIR");
            if(!string.IsNullOrWhiteSpace(output))
            {
                Directory.CreateDirectory(output);
                void Write(string name,float[] samples){var data=new byte[samples.Length*4];System.Buffer.BlockCopy(samples,0,data,0,data.Length);File.WriteAllBytes(Path.Combine(output,name),data);}
                string prefix=(mip>0?"minified-":"")+(heightActive?"height-":"");
                Write(prefix+"disabled.rgba32f",baseline);Write(prefix+"resident.rgba32f",activePages);
            }
        }
        finally{ctx.ClearState();ps.Dispose();shader.MeshVars.Dispose();foreach(var r in resources.Values)r.Unload();}
    }

    [Fact]
    public void Warp_OwnedPreviewSnapshotReplacementThroughRealRendererCache()
    {
        Vector4 baseColour=new(.2f,.22f,.26f,1),redColour=new(1,0,0,1),blueColour=new(0,0,1,1);
        var initial=new TerrainPreviewPages(1,1,4,[]);
        var red=new TerrainPreviewPages(1,1,4,[Page(0,0,4,redColour)]);
        var blue=new TerrainPreviewPages(1,1,4,[Page(0,0,4,blueColour)]);
        var evicted=new TerrainPreviewPages(1,1,4,[]);
        var shader=new DefaultShader();var mesh=MeshFor(shader,baseColour);initial.Attach(mesh);
        var baseSlots=mesh.Textures[..19];var previousArray=mesh.Textures;
        var piece=new Piece(mesh);var entity=new Entity {Piece=piece};
        const string vertex="""
            struct Out {float4 pos:SV_POSITION;float3 n:NORMAL0;float4 tint:COLOR0;float4 control:COLOR1;
             float4 rawColor:COLOR2;float2 uv0:TEXCOORD0;float2 uv1:TEXCOORD1;float2 uv2:TEXCOORD2;
             float4 tangent:TEXCOORD3;float3 bitangent:TEXCOORD4;};
            Out Main(uint id:SV_VertexID){Out o;float2 uv=float2(id==2?2:0,id==1?2:0);
             o.pos=float4(uv.x*2-1,1-uv.y*2,0,1);o.n=float3(0,0,1);o.tint=1;
             o.control=float4(.25,.25,.25,1);o.rawColor=1;o.uv0=.5;o.uv1=.5;o.uv2=0;
             o.tangent=float4(1,0,0,1);o.bitangent=float3(0,1,0);return o;}
            """;
        using var device=new Device(DriverType.Warp);var ctx=device.ImmediateContext;
        var renderer=new Renderer {Device=device,DeviceContext=ctx};var cache=renderer.RenderableCache;
        cache.OnDeviceCreated(device);
        var ensure=typeof(Renderer).GetMethod("EnsureRenderables",BindingFlags.Instance|BindingFlags.NonPublic);
        var compile=typeof(VantaTwoLayerShader).GetMethod("CompileSource",BindingFlags.NonPublic|BindingFlags.Static);
        using var vs=new VertexShader(device,(byte[])compile.Invoke(null,new object[]{vertex,"PageReplacementVS","vs_4_0"}));
        var ps=shader.VantaFourLayerDeferred.Passes[0].PS;ps.EnsureShader(device);shader.MeshVars.Create(device);
        using var raster=new RasterizerState(device,new RasterizerStateDescription{CullMode=CullMode.None,FillMode=FillMode.Solid,IsDepthClipEnabled=true});
        var desc=new Texture2DDescription{Width=1,Height=1,ArraySize=1,MipLevels=1,Format=Format.R32G32B32A32_Float,
            SampleDescription=new SampleDescription(1,0),BindFlags=BindFlags.RenderTarget,Usage=ResourceUsage.Default};
        using var target=new Texture2D(device,desc);using var view=new RenderTargetView(device,target);
        desc.BindFlags=BindFlags.None;desc.Usage=ResourceUsage.Staging;desc.CpuAccessFlags=CpuAccessFlags.Read;
        using var staging=new Texture2D(device,desc);
        RenderableMesh Frame()
        {
            cache.RenderThreadSync(.01f);
            object[] args=[new RenderableInst{EntityRef=entity}];
            Assert.True((bool)ensure.Invoke(renderer,args));
            var inst=(RenderableInst)args[0];
            // The real SceneThreadSync performs these flag resets after EnsureRenderables.
            foreach(var updated in renderer.UpdatedMeshes)updated.UpdateThisFrame=false;
            renderer.UpdatedMeshes.Clear();
            return Assert.Single(inst.Piece.AllMeshes);
        }
        void Draw(RenderableMesh renderable,Vector4 expected,bool pairReady)
        {
            Assert.True(shader.UpdateMeshVars(renderable));
            uint bits=BitConverter.ToUInt32(shader.MeshVars.Data,0);
            Assert.Equal(pairReady,(bits&TerrainPreviewPages.ResourceMask)==TerrainPreviewPages.ResourceMask);
            ps.Begin(ctx);ctx.OutputMerger.SetRenderTargets(view);ctx.Draw(3,0);
            ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);ps.End(ctx);
            ctx.CopyResource(target,staging);var mapped=ctx.MapSubresource(staging,0,MapMode.Read,SharpDX.Direct3D11.MapFlags.None);
            float[] rgba=new float[4];try{Marshal.Copy(mapped.DataPointer,rgba,0,4);}finally{ctx.UnmapSubresource(staging,0);}
            Assert.InRange(Vector4.Distance(expected,new Vector4(rgba[0],rgba[1],rgba[2],rgba[3])),0,1e-6f);
        }
        try
        {
            ctx.Rasterizer.State=raster;ctx.Rasterizer.SetViewport(0,0,1,1);
            ctx.InputAssembler.PrimitiveTopology=PrimitiveTopology.TriangleList;ctx.VertexShader.Set(vs);
            Frame();cache.Pieces.LoadProc(device,1);cache.Textures.LoadProc(device,int.MaxValue);
            var stable=Frame();Draw(stable,baseColour,true);
            void Transition(TerrainPreviewPages from,TerrainPreviewPages to,Vector4 expected)
            {
                from.ReplaceAttached(mesh,to);
                Assert.True(mesh.UpdateThisFrame);Assert.Equal(MeshUpdateType.Full,mesh.UpdateType);
                Assert.Equal(baseSlots,mesh.Textures[..19]);
                Assert.Throws<InvalidOperationException>(()=>from.ReplaceAttached(mesh,from));
                var pending=Frame();Assert.Same(stable,pending);Assert.False(mesh.UpdateThisFrame);
                Assert.Same(to.Table,pending.Textures[19].Item);Assert.Same(to.Atlas,pending.Textures[20].Item);
                Assert.False(pending.Textures[19].IsLoaded);Assert.False(pending.Textures[20].IsLoaded);
                Draw(pending,baseColour,false);
                Assert.Equal(1,cache.Textures.LoadProc(device,1));
                var partial=Frame();Assert.True(partial.Textures[19].IsLoaded);Assert.False(partial.Textures[20].IsLoaded);
                Draw(partial,baseColour,false);
                Assert.Equal(1,cache.Textures.LoadProc(device,1));
                var ready=Frame();Assert.True(ready.Textures[19].IsLoaded);Assert.True(ready.Textures[20].IsLoaded);
                Draw(ready,expected,true);
            }
            Transition(initial,red,redColour);
            Assert.Same(initial.Table,previousArray[19]);Assert.Same(initial.Atlas,previousArray[20]);
            Transition(red,blue,blueColour);Transition(blue,evicted,baseColour);
            evicted.ReplaceAttached(mesh,evicted);Assert.False(mesh.UpdateThisFrame);
            System.Console.WriteLine("PAGE RESIDENCY renderer cache: empty -> red -> blue -> empty; each transition pending/one uploaded returns exact base; ready draws new snapshot only; source array unchanged.");
        }
        finally{ctx.ClearState();ps.Dispose();shader.MeshVars.Dispose();cache.OnDeviceDestroyed();}
    }
}