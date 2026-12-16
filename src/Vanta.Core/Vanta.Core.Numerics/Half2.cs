using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Vanta.Core.Numerics;

public struct Half2 : IEquatable<Half2>
{
	public Half X;

	public Half Y;

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Half2(Half x, Half y)
	{
		X = x;
		Y = y;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Half2(float x, float y)
	{
		X = (Half)x;
		Y = (Half)y;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Half2(ushort x, ushort y)
	{
		X = (Half)x;
		Y = (Half)y;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Half2(Half value)
	{
		X = value;
		Y = value;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Half2(float value)
	{
		X = (Half)value;
		Y = (Half)value;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static implicit operator Half2(Vector2 value)
	{
		return new Half2(value.X, value.Y);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static implicit operator Vector2(Half2 value)
	{
		return new Vector2((float)value.X, (float)value.Y);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool operator ==(Half2 left, Half2 right)
	{
		return Equals(ref left, ref right);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	[return: MarshalAs(UnmanagedType.U1)]
	public static bool operator !=(Half2 left, Half2 right)
	{
		return !Equals(ref left, ref right);
	}

	public override int GetHashCode()
	{
		return (X.GetHashCode() * 397) ^ Y.GetHashCode();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool Equals(ref Half2 value1, ref Half2 value2)
	{
		if (value1.X == value2.X)
		{
			return value1.Y == value2.Y;
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Equals(Half2 other)
	{
		if (X == other.X)
		{
			return Y == other.Y;
		}
		return false;
	}

	public override bool Equals(object obj)
	{
		if (!(obj is Half2))
		{
			return false;
		}
		return Equals((Half2)obj);
	}
}
