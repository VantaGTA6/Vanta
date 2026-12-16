using System;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

// Tests the actual mip-zero pixel decoder, not merely presence of a DDS header.
public static class TextureInspectionValidation
{
    public sealed record Result(string State, string Detail);

    public static string DescribeFormat(MaterialInspectionRow row, Texture tex)
    {
        var actual = TextureFormats.GetDXGIFormat(tex.Format);
        if (row?.SourceDxgiFormat is not uint source) return $"Decoded DXGI {(int)actual} ({actual})";
        var original = (SharpDX.DXGI.Format)source;
        if (source == (uint)actual) return $"DXGI {source} ({original}) preserved";
        bool srgbLost = original.ToString().EndsWith("_SRgb", StringComparison.Ordinal)
            && !actual.ToString().EndsWith("_SRgb", StringComparison.Ordinal);
        return $"Source DXGI {source} ({original}) -> decoded DXGI {(int)actual} ({actual})"
            + (srgbLost ? "; sRGB flag removed (render gamma not verified)" : "; format changed");
    }
    public static Result Check(MaterialInspectionRow row)
    {
        if (row?.LoadTexture == null) return new("Unavailable", row?.Status ?? "");
        try
        {
            var tex = row.LoadTexture();
            if (tex?.Data == null || tex.Data.Length == 0)
                return new("Load failed", "No texture payload");
            if (tex.Width == 0 || tex.Height == 0 || tex.MipLevels == 0 || tex.Depth == 0)
                return new("Invalid metadata", "Zero dimension, mip count or depth");
            long pixels = (long)tex.Width * tex.Height;
            if (pixels > 16_777_216)
                return new("Not checked", "Mip zero exceeds the 16 megapixel inspection limit");
            var rgba = DDSIO.GetPixels(tex, 0, 0);
            if (rgba == null || rgba.LongLength != pixels * 4)
                return new("Pixel decode failed", "No complete 32-bit pixel buffer");
            return new("Mip 0 decoded", $"{tex.Width} x {tex.Height}; slice 0; {DescribeFormat(row, tex)}");
        }
        catch (Exception ex)
        {
            return new("Decode error", $"{ex.GetType().Name}: {ex.Message}");
        }
    }
}
