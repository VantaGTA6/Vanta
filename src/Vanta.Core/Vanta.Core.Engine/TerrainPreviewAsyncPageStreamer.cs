using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;

namespace Vanta.Core.Engine;

public readonly record struct TerrainPreviewAsyncStreamingResult(
    TerrainPreviewStreamingResult Residency,int StartedRequests,int CanceledRequests,
    int FailedRequests,int OutstandingRequests);

/// <summary>
/// Optional worker-backed source for TerrainPreviewPageStreamer. Calls to Update/Dispose must
/// occur on the owning preview's synchronized frame boundary. Workers only produce page data;
/// no worker receives the mesh, touches the renderer, or publishes a snapshot. A source should
/// honor its cancellation token and return immutable/owned texels until the task is consumed.
/// </summary>
public sealed class TerrainPreviewAsyncPageStreamer : IDisposable
{
    private sealed class Request
    {
        public CancellationTokenSource Cancellation { get; }=new();
        public Task<TerrainPreviewPage> Load { get; }
        public Task CancellationCompleted { get; private set; }=Task.CompletedTask;

        public Request((int X,int Y) address,Func<int,int,CancellationToken,Task<TerrainPreviewPage>> source)
        {
            Load=Task.Run(async ()=>
            {
                Cancellation.Token.ThrowIfCancellationRequested();
                var page=await source(address.X,address.Y,Cancellation.Token).ConfigureAwait(false);
                // Copy at the producer boundary, not after a later frame consumes source storage.
                return page==null?null:page with {Texels=page.Texels==null?null:(Vector4[])page.Texels.Clone()};
            });
        }

        public void Cancel() => CancellationCompleted=Cancellation.CancelAsync();

        public bool Finished => Load.IsCompleted && CancellationCompleted.IsCompleted;

        public void ObserveAndDispose()
        {
            // The caller guarantees Finished; observe even failures from cancellation callbacks.
            _=Load.Exception;
            _=CancellationCompleted.Exception;
            Cancellation.Dispose();
        }

        public async Task ObserveAndDisposeAsync()
        {
            try{await Load.ConfigureAwait(false);}catch{}
            try{await CancellationCompleted.ConfigureAwait(false);}catch{}
            Cancellation.Dispose();
        }
    }

    private readonly Func<int,int,CancellationToken,Task<TerrainPreviewPage>> source;
    private readonly TerrainPreviewPageStreamer streamer;
    private readonly Dictionary<(int X,int Y),Request> pending=new();
    private readonly List<Request> retired=new();
    private int started,failed;
    private bool updating,disposed;

    public TerrainPreviewPages Current=>streamer.Current;
    public (int X,int Y)[] ResidentAddresses=>streamer.ResidentAddresses;
    public int MaxInFlight { get; }

    public TerrainPreviewAsyncPageStreamer(Mesh mesh,int columns,int rows,int pageSize,
        int residentLimit,int maxInFlight,Func<int,int,CancellationToken,Task<TerrainPreviewPage>> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if(maxInFlight<1)throw new ArgumentOutOfRangeException(nameof(maxInFlight));
        this.source=source;MaxInFlight=maxInFlight;
        streamer=new TerrainPreviewPageStreamer(mesh,columns,rows,pageSize,residentLimit,RequestOrTake);
    }

    private int Outstanding => pending.Count+retired.Count;

    private void ReapRetired()
    {
        for(int i=retired.Count-1;i>=0;i--)
            if(retired[i].Finished)
            {
                retired[i].ObserveAndDispose();retired.RemoveAt(i);
            }
    }

    private TerrainPreviewPage RequestOrTake(int x,int y,CancellationToken token)
    {
        var address=(x,y);
        if(pending.TryGetValue(address,out var request))
        {
            if(!request.Load.IsCompleted)return null;
            pending.Remove(address);
            var page=request.Load.IsCompletedSuccessfully?request.Load.Result:null;
            if(!request.Load.IsCompletedSuccessfully)failed++;
            request.ObserveAndDispose();
            return page;
        }
        if(Outstanding>=MaxInFlight)return null;
        pending.Add(address,new Request(address,source));
        started++;
        return null;
    }

    /// <summary>
    /// Frame step: evict/cancel deselected work, poll a bounded number of selected addresses,
    /// launch missing requests if capacity permits, and publish completed pages through the
    /// synchronized streamer. Never waits for the worker, including cancellation callbacks.
    /// Outstanding counts canceled tasks until they and their callbacks finish.
    /// </summary>
    public TerrainPreviewAsyncStreamingResult Update(Vector2 min,Vector2 max,int maxRequests) =>
        UpdateSelected(streamer.SelectDemand(min,max),maxRequests);

    public TerrainPreviewAsyncStreamingResult UpdateFeedback(TerrainPageFeedbackFrame frame,int maxRequests) =>
        UpdateSelected(streamer.SelectFeedback(frame),maxRequests);

    private TerrainPreviewAsyncStreamingResult UpdateSelected((int Visible,(int X,int Y)[] Selected) demand,int maxRequests)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        if(maxRequests<0)throw new ArgumentOutOfRangeException(nameof(maxRequests));
        if(updating)throw new InvalidOperationException("An async page update is already in progress.");
        updating=true;
        try
        {
            streamer.ValidateAttached();
            var (_,selected)=demand;
            var wanted=new HashSet<(int X,int Y)>(selected);
            ReapRetired();started=failed=0;int canceled=0;
            var obsolete=new List<(int X,int Y)>();
            foreach(var address in pending.Keys)
                if(!wanted.Contains(address))obsolete.Add(address);
            foreach(var address in obsolete)
            {
                var request=pending[address];pending.Remove(address);
                request.Cancel();retired.Add(request);canceled++;
            }
            ReapRetired();
            var result=streamer.UpdateSelected(demand,maxRequests);
            return new(result,started,canceled,failed,Outstanding);
        }
        finally {updating=false;}
    }

    /// <summary>Cancel outstanding work without waiting; does not mutate mesh residency.</summary>
    public void Dispose()
    {
        if(disposed)return;
        if(updating)throw new InvalidOperationException("Cannot dispose the streamer during its frame update.");
        disposed=true;
        foreach(var request in pending.Values)
        {
            request.Cancel();retired.Add(request);
        }
        pending.Clear();
        // Keep cancellation sources alive until even uncooperative workers return.
        foreach(var request in retired)_=request.ObserveAndDisposeAsync();
        retired.Clear();
    }
}
