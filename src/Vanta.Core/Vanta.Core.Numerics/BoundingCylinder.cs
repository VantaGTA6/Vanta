using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Vanta.Core.Numerics;

public struct BoundingCylinder : IEquatable<BoundingCylinder>
{
	public Vector3 PointA;

	public Vector3 PointB;

	public float Radius;

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public BoundingCylinder(Vector3 a, Vector3 b, float r)
	{
		PointA = a;
		PointB = b;
		Radius = r;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public BoundingCylinder(float r, float h)
	{
		PointA = Vector3.Zero;
		PointB = new Vector3(0f, h, 0f);
		Radius = r;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public override int GetHashCode()
	{
		return (PointA, PointB, Radius).GetHashCode();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Equals(ref BoundingCylinder other)
	{
		if (PointA == other.PointA && PointB == other.PointB)
		{
			return Radius == other.Radius;
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Equals(BoundingCylinder other)
	{
		return Equals(ref other);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public override bool Equals(object value)
	{
		if (value is BoundingCylinder other)
		{
			return Equals(ref other);
		}
		return false;
	}
}
