using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Vanta.Core.Numerics;

public struct Vector3I : IEquatable<Vector3I>
{
	public int X;

	public int Y;

	public int Z;

	public static readonly Vector3I Zero = new Vector3I(0);

	public static readonly Vector3I One = new Vector3I(1);

	public static readonly Vector3I UnitX = new Vector3I(1, 0, 0);

	public static readonly Vector3I UnitY = new Vector3I(0, 1, 0);

	public static readonly Vector3I UnitZ = new Vector3I(0, 0, 1);

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3I(int v)
	{
		X = v;
		Y = v;
		Z = v;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3I(int x, int y, int z)
	{
		X = x;
		Y = y;
		Z = z;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3I(in Vector3 v)
	{
		X = (int)Math.Floor(v.X);
		Y = (int)Math.Floor(v.Y);
		Z = (int)Math.Floor(v.Z);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3I(in Vector3D v)
	{
		X = (int)v.X;
		Y = (int)v.Y;
		Z = (int)v.Z;
	}

	public override string ToString()
	{
		return X + ", " + Y + ", " + Z;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3 ToVector3()
	{
		return new Vector3(X, Y, Z);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3I operator +(in Vector3I a, in Vector3I b)
	{
		return new Vector3I(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3I operator -(in Vector3I a, in Vector3I b)
	{
		return new Vector3I(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3I operator *(in Vector3I a, in Vector3I b)
	{
		return new Vector3I(a.X * b.X, a.Y * b.Y, a.Z * b.Z);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3I operator /(in Vector3I a, in Vector3I b)
	{
		return new Vector3I(a.X / b.X, a.Y / b.Y, a.Z / b.Z);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3I operator %(in Vector3I a, in Vector3I b)
	{
		return new Vector3I(a.X % b.X, a.Y % b.Y, a.Z % b.Z);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3I operator +(in Vector3I a, int b)
	{
		return new Vector3I(a.X + b, a.Y + b, a.Z + b);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3I operator -(in Vector3I a, int b)
	{
		return new Vector3I(a.X - b, a.Y - b, a.Z - b);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3I operator *(in Vector3I a, int b)
	{
		return new Vector3I(a.X * b, a.Y * b, a.Z * b);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3I operator /(in Vector3I a, int b)
	{
		return new Vector3I(a.X / b, a.Y / b, a.Z / b);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3I operator %(in Vector3I a, int b)
	{
		return new Vector3I(a.X % b, a.Y % b, a.Z % b);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool operator ==(in Vector3I a, in Vector3I b)
	{
		if (a.X == b.X && a.Y == b.Y)
		{
			return a.Z == b.Z;
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool operator !=(in Vector3I a, in Vector3I b)
	{
		if (a.X == b.X && a.Y == b.Y)
		{
			return a.Z != b.Z;
		}
		return true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool BoxesOverlap(in Vector3I min1, in Vector3I max1, in Vector3I min2, in Vector3I max2)
	{
		if (min1.X > max2.X)
		{
			return false;
		}
		if (max1.X < min2.X)
		{
			return false;
		}
		if (min1.Y > max2.Y)
		{
			return false;
		}
		if (max1.Y < min2.Y)
		{
			return false;
		}
		if (min1.Z > max2.Z)
		{
			return false;
		}
		if (max1.Z < min2.Z)
		{
			return false;
		}
		return true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static int BoxDistance(in Vector3I min, in Vector3I max, in Vector3I p)
	{
		int val = min.X - p.X;
		int val2 = p.X - max.X;
		int val3 = min.Y - p.Y;
		int val4 = p.Y - max.Y;
		int val5 = min.Z - p.Z;
		int val6 = p.Z - max.Z;
		int val7 = Math.Max(val, val2);
		int val8 = Math.Max(val3, val4);
		int val9 = Math.Max(val5, val6);
		int val10 = Math.Max(val7, val8);
		return Math.Max(Math.Max(val9, val10), 0);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3I Min(in Vector3I a, in Vector3I b)
	{
		return new Vector3I(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Min(a.Z, b.Z));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3I Max(in Vector3I a, in Vector3I b)
	{
		return new Vector3I(Math.Max(a.X, b.X), Math.Max(a.Y, b.Y), Math.Max(a.Z, b.Z));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public override int GetHashCode()
	{
		return (X, Y, Z).GetHashCode();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public override bool Equals(object obj)
	{
		if (obj is Vector3I other)
		{
			return Equals(ref other);
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Equals(ref Vector3I other)
	{
		if (X == other.X && Y == other.Y)
		{
			return Z == other.Z;
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Equals(Vector3I other)
	{
		return Equals(ref other);
	}
}
