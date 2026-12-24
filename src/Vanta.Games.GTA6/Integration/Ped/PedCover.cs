using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Vanta.Games.GTA6.Integration.Ped;

/// <summary>
/// Cover by shape, for parts that come without layer data (a character shown in its own parts): what lies just under the
/// garment worn over it is not drawn, so it cannot poke through. A preview rule, not game data; parts with a wardrobe
/// layer use its masks (<see cref="PedHides"/>).
/// </summary>
public static class PedCover
{
    /// <summary>How far the garment on top may be above the surface (m), and how far the surface may poke out of it.</summary>
    const float Above = 0.035f, Below = 0.04f;
    /// <summary>Sideways reach (m) from a sample of the garment on top.</summary>
    const float Reach = 0.014f;
    const float Cell = 0.045f;

    /// <summary>Whether a part of slot <paramref name="over"/> is worn over one of slot <paramref name="under"/>.</summary>
    public static bool IsOver(string over, string under) =>
        under is "body upper" or "body lower" ? over is "top" or "outer" or "bottom" or "full" or "feet"
        : under == "top" && over == "outer";

    /// <summary>Surface samples (corners and centres) of the garments on top, by cell.</summary>
    public sealed class Surface
    {
        readonly Dictionary<(int, int, int), List<(Vector3 P, Vector3 N)>> _cells = new();
        public bool IsEmpty => _cells.Count == 0;

        static (int, int, int) At(Vector3 p) => ((int)MathF.Floor(p.X / Cell), (int)MathF.Floor(p.Y / Cell), (int)MathF.Floor(p.Z / Cell));

        void Put(Vector3 p, Vector3 n)
        {
            if (!(n.LengthSquared() > 1e-8f)) return;
            var c = At(p);
            if (!_cells.TryGetValue(c, out var l)) _cells[c] = l = new();
            l.Add((p, Vector3.Normalize(n)));
        }

        public void Add(Vector3[] positions, Vector3[] normals, ushort[] indices)
        {
            if (normals.Length != positions.Length) return;
            for (int i = 0; i < positions.Length; i++) Put(positions[i], normals[i]);
            for (int t = 0; t + 2 < indices.Length; t += 3)
            {
                int a = indices[t], b = indices[t + 1], c = indices[t + 2];
                Put((positions[a] + positions[b] + positions[c]) / 3f, normals[a] + normals[b] + normals[c]);
            }
        }

        public bool Covers(Vector3 p, Vector3 normal)
        {
            if (!(normal.LengthSquared() > 1e-8f)) return false;
            var n = Vector3.Normalize(normal);
            var (x, y, z) = At(p);
            for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                    for (int k = -1; k <= 1; k++)
                    {
                        if (!_cells.TryGetValue((x + i, y + j, z + k), out var l)) continue;
                        foreach (var (q, m) in l)
                        {
                            if (Vector3.Dot(m, n) < 0.3f) continue;
                            var d = q - p;
                            float up = Vector3.Dot(d, n);
                            if (up < -Below || up > Above) continue;
                            if ((d - n * up).LengthSquared() <= Reach * Reach) return true;
                        }
                    }
            return false;
        }
    }

    /// <summary>The triangles that stay: one goes only when its three corners are covered.</summary>
    public static ushort[] Cull(Vector3[] positions, Vector3[] normals, ushort[] indices, Surface over, out int dropped)
    {
        dropped = 0;
        if (over.IsEmpty || normals.Length != positions.Length) return indices;
        var covered = positions.Select((p, i) => over.Covers(p, normals[i])).ToArray();
        var keep = new List<ushort>(indices.Length);
        for (int t = 0; t + 2 < indices.Length; t += 3)
        {
            if (covered[indices[t]] && covered[indices[t + 1]] && covered[indices[t + 2]]) { dropped++; continue; }
            keep.Add(indices[t]); keep.Add(indices[t + 1]); keep.Add(indices[t + 2]);
        }
        return dropped == 0 ? indices : keep.ToArray();
    }
}
