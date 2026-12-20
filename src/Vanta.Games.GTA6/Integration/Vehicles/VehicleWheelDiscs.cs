#nullable enable
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Vanta.Games.GTA6.Integration.Vehicles;

/// <summary>A wheel's collision disc: centre in model space (RAGE Z-up, on the wheel bone's pivot), outer radius, half width.</summary>
public readonly record struct WheelDisc(Vector3 Centre, float Radius, float HalfWidth);

/// <summary>
/// Wheel collision discs of a vehicle fragment. Ported from SixNG (GPL-3.0) sixng-core/src/bounds.rs <c>wheel_discs</c>:
/// the fragment's physics is an embedded composite bound (type 6, not at the root); each wheel is a child of type 8, a disc
/// on the X axis: +0x14 radius, +0x2C margin = half the width, bbox max = (margin, radius, radius). The child's transform
/// (translation at +48 of its 4x4) puts it on the wheel bone's pivot. A second, thinner disc per wheel is the brake disc.
/// </summary>
public static class VehicleWheelDiscs
{
    const ulong VirtBase = 0x50000000UL;

    static int VPtr(ReadOnlySpan<byte> d, ulong q) => q >= VirtBase && q < VirtBase + (ulong)d.Length ? (int)(q - VirtBase) : -1;
    static float F(ReadOnlySpan<byte> d, int o) => BinaryPrimitives.ReadSingleLittleEndian(d.Slice(o, 4));

    public static List<WheelDisc> Scan(ReadOnlySpan<byte> sys)
    {
        var outList = new List<WheelDisc>();
        int n = sys.Length;
        for (int at = 0; at + 0xA0 <= n; at += 16)
        {
            if (sys[at + 0x10] != 6) continue;
            int count = BinaryPrimitives.ReadUInt16LittleEndian(sys.Slice(at + 0x98, 2));
            if (count < 1 || count > 1024 || BinaryPrimitives.ReadUInt16LittleEndian(sys.Slice(at + 0x9A, 2)) != count) continue;
            int kp = VPtr(sys, BinaryPrimitives.ReadUInt64LittleEndian(sys.Slice(at + 0x70, 8)));
            int tp = VPtr(sys, BinaryPrimitives.ReadUInt64LittleEndian(sys.Slice(at + 0x78, 8)));
            if (kp < 0 || tp < 0 || kp + 8 * count > n || tp + 64 * count > n) continue;
            for (int i = 0; i < count; i++)
            {
                int k = VPtr(sys, BinaryPrimitives.ReadUInt64LittleEndian(sys.Slice(kp + 8 * i, 8)));
                if (k < 0 || k + 0x50 > n || sys[k + 0x10] != 8) continue;
                float radius = F(sys, k + 0x14), margin = F(sys, k + 0x2C);
                var mx = new Vector3(F(sys, k + 0x20), F(sys, k + 0x24), F(sys, k + 0x28));
                bool disc = radius > 0.03f && radius < 5f && margin > 0f && MathF.Abs(mx.X - margin) < 2e-3f
                    && MathF.Abs(mx.Y - radius) < 2e-3f && MathF.Abs(mx.Z - radius) < 2e-3f;
                if (!disc) continue;
                var c = new Vector3(F(sys, tp + 64 * i + 48), F(sys, tp + 64 * i + 52), F(sys, tp + 64 * i + 56));
                if (float.IsFinite(c.X) && float.IsFinite(c.Y) && float.IsFinite(c.Z) && MathF.Abs(c.X) < 100 && MathF.Abs(c.Y) < 100 && MathF.Abs(c.Z) < 100)
                    outList.Add(new WheelDisc(c, radius, margin));
            }
            if (outList.Count > 0) break;
        }
        return outList;
    }

    /// <summary>The wheel's disc at a wheel bone's pivot: the largest disc on its axle line (SixNG vehexport tolerances).</summary>
    public static WheelDisc? ForPivot(IReadOnlyList<WheelDisc> discs, Vector3 pivot) =>
        discs.Where(d => MathF.Abs(d.Centre.X - pivot.X) < 0.15f && MathF.Abs(d.Centre.Y - pivot.Y) < 0.03f && MathF.Abs(d.Centre.Z - pivot.Z) < 0.03f)
             .OrderByDescending(d => d.Radius).Cast<WheelDisc?>().FirstOrDefault();
}
