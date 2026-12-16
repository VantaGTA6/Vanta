using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Vanta.Core.Numerics;

public static class Collision
{
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void ClosestPointPointTriangle(ref Vector3 point, ref Vector3 vertex1, ref Vector3 vertex2, ref Vector3 vertex3, out Vector3 result)
	{
		Vector3 vector = vertex2 - vertex1;
		Vector3 vector2 = vertex3 - vertex1;
		Vector3 vector3 = point - vertex1;
		float num = Vector3.Dot(vector, vector3);
		float num2 = Vector3.Dot(vector2, vector3);
		if (num <= 0f && num2 <= 0f)
		{
			result = vertex1;
			return;
		}
		Vector3 vector4 = point - vertex2;
		float num3 = Vector3.Dot(vector, vector4);
		float num4 = Vector3.Dot(vector2, vector4);
		if (num3 >= 0f && num4 <= num3)
		{
			result = vertex2;
			return;
		}
		float num5 = num * num4 - num3 * num2;
		if (num5 <= 0f && num >= 0f && num3 <= 0f)
		{
			float num6 = num / (num - num3);
			result = vertex1 + num6 * vector;
			return;
		}
		Vector3 vector5 = point - vertex3;
		float num7 = Vector3.Dot(vector, vector5);
		float num8 = Vector3.Dot(vector2, vector5);
		if (num8 >= 0f && num7 <= num8)
		{
			result = vertex3;
			return;
		}
		float num9 = num7 * num2 - num * num8;
		if (num9 <= 0f && num2 >= 0f && num8 <= 0f)
		{
			float num10 = num2 / (num2 - num8);
			result = vertex1 + num10 * vector2;
			return;
		}
		float num11 = num3 * num8 - num7 * num4;
		if (num11 <= 0f && num4 - num3 >= 0f && num7 - num8 >= 0f)
		{
			float num12 = (num4 - num3) / (num4 - num3 + (num7 - num8));
			result = vertex2 + num12 * (vertex3 - vertex2);
			return;
		}
		float num13 = 1f / (num11 + num9 + num5);
		float num14 = num9 * num13;
		float num15 = num5 * num13;
		result = vertex1 + vector * num14 + vector2 * num15;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void ClosestPointPlanePoint(ref Plane plane, ref Vector3 point, out Vector3 result)
	{
		float num = Vector3.Dot(plane.Normal, point) - plane.D;
		result = point - num * plane.Normal;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void ClosestPointBoxPoint(ref BoundingBox box, ref Vector3 point, out Vector3 result)
	{
		Vector3 value = Vector3.Max(point, box.Minimum);
		result = Vector3.Min(value, box.Maximum);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void ClosestPointSpherePoint(ref BoundingSphere sphere, ref Vector3 point, out Vector3 result)
	{
		result = Vector3.Subtract(point, sphere.Center);
		result = Vector3.Normalize(result);
		result *= sphere.Radius;
		result += sphere.Center;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void ClosestPointSphereSphere(ref BoundingSphere sphere1, ref BoundingSphere sphere2, out Vector3 result)
	{
		result = Vector3.Subtract(sphere2.Center, sphere1.Center);
		result = Vector3.Normalize(result);
		result *= sphere1.Radius;
		result += sphere1.Center;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float DistancePlanePoint(ref Plane plane, ref Vector3 point)
	{
		return Vector3.Dot(plane.Normal, point) - plane.D;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float DistanceBoxPoint(ref BoundingBox box, ref Vector3 point)
	{
		float num = 0f;
		if (point.X < box.Minimum.X)
		{
			num += (box.Minimum.X - point.X) * (box.Minimum.X - point.X);
		}
		if (point.X > box.Maximum.X)
		{
			num += (point.X - box.Maximum.X) * (point.X - box.Maximum.X);
		}
		if (point.Y < box.Minimum.Y)
		{
			num += (box.Minimum.Y - point.Y) * (box.Minimum.Y - point.Y);
		}
		if (point.Y > box.Maximum.Y)
		{
			num += (point.Y - box.Maximum.Y) * (point.Y - box.Maximum.Y);
		}
		if (point.Z < box.Minimum.Z)
		{
			num += (box.Minimum.Z - point.Z) * (box.Minimum.Z - point.Z);
		}
		if (point.Z > box.Maximum.Z)
		{
			num += (point.Z - box.Maximum.Z) * (point.Z - box.Maximum.Z);
		}
		return MathF.Sqrt(num);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float DistanceBoxBox(ref BoundingBox box1, ref BoundingBox box2)
	{
		float num = 0f;
		if (box1.Minimum.X > box2.Maximum.X)
		{
			float num2 = box2.Maximum.X - box1.Minimum.X;
			num += num2 * num2;
		}
		else if (box2.Minimum.X > box1.Maximum.X)
		{
			float num3 = box1.Maximum.X - box2.Minimum.X;
			num += num3 * num3;
		}
		if (box1.Minimum.Y > box2.Maximum.Y)
		{
			float num4 = box2.Maximum.Y - box1.Minimum.Y;
			num += num4 * num4;
		}
		else if (box2.Minimum.Y > box1.Maximum.Y)
		{
			float num5 = box1.Maximum.Y - box2.Minimum.Y;
			num += num5 * num5;
		}
		if (box1.Minimum.Z > box2.Maximum.Z)
		{
			float num6 = box2.Maximum.Z - box1.Minimum.Z;
			num += num6 * num6;
		}
		else if (box2.Minimum.Z > box1.Maximum.Z)
		{
			float num7 = box1.Maximum.Z - box2.Minimum.Z;
			num += num7 * num7;
		}
		return MathF.Sqrt(num);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float DistanceSpherePoint(ref BoundingSphere sphere, ref Vector3 point)
	{
		return Math.Max(Vector3.Distance(sphere.Center, point) - sphere.Radius, 0f);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float DistanceSphereSphere(ref BoundingSphere sphere1, ref BoundingSphere sphere2)
	{
		return Math.Max(Vector3.Distance(sphere1.Center, sphere2.Center) - (sphere1.Radius + sphere2.Radius), 0f);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool RayIntersectsPoint(ref Ray ray, ref Vector3 point)
	{
		Vector3 vector = Vector3.Subtract(ray.Position, point);
		float num = Vector3.Dot(vector, ray.Direction);
		float num2 = Vector3.Dot(vector, vector) - 1E-06f;
		if (num2 > 0f && num > 0f)
		{
			return false;
		}
		if (num * num - num2 < 0f)
		{
			return false;
		}
		return true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool RayIntersectsRay(ref Ray ray1, ref Ray ray2, out Vector3 point)
	{
		Vector3 vector = Vector3.Cross(ray1.Direction, ray2.Direction);
		float num = vector.Length();
		if (FloatUtil.IsZero(num) && FloatUtil.NearEqual(ray2.Position.X, ray1.Position.X) && FloatUtil.NearEqual(ray2.Position.Y, ray1.Position.Y) && FloatUtil.NearEqual(ray2.Position.Z, ray1.Position.Z))
		{
			point = Vector3.Zero;
			return true;
		}
		num *= num;
		float num2 = ray2.Position.X - ray1.Position.X;
		float num3 = ray2.Position.Y - ray1.Position.Y;
		float num4 = ray2.Position.Z - ray1.Position.Z;
		float x = ray2.Direction.X;
		float y = ray2.Direction.Y;
		float z = ray2.Direction.Z;
		float x2 = vector.X;
		float y2 = vector.Y;
		float z2 = vector.Z;
		float num5 = num2 * y * z2 + num3 * z * x2 + num4 * x * y2 - num2 * z * y2 - num3 * x * z2 - num4 * y * x2;
		x = ray1.Direction.X;
		y = ray1.Direction.Y;
		z = ray1.Direction.Z;
		float num6 = num2 * y * z2 + num3 * z * x2 + num4 * x * y2 - num2 * z * y2 - num3 * x * z2 - num4 * y * x2;
		float num7 = num5 / num;
		float num8 = num6 / num;
		Vector3 vector2 = ray1.Position + num7 * ray1.Direction;
		Vector3 vector3 = ray2.Position + num8 * ray2.Direction;
		if (!FloatUtil.NearEqual(vector3.X, vector2.X) || !FloatUtil.NearEqual(vector3.Y, vector2.Y) || !FloatUtil.NearEqual(vector3.Z, vector2.Z))
		{
			point = Vector3.Zero;
			return false;
		}
		point = vector2;
		return true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool RayIntersectsPlane(ref Ray ray, ref Plane plane, out float distance)
	{
		float num = Vector3.Dot(plane.Normal, ray.Direction);
		if (FloatUtil.IsZero(num))
		{
			distance = 0f;
			return false;
		}
		float num2 = Vector3.Dot(plane.Normal, ray.Position);
		distance = (0f - plane.D - num2) / num;
		if (distance < 0f)
		{
			distance = 0f;
			return false;
		}
		return true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool RayIntersectsPlane(ref Ray ray, ref Plane plane, out Vector3 point)
	{
		if (!RayIntersectsPlane(ref ray, ref plane, out float distance))
		{
			point = Vector3.Zero;
			return false;
		}
		point = ray.Position + ray.Direction * distance;
		return true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool RayIntersectsTriangle(ref Ray ray, ref Vector3 vertex1, ref Vector3 vertex2, ref Vector3 vertex3, out float distance)
	{
		Vector3 vector = default;
		vector.X = vertex2.X - vertex1.X;
		vector.Y = vertex2.Y - vertex1.Y;
		vector.Z = vertex2.Z - vertex1.Z;
		Vector3 vector2 = default;
		vector2.X = vertex3.X - vertex1.X;
		vector2.Y = vertex3.Y - vertex1.Y;
		vector2.Z = vertex3.Z - vertex1.Z;
		Vector3 vector3 = default;
		vector3.X = ray.Direction.Y * vector2.Z - ray.Direction.Z * vector2.Y;
		vector3.Y = ray.Direction.Z * vector2.X - ray.Direction.X * vector2.Z;
		vector3.Z = ray.Direction.X * vector2.Y - ray.Direction.Y * vector2.X;
		float num = vector.X * vector3.X + vector.Y * vector3.Y + vector.Z * vector3.Z;
		if (FloatUtil.IsZero(num))
		{
			distance = 0f;
			return false;
		}
		float num2 = 1f / num;
		Vector3 vector4 = default;
		vector4.X = ray.Position.X - vertex1.X;
		vector4.Y = ray.Position.Y - vertex1.Y;
		vector4.Z = ray.Position.Z - vertex1.Z;
		float num3 = vector4.X * vector3.X + vector4.Y * vector3.Y + vector4.Z * vector3.Z;
		num3 *= num2;
		if (num3 < 0f || num3 > 1f)
		{
			distance = 0f;
			return false;
		}
		Vector3 vector5 = default;
		vector5.X = vector4.Y * vector.Z - vector4.Z * vector.Y;
		vector5.Y = vector4.Z * vector.X - vector4.X * vector.Z;
		vector5.Z = vector4.X * vector.Y - vector4.Y * vector.X;
		float num4 = ray.Direction.X * vector5.X + ray.Direction.Y * vector5.Y + ray.Direction.Z * vector5.Z;
		num4 *= num2;
		if (num4 < 0f || num3 + num4 > 1f)
		{
			distance = 0f;
			return false;
		}
		float num5 = vector2.X * vector5.X + vector2.Y * vector5.Y + vector2.Z * vector5.Z;
		num5 *= num2;
		if (num5 < 0f)
		{
			distance = 0f;
			return false;
		}
		distance = num5;
		return true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool RayIntersectsTriangle(ref Ray ray, ref Vector3 vertex1, ref Vector3 vertex2, ref Vector3 vertex3, out Vector3 point)
	{
		if (!RayIntersectsTriangle(ref ray, ref vertex1, ref vertex2, ref vertex3, out float distance))
		{
			point = Vector3.Zero;
			return false;
		}
		point = ray.Position + ray.Direction * distance;
		return true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool RayIntersectsBox(ref Ray ray, ref BoundingBox box, out float distance)
	{
		distance = 0f;
		float num = float.MaxValue;
		if (FloatUtil.IsZero(ray.Direction.X))
		{
			if (ray.Position.X < box.Minimum.X || ray.Position.X > box.Maximum.X)
			{
				distance = 0f;
				return false;
			}
		}
		else
		{
			float num2 = 1f / ray.Direction.X;
			float num3 = (box.Minimum.X - ray.Position.X) * num2;
			float num4 = (box.Maximum.X - ray.Position.X) * num2;
			if (num3 > num4)
			{
				float num5 = num3;
				num3 = num4;
				num4 = num5;
			}
			distance = Math.Max(num3, distance);
			num = Math.Min(num4, num);
			if (distance > num)
			{
				distance = 0f;
				return false;
			}
		}
		if (FloatUtil.IsZero(ray.Direction.Y))
		{
			if (ray.Position.Y < box.Minimum.Y || ray.Position.Y > box.Maximum.Y)
			{
				distance = 0f;
				return false;
			}
		}
		else
		{
			float num6 = 1f / ray.Direction.Y;
			float num7 = (box.Minimum.Y - ray.Position.Y) * num6;
			float num8 = (box.Maximum.Y - ray.Position.Y) * num6;
			if (num7 > num8)
			{
				float num9 = num7;
				num7 = num8;
				num8 = num9;
			}
			distance = Math.Max(num7, distance);
			num = Math.Min(num8, num);
			if (distance > num)
			{
				distance = 0f;
				return false;
			}
		}
		if (FloatUtil.IsZero(ray.Direction.Z))
		{
			if (ray.Position.Z < box.Minimum.Z || ray.Position.Z > box.Maximum.Z)
			{
				distance = 0f;
				return false;
			}
		}
		else
		{
			float num10 = 1f / ray.Direction.Z;
			float num11 = (box.Minimum.Z - ray.Position.Z) * num10;
			float num12 = (box.Maximum.Z - ray.Position.Z) * num10;
			if (num11 > num12)
			{
				float num13 = num11;
				num11 = num12;
				num12 = num13;
			}
			distance = Math.Max(num11, distance);
			num = Math.Min(num12, num);
			if (distance > num)
			{
				distance = 0f;
				return false;
			}
		}
		return true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool RayIntersectsBox(ref Ray ray, ref BoundingBox box, out Vector3 point)
	{
		if (!RayIntersectsBox(ref ray, ref box, out float distance))
		{
			point = Vector3.Zero;
			return false;
		}
		point = ray.Position + ray.Direction * distance;
		return true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool RayIntersectsSphere(ref Ray ray, ref BoundingSphere sphere, out float distance)
	{
		Vector3 vector = Vector3.Subtract(ray.Position, sphere.Center);
		float num = Vector3.Dot(vector, ray.Direction);
		float num2 = Vector3.Dot(vector, vector) - sphere.Radius * sphere.Radius;
		if (num2 > 0f && num > 0f)
		{
			distance = 0f;
			return false;
		}
		float num3 = num * num - num2;
		if (num3 < 0f)
		{
			distance = 0f;
			return false;
		}
		distance = 0f - num - MathF.Sqrt(num3);
		if (distance < 0f)
		{
			distance = 0f;
		}
		return true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool RayIntersectsSphere(ref Ray ray, ref BoundingSphere sphere, out Vector3 point)
	{
		if (!RayIntersectsSphere(ref ray, ref sphere, out float distance))
		{
			point = Vector3.Zero;
			return false;
		}
		point = ray.Position + ray.Direction * distance;
		return true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool RayIntersectsCapsule(ref Ray r, ref BoundingCapsule capsule, out float dist)
	{
		Vector3 vector = capsule.PointB - capsule.PointA;
		Vector3 vector2 = r.Position - capsule.PointA;
		float num = Vector3.Dot(vector, vector);
		float num2 = Vector3.Dot(vector, r.Direction);
		float num3 = Vector3.Dot(vector, vector2);
		float num4 = Vector3.Dot(r.Direction, vector2);
		float num5 = Vector3.Dot(vector2, vector2);
		float num6 = capsule.Radius * capsule.Radius;
		float num7 = num - num2 * num2;
		float num8 = num * num4 - num3 * num2;
		float num9 = num * num5 - num3 * num3 - num6 * num;
		float num10 = num8 * num8 - num7 * num9;
		if (num10 >= 0f)
		{
			float num11 = (0f - num8 - MathF.Sqrt(num10)) / num7;
			float num12 = num3 + num11 * num2;
			if (num12 > 0f && num12 < num)
			{
				dist = num11;
				return true;
			}
			Vector3 vector3 = ((num12 <= 0f) ? vector2 : (r.Position - capsule.PointB));
			num8 = Vector3.Dot(r.Direction, vector3);
			num9 = Vector3.Dot(vector3, vector3) - num6;
			num10 = num8 * num8 - num9;
			if (num10 > 0f)
			{
				dist = 0f - num8 - MathF.Sqrt(num10);
				return true;
			}
		}
		dist = -1f;
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool RayIntersectsCylinder(ref Ray r, ref BoundingCylinder cylinder, out float dist, out Vector3 norm)
	{
		Vector3 vector = cylinder.PointB - cylinder.PointA;
		Vector3 vector2 = r.Position - cylinder.PointA;
		float num = Vector3.Dot(vector, vector);
		float num2 = Vector3.Dot(vector, r.Direction);
		float num3 = Vector3.Dot(vector, vector2);
		float num4 = cylinder.Radius * cylinder.Radius;
		float num5 = num - num2 * num2;
		float num6 = num * Vector3.Dot(vector2, r.Direction) - num3 * num2;
		float num7 = num * Vector3.Dot(vector2, vector2) - num3 * num3 - num4 * num;
		float num8 = num6 * num6 - num5 * num7;
		if (num8 < 0f)
		{
			dist = -1f;
			norm = Vector3.UnitY;
			return false;
		}
		num8 = MathF.Sqrt(num8);
		float num9 = (0f - num6 - num8) / num5;
		float num10 = num3 + num9 * num2;
		if (num10 > 0f && num10 < num)
		{
			dist = num9;
			norm = Vector3.Normalize((vector2 + num9 * r.Direction - vector * num10 / num) / cylinder.Radius);
			return true;
		}
		num9 = (((num10 < 0f) ? 0f : num) - num3) / num2;
		if (Math.Abs(num6 + num5 * num9) < num8)
		{
			dist = num9;
			norm = Vector3.Normalize(vector * Math.Sign(num10) / num);
			return true;
		}
		dist = -1f;
		norm = Vector3.UnitY;
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool RayIntersectsCone(ref Ray r, ref BoundingCone cone, out float dist)
	{
		Vector3 pointA = cone.PointA;
		Vector3 pointB = cone.PointB;
		float radiusA = cone.RadiusA;
		float radiusB = cone.RadiusB;
		Vector3 position = r.Position;
		Vector3 direction = r.Direction;
		Vector3 vector = pointB - pointA;
		Vector3 vector2 = position - pointA;
		Vector3 vector3 = position - pointB;
		float num = Vector3.Dot(vector, vector);
		float num2 = Vector3.Dot(vector2, vector);
		float num3 = Vector3.Dot(direction, vector);
		float num4 = Vector3.Dot(direction, vector2);
		float num5 = Vector3.Dot(vector2, vector2);
		float num6 = Vector3.Dot(vector3, vector);
		if (cone.Capped)
		{
			if (num2 < 0f)
			{
				if ((vector2 * num3 - direction * num2).LengthSquared() < radiusA * radiusA * num3 * num3)
				{
					dist = (0f - num2) / num3;
					return true;
				}
			}
			else if (num6 > 0f)
			{
				float num7 = (0f - num6) / num3;
				if ((vector3 + direction * num7).LengthSquared() < radiusB * radiusB)
				{
					dist = num7;
					return true;
				}
			}
		}
		float num8 = radiusA - radiusB;
		float num9 = num + num8 * num8;
		float num10 = num * num - num3 * num3 * num9;
		float num11 = num * num * num4 - num2 * num3 * num9 + num * radiusA * (num8 * num3 * 1f);
		float num12 = num * num * num5 - num2 * num2 * num9 + num * radiusA * (num8 * num2 * 2f - num * radiusA);
		float num13 = num11 * num11 - num10 * num12;
		if (num13 < 0f)
		{
			dist = 0f;
			return false;
		}
		float num14 = (0f - num11 - MathF.Sqrt(num13)) / num10;
		float num15 = num2 + num14 * num3;
		if (num15 < 0f || num15 > num)
		{
			dist = 0f;
			return false;
		}
		dist = num14;
		return true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static PlaneIntersectionType PlaneIntersectsPoint(ref Plane plane, ref Vector3 point)
	{
		float num = Vector3.Dot(plane.Normal, point);
		num += plane.D;
		if (num > 0f)
		{
			return PlaneIntersectionType.Front;
		}
		if (num < 0f)
		{
			return PlaneIntersectionType.Back;
		}
		return PlaneIntersectionType.Intersecting;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool PlaneIntersectsPlane(ref Plane plane1, ref Plane plane2)
	{
		Vector3 vector = Vector3.Cross(plane1.Normal, plane2.Normal);
		if (FloatUtil.IsZero(Vector3.Dot(vector, vector)))
		{
			return false;
		}
		return true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool PlaneIntersectsPlane(ref Plane plane1, ref Plane plane2, out Ray line)
	{
		Vector3 vector = Vector3.Cross(plane1.Normal, plane2.Normal);
		if (FloatUtil.IsZero(Vector3.Dot(vector, vector)))
		{
			line = default;
			return false;
		}
		Vector3 position = Vector3.Cross(plane1.D * plane2.Normal - plane2.D * plane1.Normal, vector);
		line.Position = position;
		line.Direction = Vector3.Normalize(vector);
		return true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static PlaneIntersectionType PlaneIntersectsTriangle(ref Plane plane, ref Vector3 vertex1, ref Vector3 vertex2, ref Vector3 vertex3)
	{
		PlaneIntersectionType planeIntersectionType = PlaneIntersectsPoint(ref plane, ref vertex1);
		PlaneIntersectionType planeIntersectionType2 = PlaneIntersectsPoint(ref plane, ref vertex2);
		PlaneIntersectionType planeIntersectionType3 = PlaneIntersectsPoint(ref plane, ref vertex3);
		if (planeIntersectionType == PlaneIntersectionType.Front && planeIntersectionType2 == PlaneIntersectionType.Front && planeIntersectionType3 == PlaneIntersectionType.Front)
		{
			return PlaneIntersectionType.Front;
		}
		if (planeIntersectionType == PlaneIntersectionType.Back && planeIntersectionType2 == PlaneIntersectionType.Back && planeIntersectionType3 == PlaneIntersectionType.Back)
		{
			return PlaneIntersectionType.Back;
		}
		return PlaneIntersectionType.Intersecting;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static PlaneIntersectionType PlaneIntersectsBox(ref Plane plane, ref BoundingBox box)
	{
		Vector3 vector = default;
		vector.X = ((plane.Normal.X >= 0f) ? box.Minimum.X : box.Maximum.X);
		vector.Y = ((plane.Normal.Y >= 0f) ? box.Minimum.Y : box.Maximum.Y);
		vector.Z = ((plane.Normal.Z >= 0f) ? box.Minimum.Z : box.Maximum.Z);
		Vector3 vector2 = default;
		vector2.X = ((plane.Normal.X >= 0f) ? box.Maximum.X : box.Minimum.X);
		vector2.Y = ((plane.Normal.Y >= 0f) ? box.Maximum.Y : box.Minimum.Y);
		vector2.Z = ((plane.Normal.Z >= 0f) ? box.Maximum.Z : box.Minimum.Z);
		if (Vector3.Dot(plane.Normal, vector) + plane.D > 0f)
		{
			return PlaneIntersectionType.Front;
		}
		if (Vector3.Dot(plane.Normal, vector2) + plane.D < 0f)
		{
			return PlaneIntersectionType.Back;
		}
		return PlaneIntersectionType.Intersecting;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static PlaneIntersectionType PlaneIntersectsSphere(ref Plane plane, ref BoundingSphere sphere)
	{
		float num = Vector3.Dot(plane.Normal, sphere.Center);
		num += plane.D;
		if (num > sphere.Radius)
		{
			return PlaneIntersectionType.Front;
		}
		if (num < 0f - sphere.Radius)
		{
			return PlaneIntersectionType.Back;
		}
		return PlaneIntersectionType.Intersecting;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool BoxIntersectsBox(ref BoundingBox box1, ref BoundingBox box2)
	{
		if (box1.Minimum.X > box2.Maximum.X || box2.Minimum.X > box1.Maximum.X)
		{
			return false;
		}
		if (box1.Minimum.Y > box2.Maximum.Y || box2.Minimum.Y > box1.Maximum.Y)
		{
			return false;
		}
		if (box1.Minimum.Z > box2.Maximum.Z || box2.Minimum.Z > box1.Maximum.Z)
		{
			return false;
		}
		return true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool BoxIntersectsSphere(ref BoundingBox box, ref BoundingSphere sphere)
	{
		Vector3 value = Vector3.Clamp(sphere.Center, box.Minimum, box.Maximum);
		return Vector3.DistanceSquared(sphere.Center, value) <= sphere.Radius * sphere.Radius;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool SphereIntersectsTriangle(ref BoundingSphere sphere, ref Vector3 vertex1, ref Vector3 vertex2, ref Vector3 vertex3)
	{
		ClosestPointPointTriangle(ref sphere.Center, ref vertex1, ref vertex2, ref vertex3, out var result);
		Vector3 vector = result - sphere.Center;
		return Vector3.Dot(vector, vector) <= sphere.Radius * sphere.Radius;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool SphereIntersectsSphere(ref BoundingSphere sphere1, ref BoundingSphere sphere2)
	{
		float num = sphere1.Radius + sphere2.Radius;
		return Vector3.DistanceSquared(sphere1.Center, sphere2.Center) <= num * num;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool SphereIntersectsCapsule(ref BoundingSphere sph, ref BoundingCapsule capsule, out Vector3 norm)
	{
		float num = LineMath.PointSegmentDistance(in sph.Center, in capsule.PointA, in capsule.PointB);
		float num2 = sph.Radius + capsule.Radius;
		if (num <= num2)
		{
			norm = LineMath.PointSegmentNormal(in sph.Center, in capsule.PointA, in capsule.PointB);
			return true;
		}
		norm = Vector3.UnitY;
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ContainmentType BoxContainsPoint(ref BoundingBox box, ref Vector3 point)
	{
		if (box.Minimum.X <= point.X && box.Maximum.X >= point.X && box.Minimum.Y <= point.Y && box.Maximum.Y >= point.Y && box.Minimum.Z <= point.Z && box.Maximum.Z >= point.Z)
		{
			return ContainmentType.Contains;
		}
		return ContainmentType.Disjoint;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ContainmentType BoxContainsBox(ref BoundingBox box1, ref BoundingBox box2)
	{
		if (box1.Maximum.X < box2.Minimum.X || box1.Minimum.X > box2.Maximum.X)
		{
			return ContainmentType.Disjoint;
		}
		if (box1.Maximum.Y < box2.Minimum.Y || box1.Minimum.Y > box2.Maximum.Y)
		{
			return ContainmentType.Disjoint;
		}
		if (box1.Maximum.Z < box2.Minimum.Z || box1.Minimum.Z > box2.Maximum.Z)
		{
			return ContainmentType.Disjoint;
		}
		if (box1.Minimum.X <= box2.Minimum.X && box2.Maximum.X <= box1.Maximum.X && box1.Minimum.Y <= box2.Minimum.Y && box2.Maximum.Y <= box1.Maximum.Y && box1.Minimum.Z <= box2.Minimum.Z && box2.Maximum.Z <= box1.Maximum.Z)
		{
			return ContainmentType.Contains;
		}
		return ContainmentType.Intersects;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ContainmentType BoxContainsSphere(ref BoundingBox box, ref BoundingSphere sphere)
	{
		Vector3 value = Vector3.Clamp(sphere.Center, box.Minimum, box.Maximum);
		if (Vector3.DistanceSquared(sphere.Center, value) > sphere.Radius * sphere.Radius)
		{
			return ContainmentType.Disjoint;
		}
		if (box.Minimum.X + sphere.Radius <= sphere.Center.X && sphere.Center.X <= box.Maximum.X - sphere.Radius && box.Maximum.X - box.Minimum.X > sphere.Radius && box.Minimum.Y + sphere.Radius <= sphere.Center.Y && sphere.Center.Y <= box.Maximum.Y - sphere.Radius && box.Maximum.Y - box.Minimum.Y > sphere.Radius && box.Minimum.Z + sphere.Radius <= sphere.Center.Z && sphere.Center.Z <= box.Maximum.Z - sphere.Radius && box.Maximum.Z - box.Minimum.Z > sphere.Radius)
		{
			return ContainmentType.Contains;
		}
		return ContainmentType.Intersects;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ContainmentType SphereContainsPoint(ref BoundingSphere sphere, ref Vector3 point)
	{
		if (Vector3.DistanceSquared(point, sphere.Center) <= sphere.Radius * sphere.Radius)
		{
			return ContainmentType.Contains;
		}
		return ContainmentType.Disjoint;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ContainmentType SphereContainsTriangle(ref BoundingSphere sphere, ref Vector3 vertex1, ref Vector3 vertex2, ref Vector3 vertex3)
	{
		ContainmentType containmentType = SphereContainsPoint(ref sphere, ref vertex1);
		ContainmentType containmentType2 = SphereContainsPoint(ref sphere, ref vertex2);
		ContainmentType containmentType3 = SphereContainsPoint(ref sphere, ref vertex3);
		if (containmentType == ContainmentType.Contains && containmentType2 == ContainmentType.Contains && containmentType3 == ContainmentType.Contains)
		{
			return ContainmentType.Contains;
		}
		if (SphereIntersectsTriangle(ref sphere, ref vertex1, ref vertex2, ref vertex3))
		{
			return ContainmentType.Intersects;
		}
		return ContainmentType.Disjoint;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ContainmentType SphereContainsBox(ref BoundingSphere sphere, ref BoundingBox box)
	{
		if (!BoxIntersectsSphere(ref box, ref sphere))
		{
			return ContainmentType.Disjoint;
		}
		float num = sphere.Radius * sphere.Radius;
		Vector3 vector = default;
		vector.X = sphere.Center.X - box.Minimum.X;
		vector.Y = sphere.Center.Y - box.Maximum.Y;
		vector.Z = sphere.Center.Z - box.Maximum.Z;
		if (vector.LengthSquared() > num)
		{
			return ContainmentType.Intersects;
		}
		vector.X = sphere.Center.X - box.Maximum.X;
		vector.Y = sphere.Center.Y - box.Maximum.Y;
		vector.Z = sphere.Center.Z - box.Maximum.Z;
		if (vector.LengthSquared() > num)
		{
			return ContainmentType.Intersects;
		}
		vector.X = sphere.Center.X - box.Maximum.X;
		vector.Y = sphere.Center.Y - box.Minimum.Y;
		vector.Z = sphere.Center.Z - box.Maximum.Z;
		if (vector.LengthSquared() > num)
		{
			return ContainmentType.Intersects;
		}
		vector.X = sphere.Center.X - box.Minimum.X;
		vector.Y = sphere.Center.Y - box.Minimum.Y;
		vector.Z = sphere.Center.Z - box.Maximum.Z;
		if (vector.LengthSquared() > num)
		{
			return ContainmentType.Intersects;
		}
		vector.X = sphere.Center.X - box.Minimum.X;
		vector.Y = sphere.Center.Y - box.Maximum.Y;
		vector.Z = sphere.Center.Z - box.Minimum.Z;
		if (vector.LengthSquared() > num)
		{
			return ContainmentType.Intersects;
		}
		vector.X = sphere.Center.X - box.Maximum.X;
		vector.Y = sphere.Center.Y - box.Maximum.Y;
		vector.Z = sphere.Center.Z - box.Minimum.Z;
		if (vector.LengthSquared() > num)
		{
			return ContainmentType.Intersects;
		}
		vector.X = sphere.Center.X - box.Maximum.X;
		vector.Y = sphere.Center.Y - box.Minimum.Y;
		vector.Z = sphere.Center.Z - box.Minimum.Z;
		if (vector.LengthSquared() > num)
		{
			return ContainmentType.Intersects;
		}
		vector.X = sphere.Center.X - box.Minimum.X;
		vector.Y = sphere.Center.Y - box.Minimum.Y;
		vector.Z = sphere.Center.Z - box.Minimum.Z;
		if (vector.LengthSquared() > num)
		{
			return ContainmentType.Intersects;
		}
		return ContainmentType.Contains;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ContainmentType SphereContainsSphere(ref BoundingSphere sphere1, ref BoundingSphere sphere2)
	{
		float num = Vector3.Distance(sphere1.Center, sphere2.Center);
		if (sphere1.Radius + sphere2.Radius < num)
		{
			return ContainmentType.Disjoint;
		}
		if (sphere1.Radius - sphere2.Radius < num)
		{
			return ContainmentType.Intersects;
		}
		return ContainmentType.Contains;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ContainmentType BoxContainsBox2D(in Vector2 box1min, in Vector2 box1max, in Vector2 box2min, in Vector2 box2max)
	{
		if (box1max.X < box2min.X || box1min.X > box2max.X)
		{
			return ContainmentType.Disjoint;
		}
		if (box1max.Y < box2min.Y || box1min.Y > box2max.Y)
		{
			return ContainmentType.Disjoint;
		}
		if (box1min.X <= box2min.X && box1max.X >= box2max.X && box1min.Y <= box2min.Y && box1max.Y >= box2max.Y)
		{
			return ContainmentType.Contains;
		}
		return ContainmentType.Intersects;
	}
}
