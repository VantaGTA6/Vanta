using System;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Vanta.Core.Numerics;

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct Ray(Vector3 position, Vector3 direction) : IEquatable<Ray>, IFormattable
{
	public Vector3 Position = position;

	public Vector3 Direction = direction;

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Intersects(ref Vector3 point)
	{
		return Collision.RayIntersectsPoint(ref this, ref point);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Intersects(ref Ray ray)
	{
		Vector3 point;
		return Collision.RayIntersectsRay(ref this, ref ray, out point);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Intersects(ref Ray ray, out Vector3 point)
	{
		return Collision.RayIntersectsRay(ref this, ref ray, out point);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Intersects(ref Plane plane)
	{
		float distance;
		return Collision.RayIntersectsPlane(ref this, ref plane, out distance);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Intersects(ref Plane plane, out float distance)
	{
		return Collision.RayIntersectsPlane(ref this, ref plane, out distance);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Intersects(ref Plane plane, out Vector3 point)
	{
		return Collision.RayIntersectsPlane(ref this, ref plane, out point);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Intersects(ref Vector3 vertex1, ref Vector3 vertex2, ref Vector3 vertex3)
	{
		float distance;
		return Collision.RayIntersectsTriangle(ref this, ref vertex1, ref vertex2, ref vertex3, out distance);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Intersects(ref Vector3 vertex1, ref Vector3 vertex2, ref Vector3 vertex3, out float distance)
	{
		return Collision.RayIntersectsTriangle(ref this, ref vertex1, ref vertex2, ref vertex3, out distance);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Intersects(ref Vector3 vertex1, ref Vector3 vertex2, ref Vector3 vertex3, out Vector3 point)
	{
		return Collision.RayIntersectsTriangle(ref this, ref vertex1, ref vertex2, ref vertex3, out point);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Intersects(ref BoundingBox box)
	{
		float distance;
		return Collision.RayIntersectsBox(ref this, ref box, out distance);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Intersects(BoundingBox box)
	{
		return Intersects(ref box);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Intersects(ref BoundingBox box, out float distance)
	{
		return Collision.RayIntersectsBox(ref this, ref box, out distance);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Intersects(ref BoundingBox box, out Vector3 point)
	{
		return Collision.RayIntersectsBox(ref this, ref box, out point);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Intersects(ref BoundingSphere sphere)
	{
		float distance;
		return Collision.RayIntersectsSphere(ref this, ref sphere, out distance);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Intersects(BoundingSphere sphere)
	{
		return Intersects(ref sphere);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Intersects(ref BoundingSphere sphere, out float distance)
	{
		return Collision.RayIntersectsSphere(ref this, ref sphere, out distance);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Intersects(ref BoundingSphere sphere, out Vector3 point)
	{
		return Collision.RayIntersectsSphere(ref this, ref sphere, out point);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Intersects(ref BoundingCapsule capsule, out float distance)
	{
		return Collision.RayIntersectsCapsule(ref this, ref capsule, out distance);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Intersects(ref BoundingCylinder cylinder, out float distance, out Vector3 normal)
	{
		return Collision.RayIntersectsCylinder(ref this, ref cylinder, out distance, out normal);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Intersects(ref BoundingCone cone, out float distance)
	{
		return Collision.RayIntersectsCone(ref this, ref cone, out distance);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool operator ==(Ray left, Ray right)
	{
		return left.Equals(ref right);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool operator !=(Ray left, Ray right)
	{
		return !left.Equals(ref right);
	}

	public override string ToString()
	{
		return string.Format(CultureInfo.CurrentCulture, "Position:{0} Direction:{1}", Position.ToString(), Direction.ToString());
	}

	public string ToString(string format)
	{
		return string.Format(CultureInfo.CurrentCulture, "Position:{0} Direction:{1}", Position.ToString(format, CultureInfo.CurrentCulture), Direction.ToString(format, CultureInfo.CurrentCulture));
	}

	public string ToString(IFormatProvider formatProvider)
	{
		return string.Format(formatProvider, "Position:{0} Direction:{1}", Position.ToString(), Direction.ToString());
	}

	public string ToString(string format, IFormatProvider formatProvider)
	{
		return string.Format(formatProvider, "Position:{0} Direction:{1}", Position.ToString(format, formatProvider), Direction.ToString(format, formatProvider));
	}

	public override int GetHashCode()
	{
		return (Position.GetHashCode() * 397) ^ Direction.GetHashCode();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Equals(ref Ray value)
	{
		if (Position == value.Position)
		{
			return Direction == value.Direction;
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Equals(Ray value)
	{
		return Equals(ref value);
	}

	public override bool Equals(object value)
	{
		if (!(value is Ray value2))
		{
			return false;
		}
		return Equals(ref value2);
	}
}
