using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using Vanta.Core.Numerics;

namespace Vanta.Core.Utilities;

public class Noise
{
	public delegate void SphericalCellNoiseFunc(Vector3 pos, Vector3 pnn, Vector3 id, Vector3 r, float dn);

	public static NoisePermutation Perm = NoisePermutation.Create((int)JenkHash.GenHash("Vanta"));

	private static readonly Vector3I[] Cell3D_OffsetsMin = new Vector3I[32]
	{
		new Vector3I(-2, -1, -1),
		new Vector3I(-2, -1, 0),
		new Vector3I(-2, 0, -1),
		new Vector3I(-2, 0, 0),
		new Vector3I(-1, -2, -1),
		new Vector3I(-1, -2, 0),
		new Vector3I(-1, -1, -2),
		new Vector3I(-1, -1, -1),
		new Vector3I(-1, -1, 0),
		new Vector3I(-1, -1, 1),
		new Vector3I(-1, 0, -2),
		new Vector3I(-1, 0, -1),
		new Vector3I(-1, 0, 0),
		new Vector3I(-1, 0, 1),
		new Vector3I(-1, 1, -1),
		new Vector3I(-1, 1, 0),
		new Vector3I(0, -2, -1),
		new Vector3I(0, -2, 0),
		new Vector3I(0, -1, -2),
		new Vector3I(0, -1, -1),
		new Vector3I(0, -1, 0),
		new Vector3I(0, -1, 1),
		new Vector3I(0, 0, -2),
		new Vector3I(0, 0, -1),
		new Vector3I(0, 0, 0),
		new Vector3I(0, 0, 1),
		new Vector3I(0, 1, -1),
		new Vector3I(0, 1, 0),
		new Vector3I(1, -1, -1),
		new Vector3I(1, -1, 0),
		new Vector3I(1, 0, -1),
		new Vector3I(1, 0, 0)
	};

	private static readonly Vector3I[] Cell3D_OffsetsExp = new Vector3I[56]
	{
		new Vector3I(-2, -2, -1),
		new Vector3I(-2, -2, 0),
		new Vector3I(-2, -1, -2),
		new Vector3I(-2, -1, -1),
		new Vector3I(-2, -1, 0),
		new Vector3I(-2, -1, 1),
		new Vector3I(-2, 0, -2),
		new Vector3I(-2, 0, -1),
		new Vector3I(-2, 0, 0),
		new Vector3I(-2, 0, 1),
		new Vector3I(-2, 1, -1),
		new Vector3I(-2, 1, 0),
		new Vector3I(-1, -2, -2),
		new Vector3I(-1, -2, -1),
		new Vector3I(-1, -2, 0),
		new Vector3I(-1, -2, 1),
		new Vector3I(-1, -1, -2),
		new Vector3I(-1, -1, -1),
		new Vector3I(-1, -1, 0),
		new Vector3I(-1, -1, 1),
		new Vector3I(-1, 0, -2),
		new Vector3I(-1, 0, -1),
		new Vector3I(-1, 0, 0),
		new Vector3I(-1, 0, 1),
		new Vector3I(-1, 1, -2),
		new Vector3I(-1, 1, -1),
		new Vector3I(-1, 1, 0),
		new Vector3I(-1, 1, 1),
		new Vector3I(0, -2, -2),
		new Vector3I(0, -2, -1),
		new Vector3I(0, -2, 0),
		new Vector3I(0, -2, 1),
		new Vector3I(0, -1, -2),
		new Vector3I(0, -1, -1),
		new Vector3I(0, -1, 0),
		new Vector3I(0, -1, 1),
		new Vector3I(0, 0, -2),
		new Vector3I(0, 0, -1),
		new Vector3I(0, 0, 0),
		new Vector3I(0, 0, 1),
		new Vector3I(0, 1, -2),
		new Vector3I(0, 1, -1),
		new Vector3I(0, 1, 0),
		new Vector3I(0, 1, 1),
		new Vector3I(1, -2, -1),
		new Vector3I(1, -2, 0),
		new Vector3I(1, -1, -2),
		new Vector3I(1, -1, -1),
		new Vector3I(1, -1, 0),
		new Vector3I(1, -1, 1),
		new Vector3I(1, 0, -2),
		new Vector3I(1, 0, -1),
		new Vector3I(1, 0, 0),
		new Vector3I(1, 0, 1),
		new Vector3I(1, 1, -1),
		new Vector3I(1, 1, 0)
	};

	private const float sc_warp_theta = 0.86873484f;

	private const float sc_tan_warp_theta = 1.1822867f;

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float IQNoise3D(in Vector3 p)
	{
		Vector3 vector = p.Floor();
		Vector3 vector2 = p - vector;
		vector2 *= vector2 * (new Vector3(3f) - 2f * vector2);
		Vector2 vector3 = vector.XY() + new Vector2(37f, 17f) * vector.Z + vector2.XY();
		Vector2 vector4 = Perm.SampleRG(vector3 + new Vector2(0.5f));
		return vector4.Y * (1f - vector2.Z) + vector4.X * vector2.Z;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float IQNoise3D(in Vector3D p)
	{
		Vector3D b = Vector3D.Floor(in p);
		Vector3D a = p - b;
		a = a * a * (3.0 - a * 2.0);
		double u = b.X + 37.0 * b.Z + a.X + 0.5;
		double v = b.Y + 17.0 * b.Z + a.Y + 0.5;
		Vector2 vector = Perm.SampleRG(u, v);
		return vector.Y * (1f - (float)a.Z) + vector.X + (float)a.Z;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float IQNoise3DFBM(in Vector3 inputCoords, uint numOctaves, float lacunarity, float gain)
	{
		float num = 0f;
		float num2 = 1f;
		float num3 = 0f;
		Vector3 p = inputCoords;
		for (uint num4 = 0u; num4 < numOctaves; num4++)
		{
			num += num2 * IQNoise3D(in p);
			num3 += num2;
			num2 *= gain;
			p *= lacunarity;
		}
		return num / num3;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float IQNoise3DFBMRidged(in Vector3 position, int octaves, float frequency, float persistence)
	{
		float num = 0f;
		float num2 = 0f;
		float num3 = 1f;
		for (int i = 0; i < octaves; i++)
		{
			num += ((1f - Math.Abs(IQNoise3D(position * frequency))) * 2f - 1f) * num3;
			frequency *= 2f;
			num2 += num3;
			num3 *= persistence;
		}
		return num / num2;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float RandFloat(uint i)
	{
		float num = (float)i * 0.1031f;
		num -= MathF.Floor(num);
		num *= num + 33.33f;
		num = (num + num) * num;
		return num - MathF.Floor(num);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 RandVec(uint i)
	{
		Vector3 vector = (new Vector3(0.1031f, 0.103f, 0.0973f) * i).Frac();
		vector += new Vector3(Vector3.Dot(vector, new Vector3(vector.Y, vector.Z, vector.X) + new Vector3(33.33f)));
		vector = new Vector3((vector.X + vector.Y) * vector.Z, (vector.X + vector.Z) * vector.Y, (vector.Y + vector.Z) * vector.X);
		return vector.Frac();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 RandVec4(uint i)
	{
		Vector4 vector = (new Vector4(0.1031f, 0.103f, 0.0973f, 0.1099f) * i).Frac();
		vector += new Vector4(Vector4.Dot(vector, new Vector4(vector.W, vector.Z, vector.X, vector.Y) + new Vector4(33.33f)));
		vector = new Vector4((vector.X + vector.Y) * vector.Z, (vector.X + vector.Z) * vector.Y, (vector.Y + vector.Z) * vector.W, (vector.Z + vector.W) * vector.X);
		return vector.Frac();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Quaternion RandQuat(uint i)
	{
		Vector4 vector = RandVec4(i);
		float x = (float)Math.PI * 2f * vector.X;
		float x2 = MathF.Acos(1f - 2f * vector.Y);
		float x3 = 0.5f * (3.1415925f * vector.Z + MathF.Asin(vector.W) + (float)Math.PI / 2f);
		float num = MathF.Sin(x);
		float num2 = MathF.Sin(x2);
		float num3 = MathF.Sin(x3);
		float num4 = MathF.Cos(x);
		float num5 = MathF.Cos(x2);
		float w = MathF.Cos(x3);
		return Quaternion.Normalize(new Quaternion(num * num2 * num3, num4 * num2 * num3, num5 * num3, w));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float Hash11(float p)
	{
		p *= 0.1031f;
		p -= MathF.Floor(p);
		p *= p + 33.33f;
		p = (p + p) * p;
		return p - MathF.Floor(p);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float Hash13(Vector3 p3)
	{
		p3 = (p3 * new Vector3(0.1031f, 0.103f, 0.0973f)).Frac();
		p3 += new Vector3(Vector3.Dot(p3, new Vector3(p3.Y, p3.X, p3.Z) + new Vector3(33.33f)));
		p3.X = (p3.X + p3.Y) * p3.Z;
		return p3.X - MathF.Floor(p3.X);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 Hash22(Vector2 p2)
	{
		Vector3 vector = (new Vector3(p2.X, p2.Y, p2.X) * new Vector3(0.1031f, 0.103f, 0.0973f)).Frac();
		vector += new Vector3(Vector3.Dot(vector, new Vector3(vector.Y, vector.Z, vector.X) + new Vector3(33.33f)));
		p2 = (new Vector2(vector.X, vector.X) + new Vector2(vector.Y, vector.Z)) * new Vector2(vector.Z, vector.Y);
		return p2.Frac();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 Hash33(Vector3 p3)
	{
		p3 = (p3 * new Vector3(0.1031f, 0.103f, 0.0973f)).Frac();
		p3 += new Vector3(Vector3.Dot(p3, new Vector3(p3.Y, p3.X, p3.Z) + new Vector3(33.33f)));
		p3 = new Vector3(p3.X + p3.Y, p3.X + p3.X, p3.Y + p3.X) * new Vector3(p3.Z, p3.Y, p3.X);
		return p3.Frac();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 Hash43(Vector3 p)
	{
		Vector4 vector = (new Vector4(p.X, p.Y, p.Z, p.X) * new Vector4(0.1031f, 0.103f, 0.0973f, 0.1099f)).Frac();
		vector += new Vector4(Vector4.Dot(vector, new Vector4(vector.W, vector.Z, vector.X, vector.Y) + new Vector4(33.33f)));
		vector = new Vector4(vector.X + vector.Y, vector.X + vector.Z, vector.Y + vector.Z, vector.Z + vector.W) * new Vector4(vector.Z, vector.Y, vector.W, vector.X);
		return vector.Frac();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private static Vector2 IQNoise2DALUHash(in Vector2 x)
	{
		Vector2 vector = new Vector2(0.3183099f, 0.3678794f);
		Vector2 vector2 = x * vector + new Vector2(vector.Y, vector.X);
		float num = vector2.X * vector2.Y * (vector2.X + vector2.Y);
		return (16f * vector * new Vector2(num - MathF.Floor(num))).Frac() * 2f - new Vector2(1f);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private static Vector2 IQNoise2DALUHash2(in Vector2 x)
	{
		Vector2 vector = new Vector2(0.3183099f, 0.3678794f);
		Vector2 vector2 = x * vector + new Vector2(vector.Y, vector.X);
		float num = FloatUtil.Frac(vector2.X) * vector2.Y * (vector2.X + vector2.Y);
		return (16f * vector * new Vector2(num - MathF.Floor(num))).Frac() * 2f - new Vector2(1f);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private static Vector3 IQNoise3DALUHash(Vector3 p3)
	{
		p3 = (p3 * new Vector3(0.1031f, 0.103f, 0.0973f)).Frac();
		p3 += new Vector3(Vector3.Dot(p3, new Vector3(p3.Y, p3.X, p3.Z) + new Vector3(33.33f)));
		p3 = new Vector3(p3.X + p3.Y, p3.X + p3.X, p3.Y + p3.X) * new Vector3(p3.Z, p3.Y, p3.X);
		return p3.Frac() * 2f - new Vector3(1f);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float IQNoise3DALU(in Vector3 x)
	{
		Vector3 vector = x.Floor();
		Vector3 vector2 = x - vector;
		Vector3 vector3 = vector2 * vector2 * vector2 * (vector2 * (vector2 * 6f - new Vector3(15f)) + new Vector3(10f));
		Vector3 vector4 = IQNoise3DALUHash(vector + new Vector3(0f, 0f, 0f));
		Vector3 vector5 = IQNoise3DALUHash(vector + new Vector3(1f, 0f, 0f));
		Vector3 vector6 = IQNoise3DALUHash(vector + new Vector3(0f, 1f, 0f));
		Vector3 vector7 = IQNoise3DALUHash(vector + new Vector3(1f, 1f, 0f));
		Vector3 vector8 = IQNoise3DALUHash(vector + new Vector3(0f, 0f, 1f));
		Vector3 vector9 = IQNoise3DALUHash(vector + new Vector3(1f, 0f, 1f));
		Vector3 vector10 = IQNoise3DALUHash(vector + new Vector3(0f, 1f, 1f));
		Vector3 vector11 = IQNoise3DALUHash(vector + new Vector3(1f, 1f, 1f));
		float num = Vector3.Dot(vector4, vector2 - new Vector3(0f, 0f, 0f));
		float num2 = Vector3.Dot(vector5, vector2 - new Vector3(1f, 0f, 0f));
		float num3 = Vector3.Dot(vector6, vector2 - new Vector3(0f, 1f, 0f));
		float num4 = Vector3.Dot(vector7, vector2 - new Vector3(1f, 1f, 0f));
		float num5 = Vector3.Dot(vector8, vector2 - new Vector3(0f, 0f, 1f));
		float num6 = Vector3.Dot(vector9, vector2 - new Vector3(1f, 0f, 1f));
		float num7 = Vector3.Dot(vector10, vector2 - new Vector3(0f, 1f, 1f));
		float num8 = Vector3.Dot(vector11, vector2 - new Vector3(1f, 1f, 1f));
		return num + vector3.X * (num2 - num) + vector3.Y * (num3 - num) + vector3.Z * (num5 - num) + vector3.X * vector3.Y * (num - num2 - num3 + num4) + vector3.Y * vector3.Z * (num - num3 - num5 + num7) + vector3.Z * vector3.X * (num - num2 - num5 + num6) + vector3.X * vector3.Y * vector3.Z * (0f - num + num2 + num3 - num4 + num5 - num6 - num7 + num8);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float IQNoise3DALUFBM(in Vector3 inputCoords, uint numOctaves, float lacunarity, float gain)
	{
		float num = 0f;
		float num2 = 1f;
		float num3 = 0f;
		Vector3 x = inputCoords;
		for (uint num4 = 0u; num4 < numOctaves; num4++)
		{
			num += num2 * IQNoise3DALU(in x);
			num3 += num2;
			num2 *= gain;
			x *= lacunarity;
		}
		return num;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 IQNoise3DALUDeriv(in Vector3 x)
	{
		Vector3 vector = x.Floor();
		Vector3 vector2 = x - vector;
		Vector3 vector3 = vector2 * vector2;
		Vector3 vector4 = vector2 * vector3 * (vector2 * (vector2 * 6f - new Vector3(15f)) + new Vector3(10f));
		Vector3 vector5 = 30f * vector3 * (vector2 * (vector2 - new Vector3(2f)) + new Vector3(1f));
		Vector3 vector6 = IQNoise3DALUHash(vector + new Vector3(0f, 0f, 0f));
		Vector3 vector7 = IQNoise3DALUHash(vector + new Vector3(1f, 0f, 0f));
		Vector3 vector8 = IQNoise3DALUHash(vector + new Vector3(0f, 1f, 0f));
		Vector3 vector9 = IQNoise3DALUHash(vector + new Vector3(1f, 1f, 0f));
		Vector3 vector10 = IQNoise3DALUHash(vector + new Vector3(0f, 0f, 1f));
		Vector3 vector11 = IQNoise3DALUHash(vector + new Vector3(1f, 0f, 1f));
		Vector3 vector12 = IQNoise3DALUHash(vector + new Vector3(0f, 1f, 1f));
		Vector3 vector13 = IQNoise3DALUHash(vector + new Vector3(1f, 1f, 1f));
		float num = Vector3.Dot(vector6, vector2 - new Vector3(0f, 0f, 0f));
		float num2 = Vector3.Dot(vector7, vector2 - new Vector3(1f, 0f, 0f));
		float num3 = Vector3.Dot(vector8, vector2 - new Vector3(0f, 1f, 0f));
		float num4 = Vector3.Dot(vector9, vector2 - new Vector3(1f, 1f, 0f));
		float num5 = Vector3.Dot(vector10, vector2 - new Vector3(0f, 0f, 1f));
		float num6 = Vector3.Dot(vector11, vector2 - new Vector3(1f, 0f, 1f));
		float num7 = Vector3.Dot(vector12, vector2 - new Vector3(0f, 1f, 1f));
		float num8 = Vector3.Dot(vector13, vector2 - new Vector3(1f, 1f, 1f));
		float num9 = vector4.X * vector4.Y * vector4.Z;
		Vector3 vector14 = vector4 * new Vector3(vector4.Y, vector4.Z, vector4.X);
		Vector3 vector15 = new Vector3(num2 - num, num3 - num, num5 - num);
		float num10 = num - num2;
		float num11 = num10 - num3;
		float num12 = num10 - num5;
		float num13 = num - num3 - num5;
		Vector3 vector16 = new Vector3(num11 + num4, num13 + num7, num12 + num6);
		Vector3 vector17 = new Vector3(num12 + num6, num11 + num4, num13 + num7);
		float num14 = num2 - num + num3 - num4 + num5 - num6 - num7 + num8;
		Vector3 vector18 = vector4 * vector15;
		Vector3 vector19 = vector14 * vector16;
		Vector3 vector20 = vector7 - vector6 + vector8 - vector9 + vector10 - vector11 - vector12 + vector13;
		float x2 = num + vector18.X + vector18.Y + vector18.Z + vector19.X + vector19.Y + vector19.Z + num9 * num14;
		Vector3 vector21 = vector6 + vector4.X * (vector7 - vector6) + vector4.Y * (vector8 - vector6) + vector4.Z * (vector10 - vector6) + vector14.X * (vector6 - vector7 - vector8 + vector9) + vector14.Y * (vector6 - vector8 - vector10 + vector12) + vector14.Z * (vector6 - vector7 - vector10 + vector11) + num9 * vector20 + vector5 * (vector15 + new Vector3(vector4.Y, vector4.Z, vector4.X) * vector16 + new Vector3(vector4.Z, vector4.X, vector4.Y) * vector17 + new Vector3(vector4.Y, vector4.Z, vector4.X) * new Vector3(vector4.Z, vector4.X, vector4.Y) * num14);
		return new Vector4(x2, vector21.X, vector21.Y, vector21.Z);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 IQNoise3DALUDerivFBM(in Vector3 inputCoords, uint numOctaves, float lacunarity, float gain)
	{
		Vector4 zero = Vector4.Zero;
		float num = 1f;
		float num2 = 0f;
		Vector3 x = inputCoords;
		for (uint num3 = 0u; num3 < numOctaves; num3++)
		{
			zero += num * IQNoise3DALUDeriv(in x);
			num2 += num;
			num *= gain;
			x *= lacunarity;
		}
		return zero;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float IQNoise2DALU(in Vector2 p)
	{
		Vector2 vector = p.Floor();
		Vector2 vector2 = p - vector;
		Vector2 vector3 = vector2 * vector2 * vector2 * (vector2 * (vector2 * 6f - new Vector2(15f)) + new Vector2(10f));
		Vector2 value = IQNoise2DALUHash2(vector + new Vector2(0f, 0f));
		Vector2 value2 = IQNoise2DALUHash2(vector + new Vector2(1f, 0f));
		Vector2 value3 = IQNoise2DALUHash2(vector + new Vector2(0f, 1f));
		Vector2 value4 = IQNoise2DALUHash2(vector + new Vector2(1f, 1f));
		float num = Vector2.Dot(value, vector2 - new Vector2(0f, 0f));
		float num2 = Vector2.Dot(value2, vector2 - new Vector2(1f, 0f));
		float num3 = Vector2.Dot(value3, vector2 - new Vector2(0f, 1f));
		float num4 = Vector2.Dot(value4, vector2 - new Vector2(1f, 1f));
		return num + vector3.X * (num2 - num) + vector3.Y * (num3 - num) + vector3.X * vector3.Y * (num - num2 - num3 + num4);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float IQNoise2DALUTiled(in Vector2 p, float period, in Vector2 seed = default(Vector2))
	{
		Vector2 vector = p.Floor();
		Vector2 vector2 = p - vector;
		Vector2 vector3 = vector2 * vector2 * vector2 * (vector2 * (vector2 * 6f - new Vector2(15f)) + new Vector2(10f));
		Vector2 m = new Vector2(period);
		Vector2 vector4 = vector.Mod(m) + seed;
		Vector2 vector5 = (vector + Vector2.One).Mod(m) + seed;
		Vector2 value = IQNoise2DALUHash2(new Vector2(vector4.X, vector4.Y));
		Vector2 value2 = IQNoise2DALUHash2(new Vector2(vector5.X, vector4.Y));
		Vector2 value3 = IQNoise2DALUHash2(new Vector2(vector4.X, vector5.Y));
		Vector2 value4 = IQNoise2DALUHash2(new Vector2(vector5.X, vector5.Y));
		float num = Vector2.Dot(value, vector2 - new Vector2(0f, 0f));
		float num2 = Vector2.Dot(value2, vector2 - new Vector2(1f, 0f));
		float num3 = Vector2.Dot(value3, vector2 - new Vector2(0f, 1f));
		float num4 = Vector2.Dot(value4, vector2 - new Vector2(1f, 1f));
		return num + vector3.X * (num2 - num) + vector3.Y * (num3 - num) + vector3.X * vector3.Y * (num - num2 - num3 + num4);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float IQNoise2DALUTiled2(in Vector2 uv, float p, in Vector2 seed = default(Vector2))
	{
		return IQNoise2DALUTiled(uv * p + new Vector2(p), p, in seed);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 IQNoise2DALUDeriv(in Vector2 p)
	{
		Vector2 vector = p.Floor();
		Vector2 vector2 = p - vector;
		Vector2 vector3 = vector2 * vector2 * vector2 * (vector2 * (vector2 * 6f - new Vector2(15f)) + new Vector2(10f));
		Vector2 vector4 = 30f * vector2 * vector2 * (vector2 * (vector2 - new Vector2(2f)) + new Vector2(1f));
		Vector2 vector5 = IQNoise2DALUHash(vector + new Vector2(0f, 0f));
		Vector2 vector6 = IQNoise2DALUHash(vector + new Vector2(1f, 0f));
		Vector2 vector7 = IQNoise2DALUHash(vector + new Vector2(0f, 1f));
		Vector2 vector8 = IQNoise2DALUHash(vector + new Vector2(1f, 1f));
		float num = Vector2.Dot(vector5, vector2 - new Vector2(0f, 0f));
		float num2 = Vector2.Dot(vector6, vector2 - new Vector2(1f, 0f));
		float num3 = Vector2.Dot(vector7, vector2 - new Vector2(0f, 1f));
		float num4 = Vector2.Dot(vector8, vector2 - new Vector2(1f, 1f));
		float x = num + vector3.X * (num2 - num) + vector3.Y * (num3 - num) + vector3.X * vector3.Y * (num - num2 - num3 + num4);
		Vector2 vector9 = vector5 + vector3.X * (vector6 - vector5) + vector3.Y * (vector7 - vector5) + vector3.X * vector3.Y * (vector5 - vector6 - vector7 + vector8) + vector4 * (new Vector2(vector3.Y, vector3.X) * new Vector2(num - num2 - num3 + num4) + new Vector2(num2, num3) - new Vector2(num));
		return new Vector3(x, vector9.X, vector9.Y);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 Cell3DNearest(in Vector3 p)
	{
		Vector3 vector = (p + new Vector3(0.5f)).Floor();
		Vector3I a = new Vector3I((int)vector.X, (int)vector.Y, (int)vector.Z);
		Vector4 result = new Vector4(0f, 0f, 0f, 10f);
		for (int i = 0; i < Cell3D_OffsetsMin.Length; i++)
		{
			Vector3 vector2 = (a + Cell3D_OffsetsMin[i]).ToVector3();
			Vector3 vector3 = p - vector2;
			Vector3 vector4 = vector2 * 2f;
			float num = (Hash33(vector4) - vector3).LengthSquared();
			if (!(num > result.W))
			{
				Vector3 value = Hash33(vector4 + new Vector3(3f, 5f, 7f));
				result = new Vector4(value, num);
			}
		}
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 Cell3DSmooth(in Vector3 p)
	{
		float y = 10f;
		Vector3 vector = (p + new Vector3(0.5f)).Floor();
		Vector3I a = new Vector3I((int)vector.X, (int)vector.Y, (int)vector.Z);
		Vector4 zero = Vector4.Zero;
		float num = 10f;
		for (int i = 0; i < Cell3D_OffsetsExp.Length; i++)
		{
			Vector3 vector2 = (a + Cell3D_OffsetsExp[i]).ToVector3();
			Vector3 vector3 = p - vector2;
			Vector3 vector4 = vector2 * 2f;
			Vector3 vector5 = Hash33(vector4);
			Vector3 vector6 = Hash33(vector4 + new Vector3(3f, 5f, 7f));
			float num2 = (vector5 - vector3).LengthSquared();
			if (num2 < num)
			{
				num = num2;
			}
			float num3 = 1f / MathF.Max(MathF.Pow(num2, y), 1E-20f);
			zero += new Vector4(vector6 * num3, num3);
		}
		if (zero.W > 0f)
		{
			return new Vector4(zero.XYZ() / zero.W, num);
		}
		return Vector4.Zero;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 Cell3DSilly(in Vector3 p, float cellSize, float pointsPerCell)
	{
		float num = 1f / cellSize;
		Vector3 vector = (p * num + new Vector3(0.5f)).Floor();
		Vector3I a = new Vector3I((int)vector.X, (int)vector.Y, (int)vector.Z);
		float num2 = cellSize * 0.5f;
		float num3 = num2 * num2;
		float num4 = 1f / num3;
		Vector4 v = new Vector4(0.5f, 0.5f, 0.5f, 1f);
		float num5 = 1f;
		for (int i = -1; i < 1; i++)
		{
			for (int j = -1; j < 1; j++)
			{
				for (int k = -1; k < 1; k++)
				{
					Vector3I a2 = a + new Vector3I(i, j, k);
					Vector3 vector2 = a2.ToVector3();
					Vector3 vector3 = vector2 * cellSize;
					Vector3 vector4 = p - vector3;
					float num6 = Hash13(vector2);
					int num7 = 1 + (int)(num6 * pointsPerCell);
					Vector3I vector3I = a2 * num7;
					for (int l = 0; l < num7; l++)
					{
						Vector3I vector3I2 = vector3I;
						vector3I2.X += l;
						Vector3 vector5 = vector3I2.ToVector3();
						float num8 = (Hash33(vector5) * cellSize - vector4).LengthSquared();
						if (!(num8 > num3))
						{
							float num9 = num8 * num4;
							if (num9 < num5)
							{
								num5 = num9;
							}
							Vector3 vector6 = Hash33(vector5 + new Vector3(0f, 1f, 0f));
							float num10 = num9 * num9;
							float num11 = 1f / MathF.Max(num10 * num10 * num10, 1E-10f) - 1f;
							v += new Vector4(vector6 * num11, num11);
						}
					}
				}
			}
		}
		if (v.W > 0f)
		{
			return new Vector4(v.XYZ() / v.W, num5);
		}
		return new Vector4(0.5f, 0.5f, 0.5f, 1f);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Matrix3x3 SC_GetPT(in Vector3 p)
	{
		Vector3 vector = Vector3.Abs(p);
		float num = MathF.Max(MathF.Max(vector.X, vector.Y), vector.Z);
		Vector3 row;
		if (num == vector.X)
		{
			row = new Vector3(1f, 0f, 0f);
		}
		else
		{
			row = ((num == vector.Y) ? new Vector3(0f, 1f, 0f) : new Vector3(0f, 0f, 1f));
		}
		row *= (float)MathF.Sign(Vector3.Dot(p, row));
		Vector3 row2 = new Vector3(row.Y, row.Z, row.X);
		return new Matrix3x3(Vector3.Cross(row2, row), in row2, in row);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 SC_Warp(in Vector2 x)
	{
		return new Vector2(MathF.Tan(0.86873484f * x.X), MathF.Tan(0.86873484f * x.Y)) / 1.1822867f;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 SC_Unwarp(in Vector2 x)
	{
		return new Vector2(MathF.Atan(x.X * 1.1822867f), MathF.Atan(x.Y * 1.1822867f)) / 0.86873484f;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool SC_WrapCube(in Matrix3x3 PT, ref Vector2 uvn, ref Matrix3x3 PTn)
	{
		Vector2 value = new Vector2(FloatUtil.Clamp(uvn.X, -1f, 1f), FloatUtil.Clamp(uvn.Y, -1f, 1f));
		Vector2 vector = new Vector2(MathF.Abs(value.X - uvn.X), MathF.Abs(value.Y - uvn.Y));
		if (MathF.Min(vector.X, vector.Y) > 0f)
		{
			return false;
		}
		float num = vector.X + vector.Y;
		if (num > 0f)
		{
			Vector3 p = PT.Transform(new Vector3(value, 1f - num));
			PTn = SC_GetPT(in p);
			uvn = PTn.TransformTransposed(in p).XY();
		}
		else
		{
			PTn = PT;
		}
		return true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float SC_AxisToIdx(in Vector3 axis)
	{
		float num = Vector3.Dot(Vector3.Abs(axis), new Vector3(0f, 2f, 4f));
		if (Vector3.Dot(axis, Vector3.One) < 0f)
		{
			num++;
		}
		return num;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float SC_SphereDist2(in Vector3 a, in Vector3 b)
	{
		return 2f - 2f * Vector3.Dot(a, b);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void SC_Step1(in Vector3 coord, in float N, out Vector3 pos, out Matrix3x3 PT, out Vector2 uv_ctr)
	{
		pos = Vector3.Normalize(coord);
		PT = SC_GetPT(in pos);
		Vector3 vector = PT.TransformTransposed(in pos);
		Vector2 vector2 = SC_Unwarp(new Vector2(vector.X, vector.Y) / vector.Z);
		uv_ctr = ((0.5f * N * vector2 + new Vector2(0.5f)).Floor() + new Vector2(0.5f)) * 2f / N;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void SC_Step2(in Vector2 uv_ctr, in int du, in int dv, in float N, in float M, in Matrix3x3 PT, in Vector3 seed, out Matrix3x3 PTn, out Vector2 uvn, out Vector3 idn, out int count)
	{
		PTn = default;
		uvn = uv_ctr + new Vector2(du, dv) * 2f / N;
		if (SC_WrapCube(in PT, ref uvn, ref PTn))
		{
			Vector2 value = ((uvn * 0.5f + new Vector2(0.5f)) * N).Floor();
			float z = SC_AxisToIdx(PTn.Row3);
			idn = new Vector3(value, z) * M + seed;
			count = 1 + (int)(Hash33(idn).X * M);
		}
		else
		{
			idn = Vector3.Zero;
			count = 0;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void SC_Step3(in Vector3 idn, in int ip, in Vector2 uvn, in float N, in Matrix3x3 PTn, in Vector3 pos, in float sc_rand, out Vector3 id, out Vector3 r, out Vector3 pnn, out float dn)
	{
		id = idn + new Vector3(ip);
		r = Hash33(id);
		Vector2 vector = SC_Warp(uvn + (r.XY() - new Vector2(0.5f)) * 2f * sc_rand / N);
		Vector3 value = PTn.Row1 * vector.X + PTn.Row2 * vector.Y + PTn.Row3;
		pnn = Vector3.Normalize(value);
		dn = SC_SphereDist2(in pnn, in pos);
	}

	public static void SphericalCellNoiseKernel(Vector3 seed, Vector3 coord, float N, float M, SphericalCellNoiseFunc func, float sc_randomize = 1f)
	{
		SC_Step1(in coord, in N, out var pos, out var PT, out var uv_ctr);
		for (int i = -2; i < 2; i++)
		{
			for (int j = -2; j < 2; j++)
			{
				SC_Step2(in uv_ctr, in i, in j, in N, in M, in PT, in seed, out var PTn, out var uvn, out var idn, out var count);
				for (int k = 0; k < count; k++)
				{
					SC_Step3(in idn, in k, in uvn, in N, in PTn, in pos, in sc_randomize, out var id, out var r, out var pnn, out var dn);
					func(pos, pnn, id, r, dn);
				}
			}
		}
	}

	public unsafe static Vector4 Craters(in Vector3 seed, in Vector3 coord, float N, float M, float volcanoes)
	{
		float num = 1.7f / N;
		float num2 = 1f / N;
		int num3 = 6 - 1;
		Vector4* ptr = stackalloc Vector4[6];
		SC_Step1(in coord, in N, out var pos, out var PT, out var uv_ctr);
		for (int i = -2; i < 2; i++)
		{
			for (int j = -2; j < 2; j++)
			{
				SC_Step2(in uv_ctr, in i, in j, in N, in M, in PT, in seed, out var PTn, out var uvn, out var idn, out var count);
				for (int k = 0; k < count; k++)
				{
					SC_Step3(in idn, in k, in uvn, in N, in PTn, in pos, 1f, out var id, out var r, out var pnn, out var dn);
					float num4 = r.Z * (num - num2) + num2;
					float num5 = num4 * num4;
					if (dn <= num5)
					{
						float a = MathF.Sqrt(dn) / num4;
						Vector3 rp = pos - pnn;
						Vector4 vector = ((!((float)(((int)id.X * 3 + (int)id.Y * 7 + (int)id.Z * 17) % 10) < volcanoes)) ? Crater(a, in id, in rp) : Volcano(a, in id, in rp));
						if (vector.Z > ptr->Z)
						{
							ptr[5] = ptr[4];
							ptr[4] = ptr[3];
							ptr[3] = ptr[2];
							ptr[2] = ptr[1];
							ptr[1] = *ptr;
							*ptr = vector;
						}
						else if (vector.Z > ptr[1].Z)
						{
							ptr[5] = ptr[4];
							ptr[4] = ptr[3];
							ptr[3] = ptr[2];
							ptr[2] = ptr[1];
							ptr[1] = vector;
						}
						else if (vector.Z > ptr[2].Z)
						{
							ptr[5] = ptr[4];
							ptr[4] = ptr[3];
							ptr[3] = ptr[2];
							ptr[2] = vector;
						}
						else if (vector.Z > ptr[3].Z)
						{
							ptr[5] = ptr[4];
							ptr[4] = ptr[3];
							ptr[3] = vector;
						}
						else if (vector.Z > ptr[4].Z)
						{
							ptr[5] = ptr[4];
							ptr[4] = vector;
						}
						else if (vector.Z > ptr[5].Z)
						{
							ptr[5] = vector;
						}
					}
				}
			}
		}
		float num6 = 0f;
		float num7 = 0f;
		float num8 = 0f;
		for (int num9 = num3; num9 >= 0; num9--)
		{
			ref Vector4 reference = ref ptr[num9];
			float num10 = 1f - reference.Y;
			num6 = num6 * num10 + (num8 + reference.X) * reference.Y;
			num8 += reference.W * reference.Y;
			num7 += reference.Y;
		}
		return new Vector4(num6, FloatUtil.Saturate(num7), num8, 0f);
	}

	public static Vector4 Crater(float a, in Vector3 id, in Vector3 rp)
	{
		Vector3 vector = id * 3f;
		Vector3 vector2 = Hash33(vector);
		Vector3 vector3 = Hash33(vector + new Vector3(1f));
		Vector3 vector4 = Hash33(vector + new Vector3(2f));
		float x = vector2.X;
		float num = vector2.Y * 0.8f;
		float num2 = 0.75f + 0.1f * vector2.Z;
		float num3 = 0f + 0.3f * vector3.X;
		float num4 = 0f + 0.01f * vector3.Y;
		float num5 = num2 - num4;
		float num6 = 0.2f + 0.1f * vector3.Z;
		float num7 = -0.2f - 0.3f * vector4.X;
		float num8 = 0.05f + 0.1f * vector4.Y;
		float num9 = 0.1f + 0.4f * vector4.Z;
		float num10 = 0.2f + vector4.X * 6f + 1f;
		a *= num10;
		float num11 = FloatUtil.Saturate(a / num2);
		float w = num7 * (MathF.Cos(num11 * (float)Math.PI) * 0.5f + 0.5f);
		Vector3 x2 = id + rp * (100f + 50f * vector3.Z);
		Vector3 x3 = id + Vector3.Normalize(rp) * (5f + 20f * vector2.Z);
		float num12 = IQNoise3DALU(in x2) * 0.4f + 0.6f;
		float num13 = (IQNoise3DALU(in x3) * 0.5f + 0.5f) * num12;
		float num14 = 1f - FloatUtil.Saturate(a / num10);
		float num15 = num14 * num14;
		float num16 = num15 * num13;
		float num17 = FloatUtil.Saturate(num15 * num12);
		if (a > 1f)
		{
			return new Vector4(num16, num17, x * num17, w);
		}
		if (a > num2)
		{
			float num18 = FloatUtil.Saturate((1f - a) / (1f - num2));
			float num19 = num18 * num18;
			float num20 = 1f - num19;
			float x4 = FloatUtil.Saturate(num19 * num3 + num16 * num20);
			float y = FloatUtil.Saturate(num19 + num17 * num20);
			return new Vector4(x4, y, x, w);
		}
		if (a > num5)
		{
			return new Vector4(num3, 1f, x, w);
		}
		if (a > num6)
		{
			float num21 = num3 - num7;
			float num22 = FloatUtil.Saturate((a - num6) / (num5 - num6));
			float num23 = num22 * num22 * num22 * num21;
			return new Vector4(num7 + num23, 1f, x, w);
		}
		if (a <= num8 && num < 0.4f)
		{
			float num24 = num * 2.5f;
			float num25 = FloatUtil.Saturate((num8 - a) / num8) * num9 * num24;
			return new Vector4(num7 + num25, 1f, x, w);
		}
		return new Vector4(num7, 1f, x, w);
	}

	public static Vector4 Crater(uint id, in Vector2 pos)
	{
		uint num = id * 3;
		Vector3 vector = RandVec(num);
		Vector3 vector2 = RandVec(num + 1);
		Vector3 vector3 = RandVec(num + 2);
		float x = vector.X;
		float num2 = vector.Y * 0.8f;
		float num3 = 0.75f + 0.1f * vector.Z;
		float num4 = 0.05f + 0.2f * vector2.X;
		float num5 = 0.001f + 0.01f * vector2.Y;
		float num6 = num3 - num5;
		float num7 = 0.2f + 0.1f * vector2.Z;
		float num8 = -0.01f - 0.05f * vector3.X;
		float num9 = 0.05f + 0.1f * vector3.Y;
		float num10 = 0.01f + 0.1f * vector3.Z;
		float num11 = pos.Length();
		float num12 = 1f + vector3.X * 2f + 1f;
		num11 *= num12;
		float num13 = FloatUtil.Saturate(num11 / num3);
		float w = num8 * (MathF.Cos(num13 * (float)Math.PI) * 0.5f + 0.5f);
		Vector2 vector4 = new Vector2(id);
		Vector2 p = vector4 + pos * (20f + 50f * vector2.Z);
		Vector2 p2 = vector4 + Vector2.Normalize(pos) * (5f + 10f * vector.Z);
		float num14 = IQNoise2DALU(in p) * 0.4f + 0.6f;
		float num15 = (IQNoise2DALU(in p2) * 0.5f + 0.5f) * num14;
		float num16 = 1f - FloatUtil.Saturate(num11 / num12);
		float num17 = num16 * num16;
		float num18 = num17 * num15;
		float num19 = FloatUtil.Saturate(num17 * num14);
		if (num11 > 1f)
		{
			return new Vector4(num18, num19, x * num19, w);
		}
		if (num11 > num3)
		{
			float num20 = FloatUtil.Saturate((1f - num11) / (1f - num3));
			float num21 = num20 * num20;
			float num22 = 1f - num21;
			float x2 = FloatUtil.Saturate(num21 * num4 + num18 * num22);
			float y = FloatUtil.Saturate(num21 + num19 * num22);
			return new Vector4(x2, y, x, w);
		}
		if (num11 > num6)
		{
			return new Vector4(num4, 1f, x, w);
		}
		if (num11 > num7)
		{
			float num23 = num4 - num8;
			float num24 = FloatUtil.Saturate((num11 - num7) / (num6 - num7));
			float num25 = num24 * num24 * num24 * num23;
			return new Vector4(num8 + num25, 1f, x, w);
		}
		if (num11 <= num9 && num2 < 0.7f)
		{
			float num26 = num2 * 2.5f;
			float num27 = FloatUtil.Saturate((num9 - num11) / num9) * num10 * num26;
			return new Vector4(num8 + num27, 1f, x, w);
		}
		return new Vector4(num8, 1f, x, w);
	}

	public static Vector4 Volcano(float a, in Vector3 id, in Vector3 rp)
	{
		Vector3 vector = id * 3f;
		Vector3 vector2 = Hash33(vector);
		Vector3 vector3 = Hash33(vector + new Vector3(1f));
		Vector3 vector4 = Hash33(vector + new Vector3(2f));
		float x = vector2.X;
		float y = vector2.Y * 1.6f + 0.3f;
		float num = 0.05f + 0.15f * vector2.Z;
		float num2 = 0.4f + 0.5f * vector3.X;
		float num3 = 0f + 0.02f * vector3.Y;
		float num4 = num - num3;
		float num5 = 0f + 0.045f * vector3.Z;
		float num6 = 0.2f + 0.2f * vector4.X;
		float num7 = 0.2f + vector4.X * 5.9f + 1f;
		a *= num7;
		float num8 = 1f - FloatUtil.Saturate(a / (num7 * 0.5f));
		float w = (num6 - 2f) * num8 * 0.2f;
		Vector3 x2 = id + rp * (100f + 50f * vector3.Z);
		Vector3 x3 = id + Vector3.Normalize(rp) * (5f + 20f * vector2.Z);
		float num9 = IQNoise3DALU(in x2) * 0.4f + 0.6f;
		float num10 = (IQNoise3DALU(in x3) * 0.5f + 0.5f) * num9 * 1f;
		float num11 = MathF.Pow(num8 * 0.75f, y);
		float num12 = num11 * num10;
		float num13 = FloatUtil.Saturate(num11 * num9);
		if (a > 1f)
		{
			return new Vector4(num12, num13, x * num13, w);
		}
		if (a > num)
		{
			float num14 = MathF.Pow(FloatUtil.Saturate((1f - a) / (1f - num)), y);
			float num15 = 1f - num14;
			float x4 = FloatUtil.Saturate(num14 * num2 + num12 * num15);
			float y2 = FloatUtil.Saturate(num14 + num13 * num15);
			return new Vector4(x4, y2, x, w);
		}
		if (a > num4)
		{
			return new Vector4(num2, 1f, x, w);
		}
		if (a > num5)
		{
			float num16 = num2 - num6;
			float num17 = FloatUtil.Saturate((a - num5) / (num4 - num5));
			float num18 = num17 * num17 * num17 * num16;
			return new Vector4(num6 + num18, 1f, x, w);
		}
		return new Vector4(num6, 1f, x, w);
	}
}
