using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Vanta.Core.Engine;
using Vanta.Core.Rendering;
using Vanta.Core.Shaders;
using Vanta.Core.Utilities;
using Xunit;
using SharpDX.Direct3D;
using Device=SharpDX.Direct3D11.Device;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class TerrainWorldPageBindingTests
{
    private static (Level Level,Scene Scene,Entity Entity,Mesh Mesh) Fixture()
    {
        var shader=new DefaultShader();
        var inputs=shader.CreateShaderInputs();
        inputs.SetUInt32(JenkHash.GenHash("MeshPadding1"),VantaFourLayerShader.Marker);
        var mesh=new Mesh{Shader=shader,ShaderInputs=inputs,Textures=new Texture[8]};
        var entity=new Entity{Piece=new Piece{AllModels=[new Model{Meshes=[mesh]}]}};
        var level=new Level("Authored world QA");
        var scene=new Scene(null){Camera=new Camera{Position=new Vector3(25,50,20)}};
        level.Scene=scene;
        scene.AllLevels.Add(level);
        level.Add(entity);
        level.InitRenderData();
        return(level,scene,entity,mesh);
    }

    private static TerrainPreviewPage Page(int x,int y) =>
        new(x,y,Enumerable.Repeat(new Vector4(x==0?1:0,0,x==1?1:0,1),16).ToArray());

    [Fact]
    public async Task RealSceneSyncAutomaticallyUpdatesCameraDemandAndCancelsOnExit()
    {
        var f=Fixture();
        var renderer=new Renderer();
        var requested=new System.Collections.Concurrent.ConcurrentQueue<int>();
        var first=new TaskCompletionSource<TerrainPreviewPage>(TaskCreationOptions.RunContinuationsAsynchronously);
        var second=new TaskCompletionSource<TerrainPreviewPage>(TaskCreationOptions.RunContinuationsAsynchronously);
        var started=new SemaphoreSlim(0);
        var canceled=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var binding=f.Level.RenderData.RegisterAuthoredTerrainPages(f.Entity,f.Mesh,
            Vector2.Zero,new Vector2(100),1,1,2,1,4,1,1,
            (x,y,token)=>
            {
                requested.Enqueue(x);started.Release();
                if(x==1)token.Register(()=>canceled.TrySetResult());
                return x==0?first.Task:second.Task;
            });
        try
        {
            renderer.SceneThreadSync([f.Scene]);
            await started.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.Equal(new[]{0},requested.ToArray());
            Assert.Equal(1,binding.LastResult.StartedRequests);
            Assert.Equal(0,binding.LastResult.Residency.ResidentPages);
            first.SetResult(Page(0,0));
            await Until(()=>{renderer.SceneThreadSync([f.Scene]);return binding.LastResult.Residency.ResidentPages==1;});
            Assert.Single(binding.Current.MissingPages(Vector2.Zero,Vector2.One));
            f.Scene.Camera.Position=new Vector3(75,50,20);
            renderer.SceneThreadSync([f.Scene]);
            await started.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.Equal(new[]{0,1},requested.ToArray());
            Assert.Equal(0,binding.LastResult.Residency.ResidentPages);
            f.Scene.DontRender=true;
            renderer.SceneThreadSync([f.Scene]);
            await canceled.Task.WaitAsync(TimeSpan.FromSeconds(3));
            second.TrySetResult(Page(1,0));
            Assert.Equal(0,binding.LastResult.Residency.ResidentPages);
            Assert.Equal(2,binding.Current.MissingPages(Vector2.Zero,Vector2.One).Count());
            f.Level.Remove(f.Entity);
            renderer.SceneThreadSync([f.Scene]);
            Assert.False(f.Level.RenderData.UnregisterAuthoredTerrainPages(binding));
            Assert.Equal(8,f.Mesh.Textures.Length);
        }
        finally { first.TrySetCanceled();second.TrySetCanceled();f.Level.Dispose();started.Dispose(); }
    }

    [Fact]
    public async Task InvalidPageDoesNotAbortSceneAndRestoresMaterialSlots()
    {
        var f=Fixture();
        var renderer=new Renderer();
        var binding=f.Level.RenderData.RegisterAuthoredTerrainPages(f.Entity,f.Mesh,
            Vector2.Zero,new Vector2(100),1,1,2,1,4,1,1,
            (x,y,token)=>Task.FromResult(new TerrainPreviewPage(x,y,[Vector4.One])));
        try
        {
            await Until(()=>{renderer.SceneThreadSync([f.Scene]);return binding.LastError!=null;});
            Assert.Equal(8,f.Mesh.Textures.Length);
            Assert.False(f.Level.RenderData.UnregisterAuthoredTerrainPages(binding));
        }
        finally{f.Level.Dispose();}
    }
    [Fact]
    public void WarpSceneSyncRebuildsCachedMeshOnRegisterAndUnregister()
    {
        var f=Fixture();
        // Use the regular Piece constructor so renderer cache sees its normal LOD/model list.
        f.Entity.Piece=new Piece(f.Mesh);
        var bytes = new byte[16];System.Buffer.BlockCopy(new float[]{.2f,.3f,.4f,1},0,bytes,0,16);
        var baseTexture=Texture.Create("Authored QA",1,1,TextureFormat.R32G32B32A32F,bytes,false,TextureSamplerPreset.PointClamp);
        f.Mesh.Textures[0]=baseTexture;
        using var device=new Device(DriverType.Warp);
        var renderer=new Renderer {Device=device,DeviceContext=device.ImmediateContext};
        var cache=renderer.RenderableCache;cache.OnDeviceCreated(device);
        var data=f.Level.RenderData;
        data.Insts=[new RenderableInst {EntityRef=f.Entity}];data.FirstStreamInst=1;
        RenderableMesh Frame()
        {
            cache.RenderThreadSync(.01f);
            renderer.SceneThreadSync([f.Scene]);
            return data.Insts[0].Piece?.AllMeshes?[0];
        }
        try
        {
            Frame();cache.Pieces.LoadProc(device,int.MaxValue);cache.Textures.LoadProc(device,int.MaxValue);
            Assert.Equal(8,Frame().Textures.Length);
            var binding=data.RegisterAuthoredTerrainPages(f.Entity,f.Mesh,Vector2.Zero,new Vector2(100),
                1,1,2,1,4,1,1,(x,y,_)=>Task.FromResult(Page(x,y)));
            var after=Frame();
            Assert.Equal(21,after.Textures.Length);
            Assert.Same(baseTexture,f.Mesh.Textures[0]);
            Assert.True(data.UnregisterAuthoredTerrainPages(binding));
            Assert.Equal(8,Frame().Textures.Length);
            Assert.Same(baseTexture,f.Mesh.Textures[0]);
        }
        finally{device.ImmediateContext.ClearState();cache.OnDeviceDestroyed();f.Level.Dispose();}
    }
    [Fact]
    public void AdmissionBudgetCountsActiveAtlasMipBytesAndReleasesOnUnregister()
    {
        var f=Fixture();
        var otherFixture=Fixture();
        f.Level.Add(otherFixture.Entity);
        var data=f.Level.RenderData;
        long expected=TerrainPreviewPages.EstimateResidentTextureBytes(2,1,4,2);
        Assert.Equal((2*16)+(8*4+4*2+2*1)*16,expected);
        data.AuthoredTerrainTextureBudgetBytes=expected;
        TerrainWorldPageBinding Register(Entity e,Mesh m) => data.RegisterAuthoredTerrainPages(e,m,
            Vector2.Zero,new Vector2(100),1,2,2,1,4,2,2,(x,y,_)=>Task.FromResult(Page(x,y)));
        try
        {
            var a=Register(f.Entity,f.Mesh);
            Assert.Equal(expected,data.AuthoredTerrainReservedTextureBytes);
            Assert.Throws<InvalidOperationException>(()=>Register(otherFixture.Entity,otherFixture.Mesh));
            Assert.Equal(8,otherFixture.Mesh.Textures.Length);
            Assert.True(data.UnregisterAuthoredTerrainPages(a));
            Assert.Equal(0,data.AuthoredTerrainReservedTextureBytes);
            var b=Register(otherFixture.Entity,otherFixture.Mesh);
            Assert.Equal(expected,data.AuthoredTerrainReservedTextureBytes);
            f.Level.Remove(otherFixture.Entity);
            new Renderer().SceneThreadSync([f.Scene]);
            Assert.Equal(0,data.AuthoredTerrainReservedTextureBytes);
            Assert.False(data.UnregisterAuthoredTerrainPages(b));
        }
        finally{f.Level.Dispose();otherFixture.Level.Dispose();}
    }
    private static async Task Until(Func<bool> condition)
    {
        var stop=DateTime.UtcNow+TimeSpan.FromSeconds(3);
        while(!condition())
        {
            if(DateTime.UtcNow>=stop)throw new TimeoutException("Page did not publish on a synchronized frame.");
            await Task.Delay(5);
        }
    }

    [Fact]
    public void RegistrationRejectsSharedForeignAndInvalidMeshes()
    {
        var f=Fixture();
        try
        {
            Task<TerrainPreviewPage> Source(int x,int y,CancellationToken _) => Task.FromResult(Page(x,y));
            TerrainWorldPageBinding Register(Entity e,Mesh m,Vector2 min,Vector2 max) =>
                f.Level.RenderData.RegisterAuthoredTerrainPages(e,m,min,max,1,1,2,1,4,1,1,Source);
            Assert.Throws<ArgumentException>(()=>Register(new Entity(),f.Mesh,Vector2.Zero,Vector2.One));
            Assert.Throws<ArgumentException>(()=>Register(f.Entity,new Mesh(),Vector2.Zero,Vector2.One));
            Assert.Throws<ArgumentException>(()=>Register(f.Entity,f.Mesh,Vector2.One,Vector2.Zero));
            var other=new Entity{Piece=f.Entity.Piece};f.Level.Add(other);
            Assert.Throws<ArgumentException>(()=>Register(f.Entity,f.Mesh,Vector2.Zero,Vector2.One));
            f.Level.Remove(other);
            var binding=Register(f.Entity,f.Mesh,Vector2.Zero,Vector2.One);
            Assert.Throws<ArgumentException>(()=>Register(f.Entity,f.Mesh,Vector2.Zero,Vector2.One));
            Assert.True(f.Level.RenderData.UnregisterAuthoredTerrainPages(binding));
            Assert.Equal(8,f.Mesh.Textures.Length);
            Assert.True(f.Level.RenderData.UnregisterAuthoredTerrainPages(Register(f.Entity,f.Mesh,Vector2.Zero,Vector2.One)));
        }
        finally{f.Level.Dispose();}
    }
}
