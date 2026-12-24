using System;
using System.Linq;

namespace Vanta.Core.Utilities;

/// <summary>Unsigned BC6H (UF16) blocks to pixels, after the format's specification.</summary>
public static class Bc6h
{
	readonly record struct Mode(int Code, int Bits, int R, int G, int B, bool Deltas, bool Two);

	static readonly Mode[] Modes =
	{
		new(0, 10, 5, 5, 5, true, true), new(1, 7, 6, 6, 6, true, true), new(2, 11, 5, 4, 4, true, true), new(6, 11, 4, 5, 4, true, true),
		new(10, 11, 4, 4, 5, true, true), new(14, 9, 5, 5, 5, true, true), new(18, 8, 6, 5, 5, true, true), new(22, 8, 5, 6, 5, true, true),
		new(26, 8, 5, 5, 6, true, true), new(30, 6, 6, 6, 6, false, true), new(3, 10, 10, 10, 10, false, false), new(7, 11, 9, 9, 9, true, false),
		new(11, 12, 8, 8, 8, true, false), new(15, 16, 4, 4, 4, true, false),
	};

	/// <summary>Where the endpoint bits of each mode lie, in reading order: channel, endpoint, shift, count.</summary>
	static readonly (int Channel, int End, int Shift, int Count)[][] Layouts = new[]
	{
		"gy4:1 by4:1 bz4:1 rw0:10 gw0:10 bw0:10 rx0:5 gz4:1 gy0:4 gx0:5 bz0:1 gz0:4 bx0:5 bz1:1 by0:4 ry0:5 bz2:1 rz0:5 bz3:1",
		"gy5:1 gz4:1 gz5:1 rw0:7 bz0:1 bz1:1 by4:1 gw0:7 by5:1 bz2:1 gy4:1 bw0:7 bz3:1 bz5:1 bz4:1 rx0:6 gy0:4 gx0:6 gz0:4 bx0:6 by0:4 ry0:6 rz0:6",
		"rw0:10 gw0:10 bw0:10 rx0:5 rw10:1 gy0:4 gx0:4 gw10:1 bz0:1 gz0:4 bx0:4 bw10:1 bz1:1 by0:4 ry0:5 bz2:1 rz0:5 bz3:1",
		"rw0:10 gw0:10 bw0:10 rx0:4 rw10:1 gz4:1 gy0:4 gx0:5 gw10:1 gz0:4 bx0:4 bw10:1 bz1:1 by0:4 ry0:4 bz0:1 bz2:1 rz0:4 gy4:1 bz3:1",
		"rw0:10 gw0:10 bw0:10 rx0:4 rw10:1 by4:1 gy0:4 gx0:4 gw10:1 bz0:1 gz0:4 bx0:5 bw10:1 by0:4 ry0:4 bz1:1 bz2:1 rz0:4 bz4:1 bz3:1",
		"rw0:9 by4:1 gw0:9 gy4:1 bw0:9 bz4:1 rx0:5 gz4:1 gy0:4 gx0:5 bz0:1 gz0:4 bx0:5 bz1:1 by0:4 ry0:5 bz2:1 rz0:5 bz3:1",
		"rw0:8 gz4:1 by4:1 gw0:8 bz2:1 gy4:1 bw0:8 bz3:1 bz4:1 rx0:6 gy0:4 gx0:5 bz0:1 gz0:4 bx0:5 bz1:1 by0:4 ry0:6 rz0:6",
		"rw0:8 bz0:1 by4:1 gw0:8 gy5:1 gy4:1 bw0:8 gz5:1 bz4:1 rx0:5 gz4:1 gy0:4 gx0:6 gz0:4 bx0:5 bz1:1 by0:4 ry0:5 bz2:1 rz0:5 bz3:1",
		"rw0:8 bz1:1 by4:1 gw0:8 by5:1 gy4:1 bw0:8 bz5:1 bz4:1 rx0:5 gz4:1 gy0:4 gx0:5 bz0:1 gz0:4 bx0:6 by0:4 ry0:5 bz2:1 rz0:5 bz3:1",
		"rw0:6 gz4:1 bz0:1 bz1:1 by4:1 gw0:6 gy5:1 by5:1 bz2:1 gy4:1 bw0:6 gz5:1 bz3:1 bz5:1 bz4:1 rx0:6 gy0:4 gx0:6 gz0:4 bx0:6 by0:4 ry0:6 rz0:6",
		"rw0:10 gw0:10 bw0:10 rx0:10 gx0:10 bx0:10",
		"rw0:10 gw0:10 bw0:10 rx0:9 rw10:1 gx0:9 gw10:1 bx0:9 bw10:1",
		"rw0:10 gw0:10 bw0:10 rx0:8 rw11:1 rw10:1 gx0:8 gw11:1 gw10:1 bx0:8 bw11:1 bw10:1",
		"rw0:10 gw0:10 bw0:10 rx0:4 rw15:1 rw14:1 rw13:1 rw12:1 rw11:1 rw10:1 gx0:4 gw15:1 gw14:1 gw13:1 gw12:1 gw11:1 gw10:1 bx0:4 bw15:1 bw14:1 bw13:1 bw12:1 bw11:1 bw10:1",
	}.Select(l => l.Split(' ').Select(o => ("rgb".IndexOf(o[0]), "wxyz".IndexOf(o[1]), int.Parse(o[2..o.IndexOf(':')]), int.Parse(o[(o.IndexOf(':') + 1)..]))).ToArray()).ToArray();

	/// <summary>Region of each pixel (two bits each) in the 32 two-region partitions, and the second region's anchor pixel.</summary>
	static readonly uint[] Regions =
	{
		0x50505050, 0x40404040, 0x54545454, 0x54505040, 0x50404000, 0x55545450, 0x55545040, 0x54504000,
		0x50400000, 0x55555450, 0x55544000, 0x54400000, 0x55555440, 0x55550000, 0x55555500, 0x55000000,
		0x55150100, 0x00004054, 0x15010000, 0x00405054, 0x00004050, 0x15050100, 0x05010000, 0x40505054,
		0x00404050, 0x05010100, 0x14141414, 0x05141450, 0x01155440, 0x00555500, 0x15014054, 0x05414150,
	};
	static readonly byte[] Anchors = { 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 2, 8, 2, 2, 8, 8, 15, 2, 8, 2, 2, 8, 8, 2, 2 };

	static readonly int[] Weights3 = { 0, 9, 18, 27, 37, 46, 55, 64 };
	static readonly int[] Weights4 = { 0, 4, 9, 13, 17, 21, 26, 30, 34, 38, 43, 47, 51, 55, 60, 64 };

	static int Unquantize(int x, int bits) => bits >= 15 ? x : x == 0 ? 0 : x == (1 << bits) - 1 ? 0xFFFF : ((x << 15) + 0x4000) >> (bits - 1);

	static int Take(UInt128 v, ref int at, int bits)
	{
		int x = (int)(uint)((v >> at) & (((UInt128)1 << bits) - 1));
		at += bits;
		return x;
	}

	/// <summary>One 16-byte block to 16 RGB pixels in rows; a reserved mode gives black.</summary>
	public static void DecodeBlock(ReadOnlySpan<byte> block, Span<Half> rgb)
	{
		rgb[..48].Clear();
		UInt128 v = new(BitConverter.ToUInt64(block[8..]), BitConverter.ToUInt64(block));
		int at = 0;
		int code = Take(v, ref at, 2);
		if (code >= 2) code |= Take(v, ref at, 3) << 2;
		int mode = Array.FindIndex(Modes, m => m.Code == code);
		if (mode < 0) return;
		var info = Modes[mode];
		Span<int> ends = stackalloc int[12];
		foreach (var (c, e, shift, count) in Layouts[mode]) ends[e * 3 + c] |= Take(v, ref at, count) << shift;
		int part = info.Two ? Take(v, ref at, 5) : 0, mask = (1 << info.Bits) - 1;
		for (int c = 0; c < 3; c++)
		{
			int unused = 32 - (c == 0 ? info.R : c == 1 ? info.G : info.B);
			for (int e = 1; e < (info.Two ? 4 : 2) && info.Deltas; e++) ends[e * 3 + c] = (ends[c] + ((ends[e * 3 + c] << unused) >> unused)) & mask;
		}
		for (int k = 0; k < 12; k++) ends[k] = Unquantize(ends[k], info.Bits);
		for (int p = 0; p < 16; p++)
		{
			bool anchor = p == 0 || info.Two && p == Anchors[part];
			int region = info.Two ? (int)(Regions[part] >> (2 * p)) & 3 : 0;
			int w = info.Two ? Weights3[Take(v, ref at, anchor ? 2 : 3)] : Weights4[Take(v, ref at, anchor ? 3 : 4)];
			for (int c = 0; c < 3; c++)
				rgb[p * 3 + c] = BitConverter.UInt16BitsToHalf((ushort)((((ends[region * 6 + c] * (64 - w) + ends[region * 6 + 3 + c] * w + 32) >> 6) * 31) >> 6));
		}
	}

	/// <summary>An image as RGBA8, each channel cut at 0..1.</summary>
	public static byte[] ToRgba8(byte[] data, int width, int height)
	{
		var o = new byte[width * height * 4];
		int bw = (width + 3) / 4;
		Span<Half> px = stackalloc Half[48];
		for (int b = 0; b < bw * ((height + 3) / 4) && b * 16 + 16 <= data.Length; b++)
		{
			DecodeBlock(data.AsSpan(b * 16, 16), px);
			for (int p = 0; p < 16; p++)
			{
				int x = b % bw * 4 + p % 4, y = b / bw * 4 + p / 4;
				if (x >= width || y >= height) continue;
				int q = (y * width + x) * 4;
				for (int c = 0; c < 3; c++) o[q + c] = (byte)Math.Clamp((float)px[p * 3 + c] * 255f, 0f, 255f);
				o[q + 3] = 255;
			}
		}
		return o;
	}
}
