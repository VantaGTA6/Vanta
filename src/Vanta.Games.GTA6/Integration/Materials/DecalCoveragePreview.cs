using System;
using System.Buffers.Binary;
using Vanta.Core.Engine;

namespace Vanta.Games.GTA6.Integration.Materials;

/// <summary>Conservative evidence of binary color coverage in a linear 2D BC1 payload.
/// A selector of three is transparent only in three-color mode (endpoint0 &lt;= endpoint1).
/// Ignore padded texels and mip-only alpha, and do not infer coverage from incomplete data.</summary>
internal static class DecalCoveragePreview
{
    internal static bool HasMixedBc1Coverage(Texture texture)
    {
        if (texture is not { IsCube: false, Depth: 1, Data: { } data }
            || texture.Format is not (TextureFormat.BC1 or TextureFormat.BC1SRGB)
            || texture.Width is 0 or > 16384 || texture.Height is 0 or > 16384
            || texture.MipLevels == 0)
            return false;

        int maxMips = 1;
        for (int size = Math.Max(texture.Width, texture.Height); size > 1; size >>= 1) maxMips++;
        if (texture.MipLevels > maxMips) return false;
        long required = 0;
        for (int i = 0; i < texture.MipLevels; i++)
        {
            int blocksX = (Math.Max(1, texture.Width >> i) + 3) / 4;
            int blocksY = (Math.Max(1, texture.Height >> i) + 3) / 4;
            required += 8L * blocksX * blocksY;
        }
        if (data.LongLength < required) return false;

        bool hasOpaque = false, hasTransparent = false;
        int offset = 0;
        for (int by = 0; by < texture.Height; by += 4)
        for (int bx = 0; bx < texture.Width; bx += 4)
        {
            var block = data.AsSpan(offset, 8);
            offset += 8;
            if (BinaryPrimitives.ReadUInt16LittleEndian(block) > BinaryPrimitives.ReadUInt16LittleEndian(block[2..]))
            {
                hasOpaque = true; // all four selectors are opaque in four-color mode
            }
            else
            {
                uint selectors = BinaryPrimitives.ReadUInt32LittleEndian(block[4..]);
                int width = Math.Min(4, texture.Width - bx);
                int height = Math.Min(4, texture.Height - by);
                for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    if (((selectors >> (2 * (4 * y + x))) & 3u) == 3u) hasTransparent = true;
                    else hasOpaque = true;
                }
            }
            if (hasOpaque && hasTransparent) return true;
        }
        return false;
    }
}
