using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Vanta.Core.Shaders;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

/// <summary>Standalone, explicitly authored flat terrain preview. A document is a bounded
/// JSON file, independent of map edits and native archive resources.</summary>
public sealed class AuthoredTerrainDocument
{
    private sealed class Document
    {
        public int Version {get;set;}
        public string Name {get;set;}
        public float[] WorldMin {get;set;}
        public float[] WorldMax {get;set;}
        public float Elevation {get;set;}
        public float[] BaseColor {get;set;}
        public int Columns {get;set;}
        public int Rows {get;set;}
        public int PageSize {get;set;}
        public float DemandRadius {get;set;}
        public int ResidentLimit {get;set;}
        public int RequestsPerFrame {get;set;}
        public int MaxInFlight {get;set;}
        public int FeedbackResolution {get;set;}
        public Page[] Pages {get;set;}
    }

    private sealed class Page
    {
        public int X {get;set;}
        public int Y {get;set;}
        public float Opacity {get;set;}
        public byte[] Rgba {get;set;}
    }

    private readonly Document doc;
    private readonly Dictionary<(int,int),Page> pages;
    public string Name=>doc.Name;
    public Vector2 WorldMin=>new(doc.WorldMin[0],doc.WorldMin[1]);
    public Vector2 WorldMax=>new(doc.WorldMax[0],doc.WorldMax[1]);
    public int PageCount=>pages.Count;

    private AuthoredTerrainDocument(Document doc)
    {
        this.doc=doc;
        if(doc==null||doc.Version!=1||string.IsNullOrWhiteSpace(doc.Name)||doc.Name.Length>80)
            throw new InvalidDataException("Unsupported authored terrain document.");
        static bool V(float[] a,int n,float min,float max) => a?.Length==n &&
            Array.TrueForAll(a,v=>float.IsFinite(v)&&v>=min&&v<=max);
        if(!V(doc.WorldMin,2,-1e6f,1e6f)||!V(doc.WorldMax,2,-1e6f,1e6f)||
            !float.IsFinite(doc.Elevation)||Math.Abs(doc.Elevation)>1e6f||!V(doc.BaseColor,4,0,1)||doc.BaseColor[3]!=1)
            throw new InvalidDataException("Invalid authored terrain bounds or linear opaque base color.");
        var extent=WorldMax-WorldMin;
        if(extent.X<.01f||extent.Y<.01f||extent.X>100000||extent.Y>100000)
            throw new InvalidDataException("Invalid authored terrain extent.");
        if(doc.Columns is <1 or >128||doc.Rows is <1 or >128||doc.PageSize is <1 or >128)
            throw new InvalidDataException("Invalid authored terrain grid/page dimensions.");
        int capacity=1024/doc.PageSize;
        if(doc.ResidentLimit<1||doc.ResidentLimit>Math.Min(doc.Columns*doc.Rows,capacity*capacity)||
            doc.RequestsPerFrame is <1 or >64||doc.MaxInFlight is <1 or >64||
            !float.IsFinite(doc.DemandRadius)||doc.DemandRadius<=0||doc.DemandRadius>1e6f||
            doc.FeedbackResolution is <0 or >512)
            throw new InvalidDataException("Invalid authored terrain streaming budgets.");
        if(doc.Pages==null||doc.Pages.Length>doc.Columns*doc.Rows)
            throw new InvalidDataException("Invalid authored terrain page list.");
        pages=new();
        foreach(var page in doc.Pages)
        {
            if(page==null||page.X<0||page.X>=doc.Columns||page.Y<0||page.Y>=doc.Rows||
                page.Rgba?.Length!=doc.PageSize*doc.PageSize*4||!float.IsFinite(page.Opacity)||
                page.Opacity<0||page.Opacity>1||!pages.TryAdd((page.X,page.Y),page))
                throw new InvalidDataException("Invalid or duplicate authored terrain page.");
        }
    }

    /// <summary>Loads strict version 1 JSON. RGBA bytes are base64, linear straight alpha.</summary>
    public static AuthoredTerrainDocument Load(string path)
    {
        if(string.IsNullOrWhiteSpace(path)||!path.EndsWith(".vanta-terrain.json",StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Choose a .vanta-terrain.json document.");
        using var file=File.OpenRead(path);
        if(file.Length>16*1024*1024)throw new InvalidDataException("Authored terrain preview exceeds 16 MiB.");
        try
        {
            var data=JsonSerializer.Deserialize<Document>(file,new JsonSerializerOptions
            {UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,MaxDepth=16});
            return new AuthoredTerrainDocument(data);
        }
        catch(JsonException error){throw new InvalidDataException("Invalid authored terrain JSON.",error);}
    }

    private Task<TerrainPreviewPage> LoadPage(int x,int y,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if(!pages.TryGetValue((x,y),out var page))return Task.FromResult<TerrainPreviewPage>(null);
        var texels=new Vector4[page.Rgba.Length/4];
        for(int i=0;i<texels.Length;i++)
        {
            if((i&1023)==0)token.ThrowIfCancellationRequested();
            int j=i*4;
            texels[i]=new Vector4(page.Rgba[j],page.Rgba[j+1],page.Rgba[j+2],page.Rgba[j+3])/255f;
        }
        return Task.FromResult(new TerrainPreviewPage(x,y,texels,page.Opacity));
    }

    private static Texture Solid(string name,Vector4 color)
    {
        float[] rgba=[color.X,color.Y,color.Z,color.W];var bytes=new byte[16];
        Buffer.BlockCopy(rgba,0,bytes,0,16);
        return Texture.Create(name,1,1,TextureFormat.R32G32B32A32F,bytes,false,TextureSamplerPreset.PointClamp);
    }

    /// <summary>Creates and attaches a separate, locked preview entity to the fixed layer.
    /// Call on the scene owner before it is rendered. Never writes map placements.</summary>
    public (Entity Entity,TerrainWorldPageBinding Binding) Attach(Level level,DefaultShader shader=null)
    {
        ArgumentNullException.ThrowIfNull(level);
        shader??=CoreShaders.Get<DefaultShader>();
        if(shader.VantaFourLayerDeferred==null)throw new InvalidOperationException("Four-layer shader unavailable.");
        var extent=WorldMax-WorldMin;
        var layout=new VertexLayout("PNCCCTTTX");
        var data=new byte[4*layout.Stride];
        var points=new[]{Vector2.Zero,new Vector2(extent.X,0),new Vector2(0,extent.Y),extent};
        var uv=new[]{Vector2.Zero,Vector2.UnitX,Vector2.UnitY,Vector2.One};
        for(int i=0;i<4;i++)
        {
            int o=i*layout.Stride;var p=new Vector4(points[i],0,1);
            var n=Vector3.UnitZ;var t=new Vector4(1,0,0,1);var coord=uv[i];
            BufferUtil.WriteVector4(data,o,ref p);BufferUtil.WriteVector3(data,o+16,ref n);
            BufferUtil.WriteUint(data,o+28,0xffffffffu);BufferUtil.WriteUint(data,o+32,0xff404040u);
            BufferUtil.WriteUint(data,o+36,0xffffffffu);
            BufferUtil.WriteVector2(data,o+40,ref coord);BufferUtil.WriteVector2(data,o+48,ref coord);
            var uv2=Vector2.Zero;BufferUtil.WriteVector2(data,o+56,ref uv2);
            BufferUtil.WriteVector4(data,o+64,ref t);
        }
        ushort[] indices=[0,1,2,1,3,2];
        var inputs=shader.CreateShaderInputs();
        Buffer.BlockCopy(shader.MeshVarsDefault.Data,0,inputs.Data,0,inputs.Data.Length);
        inputs.SetUInt32(JenkHash.GenHash("MeshPadding1"),VantaFourLayerShader.Marker);
        inputs.SetUInt32(JenkHash.GenHash("ColourTintMode"),0);
        inputs.SetFloat(JenkHash.GenHash("AlphaScale"),0);
        inputs.SetFloat4(JenkHash.GenHash("NoiseSettings"),new(1,1,0,0));
        inputs.SetFloat4(JenkHash.GenHash("DecalMasks"),new(1,1,0,0));
        inputs.SetFloat4(JenkHash.GenHash("ParamsMasks"),Vector4.One);
        inputs.SetFloat(JenkHash.GenHash("MeshSmoothness"),.3f);
        var c=new Vector4(doc.BaseColor[0],doc.BaseColor[1],doc.BaseColor[2],1);
        var baseTexture=Solid(Name+" base",c);
        var mesh=new Mesh{Name=Name,VertexLayout=layout,VertexStride=layout.Stride,VertexCount=4,
            VertexData=data,Indices=indices,Topology=MeshTopology.TriangleList,Shader=shader,
            ShaderBucket=ShaderBucket.Solid,ShaderState=new ShaderState(ShaderState.Raster.SolidDS,ShaderState.Blend.Default,ShaderState.Depth.Enabled),
            ShaderInputs=inputs,Textures=[baseTexture,null,null,Solid("Authored weights",new(.25f,.25f,.25f,1)),null,baseTexture,baseTexture,baseTexture]};
        mesh.UpdateBounds();
        var origin=new Vector3(WorldMin,doc.Elevation);
        var entity=new Entity(new Piece(mesh),origin){EditorLocked=true};
        level.InitRenderData();level.Add(entity);
        TerrainWorldPageBinding binding=null;
        try
        {
            binding=level.RenderData.RegisterAuthoredTerrainPages(entity,mesh,WorldMin,WorldMax,doc.DemandRadius,
                doc.RequestsPerFrame,doc.Columns,doc.Rows,doc.PageSize,doc.ResidentLimit,doc.MaxInFlight,LoadPage);
            if(doc.FeedbackResolution>0)
            {
                var vertices=new TerrainPageFeedbackVertex[4];
                for(int i=0;i<4;i++)vertices[i]=new(origin+new Vector3(points[i],0),uv[i]);
                binding.EnableAutomaticGpuFeedback(new TerrainPageFeedbackGeometry(vertices,indices),doc.FeedbackResolution,doc.FeedbackResolution);
            }
            return(entity,binding);
        }
        catch{try{if(binding!=null)level.RenderData.UnregisterAuthoredTerrainPages(binding);}finally{level.Remove(entity);}throw;}
    }
}
