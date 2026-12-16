using System;
using System.ComponentModel;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;
using Vanta.Core.Numerics;
using Vanta.Core.Utilities;
using SharpDX.WIC;

namespace Vanta.Core.Engine;

[TypeConverter(typeof(ExpandableObjectConverter))]
public class Texture : BaseObject, MetaNode
{
	public bool ImmediateLoad;

	private static ParallelOptions CreateParallelOptions = new ParallelOptions
	{
		MaxDegreeOfParallelism = Math.Max(4, Environment.ProcessorCount - 2)
	};

	public TexturePack Pack { get; set; }

	public TextureSampler Sampler { get; set; }

	public TextureFormat Format { get; set; }

	public ushort Width { get; set; }

	public ushort Height { get; set; }

	public ushort Depth { get; set; } = 1;

	public ushort Stride { get; set; }

	public bool IsCube { get; set; }

	public bool AutoGenMips { get; set; }

	public byte MipLevels { get; set; }

	public byte[] Data { get; set; }

	public SceneView SourceView { get; set; }

	public bool CanGenerateMips => DDSIO.CanGenerateMips(this);

	private static bool CreateParallelBypass(int taskCount)
	{
		if (taskCount >= 16)
		{
			return Environment.ProcessorCount <= 2;
		}
		return true;
	}

	public static Texture Create(string name, ushort width, ushort height, TextureFormat format, byte[] data, bool genmips, TextureSamplerPreset sampler)
	{
		TextureFormats.ComputePitch(TextureFormats.GetDXGIFormat(format), width, height, out var rowPitch, out var _, 0u);
		Texture texture = new Texture();
		texture.Name = name;
		texture.Format = format;
		texture.Sampler = TextureSampler.GetPreset(sampler, genmips);
		texture.Width = width;
		texture.Height = height;
		texture.Depth = 1;
		texture.Stride = (ushort)rowPitch;
		texture.MipLevels = 1;
		texture.Data = data;
		if (genmips && texture.CanGenerateMips)
		{
			DDSIO.GenerateMips(texture);
		}
		return texture;
	}

	public static Texture CreateOnePx(Colour colour)
	{
		return Create("OnePixel", 1, 1, TextureFormat.A8B8G8R8, colour.ToArray(), genmips: false, TextureSamplerPreset.PointClamp);
	}

	public static Texture CreateChecker(ushort tilecount, ushort tilesize, uint colourA = 4278190080u, uint colourB = uint.MaxValue)
	{
		ushort num = (ushort)(tilecount * tilesize);
		int num2 = num * num;
		byte[] array = new byte[num2 * 4];
		for (int i = 0; i < num2; i++)
		{
			int i2 = i * 4;
			int num3 = i % num;
			int num4 = i / num;
			int num5 = num3 / tilesize + num4 / tilesize * (tilecount + 1);
			BufferUtil.WriteUint(array, i2, ((num5 & 1) == 0) ? colourA : colourB);
		}
		return Create($"Checker{tilecount}", num, num, TextureFormat.A8B8G8R8, array, genmips: true, TextureSamplerPreset.AnisotropicWrap);
	}

	public static Texture Create(string name, ushort width, ushort height, Func<int, int, uint> genfunc, bool mips = true)
	{
		int num = width * height;
		int num2 = num * 4;
		byte[] data = new byte[num2];
		if (CreateParallelBypass(num))
		{
			for (int i = 0; i < num; i++)
			{
				int i2 = i * 4;
				int arg = i % width;
				int arg2 = i / width;
				uint u = genfunc(arg, arg2);
				BufferUtil.WriteUint(data, i2, u);
			}
		}
		else
		{
			Parallel.For(0, num, CreateParallelOptions, (int num3) =>
			{
				int i3 = num3 * 4;
				int arg3 = num3 % width;
				int arg4 = num3 / width;
				uint u2 = genfunc(arg3, arg4);
				BufferUtil.WriteUint(data, i3, u2);
			});
		}
		return Create(name, width, height, TextureFormat.A8B8G8R8, data, mips, TextureSamplerPreset.AnisotropicWrap);
	}

	public static Texture Create(string name, ushort width, ushort height, Func<Vector2, Colour> genfunc, bool mips = true)
	{
		int num = width * height;
		int num2 = num * 4;
		byte[] data = new byte[num2];
		Vector2 uvf = Vector2.One / new Vector2((int)width, (int)height);
		if (CreateParallelBypass(num))
		{
			for (int i = 0; i < num; i++)
			{
				int i2 = i * 4;
				int num3 = i % width;
				int num4 = i / width;
				Vector2 arg = new Vector2(num3, num4) * uvf;
				Colour c = genfunc(arg);
				BufferUtil.WriteColour(data, i2, ref c);
			}
		}
		else
		{
			Parallel.For(0, num, CreateParallelOptions, (int num5) =>
			{
				int i3 = num5 * 4;
				int num6 = num5 % width;
				int num7 = num5 / width;
				Vector2 arg2 = new Vector2(num6, num7) * uvf;
				Colour c2 = genfunc(arg2);
				BufferUtil.WriteColour(data, i3, ref c2);
			});
		}
		return Create(name, width, height, TextureFormat.A8B8G8R8, data, mips, TextureSamplerPreset.AnisotropicWrap);
	}

	public static Texture Create(string name, ushort width, ushort height, Func<Vector2, float> genfunc)
	{
		int num = width * height;
		int num2 = num * 4;
		byte[] data = new byte[num2];
		Vector2 uvf = Vector2.One / new Vector2((int)width, (int)height);
		if (CreateParallelBypass(num))
		{
			for (int i = 0; i < num; i++)
			{
				int i2 = i * 4;
				int num3 = i % width;
				int num4 = i / width;
				Vector2 arg = new Vector2(num3, num4) * uvf;
				float f = genfunc(arg);
				BufferUtil.WriteSingle(data, i2, f);
			}
		}
		else
		{
			Parallel.For(0, num, CreateParallelOptions, (int num5) =>
			{
				int i3 = num5 * 4;
				int num6 = num5 % width;
				int num7 = num5 / width;
				Vector2 arg2 = new Vector2(num6, num7) * uvf;
				float f2 = genfunc(arg2);
				BufferUtil.WriteSingle(data, i3, f2);
			});
		}
		return Create(name, width, height, TextureFormat.R32F, data, genmips: false, TextureSamplerPreset.AnisotropicWrap);
	}

	public static Texture Create(string name, ushort width, ushort height, Func<Vector2, byte> genfunc, bool mips = true, TextureSamplerPreset sampler = TextureSamplerPreset.AnisotropicWrap)
	{
		int num = width * height;
		int num2 = num;
		byte[] data = new byte[num2];
		Vector2 uvf = Vector2.One / new Vector2((int)width, (int)height);
		if (CreateParallelBypass(num))
		{
			for (int i = 0; i < num; i++)
			{
				int num3 = i % width;
				int num4 = i / width;
				Vector2 arg = new Vector2(num3, num4) * uvf;
				byte b = genfunc(arg);
				data[i] = b;
			}
		}
		else
		{
			Parallel.For(0, num, CreateParallelOptions, (int num6) =>
			{
				int num5 = num6 % width;
				int num7 = num6 / width;
				Vector2 arg2 = new Vector2(num5, num7) * uvf;
				byte b2 = genfunc(arg2);
				data[num6] = b2;
			});
		}
		return Create(name, width, height, TextureFormat.L8, data, mips, sampler);
	}

	public static Texture CreateRGNormalmap(Texture t, bool hToA = false, bool hToB = true)
	{
		if (t == null)
		{
			return null;
		}
		byte[] array = CreateNormalmapData(t.Data, t.Width, t.Height, t.Format, hToA, hToB);
		if (array == null)
		{
			return null;
		}
		return Create(t.Name, t.Width, t.Height, TextureFormat.A8B8G8R8, array, genmips: true, TextureSamplerPreset.AnisotropicWrap);
	}

	public static Texture CreateRGBFromA8(Texture t)
	{
		if (t == null)
		{
			return null;
		}
		if (t.Format != TextureFormat.A8 && t.Format != TextureFormat.L8)
		{
			return null;
		}
		byte[] data = t.Data;
		ushort width = t.Width;
		ushort height = t.Height;
		int num = width * height;
		byte[] array = new byte[num * 4];
		for (int i = 0; i < num; i++)
		{
			byte b = data[i];
			Colour c = new Colour(b, b, b, byte.MaxValue);
			BufferUtil.WriteColour(array, i * 4, ref c);
		}
		return Create(t.Name, width, height, TextureFormat.A8B8G8R8, array, genmips: true, TextureSamplerPreset.AnisotropicWrap);
	}

	public static Texture CreateFromImageFile(string name, byte[] filedata)
	{
		using MemoryStream streamRef = new MemoryStream(filedata);
		using ImagingFactory2 factory = new ImagingFactory2();
		using BitmapDecoder bitmapDecoder = new BitmapDecoder(factory, streamRef, DecodeOptions.CacheOnDemand);
		FormatConverter formatConverter = new FormatConverter(factory);
		BitmapFrameDecode frame = bitmapDecoder.GetFrame(0);
		Guid format32bppRGBA = PixelFormat.Format32bppRGBA;
		BitmapDitherType dither = BitmapDitherType.None;
		BitmapPaletteType paletteTranslate = BitmapPaletteType.Custom;
		formatConverter.Initialize(frame, format32bppRGBA, dither, null, 0.0, paletteTranslate);
		int width = formatConverter.Size.Width;
		int height = formatConverter.Size.Height;
		int num = width * 4;
		byte[] array = new byte[height * num];
		formatConverter.CopyPixels(array, num);
		return new Texture
		{
			Format = TextureFormat.A8B8G8R8,
			Width = (ushort)width,
			Height = (ushort)height,
			Depth = 1,
			Stride = (ushort)num,
			MipLevels = 1,
			Data = array,
			Name = name,
			Sampler = TextureSampler.LinearClamp
		};
	}

	public static Texture CreateFromImageFile(string filename)
	{
		byte[] filedata = File.ReadAllBytes(filename);
		return CreateFromImageFile(Path.GetFileNameWithoutExtension(filename), filedata);
	}

	public static byte[] CreateNormalmapData(byte[] src, ushort w, ushort h, TextureFormat srcfmt, bool hToA, bool hToB, bool multithread = true)
	{
		if (src == null)
		{
			return null;
		}
		int num = w * h;
		byte[] data = new byte[num * 4];
		int srcbpp = 4;
		bool srcfloat = false;
		switch (srcfmt)
		{
		case TextureFormat.A8B8G8R8:
			srcbpp = 4;
			break;
		case TextureFormat.A8R8G8B8:
			srcbpp = 4;
			break;
		case TextureFormat.A8:
			srcbpp = 1;
			break;
		case TextureFormat.L8:
			srcbpp = 1;
			break;
		case TextureFormat.R8G8U:
			srcbpp = 2;
			break;
		case TextureFormat.R32F:
			srcbpp = 4;
			srcfloat = true;
			break;
		case TextureFormat.R32G32B32A32F:
			srcbpp = 16;
			srcfloat = true;
			break;
		default:
			return null;
		}
		int lx = w - 1;
		int ly = h - 1;
		if (!multithread || CreateParallelBypass(num))
		{
			for (int i = 0; i < num; i++)
			{
				calcNormal(i);
			}
		}
		else
		{
			Parallel.For(0, num, CreateParallelOptions, calcNormal);
		}
		return data;
		void calcNormal(int num3)
		{
			int num2 = num3 % w;
			int num4 = num3 / w;
			int num5 = ((num2 > 0) ? (num2 - 1) : lx);
			int num6 = ((num2 < lx) ? (num2 + 1) : 0);
			int num7 = ((num4 > 0) ? (num4 - 1) : ly);
			int num8 = ((num4 < ly) ? (num4 + 1) : 0);
			int num9 = num4 * w + num5;
			int num10 = num4 * w + num6;
			int num11 = num7 * w + num2;
			int num12 = num8 * w + num2;
			Colour c = default;
			if (srcfloat)
			{
				float component = BufferUtil.ReadSingle(src, num3 * srcbpp);
				float num13 = BufferUtil.ReadSingle(src, num9 * srcbpp);
				float num14 = BufferUtil.ReadSingle(src, num10 * srcbpp);
				float num15 = BufferUtil.ReadSingle(src, num11 * srcbpp);
				float num16 = BufferUtil.ReadSingle(src, num12 * srcbpp);
				float num17 = num14 - num13;
				float num18 = num16 - num15;
				c.R = Colour.ToByte(num17 * 0.5f + 0.5f);
				c.G = Colour.ToByte(num18 * 0.5f + 0.5f);
				c.B = (byte)(hToB ? Colour.ToByte(component) : 0);
				c.A = (hToA ? Colour.ToByte(component) : byte.MaxValue);
			}
			else
			{
				byte b = src[num3 * srcbpp];
				byte b2 = src[num9 * srcbpp];
				byte b3 = src[num10 * srcbpp];
				byte b4 = src[num11 * srcbpp];
				byte b5 = src[num12 * srcbpp];
				int num19 = b3 - b2;
				int num20 = b5 - b4;
				c.R = (byte)Math.Min(255, Math.Max(0, num19 + 128));
				c.G = (byte)Math.Min(255, Math.Max(0, num20 + 128));
				c.B = (byte)(hToB ? b : 0);
				c.A = (hToA ? b : byte.MaxValue);
			}
			BufferUtil.WriteColour(data, num3 * 4, ref c);
		}
	}

	public static bool IsPowerOfTwo(uint n)
	{
		if (n == 0)
		{
			return false;
		}
		return (n & (n - 1)) == 0;
	}

	public ColourF SampleABGR8(in Vector2 coord, TextureSamplerFilter type = TextureSamplerFilter.Linear)
	{
		if (Data == null)
		{
			return default;
		}
		if (Format != TextureFormat.A8B8G8R8)
		{
			return default;
		}
		switch (type)
		{
		case TextureSamplerFilter.Point:
		{
			Vector2 vector5 = (coord * new Vector2((int)Width, (int)Height)).Floor();
			int num5 = (int)vector5.X % Width;
			int num6 = (int)vector5.Y % Height;
			int i5 = (num5 + num6 * Width) * 4;
			return BufferUtil.ReadColour(Data, i5).ToColourF();
		}
		case TextureSamplerFilter.Linear:
		{
			Vector2 vector = coord * new Vector2((int)Width, (int)Height);
			Vector2 vector2 = vector.Floor();
			Vector2 vector3 = vector - vector2;
			Vector2 vector4 = Vector2.One - vector3;
			int num = (int)vector2.X % Width;
			int num2 = (int)vector2.Y % Height;
			if (num < 0)
			{
				num += Width;
			}
			if (num2 < 0)
			{
				num2 += Height;
			}
			int num3 = (num + 1) % Width;
			int num4 = (num2 + 1) % Height;
			int i = (num + num2 * Width) * 4;
			int i2 = (num + num4 * Width) * 4;
			int i3 = (num3 + num2 * Width) * 4;
			int i4 = (num3 + num4 * Width) * 4;
			ColourF colourF = BufferUtil.ReadColour(Data, i).ToColourF();
			ColourF colourF2 = BufferUtil.ReadColour(Data, i2).ToColourF();
			ColourF colourF3 = BufferUtil.ReadColour(Data, i3).ToColourF();
			ColourF colourF4 = BufferUtil.ReadColour(Data, i4).ToColourF();
			ColourF colourF5 = colourF * vector4.X + colourF3 * vector3.X;
			ColourF colourF6 = colourF2 * vector4.X + colourF4 * vector3.X;
			return colourF5 * vector4.Y + colourF6 * vector3.Y;
		}
		default:
			return default;
		}
	}

	public float SampleA8(in Vector2 coord, TextureSamplerFilter type = TextureSamplerFilter.Linear)
	{
		if (Data == null)
		{
			return 0f;
		}
		if (Format != TextureFormat.A8 && Format != TextureFormat.L8)
		{
			return 0f;
		}
		switch (type)
		{
		case TextureSamplerFilter.Point:
		{
			Vector2 vector5 = (coord * new Vector2((int)Width, (int)Height)).Floor();
			int num15 = (int)vector5.X % Width;
			int num16 = (int)vector5.Y % Height;
			int num17 = num15 + num16 * Width;
			return Colour.ToFloat(Data[num17]);
		}
		case TextureSamplerFilter.Linear:
		{
			Vector2 vector = coord * new Vector2((int)Width, (int)Height);
			Vector2 vector2 = vector.Floor();
			Vector2 vector3 = vector - vector2;
			Vector2 vector4 = Vector2.One - vector3;
			int num = (int)vector2.X % Width;
			int num2 = (int)vector2.Y % Height;
			if (num < 0)
			{
				num += Width;
			}
			if (num2 < 0)
			{
				num2 += Height;
			}
			int num3 = (num + 1) % Width;
			int num4 = (num2 + 1) % Height;
			int num5 = num + num2 * Width;
			int num6 = num + num4 * Width;
			int num7 = num3 + num2 * Width;
			int num8 = num3 + num4 * Width;
			float num9 = Colour.ToFloat(Data[num5]);
			float num10 = Colour.ToFloat(Data[num6]);
			float num11 = Colour.ToFloat(Data[num7]);
			float num12 = Colour.ToFloat(Data[num8]);
			float num13 = num9 * vector4.X + num11 * vector3.X;
			float num14 = num10 * vector4.X + num12 * vector3.X;
			return num13 * vector4.Y + num14 * vector3.Y;
		}
		default:
			return 0f;
		}
	}

	public double SampleA8(double u, double v)
	{
		if (Data == null)
		{
			return 0.0;
		}
		if (Format != TextureFormat.A8 && Format != TextureFormat.L8)
		{
			return 0.0;
		}
		double num = u * (double)(int)Width;
		double num2 = v * (double)(int)Height;
		double num3 = Math.Floor(num);
		double num4 = Math.Floor(num2);
		double num5 = num - num3;
		double num6 = num2 - num4;
		double num7 = 1.0 - num5;
		double num8 = 1.0 - num6;
		int num9 = (int)num3 % Width;
		int num10 = (int)num4 % Height;
		if (num9 < 0)
		{
			num9 += Width;
		}
		if (num10 < 0)
		{
			num10 += Height;
		}
		int num11 = (num9 + 1) % Width;
		int num12 = (num10 + 1) % Height;
		int num13 = num9 + num10 * Width;
		int num14 = num9 + num12 * Width;
		int num15 = num11 + num10 * Width;
		int num16 = num11 + num12 * Width;
		float num17 = Colour.ToFloat(Data[num13]);
		float num18 = Colour.ToFloat(Data[num14]);
		float num19 = Colour.ToFloat(Data[num15]);
		float num20 = Colour.ToFloat(Data[num16]);
		double num21 = (double)num17 * num7 + (double)num19 * num5;
		double num22 = (double)num18 * num7 + (double)num20 * num5;
		return num21 * num8 + num22 * num6;
	}

	public double SampleA8Bicubic(double u, double v)
	{
		if (Data == null)
		{
			return 0.0;
		}
		if (Format != TextureFormat.A8 && Format != TextureFormat.L8)
		{
			return 0.0;
		}
		double num = u * (double)(int)Width;
		double num2 = v * (double)(int)Height;
		double num3 = Math.Floor(num);
		double num4 = Math.Floor(num2);
		double x = num - num3;
		double y = num2 - num4;
		int num5 = ((int)num3 - 1) % Width;
		int num6 = ((int)num4 - 1) % Height;
		if (num5 < 0)
		{
			num5 += Width;
		}
		if (num6 < 0)
		{
			num6 += Height;
		}
		int num7 = (num5 + 1) % Width;
		int num8 = (num5 + 2) % Width;
		int num9 = (num5 + 3) % Width;
		int num10 = num6 * Width;
		int num11 = (num6 + 1) % Height * Width;
		int num12 = (num6 + 2) % Height * Width;
		int num13 = (num6 + 3) % Height * Width;
		Matrix4x4 h = default;
		h.M11 = Colour.ToFloat(Data[num10 + num5]);
		h.M21 = Colour.ToFloat(Data[num10 + num7]);
		h.M31 = Colour.ToFloat(Data[num10 + num8]);
		h.M41 = Colour.ToFloat(Data[num10 + num9]);
		h.M12 = Colour.ToFloat(Data[num11 + num5]);
		h.M22 = Colour.ToFloat(Data[num11 + num7]);
		h.M32 = Colour.ToFloat(Data[num11 + num8]);
		h.M42 = Colour.ToFloat(Data[num11 + num9]);
		h.M13 = Colour.ToFloat(Data[num12 + num5]);
		h.M23 = Colour.ToFloat(Data[num12 + num7]);
		h.M33 = Colour.ToFloat(Data[num12 + num8]);
		h.M43 = Colour.ToFloat(Data[num12 + num9]);
		h.M14 = Colour.ToFloat(Data[num13 + num5]);
		h.M24 = Colour.ToFloat(Data[num13 + num7]);
		h.M34 = Colour.ToFloat(Data[num13 + num8]);
		h.M44 = Colour.ToFloat(Data[num13 + num9]);
		return Matrix4x4Ext.BicubicInterpolate(in h, x, y);
	}

	public float SampleA8Bicubic(float u, float v)
	{
		if (Data == null)
		{
			return 0f;
		}
		if (Format != TextureFormat.A8 && Format != TextureFormat.L8)
		{
			return 0f;
		}
		float num = u * (float)(int)Width;
		float num2 = v * (float)(int)Height;
		float num3 = MathF.Floor(num);
		float num4 = MathF.Floor(num2);
		float x = num - num3;
		float y = num2 - num4;
		int num5 = ((int)num3 - 1) % Width;
		int num6 = ((int)num4 - 1) % Height;
		if (num5 < 0)
		{
			num5 += Width;
		}
		if (num6 < 0)
		{
			num6 += Height;
		}
		int num7 = (num5 + 1) % Width;
		int num8 = (num5 + 2) % Width;
		int num9 = (num5 + 3) % Width;
		int num10 = num6 * Width;
		int num11 = (num6 + 1) % Height * Width;
		int num12 = (num6 + 2) % Height * Width;
		int num13 = (num6 + 3) % Height * Width;
		Matrix4x4 h = default;
		h.M11 = Colour.ToFloat(Data[num10 + num5]);
		h.M21 = Colour.ToFloat(Data[num10 + num7]);
		h.M31 = Colour.ToFloat(Data[num10 + num8]);
		h.M41 = Colour.ToFloat(Data[num10 + num9]);
		h.M12 = Colour.ToFloat(Data[num11 + num5]);
		h.M22 = Colour.ToFloat(Data[num11 + num7]);
		h.M32 = Colour.ToFloat(Data[num11 + num8]);
		h.M42 = Colour.ToFloat(Data[num11 + num9]);
		h.M13 = Colour.ToFloat(Data[num12 + num5]);
		h.M23 = Colour.ToFloat(Data[num12 + num7]);
		h.M33 = Colour.ToFloat(Data[num12 + num8]);
		h.M43 = Colour.ToFloat(Data[num12 + num9]);
		h.M14 = Colour.ToFloat(Data[num13 + num5]);
		h.M24 = Colour.ToFloat(Data[num13 + num7]);
		h.M34 = Colour.ToFloat(Data[num13 + num8]);
		h.M44 = Colour.ToFloat(Data[num13 + num9]);
		return Matrix4x4Ext.BicubicInterpolate(in h, x, y);
	}

	public virtual void Read(MetaNodeReader reader)
	{
		Name = reader.ReadString("Name");
		if (!string.IsNullOrEmpty(Name))
		{
			byte[] array = reader.ReadExternal(Name + ".dds");
			Texture texture = ((array != null) ? DDSIO.GetTexture(array) : null);
			if (texture != null)
			{
				Format = texture.Format;
				Width = texture.Width;
				Height = texture.Height;
				Depth = texture.Depth;
				Stride = texture.Stride;
				MipLevels = texture.MipLevels;
				Data = texture.Data;
			}
		}
	}

	public virtual void Write(MetaNodeWriter writer)
	{
		if (!string.IsNullOrEmpty(Name))
		{
			writer.WriteString("Name", Name);
			byte[] array = ((Data != null) ? DDSIO.GetDDSFile(this) : null);
			if (array != null)
			{
				writer.WriteExternal(Name + ".dds", array);
			}
		}
	}
}
