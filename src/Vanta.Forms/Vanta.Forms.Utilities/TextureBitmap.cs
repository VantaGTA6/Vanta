using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;

namespace Vanta.Forms.Utilities;

/// <summary>Decodes a texture to a bitmap, from the smallest mip that still fills the wanted size.</summary>
public static class TextureBitmap
{
	public static int MipFor(int width, int height, int mips, int wanted)
	{
		int mip = 0;
		while (mip + 1 < mips && Math.Max(width >> (mip + 1), height >> (mip + 1)) >= wanted) mip++;
		return mip;
	}

	public static Bitmap Decode(Texture texture, int wanted = int.MaxValue)
	{
		int mip = wanted == int.MaxValue ? 0 : MipFor(texture.Width, texture.Height, texture.MipLevels, wanted);
		byte[] pixels = DDSIO.GetPixels(texture, mip);
		int width = Math.Max(1, texture.Width >> mip), height = Math.Max(1, texture.Height >> mip);
		if (pixels == null || pixels.Length != checked(width * height * 4)) throw new InvalidDataException("This texture cannot be decoded.");
		if (texture.Format is TextureFormat.BC4 or TextureFormat.L8 or TextureFormat.R16F or TextureFormat.R16U or TextureFormat.R32F)
		{
			// One channel reads better as grey than as red. The pixels are blue, green, red, alpha.
			for (int i = 0; i < pixels.Length; i += 4) pixels[i] = pixels[i + 1] = pixels[i + 2];
		}
		var bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
		var data = bitmap.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, bitmap.PixelFormat);
		try
		{
			for (int y = 0; y < height; y++) Marshal.Copy(pixels, y * width * 4, data.Scan0 + y * data.Stride, width * 4);
		}
		finally { bitmap.UnlockBits(data); }
		return bitmap;
	}

	/// <summary>The image centred on a square tile, over a checkerboard so that transparency shows.</summary>
	public static Bitmap Tile(Image image, int size)
	{
		var tile = new Bitmap(size, size, PixelFormat.Format32bppArgb);
		using var g = Graphics.FromImage(tile);
		float scale = Math.Min((float)size / image.Width, (float)size / image.Height);
		int w = Math.Max(1, (int)(image.Width * scale)), h = Math.Max(1, (int)(image.Height * scale));
		var area = new Rectangle((size - w) / 2, (size - h) / 2, w, h);
		using (var checker = new HatchBrush(HatchStyle.LargeCheckerBoard, Color.FromArgb(120, 120, 124), Color.FromArgb(96, 96, 100))) g.FillRectangle(checker, area);
		g.InterpolationMode = InterpolationMode.HighQualityBicubic;
		g.PixelOffsetMode = PixelOffsetMode.HighQuality;
		g.DrawImage(image, area);
		return tile;
	}
}
