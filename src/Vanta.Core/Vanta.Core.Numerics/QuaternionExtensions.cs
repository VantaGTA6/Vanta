using System.Numerics;
using System.Runtime.CompilerServices;

namespace Vanta.Core.Numerics;

public static class QuaternionExtensions
{
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 Multiply(this Quaternion a, in Vector3 b)
	{
		float num = a.X * 2f;
		float num2 = a.Y * 2f;
		float num3 = a.Z * 2f;
		float num4 = a.W * num;
		float num5 = a.W * num2;
		float num6 = a.W * num3;
		float num7 = a.X * num;
		float num8 = a.X * num2;
		float num9 = a.X * num3;
		float num10 = a.Y * num2;
		float num11 = a.Y * num3;
		float num12 = a.Z * num3;
		return new Vector3(b.X * (1f - num10 - num12) + b.Y * (num8 - num6) + b.Z * (num9 + num5), b.X * (num8 + num6) + b.Y * (1f - num7 - num12) + b.Z * (num11 - num4), b.X * (num9 - num5) + b.Y * (num11 + num4) + b.Z * (1f - num7 - num10));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3D Multiply(this Quaternion a, in Vector3D b)
	{
		double num = a.X;
		double num2 = a.Y;
		double num3 = a.Z;
		double num4 = a.W;
		double num5 = num * 2.0;
		double num6 = num2 * 2.0;
		double num7 = num3 * 2.0;
		double num8 = num4 * num5;
		double num9 = num4 * num6;
		double num10 = num4 * num7;
		double num11 = num * num5;
		double num12 = num * num6;
		double num13 = num * num7;
		double num14 = num2 * num6;
		double num15 = num2 * num7;
		double num16 = num3 * num7;
		return new Vector3D(b.X * (1.0 - num14 - num16) + b.Y * (num12 - num10) + b.Z * (num13 + num9), b.X * (num12 + num10) + b.Y * (1.0 - num11 - num16) + b.Z * (num15 - num8), b.X * (num13 - num9) + b.Y * (num15 + num8) + b.Z * (1.0 - num11 - num14));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Matrix4x4 ToMatrix(this Quaternion q)
	{
		float num = q.X * q.X;
		float num2 = q.Y * q.Y;
		float num3 = q.Z * q.Z;
		float num4 = q.X * q.Y;
		float num5 = q.Z * q.W;
		float num6 = q.Z * q.X;
		float num7 = q.Y * q.W;
		float num8 = q.Y * q.Z;
		float num9 = q.X * q.W;
		return new Matrix4x4
		{
			M11 = 1f - 2f * (num2 + num3),
			M12 = 2f * (num4 + num5),
			M13 = 2f * (num6 - num7),
			M14 = 0f,
			M21 = 2f * (num4 - num5),
			M22 = 1f - 2f * (num3 + num),
			M23 = 2f * (num8 + num9),
			M24 = 0f,
			M31 = 2f * (num6 + num7),
			M32 = 2f * (num8 - num9),
			M33 = 1f - 2f * (num2 + num),
			M34 = 0f,
			M41 = 0f,
			M42 = 0f,
			M43 = 0f,
			M44 = 1f
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 ToVector4(this Quaternion q)
	{
		return new Vector4(q.X, q.Y, q.Z, q.W);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Quaternion NormalizeSafe(this in Quaternion q)
	{
		float num = q.LengthSquared();
		if (!float.IsFinite(num) || num < 1E-05f)
		{
			return Quaternion.Identity;
		}
		return Quaternion.Normalize(q);
	}
}
