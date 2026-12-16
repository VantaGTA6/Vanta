using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Vanta.Core.Numerics;

public struct Half4 : IEquatable<Half4>
{
	public Half X;

	public Half Y;

	public Half Z;

	public Half W;

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Half4(Half x, Half y, Half z, Half w)
	{
		X = x;
		Y = y;
		Z = z;
		W = w;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Half4(float x, float y, float z, float w)
	{
		X = (Half)x;
		Y = (Half)y;
		Z = (Half)z;
		W = (Half)w;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Half4(ushort x, ushort y, ushort z, ushort w)
	{
		X = (Half)x;
		Y = (Half)y;
		Z = (Half)z;
		W = (Half)w;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Half4(Half value)
	{
		X = value;
		Y = value;
		Z = value;
		W = value;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static implicit operator Half4(Vector4 value)
	{
		return new Half4(value.X, value.Y, value.Z, value.W);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static implicit operator Vector4(Half4 value)
	{
		return new Vector4((float)value.X, (float)value.Y, (float)value.Z, (float)value.W);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static explicit operator Half4(Vector3 value)
	{
		return new Half4(value.X, value.Y, value.Z, 0f);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static explicit operator Vector3(Half4 value)
	{
		return new Vector3((float)value.X, (float)value.Y, (float)value.Z);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static explicit operator Half4(Vector2 value)
	{
		return new Half4(value.X, value.Y, 0f, 0f);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static explicit operator Vector2(Half4 value)
	{
		return new Vector2((float)value.X, (float)value.Y);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool operator ==(Half4 left, Half4 right)
	{
		return Equals(ref left, ref right);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool operator !=(Half4 left, Half4 right)
	{
		return !Equals(ref left, ref right);
	}

	public override int GetHashCode()
	{
		return (((((X.GetHashCode() * 397) ^ Y.GetHashCode()) * 397) ^ Z.GetHashCode()) * 397) ^ W.GetHashCode();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool Equals(ref Half4 value1, ref Half4 value2)
	{
		if (value1.X == value2.X && value1.Y == value2.Y)
		{
			if (value1.Z == value2.Z)
			{
				return value1.W == value2.W;
			}
			return false;
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Equals(Half4 other)
	{
		if (X == other.X && Y == other.Y)
		{
			if (Z == other.Z)
			{
				return W == other.W;
			}
			return false;
		}
		return false;
	}

	public override bool Equals(object obj)
	{
		if (!(obj is Half4))
		{
			return false;
		}
		return Equals((Half4)obj);
	}
}
