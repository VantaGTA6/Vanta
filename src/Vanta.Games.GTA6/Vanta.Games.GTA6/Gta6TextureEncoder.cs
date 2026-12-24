#nullable enable
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;

namespace Vanta.Games.GTA6;

/// <summary>
/// Turns an RGBA8 picture into a DDS of the size, format and mip count of a game texture. BC1, BC3, BC4, BC5, BC7 (mode 6)
/// and the 8-bit formats; HDR formats (BC6H, floats) cannot be made from a picture.
/// </summary>
public static class Gta6TextureEncoder
{
    public static bool CanEncode(uint dxgiFormat) =>
        Gta6TextureDecoder.LookupFormat(dxgiFormat << 3, 0, 4, 4).Kind is "BC1" or "BC3" or "BC4" or "BC5" or "BC7" or "RGBA8" or "BGRA8" or "R8" or "A8" or "RG8"
        && dxgiFormat is not (81u or 84u or 31u or 32u or 51u or 52u or 63u or 64u); // signed and integer variants

    /// <summary>DDS bytes of <paramref name="rgba"/> scaled to <paramref name="width"/> x <paramref name="height"/>.</summary>
    public static byte[] Encode(byte[] rgba, int sourceWidth, int sourceHeight, int width, int height, int mips, uint dxgiFormat)
    {
        if (rgba.Length < sourceWidth * sourceHeight * 4) throw new ArgumentException("the picture is shorter than its size");
        if (!CanEncode(dxgiFormat)) throw new NotSupportedException("this texture format cannot be made from a picture");
        var fmt = Gta6TextureDecoder.LookupFormat(dxgiFormat << 3, 0, width, height);
        var chain = new List<byte[]>();
        var level = Resize(rgba, sourceWidth, sourceHeight, width, height);
        int w = width, h = height;
        for (int m = 0; m < Math.Max(1, mips); m++)
        {
            chain.Add(Level(level, w, h, fmt.Kind));
            if (w == 1 && h == 1) break;
            int nw = Math.Max(1, w / 2), nh = Math.Max(1, h / 2);
            level = Resize(level, w, h, nw, nh);
            (w, h) = (nw, nh);
        }
        return Gta6TextureDecoder.BuildDdsForFormatWithMips(width, height, fmt, chain);
    }

    /// <summary>Area average when shrinking, linear when growing.</summary>
    public static byte[] Resize(byte[] src, int sw, int sh, int dw, int dh)
    {
        if (sw == dw && sh == dh) return src;
        var (xs, ys) = (Weights(sw, dw), Weights(sh, dh));
        var mid = new float[dw * sh * 4];
        Parallel.For(0, sh, y =>
        {
            for (int x = 0; x < dw; x++)
                foreach (var (i, w) in xs[x])
                    for (int c = 0; c < 4; c++) mid[(y * dw + x) * 4 + c] += src[(y * sw + i) * 4 + c] * w;
        });
        var dst = new byte[dw * dh * 4];
        Parallel.For(0, dh, y =>
        {
            for (int x = 0; x < dw * 4; x++)
            {
                float v = 0;
                foreach (var (i, w) in ys[y]) v += mid[i * dw * 4 + x] * w;
                dst[y * dw * 4 + x] = (byte)Math.Clamp((int)(v + 0.5f), 0, 255);
            }
        });
        return dst;
    }

    static (int I, float W)[][] Weights(int from, int to)
    {
        var r = new (int, float)[to][];
        float scale = (float)from / to;
        for (int d = 0; d < to; d++)
        {
            var l = new List<(int, float)>();
            if (scale > 1)
            {
                float a = d * scale, b = a + scale;
                for (int i = (int)a; i < Math.Min(from, (int)MathF.Ceiling(b)); i++)
                    if (MathF.Min(b, i + 1) - MathF.Max(a, i) is var w && w > 1e-4f) l.Add((i, w / scale));
            }
            else
            {
                float c = (d + 0.5f) * scale - 0.5f;
                int i = (int)MathF.Floor(c);
                l.Add((Math.Clamp(i, 0, from - 1), 1 - (c - i)));
                l.Add((Math.Clamp(i + 1, 0, from - 1), c - i));
            }
            r[d] = l.ToArray();
        }
        return r;
    }

    static byte[] Level(byte[] rgba, int w, int h, string kind)
    {
        int channels = kind switch { "RGBA8" or "BGRA8" => 4, "RG8" => 2, "R8" or "A8" => 1, _ => 0 };
        if (channels > 0)
        {
            var o = new byte[w * h * channels];
            for (int i = 0; i < w * h; i++)
            {
                if (kind == "A8") { o[i] = rgba[i * 4 + 3]; continue; }
                for (int c = 0; c < channels; c++) o[i * channels + c] = rgba[i * 4 + (kind == "BGRA8" && c < 3 ? 2 - c : c)];
            }
            return o;
        }
        int bw = (w + 3) / 4, bh = (h + 3) / 4, size = kind is "BC1" or "BC4" ? 8 : 16;
        var dst = new byte[bw * bh * size];
        Parallel.For(0, bh, by =>
        {
            Span<Vector4> px = stackalloc Vector4[16];
            for (int bx = 0; bx < bw; bx++)
            {
                for (int i = 0; i < 16; i++)
                {
                    int q = (Math.Min(by * 4 + i / 4, h - 1) * w + Math.Min(bx * 4 + i % 4, w - 1)) * 4;
                    px[i] = new Vector4(rgba[q], rgba[q + 1], rgba[q + 2], rgba[q + 3]);
                }
                var o = dst.AsSpan((by * bw + bx) * size, size);
                switch (kind)
                {
                    case "BC1": Bc1(px, o); break;
                    case "BC3": Bc4(px, 3, o); Bc1(px, o[8..]); break;
                    case "BC4": Bc4(px, 0, o); break;
                    case "BC5": Bc4(px, 0, o); Bc4(px, 1, o[8..]); break;
                    default: Bc7(px, o); break;
                }
            }
        });
        return dst;
    }

    /// <summary>The ends of the pixels along their main direction.</summary>
    static (Vector4 A, Vector4 B) Ends(ReadOnlySpan<Vector4> px, Vector4 use)
    {
        var mean = Vector4.Zero;
        foreach (var p in px) mean += p * use;
        mean /= 16;
        var axis = Vector4.Zero;
        float far = -1;
        foreach (var p in px) if ((p * use - mean).LengthSquared() is var d && d > far) { far = d; axis = p * use - mean; }
        if (far < 1e-4f) return (mean, mean);
        for (int k = 0; k < 4; k++)
        {
            var next = Vector4.Zero;
            foreach (var p in px) { var d = p * use - mean; next += d * Vector4.Dot(d, axis); }
            if (next.LengthSquared() < 1e-6f) break;
            axis = Vector4.Normalize(next);
        }
        axis = Vector4.Normalize(axis);
        float lo = float.MaxValue, hi = float.MinValue;
        foreach (var p in px) { float t = Vector4.Dot(p * use - mean, axis); lo = MathF.Min(lo, t); hi = MathF.Max(hi, t); }
        var max = new Vector4(255);
        return (Vector4.Clamp(mean + axis * lo, Vector4.Zero, max), Vector4.Clamp(mean + axis * hi, Vector4.Zero, max));
    }

    static void Bc1(ReadOnlySpan<Vector4> px, Span<byte> o)
    {
        var rgb = new Vector4(1, 1, 1, 0);
        var (a, b) = Ends(px, rgb);
        static ushort Pack(Vector4 v) => (ushort)(((int)(v.X * 31 / 255 + 0.5f) << 11) | ((int)(v.Y * 63 / 255 + 0.5f) << 5) | (int)(v.Z * 31 / 255 + 0.5f));
        static Vector4 Unpack(ushort c)
        {
            int r = c >> 11, g = (c >> 5) & 63, b = c & 31;
            return new Vector4((r << 3) | (r >> 2), (g << 2) | (g >> 4), (b << 3) | (b >> 2), 0);
        }
        ushort c0 = Pack(a), c1 = Pack(b);
        if (c0 < c1) (c0, c1) = (c1, c0);
        BitConverter.TryWriteBytes(o, c0);
        BitConverter.TryWriteBytes(o[2..], c1);
        uint idx = 0;
        if (c0 != c1)
        {
            var (p0, p1) = (Unpack(c0), Unpack(c1));
            Span<Vector4> pal = stackalloc Vector4[] { p0, p1, (2 * p0 + p1) / 3, (p0 + 2 * p1) / 3 };
            for (int i = 0; i < 16; i++)
            {
                int best = 0;
                float e = float.MaxValue;
                for (int k = 0; k < 4; k++) if ((px[i] * rgb - pal[k]).LengthSquared() is var d && d < e) { e = d; best = k; }
                idx |= (uint)best << (2 * i);
            }
        }
        BitConverter.TryWriteBytes(o[4..], idx);
    }

    static void Bc4(ReadOnlySpan<Vector4> px, int channel, Span<byte> o)
    {
        int lo = 255, hi = 0;
        foreach (var p in px) { int v = (int)p[channel]; lo = Math.Min(lo, v); hi = Math.Max(hi, v); }
        o[0] = (byte)hi;
        o[1] = (byte)lo;
        ulong idx = 0;
        if (hi > lo)
            for (int i = 0; i < 16; i++)
            {
                int t = (int)MathF.Round((hi - px[i][channel]) * 7 / (hi - lo)); // 0 = hi, 7 = lo
                idx |= (ulong)(t == 0 ? 0 : t == 7 ? 1 : t + 1) << (3 * i);
            }
        for (int k = 0; k < 6; k++) o[2 + k] = (byte)(idx >> (8 * k));
    }

    static readonly int[] Weight4 = { 0, 4, 9, 13, 17, 21, 26, 30, 34, 38, 43, 47, 51, 55, 60, 64 };

    /// <summary>BC7 mode 6: one pair of RGBA ends (7 bits and a shared low bit each) and 16 steps between them.</summary>
    static void Bc7(ReadOnlySpan<Vector4> px, Span<byte> o)
    {
        var (a, b) = Ends(px, Vector4.One);
        Span<int> idx = stackalloc int[16], bestIdx = stackalloc int[16];
        Span<Vector4> pal = stackalloc Vector4[16];
        float bestError = float.MaxValue;
        Vector4 bestA = default, bestB = default;
        int bestP = 0;
        for (int round = 0; round < 2; round++)
        {
            for (int p = 0; p < 4; p++)
            {
                static Vector4 Q(Vector4 v, int low)
                {
                    Vector4 r = default;
                    for (int c = 0; c < 4; c++) r[c] = Math.Clamp((int)MathF.Round((v[c] - low) / 2), 0, 127);
                    return r;
                }
                Vector4 qa = Q(a, p & 1), qb = Q(b, p >> 1);
                var (ea, eb) = (qa * 2 + new Vector4(p & 1), qb * 2 + new Vector4(p >> 1));
                for (int k = 0; k < 16; k++)
                    for (int c = 0; c < 4; c++) pal[k][c] = ((64 - Weight4[k]) * (int)ea[c] + Weight4[k] * (int)eb[c] + 32) >> 6;
                float error = 0;
                for (int i = 0; i < 16; i++)
                {
                    float e = float.MaxValue;
                    for (int k = 0; k < 16; k++) if ((px[i] - pal[k]).LengthSquared() is var d && d < e) { e = d; idx[i] = k; }
                    error += e;
                }
                if (error >= bestError) continue;
                (bestError, bestA, bestB, bestP) = (error, qa, qb, p);
                idx.CopyTo(bestIdx);
            }
            if (bestError < 1 || round == 1) break;
            // the ends that fit the chosen steps best (least squares)
            float aa = 0, ab = 0, bb = 0;
            Vector4 ax = Vector4.Zero, bx = Vector4.Zero;
            for (int i = 0; i < 16; i++)
            {
                float t = Weight4[bestIdx[i]] / 64f, s = 1 - t;
                aa += s * s; ab += s * t; bb += t * t;
                ax += px[i] * s; bx += px[i] * t;
            }
            float det = aa * bb - ab * ab;
            if (MathF.Abs(det) < 1e-4f) break;
            a = Vector4.Clamp((ax * bb - bx * ab) / det, Vector4.Zero, new Vector4(255));
            b = Vector4.Clamp((bx * aa - ax * ab) / det, Vector4.Zero, new Vector4(255));
        }
        // the first step is stored without its top bit, so it must be in the lower half
        if (bestIdx[0] >= 8)
        {
            (bestA, bestB) = (bestB, bestA);
            bestP = (bestP >> 1) | ((bestP & 1) << 1);
            for (int i = 0; i < 16; i++) bestIdx[i] = 15 - bestIdx[i];
        }
        UInt128 v = 1u << 6;
        int at = 7;
        void Put(ref UInt128 into, int value, int bits) { into |= (UInt128)(uint)value << at; at += bits; }
        for (int c = 0; c < 4; c++) { Put(ref v, (int)bestA[c], 7); Put(ref v, (int)bestB[c], 7); }
        Put(ref v, bestP & 1, 1);
        Put(ref v, bestP >> 1, 1);
        for (int i = 0; i < 16; i++) Put(ref v, bestIdx[i], i == 0 ? 3 : 4);
        BitConverter.TryWriteBytes(o, (ulong)v);
        BitConverter.TryWriteBytes(o[8..], (ulong)(v >> 64));
    }
}
