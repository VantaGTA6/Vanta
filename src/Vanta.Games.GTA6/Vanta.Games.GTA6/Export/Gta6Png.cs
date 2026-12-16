using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;

namespace Vanta.Games.GTA6.Export;

/// <summary>
/// DDS (any format Vanta decodes) -> PNG RGBA8, mip 0. Used by the Blender export:
/// glTF only takes PNG/JPEG images.
/// </summary>
public static class Gta6Png
{
    /// <summary>
    /// Decode mip 0 of <paramref name="tex"/> to straight RGBA8. BC5 (two-channel
    /// tangent-space normal) gets its Z rebuilt so the PNG is a usable normal map.
    /// </summary>
    public static byte[] ToRgba(Texture tex, out int width, out int height)
    {
        width = tex.Width;
        height = tex.Height;
        byte[] bgra = DDSIO.GetPixels(tex, 0);
        if (bgra == null || bgra.Length < width * height * 4)
            throw new InvalidDataException($"Texture {tex.Name}: could not decode mip 0 ({tex.Format}).");
        var rgba = new byte[width * height * 4];
        bool bc5 = tex.Format == TextureFormat.BC5;
        for (int i = 0; i < width * height; i++)
        {
            int o = i * 4;
            // DDSIO.GetPixels returns BGRA (System.Drawing order)
            byte r = bgra[o + 2], g = bgra[o + 1], b = bgra[o], a = bgra[o + 3];
            if (bc5)
            {
                float x = r / 127.5f - 1f, y = g / 127.5f - 1f;
                float z = MathF.Sqrt(MathF.Max(0f, 1f - x * x - y * y));
                b = (byte)Math.Clamp((int)MathF.Round((z + 1f) * 127.5f), 0, 255);
                a = 255;
            }
            rgba[o] = r; rgba[o + 1] = g; rgba[o + 2] = b; rgba[o + 3] = a;
        }
        return rgba;
    }

    public static byte[] FromTexture(Texture tex)
    {
        var rgba = ToRgba(tex, out int w, out int h);
        return Encode(rgba, w, h);
    }

    /// <summary>Encode straight RGBA8 rows (top to bottom) as an 8-bit RGBA PNG.</summary>
    public static byte[] Encode(byte[] rgba, int width, int height)
    {
        if (width <= 0 || height <= 0 || rgba.Length < width * height * 4)
            throw new ArgumentException("Bad image size.");
        using var ms = new MemoryStream();
        ms.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });

        var ihdr = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(0), width);
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4), height);
        ihdr[8] = 8;  // bit depth
        ihdr[9] = 6;  // RGBA
        WriteChunk(ms, "IHDR", ihdr);

        using (var raw = new MemoryStream())
        {
            using (var z = new ZLibStream(raw, CompressionLevel.Fastest, leaveOpen: true))
            {
                int stride = width * 4;
                for (int y = 0; y < height; y++)
                {
                    z.WriteByte(0); // filter: none
                    z.Write(rgba, y * stride, stride);
                }
            }
            WriteChunk(ms, "IDAT", raw.ToArray());
        }
        WriteChunk(ms, "IEND", Array.Empty<byte>());
        return ms.ToArray();
    }

    static void WriteChunk(Stream s, string type, byte[] data)
    {
        Span<byte> len = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(len, data.Length);
        s.Write(len);
        var t = System.Text.Encoding.ASCII.GetBytes(type);
        s.Write(t);
        s.Write(data);
        uint crc = Crc(t, 0xFFFFFFFFu);
        crc = Crc(data, crc) ^ 0xFFFFFFFFu;
        BinaryPrimitives.WriteUInt32BigEndian(len, crc);
        s.Write(len);
    }

    static readonly uint[] CrcTable = BuildCrc();

    static uint[] BuildCrc()
    {
        var t = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            uint c = n;
            for (int k = 0; k < 8; k++)
                c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            t[n] = c;
        }
        return t;
    }

    static uint Crc(byte[] data, uint c)
    {
        foreach (byte b in data)
            c = CrcTable[(c ^ b) & 0xFF] ^ (c >> 8);
        return c;
    }
}
