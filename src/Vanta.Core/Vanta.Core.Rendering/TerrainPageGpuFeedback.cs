using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using Vanta.Core.Engine;
using Vanta.Core.Shaders;
using SharpDX;
using SharpDX.Direct3D11;
using SharpDX.DXGI;
using Device=SharpDX.Direct3D11.Device;
using MapFlags=SharpDX.Direct3D11.MapFlags;

namespace Vanta.Core.Rendering;

/// <summary>
/// Bounded opt-in authoring feedback pass. The caller draws explicit geometry with UV0
/// in TEXCOORD0 and optional matching depth. A one-slot staging readback never waits for
/// GPU completion; backpressure skips a new capture until the old result is consumed.
/// This is not a native feedback format or an automatically inserted scene draw.
/// </summary>
public sealed class TerrainPageGpuFeedback : IDisposable
{
    private readonly Texture2D color,staging;
    private readonly RenderTargetView target;
    private readonly PixelShader shader;
    private readonly int width,height,columns,rows,pageSize;
    private bool capturing,pending,disposed;
    private long frameId=-1;
    private const string Source = """
        uint Main(float4 pos:SV_POSITION,float2 uv:TEXCOORD0):SV_Target {
            float2 dx=ddx(uv),dy=ddy(uv);
            if(!all(uv>=0)||!all(uv<=1))return 0;
            int2 grid=int2(COLS,ROWS);
            float2 extent=float2(grid*TILE);
            float lod=clamp(log2(max(1,max(length(dx*extent),length(dy*extent)))),0,MAXMIP);
            int level=(int)ceil(lod);
            int tile=max(1,TILE>>level);
            int2 primary=min(int2(uv*grid),grid-1);
            int2 lower=int2(floor(uv*grid*tile-.5));
            int2 loPage=int2(floor(float2(lower)/tile));
            int2 hiPage=int2(floor(float2(lower+1)/tile));
            uint flags=(loPage.x<primary.x?1u:0u)|(hiPage.x>primary.x?2u:0u)
                |(loPage.y<primary.y?4u:0u)|(hiPage.y>primary.y?8u:0u);
            return (uint)(primary.y*COLS+primary.x+1)|((uint)floor(lod)<<16)|(flags<<20);
        }
        """;

    public TerrainPageGpuFeedback(Device device,int width,int height,int columns,int rows,int pageSize)
    {
        ArgumentNullException.ThrowIfNull(device);
        if(width is <1 or >512 || height is <1 or >512 || columns is <1 or >128 ||
            rows is <1 or >128 || pageSize is <1 or >128)
            throw new ArgumentOutOfRangeException(nameof(width));
        this.width=width;this.height=height;this.columns=columns;this.rows=rows;this.pageSize=pageSize;
        int maxMip=(pageSize&(pageSize-1))==0?(int)MathF.Log2(pageSize):0;
        string code=Source.Replace("COLS",columns.ToString(CultureInfo.InvariantCulture))
            .Replace("ROWS",rows.ToString(CultureInfo.InvariantCulture))
            .Replace("TILE",pageSize.ToString(CultureInfo.InvariantCulture))
            .Replace("MAXMIP",maxMip.ToString(CultureInfo.InvariantCulture));
        var compiled=VantaTwoLayerShader.CompileSource(code,"AuthoredTerrainFeedback","ps_4_0");
        var desc=new Texture2DDescription{Width=width,Height=height,ArraySize=1,MipLevels=1,
            Format=Format.R32_UInt,SampleDescription=new SampleDescription(1,0),
            BindFlags=BindFlags.RenderTarget,Usage=ResourceUsage.Default};
        color=new Texture2D(device,desc);
        target=new RenderTargetView(device,color);
        desc.BindFlags=BindFlags.None;desc.Usage=ResourceUsage.Staging;desc.CpuAccessFlags=CpuAccessFlags.Read;
        staging=new Texture2D(device,desc);
        shader=new PixelShader(device,compiled);
    }

    public bool BeginCapture(DeviceContext context,long nextFrameId,DepthStencilView depth=null)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        if(capturing)throw new InvalidOperationException("Feedback capture already active.");
        if(pending)return false;
        if(nextFrameId<=frameId)throw new ArgumentOutOfRangeException(nameof(nextFrameId));
        frameId=nextFrameId;capturing=true;
        context.Rasterizer.SetViewport(0,0,width,height);
        context.OutputMerger.SetRenderTargets(depth,target);
        context.ClearRenderTargetView(target,new SharpDX.Mathematics.Interop.RawColor4(0,0,0,0));
        context.PixelShader.Set(shader);
        return true;
    }

    internal void RebindCaptureTarget(DeviceContext context,DepthStencilView depth)
    {
        if(!capturing)throw new InvalidOperationException("No feedback capture is active.");
        context.OutputMerger.SetRenderTargets(depth,target);
        context.PixelShader.Set(shader);
    }
    public void EndCapture(DeviceContext context)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        if(!capturing)throw new InvalidOperationException("No feedback capture is active.");
        context.OutputMerger.SetRenderTargets((RenderTargetView)null);
        context.PixelShader.Set(null);
        context.CopyResource(color,staging);
        capturing=false;pending=true;
    }

    public bool TryRead(DeviceContext context,out TerrainPageFeedbackFrame result)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        result=null;
        if(!pending)return false;
        DataBox mapped;
        try { mapped=context.MapSubresource(staging,0,MapMode.Read,MapFlags.DoNotWait); }
        catch(SharpDXException ex) when(ex.ResultCode.Code==unchecked((int)0x887A000A))
        { return false; }
        // SharpDX can return an empty DataBox for a nonblocking map that is not ready.
        if(mapped.DataPointer==IntPtr.Zero)return false;
        var observed=new Dictionary<(int X,int Y),(int Count,int Mip)>();
        var scan=new int[width];
        try
        {
            for(int y=0;y<height;y++)
            {
                Marshal.Copy(mapped.DataPointer+y*mapped.RowPitch,scan,0,width);
                foreach(int encoded in scan)
                {
                    int index=(encoded&0xffff)-1;
                    if(index<0||index>=columns*rows)continue;
                    int x=index%columns,py=index/columns,mip=(encoded>>16)&15,flags=(encoded>>20)&15;
                    int left=(flags&1)!=0?-1:0,right=(flags&2)!=0?1:0;
                    int top=(flags&4)!=0?-1:0,bottom=(flags&8)!=0?1:0;
                    for(int oy=top;oy<=bottom;oy++)for(int ox=left;ox<=right;ox++)
                    {
                        var key=(X:x+ox,Y:py+oy);
                        if(key.X<0||key.X>=columns||key.Y<0||key.Y>=rows)continue;
                        if(observed.TryGetValue(key,out var prior))
                            observed[key]=(prior.Count+1,Math.Min(prior.Mip,mip));
                        else observed.Add(key,(1,mip));
                    }
                }
            }
        }
        finally{context.UnmapSubresource(staging,0);}
        pending=false;
        result=new TerrainPageFeedbackFrame(frameId,columns,rows,pageSize,observed.OrderBy(p=>p.Key.Y)
            .ThenBy(p=>p.Key.X).Select(p=>new TerrainPageFeedbackSample(p.Key.X,p.Key.Y,p.Value.Count,p.Value.Mip)));
        return true;
    }

    public void Dispose()
    {
        if(disposed)return;
        disposed=true;
        shader.Dispose();target.Dispose();staging.Dispose();color.Dispose();
    }
}
