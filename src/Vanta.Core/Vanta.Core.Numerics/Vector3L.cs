using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Vanta.Core.Numerics;

public struct Vector3L : IEquatable<Vector3L>
{
	public long X;

	public long Y;

	public long Z;

	public static readonly Vector3L Zero = new Vector3L(0L);

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3L(long l)
	{
		X = l;
		Y = l;
		Z = l;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3L(long x, long y, long z)
	{
		X = x;
		Y = y;
		Z = z;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3L(in Vector3 v)
	{
		X = (long)v.X;
		Y = (long)v.Y;
		Z = (long)v.Z;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3L(in Vector3I v)
	{
		X = v.X;
		Y = v.Y;
		Z = v.Z;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3L(in Vector3D v)
	{
		X = (long)v.X;
		Y = (long)v.Y;
		Z = (long)v.Z;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3L operator +(in Vector3L a, in Vector3L b)
	{
		return new Vector3L
		{
			X = a.X + b.X,
			Y = a.Y + b.Y,
			Z = a.Z + b.Z
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3L operator -(in Vector3L a, in Vector3L b)
	{
		return new Vector3L
		{
			X = a.X - b.X,
			Y = a.Y - b.Y,
			Z = a.Z - b.Z
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3L operator *(in Vector3L a, in Vector3L b)
	{
		return new Vector3L(a.X * b.X, a.Y * b.Y, a.Z * b.Z);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3L operator /(in Vector3L a, in Vector3L b)
	{
		return new Vector3L(a.X / b.X, a.Y / b.Y, a.Z / b.Z);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3L operator +(in Vector3L a, long b)
	{
		return new Vector3L(a.X + b, a.Y + b, a.Z + b);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3L operator -(in Vector3L a, long b)
	{
		return new Vector3L(a.X - b, a.Y - b, a.Z - b);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3L operator *(in Vector3L a, long b)
	{
		return new Vector3L(a.X * b, a.Y * b, a.Z * b);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3L operator /(in Vector3L a, long b)
	{
		return new Vector3L(a.X / b, a.Y / b, a.Z / b);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3L operator %(in Vector3L a, long b)
	{
		return new Vector3L(a.X % b, a.Y % b, a.Z % b);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool operator ==(in Vector3L a, in Vector3L b)
	{
		if (a.X == b.X && a.Y == b.Y)
		{
			return a.Z == b.Z;
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool operator !=(in Vector3L a, in Vector3L b)
	{
		if (a.X == b.X && a.Y == b.Y)
		{
			return a.Z != b.Z;
		}
		return true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3 ToVector3()
	{
		return new Vector3(X, Y, Z);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3D ToVector3D()
	{
		return new Vector3D(X, Y, Z);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3 RelativeTo(in Vector3L v, float scale)
	{
		return new Vector3((float)(X - v.X) * scale, (float)(Y - v.Y) * scale, (float)(Z - v.Z) * scale);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3D RelativeTo(in Vector3L v, double scale)
	{
		return new Vector3D((double)(X - v.X) * scale, (double)(Y - v.Y) * scale, (double)(Z - v.Z) * scale);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3L RelativeTo(in Vector3L v)
	{
		return new Vector3L
		{
			X = X - v.X,
			Y = Y - v.Y,
			Z = Z - v.Z
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void Add(in Vector3 v, float scale)
	{
		X += (long)(v.X * scale);
		Y += (long)(v.Y * scale);
		Z += (long)(v.Z * scale);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void Add(in Vector3D v, float scale)
	{
		double num = scale;
		X += (long)(v.X * num);
		Y += (long)(v.Y * num);
		Z += (long)(v.Z * num);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void Subtract(in Vector3 v, float scale)
	{
		X -= (long)(v.X * scale);
		Y -= (long)(v.Y * scale);
		Z -= (long)(v.Z * scale);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public float DistanceTo(in Vector3L v, float scale)
	{
		return new Vector3((float)(X - v.X) * scale, (float)(Y - v.Y) * scale, (float)(Z - v.Z) * scale).Length();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public uint Hash32()
	{
		return (uint)(((((((int)X << 1) + (int)(X >> 32) << 1) + (int)Y << 1) + (int)(Y >> 32) << 1) + (int)Z << 1) + (int)(Z >> 32));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public ulong Hash64()
	{
		return (ulong)(((X << 1) + Y << 2) + Z);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public long MakeSeed(long parentSeed)
	{
		return (((parentSeed << 1) + X << 2) + Y << 3) + Z;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3L Min(in Vector3L a, in Vector3L b)
	{
		return new Vector3L(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Min(a.Z, b.Z));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3L Max(in Vector3L a, in Vector3L b)
	{
		return new Vector3L(Math.Max(a.X, b.X), Math.Max(a.Y, b.Y), Math.Max(a.Z, b.Z));
	}

	public override string ToString()
	{
		return X + ", " + Y + ", " + Z;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public override int GetHashCode()
	{
		return (X, Y, Z).GetHashCode();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public override bool Equals(object obj)
	{
		if (obj is Vector3L other)
		{
			return Equals(ref other);
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Equals(ref Vector3L other)
	{
		if (X == other.X && Y == other.Y)
		{
			return Z == other.Z;
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Equals(Vector3L other)
	{
		return Equals(ref other);
	}

	public bool IsInBoundingCube(in Vector3L size)
	{
		if (X > size.X || X < -size.X)
		{
			return false;
		}
		if (Y > size.Y || Y < -size.Y)
		{
			return false;
		}
		if (Z > size.Z || Z < -size.Z)
		{
			return false;
		}
		return true;
	}
}
