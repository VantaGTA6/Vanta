using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Vanta.Games.GTA6.Integration.Ped;

namespace Vanta.Games.GTA6;

/// <summary>The skin of an animal as its fur sees it: the guide strands of a groom start at vertices of the body.</summary>
public sealed class FurSkin
{
    /// <summary>A guide further than this (metres) from every vertex has none; whiskers and the like start a few millimetres off.</summary>
    const float Reach = 0.03f;
    /// <summary>The usual distance above which a groom is of another animal.</summary>
    const float Usual = 0.012f;
    /// <summary>Corners further apart than this in the picture are on two sides of a seam.</summary>
    const float Patch = 0.03f;

    readonly Gta6DecodedDrawable _body;
    readonly float _broad;
    readonly List<(int Geometry, int Vertex, Vector3 At)> _vertices = new();
    readonly Dictionary<(int, int, int), List<int>> _cells = new();

    public FurSkin(Gta6DecodedDrawable body)
    {
        _body = body;
        Vector3 lo = new(float.MaxValue), hi = new(float.MinValue);
        for (int g = 0; g < body.Geometries.Count; g++)
        {
            var at = body.Geometries[g].Positions;
            if (at.Length < 10) continue; // the stand-in of a strand part
            for (int v = 0; v < at.Length; v++)
            {
                if (!_cells.TryGetValue(Cell(at[v]), out var cell)) _cells[Cell(at[v])] = cell = new();
                cell.Add(_vertices.Count);
                _vertices.Add((g, v, at[v]));
                (lo, hi) = (Vector3.Min(lo, at[v]), Vector3.Max(hi, at[v]));
            }
        }
        if (_vertices.Count > 0) _broad = Math.Clamp(Vector3.Distance(lo, hi) * 0.0005f, 0.0001f, 0.001f);
    }

    static (int, int, int) Cell(Vector3 p) => ((int)MathF.Floor(p.X / Reach), (int)MathF.Floor(p.Y / Reach), (int)MathF.Floor(p.Z / Reach));

    (int Vertex, float Distance) Nearest(Vector3 p)
    {
        var (x, y, z) = Cell(p);
        int best = -1;
        float least = Reach * Reach;
        for (int i = -1; i <= 1; i++)
            for (int j = -1; j <= 1; j++)
                for (int k = -1; k <= 1; k++)
                    if (_cells.TryGetValue((x + i, y + j, z + k), out var cell))
                        foreach (int v in cell)
                            if (Vector3.DistanceSquared(_vertices[v].At, p) is var d && d < least) { least = d; best = v; }
        return (best, MathF.Sqrt(least));
    }

    /// <summary>The vertex each guide strand of <paramref name="g"/> starts at, or null when the groom is not of this skin.</summary>
    public int[]? Roots(Groom g)
    {
        int k = g.PointsPerStrand, n = k > 0 ? g.Points.Length / k : 0;
        if (n == 0) return null;
        var roots = new int[n];
        var far = new float[n];
        for (int s = 0; s < n; s++) (roots[s], far[s]) = Nearest(g.Points[s * k]);
        if (roots.Count(r => r >= 0) < 0.9f * n) return null;
        Array.Sort(far);
        if (far[n / 2] > Usual) return null;
        int any = roots.First(r => r >= 0);
        for (int s = 0; s < n; s++) if (roots[s] < 0) roots[s] = s > 0 ? roots[s - 1] : any;
        return roots;
    }

    /// <summary>Ties the strands to the skin and gives them the colour of the coat where they grow.</summary>
    public void Grow(HairPiece piece, GroomCoat coat, int[] roots, IReadOnlyList<Func<Vector2, Vector4>?> coats)
    {
        int n = piece.Strands, k = piece.K;
        var skin = new (int, int)[n];
        var colours = new Vector4[n * k];
        var facing = new Vector3[n];
        bool painted = false;
        for (int s = 0; s < n; s++)
        {
            var (tri, w) = coat.Guides[s];
            int most = w[1] > w[0] ? w[2] > w[1] ? 2 : 1 : w[2] > w[0] ? 2 : 0;
            var (g, v, _) = _vertices[roots[tri[most]]];
            skin[s] = (g, v);
            var up = _body.Geometries[g].Normals is { } normals && v < normals.Length ? normals[v] : coat.Normals[s];
            facing[s] = up.LengthSquared() > 1e-6f ? Vector3.Normalize(up) : Vector3.UnitZ;
            var colour = piece.Colour;
            if (coats[g] is { } at && _body.Geometries[g].Uv0 is { } uv && v < uv.Length)
            {
                painted = true;
                // the corners of one mesh and one patch of the picture; the one the strand is nearest to always counts
                var place = uv[v] * w[most];
                float sum = w[most];
                for (int q = 0; q < 3; q++)
                {
                    var (g1, v1, _) = _vertices[roots[tri[q]]];
                    if (q == most || g1 != g || Vector2.Distance(uv[v1], uv[v]) > Patch) continue;
                    place += uv[v1] * w[q];
                    sum += w[q];
                }
                colour = at(sum > 0f ? place / sum : uv[v]);
            }
            for (int j = 0; j < k; j++) colours[s * k + j] = colour;
        }
        piece.Skin = skin;
        piece.Broad = _broad;
        piece.Normals = facing;
        piece.PointColours = colours;
        if (painted) piece.ColourSource = "the coat at its root";
    }
}
