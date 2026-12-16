using System;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Vanta.Core.Shaders;
using Vanta.Core.Rendering;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

/// <summary>
/// Explicit association between an owned, non-streamed terrain mesh and an axis-aligned
/// world XY rectangle. The rectangle maps linearly to authored UV0 [0,1]. A configurable
/// camera-centered ground-distance window drives residency at renderer synchronization.
/// This is an authored preview contract, not native map/UV discovery or GPU visibility.
/// </summary>
public sealed class TerrainWorldPageBinding
{
    private readonly TerrainPreviewAsyncPageStreamer streamer;
    private readonly int baseTextureCount;
    private TerrainPageFeedbackFrame feedback;
    private TerrainPageFeedbackCamera feedbackCamera;
    private long lastFeedbackId=-1;
    private TerrainPageFeedbackGeometry automaticGeometry;
    private TerrainPageOccluderGeometry automaticOccluders;
    private bool feedbackReversedDepth;
    private int feedbackWidth,feedbackHeight;
    private TerrainAutomaticPageFeedback automaticCapture;
    private long automaticFrameId=-1;
    public string FeedbackError { get; private set; }
    public Entity Entity { get; }
    public Mesh Mesh { get; }
    public Vector2 WorldMin { get; }
    public Vector2 WorldMax { get; }
    public float DemandRadius { get; }
    public int RequestsPerFrame { get; }
    public long ReservedTextureBytes { get; }
    public TerrainPreviewPages Current => streamer.Current;
    public TerrainPreviewAsyncStreamingResult LastResult { get; private set; }
    public string LastError { get; private set; }

    internal TerrainWorldPageBinding(Entity entity, Mesh mesh, Vector2 worldMin, Vector2 worldMax,
        float demandRadius, int requestsPerFrame, int columns, int rows, int pageSize,
        int residentLimit, int maxInFlight, Func<int,int,CancellationToken,Task<TerrainPreviewPage>> source)
    {
        if (!Finite(worldMin) || !Finite(worldMax) || !Finite(worldMax-worldMin)
            || worldMin.X>=worldMax.X || worldMin.Y>=worldMax.Y)
            throw new ArgumentException("An explicit non-empty, finite XY-to-UV rectangle is required.");
        if (!float.IsFinite(demandRadius) || demandRadius<=0 || requestsPerFrame<1)
            throw new ArgumentOutOfRangeException(nameof(demandRadius));
        Entity=entity; Mesh=mesh; WorldMin=worldMin; WorldMax=worldMax;
        DemandRadius=demandRadius; RequestsPerFrame=requestsPerFrame;
        ReservedTextureBytes=TerrainPreviewPages.EstimateResidentTextureBytes(columns,rows,pageSize,residentLimit);
        baseTextureCount=mesh.Textures?.Length ?? 0;
        streamer=new TerrainPreviewAsyncPageStreamer(mesh,columns,rows,pageSize,residentLimit,maxInFlight,source);
        // Registration may happen on a mesh already cached by the renderer.
        Mesh.UpdateType=MeshUpdateType.Full;
        Mesh.UpdateThisFrame=true;
    }

    private static bool Finite(Vector2 v) => float.IsFinite(v.X)&&float.IsFinite(v.Y);

    internal bool IsAttached => Mesh.ShaderInputs?.GetUInt32(JenkHash.GenHash("MeshPadding1"))==VantaFourLayerShader.Marker
        && Mesh.Textures is { Length: TerrainPreviewPages.AtlasMeshSlot+1 } textures
        && ReferenceEquals(textures[TerrainPreviewPages.TableMeshSlot],Current.Table)
        && ReferenceEquals(textures[TerrainPreviewPages.AtlasMeshSlot],Current.Atlas);

    /// <summary>Submit a completed explicit capture at the synchronized frame boundary.
    /// A changed capture pose or viewport falls back to the geometric demand window.</summary>
    public bool SubmitGpuFeedback(TerrainPageFeedbackFrame frame,TerrainPageFeedbackCamera camera)
    {
        ArgumentNullException.ThrowIfNull(frame);
        if(frame.Columns!=Current.Columns||frame.Rows!=Current.Rows||frame.PageSize!=Current.PageSize)
            throw new ArgumentException("Feedback belongs to a different authored grid.",nameof(frame));
        if(!float.IsFinite(camera.Position.X)||!float.IsFinite(camera.Position.Y)||!float.IsFinite(camera.Position.Z))
            throw new ArgumentException("Capture camera position must be finite.",nameof(camera));
        if(frame.FrameId<=lastFeedbackId)return false;
        lastFeedbackId=frame.FrameId;feedback=frame;feedbackCamera=camera;return true;
    }
    /// <summary>Opt in at the synchronized frame boundary to automatic GPU feedback
    /// from explicit world triangles, with optional explicitly authored occluders.</summary>
    public void EnableAutomaticGpuFeedback(TerrainPageFeedbackGeometry geometry,int width=64,int height=64,
        TerrainPageOccluderGeometry occluders=null,bool reversedDepth=true)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        if(width is <1 or >512 || height is <1 or >512)throw new ArgumentOutOfRangeException(nameof(width));
        automaticCapture?.Dispose();automaticCapture=null;
        automaticGeometry=geometry;automaticOccluders=occluders;feedbackReversedDepth=reversedDepth;feedbackWidth=width;feedbackHeight=height;
        feedback=null;
    }

    internal void SyncAutomaticGpuFeedback(Renderer renderer,Camera camera)
    {
        if(automaticGeometry==null)return;
        if(camera==null||!Entity.Enabled||Entity.Piece?.Enabled!=true)
        {
            automaticCapture?.Invalidate();return;
        }
        if(renderer?.Device==null||renderer.DeviceContext==null)return;
        try
        {
            var pose=TerrainPageFeedbackCamera.Capture(camera);
            if(automaticCapture!=null && !ReferenceEquals(automaticCapture.Device,renderer.Device))
            {
                automaticCapture.Dispose();automaticCapture=null;feedback=null;
            }
            automaticCapture??=new TerrainAutomaticPageFeedback(renderer.Device,automaticGeometry,
                feedbackWidth,feedbackHeight,Current.Columns,Current.Rows,Current.PageSize,automaticOccluders,feedbackReversedDepth);
            if(automaticCapture.TryRead(renderer.DeviceContext,out var frame,out var captured) && captured==pose)
                SubmitGpuFeedback(frame,captured);
            long next=Math.Max(automaticFrameId,lastFeedbackId)+1;
            if(automaticCapture.Capture(renderer.DeviceContext,pose,next))automaticFrameId=next;
        }
        catch(SharpDX.SharpDXException error)
        {
            // An optional feedback device failure must not stop geometric residency.
            FeedbackError=error.Message;automaticCapture?.Dispose();automaticCapture=null;automaticGeometry=null;
            feedback=null;
        }
    }

    internal void Sync(Camera camera)
    {
        if(camera==null || !Entity.Enabled || Entity.Piece?.Enabled!=true)
        {
            Suspend();
            return;
        }
        if(feedback!=null && feedbackCamera==TerrainPageFeedbackCamera.Capture(camera))
        {
            LastResult=streamer.UpdateFeedback(feedback,RequestsPerFrame);return;
        }
        feedback=null;
        var centre=new Vector2(camera.Position.X,camera.Position.Y);
        var radius=new Vector2(DemandRadius);
        var min=(centre-radius-WorldMin)/(WorldMax-WorldMin);
        var max=(centre+radius-WorldMin)/(WorldMax-WorldMin);
        if(!Finite(min)||!Finite(max))
        {
            Suspend();
            return;
        }
        LastResult=streamer.Update(min,max,RequestsPerFrame);
    }

    private void Suspend() {feedback=null;LastResult=streamer.Update(new Vector2(2),new Vector2(3),0);}

    internal void Fail(Exception error)
    {
        LastError=error.Message;
        Stop(evict:true);
    }

    internal void Stop(bool evict)
    {
        try
        {
            if(evict && IsAttached)
            {
                Suspend();
                // Restore only the original number of material slots; keep edits
                // made to any of those slots while this binding was attached.
                var original=new Texture[baseTextureCount];
                Array.Copy(Mesh.Textures,original,baseTextureCount);
                Mesh.Textures=original;
                Mesh.UpdateType=MeshUpdateType.Full;
                Mesh.UpdateThisFrame=true;
            }
        }
        finally { automaticCapture?.Dispose();automaticCapture=null;streamer.Dispose(); }
    }
}
