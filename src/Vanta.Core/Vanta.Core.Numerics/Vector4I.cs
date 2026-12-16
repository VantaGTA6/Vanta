using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Vanta.Core.Numerics;

public struct Vector4I : IEquatable<Vector4I>
{
	public int X;

	public int Y;

	public int Z;

	public int W;

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector4I(int v)
	{
		X = v;
		Y = v;
		Z = v;
		W = v;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector4I(int x, int y, int z, int w)
	{
		X = x;
		Y = y;
		Z = z;
		W = w;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector4I(in Vector3I v, int w)
	{
		X = v.X;
		Y = v.Y;
		Z = v.Z;
		W = w;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector4I(in Vector4 v)
	{
		X = (int)Math.Floor(v.X);
		Y = (int)Math.Floor(v.Y);
		Z = (int)Math.Floor(v.Z);
		W = (int)Math.Floor(v.W);
	}

	public override string ToString()
	{
		return X + ", " + Y + ", " + Z + ", " + W;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector4 ToVector4()
	{
		return new Vector4(X, Y, Z, W);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4I operator +(in Vector4I a, in Vector4I b)
	{
		return new Vector4I(a.X + b.X, a.Y + b.Y, a.Z + b.Z, a.W + b.W);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4I operator -(in Vector4I a, in Vector4I b)
	{
		return new Vector4I(a.X - b.X, a.Y - b.Y, a.Z - b.Z, a.W - b.W);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4I operator *(in Vector4I a, in Vector4I b)
	{
		return new Vector4I(a.X * b.X, a.Y * b.Y, a.Z * b.Z, a.W * b.W);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4I operator /(in Vector4I a, in Vector4I b)
	{
		return new Vector4I(a.X / b.X, a.Y / b.Y, a.Z / b.Z, a.W / b.W);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4I operator +(in Vector4I a, int b)
	{
		return new Vector4I(a.X + b, a.Y + b, a.Z + b, a.W + b);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4I operator -(in Vector4I a, int b)
	{
		return new Vector4I(a.X - b, a.Y - b, a.Z - b, a.W - b);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4I operator *(in Vector4I a, int b)
	{
		return new Vector4I(a.X * b, a.Y * b, a.Z * b, a.W * b);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4I operator /(in Vector4I a, int b)
	{
		return new Vector4I(a.X / b, a.Y / b, a.Z / b, a.W / b);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool operator ==(in Vector4I a, in Vector4I b)
	{
		if (a.X == b.X && a.Y == b.Y && a.Z == b.Z)
		{
			return a.W == b.W;
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool operator !=(in Vector4I a, in Vector4I b)
	{
		if (a.X == b.X && a.Y == b.Y && a.Z == b.Z)
		{
			return a.W != b.W;
		}
		return true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4I Min(in Vector4I a, in Vector4I b)
	{
		return new Vector4I(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Min(a.Z, b.Z), Math.Min(a.W, b.W));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4I Max(in Vector4I a, in Vector4I b)
	{
		return new Vector4I(Math.Max(a.X, b.X), Math.Max(a.Y, b.Y), Math.Max(a.Z, b.Z), Math.Max(a.W, b.W));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public override int GetHashCode()
	{
		return (X, Y, Z, W).GetHashCode();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public override bool Equals(object obj)
	{
		if (obj is Vector4I other)
		{
			return Equals(ref other);
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Equals(ref Vector4I other)
	{
		if (X == other.X && Y == other.Y && Z == other.Z)
		{
			return W == other.W;
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Equals(Vector4I other)
	{
		return Equals(ref other);
	}
}
