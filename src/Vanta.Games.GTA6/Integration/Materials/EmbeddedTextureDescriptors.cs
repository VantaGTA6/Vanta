using System;
using System.Buffers.Binary;
using System.Collections.Generic;

namespace Vanta.Games.GTA6.Integration.Materials;

// Metadata only: same structural checks as ReadEmbeddedTextures, without assuming a
// linear palette layout. A candidate is not proof that its pixels can be decoded.
public static class EmbeddedTextureDescriptors
{
    public sealed record Descriptor(ulong Hash, int Width, int Height, int Depth, uint DxgiFormat, int Mips, int GraphicsOffset);

    public static Dictionary<ulong, Descriptor> FindReferenced(ReadOnlySpan<byte> sys, int gfxLength, IReadOnlySet<ulong> wanted)
    {
        var result = new Dictionary<ulong, Descriptor>();
        if (wanted == null || wanted.Count == 0 || gfxLength <= 0) return result;
        for (int p = 0; p <= sys.Length - 0x48; p += 8)
        {
            if (BinaryPrimitives.ReadUInt16LittleEndian(sys[(p+0x0e)..]) != 8) continue;
            ulong ptr = BinaryPrimitives.ReadUInt64LittleEndian(sys[(p+0x18)..]);
            if (ptr >> 28 != 6) continue;
            int gfx = (int)(ptr & 0x0FFFFFFF);
            if (gfx >= gfxLength) continue;
            ulong record = BinaryPrimitives.ReadUInt64LittleEndian(sys[(p+0x30)..]);
            if (record >> 28 != 5) continue;
            int rec = (int)(record & 0x0FFFFFFF);
            if (rec > sys.Length - 16) continue;
            ulong hash = BinaryPrimitives.ReadUInt64LittleEndian(sys[(rec+8)..]);
            if (hash == 0 || !wanted.Contains(hash)) continue;
            int w = BinaryPrimitives.ReadUInt16LittleEndian(sys[(p+0x38)..]);
            int h = BinaryPrimitives.ReadUInt16LittleEndian(sys[(p+0x3a)..]);
            int depth = BinaryPrimitives.ReadUInt16LittleEndian(sys[(p+0x3c)..]);
            uint fmt = sys[p+0x3f];
            int mips = sys[p+0x42];
            if (w is < 1 or > 16384 || h is < 1 or > 16384 || depth is < 1 or > 256 ||
                fmt is < 1 or > 132 || mips is < 1 or > 15) continue;
            result.TryAdd(hash, new(hash,w,h,depth,fmt,mips,gfx));
        }
        return result;
    }
}
