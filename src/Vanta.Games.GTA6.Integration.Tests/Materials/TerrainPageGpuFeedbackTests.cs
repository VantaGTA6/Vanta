using System;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using System.Reflection;
using Vanta.Core.Engine;
using Vanta.Core.Rendering;
using Vanta.Core.Shaders;
using Vanta.Core.Utilities;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;
using Xunit;
using Device=SharpDX.Direct3D11.Device;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class TerrainPageGpuFeedbackTests
{
    private static VertexShader Quad(Device device,string uvExpression)
    {
        var source="""
            struct O {float4 p:SV_POSITION;float2 uv:TEXCOORD0;};
            O Main(uint id:SV_VertexID) {
                O o;float2 uv=float2(id==2?2:0,id==1?2:0);
                o.p=float4(uv.x*2-1,1-uv.y*2,0,1);o.uv=EXPR;return o;
            }
            """.Replace("EXPR",uvExpression);
        var method=typeof(VantaTwoLayerShader).GetMethod("CompileSource",BindingFlags.NonPublic|BindingFlags.Static);
        return new VertexShader(device,(byte[])method.Invoke(null,new object[]{source,"OriginalFeedbackVS","vs_4_0"}));
    }

    private static TerrainPageFeedbackFrame Read(TerrainPageGpuFeedback feedback,DeviceContext context)
    {
        context.Flush();
        TerrainPageFeedbackFrame result=null;
        Assert.True(SpinWait.SpinUntil(()=>feedback.TryRead(context,out result),TimeSpan.FromSeconds(3)));
        return result;
    }

    private static Mesh MeshFor()
    {
        var shader=new DefaultShader();
        var inputs=shader.CreateShaderInputs();
        inputs.SetUInt32(JenkHash.GenHash("MeshPadding1"),VantaFourLayerShader.Marker);
        return new Mesh{Shader=shader,ShaderInputs=inputs,Textures=new Texture[8]};
    }

    private static TerrainPreviewPage Page(int x,int y) =>
        new(x,y,Enumerable.Repeat(Vector4.One,16).ToArray());

    [Fact]
    public void WarpSparseFeedbackSelectsObservedPagesNotRectangularHull()
    {
        using var device=new Device(DriverType.Warp);var ctx=device.ImmediateContext;
        using var feedback=new TerrainPageGpuFeedback(device,16,4,4,1,4);
        using var left=Quad(device,"float2(.05+.15*uv.x,.2+.6*uv.y)");
        using var right=Quad(device,"float2(.80+.15*uv.x,.2+.6*uv.y)");
        using var raster=new RasterizerState(device,new RasterizerStateDescription{CullMode=CullMode.None,FillMode=FillMode.Solid});
        ctx.Rasterizer.State=raster;ctx.InputAssembler.PrimitiveTopology=PrimitiveTopology.TriangleList;
        Assert.True(feedback.BeginCapture(ctx,1));
        ctx.Rasterizer.SetViewport(0,0,8,4);ctx.VertexShader.Set(left);ctx.Draw(3,0);
        ctx.Rasterizer.SetViewport(8,0,8,4);ctx.VertexShader.Set(right);ctx.Draw(3,0);
        feedback.EndCapture(ctx);
        Assert.False(feedback.BeginCapture(ctx,2)); // bounded outstanding readback
        var result=Read(feedback,ctx);
        Assert.Equal(1,result.FrameId);
        Assert.Equal(new[]{new TerrainPageFeedbackSample(0,0,32,0),new TerrainPageFeedbackSample(3,0,32,0)},result.Pages);
        Assert.Throws<ArgumentOutOfRangeException>(()=>feedback.BeginCapture(ctx,1));
        var mesh=MeshFor();
        var stream=new TerrainPreviewPageStreamer(mesh,4,1,4,2,(x,y,_)=>Page(x,y));
        var state=stream.UpdateFeedback(result,2);
        Assert.Equal(2,state.ResidentPages);
        Assert.Equal(new[]{(0,0),(3,0)},stream.ResidentAddresses);

        // Same capture can drive the actual World Editor sync on a registered explicit mesh.
        var entity=new Entity{Piece=new Piece{AllModels=[new Model{Meshes=[MeshFor()]}]}};
        var level=new Level();var scene=new Scene(null){Camera=new Camera{Position=new Vector3(40,50,10)}};
        level.Scene=scene;scene.AllLevels.Add(level);level.Add(entity);level.InitRenderData();
        var binding=level.RenderData.RegisterAuthoredTerrainPages(entity,entity.Piece.AllModels[0].Meshes[0],
            Vector2.Zero,new Vector2(100),1,2,4,1,4,2,2,(x,y,_)=>Task.FromResult(Page(x,y)));
        var renderer=new Renderer();
        try
        {
            Assert.True(binding.SubmitGpuFeedback(result,TerrainPageFeedbackCamera.Capture(scene.Camera)));
            Assert.False(binding.SubmitGpuFeedback(result,TerrainPageFeedbackCamera.Capture(scene.Camera)));
            Assert.True(SpinWait.SpinUntil(()=>{renderer.SceneThreadSync([scene]);
                return binding.Current.MissingPages(Vector2.Zero,Vector2.One).Count()==2;},TimeSpan.FromSeconds(3)));
            Assert.Equal(new[]{(1,0),(2,0)},binding.Current.MissingPages(Vector2.Zero,Vector2.One));
            scene.Camera.ViewMatrix=Matrix4x4.CreateRotationZ(.2f); // stale capture discarded even without movement
            Assert.True(SpinWait.SpinUntil(()=>{renderer.SceneThreadSync([scene]);
                return binding.Current.MissingPages(Vector2.Zero,Vector2.One).SequenceEqual(new[]{(0,0),(2,0),(3,0)});},
                TimeSpan.FromSeconds(3)));
        }
        finally{level.Dispose();ctx.ClearState();}
    }

    [Fact]
    public void WarpSceneSyncAutomaticallyCapturesExplicitWorldTriangles()
    {
        using var device=new Device(DriverType.Warp);var ctx=device.ImmediateContext;
        var renderer=new Renderer{Device=device,DeviceContext=ctx};
        var entity=new Entity{Piece=new Piece{AllModels=[new Model{Meshes=[MeshFor()]}]}};
        var level=new Level();var scene=new Scene(null){Camera=new Camera{Position=Vector3.Zero}};
        level.Scene=scene;scene.AllLevels.Add(level);level.Add(entity);level.InitRenderData();
        var binding=level.RenderData.RegisterAuthoredTerrainPages(entity,entity.Piece.AllModels[0].Meshes[0],
            new Vector2(-50),new Vector2(50),1,2,4,1,4,2,2,(x,y,_)=>Task.FromResult(Page(x,y)));
        TerrainPageFeedbackVertex V(float x,float y,float u,float v)=>new(new(x,y,.5f),new(u,v));
        var geometry=new TerrainPageFeedbackGeometry([
            V(-1,1,.05f,.2f),V(-1,-1,.05f,.8f),V(0,1,.20f,.2f),V(0,-1,.20f,.8f),
            V(0,1,.80f,.2f),V(0,-1,.80f,.8f),V(1,1,.95f,.2f),V(1,-1,.95f,.8f)],
            [0,1,2,1,3,2,4,5,6,5,7,6]);
        binding.EnableAutomaticGpuFeedback(geometry,16,4);
        try
        {
            Assert.True(SpinWait.SpinUntil(()=>{renderer.SceneThreadSync([scene]);ctx.Flush();
                return binding.Current.MissingPages(Vector2.Zero,Vector2.One).SequenceEqual(new[]{(1,0),(2,0)});},
                TimeSpan.FromSeconds(5)),binding.FeedbackError??binding.LastError??"Automatic feedback did not publish.");
            Assert.Null(binding.FeedbackError);
            // Delayed readback must not keep pages after the capture camera moves out.
            scene.Camera.Position=new Vector3(1000,0,0);
            Assert.True(SpinWait.SpinUntil(()=>{renderer.SceneThreadSync([scene]);ctx.Flush();
                return binding.Current.MissingPages(Vector2.Zero,Vector2.One).Count()==4;},TimeSpan.FromSeconds(5)));
            renderer.SceneThreadSync([scene]);
            Assert.Null(binding.FeedbackError);
            Assert.Null(binding.LastError);
        }
        finally{level.Dispose();ctx.ClearState();}
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WarpAutomaticFeedbackExcludesOccludedPageAndRevealsItAfterRemoval(bool reversed)
    {
        using var device=new Device(DriverType.Warp);var ctx=device.ImmediateContext;
        var renderer=new Renderer{Device=device,DeviceContext=ctx};
        var entity=new Entity{Piece=new Piece{AllModels=[new Model{Meshes=[MeshFor()]}]}};
        var level=new Level();var scene=new Scene(null){Camera=new Camera{Position=Vector3.Zero}};
        level.Scene=scene;scene.AllLevels.Add(level);level.Add(entity);level.InitRenderData();
        var binding=level.RenderData.RegisterAuthoredTerrainPages(entity,entity.Piece.AllModels[0].Meshes[0],
            new Vector2(-50),new Vector2(50),1,2,4,1,4,2,2,(x,y,_)=>Task.FromResult(Page(x,y)));
        TerrainPageFeedbackVertex V(float x,float y,float u,float v)=>new(new(x,y,.5f),new(u,v));
        var geometry=new TerrainPageFeedbackGeometry([
            V(-1,1,.05f,.2f),V(-1,-1,.05f,.8f),V(0,1,.20f,.2f),V(0,-1,.20f,.8f),
            V(0,1,.80f,.2f),V(0,-1,.80f,.8f),V(1,1,.95f,.2f),V(1,-1,.95f,.8f)],
            [0,1,2,1,3,2,4,5,6,5,7,6]);
        float closer=reversed?.8f:.2f;
        var cover=new TerrainPageOccluderGeometry([new(0,-1,closer),new(1,-1,closer),new(0,1,closer),new(1,1,closer)],
            [0,1,2,1,3,2]);
        bool Until(params (int,int)[] missing)=>SpinWait.SpinUntil(()=>{
            renderer.SceneThreadSync([scene]);ctx.Flush();
            return binding.Current.MissingPages(Vector2.Zero,Vector2.One).SequenceEqual(missing);
        },TimeSpan.FromSeconds(5));
        try
        {
            binding.EnableAutomaticGpuFeedback(geometry,16,4,cover,reversed);
            Assert.True(Until((1,0),(2,0),(3,0)),binding.FeedbackError??binding.LastError??"Occluded page was unexpectedly selected.");
            Assert.Null(binding.FeedbackError);
            binding.EnableAutomaticGpuFeedback(geometry,16,4,occluders:null,reversedDepth:reversed);
            Assert.True(Until((1,0),(2,0)),"Page was not restored after explicit occluder removal.");
            Assert.Null(binding.FeedbackError);Assert.Null(binding.LastError);
        }
        finally{level.Dispose();ctx.ClearState();}
    }
    [Fact]
    public void WarpFeedbackReportsMinifiedFootprintAndNeighbourPages()
    {
        using var device=new Device(DriverType.Warp);var ctx=device.ImmediateContext;
        using var feedback=new TerrainPageGpuFeedback(device,4,4,4,1,4);
        using var vertex=Quad(device,"uv");
        using var raster=new RasterizerState(device,new RasterizerStateDescription{CullMode=CullMode.None,FillMode=FillMode.Solid});
        ctx.Rasterizer.State=raster;ctx.InputAssembler.PrimitiveTopology=PrimitiveTopology.TriangleList;
        Assert.True(feedback.BeginCapture(ctx,10));ctx.VertexShader.Set(vertex);ctx.Draw(3,0);feedback.EndCapture(ctx);
        var result=Read(feedback,ctx);
        Assert.Equal(4,result.Pages.Count);
        Assert.All(result.Pages,p=>Assert.Equal(2,p.FinestMip));
        Assert.True(result.Pages.Sum(p=>p.PixelCount)>16);
        Assert.True(feedback.BeginCapture(ctx,11));feedback.EndCapture(ctx); // no visible geometry
        Assert.Empty(Read(feedback,ctx).Pages);
        ctx.ClearState();
    }
}
