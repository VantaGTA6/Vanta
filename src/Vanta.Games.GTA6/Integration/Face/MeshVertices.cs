using System;
using System.Buffers.Binary;
using System.Numerics;
using Vanta.Core.Engine;

namespace Vanta.Games.GTA6.Integration.Face;

/// <summary>Reads the rest pose of a mesh once and writes moved vertices back into it.</summary>
sealed class MeshVertices
{
    readonly Mesh _mesh;
    readonly Vector3[] _rest, _normal;
    readonly int _p, _n, _t, _w, _i;

    public int Count => _rest.Length;
    public ushort[] Indices => _mesh.Indices;

    MeshVertices(Mesh mesh, int p, int n, int t, int w, int i)
    {
        (_mesh, _p, _n, _t, _w, _i) = (mesh, p, n, t, w, i);
        _rest = new Vector3[mesh.VertexCount];
        _normal = new Vector3[mesh.VertexCount];
        for (int v = 0; v < _rest.Length; v++) (_rest[v], _normal[v]) = (Read(p, v), Read(n, v));
    }

    /// <summary>The vertices of a skinned mesh (positions, normals and coordinates as floats), or null for any other layout.</summary>
    public static MeshVertices Of(Mesh mesh)
    {
        if (mesh?.VertexData == null || mesh.Indices == null || mesh.VertexLayout.NonInterleaved || mesh.VertexData.Length < mesh.VertexCount * mesh.VertexStride) return null;
        string s = mesh.VertexLayout.SemanticsString;
        if (!s.StartsWith("PWWIIN", StringComparison.Ordinal) || !s.Contains('T')) return null;
        int At(char c) => mesh.VertexLayout.GetElementOffset(s.IndexOf(c));
        return new MeshVertices(mesh, At('P'), At('N'), At('T'), At('W'), At('I'));
    }

    Vector3 Read(int at, int v)
    {
        int o = v * _mesh.VertexStride + at;
        return new Vector3(BitConverter.ToSingle(_mesh.VertexData, o), BitConverter.ToSingle(_mesh.VertexData, o + 4), BitConverter.ToSingle(_mesh.VertexData, o + 8));
    }

    void Write(int at, int v, Vector3 x)
    {
        var o = _mesh.VertexData.AsSpan(v * _mesh.VertexStride + at, 12);
        BinaryPrimitives.WriteSingleLittleEndian(o, x.X);
        BinaryPrimitives.WriteSingleLittleEndian(o[4..], x.Y);
        BinaryPrimitives.WriteSingleLittleEndian(o[8..], x.Z);
    }

    /// <summary>Rest position, whatever was written since.</summary>
    public Vector3 Position(int v) => _rest[v];
    public Vector3 Normal(int v) => _normal[v];
    public Vector2 Uv(int v) { int o = v * _mesh.VertexStride + _t; return new(BitConverter.ToSingle(_mesh.VertexData, o), BitConverter.ToSingle(_mesh.VertexData, o + 4)); }

    /// <summary>One of the eight bones of a vertex, by its place in the mesh's own list, and its weight.</summary>
    public (int Bone, float Weight) Influence(int v, int k)
    {
        int o = v * _mesh.VertexStride;
        return (_mesh.VertexData[o + _i + k], BitConverter.ToSingle(_mesh.VertexData, o + _w + 4 * k));
    }

    public void SetPosition(int v, Vector3 x) => Write(_p, v, x);
    public void SetNormal(int v, Vector3 x) => Write(_n, v, x);

    /// <summary>Has the vertices sent to the graphics card in the next frame.</summary>
    public void Changed()
    {
        _mesh.UpdateType = MeshUpdateType.Vertices;
        _mesh.UpdateThisFrame = true;
    }
}
