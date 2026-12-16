using System;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Vanta.Core.Engine;
using Vanta.Core.Shaders;
using Vanta.Core.Utilities;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class TerrainPreviewAsyncPageStreamerTests
{
    private static readonly Vector2 Left=new(.25f,.5f),Right=new(.75f,.5f),Outside=new(2,2);
    private static Mesh MeshFor()
    {
        var shader=new DefaultShader();var inputs=shader.CreateShaderInputs();
        inputs.SetUInt32(JenkHash.GenHash("MeshPadding1"),VantaFourLayerShader.Marker);
        return new Mesh{Shader=shader,ShaderInputs=inputs,Textures=new Texture[8]};
    }
    private static TerrainPreviewPage Page(int x,int y,Vector4 value)=>
        new(x,y,Enumerable.Repeat(value,16).ToArray());

    private sealed class Gate
    {
        public readonly TaskCompletionSource<CancellationToken> Started=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly TaskCompletionSource<TerrainPreviewPage> Release=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly TaskCompletionSource<bool> Canceled=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public async Task<TerrainPreviewPage> Load(CancellationToken token)
        {
            using var registration=token.Register(()=>Canceled.TrySetResult(true));
            Started.TrySetResult(token);
            return await Release.Task.ConfigureAwait(false); // deliberately uncooperative until explicitly released
        }
    }
    private static async Task<TerrainPreviewAsyncStreamingResult> AdvanceUntil(
        TerrainPreviewAsyncPageStreamer stream,Vector2 uv,Func<TerrainPreviewAsyncStreamingResult,bool> done)
    {
        var deadline=DateTime.UtcNow.AddSeconds(5);
        while(DateTime.UtcNow<deadline)
        {
            var result=stream.Update(uv,uv,1);
            if(done(result))return result;
            await Task.Yield();
        }
        throw new TimeoutException("Worker did not reach the expected frame state.");
    }
    private static Task<T> Bounded<T>(Task<T> task)=>task.WaitAsync(TimeSpan.FromSeconds(5));

    [Fact]
    public async Task WorkerCannotPublishUntilFrameCollectsCompletedPage()
    {
        var gate=new Gate();var mesh=MeshFor();
        using var stream=new TerrainPreviewAsyncPageStreamer(mesh,2,1,4,1,1,(x,y,token)=>gate.Load(token));
        var initial=stream.Current;
        try
        {
            var started=stream.Update(Left,Left,1);
            Assert.Equal(1,started.StartedRequests);Assert.Equal(1,started.OutstandingRequests);
            Assert.False(started.Residency.SnapshotChanged);
            await Bounded(gate.Started.Task);
            Assert.Same(initial.Table,mesh.Textures[19]);
            var waiting=stream.Update(Left,Left,1);
            Assert.Equal(0,waiting.StartedRequests);
            Assert.False(waiting.Residency.SnapshotChanged);
            gate.Release.TrySetResult(Page(0,0,new(1,0,0,1)));
            Assert.Same(initial.Table,mesh.Textures[19]);
            var completed=await AdvanceUntil(stream,Left,r=>r.Residency.LoadedPages==1);
            Assert.Equal(0,completed.OutstandingRequests);
            Assert.Equal(new[]{(0,0)},stream.ResidentAddresses);
            Assert.NotSame(initial.Table,mesh.Textures[19]);
        }
        finally{gate.Release.TrySetResult(null);}
    }

    [Fact]
    public async Task ViewChangeCancelsPendingAndRetiredWorkersStillCountAgainstBudget()
    {
        var left=new Gate();var right=new Gate();var mesh=MeshFor();
        using var stream=new TerrainPreviewAsyncPageStreamer(mesh,2,1,4,1,1,
            (x,y,token)=>(x==0?left:right).Load(token));
        try
        {
            stream.Update(Left,Left,1);await Bounded(left.Started.Task);
            var moved=stream.Update(Right,Right,1);
            Assert.Equal(1,moved.CanceledRequests);Assert.Equal(0,moved.StartedRequests);
            Assert.Equal(1,moved.OutstandingRequests);
            await Bounded(left.Canceled.Task);
            Assert.False(right.Started.Task.IsCompleted);
            left.Release.TrySetResult(Page(0,0,new(1,0,0,1)));
            var started=await AdvanceUntil(stream,Right,r=>r.StartedRequests==1);
            Assert.Equal(1,started.OutstandingRequests);Assert.Empty(stream.ResidentAddresses);
            await Bounded(right.Started.Task);
            right.Release.TrySetResult(Page(1,0,new(0,0,1,1)));
            await AdvanceUntil(stream,Right,r=>r.Residency.LoadedPages==1);
            Assert.Equal(new[]{(1,0)},stream.ResidentAddresses);
        }
        finally{left.Release.TrySetResult(null);right.Release.TrySetResult(null);}
    }

    [Fact]
    public async Task ReenteringAddressDoesNotConsumeCanceledEarlierGeneration()
    {
        var oldGate=new Gate();var newGate=new Gate();int calls=0;var mesh=MeshFor();
        using var stream=new TerrainPreviewAsyncPageStreamer(mesh,2,1,4,1,2,
            (x,y,token)=>(Interlocked.Increment(ref calls)==1?oldGate:newGate).Load(token));
        try
        {
            stream.Update(Left,Left,1);await Bounded(oldGate.Started.Task);
            stream.Update(Outside,Outside,1);await Bounded(oldGate.Canceled.Task);
            var again=stream.Update(Left,Left,1);
            Assert.Equal(1,again.StartedRequests);Assert.Equal(2,again.OutstandingRequests);
            await Bounded(newGate.Started.Task);
            newGate.Release.TrySetResult(Page(0,0,new(0,0,1,1)));
            await AdvanceUntil(stream,Left,r=>r.Residency.LoadedPages==1);
            var current=stream.Current;
            Assert.Equal(0f,BitConverter.ToSingle(current.Atlas.Data,0));
            Assert.Equal(1f,BitConverter.ToSingle(current.Atlas.Data,8));
            // Old red completion arrives after publication of the blue generation.
            oldGate.Release.TrySetResult(Page(0,0,new(1,0,0,1)));
            await AdvanceUntil(stream,Left,r=>r.OutstandingRequests==0);
            Assert.Same(current,stream.Current);
            Assert.Same(current.Atlas,mesh.Textures[20]);
            Assert.Equal(2,calls);
        }
        finally{oldGate.Release.TrySetResult(null);newGate.Release.TrySetResult(null);}
    }

    [Fact]
    public async Task FaultedPageIsObservedAndCanRetryWithoutPoisoningSnapshot()
    {
        int calls=0;var gate=new Gate();var mesh=MeshFor();
        using var stream=new TerrainPreviewAsyncPageStreamer(mesh,2,1,4,1,1,(x,y,token)=>
            Interlocked.Increment(ref calls)==1?Task.FromException<TerrainPreviewPage>(new InvalidOperationException("source unavailable")):
                gate.Load(token));
        var initial=stream.Current;
        try
        {
            stream.Update(Right,Right,1);
            var failed=await AdvanceUntil(stream,Right,r=>r.FailedRequests==1);
            Assert.False(failed.Residency.SnapshotChanged);Assert.Same(initial,stream.Current);
            Assert.Equal(0,failed.OutstandingRequests);
            Assert.Equal(1,stream.Update(Right,Right,1).StartedRequests);
            await Bounded(gate.Started.Task);
            gate.Release.TrySetResult(Page(1,0,new(0,1,0,1)));
            await AdvanceUntil(stream,Right,r=>r.Residency.LoadedPages==1);
            Assert.Equal(new[]{(1,0)},stream.ResidentAddresses);
        }
        finally{gate.Release.TrySetResult(null);}
    }

    [Fact]
    public async Task ValidatesBudgetAndStaleAttachmentBeforeChangingPendingWork()
    {
        var gate=new Gate();var mesh=MeshFor();
        using var stream=new TerrainPreviewAsyncPageStreamer(mesh,2,1,4,1,2,(x,y,token)=>gate.Load(token));
        try
        {
            var idle=stream.Update(Left,Left,0);
            Assert.Equal(0,idle.StartedRequests);Assert.Equal(0,idle.OutstandingRequests);
            Assert.Throws<ArgumentOutOfRangeException>(()=>stream.Update(Left,Left,-1));
            stream.Update(Left,Left,1);await Bounded(gate.Started.Task);
            var foreign=new TerrainPreviewPages(2,1,4,[]);
            stream.Current.ReplaceAttached(mesh,foreign);
            Assert.Throws<InvalidOperationException>(()=>stream.Update(Outside,Outside,1));
            Assert.False((await Bounded(gate.Started.Task)).IsCancellationRequested);
            Assert.Same(foreign.Table,mesh.Textures[19]);
            stream.Dispose();
            await Bounded(gate.Canceled.Task);
        }
        finally{gate.Release.TrySetResult(null);}
    }
    [Fact]
    public async Task DisposeDoesNotWaitForCancellationCallbackOrUncooperativeLoad()
    {
        var callbackEntered=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var callbackRelease=new ManualResetEventSlim();
        var workerStarted=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var workerRelease=new TaskCompletionSource<TerrainPreviewPage>(TaskCreationOptions.RunContinuationsAsynchronously);
        var mesh=MeshFor();
        async Task<TerrainPreviewPage> Source(int x,int y,CancellationToken token)
        {
            using var reg=token.Register(()=>{callbackEntered.TrySetResult(true);callbackRelease.Wait();});
            workerStarted.TrySetResult(true);
            return await workerRelease.Task.ConfigureAwait(false);
        }
        using var stream=new TerrainPreviewAsyncPageStreamer(mesh,2,1,4,1,1,Source);
        try
        {
            stream.Update(Left,Left,1);await Bounded(workerStarted.Task);
            var initial=stream.Current;
            // Frame must complete even while cancellation callback is blocked on its gate.
            var dispose=Task.Run(stream.Dispose);
            await dispose.WaitAsync(TimeSpan.FromSeconds(5));
            await Bounded(callbackEntered.Task);
            Assert.Throws<ObjectDisposedException>(()=>stream.Update(Left,Left,1));
            Assert.Same(initial,stream.Current);Assert.Same(initial.Table,mesh.Textures[19]);
        }
        finally{callbackRelease.Set();workerRelease.TrySetResult(null);}
    }
}
