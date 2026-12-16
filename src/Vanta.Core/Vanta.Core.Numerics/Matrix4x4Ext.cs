using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Vanta.Core.Numerics;

public static class Matrix4x4Ext
{
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Matrix4x4 Invert(in Matrix4x4 m)
	{
		Matrix4x4.Invert(m, out var result);
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Matrix4x4 FromArray(float[] values)
	{
		if (values == null)
		{
			throw new ArgumentNullException("values");
		}
		if (values.Length != 16)
		{
			throw new ArgumentOutOfRangeException("values", "There must be sixteen and only sixteen input values for Matrix.");
		}
		return new Matrix4x4
		{
			M11 = values[0],
			M12 = values[1],
			M13 = values[2],
			M14 = values[3],
			M21 = values[4],
			M22 = values[5],
			M23 = values[6],
			M24 = values[7],
			M31 = values[8],
			M32 = values[9],
			M33 = values[10],
			M34 = values[11],
			M41 = values[12],
			M42 = values[13],
			M43 = values[14],
			M44 = values[15]
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void Transformation(ref Vector3 scaling, ref Quaternion rotation, ref Vector3 translation, out Matrix4x4 result)
	{
		result = Matrix4x4.CreateScale(scaling) * Matrix4x4.CreateFromQuaternion(rotation) * Matrix4x4.CreateTranslation(translation);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Matrix4x4 Transformation(Vector3 scaling, Quaternion rotation, Vector3 translation)
	{
		Transformation(ref scaling, ref rotation, ref translation, out var result);
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void TransformCoordinate(ref Vector3 coordinate, ref Matrix4x4 transform, out Vector3 result)
	{
		Vector4 vector = new Vector4
		{
			X = coordinate.X * transform.M11 + coordinate.Y * transform.M21 + coordinate.Z * transform.M31 + transform.M41,
			Y = coordinate.X * transform.M12 + coordinate.Y * transform.M22 + coordinate.Z * transform.M32 + transform.M42,
			Z = coordinate.X * transform.M13 + coordinate.Y * transform.M23 + coordinate.Z * transform.M33 + transform.M43,
			W = 1f / (coordinate.X * transform.M14 + coordinate.Y * transform.M24 + coordinate.Z * transform.M34 + transform.M44)
		};
		result = new Vector3(vector.X * vector.W, vector.Y * vector.W, vector.Z * vector.W);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 TransformCoordinate(Vector3 coordinate, Matrix4x4 transform)
	{
		TransformCoordinate(ref coordinate, ref transform, out var result);
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float BicubicInterpolate(in Matrix4x4 h, float x, float y)
	{
		float v = FloatUtil.CatmullRom(h.M11, h.M21, h.M31, h.M41, x);
		float v2 = FloatUtil.CatmullRom(h.M12, h.M22, h.M32, h.M42, x);
		float v3 = FloatUtil.CatmullRom(h.M13, h.M23, h.M33, h.M43, x);
		float v4 = FloatUtil.CatmullRom(h.M14, h.M24, h.M34, h.M44, x);
		return FloatUtil.CatmullRom(v, v2, v3, v4, y);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float BicubicInterpolate(in Matrix4x4 h, float x, float y, out float dx, out float dy)
	{
		float v = FloatUtil.CatmullRom(h.M11, h.M21, h.M31, h.M41, x, out var d);
		float v2 = FloatUtil.CatmullRom(h.M12, h.M22, h.M32, h.M42, x, out var d2);
		float v3 = FloatUtil.CatmullRom(h.M13, h.M23, h.M33, h.M43, x, out var d3);
		float v4 = FloatUtil.CatmullRom(h.M14, h.M24, h.M34, h.M44, x, out var d4);
		float result = FloatUtil.CatmullRom(v, v2, v3, v4, y, out dy);
		dx = FloatUtil.CatmullRom(d, d2, d3, d4, y);
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static double BicubicInterpolate(in Matrix4x4 h, double x, double y)
	{
		double v = FloatUtil.CatmullRom(h.M11, h.M21, h.M31, h.M41, x);
		double v2 = FloatUtil.CatmullRom(h.M12, h.M22, h.M32, h.M42, x);
		double v3 = FloatUtil.CatmullRom(h.M13, h.M23, h.M33, h.M43, x);
		double v4 = FloatUtil.CatmullRom(h.M14, h.M24, h.M34, h.M44, x);
		return FloatUtil.CatmullRom(v, v2, v3, v4, y);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static double BicubicInterpolate(in Matrix4x4 h, double x, double y, out double dx, out double dy)
	{
		double v = FloatUtil.CatmullRom(h.M11, h.M21, h.M31, h.M41, x, out var d);
		double v2 = FloatUtil.CatmullRom(h.M12, h.M22, h.M32, h.M42, x, out var d2);
		double v3 = FloatUtil.CatmullRom(h.M13, h.M23, h.M33, h.M43, x, out var d3);
		double v4 = FloatUtil.CatmullRom(h.M14, h.M24, h.M34, h.M44, x, out var d4);
		double result = FloatUtil.CatmullRom(v, v2, v3, v4, y, out dy);
		dx = FloatUtil.CatmullRom(d, d2, d3, d4, y);
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void LookAtLH(ref Vector3 eye, ref Vector3 target, ref Vector3 up, out Matrix4x4 result)
	{
		Vector3 vector = Vector3.Normalize(Vector3.Subtract(target, eye));
		Vector3 vector2 = Vector3.Normalize(Vector3.Cross(up, vector));
		Vector3 vector3 = Vector3.Cross(vector, vector2);
		result = Matrix4x4.Identity;
		result.M11 = vector2.X;
		result.M21 = vector2.Y;
		result.M31 = vector2.Z;
		result.M12 = vector3.X;
		result.M22 = vector3.Y;
		result.M32 = vector3.Z;
		result.M13 = vector.X;
		result.M23 = vector.Y;
		result.M33 = vector.Z;
		result.M41 = Vector3.Dot(vector2, eye);
		result.M42 = Vector3.Dot(vector3, eye);
		result.M43 = Vector3.Dot(vector, eye);
		result.M41 = 0f - result.M41;
		result.M42 = 0f - result.M42;
		result.M43 = 0f - result.M43;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Matrix4x4 LookAtLH(Vector3 eye, Vector3 target, Vector3 up)
	{
		LookAtLH(ref eye, ref target, ref up, out var result);
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void LookAtRH(ref Vector3 eye, ref Vector3 target, ref Vector3 up, out Matrix4x4 result)
	{
		Vector3 vector = Vector3.Normalize(Vector3.Subtract(eye, target));
		Vector3 vector2 = Vector3.Normalize(Vector3.Cross(up, vector));
		Vector3 vector3 = Vector3.Cross(vector, vector2);
		result = Matrix4x4.Identity;
		result.M11 = vector2.X;
		result.M21 = vector2.Y;
		result.M31 = vector2.Z;
		result.M12 = vector3.X;
		result.M22 = vector3.Y;
		result.M32 = vector3.Z;
		result.M13 = vector.X;
		result.M23 = vector.Y;
		result.M33 = vector.Z;
		result.M41 = Vector3.Dot(vector2, eye);
		result.M42 = Vector3.Dot(vector3, eye);
		result.M43 = Vector3.Dot(vector, eye);
		result.M41 = 0f - result.M41;
		result.M42 = 0f - result.M42;
		result.M43 = 0f - result.M43;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Matrix4x4 LookAtRH(Vector3 eye, Vector3 target, Vector3 up)
	{
		LookAtRH(ref eye, ref target, ref up, out var result);
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void OrthoLH(float width, float height, float znear, float zfar, out Matrix4x4 result)
	{
		float num = width * 0.5f;
		float num2 = height * 0.5f;
		OrthoOffCenterLH(0f - num, num, 0f - num2, num2, znear, zfar, out result);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Matrix4x4 OrthoLH(float width, float height, float znear, float zfar)
	{
		OrthoLH(width, height, znear, zfar, out var result);
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void OrthoRH(float width, float height, float znear, float zfar, out Matrix4x4 result)
	{
		float num = width * 0.5f;
		float num2 = height * 0.5f;
		OrthoOffCenterRH(0f - num, num, 0f - num2, num2, znear, zfar, out result);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Matrix4x4 OrthoRH(float width, float height, float znear, float zfar)
	{
		OrthoRH(width, height, znear, zfar, out var result);
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void OrthoOffCenterLH(float left, float right, float bottom, float top, float znear, float zfar, out Matrix4x4 result)
	{
		float num = 1f / (zfar - znear);
		result = Matrix4x4.Identity;
		result.M11 = 2f / (right - left);
		result.M22 = 2f / (top - bottom);
		result.M33 = num;
		result.M41 = (left + right) / (left - right);
		result.M42 = (top + bottom) / (bottom - top);
		result.M43 = (0f - znear) * num;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Matrix4x4 OrthoOffCenterLH(float left, float right, float bottom, float top, float znear, float zfar)
	{
		OrthoOffCenterLH(left, right, bottom, top, znear, zfar, out var result);
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void OrthoOffCenterRH(float left, float right, float bottom, float top, float znear, float zfar, out Matrix4x4 result)
	{
		OrthoOffCenterLH(left, right, bottom, top, znear, zfar, out result);
		result.M33 *= -1f;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Matrix4x4 OrthoOffCenterRH(float left, float right, float bottom, float top, float znear, float zfar)
	{
		OrthoOffCenterRH(left, right, bottom, top, znear, zfar, out var result);
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void PerspectiveLH(float width, float height, float znear, float zfar, out Matrix4x4 result)
	{
		float num = width * 0.5f;
		float num2 = height * 0.5f;
		PerspectiveOffCenterLH(0f - num, num, 0f - num2, num2, znear, zfar, out result);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Matrix4x4 PerspectiveLH(float width, float height, float znear, float zfar)
	{
		PerspectiveLH(width, height, znear, zfar, out var result);
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void PerspectiveRH(float width, float height, float znear, float zfar, out Matrix4x4 result)
	{
		float num = width * 0.5f;
		float num2 = height * 0.5f;
		PerspectiveOffCenterRH(0f - num, num, 0f - num2, num2, znear, zfar, out result);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Matrix4x4 PerspectiveRH(float width, float height, float znear, float zfar)
	{
		PerspectiveRH(width, height, znear, zfar, out var result);
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void PerspectiveFovLH(float fov, float aspect, float znear, float zfar, out Matrix4x4 result)
	{
		float num = (float)(1.0 / Math.Tan(fov * 0.5f));
		float num2 = zfar / (zfar - znear);
		result = default;
		result.M11 = num / aspect;
		result.M22 = num;
		result.M33 = num2;
		result.M34 = 1f;
		result.M43 = (0f - num2) * znear;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Matrix4x4 PerspectiveFovLH(float fov, float aspect, float znear, float zfar)
	{
		PerspectiveFovLH(fov, aspect, znear, zfar, out var result);
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void PerspectiveFovRH(float fov, float aspect, float znear, float zfar, out Matrix4x4 result)
	{
		float num = (float)(1.0 / Math.Tan(fov * 0.5f));
		float num2 = zfar / (znear - zfar);
		result = default;
		result.M11 = num / aspect;
		result.M22 = num;
		result.M33 = num2;
		result.M34 = -1f;
		result.M43 = num2 * znear;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Matrix4x4 PerspectiveFovRH(float fov, float aspect, float znear, float zfar)
	{
		PerspectiveFovRH(fov, aspect, znear, zfar, out var result);
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void PerspectiveOffCenterLH(float left, float right, float bottom, float top, float znear, float zfar, out Matrix4x4 result)
	{
		float num = zfar / (zfar - znear);
		result = default;
		result.M11 = 2f * znear / (right - left);
		result.M22 = 2f * znear / (top - bottom);
		result.M31 = (left + right) / (left - right);
		result.M32 = (top + bottom) / (bottom - top);
		result.M33 = num;
		result.M34 = 1f;
		result.M43 = (0f - znear) * num;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Matrix4x4 PerspectiveOffCenterLH(float left, float right, float bottom, float top, float znear, float zfar)
	{
		PerspectiveOffCenterLH(left, right, bottom, top, znear, zfar, out var result);
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void PerspectiveOffCenterRH(float left, float right, float bottom, float top, float znear, float zfar, out Matrix4x4 result)
	{
		PerspectiveOffCenterLH(left, right, bottom, top, znear, zfar, out result);
		result.M31 *= -1f;
		result.M32 *= -1f;
		result.M33 *= -1f;
		result.M34 *= -1f;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Matrix4x4 PerspectiveOffCenterRH(float left, float right, float bottom, float top, float znear, float zfar)
	{
		PerspectiveOffCenterRH(left, right, bottom, top, znear, zfar, out var result);
		return result;
	}
}
