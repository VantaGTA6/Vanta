using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Vanta.Core.Numerics;

public struct Vector3S : IEquatable<Vector3S>
{
	public short X { get; set; }

	public short Y { get; set; }

	public short Z { get; set; }

	public Vector3 Vector
	{
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		get
		{
			return new Vector3(X, Y, Z);
		}
		set
		{
			X = (short)value.X;
			Y = (short)value.Y;
			Z = (short)value.Z;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3S(short x, short y, short z)
	{
		X = x;
		Y = y;
		Z = z;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3S(in Vector3 v)
	{
		X = (short)v.X;
		Y = (short)v.Y;
		Z = (short)v.Z;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3 ToVector3()
	{
		float num = 1f / 32767f;
		return new Vector3((float)X * num, (float)Y * num, (float)Z * num);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3 ToVector3(in Vector3 q)
	{
		return new Vector3((float)X * q.X, (float)Y * q.Y, (float)Z * q.Z);
	}

	public override string ToString()
	{
		return ToVector3().ToString();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public override int GetHashCode()
	{
		return (X, Y, Z).GetHashCode();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public override bool Equals(object obj)
	{
		if (obj is Vector3S other)
		{
			return Equals(ref other);
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Equals(ref Vector3S other)
	{
		if (X == other.X && Y == other.Y)
		{
			return Z == other.Z;
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Equals(Vector3S other)
	{
		return Equals(ref other);
	}
}
