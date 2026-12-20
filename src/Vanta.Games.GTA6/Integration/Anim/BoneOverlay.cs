using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Vanta.Core.Engine;

namespace Vanta.Games.GTA6.Integration.Anim;

/// <summary>
/// Bone overlay for the animation player: one small rigid marker per bone (a spike from the bone towards its first
/// child, a diamond for a leaf), bound to that bone so the existing rigid-bone path poses it. Built only from the
/// skeleton itself; no game data.
/// </summary>
public static class BoneOverlay
{
    const uint MarkerColour = 0xFF00FFFFu; // bright in both ARGB and ABGR readings

    /// <summary>Marker geometry of every bone, in that bone's local space (positions, flat normals, indices).</summary>
    public static List<(Vector3[] Positions, Vector3[] Normals, ushort[] Indices)> Markers(Gta6DecodedSkeleton skel)
    {
        int n = skel?.Bones.Count ?? 0;
        var res = new List<(Vector3[], Vector3[], ushort[])>(n);
        if (n == 0) return res;
        var firstChild = new int[n];
        Array.Fill(firstChild, -1);
        for (int i = 0; i < n; i++)
        {
            int p = skel.Bones[i].ParentIndex;
            if (p >= 0 && p < n && p != i && firstChild[p] < 0 && skel.Bones[i].Position.LengthSquared() > 1e-8f) firstChild[p] = i;
        }
        var lengths = Enumerable.Range(0, n).Where(i => firstChild[i] >= 0)
            .Select(i => skel.Bones[firstChild[i]].Position.Length()).OrderBy(x => x).ToList();
        float typical = lengths.Count > 0 ? lengths[lengths.Count / 2] : 0.1f;
        float leaf = Math.Clamp(typical * 0.2f, 0.004f, 0.05f);
        for (int i = 0; i < n; i++)
        {
            Vector3[] pts;
            int[] tris;
            if (firstChild[i] >= 0)
            {
                var dir = skel.Bones[firstChild[i]].Position;
                float len = dir.Length();
                var axis = dir / len;
                var helper = MathF.Abs(axis.Z) < 0.9f ? Vector3.UnitZ : Vector3.UnitX;
                var u = Vector3.Normalize(Vector3.Cross(axis, helper));
                var v = Vector3.Cross(axis, u);
                float r = Math.Clamp(len * 0.1f, 0.002f, 0.05f);
                var m = dir * 0.2f;
                pts = new[] { Vector3.Zero, dir, m + u * r, m + v * r, m - u * r, m - v * r };
            }
            else
            {
                pts = new[] { new Vector3(0, 0, -leaf), new Vector3(0, 0, leaf), new Vector3(leaf, 0, 0), new Vector3(0, leaf, 0), new Vector3(-leaf, 0, 0), new Vector3(0, -leaf, 0) };
            }
            tris = new[] { 0, 2, 3, 0, 3, 4, 0, 4, 5, 0, 5, 2, 1, 3, 2, 1, 4, 3, 1, 5, 4, 1, 2, 5 };
            var centre = pts.Aggregate(Vector3.Zero, (a, b) => a + b) / pts.Length;
            var pos = new Vector3[tris.Length];
            var nrm = new Vector3[tris.Length];
            var idx = new ushort[tris.Length];
            for (int t = 0; t < tris.Length; t += 3)
            {
                Vector3 a = pts[tris[t]], b = pts[tris[t + 1]], c = pts[tris[t + 2]];
                var nn = Vector3.Cross(b - a, c - a);
                if (Vector3.Dot(nn, (a + b + c) / 3f - centre) < 0) { (b, c) = (c, b); nn = -nn; }
                nn = nn.LengthSquared() > 1e-20f ? Vector3.Normalize(nn) : Vector3.UnitZ;
                pos[t] = a; pos[t + 1] = b; pos[t + 2] = c;
                nrm[t] = nrm[t + 1] = nrm[t + 2] = nn;
                idx[t] = (ushort)t; idx[t + 1] = (ushort)(t + 1); idx[t + 2] = (ushort)(t + 2);
            }
            res.Add((pos, nrm, idx));
        }
        return res;
    }

    /// <summary>Overlay piece with its own copy of <paramref name="skel"/>; mesh "bone{i}" is bound to bone i.</summary>
    public static Piece Build(Gta6DecodedSkeleton skel)
    {
        var markers = Markers(skel);
        if (markers.Count == 0) return null;
        var d = new Gta6DecodedDrawable { Name = (skel.Name ?? "skeleton") + "_bones", Skeleton = skel };
        d.ShaderSamplers[0] = new Dictionary<int, ulong> { [0] = 1 };
        var tex = Texture.Create("bone-overlay", 1, 1, (_, _) => MarkerColour, true);
        for (int i = 0; i < markers.Count; i++)
        {
            var (p, nr, ix) = markers[i];
            d.Geometries.Add(new Gta6DecodedGeometry
            {
                Name = "bone" + i, LodIndex = 0, GeomIndex = i, ShaderIndex = 0, RenderBucket = 1,
                Positions = p, Normals = nr, Uv0 = new Vector2[p.Length],
                Colors0 = Enumerable.Repeat(0xffffffffu, p.Length).ToArray(), Indices = ix,
            });
        }
        var piece = Gta6DrawableDecoder.BuildPiece(d, h => h == 1 ? tex : null);
        if (piece?.Skeleton?.Bones?.Length != markers.Count) return null;
        foreach (var mesh in piece.AllModels.SelectMany(m => m.Meshes))
        {
            if (mesh?.Name == null || !mesh.Name.StartsWith("bone", StringComparison.Ordinal) ||
                !int.TryParse(mesh.Name.AsSpan(4), out int bone) || bone < 0 || bone >= markers.Count) return null;
            mesh.BoneIndex = bone;
            mesh.DontCastShadows = true;
        }
        piece.UpdateAllModels();
        piece.UpdateBounds();
        return piece;
    }
}
