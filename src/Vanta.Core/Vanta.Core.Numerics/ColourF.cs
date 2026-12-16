using System;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using SharpDX.Mathematics.Interop;

namespace Vanta.Core.Numerics;

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct ColourF : IEquatable<ColourF>, IFormattable
{
	private const string toStringFormat = "Alpha:{0} Red:{1} Green:{2} Blue:{3}";

	public static readonly ColourF Black = new ColourF(0f, 0f, 0f, 1f);

	public static readonly ColourF White = new ColourF(1f, 1f, 1f, 1f);

	public float Red;

	public float Green;

	public float Blue;

	public float Alpha;

	public float this[int index]
	{
		get
		{
			return index switch
			{
				0 => Red, 
				1 => Green, 
				2 => Blue, 
				3 => Alpha, 
				_ => throw new ArgumentOutOfRangeException("index", "Indices for Colour4 run from 0 to 3, inclusive."), 
			};
		}
		set
		{
			switch (index)
			{
			case 0:
				Red = value;
				break;
			case 1:
				Green = value;
				break;
			case 2:
				Blue = value;
				break;
			case 3:
				Alpha = value;
				break;
			default:
				throw new ArgumentOutOfRangeException("index", "Indices for Colour4 run from 0 to 3, inclusive.");
			}
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public ColourF(float value)
	{
		Alpha = (Red = (Green = (Blue = value)));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public ColourF(float red, float green, float blue, float alpha)
	{
		Red = red;
		Green = green;
		Blue = blue;
		Alpha = alpha;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public ColourF(Vector4 value)
	{
		Red = value.X;
		Green = value.Y;
		Blue = value.Z;
		Alpha = value.W;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public ColourF(Vector3 value, float alpha)
	{
		Red = value.X;
		Green = value.Y;
		Blue = value.Z;
		Alpha = alpha;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public ColourF(uint rgba)
	{
		Alpha = (float)((rgba >> 24) & 0xFF) / 255f;
		Blue = (float)((rgba >> 16) & 0xFF) / 255f;
		Green = (float)((rgba >> 8) & 0xFF) / 255f;
		Red = (float)(rgba & 0xFF) / 255f;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public ColourF(int rgba)
	{
		Alpha = (float)((rgba >> 24) & 0xFF) / 255f;
		Blue = (float)((rgba >> 16) & 0xFF) / 255f;
		Green = (float)((rgba >> 8) & 0xFF) / 255f;
		Red = (float)(rgba & 0xFF) / 255f;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public ColourF(float[] values)
	{
		if (values == null)
		{
			throw new ArgumentNullException("values");
		}
		if (values.Length != 4)
		{
			throw new ArgumentOutOfRangeException("values", "There must be four and only four input values for Colour4.");
		}
		Red = values[0];
		Green = values[1];
		Blue = values[2];
		Alpha = values[3];
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public int ToBgra()
	{
		uint num = (uint)(Alpha * 255f) & 0xFF;
		uint num2 = (uint)(Red * 255f) & 0xFF;
		uint num3 = (uint)(Green * 255f) & 0xFF;
		return (int)(((uint)(Blue * 255f) & 0xFF) | (num3 << 8) | (num2 << 16) | (num << 24));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void ToBgra(out byte r, out byte g, out byte b, out byte a)
	{
		a = (byte)(Alpha * 255f);
		r = (byte)(Red * 255f);
		g = (byte)(Green * 255f);
		b = (byte)(Blue * 255f);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public int ToRgba()
	{
		uint num = (uint)(Alpha * 255f) & 0xFF;
		uint num2 = (uint)(Red * 255f) & 0xFF;
		uint num3 = (uint)(Green * 255f) & 0xFF;
		uint num4 = (uint)(Blue * 255f) & 0xFF;
		return (int)(num2 | (num3 << 8) | (num4 << 16) | (num << 24));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3 ToVector3()
	{
		return new Vector3(Red, Green, Blue);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector4 ToVector4()
	{
		return new Vector4(Red, Green, Blue, Alpha);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public float[] ToArray()
	{
		return new float[4] { Red, Green, Blue, Alpha };
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void Add(ref ColourF left, ref ColourF right, out ColourF result)
	{
		result.Alpha = left.Alpha + right.Alpha;
		result.Red = left.Red + right.Red;
		result.Green = left.Green + right.Green;
		result.Blue = left.Blue + right.Blue;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ColourF Add(ColourF left, ColourF right)
	{
		return new ColourF(left.Red + right.Red, left.Green + right.Green, left.Blue + right.Blue, left.Alpha + right.Alpha);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void Subtract(ref ColourF left, ref ColourF right, out ColourF result)
	{
		result.Alpha = left.Alpha - right.Alpha;
		result.Red = left.Red - right.Red;
		result.Green = left.Green - right.Green;
		result.Blue = left.Blue - right.Blue;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ColourF Subtract(ColourF left, ColourF right)
	{
		return new ColourF(left.Red - right.Red, left.Green - right.Green, left.Blue - right.Blue, left.Alpha - right.Alpha);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void Modulate(ref ColourF left, ref ColourF right, out ColourF result)
	{
		result.Alpha = left.Alpha * right.Alpha;
		result.Red = left.Red * right.Red;
		result.Green = left.Green * right.Green;
		result.Blue = left.Blue * right.Blue;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ColourF Modulate(ColourF left, ColourF right)
	{
		return new ColourF(left.Red * right.Red, left.Green * right.Green, left.Blue * right.Blue, left.Alpha * right.Alpha);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void Scale(ref ColourF value, float scale, out ColourF result)
	{
		result.Alpha = value.Alpha * scale;
		result.Red = value.Red * scale;
		result.Green = value.Green * scale;
		result.Blue = value.Blue * scale;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ColourF Scale(ColourF value, float scale)
	{
		return new ColourF(value.Red * scale, value.Green * scale, value.Blue * scale, value.Alpha * scale);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void Negate(ref ColourF value, out ColourF result)
	{
		result.Alpha = 1f - value.Alpha;
		result.Red = 1f - value.Red;
		result.Green = 1f - value.Green;
		result.Blue = 1f - value.Blue;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ColourF Negate(ColourF value)
	{
		return new ColourF(1f - value.Red, 1f - value.Green, 1f - value.Blue, 1f - value.Alpha);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void Clamp(ref ColourF value, ref ColourF min, ref ColourF max, out ColourF result)
	{
		float alpha = value.Alpha;
		alpha = ((alpha > max.Alpha) ? max.Alpha : alpha);
		alpha = ((alpha < min.Alpha) ? min.Alpha : alpha);
		float red = value.Red;
		red = ((red > max.Red) ? max.Red : red);
		red = ((red < min.Red) ? min.Red : red);
		float green = value.Green;
		green = ((green > max.Green) ? max.Green : green);
		green = ((green < min.Green) ? min.Green : green);
		float blue = value.Blue;
		blue = ((blue > max.Blue) ? max.Blue : blue);
		blue = ((blue < min.Blue) ? min.Blue : blue);
		result = new ColourF(red, green, blue, alpha);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ColourF Clamp(ColourF value, ColourF min, ColourF max)
	{
		Clamp(ref value, ref min, ref max, out var result);
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void Lerp(ref ColourF start, ref ColourF end, float amount, out ColourF result)
	{
		result.Red = FloatUtil.Lerp(start.Red, end.Red, amount);
		result.Green = FloatUtil.Lerp(start.Green, end.Green, amount);
		result.Blue = FloatUtil.Lerp(start.Blue, end.Blue, amount);
		result.Alpha = FloatUtil.Lerp(start.Alpha, end.Alpha, amount);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ColourF Lerp(ColourF start, ColourF end, float amount)
	{
		Lerp(ref start, ref end, amount, out var result);
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void SmoothStep(ref ColourF start, ref ColourF end, float amount, out ColourF result)
	{
		amount = FloatUtil.SmoothStep(amount);
		Lerp(ref start, ref end, amount, out result);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ColourF SmoothStep(ColourF start, ColourF end, float amount)
	{
		SmoothStep(ref start, ref end, amount, out var result);
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void Max(ref ColourF left, ref ColourF right, out ColourF result)
	{
		result.Alpha = ((left.Alpha > right.Alpha) ? left.Alpha : right.Alpha);
		result.Red = ((left.Red > right.Red) ? left.Red : right.Red);
		result.Green = ((left.Green > right.Green) ? left.Green : right.Green);
		result.Blue = ((left.Blue > right.Blue) ? left.Blue : right.Blue);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ColourF Max(ColourF left, ColourF right)
	{
		Max(ref left, ref right, out var result);
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void Min(ref ColourF left, ref ColourF right, out ColourF result)
	{
		result.Alpha = ((left.Alpha < right.Alpha) ? left.Alpha : right.Alpha);
		result.Red = ((left.Red < right.Red) ? left.Red : right.Red);
		result.Green = ((left.Green < right.Green) ? left.Green : right.Green);
		result.Blue = ((left.Blue < right.Blue) ? left.Blue : right.Blue);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ColourF Min(ColourF left, ColourF right)
	{
		Min(ref left, ref right, out var result);
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void AdjustContrast(ref ColourF value, float contrast, out ColourF result)
	{
		result.Alpha = value.Alpha;
		result.Red = 0.5f + contrast * (value.Red - 0.5f);
		result.Green = 0.5f + contrast * (value.Green - 0.5f);
		result.Blue = 0.5f + contrast * (value.Blue - 0.5f);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ColourF AdjustContrast(ColourF value, float contrast)
	{
		return new ColourF(0.5f + contrast * (value.Red - 0.5f), 0.5f + contrast * (value.Green - 0.5f), 0.5f + contrast * (value.Blue - 0.5f), value.Alpha);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void AdjustSaturation(ref ColourF value, float saturation, out ColourF result)
	{
		float num = value.Red * 0.2125f + value.Green * 0.7154f + value.Blue * 0.0721f;
		result.Alpha = value.Alpha;
		result.Red = num + saturation * (value.Red - num);
		result.Green = num + saturation * (value.Green - num);
		result.Blue = num + saturation * (value.Blue - num);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ColourF AdjustSaturation(ColourF value, float saturation)
	{
		float num = value.Red * 0.2125f + value.Green * 0.7154f + value.Blue * 0.0721f;
		return new ColourF(num + saturation * (value.Red - num), num + saturation * (value.Green - num), num + saturation * (value.Blue - num), value.Alpha);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void Premultiply(ref ColourF value, out ColourF result)
	{
		result.Alpha = value.Alpha;
		result.Red = value.Red * value.Alpha;
		result.Green = value.Green * value.Alpha;
		result.Blue = value.Blue * value.Alpha;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ColourF Premultiply(ColourF value)
	{
		Premultiply(ref value, out var result);
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ColourF operator +(ColourF left, ColourF right)
	{
		return new ColourF(left.Red + right.Red, left.Green + right.Green, left.Blue + right.Blue, left.Alpha + right.Alpha);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ColourF operator +(ColourF value)
	{
		return value;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ColourF operator -(ColourF left, ColourF right)
	{
		return new ColourF(left.Red - right.Red, left.Green - right.Green, left.Blue - right.Blue, left.Alpha - right.Alpha);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ColourF operator -(ColourF value)
	{
		return new ColourF(0f - value.Red, 0f - value.Green, 0f - value.Blue, 0f - value.Alpha);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ColourF operator *(float scale, ColourF value)
	{
		return new ColourF(value.Red * scale, value.Green * scale, value.Blue * scale, value.Alpha * scale);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ColourF operator *(ColourF value, float scale)
	{
		return new ColourF(value.Red * scale, value.Green * scale, value.Blue * scale, value.Alpha * scale);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ColourF operator *(ColourF left, ColourF right)
	{
		return new ColourF(left.Red * right.Red, left.Green * right.Green, left.Blue * right.Blue, left.Alpha * right.Alpha);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool operator ==(ColourF left, ColourF right)
	{
		return left.Equals(ref right);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool operator !=(ColourF left, ColourF right)
	{
		return !left.Equals(ref right);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static explicit operator Vector3(ColourF value)
	{
		return new Vector3(value.Red, value.Green, value.Blue);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static implicit operator Vector4(ColourF value)
	{
		return new Vector4(value.Red, value.Green, value.Blue, value.Alpha);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static explicit operator ColourF(Vector3 value)
	{
		return new ColourF(value.X, value.Y, value.Z, 1f);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static explicit operator ColourF(Vector4 value)
	{
		return new ColourF(value.X, value.Y, value.Z, value.W);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static explicit operator int(ColourF value)
	{
		return value.ToRgba();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static explicit operator ColourF(int value)
	{
		return new ColourF(value);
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
		buffer[0] = Alpha;
		buffer[1] = Red;
		buffer[2] = Green;
		buffer[3] = Blue;
		return string.Format(formatProvider, "Alpha:{0} Red:{1} Green:{2} Blue:{3}", (ReadOnlySpan<object?>)buffer);
	}

	public string ToString(string format, IFormatProvider formatProvider)
	{
		if (format == null)
		{
			return ToString(formatProvider);
		}
		InlineArray4<object> buffer = default;
		buffer[0] = Alpha.ToString(format, formatProvider);
		buffer[1] = Red.ToString(format, formatProvider);
		buffer[2] = Green.ToString(format, formatProvider);
		buffer[3] = Blue.ToString(format, formatProvider);
		return string.Format(formatProvider, "Alpha:{0} Red:{1} Green:{2} Blue:{3}", (ReadOnlySpan<object?>)buffer);
	}

	public override int GetHashCode()
	{
		return (((((Red.GetHashCode() * 397) ^ Green.GetHashCode()) * 397) ^ Blue.GetHashCode()) * 397) ^ Alpha.GetHashCode();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Equals(ref ColourF other)
	{
		if (Alpha == other.Alpha && Red == other.Red && Green == other.Green)
		{
			return Blue == other.Blue;
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Equals(ColourF other)
	{
		return Equals(ref other);
	}

	public override bool Equals(object value)
	{
		if (!(value is ColourF other))
		{
			return false;
		}
		return Equals(ref other);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static implicit operator RawColor4(ColourF value)
	{
		return *(RawColor4*)(&value);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static implicit operator ColourF(RawColor4 value)
	{
		return *(ColourF*)(&value);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ColourF FromHSB(float hue, float saturation, float brightness, float alpha = 1f)
	{
		float num = Math.Max(0f, Math.Min(360f, hue));
		float num2 = Math.Max(0f, Math.Min(1f, saturation));
		float num3 = Math.Max(0f, Math.Min(1f, brightness));
		float alpha2 = Math.Max(0f, Math.Min(1f, alpha));
		if (Math.Abs(num2) < 1E-06f)
		{
			return new ColourF(num3, num3, num3, alpha2);
		}
		float num4 = num / 60f;
		int num5 = (int)MathF.Floor(num4);
		float num6 = num4 - (float)num5;
		float num7 = num3 * (1f - num2);
		float num8 = num3 * (1f - num2 * num6);
		float num9 = num3 * (1f - num2 * (1f - num6));
		return num5 switch
		{
			0 => new ColourF(num3, num9, num7, alpha2), 
			1 => new ColourF(num8, num3, num7, alpha2), 
			2 => new ColourF(num7, num3, num9, alpha2), 
			3 => new ColourF(num7, num8, num3, alpha2), 
			4 => new ColourF(num9, num7, num3, alpha2), 
			5 => new ColourF(num3, num7, num8, alpha2), 
			_ => new ColourF(num3, num9, num7, alpha2), 
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ColourF FromHSL(float hue, float saturation, float lightness, float alpha = 1f)
	{
		float num = Math.Max(0f, Math.Min(360f, hue));
		float num2 = Math.Max(0f, Math.Min(1f, saturation));
		float num3 = Math.Max(0f, Math.Min(1f, lightness));
		float alpha2 = Math.Max(0f, Math.Min(1f, alpha));
		if (Math.Abs(num2) < 1E-06f)
		{
			return new ColourF(num3, num3, num3, alpha2);
		}
		float num4 = ((num3 < 0.5f) ? (num3 * (1f + num2)) : (num3 + num2 - num3 * num2));
		float num5 = 2f * num3 - num4;
		float num6 = (num4 - num5) * 6f;
		float num7 = num / 360f;
		float num8 = num7 + 1f / 3f;
		float num9 = num7;
		float num10 = num7 - 1f / 3f;
		if (num8 < 0f)
		{
			num8++;
		}
		else
		{
			num8 = ((num8 > 1f) ? (num8 - 1f) : num8);
		}
		if (num9 < 0f)
		{
			num9++;
		}
		else
		{
			num9 = ((num9 > 1f) ? (num9 - 1f) : num9);
		}
		if (num10 < 0f)
		{
			num10++;
		}
		else
		{
			num10 = ((num10 > 1f) ? (num10 - 1f) : num10);
		}
		if (num8 * 6f < 1f)
		{
			num8 = num5 + num6 * num8;
		}
		else if (num8 * 2f < 1f)
		{
			num8 = num4;
		}
		else
		{
			num8 = ((num8 * 3f < 2f) ? (num5 + num6 * (2f / 3f - num8)) : num5);
		}
		if (num9 * 6f < 1f)
		{
			num9 = num5 + num6 * num9;
		}
		else if (num9 * 2f < 1f)
		{
			num9 = num4;
		}
		else
		{
			num9 = ((num9 * 3f < 2f) ? (num5 + num6 * (2f / 3f - num9)) : num5);
		}
		if (num10 * 6f < 1f)
		{
			num10 = num5 + num6 * num10;
		}
		else if (num10 * 2f < 1f)
		{
			num10 = num4;
		}
		else
		{
			num10 = ((num10 * 3f < 2f) ? (num5 + num6 * (2f / 3f - num10)) : num5);
		}
		return new ColourF(num8, num9, num10, alpha);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3 ToHSB()
	{
		float red = Red;
		float green = Green;
		float blue = Blue;
		float num = Math.Max(Math.Max(red, green), blue);
		float num2 = Math.Min(Math.Min(red, green), blue);
		float num3 = num - num2;
		float f;
		if (Math.Abs(num3) < 1E-06f)
		{
			f = 0f;
		}
		else if (Math.Abs(num - red) < 1E-06f)
		{
			f = 60f * (green - blue) / num3 + (float)((!(green >= blue)) ? 360 : 0);
		}
		else if (Math.Abs(num - green) < 1E-06f)
		{
			f = 60f * (blue - red) / num3 + 120f;
		}
		else
		{
			f = ((Math.Abs(num - blue) < 1E-06f) ? (60f * (red - green) / num3 + 240f) : 0f);
		}
		return new Vector3(y: FloatUtil.Saturate((Math.Abs(num) < 1E-06f) ? 0f : (1f - num2 / num)), x: FloatUtil.Clamp(f, 0f, 360f), z: FloatUtil.Saturate(num));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3 ToHSL()
	{
		float red = Red;
		float green = Green;
		float blue = Blue;
		float num = Math.Max(Math.Max(red, green), blue);
		float num2 = Math.Min(Math.Min(red, green), blue);
		float num3 = num - num2;
		float num4 = num + num2;
		float f;
		if (Math.Abs(num3) < 1E-06f)
		{
			f = 0f;
		}
		else if (Math.Abs(num - red) < 1E-06f)
		{
			f = 60f * (green - blue) / num3 + (float)((!(green >= blue)) ? 360 : 0);
		}
		else if (Math.Abs(num - green) < 1E-06f)
		{
			f = 60f * (blue - red) / num3 + 120f;
		}
		else
		{
			f = ((Math.Abs(num - blue) < 1E-06f) ? (60f * (red - green) / num3 + 240f) : 0f);
		}
		float num5 = num4 / 2f;
		return new Vector3(y: FloatUtil.Saturate((Math.Abs(num5) < 1E-06f || Math.Abs(num3) < 1E-06f) ? 0f : ((num5 > 0f && num5 <= 0.5f) ? (num3 / num4) : ((num5 > 0.5f) ? (num3 / (2f - num4)) : 0f))), x: FloatUtil.Clamp(f, 0f, 360f), z: FloatUtil.Saturate(num));
	}
}
