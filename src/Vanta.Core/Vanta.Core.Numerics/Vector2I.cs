using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Vanta.Core.Numerics;

public struct Vector2I : IEquatable<Vector2I>
{
	public int X;

	public int Y;

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector2I(int v)
	{
		X = v;
		Y = v;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector2I(int x, int y)
	{
		X = x;
		Y = y;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector2I(in Vector2 v)
	{
		X = (int)Math.Floor(v.X);
		Y = (int)Math.Floor(v.Y);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public override string ToString()
	{
		return X + ", " + Y;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector2 ToVector2()
	{
		return new Vector2(X, Y);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2I operator +(in Vector2I a, in Vector2I b)
	{
		return new Vector2I(a.X + b.X, a.Y + b.Y);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2I operator -(in Vector2I a, in Vector2I b)
	{
		return new Vector2I(a.X - b.X, a.Y - b.Y);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2I operator *(in Vector2I a, in Vector2I b)
	{
		return new Vector2I(a.X * b.X, a.Y * b.Y);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2I operator /(in Vector2I a, in Vector2I b)
	{
		return new Vector2I(a.X / b.X, a.Y / b.Y);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2I operator +(in Vector2I a, int b)
	{
		return new Vector2I(a.X + b, a.Y + b);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2I operator -(in Vector2I a, int b)
	{
		return new Vector2I(a.X - b, a.Y - b);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2I operator *(in Vector2I a, int b)
	{
		return new Vector2I(a.X * b, a.Y * b);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2I operator /(in Vector2I a, int b)
	{
		return new Vector2I(a.X / b, a.Y / b);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool operator ==(in Vector2I a, in Vector2I b)
	{
		if (a.X == b.X)
		{
			return a.Y == b.Y;
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool operator !=(in Vector2I a, in Vector2I b)
	{
		if (a.X == b.X)
		{
			return a.Y != b.Y;
		}
		return true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool BoxesOverlap(in Vector2I min1, in Vector2I max1, in Vector2I min2, in Vector2I max2)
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
		return true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static int BoxDistance(in Vector2I min, in Vector2I max, in Vector2I p)
	{
		int val = min.X - p.X;
		int val2 = p.X - max.X;
		int val3 = min.Y - p.Y;
		int val4 = p.Y - max.Y;
		int val5 = Math.Max(val, val2);
		int val6 = Math.Max(val3, val4);
		return Math.Max(Math.Max(val5, val6), 0);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2I Min(in Vector2I a, in Vector2I b)
	{
		return new Vector2I(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2I Max(in Vector2I a, in Vector2I b)
	{
		return new Vector2I(Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public override int GetHashCode()
	{
		return (X, Y).GetHashCode();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public override bool Equals(object obj)
	{
		if (obj is Vector2I other)
		{
			return Equals(ref other);
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Equals(ref Vector2I other)
	{
		if (X == other.X)
		{
			return Y == other.Y;
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Equals(Vector2I other)
	{
		return Equals(ref other);
	}
}
