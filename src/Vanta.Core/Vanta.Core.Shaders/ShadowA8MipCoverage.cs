using System;
using System.Collections.Generic;
using Vanta.Core.Engine;

namespace Vanta.Core.Shaders;

/// <summary>Diagnostic-only copy of the verified RGBA alpha mask. Never edit the source.
/// Retain level zero and every RGB byte; only increase alpha in deficient authored mips.
/// The quantile is an integer-texel coverage target, not a claim about filtered GPU coverage.</summary>
public static class ShadowA8MipCoverage
{
    public static bool TryCreate(Texture source, out Texture copy, out string report)
    {
        copy = null; report = "unsupported";
        if (source?.Name != "0xC7645DF8D09CC7C9" || source.Depth != 1 || source.IsCube ||
            source.AutoGenMips || source.Width != 128 || source.Height != 128 ||
            source.MipLevels < 2 || source.MipLevels > 8 || source.Data == null ||
            source.Format is not (TextureFormat.A8R8G8B8 or TextureFormat.A8B8G8R8)) return false;
        int expected = 0;
        for (int m = 0; m < source.MipLevels; m++)
            expected = checked(expected + Math.Max(1, source.Width >> m) * Math.Max(1, source.Height >> m) * 4);
        if (source.Data.Length != expected) return false;
        byte[] bytes = (byte[])source.Data.Clone();
        const int threshold = 64;
        int baseCount = source.Width * source.Height, basePass = 0;
        for (int i = 0; i < baseCount; i++) if (bytes[i*4+3] >= threshold) basePass++;
        if (basePass == 0 || basePass == baseCount) return false;
        var rows = new List<string>();
        int offset = 0;
        for (int m = 0; m < source.MipLevels; m++)
        {
            int count = Math.Max(1, source.Width >> m) * Math.Max(1, source.Height >> m);
            int before = 0;
            var histogram = new int[256];
            for (int i = 0; i < count; i++) { byte a = bytes[offset+i*4+3]; histogram[a]++; if(a >= threshold) before++; }
            int target = (int)Math.Round((double)basePass * count / baseCount, MidpointRounding.AwayFromZero);
            double scale = 1;
            if (m > 0 && before < target)
            {
                int accum = 0, quantile = 255;
                for (; quantile > 0; quantile--) { accum += histogram[quantile]; if (accum >= target) break; }
                if (quantile > 0) scale = Math.Clamp((double)threshold / quantile, 1, 4);
            }
            int after = 0;
            for (int i = 0; i < count; i++)
            {
                int ix = offset+i*4+3;
                bytes[ix] = (byte)Math.Min(255, Math.Max(bytes[ix], (int)Math.Ceiling(bytes[ix]*scale)));
                if(bytes[ix] >= threshold) after++;
            }
            rows.Add($"m{m}:{before}/{count}->{after}/{count},target={target},scale={scale:F4}");
            offset += count*4;
        }
        copy = new Texture { Name=source.Name+"-shadow-mip-coverage", Width=source.Width, Height=source.Height,
            Depth=1, Format=source.Format, MipLevels=source.MipLevels, Stride=source.Stride,
            Data=bytes, Sampler=source.Sampler, AutoGenMips=false };
        report = string.Join(";", rows);
        return true;
    }
}
