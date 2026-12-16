using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading;

namespace Vanta.Core.Engine;

/// <summary>One synchronized update of an explicitly authored terrain preview's residency.</summary>
public readonly record struct TerrainPreviewStreamingResult(
    int VisiblePages, int SelectedPages, int ResidentPages, int RequestedPages,
    int LoadedPages, int EvictedPages, bool SnapshotChanged)
{
    public int PendingPages => SelectedPages - ResidentPages;
}

/// <summary>
/// Demand-driven sparse page residency for an owned non-streamed terrain preview mesh.
/// Construct before creating its renderable, then call Update at synchronized frame boundaries.
/// The supplied source returns an original page or null if not currently available; it must not
/// modify the mesh. No native data format, IO policy or background renderer mutation is implied.
/// </summary>
public sealed class TerrainPreviewPageStreamer
{
    private readonly Mesh mesh;
    private readonly Func<int,int,CancellationToken,TerrainPreviewPage> source;
    private readonly TerrainPreviewPages empty;
    private Dictionary<(int X,int Y),TerrainPreviewPage> resident=new();
    private (int X,int Y)[] lastSelected=[];
    private int requestCursor;
    private bool updating;
    public TerrainPreviewPages Current { get; private set; }
    public int ResidentLimit { get; }

    public TerrainPreviewPageStreamer(Mesh mesh,int columns,int rows,int pageSize,
        int residentLimit,Func<int,int,CancellationToken,TerrainPreviewPage> source)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(source);
        if(columns is <1 or >128 || rows is <1 or >128 || pageSize is <1 or >128)
            throw new ArgumentOutOfRangeException(nameof(pageSize));
        int slots=1024/pageSize;
        if(residentLimit<1 || residentLimit>Math.Min(columns*rows,slots*slots))
            throw new ArgumentOutOfRangeException(nameof(residentLimit));
        this.mesh=mesh;this.source=source;ResidentLimit=residentLimit;
        empty=new TerrainPreviewPages(columns,rows,pageSize,[]);
        Current=empty;
        Current.Attach(mesh);
    }

    /// <summary>Copy of the resident logical addresses in stable row-major order.</summary>
    public (int X,int Y)[] ResidentAddresses =>
        resident.Keys.OrderBy(p=>p.Y).ThenBy(p=>p.X).ToArray();

    internal void ValidateAttached()=>Current.ReplaceAttached(mesh,Current);

    // Shared selection contract for the optional async worker wrapper. No source or mesh mutation.
    internal (int Visible,(int X,int Y)[] Selected) SelectDemand(Vector2 min,Vector2 max)
    {
        var visible=empty.MissingPages(min,max).ToArray();
        double cx=((double)Math.Clamp(min.X,0,1)+Math.Clamp(max.X,0,1))*.5;
        double cy=((double)Math.Clamp(min.Y,0,1)+Math.Clamp(max.Y,0,1))*.5;
        double Distance((int X,int Y) p)
        {
            double dx=(p.X+.5)/empty.Columns-cx,dy=(p.Y+.5)/empty.Rows-cy;
            return dx*dx+dy*dy;
        }
        return (visible.Length,visible.OrderBy(Distance).ThenBy(p=>p.Y).ThenBy(p=>p.X)
            .Take(ResidentLimit).ToArray());
    }
    internal (int Visible,(int X,int Y)[] Selected) SelectFeedback(TerrainPageFeedbackFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        if(frame.Columns!=empty.Columns||frame.Rows!=empty.Rows||frame.PageSize!=empty.PageSize)
            throw new ArgumentException("Feedback belongs to a different authored grid.",nameof(frame));
        return (frame.Pages.Count,frame.Pages.OrderByDescending(p=>p.PixelCount).ThenBy(p=>p.FinestMip)
            .ThenBy(p=>p.Y).ThenBy(p=>p.X).Take(ResidentLimit).Select(p=>(p.X,p.Y)).ToArray());
    }
    /// <summary>
    /// Select at most ResidentLimit pages from a UV rectangle including the bilinear footprint.
    /// Nearest page centers win when demand exceeds budget. A frame makes at most maxRequests
    /// source calls, advances past unavailable pages, evicts deselected pages and publishes a
    /// complete replacement snapshot only after all synchronous calls and validation succeed.
    /// Source exceptions/cancellation preserve the prior residency and mesh references.
    /// </summary>
    public TerrainPreviewStreamingResult Update(Vector2 min,Vector2 max,int maxRequests,
        CancellationToken cancellationToken=default) => UpdateSelected(SelectDemand(min,max),maxRequests,cancellationToken);

    public TerrainPreviewStreamingResult UpdateFeedback(TerrainPageFeedbackFrame frame,int maxRequests,
        CancellationToken cancellationToken=default) => UpdateSelected(SelectFeedback(frame),maxRequests,cancellationToken);

    internal TerrainPreviewStreamingResult UpdateSelected((int Visible,(int X,int Y)[] Selected) demand,
        int maxRequests,CancellationToken cancellationToken=default)
    {
        if(maxRequests<0)throw new ArgumentOutOfRangeException(nameof(maxRequests));
        if(updating)throw new InvalidOperationException("A page residency update is already in progress.");
        updating=true;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            // Detect an external/stale replacement even if this update would otherwise be a no-op.
            ValidateAttached();
            var (visible,selected)=demand;
            var staged=new Dictionary<(int X,int Y),TerrainPreviewPage>();
            foreach(var address in selected)
                if(resident.TryGetValue(address,out var page))staged.Add(address,page);
            int evicted=resident.Count-staged.Count;
            // Preserve the next address through overlapping viewport selections. A tiny
            // change in priority/order cannot continually restart an unavailable first page.
            int cursor=lastSelected.Length==0?0:
                Math.Max(0,Array.IndexOf(selected,lastSelected[requestCursor]));
            int requests=0,loaded=0;
            // A bounded round-robin scans each selected address at most once in this update.
            for(int scanned=0;scanned<selected.Length && requests<maxRequests;scanned++)
            {
                var address=selected[cursor];
                cursor=(cursor+1)%selected.Length;
                if(staged.ContainsKey(address))continue;
                cancellationToken.ThrowIfCancellationRequested();
                requests++;
                var page=source(address.X,address.Y,cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                if(page==null)continue;
                if(page.X!=address.X || page.Y!=address.Y ||
                    page.Texels?.Length!=empty.PageSize*empty.PageSize)
                    throw new ArgumentException("The page source returned an invalid address or texel count.");
                // The source retains ownership of its input array. Snapshot our own copy.
                staged.Add(address,page with {Texels=(Vector4[])page.Texels.Clone()});
                loaded++;
            }
            cancellationToken.ThrowIfCancellationRequested();
            bool changed=evicted>0 || loaded>0;
            if(changed)
            {
                // Constructor validates all payloads before publishing the pair.
                var snapshot=new TerrainPreviewPages(empty.Columns,empty.Rows,empty.PageSize,
                    staged.OrderBy(p=>p.Key.Y).ThenBy(p=>p.Key.X).Select(p=>p.Value));
                cancellationToken.ThrowIfCancellationRequested();
                Current.ReplaceAttached(mesh,snapshot);
                Current=snapshot;
                resident=staged;
            }
            else
            {
                ValidateAttached();
            }
            lastSelected=selected;
            requestCursor=cursor;
            return new(visible,selected.Length,resident.Count,requests,loaded,evicted,changed);
        }
        finally { updating=false; }
    }
}
