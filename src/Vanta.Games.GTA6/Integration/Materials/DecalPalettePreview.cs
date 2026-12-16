using System;
using Vanta.Core.Engine;

namespace Vanta.Games.GTA6.Integration.Materials;

/// <summary>
/// Converts the existing compact decal palette preview to a point-clamped, one-row
/// TintMap. Preserve the old RGB fallback (white for sentinel/out-of-range) and
/// leave coverage to the decal texture and the independent vertex fade.
/// </summary>
internal static class DecalPalettePreview
{
    internal static Texture Create(Gta6EmbeddedTexture palette)
    {
        if (palette is not { Width: > 0 and <= 256, Height: 1, Rgba: { } rgba }
            || rgba.Length != palette.Width * 4)
            throw new ArgumentException("Expected a decoded, compact RGBA palette.", nameof(palette));

        var bgra = new byte[256 * 4];
        Array.Fill(bgra, (byte)255);
        for (int i = 0; i < rgba.Length; i += 4)
        {
            // Match the previously baked sentinel fallback, not a new palette contract.
            if ((rgba[i] | rgba[i + 1] | rgba[i + 2]) == 0)
                continue;
            bgra[i] = rgba[i + 2];
            bgra[i + 1] = rgba[i + 1];
            bgra[i + 2] = rgba[i];
            // Palette alpha is not the authored decal/vertex opacity.
        }
        return Texture.Create($"decal_tint_{palette.Hash:X16}", 256, 1, TextureFormat.A8R8G8B8,
            bgra, genmips: false, TextureSamplerPreset.PointClamp);
    }
}
