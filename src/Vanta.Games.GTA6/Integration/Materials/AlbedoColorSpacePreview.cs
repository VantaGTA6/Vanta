using Vanta.Core.Engine;

namespace Vanta.Games.GTA6.Integration.Materials;

/// <summary>
/// Opt-in preview of the authored sRGB resource view. Does not change the DDS
/// decoder, stored pixels, or the colour-space policy for any other texture role.
/// </summary>
public static class AlbedoColorSpacePreview
{
    /// <summary>The size of the texture in the game, or of one of its mips: it may have been read without the larger ones.</summary>
    static bool IsMipSize(int width, int height, EtpfTextureInfo info)
    {
        for (int mip = 0; info.Width >> mip >= width; mip++)
            if (info.Width >> mip == width && info.Height >> mip == height) return true;
        return false;
    }

    public static Texture RestoreSrgb(Texture source, EtpfTextureInfo info)
    {
        if (source is not { IsCube: false, Depth: 1, SourceView: null, AutoGenMips: false,
            Width: > 0, Height: > 0, MipLevels: > 0, Data.Length: > 0 }
            || info == null || info.Slices != 1 || !IsMipSize(source.Width, source.Height, info))
            return source;

        var target = (source.Format, info.DxgiFormat) switch
        {
            (TextureFormat.BC1, 72u) => TextureFormat.BC1SRGB,
            (TextureFormat.BC2, 75u) => TextureFormat.BC2SRGB,
            (TextureFormat.BC3, 78u) => TextureFormat.BC3SRGB,
            (TextureFormat.BC7, 99u) => TextureFormat.BC7SRGB,
            (TextureFormat.A8B8G8R8, 29u) => TextureFormat.A8B8G8R8SRGB,
            (TextureFormat.A8R8G8B8, 91u) => TextureFormat.A8R8G8B8SRGB,
            _ => source.Format
        };
        if (target == source.Format) return source;

        // A separate resource identity prevents data/normal consumers of the same
        // decoded texture from inheriting the experimental SRGB format.
        return new Texture
        {
            Name = source.Name + " [sRGB preview]", Format = target,
            Width = source.Width, Height = source.Height, Depth = source.Depth,
            Stride = source.Stride, MipLevels = source.MipLevels,
            Data = source.Data, Sampler = source.Sampler,
            ImmediateLoad = source.ImmediateLoad
        };
    }
}
