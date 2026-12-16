using System;
using System.Collections.Generic;
using System.Linq;
using Vanta.Core.Engine;

namespace Vanta.Core.Shaders;

/// <summary>Opt-in reconstruction for the verified shadow proxy. Area of the
/// source level-zero mask supplies the spatial ranking at deficient mips.
/// Original alpha is a lower bound; only the missing number of texels may
/// cross the cutout threshold. Equal areas are resolved by source alpha,
/// then index, deterministically. This is not native asset reconstruction.</summary>
public static class ShadowA8MipReconstruction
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
        const int threshold = 64;
        int baseCount = source.Width * source.Height, basePass = 0;
        for (int i = 0; i < baseCount; i++) if (source.Data[i*4+3] >= threshold) basePass++;
        if (basePass == 0 || basePass == baseCount) return false;
        var bytes = (byte[])source.Data.Clone();
        var rows = new List<string>();
        int offset = 0;
        for (int m = 0; m < source.MipLevels; m++)
        {
            int w = Math.Max(1, source.Width >> m), h = Math.Max(1, source.Height >> m), count=w*h;
            int before = Enumerable.Range(0,count).Count(i => bytes[offset+i*4+3]>=threshold);
            int target = (int)Math.Round((double)basePass*count/baseCount, MidpointRounding.AwayFromZero);
            if (m>0 && before<target)
            {
                var area = new double[count];
                for(int i=0;i<count;i++)
                {
                    int x=i%w,y=i/w,covered=0,total=0;
                    for(int sy=y*source.Height/h;sy<(y+1)*source.Height/h;sy++)
                    for(int sx=x*source.Width/w;sx<(x+1)*source.Width/w;sx++)
                    {total++; if(source.Data[(sy*source.Width+sx)*4+3]>=threshold)covered++;}
                    area[i]=(double)covered/total;
                }
                var chosen = Enumerable.Range(0,count)
                    .Where(i=>bytes[offset+i*4+3]<threshold && area[i]>0)
                    .OrderByDescending(i=>area[i]).ThenByDescending(i=>bytes[offset+i*4+3]).ThenBy(i=>i)
                    .Take(target-before).ToHashSet();
                // Retain filtered detail but avoid blanket amplification of the authored mask.
                // Area determines the intensity. Non-selected pixels stay below cutoff;
                // already passing authored pixels are never changed.
                for(int i=0;i<count;i++)
                {
                    int k=offset+i*4+3;
                    if(bytes[k]>=threshold)continue;
                    int proposed=(int)Math.Round(area[i]*255,MidpointRounding.AwayFromZero);
                    if(chosen.Contains(i)) proposed=Math.Clamp(proposed,threshold,255);
                    else proposed=Math.Min(proposed,threshold-1);
                    bytes[k]=(byte)Math.Max(bytes[k],proposed);
                }
            }
            int after=Enumerable.Range(0,count).Count(i=>bytes[offset+i*4+3]>=threshold);
            rows.Add($"m{m}:{before}/{count}->{after}/{count},target={target}");
            offset+=count*4;
        }
        copy=new Texture { Name=source.Name+"-shadow-mip-reconstruct",Width=source.Width,Height=source.Height,
            Depth=1,Format=source.Format,MipLevels=source.MipLevels,Stride=source.Stride,Data=bytes,Sampler=source.Sampler,AutoGenMips=false };
        report=string.Join(";",rows);
        return true;
    }
}
