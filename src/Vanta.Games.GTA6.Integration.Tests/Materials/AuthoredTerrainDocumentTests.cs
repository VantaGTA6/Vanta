using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Runtime.InteropServices;
using SharpDX.Direct3D11;
using SharpDX.DXGI;
using Vanta.Core.Engine;
using Vanta.Core.Rendering;
using Vanta.Core.Shaders;
using Xunit;
using SharpDX.Direct3D;
using Device=SharpDX.Direct3D11.Device;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class AuthoredTerrainDocumentTests
{
    private static JsonObject Fixture()
    {
        byte[] Rgba(byte r,byte g,byte b)=>Enumerable.Range(0,16).SelectMany(_=>new byte[]{r,g,b,255}).ToArray();
        return JsonSerializer.SerializeToNode(new
        {
            Version=1,Name="Original terrain QA",WorldMin=new[]{-1f,-1f},WorldMax=new[]{1f,1f},
            Elevation=.5f,BaseColor=new[]{.2f,.3f,.4f,1f},Columns=2,Rows=1,PageSize=4,
            DemandRadius=2f,ResidentLimit=2,RequestsPerFrame=2,MaxInFlight=2,FeedbackResolution=16,
            Pages=new[]{new {X=0,Y=0,Opacity=1f,Rgba=Rgba(255,0,0)},new {X=1,Y=0,Opacity=.5f,Rgba=Rgba(0,0,255)}}
        }).AsObject();
    }

    private sealed class FileFixture:IDisposable
    {
        public string DirectoryPath {get;}=Directory.CreateTempSubdirectory("vanta-terrain-doc-").FullName;
        public string Path=>System.IO.Path.Combine(DirectoryPath,"original.vanta-terrain.json");
        public void Write(JsonObject doc)=>File.WriteAllText(Path,doc.ToJsonString());
        public void Dispose()
        {
            if(File.Exists(Path))File.Delete(Path);
            Directory.Delete(DirectoryPath,false);
        }
    }

    [Fact]
    public void RejectsUnknownFieldsDuplicateAddressesMalformedPayloadAndInvalidBudgets()
    {
        using var file=new FileFixture();
        var doc=Fixture();
        file.Write(doc);var parsed=AuthoredTerrainDocument.Load(file.Path);
        Assert.Equal(2,parsed.PageCount);
        doc["Unknown"]=true;file.Write(doc);
        Assert.Throws<InvalidDataException>(()=>AuthoredTerrainDocument.Load(file.Path));
        doc=Fixture();doc["Pages"]![1]!["X"]=0;file.Write(doc);
        Assert.Throws<InvalidDataException>(()=>AuthoredTerrainDocument.Load(file.Path));
        doc=Fixture();doc["Pages"]![0]!["Rgba"]="AA==";file.Write(doc);
        Assert.Throws<InvalidDataException>(()=>AuthoredTerrainDocument.Load(file.Path));
        doc=Fixture();doc["ResidentLimit"]=3;file.Write(doc);
        Assert.Throws<InvalidDataException>(()=>AuthoredTerrainDocument.Load(file.Path));
        doc=Fixture();doc["WorldMax"]=new JsonArray(-1f,1f);file.Write(doc);
        Assert.Throws<InvalidDataException>(()=>AuthoredTerrainDocument.Load(file.Path));
    }

    [Fact]
    public void RejectedPreviewDoesNotLeaveEntityOrReserveAndExplicitUnregisterAllowsImmediateReopen()
    {
        using var file=new FileFixture();file.Write(Fixture());
        var doc=AuthoredTerrainDocument.Load(file.Path);
        var level=new Level();
        level.InitRenderData();
        var render=level.RenderData;
        try
        {
            var budget=TerrainPreviewPages.EstimateResidentTextureBytes(2,1,4,2);
            render.AuthoredTerrainTextureBudgetBytes=budget;
            var first=doc.Attach(level,new DefaultShader());
            Assert.Equal(budget,render.AuthoredTerrainReservedTextureBytes);
            Assert.Throws<InvalidOperationException>(()=>doc.Attach(level,new DefaultShader()));
            Assert.Same(first.Entity,Assert.Single(level.Entities));
            Assert.Equal(budget,render.AuthoredTerrainReservedTextureBytes);
            Assert.True(render.UnregisterAuthoredTerrainPages(first.Binding));
            level.Remove(first.Entity);
            Assert.Equal(0,render.AuthoredTerrainReservedTextureBytes);
            var reopened=doc.Attach(level,new DefaultShader());
            Assert.Same(reopened.Entity,Assert.Single(level.Entities));
            Assert.Equal(budget,render.AuthoredTerrainReservedTextureBytes);
        }
        finally{level.Dispose();}
    }

    [Fact]
    public void PersistentFileAttachesLockedAuthorPreviewAndStreamsThroughActualRendererCache()
    {
        using var file=new FileFixture();file.Write(Fixture());
        var doc=AuthoredTerrainDocument.Load(file.Path);
        var reopened=AuthoredTerrainDocument.Load(file.Path);
        Assert.Equal(doc.WorldMin,reopened.WorldMin);Assert.Equal(doc.WorldMax,reopened.WorldMax);
        var level=new Level();var scene=new Scene(null){Camera=new Camera{Position=Vector3.Zero}};
        level.Scene=scene;scene.AllLevels.Add(level);
        var (entity,binding)=reopened.Attach(level,new DefaultShader());
        Assert.True(entity.EditorLocked);
        Assert.Same(entity,Assert.Single(level.Entities));
        Assert.Equal(new Vector3(-1,-1,.5f),entity.Position);
        var mesh=Assert.Single(Assert.Single(entity.Piece.AllModels).Meshes);
        Assert.Equal("PNCCCTTTX",mesh.VertexLayout.SemanticsString);
        Assert.Equal(4,mesh.VertexCount);
        Assert.Equal(new ushort[]{0,1,2,1,3,2},mesh.Indices);
        using var device=new Device(DriverType.Warp);var ctx=device.ImmediateContext;
        var renderer=new Renderer{Device=device,DeviceContext=ctx};
        var cache=renderer.RenderableCache;cache.OnDeviceCreated(device);
        var render=level.RenderData;
        render.Insts=[new RenderableInst{EntityRef=entity}];render.FirstStreamInst=1;
        void Frame()
        {
            cache.RenderThreadSync(.01f);renderer.SceneThreadSync([scene]);
            cache.Pieces.LoadProc(device,int.MaxValue);cache.Textures.LoadProc(device,int.MaxValue);
            ctx.Flush();
        }
        try
        {
            Assert.True(SpinWait.SpinUntil(()=>{Frame();return binding.LastResult.Residency.ResidentPages==2;},TimeSpan.FromSeconds(5)));
            Frame();
            var rm=render.Insts[0].Piece.AllMeshes[0];
            Assert.NotNull(rm.Textures[TerrainPreviewPages.TableMeshSlot]?.ShaderResourceView);
            Assert.NotNull(rm.Textures[TerrainPreviewPages.AtlasMeshSlot]?.ShaderResourceView);
            Assert.Equal(3,binding.Current.MipLevels);
            DrawLoadedPreview(device,ctx,entity,rm);
            Assert.Null(binding.LastError);Assert.Null(binding.FeedbackError);
            render.Insts=null;render.FirstStreamInst=0;
            level.Remove(entity);renderer.SceneThreadSync([scene]);
            Assert.Empty(level.Entities);Assert.Equal(8,mesh.Textures.Length);
            // Same file can be reopened independently without retaining the old binding.
            var second=doc.Attach(level,new DefaultShader());
            Assert.NotSame(entity,second.Entity);
            Assert.Equal(new Vector3(-1,-1,.5f),second.Entity.Position);
            level.Remove(second.Entity);renderer.SceneThreadSync([scene]);
        }
        finally{level.Dispose();ctx.ClearState();cache.OnDeviceDestroyed();}
    }
    private static void DrawLoadedPreview(Device device,DeviceContext ctx,Entity entity,RenderableMesh rm)
    {
        const int size=32;
        var mesh=rm.Mesh;
        var shader=(DefaultShader)mesh.Shader;
        var pass=shader.VantaFourLayerDeferred.Passes[0];
        var vs=pass.VS;var ps=pass.PS;
        vs.EnsureShader(device);ps.EnsureShader(device);
        shader.InstVars.Create(device);shader.MeshVars.Create(device);shader.SceneVars.Create(device);
        using var sampler=new SamplerState(device,new SamplerStateDescription
        {Filter=Filter.MinMagMipPoint,AddressU=TextureAddressMode.Clamp,AddressV=TextureAddressMode.Clamp,AddressW=TextureAddressMode.Clamp,
            MaximumAnisotropy=1,MaximumLod=0,ComparisonFunction=Comparison.Never});
        foreach(var tex in rm.Textures)if(tex!=null)tex.Sampler=sampler;
        using var vb=SharpDX.Direct3D11.Buffer.Create(device,BindFlags.VertexBuffer,mesh.VertexData);
        using var ib=SharpDX.Direct3D11.Buffer.Create(device,BindFlags.IndexBuffer,mesh.Indices);
        using var raster=new RasterizerState(device,new RasterizerStateDescription
        {CullMode=CullMode.None,FillMode=FillMode.Solid,IsDepthClipEnabled=true});
        var desc=new Texture2DDescription{Width=size,Height=size,ArraySize=1,MipLevels=1,
            Format=Format.R32G32B32A32_Float,SampleDescription=new SampleDescription(1,0),
            BindFlags=BindFlags.RenderTarget,Usage=ResourceUsage.Default};
        using var target=new Texture2D(device,desc);using var view=new RenderTargetView(device,target);
        desc.BindFlags=BindFlags.None;desc.Usage=ResourceUsage.Staging;desc.CpuAccessFlags=CpuAccessFlags.Read;
        using var staging=new Texture2D(device,desc);
        var inst=new RenderableMeshInst{Mesh=rm,Inst=new RenderableInst
        {EntityRef=entity,Piece=new RenderablePiece(),WorldViewProjMatrix=Matrix4x4.CreateTranslation(-1,-1,.5f),
            WorldViewMatrix=Matrix4x4.Identity,WorldMatrix=Matrix4x4.Identity,RelInvMatrix=Matrix4x4.Identity}};
        try
        {
            Assert.True(shader.UpdateMeshVars(rm));Assert.True(shader.UpdateInstVars(ref inst));
            ctx.Rasterizer.State=raster;ctx.Rasterizer.SetViewport(0,0,size,size);
            ctx.InputAssembler.PrimitiveTopology=PrimitiveTopology.TriangleList;
            ctx.InputAssembler.InputLayout=vs.GetInputLayout(device,mesh.VertexLayout);
            Assert.NotNull(ctx.InputAssembler.InputLayout);
            ctx.InputAssembler.SetVertexBuffers(0,new VertexBufferBinding(vb,mesh.VertexStride,0));
            ctx.InputAssembler.SetIndexBuffer(ib,Format.R16_UInt,0);
            vs.Begin(ctx);ps.Begin(ctx);
            ctx.OutputMerger.SetRenderTargets(view);
            ctx.ClearRenderTargetView(view,new SharpDX.Mathematics.Interop.RawColor4(0,0,0,0));
            ctx.DrawIndexed(mesh.Indices.Length,0,0);
            ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);ps.End(ctx);vs.End(ctx);
            ctx.CopyResource(target,staging);
            var mapped=ctx.MapSubresource(staging,0,MapMode.Read,SharpDX.Direct3D11.MapFlags.None);
            var vals=new float[size*size*4];
            try{for(int y=0;y<size;y++)Marshal.Copy(mapped.DataPointer+y*mapped.RowPitch,vals,y*size*4,size*4);}
            finally{ctx.UnmapSubresource(staging,0);}
            Vector4 Read(int x,int y){int o=(y*size+x)*4;return new(vals[o],vals[o+1],vals[o+2],vals[o+3]);}
            Assert.InRange(Vector4.Distance(Read(8,16),new(1,0,0,1)),0,1e-5f);
            Assert.InRange(Vector4.Distance(Read(24,16),new(.1f,.15f,.7f,1)),0,1e-5f);
            var qa=Environment.GetEnvironmentVariable("VANTA_AUTHORED_TERRAIN_QA");
            if(!string.IsNullOrWhiteSpace(qa)&&Directory.Exists(qa))
            {
                var bytes=new byte[vals.Length*4];System.Buffer.BlockCopy(vals,0,bytes,0,bytes.Length);
                File.WriteAllBytes(System.IO.Path.Combine(qa,"authored-terrain-document.rgba32f"),bytes);
            }
        }
        finally{ctx.ClearState();shader.InstVars.Dispose();shader.MeshVars.Dispose();shader.SceneVars.Dispose();}
    }
}
