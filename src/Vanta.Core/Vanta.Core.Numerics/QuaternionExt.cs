using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Vanta.Core.Numerics;

public static class QuaternionExt
{
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void LookAtLH(ref Vector3 eye, ref Vector3 target, ref Vector3 up, out Quaternion result)
	{
		Matrix3x3.LookAtLH(ref eye, ref target, ref up, out var result2);
		result = Quaternion.CreateFromRotationMatrix((Matrix4x4)result2);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Quaternion LookAtLH(Vector3 eye, Vector3 target, Vector3 up)
	{
		LookAtLH(ref eye, ref target, ref up, out var result);
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void LookAtRH(ref Vector3 eye, ref Vector3 target, ref Vector3 up, out Quaternion result)
	{
		Matrix3x3.LookAtRH(ref eye, ref target, ref up, out var result2);
		result = Quaternion.CreateFromRotationMatrix((Matrix4x4)result2);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Quaternion LookAtRH(Vector3 eye, Vector3 target, Vector3 up)
	{
		LookAtRH(ref eye, ref target, ref up, out var result);
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Quaternion CreateFromBasis(in Vector3 x, in Vector3 y, in Vector3 z)
	{
		Matrix4x4 m = Matrix4x4.Identity;
		m.Row1(new Vector4(x, 0f));
		m.Row2(new Vector4(y, 0f));
		m.Row3(new Vector4(z, 0f));
		return Quaternion.CreateFromRotationMatrix(m);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Quaternion CreateFromEulerAnglesRad(in Vector3 e)
	{
		float x = e.X * 0.5f;
		float x2 = e.Y * 0.5f;
		float x3 = e.Z * 0.5f;
		float num = MathF.Cos(x);
		float num2 = MathF.Sin(x);
		float num3 = MathF.Cos(x2);
		float num4 = MathF.Sin(x2);
		float num5 = MathF.Cos(x3);
		float num6 = MathF.Sin(x3);
		Quaternion result = default;
		result.W = num * num3 * num5 + num2 * num4 * num6;
		result.X = num2 * num3 * num5 - num * num4 * num6;
		result.Y = num * num4 * num5 + num2 * num3 * num6;
		result.Z = num * num3 * num6 - num2 * num4 * num5;
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 GetEulerAnglesRad(in Quaternion q)
	{
		float y = 2f * (q.W * q.X + q.Y * q.Z);
		float x = 1f - 2f * (q.X * q.X + q.Y * q.Y);
		float x2 = MathF.Atan2(y, x);
		float y2 = MathF.Sqrt(1f + 2f * (q.W * q.Y - q.X * q.Z));
		float x3 = MathF.Sqrt(1f - 2f * (q.W * q.Y - q.X * q.Z));
		float y3 = 2f * MathF.Atan2(y2, x3) - (float)Math.PI / 2f;
		float y4 = 2f * (q.W * q.Z + q.X * q.Y);
		float x4 = 1f - 2f * (q.Y * q.Y + q.Z * q.Z);
		float z = MathF.Atan2(y4, x4);
		return new Vector3(x2, y3, z).Sanitize();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 GetEulerAnglesDeg(in Quaternion q)
	{
		return GetEulerAnglesRad(in q) * (180f / (float)Math.PI);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Quaternion CreateFromEulerAnglesDeg(in Vector3 e)
	{
		return CreateFromEulerAnglesRad(e * ((float)Math.PI / 180f));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Quaternion NormalizePreserveAxis(in Quaternion q, int axis)
	{
		float f = q.X;
		Vector3 vector = new Vector3(q.Y, q.Z, q.W);
		switch (axis)
		{
		case 1:
			f = q.Y;
			vector = new Vector3(q.X, q.Z, q.W);
			break;
		case 2:
			f = q.Z;
			vector = new Vector3(q.X, q.Y, q.W);
			break;
		case 3:
			f = q.W;
			vector = new Vector3(q.X, q.Y, q.Z);
			break;
		}
		if (vector == Vector3.Zero)
		{
			if (axis == 3)
			{
				vector.X = 1f;
			}
			else
			{
				vector.Z = 1f;
			}
		}
		f = FloatUtil.Clamp(f, -1f, 1f);
		float num = f * f;
		Vector3 vector2 = vector * vector;
		float num2 = vector.LengthSquared();
		float num3 = MathF.Max(0f, 1f - num);
		Vector3 vector3 = Vector3.SquareRoot(vector2 * (num3 / num2));
		return axis switch
		{
			1 => new Quaternion(vector3.X, f, vector3.Y, vector3.Z), 
			2 => new Quaternion(vector3.X, vector3.Y, f, vector3.Z), 
			3 => new Quaternion(vector3.X, vector3.Y, vector3.Z, f), 
			_ => new Quaternion(f, vector3.X, vector3.Y, vector3.Z), 
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Quaternion FastLerp(in Quaternion a, in Quaternion b, float v)
	{
		Quaternion value = default;
		float num = 1f - v;
		value.X = num * a.X + v * b.X;
		value.Y = num * a.Y + v * b.Y;
		value.Z = num * a.Z + v * b.Z;
		value.W = num * a.W + v * b.W;
		return Quaternion.Normalize(value);
	}
}
