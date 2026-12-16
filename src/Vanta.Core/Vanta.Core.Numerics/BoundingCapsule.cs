using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Vanta.Core.Numerics;

public struct BoundingCapsule : IEquatable<BoundingCapsule>
{
	public Vector3 PointA;

	public Vector3 PointB;

	public float Radius;

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public BoundingCapsule(Vector3 a, Vector3 b, float r)
	{
		PointA = a;
		PointB = b;
		Radius = r;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public BoundingCapsule(float r, float h)
	{
		PointA = Vector3.Zero;
		PointB = new Vector3(0f, h, 0f);
		Radius = r;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3 Normal(ref Vector3 position)
	{
		Vector3 vector = PointB - PointA;
		Vector3 vector2 = position - PointA;
		float num = Math.Min(Math.Max(Vector3.Dot(vector2, vector) / Vector3.Dot(vector, vector), 0f), 1f);
		return Vector3.Normalize((vector2 - num * vector) / Radius);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public override int GetHashCode()
	{
		return (PointA, PointB, Radius).GetHashCode();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Equals(ref BoundingCapsule other)
	{
		if (PointA == other.PointA && PointB == other.PointB)
		{
			return Radius == other.Radius;
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Equals(BoundingCapsule other)
	{
		return Equals(ref other);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public override bool Equals(object value)
	{
		if (value is BoundingCapsule other)
		{
			return Equals(ref other);
		}
		return false;
	}
}
