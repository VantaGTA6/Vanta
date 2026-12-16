using System;
using Vanta.Core.Shaders;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

/// <summary>
/// Explicitly authored indexed decal palette. The source is row-major RGBA8 with
/// declared transfer function; exact RGB black is rejected by the existing tint
/// shader contract, and alpha belongs to
/// the independent decal texture and vertex fade. No archive or material
/// association is inferred. For owned, unstreamed DefaultShader previews.
/// </summary>
public sealed class AuthoredDecalPalette
{
    private static readonly JenkHash TintMode=JenkHash.GenHash("ColourTintMode");
    private static readonly JenkHash DecalMode=JenkHash.GenHash("DecalMode");
    private static readonly JenkHash Marker=JenkHash.GenHash("MeshPadding1");
    private static readonly VertexLayout Layout=new("PNCTX");
    private const int ColorOffset=28;
    private readonly Texture map;
    public int Columns { get; }
    public int Rows { get; }
    public bool IsSrgb { get; }

    public AuthoredDecalPalette(int columns,int rows,ReadOnlySpan<byte> rgba,bool srgb)
    {
        if(columns is <1 or >256)throw new ArgumentOutOfRangeException(nameof(columns));
        if(rows is <1 or >256)throw new ArgumentOutOfRangeException(nameof(rows));
        if(rgba.Length!=columns*rows*4)throw new ArgumentException("Expected exact row-major RGBA8 bytes.",nameof(rgba));
        Columns=columns;Rows=rows;IsSrgb=srgb;
        // The vertex shader uses a byte index normalized to [0,1], so each
        // logical row is padded to exactly 256 physical point-sampled entries.
        var bytes=new byte[256*rows*4];
        Array.Fill(bytes,(byte)255);
        for(int y=0;y<rows;y++)for(int x=0;x<columns;x++)
        {
            int src=(y*columns+x)*4,dst=(y*256+x)*4;
            // DefaultVSD interprets exact zero RGB as neutral, not black.
            // Reject rather than silently misrepresent the author's palette.
            if((rgba[src]|rgba[src+1]|rgba[src+2])==0)
                throw new ArgumentException("Exact RGB black is unsupported by the DefaultShader tint path.",nameof(rgba));
            bytes[dst]=rgba[src+2];bytes[dst+1]=rgba[src+1];bytes[dst+2]=rgba[src];
        }
        map=Texture.Create("AuthoredDecalPalette",256,(ushort)rows,
            srgb?TextureFormat.A8R8G8B8SRGB:TextureFormat.A8R8G8B8,bytes,false,TextureSamplerPreset.PointClamp);
    }

    /// <summary>Returns a texel-center coordinate, never an inferred or clamped row.</summary>
    public float RowCoordinate(int row)
    {
        if(row<0||row>=Rows)throw new ArgumentOutOfRangeException(nameof(row));
        return (row+.5f)/Rows;
    }

    /// <summary>
    /// Creates a separate preview material and vertex stream for explicit byte
    /// indices supplied by the author. Leaves the original mesh, including alpha
    /// and all material inputs, untouched. Call before the variant is cached by
    /// the renderer. Does not support imported, skinned or special shader paths.
    /// </summary>
    public Mesh CreateMeshVariant(Mesh source,ReadOnlySpan<byte> indices)
    {
        ArgumentNullException.ThrowIfNull(source);
        if(source.Shader is not DefaultShader shader || source.FilePack!=null || source.MaterialInst!=null
            || source.IsSkin || !source.VertexLayout.Equals(Layout) || source.NonInterleaved
            || source.VertexStride!=Layout.Stride || source.VertexCount<=0
            || source.VertexData?.LongLength!=(long)source.VertexCount*Layout.Stride
            || source.Topology!=MeshTopology.TriangleList
            || source.ShaderBucket is not (ShaderBucket.Decal1 or ShaderBucket.Decal2)
            || source.Textures is not {Length:>=1 and <=5} || source.Textures[0]==null
            || (source.Textures.Length==5&&source.Textures[4]!=null)
            || source.ShaderInputs is not {Offset:0,Data:{ } data,Objects:null}
            || !ReferenceEquals(source.ShaderInputs.Class,shader.MeshVarsDefault.Class)
            || data.Length!=shader.MeshVarsDefault.Data.Length
            || source.ShaderInputs.GetUInt32(DecalMode)!=1
            || source.ShaderInputs.GetUInt32(Marker)!=0
            || source.ShaderInputs.GetUInt32(TintMode)!=0)
            throw new ArgumentException("Expected an owned, untinted, unskinned PNCTX DefaultShader decal mesh.",nameof(source));
        if(indices.Length!=source.VertexCount)throw new ArgumentException("Explicit palette index required for every vertex.",nameof(indices));
        foreach(byte index in indices)if(index>=Columns)throw new ArgumentException("Palette index outside the authored row.",nameof(indices));

        var vertex=(byte[])source.VertexData.Clone();
        for(int v=0;v<indices.Length;v++)
        {
            int o=v*source.VertexStride+ColorOffset;
            vertex[o]=vertex[o+1]=255;
            vertex[o+2]=indices[v];
            // vertex[o+3] is intentionally unchanged (coverage/fade).
        }
        var inputs=new DataBag2(source.ShaderInputs.Class,(byte[])data.Clone(),0);
        inputs.SetUInt32(TintMode,1);
        var textures=new Texture[5];
        Array.Copy(source.Textures,textures,source.Textures.Length);
        textures[4]=map;
        var variant=source.Clone();
        variant.Index=-1;
        variant.VertexData=vertex;
        variant.ShaderInputs=inputs;
        variant.Textures=textures;
        variant.UpdateThisFrame=false;
        return variant;
    }

    /// <summary>
    /// Selects a row for one unbatched authored entity sharing this palette. All
    /// meshes must use this same palette, since the engine's tint value is per
    /// entity. Intended for the synchronized preview frame boundary.
    /// </summary>
    public void SelectRow(Entity entity,int row)
    {
        ArgumentNullException.ThrowIfNull(entity);
        float coordinate=RowCoordinate(row);
        if(entity.Batch!=null||entity.BatchLod!=null||entity.ShaderOverride!=null
            || entity.Piece?.AllModels is not {Length:>0} models)
            throw new ArgumentException("Expected an authored, unbatched palette entity.",nameof(entity));
        bool found=false;
        foreach(var model in models)
        {
            if(model?.Meshes is not {Length:>0} meshes)
                throw new ArgumentException("Expected a palette mesh in each model.",nameof(entity));
            foreach(var mesh in meshes)
            {
                if(mesh?.Shader is not DefaultShader || mesh.Textures is not {Length:5}
                    || !ReferenceEquals(mesh.Textures[4],map) || mesh.ShaderInputs?.GetUInt32(TintMode)!=1)
                    throw new ArgumentException("Every mesh must use this authored palette.",nameof(entity));
                found=true;
            }
        }
        if(!found)throw new ArgumentException("Expected a palette mesh.",nameof(entity));
        entity.ColourTintValue=coordinate;
    }
}
