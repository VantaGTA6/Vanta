using System;
using System.IO;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;

namespace Vanta.Games.GTA6.Export;

/// <summary>
/// DDS (any format Vanta decodes) -> PNG RGBA8, mip 0. Used by the Blender export:
/// glTF only takes PNG/JPEG images.
/// </summary>
public static class Gta6Png
{
    /// <summary>
    /// Decode mip 0 of <paramref name="tex"/> to straight RGBA8. BC5 (two-channel
    /// tangent-space normal) gets its Z rebuilt so the PNG is a usable normal map.
    /// </summary>
    public static byte[] ToRgba(Texture tex, out int width, out int height)
    {
        width = tex.Width;
        height = tex.Height;
        byte[] bgra = DDSIO.GetPixels(tex, 0);
        if (bgra == null || bgra.Length < width * height * 4)
            throw new InvalidDataException($"Texture {tex.Name}: could not decode mip 0 ({tex.Format}).");
        var rgba = new byte[width * height * 4];
        bool bc5 = tex.Format == TextureFormat.BC5;
        for (int i = 0; i < width * height; i++)
        {
            int o = i * 4;
            // DDSIO.GetPixels returns BGRA (System.Drawing order)
            byte r = bgra[o + 2], g = bgra[o + 1], b = bgra[o], a = bgra[o + 3];
            if (bc5)
            {
                float x = r / 127.5f - 1f, y = g / 127.5f - 1f;
                float z = MathF.Sqrt(MathF.Max(0f, 1f - x * x - y * y));
                b = (byte)Math.Clamp((int)MathF.Round((z + 1f) * 127.5f), 0, 255);
                a = 255;
            }
            rgba[o] = r; rgba[o + 1] = g; rgba[o + 2] = b; rgba[o + 3] = a;
        }
        return rgba;
    }

    public static byte[] FromTexture(Texture tex)
    {
        var rgba = ToRgba(tex, out int w, out int h);
        return Encode(rgba, w, h);
    }

    /// <summary>Encode straight RGBA8 rows (top to bottom) as an 8-bit RGBA PNG.</summary>
    public static byte[] Encode(byte[] rgba, int width, int height) => TexturePng.Encode(rgba, width, height);
}
