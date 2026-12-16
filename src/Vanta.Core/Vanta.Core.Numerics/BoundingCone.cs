using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Vanta.Core.Numerics;

public struct BoundingCone : IEquatable<BoundingCone>
{
	public Vector3 PointA;

	public float RadiusA;

	public Vector3 PointB;

	public float RadiusB;

	public bool Capped;

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public override int GetHashCode()
	{
		return (PointA, PointB, RadiusA, RadiusB, Capped).GetHashCode();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Equals(ref BoundingCone other)
	{
		if (PointA == other.PointA && PointB == other.PointB && RadiusA == other.RadiusA && RadiusB == other.RadiusB)
		{
			return Capped == other.Capped;
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Equals(BoundingCone other)
	{
		return Equals(ref other);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public override bool Equals(object value)
	{
		if (value is BoundingCone other)
		{
			return Equals(ref other);
		}
		return false;
	}
}
