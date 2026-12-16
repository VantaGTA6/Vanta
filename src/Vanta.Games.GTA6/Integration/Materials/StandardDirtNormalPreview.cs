using System;
using System.Runtime.CompilerServices;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;

namespace Vanta.Games.GTA6.Integration.Materials;

/// <summary>Opt-in RG normal candidate check, scoped to declared standard_dirt bumptex.
/// Content statistics support a preview, not proof of original swizzle or tangent sign.
/// Cached by decoded texture identity; source data is never changed.</summary>
public static class StandardDirtNormalPreview
{
    private sealed record Check(bool Accepted);
    private static readonly ConditionalWeakTable<Texture, Check> Cache = new();

    public static bool IsCandidate(Texture texture, uint sourceDxgi)
    {
        if (texture == null || texture.IsCube || texture.Depth != 1
            || texture.Width == 0 || texture.Height == 0 || texture.MipLevels == 0
            || texture.Data == null || texture.Data.Length == 0
            || !((sourceDxgi == 71 && texture.Format == TextureFormat.BC1)
                || (sourceDxgi == 98 && texture.Format == TextureFormat.BC7)))
            return false;
        return Cache.GetValue(texture, static t => new Check(CheckPixels(t))).Accepted;
    }

    private static bool CheckPixels(Texture texture)
    {
        try
        {
            // Bound the decoded pixel buffer and use a reasonably detailed mip.
            int mip=0, w=texture.Width, h=texture.Height;
            while ((w>256 || h>256) && mip+1<texture.MipLevels)
            {
                mip++; w=Math.Max(1,w/2); h=Math.Max(1,h/2);
            }
            if ((long)w*h>262144) return false;
            var pixels=DDSIO.GetPixels(texture,mip);
            return pixels != null && pixels.Length == w*h*4 && LooksLikeRg(pixels);
        }
        catch { return false; } // malformed inputs keep the previous renderer path
    }

    public static bool LooksLikeRg(ReadOnlySpan<byte> bgra)
    {
        if (bgra.Length==0 || bgra.Length%4!=0) return false;
        long sumR=0,sumG=0;
        int n=bgra.Length/4, outside=0, nonBlue=0, nonOpaque=0;
        for(int i=0;i<bgra.Length;i+=4)
        {
            int r=bgra[i+2],g=bgra[i+1];
            sumR+=r; sumG+=g;
            if(bgra[i]<245) nonBlue++;
            if(bgra[i+3]<245) nonOpaque++;
            double x=r/127.5-1,y=g/127.5-1;
            if(x*x+y*y>1.02) outside++;
        }
        // Heuristics derived from the audited examples, not format specifications.
        return nonBlue<=n*0.01 && nonOpaque<=n*0.01 && outside<=n*0.01
            && sumR/(double)n is >= 96 and <= 160 && sumG/(double)n is >= 96 and <= 160;
    }
}
