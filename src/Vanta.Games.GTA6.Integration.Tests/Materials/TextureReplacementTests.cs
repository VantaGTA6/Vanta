using System;
using System.IO;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class TextureReplacementTests
{
    /// <summary>A smooth picture with a different ramp per channel.</summary>
    static byte[] Picture(int w, int h)
    {
        var p = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = (y * w + x) * 4;
                p[i] = (byte)(x * 255 / (w - 1)); p[i + 1] = (byte)(y * 255 / (h - 1)); p[i + 2] = (byte)(255 - p[i]); p[i + 3] = (byte)(128 + p[i + 1] / 2);
            }
        return p;
    }

    [Theory]
    [InlineData(71u, 14, new[] { 0, 1, 2 })] // BC1
    [InlineData(77u, 14, new[] { 0, 1, 2, 3 })] // BC3
    [InlineData(80u, 4, new[] { 0 })] // BC4
    [InlineData(83u, 4, new[] { 0, 1 })] // BC5
    [InlineData(98u, 6, new[] { 0, 1, 2, 3 })] // BC7
    [InlineData(99u, 6, new[] { 0, 1, 2, 3 })] // BC7 sRGB
    [InlineData(28u, 0, new[] { 0, 1, 2, 3 })] // RGBA8
    public void Encode_ReadsBackAsThePicture(uint dxgi, int most, int[] channels)
    {
        var src = Picture(64, 32);
        var dds = Gta6TextureEncoder.Encode(src, 64, 32, 64, 32, 6, dxgi);
        var tex = DDSIO.GetTexture(dds);
        Assert.Equal((64, 32, 6), ((int)tex.Width, (int)tex.Height, (int)tex.MipLevels));
        var bgra = DDSIO.GetPixels(tex, 0, 0);
        double sum = 0;
        for (int i = 0; i < 64 * 32; i++)
            foreach (int c in channels) sum += Math.Abs(src[i * 4 + c] - bgra[i * 4 + (c == 3 ? 3 : 2 - c)]);
        Assert.InRange(sum / (64 * 32 * channels.Length), 0, most);
    }

    [Fact]
    public void Encode_ScalesToTheTextureSize_AndRefusesHdr()
    {
        var tex = DDSIO.GetTexture(Gta6TextureEncoder.Encode(Picture(50, 30), 50, 30, 128, 64, 8, 98));
        Assert.Equal((128, 64, 8), ((int)tex.Width, (int)tex.Height, (int)tex.MipLevels));
        Assert.False(Gta6TextureEncoder.CanEncode(95));
        Assert.False(Gta6TextureEncoder.CanEncode(84));
        Assert.Throws<NotSupportedException>(() => Gta6TextureEncoder.Encode(Picture(4, 4), 4, 4, 4, 4, 1, 95));
    }

    /// <summary>One region, 10 bits per end and no deltas: 1023 is the brightest value, 512 is not.</summary>
    [Fact]
    public void Bc6h_DecodesTheOneRegionMode()
    {
        UInt128 v = 3;
        for (int k = 3; k < 6; k++) v |= (UInt128)512u << (5 + 10 * k);
        v |= (UInt128)8 << (65 + 3 + 4 * 4); // pixel 5 halfway, pixels 0 to 4 at the first end
        v |= (UInt128)15 << 124; // pixel 15 at the second end
        var block = new byte[16];
        BitConverter.TryWriteBytes(block, (ulong)v);
        BitConverter.TryWriteBytes(block.AsSpan(8), (ulong)(v >> 64));
        var px = new Half[48];
        Bc6h.DecodeBlock(block, px);
        int mid = ((512 << 16) + 0x8000) >> 10;
        Assert.Equal((Half)0, px[0]);
        Assert.Equal((ushort)((mid * 31) >> 6), BitConverter.HalfToUInt16Bits(px[45]));
        Assert.Equal((ushort)((((mid * 34 + 32) >> 6) * 31) >> 6), BitConverter.HalfToUInt16Bits(px[15]));
        Assert.Equal(2, Bc6h.ToRgba8(block, 4, 4)[5 * 4]);
    }

    [Fact]
    public void Replacements_AreFoundByHash_AndCanBeUndone()
    {
        string folder = Path.Combine(Path.GetTempPath(), "vanta_replacements_" + Guid.NewGuid().ToString("n"));
        try
        {
            var r = new TextureReplacements(folder);
            Assert.Null(r.Read(5));
            Assert.False(Directory.Exists(folder));
            string file = r.Set(0xabcUL, "door.wood:a", new byte[] { 1, 2 });
            Assert.Equal("door.wood_a.0000000000000abc.dds", Path.GetFileName(file));
            Assert.Equal(new byte[] { 1, 2 }, new TextureReplacements(folder).Read(0xabc));
            Assert.Equal(file, r.Set(0xabcUL, "other", new byte[] { 3 }));
            Assert.True(r.Remove(0xabc));
            Assert.False(r.Remove(0xabc));
            Assert.Empty(Directory.GetFiles(folder));
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }
}
