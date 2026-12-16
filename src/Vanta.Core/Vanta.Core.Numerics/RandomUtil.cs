using System;
using System.Numerics;

namespace Vanta.Core.Numerics;

public static class RandomUtil
{
	public static float NextFloat(this Random random, float min, float max)
	{
		return FloatUtil.Lerp(min, max, (float)random.NextDouble());
	}

	public static double NextDouble(this Random random, double min, double max)
	{
		return FloatUtil.Lerp(min, max, random.NextDouble());
	}

	public static long NextLong(this Random random)
	{
		byte[] array = new byte[8];
		random.NextBytes(array);
		return BitConverter.ToInt64(array, 0);
	}

	public static long NextLong(this Random random, long min, long max)
	{
		byte[] array = new byte[8];
		random.NextBytes(array);
		return Math.Abs(BitConverter.ToInt64(array, 0) % (max - min + 1)) + min;
	}

	public static Vector2 NextVector2(this Random random, Vector2 min, Vector2 max)
	{
		return new Vector2(random.NextFloat(min.X, max.X), random.NextFloat(min.Y, max.Y));
	}

	public static Vector3 NextVector3(this Random random, Vector3 min, Vector3 max)
	{
		return new Vector3(random.NextFloat(min.X, max.X), random.NextFloat(min.Y, max.Y), random.NextFloat(min.Z, max.Z));
	}

	public static Vector4 NextVector4(this Random random, Vector4 min, Vector4 max)
	{
		return new Vector4(random.NextFloat(min.X, max.X), random.NextFloat(min.Y, max.Y), random.NextFloat(min.Z, max.Z), random.NextFloat(min.W, max.W));
	}

	public static Colour NextColour(this Random random)
	{
		return new Colour(random.NextFloat(0f, 1f), random.NextFloat(0f, 1f), random.NextFloat(0f, 1f), 1f);
	}

	public static Colour NextColor(this Random random, float minBrightness, float maxBrightness)
	{
		return new Colour(random.NextFloat(minBrightness, maxBrightness), random.NextFloat(minBrightness, maxBrightness), random.NextFloat(minBrightness, maxBrightness), 1f);
	}

	public static Colour NextColor(this Random random, float minBrightness, float maxBrightness, float alpha)
	{
		return new Colour(random.NextFloat(minBrightness, maxBrightness), random.NextFloat(minBrightness, maxBrightness), random.NextFloat(minBrightness, maxBrightness), alpha);
	}

	public static Colour NextColor(this Random random, float minBrightness, float maxBrightness, float minAlpha, float maxAlpha)
	{
		return new Colour(random.NextFloat(minBrightness, maxBrightness), random.NextFloat(minBrightness, maxBrightness), random.NextFloat(minBrightness, maxBrightness), random.NextFloat(minAlpha, maxAlpha));
	}

	public static TimeSpan NextTime(this Random random, TimeSpan min, TimeSpan max)
	{
		return TimeSpan.FromTicks(random.NextLong(min.Ticks, max.Ticks));
	}

	public static Quaternion NextQuaternion(this Random random)
	{
		float x = (float)Math.PI * 2f * random.NextFloat(0f, 1f);
		float x2 = MathF.Acos(random.NextFloat(-1f, 1f));
		float x3 = 0.5f * (3.1415925f * random.NextFloat(0f, 1f) + MathF.Asin(random.NextFloat(0f, 1f)) + (float)Math.PI / 2f);
		float num = MathF.Sin(x);
		float num2 = MathF.Sin(x2);
		float num3 = MathF.Sin(x3);
		float num4 = MathF.Cos(x);
		float num5 = MathF.Cos(x2);
		float w = MathF.Cos(x3);
		return Quaternion.Normalize(new Quaternion(num * num2 * num3, num4 * num2 * num3, num5 * num3, w));
	}
}
