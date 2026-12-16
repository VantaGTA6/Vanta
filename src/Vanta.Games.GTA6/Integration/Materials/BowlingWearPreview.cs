using System;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;

namespace Vanta.Games.GTA6.Integration.Materials;

// Experimental visual approximation for the verified bowling material only.
// Not the original standard_dirt formula. Keeps the authored palette as base tint.
public static class BowlingWearPreview
{
    public const ulong SecondaryHash = 0x5A9724764444D0D1UL;
    public const ulong PaletteHash = 0x3F5F4D96F56969B1UL;

    public static Texture TryCreate(Texture secondary)
    {
        if (secondary is not { Width:512, Height:512, Depth:1, IsCube:false, Format:TextureFormat.BC3, Data.Length:>0 })
            return null;
        try
        {
            var pixels = DDSIO.GetPixels(secondary,0,0);
            if (pixels?.Length != 512*512*4) return null;
            var result = new byte[pixels.Length];
            for(int i=0;i<result.Length;i+=4)
            {
                // Neutral multiplier, darkening by the measured grey wear texture and its alpha.
                // Channel average avoids assuming an original RGB channel contract.
                float grey=(pixels[i]+pixels[i+1]+pixels[i+2])/(3f*255f);
                float alpha=pixels[i+3]/255f;
                byte value=(byte)Math.Clamp((int)MathF.Round(255f*(1f-0.65f*alpha*(1f-grey))),0,255);
                result[i]=result[i+1]=result[i+2]=value;
                result[i+3]=255;
            }
            return Texture.Create("Experimental bowling wear multiplier",512,512,TextureFormat.A8R8G8B8,result,
                genmips:true,TextureSamplerPreset.AnisotropicWrap);
        }
        catch(Exception) { return null; }
    }
}
