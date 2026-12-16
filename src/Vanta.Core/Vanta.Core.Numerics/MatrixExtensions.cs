using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Vanta.Core.Numerics;

public static class MatrixExtensions
{
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 Row1(this Matrix4x4 m)
	{
		return new Vector4(m.M11, m.M12, m.M13, m.M14);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 Row2(this Matrix4x4 m)
	{
		return new Vector4(m.M21, m.M22, m.M23, m.M24);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 Row3(this Matrix4x4 m)
	{
		return new Vector4(m.M31, m.M32, m.M33, m.M34);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 Row4(this Matrix4x4 m)
	{
		return new Vector4(m.M41, m.M42, m.M43, m.M44);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 Column1(this Matrix4x4 m)
	{
		return new Vector4(m.M11, m.M21, m.M31, m.M41);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 Column2(this Matrix4x4 m)
	{
		return new Vector4(m.M12, m.M22, m.M32, m.M42);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 Column3(this Matrix4x4 m)
	{
		return new Vector4(m.M13, m.M23, m.M33, m.M43);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 Column4(this Matrix4x4 m)
	{
		return new Vector4(m.M14, m.M24, m.M34, m.M44);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void Row1(this ref Matrix4x4 m, in Vector4 v)
	{
		m.M11 = v.X;
		m.M12 = v.Y;
		m.M13 = v.Z;
		m.M14 = v.W;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void Row2(this ref Matrix4x4 m, in Vector4 v)
	{
		m.M21 = v.X;
		m.M22 = v.Y;
		m.M23 = v.Z;
		m.M24 = v.W;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void Row3(this ref Matrix4x4 m, in Vector4 v)
	{
		m.M31 = v.X;
		m.M32 = v.Y;
		m.M33 = v.Z;
		m.M34 = v.W;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void Row4(this ref Matrix4x4 m, in Vector4 v)
	{
		m.M41 = v.X;
		m.M42 = v.Y;
		m.M43 = v.Z;
		m.M44 = v.W;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void Row(this ref Matrix4x4 m, in Vector4 v, int r)
	{
		switch (r)
		{
		case 0:
			m.Row1(in v);
			break;
		case 1:
			m.Row2(in v);
			break;
		case 2:
			m.Row3(in v);
			break;
		case 3:
			m.Row4(in v);
			break;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void Column1(this ref Matrix4x4 m, in Vector4 v)
	{
		m.M11 = v.X;
		m.M21 = v.Y;
		m.M31 = v.Z;
		m.M41 = v.W;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void Column2(this ref Matrix4x4 m, in Vector4 v)
	{
		m.M12 = v.X;
		m.M22 = v.Y;
		m.M32 = v.Z;
		m.M42 = v.W;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void Column3(this ref Matrix4x4 m, in Vector4 v)
	{
		m.M13 = v.X;
		m.M23 = v.Y;
		m.M33 = v.Z;
		m.M43 = v.W;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void Column4(this ref Matrix4x4 m, in Vector4 v)
	{
		m.M14 = v.X;
		m.M24 = v.Y;
		m.M34 = v.Z;
		m.M44 = v.W;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void Column(this ref Matrix4x4 m, in Vector4 v, int c)
	{
		switch (c)
		{
		case 0:
			m.Column1(in v);
			break;
		case 1:
			m.Column2(in v);
			break;
		case 2:
			m.Column3(in v);
			break;
		case 3:
			m.Column4(in v);
			break;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 Scale(this Matrix4x4 m)
	{
		return new Vector3(m.M11, m.M22, m.M33);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void Scale(this ref Matrix4x4 m, in Vector3 v)
	{
		m.M11 = v.X;
		m.M22 = v.Y;
		m.M33 = v.Z;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Matrix4x4 Abs(this Matrix4x4 m)
	{
		return new Matrix4x4(MathF.Abs(m.M11), MathF.Abs(m.M12), MathF.Abs(m.M13), MathF.Abs(m.M14), MathF.Abs(m.M21), MathF.Abs(m.M22), MathF.Abs(m.M23), MathF.Abs(m.M24), MathF.Abs(m.M31), MathF.Abs(m.M32), MathF.Abs(m.M33), MathF.Abs(m.M34), MathF.Abs(m.M41), MathF.Abs(m.M42), MathF.Abs(m.M43), MathF.Abs(m.M44));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 MultiplyW(this Matrix4x4 m, in Vector3 v)
	{
		float num = m.M11 * v.X + m.M21 * v.Y + m.M31 * v.Z + m.M41;
		float num2 = m.M12 * v.X + m.M22 * v.Y + m.M32 * v.Z + m.M42;
		float num3 = m.M13 * v.X + m.M23 * v.Y + m.M33 * v.Z + m.M43;
		float value = m.M14 * v.X + m.M24 * v.Y + m.M34 * v.Z + m.M44;
		float num4 = 1f / Math.Abs(value);
		return new Vector3(num * num4, num2 * num4, num3 * num4);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 Multiply(this Matrix4x4 m, in Vector3 v)
	{
		float x = m.M11 * v.X + m.M21 * v.Y + m.M31 * v.Z + m.M41;
		float y = m.M12 * v.X + m.M22 * v.Y + m.M32 * v.Z + m.M42;
		float z = m.M13 * v.X + m.M23 * v.Y + m.M33 * v.Z + m.M43;
		return new Vector3(x, y, z);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 MultiplyRot(this Matrix4x4 m, in Vector3 v)
	{
		float x = m.M11 * v.X + m.M21 * v.Y + m.M31 * v.Z;
		float y = m.M12 * v.X + m.M22 * v.Y + m.M32 * v.Z;
		float z = m.M13 * v.X + m.M23 * v.Y + m.M33 * v.Z;
		return new Vector3(x, y, z);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 Multiply(this Matrix4x4 m, in Vector4 v)
	{
		float x = m.M11 * v.X + m.M21 * v.Y + m.M31 * v.Z + m.M41;
		float y = m.M12 * v.X + m.M22 * v.Y + m.M32 * v.Z + m.M42;
		float z = m.M13 * v.X + m.M23 * v.Y + m.M33 * v.Z + m.M43;
		float w = m.M14 * v.X + m.M24 * v.Y + m.M34 * v.Z + m.M44;
		return new Vector4(x, y, z, w);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Quaternion ToQuaternion(this Matrix4x4 m)
	{
		Matrix4x4 matrix = m;
		matrix.Translation = Vector3.Zero;
		return Quaternion.CreateFromRotationMatrix(matrix);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Matrix4x4 ToRotationMatrix(this Matrix4x4 m)
	{
		return new Matrix4x4(m.M11, m.M12, m.M13, 0f, m.M21, m.M22, m.M23, 0f, m.M31, m.M32, m.M33, 0f, 0f, 0f, 0f, 1f);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool Decompose(this Matrix4x4 m, out Vector3 scale, out Quaternion rotation, out Vector3 translation)
	{
		translation.X = m.M41;
		translation.Y = m.M42;
		translation.Z = m.M43;
		scale.X = MathF.Sqrt(m.M11 * m.M11 + m.M12 * m.M12 + m.M13 * m.M13);
		scale.Y = MathF.Sqrt(m.M21 * m.M21 + m.M22 * m.M22 + m.M23 * m.M23);
		scale.Z = MathF.Sqrt(m.M31 * m.M31 + m.M32 * m.M32 + m.M33 * m.M33);
		if (FloatUtil.IsZero(scale.X) || FloatUtil.IsZero(scale.Y) || FloatUtil.IsZero(scale.Z))
		{
			rotation = Quaternion.Identity;
			return false;
		}
		rotation = Quaternion.CreateFromRotationMatrix(new Matrix4x4
		{
			M11 = m.M11 / scale.X,
			M12 = m.M12 / scale.X,
			M13 = m.M13 / scale.X,
			M21 = m.M21 / scale.Y,
			M22 = m.M22 / scale.Y,
			M23 = m.M23 / scale.Y,
			M31 = m.M31 / scale.Z,
			M32 = m.M32 / scale.Z,
			M33 = m.M33 / scale.Z,
			M44 = 1f
		});
		return true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float[] ToArray(this Matrix4x4 m)
	{
		return new float[16]
		{
			m.M11, m.M12, m.M13, m.M14, m.M21, m.M22, m.M23, m.M24, m.M31, m.M32,
			m.M33, m.M34, m.M41, m.M42, m.M43, m.M44
		};
	}
}
