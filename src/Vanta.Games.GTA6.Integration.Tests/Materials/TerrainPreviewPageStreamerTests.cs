using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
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

public class TerrainPreviewPageStreamerTests
{
    private static TerrainPreviewPage Page(int x,int y,Vector4 value)=>
        new(x,y,Enumerable.Repeat(value,16).ToArray());

    private static Texture Solid(Vector4 c)
    {
        var bytes=new byte[16];float[] vals=[c.X,c.Y,c.Z,c.W];
        System.Buffer.BlockCopy(vals,0,bytes,0,16);
        return Texture.Create("OriginalStreamBase",1,1,TextureFormat.R32G32B32A32F,
            bytes,false,TextureSamplerPreset.PointClamp);
    }

    private static Mesh MeshFor(DefaultShader shader,Vector4 colour)
    {
        var inputs=shader.CreateShaderInputs();
        inputs.SetUInt32(JenkHash.GenHash("MeshPadding1"),VantaFourLayerShader.Marker);
        inputs.SetFloat4(JenkHash.GenHash("NoiseSettings"),new(1,1,0,0));
        inputs.SetFloat4(JenkHash.GenHash("DecalMasks"),new(1,1,0,0));
        inputs.SetFloat4(JenkHash.GenHash("ParamsMasks"),Vector4.One);
        return new Mesh { Shader=shader,ShaderInputs=inputs,
            Textures=[Solid(colour),null,null,Solid(new(.25f,.25f,.25f,1)),null,
                Solid(colour),Solid(colour),Solid(colour)] };
    }

    [Fact]
    public void ViewDemandIsBoundedDeterministicAndEvictsOutside()
    {
        var mesh=MeshFor(new DefaultShader(),Vector4.One);
        var calls=new List<(int,int)>();
        var stream=new TerrainPreviewPageStreamer(mesh,4,1,4,2,
            (x,y,_)=>{calls.Add((x,y));return Page(x,y,Vector4.One);});
        var initial=stream.Current;
        Assert.Equal(new TerrainPreviewStreamingResult(4,2,1,1,1,0,true),
            stream.Update(Vector2.Zero,Vector2.One,1));
        Assert.Equal(new[]{(1,0)},stream.ResidentAddresses);
        Assert.Equal(new TerrainPreviewStreamingResult(4,2,2,1,1,0,true),
            stream.Update(Vector2.Zero,Vector2.One,1));
        Assert.Equal(new[]{(1,0),(2,0)},stream.ResidentAddresses);
        Assert.Equal(new[]{(1,0),(2,0)},calls);
        var stable=stream.Current;
        var slots=mesh.Textures;
        var idle=stream.Update(Vector2.Zero,Vector2.One,2);
        Assert.False(idle.SnapshotChanged);Assert.Equal(0,idle.RequestedPages);
        Assert.Same(stable,stream.Current);Assert.Same(slots,mesh.Textures);
        Assert.Equal(new TerrainPreviewStreamingResult(1,1,1,1,1,2,true),
            stream.Update(new(.875f,.5f),new(.875f,.5f),1));
        Assert.Equal(new[]{(3,0)},stream.ResidentAddresses);
        Assert.Equal(new TerrainPreviewStreamingResult(0,0,0,0,0,1,true),
            stream.Update(new(2,2),new(3,3),0));
        Assert.Empty(stream.ResidentAddresses);
        Assert.Same(stream.Current.Table,mesh.Textures[19]);
        Assert.NotSame(initial,stream.Current);
        Assert.Throws<ArgumentException>(()=>stream.Update(new(float.NaN,0),Vector2.One,1));
        Assert.Throws<ArgumentOutOfRangeException>(()=>stream.Update(Vector2.Zero,Vector2.One,-1));
    }

    [Fact]
    public void MissingPageRetriesDoNotStarveOthersAndRetainValidPages()
    {
        var mesh=MeshFor(new DefaultShader(),Vector4.One);
        var calls=new List<(int,int)>();
        bool zeroReady=false;
        var stream=new TerrainPreviewPageStreamer(mesh,3,1,4,3,(x,y,_)=>
        {
            calls.Add((x,y));return x==0&&!zeroReady?null:Page(x,y,Vector4.One);
        });
        Assert.Equal(1,stream.Update(Vector2.Zero,Vector2.One,1).LoadedPages);
        Assert.Equal(0,stream.Update(Vector2.Zero,Vector2.One,1).LoadedPages);
        Assert.Equal(1,stream.Update(Vector2.Zero,Vector2.One,1).LoadedPages);
        Assert.Equal(new[]{(1,0),(2,0)},stream.ResidentAddresses);
        zeroReady=true;
        Assert.Equal(1,stream.Update(Vector2.Zero,Vector2.One,1).LoadedPages);
        Assert.Equal(new[]{(1,0),(0,0),(2,0),(0,0)},calls);
        Assert.Equal(0,stream.Update(Vector2.Zero,Vector2.One,9).PendingPages);
        Assert.Equal(4,calls.Count);
    }

    [Fact]
    public void BoundaryDemandIsConservativeAndOverlappingSelectionKeepsRetryCursor()
    {
        var mesh=MeshFor(new DefaultShader(),Vector4.One);
        var calls=new List<(int,int)>();
        var stream=new TerrainPreviewPageStreamer(mesh,2,1,4,2,(x,y,_)=>
        {
            calls.Add((x,y));return x==0?null:Page(x,y,Vector4.One);
        });
        // UV .49 straddles the logical boundary and prefers left.
        var before=stream.Current;
        var noBudget=stream.Update(new(.49f,.5f),new(.49f,.5f),0);
        Assert.Equal(2,noBudget.VisiblePages);
        Assert.Equal(2,noBudget.PendingPages);Assert.False(noBudget.SnapshotChanged);
        Assert.Same(before,stream.Current);
        stream.Update(new(.49f,.5f),new(.49f,.5f),1);
        // Priority flips but the next right page remains selected.
        stream.Update(new(.51f,.5f),new(.51f,.5f),1);
        Assert.Equal(new[]{(0,0),(1,0)},calls);
        Assert.Equal(new[]{(1,0)},stream.ResidentAddresses);
        // No longer in footprint; eviction is allowed even with zero request budget.
        var evict=stream.Update(new(.25f,.5f),new(.25f,.5f),0);
        Assert.Equal(1,evict.EvictedPages);Assert.Empty(stream.ResidentAddresses);
    }
    [Fact]
    public void CancellationInvalidDataAndStaleSnapshotNeverPublishPartialState()
    {
        var mesh=MeshFor(new DefaultShader(),Vector4.One);
        using var cts=new CancellationTokenSource();
        int mode=0,calls=0;
        var stream=new TerrainPreviewPageStreamer(mesh,2,1,4,2,(x,y,_)=>
        {
            calls++;
            if(mode==0&&calls==2)cts.Cancel();
            if(mode==1&&x==1)return Page(x,y,new(float.NaN,0,0,1));
            if(mode==2&&x==1)throw new InvalidOperationException("Source failure.");
            return Page(x,y,Vector4.One);
        });
        var initial=stream.Current;var meshSlots=mesh.Textures;
        Assert.Throws<OperationCanceledException>(()=>stream.Update(Vector2.Zero,Vector2.One,2,cts.Token));
        Assert.Same(initial,stream.Current);Assert.Same(meshSlots,mesh.Textures);
        Assert.Empty(stream.ResidentAddresses);
        mode=1;
        Assert.Throws<ArgumentException>(()=>stream.Update(Vector2.Zero,Vector2.One,2));
        Assert.Same(initial,stream.Current);Assert.Same(meshSlots,mesh.Textures);
        mode=2;
        Assert.Throws<InvalidOperationException>(()=>stream.Update(Vector2.Zero,Vector2.One,2));
        Assert.Same(initial,stream.Current);Assert.Empty(stream.ResidentAddresses);
        mode=3;
        Assert.Equal(2,stream.Update(Vector2.Zero,Vector2.One,2).LoadedPages);
        var foreign=new TerrainPreviewPages(2,1,4,[]);
        stream.Current.ReplaceAttached(mesh,foreign);
        int previousCalls=calls;
        Assert.Throws<InvalidOperationException>(()=>stream.Update(Vector2.Zero,Vector2.One,2));
        Assert.Equal(previousCalls,calls);
        Assert.Same(foreign.Table,mesh.Textures[19]);
        Assert.Equal(2,stream.ResidentAddresses.Length);
    }

    [Fact]
    public void FailedViewportTransitionDoesNotEvictPreviouslyResidentPage()
    {
        var mesh=MeshFor(new DefaultShader(),Vector4.One);
        bool fail=true;
        TerrainPreviewPageStreamer stream=null;
        stream=new TerrainPreviewPageStreamer(mesh,2,1,4,1,(x,y,_)=>
        {
            if(x==1&&fail)
                // A source cannot re-enter a frame update; even tentative eviction rolls back.
                stream.Update(Vector2.Zero,Vector2.One,0);
            return Page(x,y,Vector4.One);
        });
        stream.Update(new(.25f,.5f),new(.25f,.5f),1);
        var stable=stream.Current;var slots=mesh.Textures;
        Assert.Throws<InvalidOperationException>(()=>stream.Update(new(.75f,.5f),new(.75f,.5f),1));
        Assert.Same(stable,stream.Current);Assert.Same(slots,mesh.Textures);
        Assert.Equal(new[]{(0,0)},stream.ResidentAddresses);
        fail=false;
        var move=stream.Update(new(.75f,.5f),new(.75f,.5f),1);
        Assert.Equal(1,move.EvictedPages);Assert.Equal(1,move.LoadedPages);
        Assert.Equal(new[]{(1,0)},stream.ResidentAddresses);
    }
    [Fact]
    public void SourceTexelsAreOwnedByCallerButResidentCopiesStayImmutable()
    {
        var mesh=MeshFor(new DefaultShader(),Vector4.One);
        var original=Page(0,0,new(1,0,0,1));
        var stream=new TerrainPreviewPageStreamer(mesh,2,1,4,2,
            (x,y,_)=>x==0?original:Page(x,y,new(0,0,1,1)));
        stream.Update(new(.25f,.5f),new(.25f,.5f),1);
        original.Texels[0]=Vector4.Zero;
        stream.Update(Vector2.Zero,Vector2.One,1);
        Assert.Equal(1f,BitConverter.ToSingle(stream.Current.Atlas.Data,0));
        Assert.Equal(1f,BitConverter.ToSingle(stream.Current.Atlas.Data,12));
        Assert.Throws<ArgumentOutOfRangeException>(()=>
            new TerrainPreviewPageStreamer(MeshFor(new DefaultShader(),Vector4.One),128,128,128,65,
                (x,y,_)=>null));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Warp_ViewportResidencyThroughRealCacheFallsBackUntilBothUploadsComplete(bool asyncSource)
    {
        Vector4 baseColour=new(.2f,.22f,.26f,1),red=new(1,0,0,1),blue=new(0,0,1,1);
        var shader=new DefaultShader();var mesh=MeshFor(shader,baseColour);
        var gates=new[]{new TaskCompletionSource<TerrainPreviewPage>(TaskCreationOptions.RunContinuationsAsynchronously),
            new TaskCompletionSource<TerrainPreviewPage>(TaskCreationOptions.RunContinuationsAsynchronously)};
        var stream=asyncSource?null:new TerrainPreviewPageStreamer(mesh,2,1,4,1,(x,y,_)=>Page(x,y,x==0?red:blue));
        using var worker=asyncSource?new TerrainPreviewAsyncPageStreamer(mesh,2,1,4,1,1,(x,y,_)=>gates[x].Task):null;
        var entity=new Entity {Piece=new Piece(mesh)};
        const string vertex="""
            struct Out {float4 pos:SV_POSITION;float3 n:NORMAL0;float4 tint:COLOR0;float4 control:COLOR1;
            float4 rawColor:COLOR2;float2 uv0:TEXCOORD0;float2 uv1:TEXCOORD1;float2 uv2:TEXCOORD2;
            float4 tangent:TEXCOORD3;float3 bitangent:TEXCOORD4;};
            Out Main(uint id:SV_VertexID){Out o;float2 uv=float2(id==2?2:0,id==1?2:0);
            o.pos=float4(uv.x*2-1,1-uv.y*2,0,1);o.n=float3(0,0,1);o.tint=1;
            o.control=float4(.25,.25,.25,1);o.rawColor=1;o.uv0=float2(UVPLACE,.5);o.uv1=.5;o.uv2=0;
            o.tangent=float4(1,0,0,1);o.bitangent=float3(0,1,0);return o;}
            """;
        using var device=new Device(DriverType.Warp);var ctx=device.ImmediateContext;
        var renderer=new Renderer{Device=device,DeviceContext=ctx};var cache=renderer.RenderableCache;
        cache.OnDeviceCreated(device);
        var ensure=typeof(Renderer).GetMethod("EnsureRenderables",BindingFlags.Instance|BindingFlags.NonPublic);
        var compile=typeof(VantaTwoLayerShader).GetMethod("CompileSource",BindingFlags.NonPublic|BindingFlags.Static);
        byte[] Compile(string u)=>(byte[])compile.Invoke(null,new object[]{vertex.Replace("UVPLACE",u),"PageStreamVS","vs_4_0"});
        using var vsFirst=new VertexShader(device,Compile(".25"));
        using var vsSecond=new VertexShader(device,Compile(".75"));
        var ps=shader.VantaFourLayerDeferred.Passes[0].PS;ps.EnsureShader(device);shader.MeshVars.Create(device);
        using var raster=new RasterizerState(device,new RasterizerStateDescription{CullMode=CullMode.None,
            FillMode=FillMode.Solid,IsDepthClipEnabled=true});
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
            foreach(var updated in renderer.UpdatedMeshes)updated.UpdateThisFrame=false;
            renderer.UpdatedMeshes.Clear();
            return Assert.Single(inst.Piece.AllMeshes);
        }
        var readbacks=new List<float>();
        void Draw(RenderableMesh r,bool second,Vector4 expected,bool ready)
        {
            ctx.VertexShader.Set(second?vsSecond:vsFirst);
            Assert.True(shader.UpdateMeshVars(r));
            uint bits=BitConverter.ToUInt32(shader.MeshVars.Data,0);
            Assert.Equal(ready,(bits&TerrainPreviewPages.ResourceMask)==TerrainPreviewPages.ResourceMask);
            ps.Begin(ctx);ctx.OutputMerger.SetRenderTargets(view);ctx.Draw(3,0);
            ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);ps.End(ctx);
            ctx.CopyResource(target,staging);
            var mapped=ctx.MapSubresource(staging,0,MapMode.Read,SharpDX.Direct3D11.MapFlags.None);
            float[] rgba=new float[4];
            try{Marshal.Copy(mapped.DataPointer,rgba,0,4);}finally{ctx.UnmapSubresource(staging,0);}
            Assert.InRange(Vector4.Distance(expected,new(rgba[0],rgba[1],rgba[2],rgba[3])),0,1e-6f);
            readbacks.AddRange(rgba);
        }
        try
        {
            ctx.Rasterizer.State=raster;ctx.Rasterizer.SetViewport(0,0,1,1);
            ctx.InputAssembler.PrimitiveTopology=PrimitiveTopology.TriangleList;
            Frame();cache.Pieces.LoadProc(device,1);cache.Textures.LoadProc(device,int.MaxValue);
            Draw(Frame(),false,baseColour,true);Draw(Frame(),true,baseColour,true);
            void Move(Vector2 uv,Vector4 first,Vector4 second)
            {
                if(worker==null)
                    Assert.True(stream.Update(uv,uv,1).SnapshotChanged);
                else
                {
                    var step=worker.Update(uv,uv,1);
                    if(uv.X<=1)
                    {
                        Assert.Equal(1,step.StartedRequests);
                        // Worker is intentionally held. The prior page has been evicted
                        // and a complete empty snapshot, if needed, still draws only base.
                        Frame();cache.Textures.LoadProc(device,int.MaxValue);
                        var waiting=Frame();Draw(waiting,false,baseColour,true);Draw(waiting,true,baseColour,true);
                        int x=uv.X<.5f?0:1;
                        gates[x].TrySetResult(Page(x,0,x==0?red:blue));
                        Assert.True(SpinWait.SpinUntil(()=>
                            worker.Update(uv,uv,1).Residency.LoadedPages==1,TimeSpan.FromSeconds(5)));
                    }
                    else Assert.True(step.Residency.SnapshotChanged);
                }
                var pending=Frame();Draw(pending,false,baseColour,false);Draw(pending,true,baseColour,false);
                Assert.Equal(1,cache.Textures.LoadProc(device,1));
                var partial=Frame();Draw(partial,false,baseColour,false);Draw(partial,true,baseColour,false);
                Assert.Equal(1,cache.Textures.LoadProc(device,1));
                var ready=Frame();Draw(ready,false,first,true);Draw(ready,true,second,true);
            }
            Move(new(.25f,.5f),red,baseColour);
            Move(new(.75f,.5f),baseColour,blue);
            Move(new(2,2),baseColour,baseColour);
            Assert.Empty(worker==null?stream.ResidentAddresses:worker.ResidentAddresses);
            var qa=Environment.GetEnvironmentVariable("VANTA_PAGE_STREAM_QA_DIR");
            if(!string.IsNullOrWhiteSpace(qa))
            {
                Directory.CreateDirectory(qa);
                var pixels=readbacks.ToArray();var bytes=new byte[pixels.Length*sizeof(float)];
                System.Buffer.BlockCopy(pixels,0,bytes,0,bytes.Length);
                File.WriteAllBytes(Path.Combine(qa,asyncSource?"stream-residency-async.rgba32f":"stream-residency.rgba32f"),bytes);
            }
            System.Console.WriteLine("PAGE STREAM WARP UV.25->UV.75->outside; 1 resident, fallback under partial uploads, old page absent.");
        }
        finally{foreach(var gate in gates)gate.TrySetResult(null);ctx.ClearState();ps.Dispose();shader.MeshVars.Dispose();cache.OnDeviceDestroyed();}
    }
}
