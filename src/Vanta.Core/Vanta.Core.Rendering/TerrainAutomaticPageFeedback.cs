using System;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Shaders;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;
using SharpDX.DXGI;
using Device=SharpDX.Direct3D11.Device;
using Buffer=SharpDX.Direct3D11.Buffer;

namespace Vanta.Core.Rendering;

/// <summary>GPU capture for explicitly supplied authored world triangles. Records on a
/// private deferred context, restoring the immediate render state on execution.</summary>
internal sealed class TerrainAutomaticPageFeedback : IDisposable
{
    private readonly TerrainPageFeedbackGeometry geometry;
    private readonly TerrainPageGpuFeedback feedback;
    private readonly DeviceContext deferred;
    private readonly VertexShader vertex;
    private readonly InputLayout layout;
    private readonly RasterizerState raster;
    private readonly Buffer indices,occluderIndices;
    private readonly TerrainPageOccluderGeometry occluders;
    private readonly Texture2D depthTexture;
    private readonly DepthStencilView depth;
    private readonly DepthStencilState depthState;
    private readonly bool reversedDepth;
    private readonly Device device;
    private TerrainPageFeedbackCamera capturedCamera;
    public Device Device => device;
    private bool hasCapture;

    internal TerrainAutomaticPageFeedback(Device device,TerrainPageFeedbackGeometry geometry,
        int width,int height,int columns,int rows,int size,TerrainPageOccluderGeometry occluders,bool reversedDepth)
    {
        this.device=device;this.geometry=geometry;this.occluders=occluders;this.reversedDepth=reversedDepth;
        feedback=new TerrainPageGpuFeedback(device,width,height,columns,rows,size);
        deferred=new DeviceContext(device);
        var vs=VantaTwoLayerShader.CompileSource("""
            struct O{float4 p:SV_POSITION;float2 uv:TEXCOORD0;};
            O Main(float4 pos:POSITION,float2 uv:TEXCOORD0){O o;o.p=pos;o.uv=uv;return o;}
            ""","AuthoredWorldPageFeedbackVS","vs_4_0");
        vertex=new VertexShader(device,vs);
        layout=new InputLayout(device,vs,[new InputElement("POSITION",0,Format.R32G32B32A32_Float,0,0),
            new InputElement("TEXCOORD",0,Format.R32G32_Float,16,0)]);
        raster=new RasterizerState(device,new RasterizerStateDescription{FillMode=FillMode.Solid,CullMode=CullMode.None,IsDepthClipEnabled=true});
        indices=Buffer.Create(device,BindFlags.IndexBuffer,geometry.Indices);
        if(occluders!=null)occluderIndices=Buffer.Create(device,BindFlags.IndexBuffer,occluders.Indices);
        depthTexture=new Texture2D(device,new Texture2DDescription
        {
            Width=width,Height=height,ArraySize=1,MipLevels=1,Format=Format.D32_Float,
            SampleDescription=new SampleDescription(1,0),BindFlags=BindFlags.DepthStencil,Usage=ResourceUsage.Default
        });
        depth=new DepthStencilView(device,depthTexture);
        depthState=new DepthStencilState(device,new DepthStencilStateDescription
        {
            IsDepthEnabled=true,DepthWriteMask=DepthWriteMask.All,
            DepthComparison=reversedDepth?Comparison.GreaterEqual:Comparison.LessEqual
        });
    }

    public bool TryRead(DeviceContext immediate,out TerrainPageFeedbackFrame frame,out TerrainPageFeedbackCamera pose)
    {
        pose=capturedCamera;return feedback.TryRead(immediate,out frame);
    }

    public bool Capture(DeviceContext immediate,TerrainPageFeedbackCamera pose,long nextFrame)
    {
        if(hasCapture && pose==capturedCamera)return false;
        if(!feedback.BeginCapture(deferred,nextFrame,depth))return false;
        var data=new float[geometry.Vertices.Length*6];
        Matrix4x4 cameraMatrix=pose.View*pose.Projection;
        for(int i=0;i<geometry.Vertices.Length;i++)
        {
            var v=geometry.Vertices[i];var p=Vector4.Transform(new Vector4(v.World-pose.Position,1),cameraMatrix);
            int o=i*6;data[o]=p.X;data[o+1]=p.Y;data[o+2]=p.Z;data[o+3]=p.W;data[o+4]=v.Uv.X;data[o+5]=v.Uv.Y;
        }
        using var buffer=Buffer.Create(device,BindFlags.VertexBuffer,data);
        deferred.Rasterizer.State=raster;deferred.InputAssembler.InputLayout=layout;
        deferred.InputAssembler.PrimitiveTopology=PrimitiveTopology.TriangleList;
        deferred.OutputMerger.SetDepthStencilState(depthState);
        deferred.ClearDepthStencilView(depth,DepthStencilClearFlags.Depth,reversedDepth?0f:1f,0);
        // Draw explicit occluders into depth only. The feedback pass then writes the
        // nearest visible authored page, including self-occlusion of its triangles.
        if(occluders!=null)
        {
            var occluderData=new float[occluders.Vertices.Length*6];
            for(int i=0;i<occluders.Vertices.Length;i++)
            {
                var p=Vector4.Transform(new Vector4(occluders.Vertices[i]-pose.Position,1),cameraMatrix);
                int o=i*6;occluderData[o]=p.X;occluderData[o+1]=p.Y;occluderData[o+2]=p.Z;occluderData[o+3]=p.W;
            }
            using var occluderBuffer=Buffer.Create(device,BindFlags.VertexBuffer,occluderData);
            deferred.InputAssembler.SetVertexBuffers(0,new VertexBufferBinding(occluderBuffer,24,0));
            deferred.InputAssembler.SetIndexBuffer(occluderIndices,Format.R16_UInt,0);
            deferred.VertexShader.Set(vertex);deferred.PixelShader.Set(null);
            deferred.OutputMerger.SetRenderTargets(depth,Array.Empty<RenderTargetView>());
            deferred.DrawIndexed(occluders.Indices.Length,0,0);
            feedback.RebindCaptureTarget(deferred,depth);
        }
        deferred.InputAssembler.SetVertexBuffers(0,new VertexBufferBinding(buffer,24,0));
        deferred.InputAssembler.SetIndexBuffer(indices,Format.R16_UInt,0);deferred.VertexShader.Set(vertex);
        deferred.DrawIndexed(geometry.Indices.Length,0,0);
        feedback.EndCapture(deferred);
        using var commands=deferred.FinishCommandList(false);
        immediate.ExecuteCommandList(commands,true);
        capturedCamera=pose;hasCapture=true;
        return true;
    }

    public void Invalidate() => hasCapture=false;

    public void Dispose()
    {
        occluderIndices?.Dispose();indices.Dispose();depthState.Dispose();depth.Dispose();depthTexture.Dispose();raster.Dispose();layout.Dispose();vertex.Dispose();deferred.Dispose();feedback.Dispose();
    }
}
