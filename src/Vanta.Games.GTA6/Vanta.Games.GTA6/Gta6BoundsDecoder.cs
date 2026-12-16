using System;
using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Physics;
using Vanta.Core.Utilities;

namespace Vanta.Games.GTA6;

public enum Gta6BoundType : byte
{
    Sphere = 0,
    Capsule = 2,
    Box = 3,
    Geometry = 4,
    Cylinder = 5,
    Composite = 6,
    BVH = 8,
    CylinderPrimitive = 9,
    ConvexEightCorners = 13,
}

public sealed class Gta6DecodedBound
{
    public Gta6BoundType Type { get; init; }
    public int Offset { get; init; }
    public float SphereRadius { get; init; }
    public Vector3 BoxMin { get; init; }
    public Vector3 BoxMax { get; init; }
    public Vector3 BoxCenter { get; init; }
    public Vector3 SphereCenter { get; init; }
    public float Margin { get; init; }
    public float Mass { get; init; }
    public float CapsuleRadius { get; set; }
    public float CapsuleLength { get; set; }
    public Matrix4x4 Transform { get; set; } = Matrix4x4.Identity;
    internal Plane[] ConvexPlanes { get; set; }
    public List<Gta6DecodedBound> Children { get; } = new();

    public Collider ToEngineCollider(string name = null)
    {
        if (Type == Gta6BoundType.Composite)
        {
            var comp = new Collider(ColliderType.Compound)
            {
                Name = name ?? "phBoundComposite",
                Mass = Mass,
                PartSize = BoxMax - BoxMin,
            };
            var list = new List<Collider>(Children.Count);
            for (int i = 0; i < Children.Count; i++)
            {
                var c = Children[i].ToEngineCollider($"{name ?? "bound"}_{i:D2}");
                if (c != null)
                {
                    c.Index = i;
                    var m = Children[i].Transform;
                    c.PartTransform = new Matrix3x4(in m);
                    list.Add(c);
                }
            }
            var arr = list.ToArray();
            comp.CompoundParts = arr;
            comp.PartChildren = arr;
            return comp;
        }

        ColliderType ct = Type switch
        {
            Gta6BoundType.Sphere => ColliderType.Sphere,
            Gta6BoundType.Capsule => ColliderType.Capsule,
            Gta6BoundType.Box => ColliderType.Box,
            Gta6BoundType.Cylinder => ColliderType.Cylinder,
            _ => ColliderType.Box,
        };

        Vector3 size = Type switch
        {
            Gta6BoundType.Sphere => new Vector3(SphereRadius, SphereRadius, SphereRadius),
            Gta6BoundType.Capsule => new Vector3(CapsuleRadius > 0 ? CapsuleRadius : (BoxMax.X - BoxMin.X) * 0.5f,
                                                 CapsuleLength > 0 ? CapsuleLength : Math.Max(0.01f, (BoxMax.Y - BoxMin.Y) - (BoxMax.X - BoxMin.X)),
                                                 CapsuleRadius > 0 ? CapsuleRadius : (BoxMax.Z - BoxMin.Z) * 0.5f),
            _ => BoxMax - BoxMin,
        };

        var col = new Collider(ct)
        {
            Name = name ?? Type.ToString(),
            Mass = Mass,
            SpeculativeMargin = Margin > 0 ? Margin : 0.02f,
            PartSize = size,
        };
        if (Mass > 0) col.ComputeBodyInertia();
        return col;
    }
}

/// <summary>
/// Decodes RAGE 9 phBound collision hierarchies (verified on live #ft fragments:
/// Composite=6, Capsule=2 @ 0x90B, Box=3 @ 0x70B, Sphere=0).
/// </summary>
public static class Gta6BoundsDecoder
{
    private const ulong VirtBase = 0x50000000UL;

    private static int ReadVirtPtr(byte[] d1, int off)
    {
        if (off < 0 || off + 8 > d1.Length) return -1;
        ulong p = BufferUtil.ReadUlong(d1, off);
        if (p >= VirtBase && p < VirtBase + (ulong)d1.Length)
            return (int)(p - VirtBase);
        return -1;
    }

    private static bool IsKnownBoundType(byte bt)
        => bt is 0 or 2 or 3 or 4 or 5 or 6 or 8;

    private static bool IsValidBoundHeader(byte[] d1, int off, bool includeClothBounds)
    {
        if (off < 0 || off + 0x70 > d1.Length) return false;
        if (BufferUtil.ReadUlong(d1, off) != 0 || BufferUtil.ReadUlong(d1, off + 8) != 0) return false;
        byte bt = d1[off + 0x10];
        if (!IsKnownBoundType(bt) && !(includeClothBounds && bt is 9 or 13)) return false;
        float rad = BitConverter.ToSingle(d1, off + 0x14);
        if (!float.IsFinite(rad) || rad <= 1e-4f || rad >= 1e5f) return false;
        var bmax = BufferUtil.ReadVector3(d1, off + 0x20);
        var bmin = BufferUtil.ReadVector3(d1, off + 0x30);
        if (!float.IsFinite(bmax.X) || !float.IsFinite(bmax.Y) || !float.IsFinite(bmax.Z)) return false;
        if (!float.IsFinite(bmin.X) || !float.IsFinite(bmin.Y) || !float.IsFinite(bmin.Z)) return false;
        if (Math.Abs(bmax.X) > 1e5f || Math.Abs(bmax.Y) > 1e5f || Math.Abs(bmax.Z) > 1e5f) return false;
        if (bmax.X < bmin.X - 1e-3f || bmax.Y < bmin.Y - 1e-3f || bmax.Z < bmin.Z - 1e-3f) return false;
        if (bt == 9)
        {
            // The local Y half extent is the half length. The inertia is per unit mass.
            float radius = bmax.X;
            float halfLength = bmax.Y;
            float radialInertia = (3 * radius * radius + 4 * halfLength * halfLength) / 12f;
            return radius > 0f && halfLength > 0f && Vector3.Distance(bmax, -bmin) < .001f &&
                MathF.Abs(bmax.Z - radius) < .001f &&
                MathF.Abs(BitConverter.ToSingle(d1, off + 0x60) - radialInertia) < .0001f &&
                MathF.Abs(BitConverter.ToSingle(d1, off + 0x64) - radius * radius * .5f) < .0001f;
        }
        return true;
    }

    private static Plane[] ReadEightCornerPlanes(byte[] data, int offset, Gta6DecodedBound bound)
    {
        const int cornerStart = 0x70, stride = 16;
        const float tolerance = 1e-5f;
        if (offset > data.Length - (cornerStart + 8 * stride) ||
            !float.IsFinite(bound.Margin) || bound.Margin < 0f)
            return null;
        Span<Vector3> corners = stackalloc Vector3[8];
        Vector3 center = Vector3.Zero;
        for (int i = 0; i < corners.Length; i++)
        {
            var point = BufferUtil.ReadVector3(data, offset + cornerStart + i * stride);
            if (!float.IsFinite(point.X) || !float.IsFinite(point.Y) || !float.IsFinite(point.Z) ||
                Vector3.Max(bound.BoxMin - new Vector3(tolerance), point) != point ||
                Vector3.Min(bound.BoxMax + new Vector3(tolerance), point) != point)
                return null;
            corners[i] = point;
            center += point;
        }
        center /= corners.Length;

        ReadOnlySpan<byte> indices = [0, 1, 2, 3, 4, 7, 6, 5, 0, 4, 5, 1, 1, 5, 6, 2,
            2, 6, 7, 3, 3, 7, 4, 0];
        var planes = new Plane[indices.Length / 4];
        for (int face = 0; face < planes.Length; face++)
        {
            int i = face * 4;
            var a = corners[indices[i]];
            var normal = Vector3.Cross(corners[indices[i + 1]] - a, corners[indices[i + 2]] - a);
            float length = normal.Length();
            if (length <= 1e-8f)
                return null;
            normal /= length;
            if (Vector3.Dot(normal, center - a) > 0f)
                normal = -normal;
            var plane = new Plane(normal, -Vector3.Dot(normal, a));
            if (Plane.DotCoordinate(plane, center) >= -tolerance ||
                MathF.Abs(Plane.DotCoordinate(plane, corners[indices[i + 3]])) > tolerance)
                return null;
            foreach (var corner in corners)
                if (Plane.DotCoordinate(plane, corner) > tolerance)
                    return null;
            planes[face] = plane;
        }
        return planes;
    }

    private static Gta6DecodedBound DecodeAt(byte[] d1, int off, int depth, bool includeClothBounds)
    {
        if (depth > 4 || !IsValidBoundHeader(d1, off, includeClothBounds)) return null;
        var bt = (Gta6BoundType)d1[off + 0x10];
        var b = new Gta6DecodedBound
        {
            Type = bt,
            Offset = off,
            SphereRadius = BitConverter.ToSingle(d1, off + 0x14),
            BoxMax = BufferUtil.ReadVector3(d1, off + 0x20),
            Margin = BitConverter.ToSingle(d1, off + 0x2C),
            BoxMin = BufferUtil.ReadVector3(d1, off + 0x30),
            BoxCenter = BufferUtil.ReadVector3(d1, off + 0x40),
            SphereCenter = BufferUtil.ReadVector3(d1, off + 0x50),
            Mass = BitConverter.ToSingle(d1, off + 0x6C),
        };

        if (bt == Gta6BoundType.ConvexEightCorners)
        {
            b.ConvexPlanes = ReadEightCornerPlanes(d1, off, b);
            if (b.ConvexPlanes == null)
                return null;
        }
        else if (bt == Gta6BoundType.Capsule && off + 0x80 <= d1.Length)
        {
            b.CapsuleRadius = BitConverter.ToSingle(d1, off + 0x74);
            b.CapsuleLength = BitConverter.ToSingle(d1, off + 0x78);
        }
        else if (bt == Gta6BoundType.Composite && off + 0xA8 <= d1.Length)
        {
            int bptr = ReadVirtPtr(d1, off + 0x70);
            int mptr = ReadVirtPtr(d1, off + 0x78);
            if (mptr < 0) mptr = ReadVirtPtr(d1, off + 0x80);
            int maxN = BufferUtil.ReadUshort(d1, off + 0x98);
            int numN = BufferUtil.ReadUshort(d1, off + 0x9A);
            int count = numN > 0 ? numN : maxN;
            if (bptr >= 0 && count > 0 && count <= 2048 && bptr + count * 8 <= d1.Length)
            {
                for (int i = 0; i < count; i++)
                {
                    int cp = ReadVirtPtr(d1, bptr + i * 8);
                    if (cp < 0) continue;
                    var child = DecodeAt(d1, cp, depth + 1, includeClothBounds);
                    if (child == null) continue;
                    if (mptr >= 0 && mptr + (i + 1) * 64 <= d1.Length)
                    {
                        var m = BufferUtil.ReadStruct<Matrix4x4>(d1, mptr + i * 64);
                        m.M14 = 0f; m.M24 = 0f; m.M34 = 0f; m.M44 = 1f;
                        child.Transform = m;
                    }
                    b.Children.Add(child);
                }
            }
        }

        return b;
    }

    public static Gta6DecodedBound DecodeBounds(byte[] d1, bool includeClothBounds = false)
    {
        if (d1 == null || d1.Length < 0x70) return null;

        // 1) Direct standalone phBound at offset 0
        if (IsValidBoundHeader(d1, 0, includeClothBounds))
            return DecodeAt(d1, 0, 0, includeClothBounds);

        // 2) Fragment (#ft): d1+0x10 -> fragPhysicsLODGroup -> +0x20 -> phBoundComposite
        int physGrp = ReadVirtPtr(d1, 0x10);
        if (physGrp >= 0)
        {
            foreach (int cand in new[] { 0x20, 0x18, 0x28 })
            {
                int bp = ReadVirtPtr(d1, physGrp + cand);
                if (bp >= 0 && IsValidBoundHeader(d1, bp, includeClothBounds))
                    return DecodeAt(d1, bp, 0, includeClothBounds);
            }
        }

        // 3) Fallback scan for phBoundComposite inside d1
        for (int off = 0; off <= d1.Length - 0xB0; off += 16)
        {
            if (d1[off + 0x10] == (byte)Gta6BoundType.Composite && IsValidBoundHeader(d1, off, includeClothBounds))
            {
                var b = DecodeAt(d1, off, 0, includeClothBounds);
                if (b != null && b.Children.Count > 0) return b;
            }
        }

        return null;
    }
}
