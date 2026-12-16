using System;
using System.Collections.Concurrent;
using System.Numerics;

namespace Vanta.Games.GTA6;

public readonly record struct Gfx10MipPlace(int W, int H, long Offset, (int X, int Y)? TailOrigin);

/// <summary>
/// Full AMD Gfx10 (RDNA2, Xbox Series) 2D / 2D-array / Cube mip-chain layout ported from SixNG gfx10.rs.
/// Mips are stored smallest-first (mip-tail at offset 0, mip 0 last).
/// </summary>
public sealed class Gfx10Layout
{
    public uint Swizzle { get; }
    public int Bpe { get; }
    public int BlockW { get; }
    public int BlockH { get; }
    public long BlockBytes { get; }
    public Gfx10MipPlace[] Mips { get; }
    public int Slices { get; }
    public bool SliceMajor { get; }
    public long SliceBytes { get; }
    public long Base { get; }
    public long Total { get; }

    internal Gfx10Layout(
        uint swizzle,
        int bpe,
        int blockW,
        int blockH,
        long blockBytes,
        Gfx10MipPlace[] mips,
        int slices,
        bool sliceMajor,
        long sliceBytes,
        long @base,
        long total)
    {
        Swizzle = swizzle;
        Bpe = bpe;
        BlockW = blockW;
        BlockH = blockH;
        BlockBytes = blockBytes;
        Mips = mips;
        Slices = slices;
        SliceMajor = sliceMajor;
        SliceBytes = sliceBytes;
        Base = @base;
        Total = total;
    }

    public long LevelBytes(int m)
    {
        var p = Mips[m];
        if (p.TailOrigin.HasValue)
            return BlockBytes;
        long pw = ((p.W + BlockW - 1) / BlockW) * (long)BlockW;
        long ph = ((p.H + BlockH - 1) / BlockH) * (long)BlockH;
        return pw * ph * Bpe;
    }

    public long LevelStart(int m, int slice = 0)
    {
        var p = Mips[m];
        if (SliceMajor)
        {
            long off = p.TailOrigin.HasValue ? 0L : p.Offset;
            return Base + slice * SliceBytes + off;
        }
        long b = p.TailOrigin.HasValue ? 0L : p.Offset * Slices;
        return b + slice * LevelBytes(m);
    }

    public (long Start, long End) MipSpan(int m, int slice = 0)
    {
        long start = LevelStart(m, slice);
        return (start, start + LevelBytes(m));
    }

    /// <summary>
    /// Untiles mip <paramref name="m"/> from a buffer starting at <c>MipSpan(m).Start</c>
    /// into tightly packed row-major elements.
    /// </summary>
    public byte[] UntileMipFromSpan(ReadOnlySpan<byte> span, int m)
    {
        var p = Mips[m];
        int w = p.W;
        int h = p.H;
        long needed = LevelBytes(m);
        if (span.Length < needed)
            return null;

        int blockLog2 = Gta6Addrlib.GetBlockLog2(Swizzle);
        int elemLog2 = BitOperations.TrailingZeroCount((uint)Bpe);
        int kind = (Swizzle is Gta6Addrlib.Sw256BD or Gta6Addrlib.Sw4KbD or Gta6Addrlib.Sw64KbD) ? 1 : 0;
        var (xEl, yEl) = Gta6Addrlib.GetElementPatternInternal(kind, elemLog2, blockLog2);

        byte[] dst = new byte[w * h * Bpe];
        if (p.TailOrigin is (int cx, int cy))
        {
            for (int y = 0; y < h; y++)
            {
                int ty = y + cy;
                if ((uint)ty >= (uint)yEl.Length) continue;
                int yOff = yEl[ty];
                int dstRow = y * w * Bpe;
                for (int x = 0; x < w; x++)
                {
                    int tx = x + cx;
                    if ((uint)tx >= (uint)xEl.Length) continue;
                    int srcOff = (yOff + xEl[tx]) * Bpe;
                    if (srcOff + Bpe <= span.Length)
                        span.Slice(srcOff, Bpe).CopyTo(dst.AsSpan(dstRow + x * Bpe, Bpe));
                }
            }
            return dst;
        }

        int tileElems = 1 << (blockLog2 - elemLog2);
        int tilesX = (w + BlockW - 1) / BlockW;
        var colOff = new int[w];
        for (int x = 0; x < w; x++)
            colOff[x] = (x / BlockW) * tileElems + xEl[x % BlockW];

        for (int y = 0; y < h; y++)
        {
            int rowBase = (y / BlockH) * tilesX * tileElems + yEl[y % BlockH];
            int dstRow = y * w * Bpe;
            for (int x = 0; x < w; x++)
            {
                int srcOff = (rowBase + colOff[x]) * Bpe;
                if (srcOff + Bpe <= span.Length)
                    span.Slice(srcOff, Bpe).CopyTo(dst.AsSpan(dstRow + x * Bpe, Bpe));
            }
        }
        return dst;
    }
}

/// <summary>
/// AMD RDNA2 (GFX10.3) texture addressing and detiling library (addrlib).
/// Ported from AMD addrlib / VIctory `victory-formats/src/texture.rs` (MIT License).
/// Supports LINEAR, SW_256B_S/D, SW_4KB_S/D, and SW_64KB_S/D thin 2D layouts.
/// </summary>
public static class Gta6Addrlib
{
    public const uint SwLinear = 0u;
    public const uint Sw256BS = 1u;
    public const uint Sw256BD = 2u;
    public const uint Sw4KbS = 5u;
    public const uint Sw4KbD = 6u;
    public const uint Sw64KbS = 9u;
    public const uint Sw64KbD = 10u;

    // 256-byte micro-tile bit patterns by [kind: 0=S, 1=D][elemLog2: 0..4]
    private static readonly string[][] MicroPatterns =
    {
        new[]
        {
            "x0x1x2x3y0y1y2y3",
            "--x0x1x2y0y1y2x3",
            "----x0x1y0y1y2x2",
            "------x0y0y1x1x2",
            "--------y0y1x0x1",
        },
        new[]
        {
            "x0x1x2y1y0y2x3y3",
            "--x0x1x2y0y1y2x3",
            "----x0x1y0y1x2y2",
            "------x0y0x1x2y1",
            "--------x0y0x1y1",
        },
    };

    private static readonly ConcurrentDictionary<(int Kind, int ElemLog2, int BlockLog2), (int[] XEl, int[] YEl)> PatternCache = new();

    public static int GetBlockLog2(uint swizzle) => swizzle switch
    {
        SwLinear => 0,
        Sw256BS or Sw256BD => 8,
        Sw4KbS or Sw4KbD => 12,
        Sw64KbS or Sw64KbD => 16,
        _ => -1,
    };

    private static int TrailingZeros(int v)
    {
        int n = 0;
        while ((v & 1) == 0 && n < 31) { v >>= 1; n++; }
        return n;
    }

    public static (int TileW, int TileH) ComputeThinBlockDim(int elementBytes, uint swizzle)
    {
        int blockLog2 = GetBlockLog2(swizzle);
        if (blockLog2 <= 0)
            return (256 / Math.Max(1, elementBytes), 1);
        int elemLog2 = TrailingZeros(elementBytes);
        int elemsLog2 = blockLog2 - elemLog2;
        int wLog2 = (elemsLog2 + 1) / 2;
        return (1 << wLog2, 1 << (elemsLog2 - wLog2));
    }

    private static (int[] XEl, int[] YEl) GetElementPattern(int kind, int elemLog2, int blockLog2)
    {
        return PatternCache.GetOrAdd((kind, elemLog2, blockLog2), static key =>
        {
            string micro = MicroPatterns[key.Kind][key.ElemLog2];
            var xBits = new int[16];
            var yBits = new int[16];
            int xLen = 0, yLen = 0;

            for (int bit = 0; bit < 8; bit++)
            {
                char ax = micro[2 * bit];
                char idx = micro[2 * bit + 1];
                if (ax == 'x')
                {
                    int i = idx - '0';
                    xBits[i] = bit;
                    if (i + 1 > xLen) xLen = i + 1;
                }
                else if (ax == 'y')
                {
                    int i = idx - '0';
                    yBits[i] = bit;
                    if (i + 1 > yLen) yLen = i + 1;
                }
            }

            // Higher bits above 256B alternate Y, X
            for (int bit = 8; bit < key.BlockLog2; bit++)
            {
                if (((bit - 8) & 1) == 0) yBits[yLen++] = bit;
                else xBits[xLen++] = bit;
            }

            int[] Spread(int[] bits, int len)
            {
                int count = 1 << len;
                var table = new int[count];
                for (int c = 0; c < count; c++)
                {
                    int byteOff = 0;
                    for (int i = 0; i < len; i++)
                        if (((c >> i) & 1) != 0)
                            byteOff |= 1 << bits[i];
                    table[c] = byteOff >> key.ElemLog2;
                }
                return table;
            }

            return (Spread(xBits, xLen), Spread(yBits, yLen));
        });
    }

    /// <summary>
    /// Detile a single 2D RDNA2 GFX10.3 tiled mip into tightly packed linear BCn blocks.
    /// </summary>
    public static byte[] Detile2D(ReadOnlySpan<byte> tiled, int width, int height, int elementBytes, uint swizzle, int blockTexels = 4)
    {
        if (swizzle == SwLinear)
            return tiled.ToArray();

        int blockLog2 = GetBlockLog2(swizzle);
        if (blockLog2 <= 0)
            return null;

        int bw = Math.Max(1, (width + blockTexels - 1) / blockTexels);
        int bh = Math.Max(1, (height + blockTexels - 1) / blockTexels);
        var (tileW, tileH) = ComputeThinBlockDim(elementBytes, swizzle);

        int pitchEl = ((bw + tileW - 1) / tileW) * tileW;
        int rowsEl = ((bh + tileH - 1) / tileH) * tileH;
        long needed = (long)pitchEl * rowsEl * elementBytes;
        if (tiled.Length < needed)
            return null;

        int elemLog2 = TrailingZeros(elementBytes);
        int kind = (swizzle is Sw256BD or Sw4KbD or Sw64KbD) ? 1 : 0;
        var (xEl, yEl) = GetElementPattern(kind, elemLog2, blockLog2);

        int tileElems = 1 << (blockLog2 - elemLog2);
        int tilesX = pitchEl / tileW;
        var colOff = new int[bw];
        for (int x = 0; x < bw; x++)
            colOff[x] = (x / tileW) * tileElems + xEl[x % tileW];

        byte[] dst = new byte[bw * bh * elementBytes];
        for (int y = 0; y < bh; y++)
        {
            int rowBase = (y / tileH) * tilesX * tileElems + yEl[y % tileH];
            int dstRow = y * bw * elementBytes;
            for (int x = 0; x < bw; x++)
            {
                int srcOff = (rowBase + colOff[x]) * elementBytes;
                tiled.Slice(srcOff, elementBytes).CopyTo(dst.AsSpan(dstRow + x * elementBytes, elementBytes));
            }
        }
        return dst;
    }

    internal static (int[] XEl, int[] YEl) GetElementPatternInternal(int kind, int elemLog2, int blockLog2)
        => GetElementPattern(kind, elemLog2, blockLog2);

    /// <summary>
    /// Builds the full AMD Gfx10 mip-chain layout (matching SixNG gfx10.rs:Layout::new / with_slices / with_cube_copies).
    /// Returns null for unsupported tile modes or element sizes.
    /// </summary>
    public static Gfx10Layout CreateGfx10Layout(
        int width,
        int height,
        int mips,
        int elementBytes,
        int blockTexels,
        uint tileMode,
        int slices = 1,
        long? cubeBase = null)
    {
        if (width <= 0 || height <= 0 || blockTexels <= 0)
            return null;
        if (elementBytes is not (1 or 2 or 4 or 8 or 16))
            return null;

        uint swizzle;
        bool isCubeCopies = false;
        int copies = 1;
        if (tileMode == 0u)
        {
            swizzle = Sw64KbD;
        }
        else if (tileMode is 1u or 2u or 3u)
        {
            swizzle = Sw4KbS;
        }
        else if (tileMode is >= 9u and <= 12u)
        {
            swizzle = Sw4KbS;
            isCubeCopies = true;
            copies = (int)(tileMode - 8u);
        }
        else
        {
            return null;
        }

        int ew = Math.Max(1, (width + blockTexels - 1) / blockTexels);
        int eh = Math.Max(1, (height + blockTexels - 1) / blockTexels);
        var (bw, bh) = ComputeThinBlockDim(elementBytes, swizzle);
        long bs = (long)bw * bh * elementBytes;
        int log2 = BitOperations.Log2((ulong)bs);
        int maxTail = log2 <= 11 ? 1 + (1 << (log2 - 9)) : log2 - 4;
        int tw = bw / 2;
        int th = bh;
        int nm = Math.Max(1, mips);

        var dims = new (int W, int H)[nm];
        for (int i = 0; i < nm; i++)
            dims[i] = (Math.Max(1, ew >> i), Math.Max(1, eh >> i));

        int first = nm;
        if (nm == 1)
        {
            first = 1;
        }
        else
        {
            for (int i = 0; i < nm; i++)
            {
                if (dims[i].W <= tw && dims[i].H <= th && (nm - i) <= maxTail)
                {
                    first = i;
                    break;
                }
            }
        }

        var place = new Gfx10MipPlace[nm];
        long off = first < nm ? bs : 0L;
        for (int i = first - 1; i >= 0; i--)
        {
            int mw = dims[i].W;
            int mh = dims[i].H;
            place[i] = new Gfx10MipPlace(mw, mh, off, null);
            long pw = ((mw + bw - 1) / bw) * (long)bw;
            long ph = ((mh + bh - 1) / bh) * (long)bh;
            off += pw * ph * elementBytes;
        }

        var (b256w, b256h) = elementBytes switch
        {
            16 => (4, 4),
            8 => (8, 4),
            4 => (8, 8),
            2 => (16, 8),
            _ => (16, 16),
        };
        for (int k = first; k < nm; k++)
        {
            int m = maxTail - 1 - (k - first);
            uint mo = m > 6 ? (16u << m) : ((uint)m << 8);
            int mx = 0, my = 0;
            for (int b = 0; b < 6; b++)
            {
                mx |= (int)(((mo >> (9 + 2 * b)) & 1u) << b);
                my |= (int)(((mo >> (8 + 2 * b)) & 1u) << b);
            }
            place[k] = new Gfx10MipPlace(dims[k].W, dims[k].H, 0L, (mx * b256w, my * b256h));
        }

        int safeSlices = Math.Max(1, slices);
        if (!isCubeCopies)
        {
            return new Gfx10Layout(swizzle, elementBytes, bw, bh, bs, place, safeSlices, false, off, 0L, off * safeSlices);
        }

        bool hasTail = first < nm;
        int units = first + (hasTail ? 1 : 0);
        if (copies <= 0 || copies > units)
            return null;

        long LevelBytesLocal(int m)
        {
            var mp = place[m];
            if (mp.TailOrigin.HasValue) return bs;
            long pw = ((mp.W + bw - 1) / bw) * (long)bw;
            long ph = ((mp.H + bh - 1) / bh) * (long)bh;
            return pw * ph * elementBytes;
        }

        long ChainBytes(int j)
        {
            if (hasTail && j == 0) return bs;
            int m = first - (j + 1 - (hasTail ? 1 : 0));
            return place[m].Offset + LevelBytesLocal(m);
        }

        static long Pad64K(long b) => b > (128L << 10) ? ((b + (64L << 10) - 1) / (64L << 10)) * (64L << 10) : b;

        long bOff;
        if (cubeBase.HasValue)
        {
            bOff = cubeBase.Value;
        }
        else
        {
            bOff = 0;
            for (int c = 0; c < copies - 1; c++)
                bOff += Pad64K(safeSlices * ChainBytes(units - copies + c));
        }

        return new Gfx10Layout(swizzle, elementBytes, bw, bh, bs, place, safeSlices, true, off, bOff, bOff + safeSlices * off);
    }

    public static uint SelectScarlettSwizzle(int width, int height, int elementBytes, uint tileMode, int rawLen)
    {
        int bw = Math.Max(1, (width + 3) / 4);
        int bh = Math.Max(1, (height + 3) / 4);

        bool Fits(uint sw)
        {
            var (tw, th) = ComputeThinBlockDim(elementBytes, sw);
            int pw = ((bw + tw - 1) / tw) * tw;
            int ph = ((bh + th - 1) / th) * th;
            return rawLen >= (long)pw * ph * elementBytes;
        }

        // SixNG ttpf.rs: tileMode 0 is ALWAYS SW_64KB_D; tileMode 1/2/3/9..12 is ALWAYS SW_4KB_S
        if (tileMode == 0u)
        {
            if (Fits(Sw64KbD)) return Sw64KbD;
        }
        else if (tileMode is 1u or 2u or 3u or >= 9u and <= 12u)
        {
            if (Fits(Sw4KbS)) return Sw4KbS;
        }

        if (elementBytes == 16 && bw >= 64 && bh >= 64 && Fits(Sw64KbD)) return Sw64KbD;
        if (elementBytes == 8 && bw >= 128 && bh >= 64 && Fits(Sw64KbD)) return Sw64KbD;
        if (bw >= 16 && bh >= 16 && Fits(Sw4KbS)) return Sw4KbS;
        return SwLinear;
    }
}
