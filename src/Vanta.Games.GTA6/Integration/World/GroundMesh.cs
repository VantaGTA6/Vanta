#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Vanta.Games.GTA6.Integration.Ai;
using Vanta.Games.GTA6.Integration.Ped;

namespace Vanta.Games.GTA6.Integration.World;

/// <summary>Triangles of the ground by surface, in world metres (Z up): a collision mesh or a navigation tile.</summary>
public sealed class GroundMesh
{
    /// <summary>Set on the surface ids of navigation polygons, which are flags and not materials.</summary>
    public const uint Navigation = 0x8000_0000;

    const int MaxDepth = 8, MaxChildren = 4096;

    public Vector3 Min, Max;

    /// <summary>Three corners per triangle, by surface id.</summary>
    public readonly Dictionary<uint, List<Vector3>> Surfaces = new();

    public int Triangles => Surfaces.Values.Sum(s => s.Count / 3);

    void Add(uint surface, Vector3 a, Vector3 b, Vector3 c)
    {
        if (!Surfaces.TryGetValue(surface, out var l)) Surfaces[surface] = l = new();
        l.Add(a); l.Add(b); l.Add(c);
    }

    static Vector3 V3(PedResource r, int o) => new(r.F32(o), r.F32(o + 4), r.F32(o + 8));

    // ---- collision ------------------------------------------------------------------------------------

    /// <summary>True when the resource's root is a collision mesh: a set of parts (6) or a polygon mesh (5).</summary>
    public static bool IsCollision(PedResource r) =>
        IsCollisionHead(r) && r.SysOff(r.U64(r.Sys[0x10] == 6 ? 0x70 : 0x88)) is not null;

    /// <summary>The part of <see cref="IsCollision"/> that the first 0x140 bytes tell.</summary>
    public static bool IsCollisionHead(PedResource r)
    {
        if (r.Sys.Length < 0x140) return false;
        int t = r.Sys[0x10];
        float margin = r.F32(0x2C);
        return t is 5 or 6 && r.U32(0x3C) >= 1 && margin >= 0 && margin < 0.5f && r.U64(t == 6 ? 0x70 : 0x88) >> 28 == 5
            && V3(r, 0x20) is var hi && V3(r, 0x30) is var lo && Finite(lo) && Finite(hi) && lo.X <= hi.X && lo.Y <= hi.Y && lo.Z <= hi.Z;
    }

    static bool Finite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z) && v.Length() < 1e5f;

    public static (Vector3 Min, Vector3 Max) Box(PedResource r) => (V3(r, 0x30), V3(r, 0x20));

    /// <summary>Bytes of system page the parts reach. More than was loaded when the last arrays follow uncompressed.</summary>
    public static int Extent(PedResource r)
    {
        long best = 0;
        void Go(int o, int depth)
        {
            if (depth > MaxDepth || o + 0x140 > r.Sys.Length) return;
            if (r.Sys[o + 0x10] == 6)
            {
                if (r.SysOff(r.U64(o + 0x70)) is not int kids) return;
                for (int i = 0; i < Math.Min((int)r.U16(o + 0x98), MaxChildren); i++)
                    if (r.SysOff(r.U64(kids + 8 * i)) is int k) Go(k, depth + 1);
            }
            else if (r.Sys[o + 0x10] == 5)
            {
                long nv = r.U32(o + 0xD0), np = r.U32(o + 0xD4);
                foreach (var (p, len) in new[] { (r.U64(o + 0xB0), 6 * nv), (r.U64(o + 0x88), 16 * np), (r.U64(o + 0xF0), 8L * r.Sys[o + 0x120]), (r.U64(o + 0x118), np) })
                    if (p >> 28 == 5) best = Math.Max(best, (long)(p & 0x0FFFFFFF) + len);
            }
        }
        if (IsCollision(r)) Go(0, 0);
        return (int)Math.Min(best, 1 << 28);
    }

    public static GroundMesh? Collision(PedResource r)
    {
        if (!IsCollision(r)) return null;
        var (min, max) = Box(r);
        var m = new GroundMesh { Min = min, Max = max };
        m.Walk(r, 0, Matrix4x4.Identity, 0);
        return m;
    }

    void Walk(PedResource r, int o, Matrix4x4 to, int depth)
    {
        if (depth > MaxDepth || o + 0x140 > r.Sys.Length) return;
        if (r.Sys[o + 0x10] == 5) { Polygons(r, o, to); return; }
        if (r.Sys[o + 0x10] != 6 || r.SysOff(r.U64(o + 0x70)) is not int kids) return;
        int? places = r.SysOff(r.U64(o + 0x78));
        for (int i = 0; i < Math.Min((int)r.U16(o + 0x98), MaxChildren); i++)
        {
            if (r.SysOff(r.U64(kids + 8 * i)) is not int k) continue;
            var local = Matrix4x4.Identity;
            if (places is int p && p + 64 * (i + 1) <= r.Sys.Length)
            {
                float F(int n) => r.F32(p + 64 * i + 4 * n);
                // stored with 0 where the last column has its 1
                local = new Matrix4x4(F(0), F(1), F(2), 0, F(4), F(5), F(6), 0, F(8), F(9), F(10), 0, F(12), F(13), F(14), 1);
            }
            Walk(r, k, local * to, depth + 1);
        }
    }

    void Polygons(PedResource r, int o, Matrix4x4 to)
    {
        long nv = r.U32(o + 0xD0), np = r.U32(o + 0xD4);
        Vector3 step = V3(r, o + 0x90), centre = V3(r, o + 0xA0);
        if (r.SysOff(r.U64(o + 0xB0)) is not int vp || r.SysOff(r.U64(o + 0x88)) is not int pp) return;
        if (vp + 6 * nv > r.Sys.Length || pp + 16 * np > r.Sys.Length) return;
        int materials = r.Sys[o + 0x120];
        int? mp = r.SysOff(r.U64(o + 0xF0)), which = r.SysOff(r.U64(o + 0x118));
        if (mp + 8 * materials > r.Sys.Length) mp = null;
        if (which + np > r.Sys.Length) which = null;

        Vector3 At(int i)
        {
            i &= 0x7FFF;
            if (i >= nv) return Vector3.Transform(centre, to);
            float S(int k) => (short)r.U16(vp + 6 * i + 2 * k);
            return Vector3.Transform(new Vector3(S(0), S(1), S(2)) * step + centre, to);
        }

        for (int i = 0; i < np; i++)
        {
            int p = pp + 16 * i;
            int index = which is int w ? r.Sys[w + i] : 0;
            uint surface = mp is int m && materials > 0 ? r.U16(m + 8 * (index < materials ? index : 0)) : 0u;
            Vector3 V(int at) => At(r.U16(p + at));
            switch (r.Sys[p + 3])
            {
                case 0: Add(surface, V(4), V(6), V(8)); break;
                case 1: Ball(surface, V(0), r.F32(p + 4)); break;
                case 2: Tube(surface, V(0), V(8), r.F32(p + 4), true); break;
                case 3: Block(surface, new[] { V(4), V(6), V(8), V(10) }); break;
                case 4: Tube(surface, V(0), V(8), r.F32(p + 4), false); break;
            }
        }
    }

    /// <summary>A box from four alternate corners; the other four are their mirror images through the centre.</summary>
    void Block(uint surface, Vector3[] v)
    {
        var centre = (v[0] + v[1] + v[2] + v[3]) / 4;
        var w = v.Select(x => 2 * centre - x).ToArray();
        for (int i = 0; i < 4; i++)
            for (int j = i + 1; j < 4; j++)
            {
                var rest = Enumerable.Range(0, 4).Where(x => x != i && x != j).ToArray();
                Outward(surface, v[i], w[rest[0]], v[j], centre);
                Outward(surface, v[i], v[j], w[rest[1]], centre);
            }
    }

    void Outward(uint surface, Vector3 a, Vector3 b, Vector3 c, Vector3 centre)
    {
        if (Vector3.Dot(Vector3.Cross(b - a, c - a), a - centre) < 0) Add(surface, a, c, b); else Add(surface, a, b, c);
    }

    void Ball(uint surface, Vector3 c, float r)
    {
        Vector3 x = new(r, 0, 0), y = new(0, r, 0), z = new(0, 0, r);
        foreach (var a in new[] { x, -x }) foreach (var b in new[] { y, -y }) foreach (var d in new[] { z, -z })
            Outward(surface, c + a, c + b, c + d, c);
    }

    /// <summary>An eight-sided tube from a to b, with pointed ends when it is a capsule.</summary>
    void Tube(uint surface, Vector3 a, Vector3 b, float r, bool capsule)
    {
        var axis = b - a;
        axis = axis.LengthSquared() > 1e-12f ? Vector3.Normalize(axis) : Vector3.UnitZ;
        var u = Vector3.Normalize(Vector3.Cross(axis, MathF.Abs(axis.Z) < 0.9f ? Vector3.UnitZ : Vector3.UnitX));
        var v = Vector3.Cross(axis, u);
        var centre = (a + b) / 2;
        Vector3 Ring(int i) => r * (MathF.Cos(i * MathF.Tau / 8) * u + MathF.Sin(i * MathF.Tau / 8) * v);
        Vector3 ea = capsule ? a - r * axis : a, eb = capsule ? b + r * axis : b;
        for (int i = 0; i < 8; i++)
        {
            Vector3 p = Ring(i), q = Ring(i + 1);
            Outward(surface, a + p, a + q, b + q, centre);
            Outward(surface, a + p, b + q, b + p, centre);
            Outward(surface, ea, a + q, a + p, centre);
            Outward(surface, eb, b + p, b + q, centre);
        }
    }

    /// <summary>Adds the part of a triangle inside the upright square of half-side <paramref name="reach"/> around the centre.</summary>
    public static void Cut(Vector3 a, Vector3 b, Vector3 c, Vector3 centre, float reach, List<Vector3> into)
    {
        bool In(Vector3 p) => MathF.Abs(p.X - centre.X) <= reach && MathF.Abs(p.Y - centre.Y) <= reach;
        if (In(a) && In(b) && In(c)) { into.Add(a); into.Add(b); into.Add(c); return; }
        var shape = new List<Vector3> { a, b, c };
        foreach (var side in new[] { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY })
        {
            var kept = new List<Vector3>(shape.Count + 1);
            for (int i = 0; i < shape.Count; i++)
            {
                Vector3 p = shape[i], q = shape[(i + 1) % shape.Count];
                // distance inside the side; the edge is cut where it changes sign
                float dp = reach - Vector3.Dot(p - centre, side), dq = reach - Vector3.Dot(q - centre, side);
                if (dp >= 0) kept.Add(p);
                if (dp >= 0 != dq >= 0) kept.Add(p + (q - p) * (dp / (dp - dq)));
            }
            if (kept.Count < 3) return;
            shape = kept;
        }
        for (int i = 2; i < shape.Count; i++) { into.Add(shape[0]); into.Add(shape[i - 1]); into.Add(shape[i]); }
    }

    // ---- navigation -----------------------------------------------------------------------------------

    public static GroundMesh Walkable(NavMeshTile t)
    {
        var m = new GroundMesh { Min = t.Min, Max = t.Max };
        foreach (var (flags, ids) in t.Polys)
            for (int i = 2; i < ids.Length; i++)
                m.Add(Navigation | flags, t.Vertices[ids[0]], t.Vertices[ids[i - 1]], t.Vertices[ids[i]]);
        return m;
    }
}
