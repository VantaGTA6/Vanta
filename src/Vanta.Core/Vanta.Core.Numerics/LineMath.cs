using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Vanta.Core.Numerics;

public static class LineMath
{
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float PointSegmentDistance(in Vector3 v, in Vector3 a, in Vector3 b)
	{
		Vector3 vector = b - a;
		Vector3 vector2 = v - a;
		if (Vector3.Dot(vector2, vector) <= 0f)
		{
			return vector2.Length();
		}
		Vector3 vector3 = v - b;
		if (Vector3.Dot(vector3, vector) >= 0f)
		{
			return vector3.Length();
		}
		return Vector3.Cross(vector, vector2).Length() / vector.Length();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float PointSegmentDistance(in Vector2 v, in Vector2 a, in Vector2 b)
	{
		Vector2 vector = b - a;
		Vector2 value = v - a;
		float num = vector.LengthSquared();
		if (num == 0f)
		{
			return value.Length();
		}
		float num2 = FloatUtil.Saturate(Vector2.Dot(value, vector) / num);
		return (a + num2 * vector - v).Length();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 PointSegmentNormal(in Vector3 v, in Vector3 a, in Vector3 b)
	{
		Vector3 vector = b - a;
		Vector3 vector2 = v - a;
		if (Vector3.Dot(vector2, vector) <= 0f)
		{
			return Vector3.Normalize(vector2);
		}
		Vector3 vector3 = v - b;
		if (Vector3.Dot(vector3, vector) >= 0f)
		{
			return Vector3.Normalize(vector3);
		}
		return Vector3.Normalize(Vector3.Cross(Vector3.Cross(vector, vector2), vector));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float PointRayDist(in Vector3 p, in Vector3 ro, in Vector3 rd)
	{
		return Vector3.Cross(rd, p - ro).Length();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float PointRayDist(in Vector3 p, in Ray ray)
	{
		return Vector3.Cross(ray.Direction, p - ray.Position).Length();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private static bool SegmentAxisIntersection(float v0x, float v0y, float v1x, float a0x, float a0y, float a1y, float dx, float dy)
	{
		float num = (a0x - v0x) / dx;
		float num2 = v0y + dy * num;
		if (num2 >= a0y)
		{
			return num2 <= a1y;
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool SegmentBoxIntersection(in Vector2 v0, in Vector2 v1, in Vector2 min, in Vector2 max)
	{
		bool flag = v0.X - min.X > 0f != v1.X - min.X > 0f;
		bool flag2 = v0.Y - min.Y > 0f != v1.Y - min.Y > 0f;
		bool flag3 = v0.X - max.X > 0f != v1.X - max.X > 0f;
		bool flag4 = v0.Y - max.Y > 0f != v1.Y - max.Y > 0f;
		if (!(flag | flag3) || !(flag2 | flag4))
		{
			return false;
		}
		float num = v1.X - v0.X;
		float num2 = v1.Y - v0.Y;
		if (MathF.Abs(num) < 1E-06f)
		{
			return false;
		}
		if (MathF.Abs(num2) < 1E-06f)
		{
			return false;
		}
		if (flag && SegmentAxisIntersection(v0.X, v0.Y, v1.X, min.X, min.Y, max.Y, num, num2))
		{
			return true;
		}
		if (flag3 && SegmentAxisIntersection(v0.X, v0.Y, v1.X, max.X, min.Y, max.Y, num, num2))
		{
			return true;
		}
		if (flag2 && SegmentAxisIntersection(v0.Y, v0.X, v1.Y, min.Y, min.X, max.X, num2, num))
		{
			return true;
		}
		if (flag4 && SegmentAxisIntersection(v0.Y, v0.X, v1.Y, max.Y, min.X, max.X, num2, num))
		{
			return true;
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool SegmentSegmentIntersection(in Vector2 v1, in Vector2 v2, in Vector2 v3, in Vector2 v4, out Vector2 p)
	{
		float num = (v1.X - v3.X) * (v3.Y - v4.Y) - (v1.Y - v3.Y) * (v3.X - v4.X);
		float num2 = (v1.X - v3.X) * (v1.Y - v2.Y) - (v1.Y - v3.Y) * (v1.X - v2.X);
		float num3 = (v1.X - v2.X) * (v3.Y - v4.Y) - (v1.Y - v2.Y) * (v3.X - v4.X);
		if (MathF.Abs(num3) < 1E-06f)
		{
			p = Vector2.Zero;
			return false;
		}
		p = v1 + (v2 - v1) * (num / num3);
		if (!(num3 > 0f))
		{
			if (num >= num3 && num <= 0f && num2 >= num3)
			{
				return num2 <= 0f;
			}
			return false;
		}
		if (num >= 0f && num <= num3 && num2 >= 0f)
		{
			return num2 <= num3;
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static int PointSegmentWinding(in Vector2 s, in Vector2 p1, in Vector2 p2)
	{
		Vector2 vector = p1 - s;
		Vector2 vector2 = p2 - s;
		if (vector.Y > 0f != vector2.Y > 0f)
		{
			float num = (0f - vector.Y) / (vector2.Y - vector.Y);
			if (vector.X + (vector2.X - vector.X) * num > 0f)
			{
				if (!(vector2.Y > vector.Y))
				{
					return -1;
				}
				return 1;
			}
		}
		return 0;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float DistanceFieldTest(in Vector2 s, in Vector2 p1, in Vector2 p2, out int winding)
	{
		winding = PointSegmentWinding(in s, in p1, in p2);
		return PointSegmentDistance(in s, in p1, in p2);
	}
}
