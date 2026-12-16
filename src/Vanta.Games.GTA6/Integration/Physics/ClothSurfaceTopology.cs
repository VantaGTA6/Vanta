#nullable enable
using System;
using Vanta.Games.GTA6.Integration.Ped;

namespace Vanta.Games.GTA6.Integration.Physics;

internal readonly record struct ClothQuad(ushort A, ushort B, ushort C, ushort D);

internal static class ClothSurfaceTopology
{
    internal static ClothQuad[]? Read(PedResource resource, int setIndex, int particleCount)
    {
        const int quadStride = 4 * sizeof(ushort);
        int header = setIndex switch { 0 => 0x260, 1 => 0x500, _ => -1 };
        if (header < 0 || particleCount <= 0)
            return null;
        uint indexCount = resource.U32(header);
        if (indexCount == 0 || indexCount % 4 != 0 || indexCount != resource.U32(header + 4) ||
            resource.SysOff(resource.U64(header + 8)) is not int offset ||
            (long)offset + sizeof(ushort) * (long)indexCount > resource.Sys.Length)
            return null;
        var result = new ClothQuad[indexCount / 4];
        for (int i = 0; i < result.Length; i++)
        {
            int start = offset + i * quadStride;
            ushort a = resource.U16(start);
            ushort b = resource.U16(start + 2);
            ushort c = resource.U16(start + 4);
            ushort d = resource.U16(start + 6);
            if (a >= particleCount || b >= particleCount || c >= particleCount || d >= particleCount ||
                a == b || a == c || a == d || b == c || b == d || c == d)
                return null;
            result[i] = new ClothQuad(a, b, c, d);
        }

        return result;
    }
}
