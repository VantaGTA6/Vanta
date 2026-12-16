using System;
using Vanta.Core.Engine;

namespace Vanta.Core.Rendering;

/// <summary>A complete, slice-major D3D11 texture layout. No incomplete subresources
/// are passed to the native API or silently interpreted as shorter mip chains.</summary>
internal sealed class TextureUploadLayout
{
    internal readonly record struct Mip(int RowPitch, int SlicePitch);
    public Mip[] Mips { get; }
    public int Slices { get; }
    private TextureUploadLayout(Mip[] mips, int slices)
    {
        Mips = mips;
        Slices = slices;
    }

    public static TextureUploadLayout TryCreate(Texture texture, byte[] payload, out string state, out string detail)
    {
        state = "Invalid metadata";
        detail = "Invalid dimensions, slices or mip count";
        if (payload == null || payload.Length == 0)
        {
            state = "Load failed";
            detail = "No texture payload";
            return null;
        }
        int slices = texture.IsCube ? 6 : texture.Depth;
        // D3D11's maximum Texture2D dimension and array axis also bound allocation
        // of the mip and DataBox descriptors, even for an untrusted texture pack.
        if (texture.Width is 0 or > 16384 || texture.Height is 0 or > 16384
            || slices is 0 or > 2048 || texture.MipLevels is 0 or > 15
            || (texture.IsCube && texture.Width != texture.Height))
            return null;

        int maxMips = 1;
        for (int size = Math.Max(texture.Width, texture.Height); size > 1; size >>= 1) maxMips++;
        if (texture.MipLevels > maxMips)
        {
            detail = "Mip count exceeds texture dimensions";
            return null;
        }

        var mips = new Mip[texture.MipLevels];
        long bytesPerSlice = 0;
        try
        {
            var format = TextureFormats.GetDXGIFormat(texture.Format);
            for (int mip = 0; mip < mips.Length; mip++)
            {
                TextureFormats.ComputePitch(format,
                    Math.Max(1, texture.Width >> mip), Math.Max(1, texture.Height >> mip),
                    out int rowPitch, out int slicePitch, 0);
                if (rowPitch <= 0 || slicePitch <= 0)
                {
                    detail = "Invalid texture pitch";
                    return null;
                }
                mips[mip] = new Mip(rowPitch, slicePitch);
                bytesPerSlice += slicePitch;
            }
        }
        catch (Exception ex) when (ex is OverflowException or ArgumentException or NotSupportedException)
        {
            detail = "Invalid texture pitch: " + ex.Message;
            return null;
        }

        long required = bytesPerSlice * slices;
        if (required > payload.LongLength)
        {
            state = "Incomplete payload";
            detail = $"Expected at least {required} bytes; got {payload.LongLength}";
            return null;
        }

        state = null;
        detail = null;
        return new TextureUploadLayout(mips, slices);
    }
}
