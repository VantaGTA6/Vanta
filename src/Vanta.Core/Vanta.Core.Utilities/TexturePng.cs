using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using Vanta.Core.Engine;

namespace Vanta.Core.Utilities;

/// <summary>Texture (any format DDSIO decodes) to PNG RGBA8, for one mip and slice, and the PNG helpers the texture tools share.</summary>
public static class TexturePng
{
	static readonly byte[] Signature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

	public static int MipWidth(Texture tex, int mip) => Math.Max(1, tex.Width >> mip);
	public static int MipHeight(Texture tex, int mip) => Math.Max(1, tex.Height >> mip);

	/// <summary>Straight RGBA8 of one mip. Two-channel BC5 normals get their Z rebuilt when <paramref name="rebuildNormalZ"/> is set.</summary>
	public static byte[] ToRgba(Texture tex, int mip, int slice, bool rebuildNormalZ, out int width, out int height)
	{
		mip = Math.Clamp(mip, 0, Math.Max(0, tex.MipLevels - 1));
		width = MipWidth(tex, mip);
		height = MipHeight(tex, mip);
		byte[] bgra = DDSIO.GetPixels(tex, mip, slice);
		int n = width * height;
		if (bgra == null || bgra.Length < n * 4)
			throw new InvalidDataException($"Texture {tex.Name}: could not decode mip {mip} ({tex.Format}).");
		var rgba = new byte[n * 4];
		bool bc5 = rebuildNormalZ && tex.Format == TextureFormat.BC5;
		for (int i = 0; i < n; i++)
		{
			int o = i * 4;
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

	public static byte[] FromTexture(Texture tex, int mip = 0, int slice = 0, bool rebuildNormalZ = true)
	{
		var rgba = ToRgba(tex, mip, slice, rebuildNormalZ, out int w, out int h);
		return Encode(rgba, w, h);
	}

	/// <summary>PNG of mip 0 of a DDS file.</summary>
	public static byte[] FromDds(byte[] dds)
	{
		var tex = DDSIO.GetTexture(dds) ?? throw new InvalidDataException("Not a DDS file Vanta can read.");
		return FromTexture(tex);
	}

	public static bool IsPng(ReadOnlySpan<byte> data) => data.Length >= 24 && data[..8].SequenceEqual(Signature);

	public static bool IsJpeg(ReadOnlySpan<byte> data) => data.Length >= 3 && data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF;

	public static bool IsDds(ReadOnlySpan<byte> data) => data.Length >= 128 && BinaryPrimitives.ReadUInt32LittleEndian(data) == 0x20534444u;

	/// <summary>Width and height from a PNG header; (0, 0) when not a PNG.</summary>
	public static (int Width, int Height) PngSize(ReadOnlySpan<byte> png) =>
		IsPng(png) ? (BinaryPrimitives.ReadInt32BigEndian(png[16..]), BinaryPrimitives.ReadInt32BigEndian(png[20..])) : (0, 0);

	/// <summary>Image bytes for a glTF image from a PNG, JPEG or DDS file (DDS becomes PNG); the MIME type goes out.</summary>
	public static byte[] ImageForGltf(byte[] file, out string mimeType)
	{
		if (IsPng(file)) { mimeType = "image/png"; return file; }
		if (IsJpeg(file)) { mimeType = "image/jpeg"; return file; }
		if (IsDds(file)) { mimeType = "image/png"; return FromDds(file); }
		throw new InvalidDataException("Not a PNG, JPEG or DDS file.");
	}

	/// <summary>Encode straight RGBA8 rows (top to bottom) as an 8-bit RGBA PNG.</summary>
	public static byte[] Encode(byte[] rgba, int width, int height)
	{
		if (width <= 0 || height <= 0 || rgba == null || rgba.Length < width * height * 4)
			throw new ArgumentException("Bad image size.");
		using var ms = new MemoryStream();
		ms.Write(Signature);
		var ihdr = new byte[13];
		BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(0), width);
		BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4), height);
		ihdr[8] = 8;
		ihdr[9] = 6;
		WriteChunk(ms, "IHDR", ihdr);
		using (var raw = new MemoryStream())
		{
			using (var z = new ZLibStream(raw, CompressionLevel.Fastest, leaveOpen: true))
			{
				// Filter 2: each byte as the difference from the one above, about a quarter smaller for game textures.
				int stride = width * 4;
				var row = new byte[stride + 1];
				for (int y = 0; y < height; y++)
				{
					int at = y * stride;
					row[0] = (byte)(y == 0 ? 0 : 2);
					if (y == 0)
						Buffer.BlockCopy(rgba, 0, row, 1, stride);
					else
						for (int x = 0; x < stride; x++)
							row[x + 1] = (byte)(rgba[at + x] - rgba[at + x - stride]);
					z.Write(row);
				}
			}
			WriteChunk(ms, "IDAT", raw.ToArray());
		}
		WriteChunk(ms, "IEND", Array.Empty<byte>());
		return ms.ToArray();
	}

	static void WriteChunk(Stream s, string type, byte[] data)
	{
		Span<byte> b4 = stackalloc byte[4];
		BinaryPrimitives.WriteInt32BigEndian(b4, data.Length);
		s.Write(b4);
		var t = System.Text.Encoding.ASCII.GetBytes(type);
		s.Write(t);
		s.Write(data);
		uint crc = Crc(t, 0xFFFFFFFFu);
		crc = Crc(data, crc) ^ 0xFFFFFFFFu;
		BinaryPrimitives.WriteUInt32BigEndian(b4, crc);
		s.Write(b4);
	}

	static uint[] _crcTable;

	static uint Crc(byte[] data, uint crc)
	{
		var table = _crcTable ??= BuildTable();
		foreach (byte b in data) crc = table[(crc ^ b) & 0xFF] ^ (crc >> 8);
		return crc;
	}

	static uint[] BuildTable()
	{
		var t = new uint[256];
		for (uint n = 0; n < 256; n++)
		{
			uint c = n;
			for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
			t[n] = c;
		}
		return t;
	}
}
