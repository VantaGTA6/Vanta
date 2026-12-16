using System;
using System.Numerics;

namespace Vanta.Core.Engine;

public readonly record struct TerrainPageFeedbackVertex(Vector3 World,Vector2 Uv);

/// <summary>Explicit immutable world-space triangles for an authored feedback pass;
/// no UVs or geometry are inferred from imported terrain or game resources.</summary>
public sealed class TerrainPageFeedbackGeometry
{
    internal TerrainPageFeedbackVertex[] Vertices { get; }
    internal ushort[] Indices { get; }

    public TerrainPageFeedbackGeometry(ReadOnlySpan<TerrainPageFeedbackVertex> vertices,ReadOnlySpan<ushort> indices)
    {
        if(vertices.Length is <3 or >8192 || indices.Length is <3 or >49152 || indices.Length%3!=0)
            throw new ArgumentException("Expected bounded authored feedback triangles.");
        foreach(var v in vertices)
            if(!float.IsFinite(v.World.X)||!float.IsFinite(v.World.Y)||!float.IsFinite(v.World.Z)
                ||!float.IsFinite(v.Uv.X)||!float.IsFinite(v.Uv.Y))
                throw new ArgumentException("Feedback vertices must be finite.");
        foreach(ushort index in indices)if(index>=vertices.Length)throw new ArgumentException("Feedback index is out of range.");
        Vertices=vertices.ToArray();Indices=indices.ToArray();
    }
}

/// <summary>Explicit immutable world triangles that occlude authored terrain feedback.
/// This is an opt-in authoring input, not a query of native scene geometry.</summary>
public sealed class TerrainPageOccluderGeometry
{
    internal Vector3[] Vertices { get; }
    internal ushort[] Indices { get; }

    public TerrainPageOccluderGeometry(ReadOnlySpan<Vector3> vertices,ReadOnlySpan<ushort> indices)
    {
        if(vertices.Length is <3 or >8192 || indices.Length is <3 or >49152 || indices.Length%3!=0)
            throw new ArgumentException("Expected bounded authored occluder triangles.");
        foreach(var v in vertices)
            if(!float.IsFinite(v.X)||!float.IsFinite(v.Y)||!float.IsFinite(v.Z))
                throw new ArgumentException("Occluder vertices must be finite.");
        foreach(ushort index in indices)if(index>=vertices.Length)throw new ArgumentException("Occluder index is out of range.");
        Vertices=vertices.ToArray();Indices=indices.ToArray();
    }
}