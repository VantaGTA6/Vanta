#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.Integration.Ped;
using Vanta.Games.GTA6.Integration.Vehicles;

namespace Vanta.Games.GTA6;

/// <summary>
/// Licence plates. The plate models bind a placeholder texture; the game swaps in the chosen plate's background and
/// writes the text with the plate's signed-distance font, in the cells of the plate layout's box. This composes the same
/// picture on the CPU: background albedo (and normal) with the glyphs blended in.
/// </summary>
public static class VehiclePlate
{
    /// <summary>The white default texture plate materials bind in diffuse/layer slots (body, rim and tyre materials bind it too).</summary>
    public const ulong Placeholder = 0x5d7a3a87cc19967dUL;
    /// <summary>The effect of a plate's face; plate mounts and frames use the ordinary vehicle ones.</summary>
    public const uint FaceEffect = 0x0b11a70e;

    /// <summary>True for the face of a plate model: the only material the chosen plate goes on.</summary>
    public static bool IsFace(Gta6DecodedDrawable d, Gta6DecodedGeometry g) =>
        d.ShaderRecords.TryGetValue(g.ShaderIndex, out var rec) && rec?.EffectHash == FaceEffect;
    public const uint Showcase = 0x333e05a7, Default = 0xe4df46d5;

    static readonly Dictionary<uint, string> Labels = new()
    {
        [0x333e05a7] = "Leonida - Goodtime State (Oranges)",
        [0xe4df46d5] = "Leonida 1975 Classic (Default)",
        [0x914141a8] = "Largemouth Bass",
        [0x8313a54d] = "Flamingo",
        [0x56b2c587] = "Gloriana - Dolphin",
        [0x67f1e805] = "Gloriana - Green Motto",
        [0x4a0d71e3] = "Novelty - Gas Saver",
    };

    /// <summary>The plates in display order: Oranges, Default, named ones, font plates, novelty (no font) plates.</summary>
    public static List<(VehPlate Plate, string Label)> Choices(VehicleMetaTables t)
    {
        string Label(VehPlate p) => Labels.TryGetValue(p.Name, out var l) ? l
            : Meta7a.LookupName(p.Name) is { } n ? n
            : p.FontSdf != 0 ? $"Plate {p.Name:x8}" : $"Novelty {p.Name:x8}";
        int Rank(VehPlate p) => p.Name == Showcase ? 0 : p.Name == Default ? 1
            : Labels.ContainsKey(p.Name) || Meta7a.LookupName(p.Name) != null ? 2 : p.FontSdf != 0 ? 3 : 4;
        return t.Plates.Values.Select(p => (p, Label(p))).OrderBy(x => Rank(x.p))
            .ThenBy(x => Rank(x.p) == 2 ? x.Item2 : "", StringComparer.Ordinal).ThenBy(x => x.p.Name).ToList();
    }

    /// <summary>Upper case, A-Z 0-9 and spaces only, at most <paramref name="n"/> characters, centred in n cells.</summary>
    public static string FormatText(string text, int n)
    {
        var sb = new StringBuilder();
        foreach (char c in (text ?? "").ToUpperInvariant())
            sb.Append(c is >= 'A' and <= 'Z' or >= '0' and <= '9' or ' ' ? c : ' ');
        var s = sb.ToString();
        if (s.Length >= n) return s[..n];
        int left = (n - s.Length) / 2;
        return new string(' ', left) + s + new string(' ', n - s.Length - left);
    }

    /// <summary>A text the plate's character format allows, from a seed (the game's own sample when none is typed).</summary>
    public static string SampleText(int[]? ranges, int n, uint seed)
    {
        if (ranges is not { Length: >= 2 }) return FormatText("VI  2026", n);
        uint state = unchecked(seed * 0x9e3779b9u ^ 0x85ebca6bu);
        uint Next() { state ^= state << 13; state ^= state >> 17; state ^= state << 5; return state; }
        var sb = new StringBuilder();
        for (int i = 0; i + 1 < ranges.Length && sb.Length < n; i += 2)
        {
            int lo = ranges[i], hi = ranges[i + 1];
            sb.Append((char)(lo >= hi ? lo : lo + (int)(Next() % (uint)(hi - lo + 1))));
        }
        return sb.ToString().PadRight(n);
    }

    public static uint Seed(string model, int config) => unchecked(NameHash.Joaat(model.ToLowerInvariant()) ^ (uint)config * 0x9e3779b9u);

    static float Lin(float c) => c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);
    static byte Srgb(float l) { l = Math.Clamp(l, 0, 1); return (byte)((l <= 0.0031308f ? 12.92f * l : 1.055f * MathF.Pow(l, 1 / 2.4f) - 0.055f) * 255 + 0.5f); }
    static float Smooth(float e0, float e1, float x)
    {
        if (MathF.Abs(e1 - e0) < 1e-6f) return x >= e1 ? 1 : 0;
        float t = Math.Clamp((x - e0) / (e1 - e0), 0, 1);
        return t * t * (3 - 2 * t);
    }

    /// <summary>Bilinear sample of channel <paramref name="ch"/> (RGBA picture), texel centres, clamped.</summary>
    static float Sample(byte[] p, int w, int h, float u, float v, int ch)
    {
        float x = u * w - 0.5f, y = v * h - 0.5f;
        int x0 = (int)MathF.Floor(x), y0 = (int)MathF.Floor(y);
        float fx = x - x0, fy = y - y0;
        float At(int xx, int yy) => p[(Math.Clamp(yy, 0, h - 1) * w + Math.Clamp(xx, 0, w - 1)) * 4 + ch] / 255f;
        return (At(x0, y0) * (1 - fx) + At(x0 + 1, y0) * fx) * (1 - fy) + (At(x0, y0 + 1) * (1 - fx) + At(x0 + 1, y0 + 1) * fx) * fy;
    }

    /// <summary>A picture as RGBA bytes with its size.</summary>
    public sealed record Picture(byte[] Rgba, int Width, int Height);

    /// <summary>
    /// The picture when it can serve as a tangent-space normal map: both red and green vary. (Two-channel BC5 maps that
    /// decode with one channel only are left out: the plate then keeps a flat normal.)
    /// </summary>
    public static Picture? UsableNormal(Picture? p)
    {
        if (p == null) return null;
        byte r0 = 255, r1 = 0, g0 = 255, g1 = 0;
        for (int i = 0; i + 3 < p.Rgba.Length; i += 4)
        {
            r0 = Math.Min(r0, p.Rgba[i]); r1 = Math.Max(r1, p.Rgba[i]);
            g0 = Math.Min(g0, p.Rgba[i + 1]); g1 = Math.Max(g1, p.Rgba[i + 1]);
        }
        return r1 > r0 && g1 > g0 ? p : null;
    }

    /// <summary>
    /// The plate picture: <paramref name="bg"/> (and <paramref name="bgNormal"/>, DirectX tangent space) with
    /// <paramref name="text"/> (already formatted to the layout's cells) written in the plate's font. Colours of the
    /// layout are 0xAARRGGBB sRGB. Returns (albedo, normal); normal is null when there is no background normal.
    /// </summary>
    public static (Picture Albedo, Picture? Normal) Compose(VehPlate p, VehPlateLayout? l, string text, Picture bg, Picture? bgNormal,
        Picture? sdf, Picture? fontNormal)
    {
        var albedo = (byte[])bg.Rgba.Clone();
        int w = bg.Width, h = bg.Height;
        byte[]? normal = bgNormal is { } bn && bn.Width == w && bn.Height == h ? (byte[])bn.Rgba.Clone() : null;
        if (sdf == null) return (new Picture(albedo, w, h), normal != null ? new Picture(normal, w, h) : null);

        float[] box = l?.Box is { Length: 4 } b ? b : new[] { 0.073f, 0.288f, 0.927f, 0.696f };
        int cols = l?.Cols ?? 8, rows = l?.Rows ?? 1;
        (float R, float G, float B) Col(uint argb) => (Lin(((argb >> 16) & 255) / 255f), Lin(((argb >> 8) & 255) / 255f), Lin((argb & 255) / 255f));
        var fg = l != null ? Col(l.Fg) : (0f, 0f, Lin(158 / 255f));
        var ol = l != null ? Col(l.Outline) : (1f, 1f, 1f);
        bool outline = l?.OutlineOn ?? false;
        float t0 = l?.Thresholds is { Length: >= 2 } th ? th[0] : 0, t1 = l?.Thresholds is { Length: >= 2 } th2 ? th2[1] : 0;

        int n = Math.Clamp(cols * rows, 1, 16);
        var glyphs = new int[n];
        for (int i = 0; i < n; i++)
        {
            char c = i < text.Length ? text[i] : ' ';
            glyphs[i] = c is >= '0' and <= '9' ? p.DigitStart + (c - '0') : c is >= 'A' and <= 'Z' ? p.LetterStart + (c - 'A') : p.BlankGlyph;
        }
        float minU = box[0], minV = box[1], bw = box[2] - box[0], bh = box[3] - box[1];
        if (bw <= 0 || bh <= 0) return (new Picture(albedo, w, h), normal != null ? new Picture(normal, w, h) : null);
        float gsu = 1f / 16, gsv = 1f / p.AtlasRows * 0.96f;
        float aa = Math.Clamp(1.5f / MathF.Max(bw * w / cols, 8), 0.012f, 0.06f);
        bool fn = fontNormal != null;

        for (int py = Math.Max(0, (int)MathF.Floor(minV * h)); py < Math.Min(h, (int)MathF.Ceiling(box[3] * h)); py++)
            for (int px = Math.Max(0, (int)MathF.Floor(minU * w)); px < Math.Min(w, (int)MathF.Ceiling(box[2] * w)); px++)
            {
                float u = (px + 0.5f) / w, v = (py + 0.5f) / h;
                float un = (u - minU) / bw, vn = (v - minV) / bh;
                if (un < 0 || un >= 1 || vn < 0 || vn >= 1) continue;
                int gc = Math.Min((int)(un * cols), cols - 1), gr = Math.Min((int)(vn * rows), rows - 1);
                float lu = un * cols - MathF.Floor(un * cols), lv = vn * rows - MathF.Floor(vn * rows);
                int k = gr * cols + gc;
                if (k >= n) continue;
                int idx = glyphs[k];
                if (idx < 0 || idx >= p.GlyphCount) continue;
                float gu = (idx % 16) / 16f + lu * gsu, gv = (idx / 16) / (float)p.AtlasRows + lv * gsv;
                float d = Sample(sdf.Rgba, sdf.Width, sdf.Height, gu, gv, 0);
                float mask; (float R, float G, float B) col;
                if (outline)
                {
                    float lo = MathF.Min(t0, t1), hi = MathF.Max(t0, t1);
                    mask = Smooth(lo - aa, lo + aa, d);
                    float fill = Smooth(hi - aa, hi + aa, d);
                    col = (ol.Item1 + (fg.Item1 - ol.Item1) * fill, ol.Item2 + (fg.Item2 - ol.Item2) * fill, ol.Item3 + (fg.Item3 - ol.Item3) * fill);
                }
                else { mask = Smooth(0.5f - aa, 0.5f + aa, d); col = fg; }
                if (mask <= 1e-4f) continue;
                int o = (py * w + px) * 4;
                albedo[o] = Srgb(Lin(albedo[o] / 255f) * (1 - mask) + col.R * mask);
                albedo[o + 1] = Srgb(Lin(albedo[o + 1] / 255f) * (1 - mask) + col.G * mask);
                albedo[o + 2] = Srgb(Lin(albedo[o + 2] / 255f) * (1 - mask) + col.B * mask);
                if (fn && normal != null)
                {
                    float fx = (Sample(fontNormal!.Rgba, fontNormal.Width, fontNormal.Height, gu, gv, 0) * 2 - 1) * mask;
                    float fy = (Sample(fontNormal.Rgba, fontNormal.Width, fontNormal.Height, gu, gv, 1) * 2 - 1) * mask;
                    float nx = Math.Clamp(normal[o] / 255f * 2 - 1 + fx, -0.98f, 0.98f), ny = Math.Clamp(normal[o + 1] / 255f * 2 - 1 + fy, -0.98f, 0.98f);
                    float nz = MathF.Sqrt(MathF.Max(0, 1 - nx * nx - ny * ny)), len = MathF.Sqrt(nx * nx + ny * ny + nz * nz);
                    normal[o] = (byte)((nx / len * 0.5f + 0.5f) * 255 + 0.5f);
                    normal[o + 1] = (byte)((ny / len * 0.5f + 0.5f) * 255 + 0.5f);
                    normal[o + 2] = (byte)((nz / len * 0.5f + 0.5f) * 255 + 0.5f);
                }
            }
        return (new Picture(albedo, w, h), normal != null ? new Picture(normal, w, h) : null);
    }
}
