using System;
using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.Utilities;

public struct Rand(long seed)
{
	public long Seed = seed;

	public uint Next(int bits)
	{
		Seed = (Seed * 25214903917L + 11) & 0xFFFFFFFFFFFFL;
		return (uint)(Seed >> 48 - bits);
	}

	public uint NextUInt()
	{
		return Next(32);
	}

	public int NextInt()
	{
		return (int)Next(32);
	}

	public int NextInt(int n)
	{
		if (n <= 0)
		{
			return 0;
		}
		if ((n & -n) == n)
		{
			return (int)((long)n * (long)(int)Next(31) >> 31);
		}
		int num;
		int num2;
		do
		{
			num = (int)Next(31);
			num2 = num % n;
		}
		while (num - num2 + (n - 1) < 0);
		return num2;
	}

	public ulong NextULong()
	{
		return ((ulong)Next(32) << 32) + Next(32);
	}

	public long NextLong()
	{
		return (long)NextULong();
	}

	public bool NextBool()
	{
		return Next(1) != 0;
	}

	public float NextFloat()
	{
		return (float)Next(24) / 16777216f;
	}

	public float NextSignedUnitFloat()
	{
		uint num = Next(25);
		return (((num & 1) == 1) ? (-1f) : 1f) * ((float)(num >> 1) / 16777216f);
	}

	public double NextDouble()
	{
		return (double)(long)(((ulong)Next(26) << 27) + Next(27)) / 2097152.0;
	}

	public float NextFloat(float min, float max)
	{
		return min + NextFloat() * (max - min);
	}

	public float NextFloatExp(float minExp, float maxExp)
	{
		return MathF.Exp(NextFloat(minExp, maxExp));
	}

	public float NextFloatPow(float minExp, float maxExp)
	{
		return MathF.Pow(10f, NextFloat(minExp, maxExp));
	}

	public Vector3L NextVector3L()
	{
		return new Vector3L(NextLong(), NextLong(), NextLong());
	}

	public Vector2 NextVector2()
	{
		return new Vector2(NextSignedUnitFloat(), NextSignedUnitFloat());
	}

	public Vector2 NextVector2(Vector2 min, Vector2 max)
	{
		return new Vector2(NextFloat(min.X, max.X), NextFloat(min.Y, max.Y));
	}

	public Vector3 NextVector3()
	{
		return new Vector3(NextSignedUnitFloat(), NextSignedUnitFloat(), NextSignedUnitFloat());
	}

	public Vector3 NextVector3(Vector3 min, Vector3 max)
	{
		return new Vector3(NextFloat(min.X, max.X), NextFloat(min.Y, max.Y), NextFloat(min.Z, max.Z));
	}

	public Vector4 NextVector4()
	{
		return new Vector4(NextSignedUnitFloat(), NextSignedUnitFloat(), NextSignedUnitFloat(), NextSignedUnitFloat());
	}

	public Vector4 NextVector4(Vector4 min, Vector4 max)
	{
		return new Vector4(NextFloat(min.X, max.X), NextFloat(min.Y, max.Y), NextFloat(min.Z, max.Z), NextFloat(min.W, max.W));
	}

	public ColourF NextColourF()
	{
		return new ColourF(NextFloat(), NextFloat(), NextFloat(), NextFloat());
	}

	public ColourF NextColourF(ColourF min, ColourF max)
	{
		return new ColourF(NextFloat(min.Red, max.Red), NextFloat(min.Green, max.Green), NextFloat(min.Blue, max.Blue), NextFloat(min.Alpha, max.Alpha));
	}

	public Quaternion NextQuaternion()
	{
		float x = (float)Math.PI * 2f * NextFloat();
		float x2 = MathF.Acos(NextSignedUnitFloat());
		float x3 = 0.5f * (3.1415925f * NextFloat() + MathF.Asin(NextFloat()) + (float)Math.PI / 2f);
		float num = MathF.Sin(x);
		float num2 = MathF.Sin(x2);
		float num3 = MathF.Sin(x3);
		float num4 = MathF.Cos(x);
		float num5 = MathF.Cos(x2);
		float w = MathF.Cos(x3);
		return Quaternion.Normalize(new Quaternion(num * num2 * num3, num4 * num2 * num3, num5 * num3, w));
	}

	public Vector3 NextNormalVec3()
	{
		float x = (float)Math.PI * 2f * NextFloat();
		float x2 = MathF.Acos(NextSignedUnitFloat());
		float num = MathF.Cos(x);
		float num2 = MathF.Sin(x);
		float z = MathF.Cos(x2);
		float num3 = MathF.Sin(x2);
		return new Vector3(num * num3, num2 * num3, z);
	}
}
