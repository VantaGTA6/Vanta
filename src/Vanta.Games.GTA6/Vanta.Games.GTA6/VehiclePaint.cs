#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.Integration.Vehicles;
using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6;

/// <summary>
/// Vehicle part colours. The two-layer vehicle materials (and the rim and tyre ones) bind the material palette (slot
/// <see cref="PaletteParam"/>: 128 x 256 colour bands, 8 array slices); a vertex's colour alpha is a part id, and the
/// vehicle's part set names a colour record per part id. A record with a colour of its own shows it; one without reads
/// its row of the palette slice its page names, at a position along the row (the layer detail texture's green, taken as
/// its mean). Parts of the body paint take the configuration's or the user's colour.
/// </summary>
public static class VehiclePaint
{
    public const uint PaletteParam = 0x19df25d7;
    /// <summary><c>lyr0diffusetex</c>: the layer detail map; its green is the position along a palette row.</summary>
    public const uint LayerDetailParam = 0x346394ea;
    public const int PaletteWidth = 128, PaletteRows = 256;
    /// <summary>How much of the pearl colour shows over the body paint.</summary>
    public const float PearlShare = 0.16f;

    /// <summary>The texture hash a shader binds in <paramref name="param"/>, or 0.</summary>
    public static ulong SamplerOf(Gta6DecodedDrawable d, int shader, uint param)
    {
        if (!d.ShaderRecords.TryGetValue(shader, out var rec) || rec?.ParamHashes == null) return 0;
        int slot = Array.IndexOf(rec.ParamHashes, param);
        return slot >= 0 && d.ShaderSamplers.TryGetValue(shader, out var s) && s.TryGetValue(slot, out var h) ? h : 0;
    }

    /// <summary>True when the geometry's material is coloured per part id (it binds the material palette).</summary>
    public static bool IsPartColoured(Gta6DecodedDrawable d, Gta6DecodedGeometry g) =>
        g.Colors0 != null && SamplerOf(d, g.ShaderIndex, PaletteParam) != 0;

    /// <summary>Every slice of the palette texture as RGBA rows (128 wide, 256 rows a slice), or null.</summary>
    public static byte[]? LoadPalette(IReadOnlyDictionary<ulong, Rpf9FileEntry>? byHash, ulong hash)
    {
        if (byHash == null || hash == 0 || !byHash.TryGetValue(hash, out var e) || e.Archive is not Rpf9File rpf) return null;
        int slices = Math.Max(1, e.TextureInfo?.Slices ?? 1);
        var outp = new List<byte>();
        for (int s = 0; s < slices; s++)
        {
            byte[]? dds = rpf.ExtractEtpfTextureWithMips(e, s);
            if (dds == null) break;
            try
            {
                var tex = DDSIO.GetTexture(dds);
                if (tex == null || tex.Width != PaletteWidth || tex.Height != PaletteRows) break;
                var bgra = DDSIO.GetPixels(tex, 0);
                if (bgra == null || bgra.Length != PaletteWidth * PaletteRows * 4) break;
                for (int i = 0; i < bgra.Length; i += 4) (bgra[i], bgra[i + 2]) = (bgra[i + 2], bgra[i]);
                outp.AddRange(bgra);
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IndexOutOfRangeException or NotSupportedException)
            {
                break;
            }
        }
        return outp.Count > 0 ? outp.ToArray() : null;
    }

    /// <summary>Mean green (0-1) of a texture's smallest mip of at least 8 pixels, or null.</summary>
    public static float? MeanGreen(Texture? t)
    {
        if (t is not { Depth: 1, IsCube: false } || t.Width < 32) return null;
        try
        {
            int mip = 0, w = t.Width;
            while (mip + 1 < t.MipLevels && w > 64) { mip++; w >>= 1; }
            var px = DDSIO.GetPixels(t, mip);
            if (px == null || px.Length < 4) return null;
            double sum = 0;
            for (int i = 1; i < px.Length; i += 4) sum += px[i];
            return (float)(sum / (px.Length / 4) / 255.0);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IndexOutOfRangeException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>The colour of a palette row at position <paramref name="u"/>: the mean of the 17 columns around it.</summary>
    public static (byte R, byte G, byte B) Ramp(byte[]? palette, int slice, int row, float u)
    {
        if (palette == null) return (128, 128, 128);
        int r = slice * PaletteRows + row;
        int c = (int)(Math.Clamp(u, 0f, 1f) * (PaletteWidth - 1) + 0.5f);
        int lo = Math.Max(0, c - 8), hi = Math.Min(PaletteWidth, c + 9);
        int s0 = 0, s1 = 0, s2 = 0;
        for (int x = lo; x < hi; x++)
        {
            int o = (r * PaletteWidth + x) * 4;
            if (o < 0 || o + 3 >= palette.Length) return (128, 128, 128);
            s0 += palette[o]; s1 += palette[o + 1]; s2 += palette[o + 2];
        }
        int n = hi - lo;
        return ((byte)(s0 / n), (byte)(s1 / n), (byte)(s2 / n));
    }

    /// <summary>A stored game colour (red in the low byte, linear) as 0xAARRGGBB sRGB for display.</summary>
    public static uint StoredToArgb(uint stored)
    {
        byte r = (byte)stored, g = (byte)(stored >> 8), b = (byte)(stored >> 16);
        return 0xff000000u | (uint)LinearToSrgb8(r) << 16 | (uint)LinearToSrgb8(g) << 8 | LinearToSrgb8(b);
    }

    static byte LinearToSrgb8(byte v)
    {
        float l = v / 255f;
        float s = l <= 0.0031308f ? 12.92f * l : 1.055f * MathF.Pow(l, 1 / 2.4f) - 0.055f;
        return (byte)Math.Clamp((int)(s * 255 + 0.5f), 0, 255);
    }

    static (byte, byte, byte) Rgb(uint argb) => ((byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);

    static (byte, byte, byte) Mix((byte, byte, byte) a, (byte, byte, byte) b, float t) =>
        ((byte)(a.Item1 + (b.Item1 - a.Item1) * t), (byte)(a.Item2 + (b.Item2 - a.Item2) * t), (byte)(a.Item3 + (b.Item3 - a.Item3) * t));

    /// <summary>
    /// The 256-entry look (sRGB RGBA, alpha 255) of a vehicle: each part id's colour. <paramref name="bodyArgb"/> is the
    /// body paint (the user's or the configuration's, sRGB); null keeps the part set's own. For a rim
    /// (<paramref name="rim"/>) the painted parts take the wheel colour when one is chosen.
    /// </summary>
    public static Gta6EmbeddedTexture Look(VehicleSetup.PartLook[] looks, byte[]? palette, float u, VehiclePaintSettings paint, uint? bodyArgb, bool rim)
    {
        var rgba = new byte[256 * 4];
        for (int i = 0; i < 256; i++)
        {
            var p = looks[i];
            (byte, byte, byte) c;
            bool fromRow = p.Rgb == 0 && p.Row >= 0 && p.Page is >= 0 and < 8;
            c = fromRow ? Ramp(palette, p.Page, p.Row, u) : ((byte)p.Rgb, (byte)(p.Rgb >> 8), (byte)(p.Rgb >> 16));
            bool painted = p.Page != 3 && (p.IsPrimary || p.Page == 1);
            if (rim && paint.Wheel is { } w && painted) c = Rgb(w);
            else if (p.IsPrimary)
            {
                if (bodyArgb is { } b) c = Rgb(b);
                if (paint.Pearl is { } pe) c = Mix(c, Rgb(pe), PearlShare);
            }
            else if (painted && paint.Secondary is { } s) c = Rgb(s);
            rgba[i * 4] = c.Item1; rgba[i * 4 + 1] = c.Item2; rgba[i * 4 + 2] = c.Item3; rgba[i * 4 + 3] = 255;
        }
        return new Gta6EmbeddedTexture(0x5EA1C0105EA1C010UL, 256, 1, rgba);
    }
}
