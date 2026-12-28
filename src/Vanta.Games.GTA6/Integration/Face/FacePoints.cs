using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;

namespace Vanta.Games.GTA6.Integration.Face;

/// <summary>
/// Which point of the face shapes each vertex of a head follows. Every human head of the game has the same mesh, in its own
/// vertex order but with the same texture coordinates; so the table goes by the rank of a vertex's coordinates among the
/// different ones of the head. Worked out from the shapes themselves (see docs/formats/faces.md).
/// </summary>
public sealed class FacePoints
{
    static readonly Lazy<FacePoints> Loaded = new(() =>
    {
        using var s = typeof(FacePoints).Assembly.GetManifestResourceStream("face-points.bin") ?? throw new FileNotFoundException("face-points.bin");
        return Read(new BinaryReader(s));
    });

    public static FacePoints Default => Loaded.Value;

    readonly ulong _signature;
    readonly ushort[] _point; // by rank: 1 + point, 0 = a vertex that does not move
    readonly (int Upper, int Lower)[] _lids; // ranks that meet when the eyes close

    public FacePoints(ulong signature, ushort[] point, (int, int)[] lids) { _signature = signature; _point = point; _lids = lids; }

    static FacePoints Read(BinaryReader r)
    {
        var point = new ushort[r.ReadInt32()];
        ulong signature = r.ReadUInt64();
        for (int i = 0; i < point.Length; i++) point[i] = r.ReadUInt16();
        var lids = new (int, int)[r.ReadUInt16()];
        for (int i = 0; i < lids.Length; i++) lids[i] = (r.ReadUInt16(), r.ReadUInt16());
        return new FacePoints(signature, point, lids);
    }

    static (int U, int V) Key(Vector2 uv) => ((int)Math.Round(uv.X * 65536.0), (int)Math.Round(uv.Y * 65536.0));

    /// <summary>The rank of each vertex, and the signature of the whole set of coordinates.</summary>
    public static (int[] Rank, int Count, ulong Signature) Ranks(IReadOnlyList<Vector2> uv)
    {
        var keys = uv.Select(Key).ToArray();
        var order = keys.Distinct().OrderBy(k => k).ToArray();
        var rank = new Dictionary<(int, int), int>(order.Length);
        ulong h = 0xcbf29ce484222325;
        foreach (var k in order)
        {
            rank[k] = rank.Count;
            h = (h ^ (uint)k.U) * 0x100000001b3;
            h = (h ^ (uint)k.V) * 0x100000001b3;
        }
        return (Array.ConvertAll(keys, k => rank[k]), order.Length, h);
    }

    /// <summary>The point of every vertex (-1: it stays), or null when these are not the coordinates of a human head.</summary>
    public FaceVertices Match(IReadOnlyList<Vector2> uv)
    {
        if (uv.Count < _point.Length) return null;
        var (rank, count, signature) = Ranks(uv);
        if (count != _point.Length || signature != _signature) return null;
        var vertex = new int[count];
        for (int i = 0; i < rank.Length; i++) vertex[rank[i]] = i;
        return new FaceVertices(Array.ConvertAll(rank, r => _point[r] - 1), Array.ConvertAll(_lids, l => (vertex[l.Upper], vertex[l.Lower])));
    }
}

/// <summary>The face point of every vertex of a head (-1 = none), and pairs of vertices that meet when the eyes close.</summary>
public sealed record FaceVertices(int[] Point, (int Upper, int Lower)[] Lids)
{
    /// <summary>
    /// Mean distance (metres) left between the eyelids when <paramref name="closed"/> closes them on this head. A head's own
    /// shapes leave about a third of a millimetre, those of another person several times that; infinity when the lids hardly move.
    /// </summary>
    public float LidGap(IReadOnlyList<Vector3> rest, Vector3[] closed)
    {
        Vector3 Offset(int v) => Point[v] < 0 ? Vector3.Zero : closed[Point[v]];
        float gap = 0f, moved = 0f;
        foreach (var (u, l) in Lids)
        {
            gap += (rest[u] + Offset(u) - rest[l] - Offset(l)).Length();
            moved += Offset(u).Length();
        }
        return Lids.Length == 0 || moved / Lids.Length < 0.003f ? float.PositiveInfinity : gap / Lids.Length;
    }
}
