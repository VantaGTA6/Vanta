using System;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Vanta.Core.Numerics;

public static class FloatUtil
{
	public const float Pi = (float)Math.PI;

	public const float NegPi = -(float)Math.PI;

	public const float TwoPi = (float)Math.PI * 2f;

	public const float HalfPi = (float)Math.PI / 2f;

	public const float FourThirdsPi = 4.1887903f;

	public const float DegToRadMult = (float)Math.PI / 180f;

	public const float RadToDegMult = 180f / (float)Math.PI;

	public const float ZeroTolerance = 1E-06f;

	public static bool TryParse(string s, out float f)
	{
		if (float.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out f))
		{
			return true;
		}
		return false;
	}

	public static float Parse(string s)
	{
		TryParse(s, out var f);
		return f;
	}

	public static float[] Parse(string[] arr)
	{
		if (arr == null)
		{
			return null;
		}
		float[] array = new float[arr.Length];
		for (int i = 0; i < arr.Length; i++)
		{
			array[i] = Parse(arr[i]);
		}
		return array;
	}

	public static string ToString(float f)
	{
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		string text = f.ToString(invariantCulture);
		if (Parse(text) == f)
		{
			return text;
		}
		return f.ToString("G9", invariantCulture);
	}

	public static string ToString(float f, string format)
	{
		return f.ToString(format, CultureInfo.InvariantCulture);
	}

	public static string[] ToStrings(float[] arr)
	{
		if (arr == null)
		{
			return null;
		}
		string[] array = new string[arr.Length];
		for (int i = 0; i < arr.Length; i++)
		{
			array[i] = ToString(arr[i]);
		}
		return array;
	}

	public static string GetDoubleString(double d)
	{
		return d.ToString(CultureInfo.InvariantCulture);
	}

	public static string GetVector2String(Vector2 v, string d = ", ")
	{
		return ToString(v.X) + d + ToString(v.Y);
	}

	public static string GetVector2StringFormat(Vector2 v, string format)
	{
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		return v.X.ToString(format, invariantCulture) + ", " + v.Y.ToString(format, invariantCulture);
	}

	public static string GetVector2XmlString(Vector2 v)
	{
		return $"x=\"{ToString(v.X)}\" y=\"{ToString(v.Y)}\"";
	}

	public static string GetVector3String(Vector3 v, string d = ", ")
	{
		return $"{ToString(v.X)}{d}{ToString(v.Y)}{d}{ToString(v.Z)}";
	}

	public static string GetVector3StringFormat(Vector3 v, string format)
	{
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		return $"{v.X.ToString(format, invariantCulture)}, {v.Y.ToString(format, invariantCulture)}, {v.Z.ToString(format, invariantCulture)}";
	}

	public static string GetVector3XmlString(Vector3 v)
	{
		return $"x=\"{ToString(v.X)}\" y=\"{ToString(v.Y)}\" z=\"{ToString(v.Z)}\"";
	}

	public static string GetVector4String(Vector4 v, string d = ", ")
	{
		return $"{ToString(v.X)}{d}{ToString(v.Y)}{d}{ToString(v.Z)}{d}{ToString(v.W)}";
	}

	public static string GetVector4StringFormat(Vector4 v, string format)
	{
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		return $"{v.X.ToString(format, invariantCulture)}, {v.Y.ToString(format, invariantCulture)}, {v.Z.ToString(format, invariantCulture)}, {v.W.ToString(format, invariantCulture)}";
	}

	public static string GetVector4XmlString(Vector4 v)
	{
		return $"x=\"{ToString(v.X)}\" y=\"{ToString(v.Y)}\" z=\"{ToString(v.Z)}\" w=\"{ToString(v.W)}\"";
	}

	public static string GetQuaternionString(Quaternion q, string d = ", ")
	{
		return $"{ToString(q.X)}{d}{ToString(q.Y)}{d}{ToString(q.Z)}{d}{ToString(q.W)}";
	}

	public static string GetQuaternionXmlString(Quaternion q)
	{
		return $"x=\"{ToString(q.X)}\" y=\"{ToString(q.Y)}\" z=\"{ToString(q.Z)}\" w=\"{ToString(q.W)}\"";
	}

	public static string GetHalf2String(Half2 v, string d = ", ")
	{
		Vector2 vector = v;
		return ToString(vector.X) + d + ToString(vector.Y);
	}

	public static string GetHalf4String(Half4 v, string d = ", ")
	{
		Vector4 vector = v;
		return $"{ToString(vector.X)}{d}{ToString(vector.Y)}{d}{ToString(vector.Z)}{d}{ToString(vector.W)}";
	}

	public static string GetDec3NString(uint v, string d = ", ")
	{
		Vector4 vector = Dec3NToVector4(v);
		return $"{ToString(vector.X)}{d}{ToString(vector.Y)}{d}{ToString(vector.Z)}{d}{ToString(vector.W)}";
	}

	public static string GetColourFString(ColourF v, string d = ", ")
	{
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		return $"{v.Red.ToString(invariantCulture)}{d}{v.Green.ToString(invariantCulture)}{d}{v.Blue.ToString(invariantCulture)}{d}{v.Alpha.ToString(invariantCulture)}";
	}

	public static string GetColourString(Colour v, string d = ", ")
	{
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		return $"{v.R.ToString(invariantCulture)}{d}{v.G.ToString(invariantCulture)}{d}{v.B.ToString(invariantCulture)}{d}{v.A.ToString(invariantCulture)}";
	}

	public static string GetShort4NString(ulong v, string d = ", ")
	{
		Vector4 vector = Short4NToVector4(v);
		return $"{ToString(vector.X)}{d}{ToString(vector.Y)}{d}{ToString(vector.Z)}{d}{ToString(vector.W)}";
	}

	public static string GetUShort2String(uint v, string d = ", ")
	{
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		return ((ushort)(v & 0xFFFF)).ToString(invariantCulture) + d + ((ushort)((v >> 16) & 0xFFFF)).ToString(invariantCulture);
	}

	public static string GetShort2NString(uint v, string d = ", ")
	{
		Vector2 vector = Short2NToVector2(v);
		return ToString(vector.X) + d + ToString(vector.Y);
	}

	public static Vector2 ParseVector2String(string s, char d = ',')
	{
		if (string.IsNullOrEmpty(s))
		{
			return default;
		}
		Vector2 result = new Vector2(0f);
		string[] array = s.Split(d);
		if (array.Length != 0)
		{
			TryParse(array[0].Trim(), out result.X);
		}
		if (array.Length > 1)
		{
			TryParse(array[1].Trim(), out result.Y);
		}
		return result;
	}

	public static Vector3 ParseVector3String(string s, char d = ',')
	{
		if (string.IsNullOrEmpty(s))
		{
			return default;
		}
		Vector3 result = new Vector3(0f);
		string[] array = s.Split(d);
		if (array.Length != 0)
		{
			TryParse(array[0].Trim(), out result.X);
		}
		if (array.Length > 1)
		{
			TryParse(array[1].Trim(), out result.Y);
		}
		if (array.Length > 2)
		{
			TryParse(array[2].Trim(), out result.Z);
		}
		return result;
	}

	public static Vector4 ParseVector4String(string s, char d = ',')
	{
		if (string.IsNullOrEmpty(s))
		{
			return default;
		}
		Vector4 result = new Vector4(0f);
		string[] array = s.Split(d);
		if (array.Length != 0)
		{
			TryParse(array[0].Trim(), out result.X);
		}
		if (array.Length > 1)
		{
			TryParse(array[1].Trim(), out result.Y);
		}
		if (array.Length > 2)
		{
			TryParse(array[2].Trim(), out result.Z);
		}
		if (array.Length > 3)
		{
			TryParse(array[3].Trim(), out result.W);
		}
		return result;
	}

	public static Quaternion ParseQuaternionString(string s, char d = ',')
	{
		Quaternion identity = Quaternion.Identity;
		if (string.IsNullOrEmpty(s))
		{
			return identity;
		}
		string[] array = s.Split(d);
		if (array.Length != 0)
		{
			TryParse(array[0].Trim(), out identity.X);
		}
		if (array.Length > 1)
		{
			TryParse(array[1].Trim(), out identity.Y);
		}
		if (array.Length > 2)
		{
			TryParse(array[2].Trim(), out identity.Z);
		}
		if (array.Length > 3)
		{
			TryParse(array[3].Trim(), out identity.W);
		}
		return identity;
	}

	public static Half2 ParseHalf2String(string s, char d = ',')
	{
		return ParseVector2String(s, d);
	}

	public static Half4 ParseHalf4String(string s, char d = ',')
	{
		return ParseVector4String(s, d);
	}

	public static uint ParseDec3NString(string s, char d = ',')
	{
		return Vector4ToDec3N(ParseVector4String(s, d));
	}

	public static Colour ParseColourString(string s, char d = ',')
	{
		if (string.IsNullOrEmpty(s))
		{
			return default;
		}
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		Colour result = new Colour(0);
		string[] array = s.Split(d);
		if (array.Length != 0)
		{
			byte.TryParse(array[0].Trim(), invariantCulture, out result.R);
		}
		if (array.Length > 1)
		{
			byte.TryParse(array[1].Trim(), invariantCulture, out result.G);
		}
		if (array.Length > 2)
		{
			byte.TryParse(array[2].Trim(), invariantCulture, out result.B);
		}
		if (array.Length > 3)
		{
			byte.TryParse(array[3].Trim(), invariantCulture, out result.A);
		}
		return result;
	}

	public static ulong ParseShort4NString(string s, char d = ',')
	{
		return Vector4ToShort4N(ParseVector4String(s, d));
	}

	public static uint ParseUShort2String(string s, char d = ',')
	{
		if (string.IsNullOrEmpty(s))
		{
			return 0u;
		}
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		uint num = 0u;
		string[] array = s.Split(d);
		if (array.Length != 0)
		{
			ushort.TryParse(array[0].Trim(), invariantCulture, out var result);
			num += result;
		}
		if (array.Length > 1)
		{
			ushort.TryParse(array[1].Trim(), invariantCulture, out var result2);
			num += (uint)(result2 << 16);
		}
		return num;
	}

	public static uint ParseShort2NString(string s, char d = ',')
	{
		return Vector2ToShort2N(ParseVector2String(s, d));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 Dec3NToVector4(uint u)
	{
		uint num = u & 0x3FF;
		uint num2 = (u >> 10) & 0x3FF;
		uint num3 = (u >> 20) & 0x3FF;
		uint num4 = (u >> 30) & 3;
		bool flag = (num & 0x200) != 0;
		bool flag2 = (num2 & 0x200) != 0;
		bool flag3 = (num3 & 0x200) != 0;
		float x = (float)((flag ? num : (~num)) & 0x1FF) / (flag ? 511f : (-511f));
		float y = (float)((flag2 ? num2 : (~num2)) & 0x1FF) / (flag2 ? 511f : (-511f));
		float z = (float)((flag3 ? num3 : (~num3)) & 0x1FF) / (flag3 ? 511f : (-511f));
		float w = ((num4 == 3) ? (-1f) : ((float)num4));
		return new Vector4(x, y, z, w);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static uint Vector4ToDec3N(in Vector4 v)
	{
		bool flag = v.X >= 0f;
		bool flag2 = v.Y >= 0f;
		bool flag3 = v.Z >= 0f;
		bool flag4 = v.W >= 0f;
		uint num = Math.Min((uint)(Math.Abs(v.X) * 511f), 511u);
		uint num2 = Math.Min((uint)(Math.Abs(v.Y) * 511f), 511u);
		uint num3 = Math.Min((uint)(Math.Abs(v.Z) * 511f), 511u);
		uint num4 = Math.Min((uint)v.W, 2u);
		long num5 = ((flag ? num : (~num)) & 0x1FF) + (flag ? 512 : 0);
		long num6 = ((flag2 ? num2 : (~num2)) & 0x1FF) + (flag2 ? 512 : 0);
		long num7 = ((flag3 ? num3 : (~num3)) & 0x1FF) + (flag3 ? 512 : 0);
		uint num8 = (flag4 ? num4 : 3u);
		return (uint)(num5 + (num6 << 10) + (num7 << 20) + (num8 << 30));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 Short4NToVector4(ulong u)
	{
		ulong num = u & 0xFFFF;
		ulong num2 = (u >> 16) & 0xFFFF;
		ulong num3 = (u >> 32) & 0xFFFF;
		ulong num4 = (u >> 48) & 0xFFFF;
		bool flag = (num & 0x8000) != 0;
		bool flag2 = (num2 & 0x8000) != 0;
		bool flag3 = (num3 & 0x8000) != 0;
		bool flag4 = (num4 & 0x8000) != 0;
		float x = (float)((flag ? (~num) : num) & 0x7FFF) / (flag ? (-32767f) : 32767f);
		float y = (float)((flag2 ? (~num2) : num2) & 0x7FFF) / (flag2 ? (-32767f) : 32767f);
		float z = (float)((flag3 ? (~num3) : num3) & 0x7FFF) / (flag3 ? (-32767f) : 32767f);
		float w = (float)((flag4 ? (~num4) : num4) & 0x7FFF) / (flag4 ? (-32767f) : 32767f);
		return new Vector4(x, y, z, w);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ulong Vector4ToShort4N(in Vector4 v)
	{
		bool flag = v.X < 0f;
		bool flag2 = v.X < 0f;
		bool flag3 = v.X < 0f;
		bool flag4 = v.X < 0f;
		uint num = Math.Min((uint)(Math.Abs(v.X) * 32767f), 32767u);
		uint num2 = Math.Min((uint)(Math.Abs(v.Y) * 32767f), 32767u);
		uint num3 = Math.Min((uint)(Math.Abs(v.Z) * 32767f), 32767u);
		uint num4 = Math.Min((uint)(Math.Abs(v.W) * 32767f), 32767u);
		long num5 = (long)((ulong)(flag ? (~num) : num) & 0x7FFFuL) + (long)(flag ? 32768 : 0);
		ulong num6 = ((ulong)(flag2 ? (~num2) : num2) & 0x7FFFuL) + (ulong)(flag2 ? 32768 : 0);
		ulong num7 = ((ulong)(flag3 ? (~num3) : num3) & 0x7FFFuL) + (ulong)(flag3 ? 32768 : 0);
		ulong num8 = ((ulong)(flag4 ? (~num4) : num4) & 0x7FFFuL) + (ulong)(flag4 ? 32768 : 0);
		return (ulong)(num5 + (long)(num6 << 16) + (long)(num7 << 32)) + (num8 << 48);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 Short2NToVector2(uint u)
	{
		uint num = u & 0xFFFF;
		uint num2 = (u >> 16) & 0xFFFF;
		bool flag = (num & 0x8000) != 0;
		bool flag2 = (num2 & 0x8000) != 0;
		float x = (float)((flag ? (~num) : num) & 0x7FFF) / (flag ? (-32767f) : 32767f);
		float y = (float)((flag2 ? (~num2) : num2) & 0x7FFF) / (flag2 ? (-32767f) : 32767f);
		return new Vector2(x, y);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static uint Vector2ToShort2N(in Vector2 v)
	{
		bool flag = v.X < 0f;
		bool flag2 = v.X < 0f;
		uint num = Math.Min((uint)(Math.Abs(v.X) * 32767f), 32767u);
		uint num2 = Math.Min((uint)(Math.Abs(v.Y) * 32767f), 32767u);
		int num3 = (int)((flag ? (~num) : num) & 0x7FFF) + (flag ? 32768 : 0);
		uint num4 = ((flag2 ? (~num2) : num2) & 0x7FFF) + (uint)(flag2 ? 32768 : 0);
		return (uint)num3 + (num4 << 16);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 UShort2ToVector2(uint u)
	{
		uint num = u & 0xFFFF;
		uint num2 = (u >> 16) & 0xFFFF;
		float x = (float)num / 65535f;
		float y = (float)num2 / 65535f;
		return new Vector2(x, y);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static uint Vector2ToUShort2(in Vector2 v)
	{
		uint num = Math.Min((uint)(v.X * 65535f), 65535u);
		uint num2 = Math.Min((uint)(v.Y * 65535f), 65535u);
		return num + (num2 << 16);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float Saturate(float f)
	{
		if (!(f > 1f))
		{
			if (!(f < 0f))
			{
				return f;
			}
			return 0f;
		}
		return 1f;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static double Saturate(double f)
	{
		if (!(f > 1.0))
		{
			if (!(f < 0.0))
			{
				return f;
			}
			return 0.0;
		}
		return 1.0;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static int Clamp(int i, int min, int max)
	{
		if (i <= max)
		{
			if (i >= min)
			{
				return i;
			}
			return min;
		}
		return max;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float Clamp(float f, float min, float max)
	{
		if (!(f > max))
		{
			if (!(f < min))
			{
				return f;
			}
			return min;
		}
		return max;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static double Clamp(double f, double min, double max)
	{
		if (!(f > max))
		{
			if (!(f < min))
			{
				return f;
			}
			return min;
		}
		return max;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float QuantizeUp(float f, float size)
	{
		return MathF.Ceiling(f / size) * size;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float QuantizeDown(float f, float size)
	{
		return MathF.Floor(f / size) * size;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float QuantizeRound(float f, float size)
	{
		return MathF.Round(f / size) * size;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float Frac(float f)
	{
		return f - MathF.Floor(f);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float Frac(double d)
	{
		return (float)(d - Math.Floor(d));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float DegToRad(float deg)
	{
		return deg * ((float)Math.PI / 180f);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float RadToDeg(float rad)
	{
		return rad * (180f / (float)Math.PI);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool IsZero(float a)
	{
		return Math.Abs(a) < 1E-06f;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool IsOne(float a)
	{
		return IsZero(a - 1f);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static bool NearEqual(float a, float b)
	{
		if (IsZero(a - b))
		{
			return true;
		}
		int num = *(int*)(&a);
		int num2 = *(int*)(&b);
		if (num < 0 != num2 < 0)
		{
			return false;
		}
		return Math.Abs(num - num2) <= 4;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static double Lerp(double from, double to, double amount)
	{
		return (1.0 - amount) * from + amount * to;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float Lerp(float from, float to, float amount)
	{
		return (1f - amount) * from + amount * to;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static byte Lerp(byte from, byte to, float amount)
	{
		return (byte)Lerp((float)(int)from, (float)(int)to, amount);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static int Lerp(int from, int to, float amount)
	{
		return (int)Lerp((float)from, (float)to, amount);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static double SmoothStep(double amount)
	{
		if (amount <= 0.0)
		{
			return 0.0;
		}
		if (amount >= 1.0)
		{
			return 1.0;
		}
		return amount * amount * (3.0 - 2.0 * amount);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float SmoothStep(float amount)
	{
		if (amount <= 0f)
		{
			return 0f;
		}
		if (amount >= 1f)
		{
			return 1f;
		}
		return amount * amount * (3f - 2f * amount);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float SmoothStep(float min, float max, float x)
	{
		if (min == max)
		{
			return 0f;
		}
		return SmoothStep(Saturate((x - min) / (max - min)));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float SmoothStepInv(float amount)
	{
		if (amount <= 0f)
		{
			return 0f;
		}
		if (amount >= 1f)
		{
			return 1f;
		}
		return 0.5f - MathF.Sin(MathF.Asin(1f - 2f * amount) / 3f);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 WrapAngles(Vector3 a)
	{
		float x = WrapAngle(a.X);
		float y = WrapAngle(a.Y);
		float z = WrapAngle(a.Z);
		return new Vector3(x, y, z);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float WrapAngle(float a)
	{
		while (a < -(float)Math.PI)
		{
			a += (float)Math.PI * 2f;
		}
		while (a > (float)Math.PI)
		{
			a -= (float)Math.PI * 2f;
		}
		return a;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float WrapAngleDeg(float a)
	{
		while (a < -360f)
		{
			a += 360f;
		}
		while (a > 360f)
		{
			a -= 360f;
		}
		return a;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float WrapAngleU(float a)
	{
		while (a < 0f)
		{
			a += (float)Math.PI * 2f;
		}
		while (a > (float)Math.PI * 2f)
		{
			a -= (float)Math.PI * 2f;
		}
		return a;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float WrapAngleDegU(float a)
	{
		while (a < 0f)
		{
			a += 360f;
		}
		while (a > 360f)
		{
			a -= 360f;
		}
		return a;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float AngleDiff(float a, float b)
	{
		return WrapAngle(a - b);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 AngleDiffs(Vector3 a, Vector3 b)
	{
		float x = AngleDiff(a.X, b.X);
		float y = AngleDiff(a.Y, b.Y);
		float z = AngleDiff(a.Z, b.Z);
		return new Vector3(x, y, z);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float Sanitize(float f, float defaultVal = 0f)
	{
		if (float.IsNaN(f))
		{
			return defaultVal;
		}
		if (!float.IsFinite(f))
		{
			return defaultVal;
		}
		return f;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float CatmullRom(float v0, float v1, float v2, float v3, float t)
	{
		float num = 3f * (v1 - v2) + v3 - v0;
		float num2 = 2f * v0 - 5f * v1 + 4f * v2 - v3;
		float num3 = v2 - v0;
		return 0.5f * t * (t * (t * num + num2) + num3) + v1;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float CatmullRom(float v0, float v1, float v2, float v3, float t, out float d)
	{
		float num = 3f * (v1 - v2) + v3 - v0;
		float num2 = 2f * v0 - 5f * v1 + 4f * v2 - v3;
		float num3 = v2 - v0;
		d = 0.5f * (t * (t * (3f * num) + 2f * num2) + num3);
		return 0.5f * t * (t * (t * num + num2) + num3) + v1;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static double CatmullRom(double v0, double v1, double v2, double v3, double t)
	{
		double num = 3.0 * (v1 - v2) + v3 - v0;
		double num2 = 2.0 * v0 - 5.0 * v1 + 4.0 * v2 - v3;
		double num3 = v2 - v0;
		return 0.5 * t * (t * (t * num + num2) + num3) + v1;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static double CatmullRom(double v0, double v1, double v2, double v3, double t, out double d)
	{
		double num = 3.0 * (v1 - v2) + v3 - v0;
		double num2 = 2.0 * v0 - 5.0 * v1 + 4.0 * v2 - v3;
		double num3 = v2 - v0;
		d = 0.5 * (t * (t * (3.0 * num) + 2.0 * num2) + num3);
		return 0.5 * t * (t * (t * num + num2) + num3) + v1;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 Circle(float t, float radius)
	{
		float x = MathF.Cos(t * ((float)Math.PI * 2f)) * radius;
		float y = MathF.Sin(t * ((float)Math.PI * 2f)) * radius;
		return new Vector2(x, y);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 QuadraticBezier(float t, in Vector2 a, in Vector2 b, in Vector2 c)
	{
		float num = 1f - t;
		Vector2 vector = a * num + b * t;
		Vector2 vector2 = b * num + c * t;
		return vector * num + vector2 * t;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 CubicBezier(float t, in Vector2 p1, in Vector2 p2, in Vector2 p3, in Vector2 p4)
	{
		float num = 1f - t;
		Vector2 vector = p1 * num + p2 * t;
		Vector2 vector2 = p2 * num + p3 * t;
		Vector2 vector3 = p3 * num + p4 * t;
		Vector2 vector4 = vector * num + vector2 * t;
		Vector2 vector5 = vector2 * num + vector3 * t;
		return vector4 * num + vector5 * t;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 CubicBezier(float t, in Vector2 p1, in Vector2 p2, in Vector2 p3, in Vector2 p4, out Vector2 td)
	{
		float num = 1f - t;
		Vector2 vector = p1 * num + p2 * t;
		Vector2 vector2 = p2 * num + p3 * t;
		Vector2 vector3 = p3 * num + p4 * t;
		Vector2 vector4 = vector * num + vector2 * t;
		Vector2 vector5 = vector2 * num + vector3 * t;
		td = vector5 - vector4;
		return vector4 * num + vector5 * t;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 CubicBezier(float t, in Vector3 p1, in Vector3 p2, in Vector3 p3, in Vector3 p4)
	{
		float num = 1f - t;
		Vector3 vector = p1 * num + p2 * t;
		Vector3 vector2 = p2 * num + p3 * t;
		Vector3 vector3 = p3 * num + p4 * t;
		Vector3 vector4 = vector * num + vector2 * t;
		Vector3 vector5 = vector2 * num + vector3 * t;
		return vector4 * num + vector5 * t;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 CubicBezier(float t, in Vector3 p1, in Vector3 p2, in Vector3 p3, in Vector3 p4, out Vector3 td)
	{
		float num = 1f - t;
		Vector3 vector = p1 * num + p2 * t;
		Vector3 vector2 = p2 * num + p3 * t;
		Vector3 vector3 = p3 * num + p4 * t;
		Vector3 vector4 = vector * num + vector2 * t;
		Vector3 vector5 = vector2 * num + vector3 * t;
		td = vector5 - vector4;
		return vector4 * num + vector5 * t;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 BicubicBezier(in Vector2 t, in Vector3 p11, in Vector3 p12, in Vector3 p13, in Vector3 p14, in Vector3 p21, in Vector3 p22, in Vector3 p23, in Vector3 p24, in Vector3 p31, in Vector3 p32, in Vector3 p33, in Vector3 p34, in Vector3 p41, in Vector3 p42, in Vector3 p43, in Vector3 p44)
	{
		Vector3 p45 = CubicBezier(t.X, in p11, in p12, in p13, in p14);
		Vector3 p46 = CubicBezier(t.X, in p21, in p22, in p23, in p24);
		Vector3 p47 = CubicBezier(t.X, in p31, in p32, in p33, in p34);
		Vector3 p48 = CubicBezier(t.X, in p41, in p42, in p43, in p44);
		return CubicBezier(t.Y, in p45, in p46, in p47, in p48);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 BicubicBezier(in Vector2 t, in Vector3 p11, in Vector3 p12, in Vector3 p13, in Vector3 p14, in Vector3 p21, in Vector3 p22, in Vector3 p23, in Vector3 p24, in Vector3 p31, in Vector3 p32, in Vector3 p33, in Vector3 p34, in Vector3 p41, in Vector3 p42, in Vector3 p43, in Vector3 p44, out Vector3 norm, out Vector3 tang)
	{
		Vector3 p45 = CubicBezier(t.X, in p11, in p12, in p13, in p14, out var td);
		Vector3 p46 = CubicBezier(t.X, in p21, in p22, in p23, in p24, out var td2);
		Vector3 p47 = CubicBezier(t.X, in p31, in p32, in p33, in p34, out var td3);
		Vector3 p48 = CubicBezier(t.X, in p41, in p42, in p43, in p44, out var td4);
		Vector3 result = CubicBezier(t.Y, in p45, in p46, in p47, in p48, out var td5);
		Vector3 vector = CubicBezier(t.Y, in td, in td2, in td3, in td4);
		if (vector == Vector3.Zero)
		{
			bool flag = t.Y == 0f;
			vector = (flag ? (p24 - p14) : (p44 - p34));
			td5 = (flag ? (p21 - p11) : (p41 - p31));
		}
		if (td5 == Vector3.Zero)
		{
			bool flag2 = t.X == 0f;
			vector = (flag2 ? (p42 - p41) : (p44 - p43));
			td5 = (flag2 ? (p12 - p11) : (p14 - p13));
		}
		norm = Vector3.Cross(Vector3.Normalize(vector), Vector3.Normalize(td5)).GetSafeNormal(default(Vector3));
		tang = vector;
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void BicubicBezierPatch(in Vector3 v1, in Vector3 v2, in Vector3 v3, in Vector3 v4, in Vector3 n1, in Vector3 n2, in Vector3 n3, in Vector3 n4, out Vector3 p11, out Vector3 p12, out Vector3 p13, out Vector3 p14, out Vector3 p21, out Vector3 p22, out Vector3 p23, out Vector3 p24, out Vector3 p31, out Vector3 p32, out Vector3 p33, out Vector3 p34, out Vector3 p41, out Vector3 p42, out Vector3 p43, out Vector3 p44)
	{
		p11 = v1;
		p41 = v2;
		p14 = v3;
		p44 = v4;
		Vector3 v5 = p14 - p11;
		Vector3 v6 = p41 - p11;
		Vector3 v7 = p44 - p14;
		Vector3 v8 = p44 - p41;
		Vector3 defaultVal = v5.GetSafeNormal(default(Vector3));
		Vector3 defaultVal2 = v6.GetSafeNormal(default(Vector3));
		Vector3 defaultVal3 = v7.GetSafeNormal(default(Vector3));
		Vector3 defaultVal4 = v8.GetSafeNormal(default(Vector3));
		float num = v5.Length() * 0.333333f;
		float num2 = v6.Length() * 0.333333f;
		float num3 = v7.Length() * 0.333333f;
		float num4 = v8.Length() * 0.333333f;
		Vector3 safeNormal = Vector3.Cross(defaultVal, n1).GetSafeNormal(default(Vector3));
		Vector3 safeNormal2 = Vector3.Cross(defaultVal, n3).GetSafeNormal(default(Vector3));
		Vector3 safeNormal3 = Vector3.Cross(defaultVal2, n1).GetSafeNormal(default(Vector3));
		Vector3 safeNormal4 = Vector3.Cross(defaultVal3, n3).GetSafeNormal(default(Vector3));
		Vector3 safeNormal5 = Vector3.Cross(defaultVal2, n2).GetSafeNormal(default(Vector3));
		Vector3 safeNormal6 = Vector3.Cross(defaultVal3, n4).GetSafeNormal(default(Vector3));
		Vector3 safeNormal7 = Vector3.Cross(defaultVal4, n2).GetSafeNormal(default(Vector3));
		Vector3 safeNormal8 = Vector3.Cross(defaultVal4, n4).GetSafeNormal(default(Vector3));
		Vector3 vector = Vector3.Cross(n1, safeNormal).GetSafeNormal(in defaultVal) * num;
		Vector3 vector2 = Vector3.Cross(n3, safeNormal2).GetSafeNormal(in defaultVal) * (0f - num);
		Vector3 vector3 = Vector3.Cross(n1, safeNormal3).GetSafeNormal(in defaultVal2) * num2;
		Vector3 vector4 = Vector3.Cross(n3, safeNormal4).GetSafeNormal(in defaultVal3) * num3;
		Vector3 vector5 = Vector3.Cross(n2, safeNormal5).GetSafeNormal(in defaultVal2) * (0f - num2);
		Vector3 vector6 = Vector3.Cross(n4, safeNormal6).GetSafeNormal(in defaultVal3) * (0f - num3);
		Vector3 vector7 = Vector3.Cross(n2, safeNormal7).GetSafeNormal(in defaultVal4) * num4;
		Vector3 vector8 = Vector3.Cross(n4, safeNormal8).GetSafeNormal(in defaultVal4) * (0f - num4);
		p12 = p11 + vector;
		p21 = p11 + vector3;
		p22 = p12 + vector3;
		p13 = p14 + vector2;
		p24 = p14 + vector4;
		p23 = p13 + vector4;
		p31 = p41 + vector5;
		p42 = p41 + vector7;
		p32 = p31 + vector7;
		p34 = p44 + vector6;
		p43 = p44 + vector8;
		p33 = p34 + vector8;
	}
}
