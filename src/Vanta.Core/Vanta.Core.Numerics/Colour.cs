using System;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using SharpDX.Mathematics.Interop;

namespace Vanta.Core.Numerics;

[StructLayout(LayoutKind.Sequential, Size = 4)]
public struct Colour : IEquatable<Colour>, IFormattable
{
	private const string toStringFormat = "A:{0} R:{1} G:{2} B:{3}";

	public byte R;

	public byte G;

	public byte B;

	public byte A;

	public static readonly Colour Zero = FromBgra(0);

	public static readonly Colour Transparent = FromBgra(0);

	public static readonly Colour AliceBlue = FromBgra(4293982463u);

	public static readonly Colour AntiqueWhite = FromBgra(4294634455u);

	public static readonly Colour Aqua = FromBgra(4278255615u);

	public static readonly Colour Aquamarine = FromBgra(4286578644u);

	public static readonly Colour Azure = FromBgra(4293984255u);

	public static readonly Colour Beige = FromBgra(4294309340u);

	public static readonly Colour Bisque = FromBgra(4294960324u);

	public static readonly Colour Black = FromBgra(4278190080u);

	public static readonly Colour BlanchedAlmond = FromBgra(4294962125u);

	public static readonly Colour Blue = FromBgra(4278190335u);

	public static readonly Colour BlueViolet = FromBgra(4287245282u);

	public static readonly Colour Brown = FromBgra(4289014314u);

	public static readonly Colour BurlyWood = FromBgra(4292786311u);

	public static readonly Colour CadetBlue = FromBgra(4284456608u);

	public static readonly Colour Chartreuse = FromBgra(4286578432u);

	public static readonly Colour Chocolate = FromBgra(4291979550u);

	public static readonly Colour Coral = FromBgra(4294934352u);

	public static readonly Colour CornflowerBlue = FromBgra(4284782061u);

	public static readonly Colour Cornsilk = FromBgra(4294965468u);

	public static readonly Colour Crimson = FromBgra(4292613180u);

	public static readonly Colour Cyan = FromBgra(4278255615u);

	public static readonly Colour DarkBlue = FromBgra(4278190219u);

	public static readonly Colour DarkCyan = FromBgra(4278225803u);

	public static readonly Colour DarkGoldenrod = FromBgra(4290283019u);

	public static readonly Colour DarkGray = FromBgra(4289309097u);

	public static readonly Colour DarkGreen = FromBgra(4278215680u);

	public static readonly Colour DarkKhaki = FromBgra(4290623339u);

	public static readonly Colour DarkMagenta = FromBgra(4287299723u);

	public static readonly Colour DarkOliveGreen = FromBgra(4283788079u);

	public static readonly Colour DarkOrange = FromBgra(4294937600u);

	public static readonly Colour DarkOrchid = FromBgra(4288230092u);

	public static readonly Colour DarkRed = FromBgra(4287299584u);

	public static readonly Colour DarkSalmon = FromBgra(4293498490u);

	public static readonly Colour DarkSeaGreen = FromBgra(4287609995u);

	public static readonly Colour DarkSlateBlue = FromBgra(4282924427u);

	public static readonly Colour DarkSlateGray = FromBgra(4281290575u);

	public static readonly Colour DarkTurquoise = FromBgra(4278243025u);

	public static readonly Colour DarkViolet = FromBgra(4287889619u);

	public static readonly Colour DeepPink = FromBgra(4294907027u);

	public static readonly Colour DeepSkyBlue = FromBgra(4278239231u);

	public static readonly Colour DimGray = FromBgra(4285098345u);

	public static readonly Colour DodgerBlue = FromBgra(4280193279u);

	public static readonly Colour Firebrick = FromBgra(4289864226u);

	public static readonly Colour FloralWhite = FromBgra(4294966000u);

	public static readonly Colour ForestGreen = FromBgra(4280453922u);

	public static readonly Colour Fuchsia = FromBgra(4294902015u);

	public static readonly Colour Gainsboro = FromBgra(4292664540u);

	public static readonly Colour GhostWhite = FromBgra(4294506751u);

	public static readonly Colour Gold = FromBgra(4294956800u);

	public static readonly Colour Goldenrod = FromBgra(4292519200u);

	public static readonly Colour Gray = FromBgra(4286611584u);

	public static readonly Colour Green = FromBgra(4278222848u);

	public static readonly Colour GreenYellow = FromBgra(4289593135u);

	public static readonly Colour Honeydew = FromBgra(4293984240u);

	public static readonly Colour HotPink = FromBgra(4294928820u);

	public static readonly Colour IndianRed = FromBgra(4291648604u);

	public static readonly Colour Indigo = FromBgra(4283105410u);

	public static readonly Colour Ivory = FromBgra(4294967280u);

	public static readonly Colour Khaki = FromBgra(4293977740u);

	public static readonly Colour Lavender = FromBgra(4293322490u);

	public static readonly Colour LavenderBlush = FromBgra(4294963445u);

	public static readonly Colour LawnGreen = FromBgra(4286381056u);

	public static readonly Colour LemonChiffon = FromBgra(4294965965u);

	public static readonly Colour LightBlue = FromBgra(4289583334u);

	public static readonly Colour LightCoral = FromBgra(4293951616u);

	public static readonly Colour LightCyan = FromBgra(4292935679u);

	public static readonly Colour LightGoldenrodYellow = FromBgra(4294638290u);

	public static readonly Colour LightGray = FromBgra(4292072403u);

	public static readonly Colour LightGreen = FromBgra(4287688336u);

	public static readonly Colour LightPink = FromBgra(4294948545u);

	public static readonly Colour LightSalmon = FromBgra(4294942842u);

	public static readonly Colour LightSeaGreen = FromBgra(4280332970u);

	public static readonly Colour LightSkyBlue = FromBgra(4287090426u);

	public static readonly Colour LightSlateGray = FromBgra(4286023833u);

	public static readonly Colour LightSteelBlue = FromBgra(4289774814u);

	public static readonly Colour LightYellow = FromBgra(4294967264u);

	public static readonly Colour Lime = FromBgra(4278255360u);

	public static readonly Colour LimeGreen = FromBgra(4281519410u);

	public static readonly Colour Linen = FromBgra(4294635750u);

	public static readonly Colour Magenta = FromBgra(4294902015u);

	public static readonly Colour Maroon = FromBgra(4286578688u);

	public static readonly Colour MediumAquamarine = FromBgra(4284927402u);

	public static readonly Colour MediumBlue = FromBgra(4278190285u);

	public static readonly Colour MediumOrchid = FromBgra(4290401747u);

	public static readonly Colour MediumPurple = FromBgra(4287852763u);

	public static readonly Colour MediumSeaGreen = FromBgra(4282168177u);

	public static readonly Colour MediumSlateBlue = FromBgra(4286277870u);

	public static readonly Colour MediumSpringGreen = FromBgra(4278254234u);

	public static readonly Colour MediumTurquoise = FromBgra(4282962380u);

	public static readonly Colour MediumVioletRed = FromBgra(4291237253u);

	public static readonly Colour MidnightBlue = FromBgra(4279834992u);

	public static readonly Colour MintCream = FromBgra(4294311930u);

	public static readonly Colour MistyRose = FromBgra(4294960353u);

	public static readonly Colour Moccasin = FromBgra(4294960309u);

	public static readonly Colour NavajoWhite = FromBgra(4294958765u);

	public static readonly Colour Navy = FromBgra(4278190208u);

	public static readonly Colour OldLace = FromBgra(4294833638u);

	public static readonly Colour Olive = FromBgra(4286611456u);

	public static readonly Colour OliveDrab = FromBgra(4285238819u);

	public static readonly Colour Orange = FromBgra(4294944000u);

	public static readonly Colour OrangeRed = FromBgra(4294919424u);

	public static readonly Colour Orchid = FromBgra(4292505814u);

	public static readonly Colour PaleGoldenrod = FromBgra(4293847210u);

	public static readonly Colour PaleGreen = FromBgra(4288215960u);

	public static readonly Colour PaleTurquoise = FromBgra(4289720046u);

	public static readonly Colour PaleVioletRed = FromBgra(4292571283u);

	public static readonly Colour PapayaWhip = FromBgra(4294963157u);

	public static readonly Colour PeachPuff = FromBgra(4294957753u);

	public static readonly Colour Peru = FromBgra(4291659071u);

	public static readonly Colour Pink = FromBgra(4294951115u);

	public static readonly Colour Plum = FromBgra(4292714717u);

	public static readonly Colour PowderBlue = FromBgra(4289781990u);

	public static readonly Colour Purple = FromBgra(4286578816u);

	public static readonly Colour Red = FromBgra(4294901760u);

	public static readonly Colour RosyBrown = FromBgra(4290547599u);

	public static readonly Colour RoyalBlue = FromBgra(4282477025u);

	public static readonly Colour SaddleBrown = FromBgra(4287317267u);

	public static readonly Colour Salmon = FromBgra(4294606962u);

	public static readonly Colour SandyBrown = FromBgra(4294222944u);

	public static readonly Colour SeaGreen = FromBgra(4281240407u);

	public static readonly Colour SeaShell = FromBgra(4294964718u);

	public static readonly Colour Sienna = FromBgra(4288696877u);

	public static readonly Colour Silver = FromBgra(4290822336u);

	public static readonly Colour SkyBlue = FromBgra(4287090411u);

	public static readonly Colour SlateBlue = FromBgra(4285160141u);

	public static readonly Colour SlateGray = FromBgra(4285563024u);

	public static readonly Colour Snow = FromBgra(4294966010u);

	public static readonly Colour SpringGreen = FromBgra(4278255487u);

	public static readonly Colour SteelBlue = FromBgra(4282811060u);

	public static readonly Colour Tan = FromBgra(4291998860u);

	public static readonly Colour Teal = FromBgra(4278222976u);

	public static readonly Colour Thistle = FromBgra(4292394968u);

	public static readonly Colour Tomato = FromBgra(4294927175u);

	public static readonly Colour Turquoise = FromBgra(4282441936u);

	public static readonly Colour Violet = FromBgra(4293821166u);

	public static readonly Colour Wheat = FromBgra(4294303411u);

	public static readonly Colour White = FromBgra(uint.MaxValue);

	public static readonly Colour WhiteSmoke = FromBgra(4294309365u);

	public static readonly Colour Yellow = FromBgra(4294967040u);

	public static readonly Colour YellowGreen = FromBgra(4288335154u);

	public byte this[int index]
	{
		get
		{
			return index switch
			{
				0 => R, 
				1 => G, 
				2 => B, 
				3 => A, 
				_ => throw new ArgumentOutOfRangeException("index", "Indices for Colour run from 0 to 3, inclusive."), 
			};
		}
		set
		{
			switch (index)
			{
			case 0:
				R = value;
				break;
			case 1:
				G = value;
				break;
			case 2:
				B = value;
				break;
			case 3:
				A = value;
				break;
			default:
				throw new ArgumentOutOfRangeException("index", "Indices for Colour run from 0 to 3, inclusive.");
			}
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Colour(byte value)
	{
		A = (R = (G = (B = value)));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Colour(float value)
	{
		A = (R = (G = (B = ToByte(value))));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Colour(byte red, byte green, byte blue, byte alpha)
	{
		R = red;
		G = green;
		B = blue;
		A = alpha;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Colour(byte red, byte green, byte blue)
	{
		R = red;
		G = green;
		B = blue;
		A = byte.MaxValue;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Colour(int red, int green, int blue, int alpha)
	{
		R = ToByte(red);
		G = ToByte(green);
		B = ToByte(blue);
		A = ToByte(alpha);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Colour(int red, int green, int blue)
		: this(red, green, blue, 255)
	{
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Colour(float red, float green, float blue, float alpha)
	{
		R = ToByte(red);
		G = ToByte(green);
		B = ToByte(blue);
		A = ToByte(alpha);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Colour(float red, float green, float blue)
	{
		R = ToByte(red);
		G = ToByte(green);
		B = ToByte(blue);
		A = byte.MaxValue;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Colour(Vector4 value)
	{
		R = ToByte(value.X);
		G = ToByte(value.Y);
		B = ToByte(value.Z);
		A = ToByte(value.W);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Colour(Vector3 value, float alpha)
	{
		R = ToByte(value.X);
		G = ToByte(value.Y);
		B = ToByte(value.Z);
		A = ToByte(alpha);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Colour(Vector3 value)
	{
		R = ToByte(value.X);
		G = ToByte(value.Y);
		B = ToByte(value.Z);
		A = byte.MaxValue;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Colour(uint rgba)
	{
		A = (byte)((rgba >> 24) & 0xFF);
		B = (byte)((rgba >> 16) & 0xFF);
		G = (byte)((rgba >> 8) & 0xFF);
		R = (byte)(rgba & 0xFF);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Colour(int rgba)
	{
		A = (byte)((rgba >> 24) & 0xFF);
		B = (byte)((rgba >> 16) & 0xFF);
		G = (byte)((rgba >> 8) & 0xFF);
		R = (byte)(rgba & 0xFF);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Colour(float[] values)
	{
		if (values == null)
		{
			throw new ArgumentNullException("values");
		}
		if (values.Length != 4)
		{
			throw new ArgumentOutOfRangeException("values", "There must be four and only four input values for Colour.");
		}
		R = ToByte(values[0]);
		G = ToByte(values[1]);
		B = ToByte(values[2]);
		A = ToByte(values[3]);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Colour(byte[] values)
	{
		if (values == null)
		{
			throw new ArgumentNullException("values");
		}
		if (values.Length != 4)
		{
			throw new ArgumentOutOfRangeException("values", "There must be four and only four input values for Colour.");
		}
		R = values[0];
		G = values[1];
		B = values[2];
		A = values[3];
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public int ToBgra()
	{
		return B | (G << 8) | (R << 16) | (A << 24);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public int ToRgba()
	{
		return R | (G << 8) | (B << 16) | (A << 24);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public int ToAbgr()
	{
		return A | (B << 8) | (G << 16) | (R << 24);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3 ToVector3()
	{
		return new Vector3((float)(int)R / 255f, (float)(int)G / 255f, (float)(int)B / 255f);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector4 ToVector4()
	{
		return new Vector4((float)(int)R / 255f, (float)(int)G / 255f, (float)(int)B / 255f, (float)(int)A / 255f);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public byte[] ToArray()
	{
		return new byte[4] { R, G, B, A };
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public float GetBrightness()
	{
		float num = (float)(int)R / 255f;
		float num2 = (float)(int)G / 255f;
		float num3 = (float)(int)B / 255f;
		float num4 = num;
		float num5 = num;
		if (num2 > num4)
		{
			num4 = num2;
		}
		if (num3 > num4)
		{
			num4 = num3;
		}
		if (num2 < num5)
		{
			num5 = num2;
		}
		if (num3 < num5)
		{
			num5 = num3;
		}
		return (num4 + num5) / 2f;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public float GetHue()
	{
		if (R == G && G == B)
		{
			return 0f;
		}
		float num = (float)(int)R / 255f;
		float num2 = (float)(int)G / 255f;
		float num3 = (float)(int)B / 255f;
		float num4 = 0f;
		float num5 = num;
		float num6 = num;
		if (num2 > num5)
		{
			num5 = num2;
		}
		if (num3 > num5)
		{
			num5 = num3;
		}
		if (num2 < num6)
		{
			num6 = num2;
		}
		if (num3 < num6)
		{
			num6 = num3;
		}
		float num7 = num5 - num6;
		if (num == num5)
		{
			num4 = (num2 - num3) / num7;
		}
		else if (num2 == num5)
		{
			num4 = 2f + (num3 - num) / num7;
		}
		else if (num3 == num5)
		{
			num4 = 4f + (num - num2) / num7;
		}
		num4 *= 60f;
		if (num4 < 0f)
		{
			num4 += 360f;
		}
		return num4;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public float GetSaturation()
	{
		float num = (float)(int)R / 255f;
		float num2 = (float)(int)G / 255f;
		float num3 = (float)(int)B / 255f;
		float result = 0f;
		float num4 = num;
		float num5 = num;
		if (num2 > num4)
		{
			num4 = num2;
		}
		if (num3 > num4)
		{
			num4 = num3;
		}
		if (num2 < num5)
		{
			num5 = num2;
		}
		if (num3 < num5)
		{
			num5 = num3;
		}
		if (num4 != num5)
		{
			result = ((!((double)((num4 + num5) / 2f) <= 0.5)) ? ((num4 - num5) / (2f - num4 - num5)) : ((num4 - num5) / (num4 + num5)));
		}
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void Add(ref Colour left, ref Colour right, out Colour result)
	{
		result.A = (byte)(left.A + right.A);
		result.R = (byte)(left.R + right.R);
		result.G = (byte)(left.G + right.G);
		result.B = (byte)(left.B + right.B);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Colour Add(Colour left, Colour right)
	{
		return new Colour(left.R + right.R, left.G + right.G, left.B + right.B, left.A + right.A);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void Subtract(ref Colour left, ref Colour right, out Colour result)
	{
		result.A = (byte)(left.A - right.A);
		result.R = (byte)(left.R - right.R);
		result.G = (byte)(left.G - right.G);
		result.B = (byte)(left.B - right.B);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Colour Subtract(Colour left, Colour right)
	{
		return new Colour(left.R - right.R, left.G - right.G, left.B - right.B, left.A - right.A);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void Modulate(ref Colour left, ref Colour right, out Colour result)
	{
		result.A = (byte)((float)(left.A * right.A) / 255f);
		result.R = (byte)((float)(left.R * right.R) / 255f);
		result.G = (byte)((float)(left.G * right.G) / 255f);
		result.B = (byte)((float)(left.B * right.B) / 255f);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Colour Modulate(Colour left, Colour right)
	{
		return new Colour(left.R * right.R, left.G * right.G, left.B * right.B, left.A * right.A);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void Scale(ref Colour value, float scale, out Colour result)
	{
		result.A = (byte)((float)(int)value.A * scale);
		result.R = (byte)((float)(int)value.R * scale);
		result.G = (byte)((float)(int)value.G * scale);
		result.B = (byte)((float)(int)value.B * scale);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Colour Scale(Colour value, float scale)
	{
		return new Colour((byte)((float)(int)value.R * scale), (byte)((float)(int)value.G * scale), (byte)((float)(int)value.B * scale), (byte)((float)(int)value.A * scale));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void Negate(ref Colour value, out Colour result)
	{
		result.A = (byte)(255 - value.A);
		result.R = (byte)(255 - value.R);
		result.G = (byte)(255 - value.G);
		result.B = (byte)(255 - value.B);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Colour Negate(Colour value)
	{
		return new Colour(255 - value.R, 255 - value.G, 255 - value.B, 255 - value.A);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void Clamp(ref Colour value, ref Colour min, ref Colour max, out Colour result)
	{
		byte a = value.A;
		a = ((a > max.A) ? max.A : a);
		a = ((a < min.A) ? min.A : a);
		byte r = value.R;
		r = ((r > max.R) ? max.R : r);
		r = ((r < min.R) ? min.R : r);
		byte g = value.G;
		g = ((g > max.G) ? max.G : g);
		g = ((g < min.G) ? min.G : g);
		byte b = value.B;
		b = ((b > max.B) ? max.B : b);
		b = ((b < min.B) ? min.B : b);
		result = new Colour(r, g, b, a);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void Premultiply(ref Colour value, out Colour result)
	{
		float num = (float)(int)value.A / 65025f;
		result.A = value.A;
		result.R = ToByte((float)(int)value.R * num);
		result.G = ToByte((float)(int)value.G * num);
		result.B = ToByte((float)(int)value.B * num);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Colour Premultiply(Colour value)
	{
		Premultiply(ref value, out var result);
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Colour FromBgra(int colour)
	{
		return new Colour((byte)((colour >> 16) & 0xFF), (byte)((colour >> 8) & 0xFF), (byte)(colour & 0xFF), (byte)((colour >> 24) & 0xFF));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Colour FromBgra(uint colour)
	{
		return FromBgra((int)colour);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Colour FromAbgr(int colour)
	{
		return new Colour((byte)(colour >> 24), (byte)(colour >> 16), (byte)(colour >> 8), (byte)colour);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Colour FromAbgr(uint colour)
	{
		return FromAbgr((int)colour);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Colour FromRgba(int colour)
	{
		return new Colour(colour);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Colour FromRgba(uint colour)
	{
		return new Colour(colour);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Colour Clamp(Colour value, Colour min, Colour max)
	{
		Clamp(ref value, ref min, ref max, out var result);
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void Lerp(ref Colour start, ref Colour end, float amount, out Colour result)
	{
		result.R = FloatUtil.Lerp(start.R, end.R, amount);
		result.G = FloatUtil.Lerp(start.G, end.G, amount);
		result.B = FloatUtil.Lerp(start.B, end.B, amount);
		result.A = FloatUtil.Lerp(start.A, end.A, amount);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Colour Lerp(Colour start, Colour end, float amount)
	{
		Lerp(ref start, ref end, amount, out var result);
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void SmoothStep(ref Colour start, ref Colour end, float amount, out Colour result)
	{
		amount = FloatUtil.SmoothStep(amount);
		Lerp(ref start, ref end, amount, out result);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Colour SmoothStep(Colour start, Colour end, float amount)
	{
		SmoothStep(ref start, ref end, amount, out var result);
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void Max(ref Colour left, ref Colour right, out Colour result)
	{
		result.A = ((left.A > right.A) ? left.A : right.A);
		result.R = ((left.R > right.R) ? left.R : right.R);
		result.G = ((left.G > right.G) ? left.G : right.G);
		result.B = ((left.B > right.B) ? left.B : right.B);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Colour Max(Colour left, Colour right)
	{
		Max(ref left, ref right, out var result);
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void Min(ref Colour left, ref Colour right, out Colour result)
	{
		result.A = ((left.A < right.A) ? left.A : right.A);
		result.R = ((left.R < right.R) ? left.R : right.R);
		result.G = ((left.G < right.G) ? left.G : right.G);
		result.B = ((left.B < right.B) ? left.B : right.B);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Colour Min(Colour left, Colour right)
	{
		Min(ref left, ref right, out var result);
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void AdjustContrast(ref Colour value, float contrast, out Colour result)
	{
		result.A = value.A;
		result.R = ToByte(0.5f + contrast * ((float)(int)value.R / 255f - 0.5f));
		result.G = ToByte(0.5f + contrast * ((float)(int)value.G / 255f - 0.5f));
		result.B = ToByte(0.5f + contrast * ((float)(int)value.B / 255f - 0.5f));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Colour AdjustContrast(Colour value, float contrast)
	{
		return new Colour(ToByte(0.5f + contrast * ((float)(int)value.R / 255f - 0.5f)), ToByte(0.5f + contrast * ((float)(int)value.G / 255f - 0.5f)), ToByte(0.5f + contrast * ((float)(int)value.B / 255f - 0.5f)), value.A);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void AdjustSaturation(ref Colour value, float saturation, out Colour result)
	{
		float num = (float)(int)value.R / 255f * 0.2125f + (float)(int)value.G / 255f * 0.7154f + (float)(int)value.B / 255f * 0.0721f;
		result.A = value.A;
		result.R = ToByte(num + saturation * ((float)(int)value.R / 255f - num));
		result.G = ToByte(num + saturation * ((float)(int)value.G / 255f - num));
		result.B = ToByte(num + saturation * ((float)(int)value.B / 255f - num));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Colour AdjustSaturation(Colour value, float saturation)
	{
		float num = (float)(int)value.R / 255f * 0.2125f + (float)(int)value.G / 255f * 0.7154f + (float)(int)value.B / 255f * 0.0721f;
		return new Colour(ToByte(num + saturation * ((float)(int)value.R / 255f - num)), ToByte(num + saturation * ((float)(int)value.G / 255f - num)), ToByte(num + saturation * ((float)(int)value.B / 255f - num)), value.A);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Colour operator +(Colour left, Colour right)
	{
		return new Colour(left.R + right.R, left.G + right.G, left.B + right.B, left.A + right.A);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Colour operator +(Colour value)
	{
		return value;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Colour operator -(Colour left, Colour right)
	{
		return new Colour(left.R - right.R, left.G - right.G, left.B - right.B, left.A - right.A);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Colour operator -(Colour value)
	{
		return new Colour(-value.R, -value.G, -value.B, -value.A);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Colour operator *(float scale, Colour value)
	{
		return new Colour((byte)((float)(int)value.R * scale), (byte)((float)(int)value.G * scale), (byte)((float)(int)value.B * scale), (byte)((float)(int)value.A * scale));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Colour operator *(Colour value, float scale)
	{
		return new Colour((byte)((float)(int)value.R * scale), (byte)((float)(int)value.G * scale), (byte)((float)(int)value.B * scale), (byte)((float)(int)value.A * scale));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Colour operator *(Colour left, Colour right)
	{
		return new Colour((byte)((float)(left.R * right.R) / 255f), (byte)((float)(left.G * right.G) / 255f), (byte)((float)(left.B * right.B) / 255f), (byte)((float)(left.A * right.A) / 255f));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool operator ==(Colour left, Colour right)
	{
		return left.Equals(ref right);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool operator !=(Colour left, Colour right)
	{
		return !left.Equals(ref right);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static explicit operator Vector3(Colour value)
	{
		return new Vector3((float)(int)value.R / 255f, (float)(int)value.G / 255f, (float)(int)value.B / 255f);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static explicit operator Vector4(Colour value)
	{
		return new Vector4((float)(int)value.R / 255f, (float)(int)value.G / 255f, (float)(int)value.B / 255f, (float)(int)value.A / 255f);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public ColourF ToColourF()
	{
		return new ColourF((float)(int)R / 255f, (float)(int)G / 255f, (float)(int)B / 255f, (float)(int)A / 255f);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static implicit operator ColourF(Colour value)
	{
		return value.ToColourF();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static implicit operator RawColor4(Colour value)
	{
		return value.ToColourF();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static implicit operator RawColorBGRA(Colour value)
	{
		return new RawColorBGRA(value.B, value.G, value.R, value.A);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static implicit operator RawColor4?(Colour value)
	{
		return value.ToColourF();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static explicit operator Colour(Vector3 value)
	{
		return new Colour(value.X, value.Y, value.Z, 1f);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static explicit operator Colour(Vector4 value)
	{
		return new Colour(value.X, value.Y, value.Z, value.W);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static explicit operator Colour(ColourF value)
	{
		return new Colour(value.Red, value.Green, value.Blue, value.Alpha);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static explicit operator int(Colour value)
	{
		return value.ToRgba();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static explicit operator Colour(int value)
	{
		return new Colour(value);
	}

	public override string ToString()
	{
		return ToString(CultureInfo.CurrentCulture);
	}

	public string ToString(string format)
	{
		return ToString(format, CultureInfo.CurrentCulture);
	}

	public string ToString(IFormatProvider formatProvider)
	{
		InlineArray4<object> buffer = default;
		buffer[0] = A;
		buffer[1] = R;
		buffer[2] = G;
		buffer[3] = B;
		return string.Format(formatProvider, "A:{0} R:{1} G:{2} B:{3}", (ReadOnlySpan<object?>)buffer);
	}

	public string ToString(string format, IFormatProvider formatProvider)
	{
		if (format == null)
		{
			return ToString(formatProvider);
		}
		InlineArray4<object> buffer = default;
		buffer[0] = A.ToString(format, formatProvider);
		buffer[1] = R.ToString(format, formatProvider);
		buffer[2] = G.ToString(format, formatProvider);
		buffer[3] = B.ToString(format, formatProvider);
		return string.Format(formatProvider, "A:{0} R:{1} G:{2} B:{3}", (ReadOnlySpan<object?>)buffer);
	}

	public override int GetHashCode()
	{
		return (((((R.GetHashCode() * 397) ^ G.GetHashCode()) * 397) ^ B.GetHashCode()) * 397) ^ A.GetHashCode();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Equals(ref Colour other)
	{
		if (R == other.R && G == other.G && B == other.B)
		{
			return A == other.A;
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Equals(Colour other)
	{
		return Equals(ref other);
	}

	public override bool Equals(object value)
	{
		if (!(value is Colour other))
		{
			return false;
		}
		return Equals(ref other);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static byte ToByte(float component)
	{
		return ToByte((int)(component * 255f));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static byte ToByte(int value)
	{
		return (byte)((value >= 0) ? ((value > 255) ? 255u : ((uint)value)) : 0u);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float ToFloat(byte value)
	{
		return (float)(int)value / 255f;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Colour FromHSB(float hue, float saturation, float brightness, int alpha = 255)
	{
		ColourF colourF = ColourF.FromHSB(hue, saturation, brightness);
		Colour result = new Colour(colourF.Red, colourF.Green, colourF.Blue);
		result.A = (byte)alpha;
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Colour FromHSL(float hue, float saturation, float lightness, int alpha = 255)
	{
		ColourF colourF = ColourF.FromHSL(hue, saturation, lightness);
		Colour result = new Colour(colourF.Red, colourF.Green, colourF.Blue);
		result.A = (byte)alpha;
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3 ToHSB()
	{
		return ToColourF().ToHSB();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3 ToHSL()
	{
		return ToColourF().ToHSL();
	}

	public string ToHexString()
	{
		return ((uint)(A | (B << 8) | (G << 16) | (R << 24))).ToString("X").PadLeft(8, '0');
	}

	public string ToHexRGBString()
	{
		return ((uint)(B | (G << 8) | (R << 16))).ToString("X").PadLeft(6, '0');
	}

	public static Colour FromHexString(string str)
	{
		uint.TryParse(str, NumberStyles.AllowHexSpecifier, null, out var result);
		return FromAbgr(result);
	}

	public static Colour FromHexRGBString(string str)
	{
		string s = ((str.Length > 1) ? str.Substring(0, 2) : "00");
		string s2 = ((str.Length > 3) ? str.Substring(2, 2) : "00");
		string s3 = ((str.Length > 5) ? str.Substring(4, 2) : "00");
		int.TryParse(s, NumberStyles.AllowHexSpecifier, null, out var result);
		int.TryParse(s2, NumberStyles.AllowHexSpecifier, null, out var result2);
		int.TryParse(s3, NumberStyles.AllowHexSpecifier, null, out var result3);
		int alpha = 255;
		return new Colour(result, result2, result3, alpha);
	}

	public static bool TryMakeColour(string text, out Colour colour)
	{
		if (string.IsNullOrEmpty(text))
		{
			colour = default;
			return false;
		}
		if (Colours.FindNamedColour(text, out colour))
		{
			return true;
		}
		string text2 = text.Trim();
		if (text2.StartsWith("0x"))
		{
			text2 = text2.Substring(2);
		}
		if (text2.Length == 6)
		{
			text2 += "FF";
		}
		if (uint.TryParse(text2, NumberStyles.AllowHexSpecifier, null, out var result))
		{
			colour = FromAbgr(result);
			return true;
		}
		if (uint.TryParse(text, out var result2))
		{
			colour = FromAbgr(result2);
			return true;
		}
		colour = default;
		return false;
	}
}
