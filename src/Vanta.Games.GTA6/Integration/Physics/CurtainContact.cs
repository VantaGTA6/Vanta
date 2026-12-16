#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Vanta.Games.GTA6.Integration.Map;
using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6.Integration.Physics;

internal readonly record struct CurtainCollider(Vector3 Min, Vector3 Max, bool Cylinder,
    Matrix4x4 LocalToCloth, Matrix4x4 ClothToLocal, Plane[]? Planes = null, float Margin = 0f)
{
    internal bool Project(ref Vector3 position)
    {
        var p = Vector3.Transform(position, ClothToLocal);
        if (p.X <= Min.X || p.Y <= Min.Y || p.Z <= Min.Z || p.X >= Max.X || p.Y >= Max.Y || p.Z >= Max.Z)
            return false;

        var low = p - Min;
        var high = Max - p;
        float y = low.Y < high.Y ? Min.Y : Max.Y;
        if (Planes is { } planes)
        {
            float nearest = float.NegativeInfinity;
            Vector3 normal = Vector3.Zero;
            foreach (var plane in planes)
            {
                float distance = Plane.DotCoordinate(plane, p) - Margin;
                if (distance >= 0f)
                    return false;
                if (distance > nearest)
                {
                    nearest = distance;
                    normal = plane.Normal;
                }
            }
            p -= nearest * normal;
        }
        else if (Cylinder)
        {
            var radial = new Vector2(p.X, p.Z) - new Vector2(Min.X + Max.X, Min.Z + Max.Z) * 0.5f;
            float radius = (Max.X - Min.X) * 0.5f;
            float length = radial.Length();
            if (length >= radius)
                return false;
            if (MathF.Min(low.Y, high.Y) < radius - length)
                p.Y = y;
            else
            {
                var correction = length > 1e-8f ? radial * ((radius - length) / length) : new Vector2(radius, 0f);
                p.X += correction.X;
                p.Z += correction.Y;
            }
        }
        else
        {
            var near = Vector3.Min(low, high);
            if (near.X <= near.Y && near.X <= near.Z)
                p.X = low.X < high.X ? Min.X : Max.X;
            else if (near.Y <= near.Z)
                p.Y = y;
            else
                p.Z = low.Z < high.Z ? Min.Z : Max.Z;
        }

        position = Vector3.Transform(p, LocalToCloth);
        return true;
    }
}

internal static class CurtainContact
{
    // Retain the best pass for overlapping volumes, where a projection can enter a neighbour.
    internal static Vector3 ProjectSurfaceVertex(Vector3 rest, Vector3 moved, ReadOnlySpan<CurtainCollider> colliders)
    {
        var best = moved;
        float bestDepth = Depth(rest, moved, colliders);
        if (bestDepth <= 1e-10f)
            return moved;

        for (int pass = 0; pass < 6; pass++)
        {
            foreach (var collider in colliders)
            {
                var projected = moved;
                if (!collider.Project(ref projected))
                    continue;
                var original = rest;
                collider.Project(ref original);
                if (Vector3.DistanceSquared(moved, projected) > Vector3.DistanceSquared(rest, original) + 1e-10f)
                    moved = projected;
            }

            float depth = Depth(rest, moved, colliders);
            if (depth < bestDepth)
            {
                best = moved;
                bestDepth = depth;
            }
            if (depth <= 1e-10f)
                break;
        }
        return best;

        static float Depth(Vector3 original, Vector3 point, ReadOnlySpan<CurtainCollider> shapes)
        {
            float depth = 0f;
            foreach (var collider in shapes)
            {
                var projected = point;
                if (!collider.Project(ref projected))
                    continue;
                var restProjection = original;
                collider.Project(ref restProjection);
                depth += MathF.Max(0f, Vector3.DistanceSquared(point, projected) -
                    Vector3.DistanceSquared(original, restProjection));
            }
            return depth;
        }
    }

    internal const string InteriorId = "levels.rpf@1a9601010";

    private static readonly Dictionary<string, long> PropOffsets = new(StringComparer.Ordinal)
    {
        ["levels.rpf@1035928010"] = 0x1035928010,
        ["levels.rpf@1075ce7010"] = 0x1075ce7010,
        ["levels.rpf@1075e28010"] = 0x1075e28010,
        ["levels.rpf@1075e3e010"] = 0x1075e3e010,
    };

    internal static CurtainCollider[] Load(string folder, MapFile interior, string modelId, bool includeConvex = true)
    {
        if (interior.Id != InteriorId)
            throw new ArgumentException("Expected the bowling alley interior.", nameof(interior));
        var placement = interior.Entities.Single(e => e.ModelId == modelId);
        if (!Matrix4x4.Invert(Transform(placement), out var toCurtain))
            throw new InvalidDataException("The curtain placement is not invertible.");

        var levels = new Rpf9File(Path.Combine(folder, "levels.rpf"), "levels.rpf") { IsConsoleTiled = true };
        levels.ReadStructure();
        var models = new Dictionary<long, Gta6DecodedBound>();
        var result = new List<CurtainCollider>();
        foreach (var prop in interior.Entities)
        {
            if (!prop.Render || prop.RoomHash != placement.RoomHash || !string.IsNullOrEmpty(prop.EntitySetHash) ||
                prop.ModelId is not { } id || !PropOffsets.TryGetValue(id, out long offset) ||
                Vector3.DistanceSquared(prop.Position, placement.Position) > 64f)
                continue;
            if (!models.TryGetValue(offset, out var bounds))
            {
                var (sys, _) = levels.LoadResourceSegments(offset);
                bounds = Gta6BoundsDecoder.DecodeBounds(sys, includeClothBounds: true);
                if (bounds is null)
                    continue;
                models.Add(offset, bounds);
            }
            Add(bounds, Transform(prop) * toCurtain);
        }
        return result.ToArray();

        void Add(Gta6DecodedBound bound, Matrix4x4 parent)
        {
            var transform = bound.Transform * parent;
            if (bound.Type == Gta6BoundType.Composite)
            {
                foreach (var child in bound.Children)
                    Add(child, transform);
                return;
            }
            bool cylinder = bound.Type == Gta6BoundType.CylinderPrimitive;
            var planes = includeConvex ? bound.ConvexPlanes : null;
            if ((!cylinder && planes == null && bound.Type != Gta6BoundType.Box) || !Matrix4x4.Invert(transform, out var inverse))
                return;
            var margin = new Vector3(bound.Margin);
            result.Add(new CurtainCollider(bound.BoxMin - margin, bound.BoxMax + margin, cylinder, transform, inverse, planes, bound.Margin));
        }
    }

    private static Matrix4x4 Transform(MapEntity e) => Matrix4x4.CreateScale(e.ScaleXY, e.ScaleXY, e.ScaleZ) *
        Matrix4x4.CreateFromQuaternion(Quaternion.Normalize(e.RotationWorld)) * Matrix4x4.CreateTranslation(e.Position);
}
