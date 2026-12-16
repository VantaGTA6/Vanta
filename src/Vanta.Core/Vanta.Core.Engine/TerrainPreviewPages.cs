using System;
using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Shaders;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

/// <summary>One explicitly authored, linear straight-alpha page (row-major texels).</summary>
public sealed record TerrainPreviewPage(int X, int Y, Vector4[] Texels, float Opacity = 1f);

/// <summary>
/// Independent, opt-in sparse page snapshot for the four-layer terrain preview. The logical
/// domain is authored UV0 in [0,1], not inferred from any resource format. No native mappings,
/// GPU feedback or native streaming residency are implied by this API.
/// </summary>
public sealed class TerrainPreviewPages
{
    public const int TableMeshSlot = 19;
    public const int AtlasMeshSlot = 20;
    public const uint ResourceMask = 0x180000;
    private readonly HashSet<(int X, int Y)> resident;
    public int Columns { get; }
    public int Rows { get; }
    public int PageSize { get; }
    public Texture Table { get; }
    public Texture Atlas { get; }
    public int MipLevels => Atlas.MipLevels;

    /// <summary>Upper bound on bytes of the active table and compact atlas snapshot
    /// for a declared resident count, including page-local mip levels.</summary>
    public static long EstimateResidentTextureBytes(int columns,int rows,int pageSize,int residentLimit)
    {
        if(columns is <1 or >128||rows is <1 or >128||pageSize is <1 or >128)
            throw new ArgumentOutOfRangeException(nameof(pageSize));
        int slots=1024/pageSize;
        if(residentLimit<1||residentLimit>Math.Min(columns*rows,slots*slots))
            throw new ArgumentOutOfRangeException(nameof(residentLimit));
        int sx=(int)Math.Ceiling(Math.Sqrt(residentLimit)),sy=(residentLimit+sx-1)/sx;
        int width=sx*pageSize,height=sy*pageSize;
        long bytes=(long)columns*rows*16;
        bytes+=(long)width*height*16;
        if((pageSize&(pageSize-1))==0)
            for(int tile=pageSize;tile>1;tile>>=1)
            {width>>=1;height>>=1;bytes+=(long)width*height*16;}
        return bytes;
    }
    public TerrainPreviewPages(int columns, int rows, int pageSize, IEnumerable<TerrainPreviewPage> pages)
    {
        ArgumentNullException.ThrowIfNull(pages);
        if (columns is < 1 or > 128 || rows is < 1 or > 128 || pageSize is < 1 or > 128)
            throw new ArgumentOutOfRangeException(nameof(pageSize), "Logical axes and page size must be 1..128.");
        Columns=columns; Rows=rows; PageSize=pageSize;
        resident=new();
        var list=new List<TerrainPreviewPage>();
        int maxSlots=1024/pageSize;
        foreach(var page in pages)
        {
            ArgumentNullException.ThrowIfNull(page);
            if (page.X<0 || page.X>=columns || page.Y<0 || page.Y>=rows || !resident.Add((page.X,page.Y)))
                throw new ArgumentException("Page addresses must be unique and inside the logical grid.",nameof(pages));
            if (list.Count >= maxSlots*maxSlots || page.Texels?.Length!=pageSize*pageSize ||
                !(page.Opacity>=0 && page.Opacity<=1))
                throw new ArgumentException("Page dimensions, opacity or atlas budget invalid.",nameof(pages));
            foreach(var p in page.Texels)
                if (!(p.X>=0&&p.X<=1&&p.Y>=0&&p.Y<=1&&p.Z>=0&&p.Z<=1&&p.W>=0&&p.W<=1))
                    throw new ArgumentException("Texels must be finite linear straight-alpha RGBA in [0,1].",nameof(pages));
            list.Add(page);
        }
        // Compact physical atlas: logical neighbours need not be adjacent in storage.
        int slotsX=Math.Max(1,(int)Math.Ceiling(Math.Sqrt(list.Count)));
        int slotsY=Math.Max(1,(list.Count+slotsX-1)/slotsX);
        int width=slotsX*pageSize,height=slotsY*pageSize;
        var table=new float[columns*rows*4];
        var atlas=new float[width*height*4];
        for(int i=0;i<columns*rows;i++) table[i*4+2]=pageSize;
        for(int i=0;i<list.Count;i++)
        {
            var page=list[i]; int ax=i%slotsX*pageSize,ay=i/slotsX*pageSize;
            int entry=(page.Y*columns+page.X)*4;
            table[entry]=ax;table[entry+1]=ay;table[entry+3]=page.Opacity;
            for(int y=0;y<pageSize;y++) for(int x=0;x<pageSize;x++)
            {
                int o=((ay+y)*width+ax+x)*4;
                var c=page.Texels[y*pageSize+x];
                // Premultiply before interpolation; transparent colours cannot bleed.
                atlas[o]=c.X*c.W;atlas[o+1]=c.Y*c.W;atlas[o+2]=c.Z*c.W;atlas[o+3]=c.W;
            }
        }
        Table=CreateTexture("TerrainPreviewPageTable",columns,rows,table);
        Atlas=CreateAtlas(width,height,pageSize,atlas);
    }

    // A power-of-two page remains aligned at every downsampled level. Stop at one
    // texel per physical page: averaging any further would mix unrelated pages.
    // Odd-sized author grids retain their original single-level representation.
    private static Texture CreateAtlas(int width,int height,int tile,float[] baseLevel)
    {
        if((tile & (tile-1))!=0)
            return CreateTexture("TerrainPreviewPageAtlas",width,height,baseLevel);
        int levels=1,total=baseLevel.Length;
        for(int t=tile;t>1;t>>=1)
        {
            levels++;
            total=checked(total+(width>>(levels-1))*(height>>(levels-1))*4);
        }
        var bytes=new byte[checked(total*4)];
        int offset=0;float[] previous=baseLevel;int w=width,h=height;
        for(int level=0;level<levels;level++)
        {
            Buffer.BlockCopy(previous,0,bytes,offset,previous.Length*4);
            offset+=previous.Length*4;
            if(level+1==levels)break;
            int nw=w/2,nh=h/2;
            var next=new float[nw*nh*4];
            for(int y=0;y<nh;y++)for(int x=0;x<nw;x++)for(int c=0;c<4;c++)
            {
                int a=((2*y)*w+2*x)*4+c;
                next[(y*nw+x)*4+c]=(previous[a]+previous[a+4]+previous[a+w*4]+previous[a+w*4+4])*.25f;
            }
            previous=next;w=nw;h=nh;
        }
        var atlas=Texture.Create("TerrainPreviewPageAtlas",(ushort)width,(ushort)height,
            TextureFormat.R32G32B32A32F,bytes,false,TextureSamplerPreset.PointClamp);
        atlas.MipLevels=(byte)levels;
        return atlas;
    }
    private static Texture CreateTexture(string name,int width,int height,float[] values)
    {
        var data=new byte[values.Length*4];Buffer.BlockCopy(values,0,data,0,data.Length);
        return Texture.Create(name,(ushort)width,(ushort)height,TextureFormat.R32G32B32A32F,
            data,false,TextureSamplerPreset.PointClamp);
    }

    /// <summary>Conservative CPU demand query for an authored UV rectangle, including the
    /// bilinear footprint. Returns missing logical addresses; performs no IO or GPU feedback.</summary>
    public IEnumerable<(int X,int Y)> MissingPages(Vector2 min,Vector2 max,int mipLevel=0)
    {
        if (!float.IsFinite(min.X)||!float.IsFinite(min.Y)||!float.IsFinite(max.X)||!float.IsFinite(max.Y)||
            min.X>max.X||min.Y>max.Y) throw new ArgumentException("Invalid UV bounds.");
        if (max.X<0 || max.Y<0 || min.X>1 || min.Y>1) yield break;
        if(mipLevel<0||mipLevel>=MipLevels)throw new ArgumentOutOfRangeException(nameof(mipLevel));
        int size=PageSize>>mipLevel;
        int Page(float uv,int count,int bias)=>Math.Clamp((int)Math.Floor((Math.Clamp(uv,0,1)*count*size-.5f+bias)/size),0,count-1);
        for(int y=Page(min.Y,Rows,0);y<=Page(max.Y,Rows,1);y++)
        for(int x=Page(min.X,Columns,0);x<=Page(max.X,Columns,1);x++)
            if(!resident.Contains((x,y))) yield return (x,y);
    }

    /// <summary>Explicitly attach this snapshot before creating the renderable mesh. Does not
    /// change any existing material slots. Ordinary meshes never consult the optional pages.</summary>
    public void Attach(Mesh mesh)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        if(mesh.ShaderInputs?.GetUInt32(JenkHash.GenHash("MeshPadding1"))!=VantaFourLayerShader.Marker ||
            mesh.Textures is not {Length:>=8 and <=TableMeshSlot})
            throw new ArgumentException("Requires an existing four-layer preview mesh without attached pages.",nameof(mesh));
        Texture[] textures=new Texture[AtlasMeshSlot+1];
        Array.Copy(mesh.Textures,textures,mesh.Textures.Length);
        textures[TableMeshSlot]=Table;textures[AtlasMeshSlot]=Atlas;
        mesh.Textures=textures;
    }

    /// <summary>Replace this attached snapshot on an owned non-streamed preview mesh at
    /// the editor's synchronized frame boundary. Never mutates textures already in the cache.
    /// A stale caller cannot overwrite another snapshot; an empty next snapshot evicts all pages.
    /// The ordinary renderer's full mesh invalidation refreshes both texture references.
    /// This is not a background streaming API or a thread-safe mutation during render.
    /// </summary>
    public void ReplaceAttached(Mesh mesh,TerrainPreviewPages next)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(next);
        Texture[] existing=mesh.Textures;
        if(mesh.ShaderInputs?.GetUInt32(JenkHash.GenHash("MeshPadding1"))!=VantaFourLayerShader.Marker ||
            existing is not {Length:AtlasMeshSlot+1} ||
            !ReferenceEquals(existing[TableMeshSlot],Table) || !ReferenceEquals(existing[AtlasMeshSlot],Atlas))
            throw new InvalidOperationException("The expected page snapshot is no longer attached to the preview mesh.");
        if(ReferenceEquals(this,next)) return;
        var textures=(Texture[])existing.Clone();
        textures[TableMeshSlot]=next.Table;textures[AtlasMeshSlot]=next.Atlas;
        mesh.Textures=textures;
        mesh.UpdateType=MeshUpdateType.Full;
        mesh.UpdateThisFrame=true;
    }
}
