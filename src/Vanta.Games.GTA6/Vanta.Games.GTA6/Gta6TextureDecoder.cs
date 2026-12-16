using System;
using System.Buffers.Binary;
using System.Numerics;

namespace Vanta.Games.GTA6;

public sealed class EtpfTextureInfo
{
    public ulong Hash64 { get; init; }
    public int Width { get; init; }
    public int Height { get; init; }
    /// <summary>Raw 4-bit mip field from ETPF d0 bits 28..31 (stored as mips - 1 except tileMode exceptions).</summary>
    public int MipCount { get; init; }
    /// <summary>True mip count after tileMode exceptions and FixMipCounts virtual-gap recovery.</summary>
    public int EffectiveMipCount { get; set; } = 1;
    public uint FormatCode { get; init; }
    public uint W1 { get; init; }
    public long VirtOffset { get; init; }
    /// <summary>Distance in RDS5 virtual space to the next distinct texture (0 if last); used lazily for FixMipCounts.</summary>
    public long VirtGap { get; set; }
    internal bool MipCountResolved { get; set; }
    public int Slices { get; init; } = 1;
    public int ResourceKind { get; init; } = 2;
    public long? CubeBase { get; init; }
    public uint TileMode => (W1 >> 24) & 0xFu;
    public uint DxgiFormat => (W1 >> 3) & 0x7Fu;
    public (long Offset, int CompressedLength, int CompMode)[] Chunks { get; init; } = Array.Empty<(long, int, int)>();
}

public readonly record struct Gta6TextureFormatInfo(uint DxgiFormat, int BlockBytes, string Kind, int BlockDim = 4);

public static class Gta6TextureDecoder
{
    public const uint DxgiBc1Unorm = 71u;
    public const uint DxgiBc2Unorm = 74u;
    public const uint DxgiBc3Unorm = 77u;
    public const uint DxgiBc4Unorm = 80u;
    public const uint DxgiBc5Unorm = 83u;
    public const uint DxgiBc6hUf16 = 95u;
    public const uint DxgiBc7Unorm = 98u;

    /// <summary>
    /// Computes initial mip count from ETPF d0 bits 28..31 and tileMode (SixNG ttpf.rs:TtpfTex::mips).
    /// </summary>
    public static int ComputeInitialMipCount(int width, int height, uint mipField, uint tileMode)
    {
        if (tileMode is >= 9u and <= 12u)
        {
            uint maxDim = (uint)Math.Max(1, Math.Max(width, height));
            int full = 32 - BitOperations.LeadingZeroCount(maxDim);
            int m = (int)(mipField + tileMode - 9u);
            return Math.Clamp(m, 1, Math.Max(1, full));
        }
        if (tileMode == 1u && mipField == 1u)
            return 1;
        return (int)mipField + 1;
    }

    public static Gta6TextureFormatInfo LookupFormat(uint formatCode, int rawLen, int width, int height)
    {
        // Decode exact DXGI format directly from bits 3..9 of ETPF d1 (SixNG ttpf.rs: (d1 >> 3) & 0x7F).
        // NOTE: 0x270/0x271/0x273 have dxgi=78 = BC3_UNORM_SRGB (NOT BC5 = 83!).
        uint dxgi = (formatCode >> 3) & 0x7Fu;
        switch (dxgi)
        {
            case 70u:
            case 71u:
            case 72u:
                return new Gta6TextureFormatInfo(DxgiBc1Unorm, 8, "BC1", 4);
            case 73u:
            case 74u:
            case 75u:
                return new Gta6TextureFormatInfo(DxgiBc2Unorm, 16, "BC2", 4);
            case 76u:
            case 77u:
            case 78u:
                return new Gta6TextureFormatInfo(DxgiBc3Unorm, 16, "BC3", 4);
            case 79u:
            case 80u:
            case 81u:
                return new Gta6TextureFormatInfo(DxgiBc4Unorm, 8, "BC4", 4);
            case 82u:
            case 83u:
            case 84u:
                return new Gta6TextureFormatInfo(DxgiBc5Unorm, 16, "BC5", 4);
            case 94u:
            case 95u:
            case 96u:
                return new Gta6TextureFormatInfo(DxgiBc6hUf16, 16, "BC6H", 4);
            case 97u:
            case 98u:
            case 99u:
                return new Gta6TextureFormatInfo(DxgiBc7Unorm, 16, "BC7", 4);
            case 27u:
            case 28u:
            case 29u:
            case 30u:
            case 31u:
            case 32u:
                return new Gta6TextureFormatInfo(28u, 4, "RGBA8", 1);
            case 87u:
            case 88u:
            case 90u:
            case 91u:
                return new Gta6TextureFormatInfo(87u, 4, "BGRA8", 1);
            case 60u:
            case 61u:
            case 62u:
            case 63u:
            case 64u:
                return new Gta6TextureFormatInfo(61u, 1, "R8", 1);
            case 65u:
                return new Gta6TextureFormatInfo(65u, 1, "A8", 1);
            case 48u:
            case 49u:
            case 50u:
            case 51u:
            case 52u:
                return new Gta6TextureFormatInfo(49u, 2, "RG8", 1);
            case 54u:
                return new Gta6TextureFormatInfo(54u, 2, "R16F", 1);
            case 53u:
            case 56u:
            case 57u:
                return new Gta6TextureFormatInfo(56u, 2, "R16", 1);
            case 10u:
                return new Gta6TextureFormatInfo(10u, 8, "RGBA16F", 1);
            case 11u:
                return new Gta6TextureFormatInfo(11u, 8, "RGBA16", 1);
            case 33u:
            case 34u:
                return new Gta6TextureFormatInfo(34u, 4, "RG16F", 1);
            case 39u:
            case 40u:
            case 41u:
                return new Gta6TextureFormatInfo(41u, 4, "R32F", 1);
            case 23u:
            case 24u:
            case 25u:
                return new Gta6TextureFormatInfo(24u, 4, "RGB10A2", 1);
        }

        int bw = Math.Max(1, (width + 3) / 4);
        int bh = Math.Max(1, (height + 3) / 4);
        if (rawLen == bw * bh * 8)
            return new Gta6TextureFormatInfo(DxgiBc1Unorm, 8, "BC1", 4);
        return new Gta6TextureFormatInfo(DxgiBc7Unorm, 16, "BC7", 4);
    }

    public static byte[] DecodeEtpfMip0ToDds(ReadOnlySpan<byte> mip0, EtpfTextureInfo info, bool isConsoleTiled = true)
    {
        var fmt = LookupFormat(info.FormatCode, mip0.Length, info.Width, info.Height);
        int bw = Math.Max(1, (info.Width + fmt.BlockDim - 1) / fmt.BlockDim);
        int bh = Math.Max(1, (info.Height + fmt.BlockDim - 1) / fmt.BlockDim);
        int expected = bw * bh * fmt.BlockBytes;
        if (mip0.Length < expected)
            return null;

        ReadOnlySpan<byte> linear;
        if (!isConsoleTiled)
        {
            linear = mip0.Slice(0, expected);
        }
        else
        {
            uint sw = Gta6Addrlib.SelectScarlettSwizzle(info.Width, info.Height, fmt.BlockBytes, info.TileMode, mip0.Length);
            byte[] detiled = Gta6Addrlib.Detile2D(mip0, info.Width, info.Height, fmt.BlockBytes, sw, blockTexels: fmt.BlockDim);
            if (detiled == null)
                return null;
            linear = detiled;
        }

        return BuildDdsForFormat(info.Width, info.Height, fmt, linear);
    }

    public static byte[] BuildDdsForFormat(int width, int height, Gta6TextureFormatInfo fmt, ReadOnlySpan<byte> linear)
    {
        // Expand A8_UNORM (DXGI 65) to RGBA8 (255, 255, 255, a) matching SixNG texture.rs:59;
        // D3D11 samples A8_UNORM as (0, 0, 0, a) which turns any accidental albedo binding pitch black.
        if (fmt.Kind == "A8")
        {
            var rgba = new byte[linear.Length * 4];
            for (int i = 0; i < linear.Length; i++)
            {
                int o = i * 4;
                rgba[o] = 255;
                rgba[o + 1] = 255;
                rgba[o + 2] = 255;
                rgba[o + 3] = linear[i];
            }
            return BuildDdsDx10(width, height, 28u, rgba, 1, 4);
        }

        return BuildDdsDx10(width, height, fmt.DxgiFormat, linear, fmt.BlockDim, fmt.BlockBytes);
    }

    public static byte[] BuildDdsForFormatWithMips(int width, int height, Gta6TextureFormatInfo fmt, System.Collections.Generic.IReadOnlyList<byte[]> mips)
    {
        if (mips == null || mips.Count == 0)
            return null;
        if (mips.Count == 1)
            return BuildDdsForFormat(width, height, fmt, mips[0]);

        if (fmt.Kind == "A8")
        {
            var expanded = new byte[mips.Count][];
            for (int m = 0; m < mips.Count; m++)
            {
                var src = mips[m];
                var rgba = new byte[src.Length * 4];
                for (int i = 0; i < src.Length; i++)
                {
                    int o = i * 4;
                    rgba[o] = 255;
                    rgba[o + 1] = 255;
                    rgba[o + 2] = 255;
                    rgba[o + 3] = src[i];
                }
                expanded[m] = rgba;
            }
            return BuildDdsDx10WithMips(width, height, 28u, expanded, 1, 4);
        }

        return BuildDdsDx10WithMips(width, height, fmt.DxgiFormat, mips, fmt.BlockDim, fmt.BlockBytes);
    }

    public static byte[] BuildDdsDx10WithMips(int width, int height, uint dxgiFormat, System.Collections.Generic.IReadOnlyList<byte[]> mips, int blockDim = 4, int elemBytes = 16)
    {
        if (mips == null || mips.Count == 0)
            return null;
        if (mips.Count == 1)
            return BuildDdsDx10(width, height, dxgiFormat, mips[0], blockDim, elemBytes);

        int totalLen = 0;
        for (int i = 0; i < mips.Count; i++)
            totalLen += mips[i].Length;

        var dds = new byte[148 + totalLen];
        Span<byte> hdr = dds.AsSpan(0, 148);
        hdr[0] = (byte)'D'; hdr[1] = (byte)'D'; hdr[2] = (byte)'S'; hdr[3] = (byte)' ';
        BinaryPrimitives.WriteUInt32LittleEndian(hdr.Slice(4, 4), 124u);
        uint sizeFlag = blockDim > 1 ? 0x80000u : 0x8u; // DDSD_LINEARSIZE for BCn, DDSD_PITCH for uncompressed
        uint pitchOrLinear = blockDim > 1 ? (uint)mips[0].Length : (uint)(width * elemBytes);
        BinaryPrimitives.WriteUInt32LittleEndian(hdr.Slice(8, 4), 0x1u | 0x2u | 0x4u | 0x1000u | 0x20000u | sizeFlag);
        BinaryPrimitives.WriteUInt32LittleEndian(hdr.Slice(12, 4), (uint)height);
        BinaryPrimitives.WriteUInt32LittleEndian(hdr.Slice(16, 4), (uint)width);
        BinaryPrimitives.WriteUInt32LittleEndian(hdr.Slice(20, 4), pitchOrLinear);
        BinaryPrimitives.WriteUInt32LittleEndian(hdr.Slice(28, 4), (uint)mips.Count);
        BinaryPrimitives.WriteUInt32LittleEndian(hdr.Slice(76, 4), 32u);
        BinaryPrimitives.WriteUInt32LittleEndian(hdr.Slice(80, 4), 4u);
        hdr[84] = (byte)'D'; hdr[85] = (byte)'X'; hdr[86] = (byte)'1'; hdr[87] = (byte)'0';
        BinaryPrimitives.WriteUInt32LittleEndian(hdr.Slice(108, 4), 0x401008u); // DDSCAPS_COMPLEX | DDSCAPS_MIPMAP | DDSCAPS_TEXTURE
        BinaryPrimitives.WriteUInt32LittleEndian(hdr.Slice(128, 4), dxgiFormat);
        BinaryPrimitives.WriteUInt32LittleEndian(hdr.Slice(132, 4), 3u);
        BinaryPrimitives.WriteUInt32LittleEndian(hdr.Slice(140, 4), 1u);

        int dstOff = 148;
        for (int i = 0; i < mips.Count; i++)
        {
            var src = mips[i];
            Buffer.BlockCopy(src, 0, dds, dstOff, src.Length);
            dstOff += src.Length;
        }
        return dds;
    }

    public static byte[] BuildDdsDx10(int width, int height, uint dxgiFormat, ReadOnlySpan<byte> mip0Data, int blockDim = 4, int elemBytes = 16)
    {
        var dds = new byte[148 + mip0Data.Length];
        Span<byte> hdr = dds.AsSpan(0, 148);
        hdr[0] = (byte)'D'; hdr[1] = (byte)'D'; hdr[2] = (byte)'S'; hdr[3] = (byte)' ';
        BinaryPrimitives.WriteUInt32LittleEndian(hdr.Slice(4, 4), 124u);
        uint sizeFlag = blockDim > 1 ? 0u : 0x8u; // Keep BCn header flags (0x1007) matching Stage 8 golden SHA-256; add DDSD_PITCH for uncompressed
        uint pitchOrLinear = blockDim > 1 ? (uint)mip0Data.Length : (uint)(width * elemBytes);
        BinaryPrimitives.WriteUInt32LittleEndian(hdr.Slice(8, 4), 0x1u | 0x2u | 0x4u | 0x1000u | sizeFlag);
        BinaryPrimitives.WriteUInt32LittleEndian(hdr.Slice(12, 4), (uint)height);
        BinaryPrimitives.WriteUInt32LittleEndian(hdr.Slice(16, 4), (uint)width);
        BinaryPrimitives.WriteUInt32LittleEndian(hdr.Slice(20, 4), pitchOrLinear);
        BinaryPrimitives.WriteUInt32LittleEndian(hdr.Slice(28, 4), 1u);
        BinaryPrimitives.WriteUInt32LittleEndian(hdr.Slice(76, 4), 32u);
        BinaryPrimitives.WriteUInt32LittleEndian(hdr.Slice(80, 4), 4u);
        hdr[84] = (byte)'D'; hdr[85] = (byte)'X'; hdr[86] = (byte)'1'; hdr[87] = (byte)'0';
        BinaryPrimitives.WriteUInt32LittleEndian(hdr.Slice(108, 4), 0x1000u);
        BinaryPrimitives.WriteUInt32LittleEndian(hdr.Slice(128, 4), dxgiFormat);
        BinaryPrimitives.WriteUInt32LittleEndian(hdr.Slice(132, 4), 3u);
        BinaryPrimitives.WriteUInt32LittleEndian(hdr.Slice(140, 4), 1u);
        mip0Data.CopyTo(dds.AsSpan(148));
        return dds;
    }
}
