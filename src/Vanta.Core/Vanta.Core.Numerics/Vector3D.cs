using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Vanta.Core.Numerics;

public struct Vector3D : IEquatable<Vector3D>
{
	public double X;

	public double Y;

	public double Z;

	public static readonly Vector3D Zero = new Vector3D(0.0);

	public static readonly Vector3D One = new Vector3D(1.0);

	public static readonly Vector3D UnitX = new Vector3D(1.0, 0.0, 0.0);

	public static readonly Vector3D UnitY = new Vector3D(0.0, 1.0, 0.0);

	public static readonly Vector3D UnitZ = new Vector3D(0.0, 0.0, 1.0);

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3D(double d)
	{
		X = d;
		Y = d;
		Z = d;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3D(double x, double y, double z)
	{
		X = x;
		Y = y;
		Z = z;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3D(in Vector3 v)
	{
		X = v.X;
		Y = v.Y;
		Z = v.Z;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3D operator +(in Vector3D a, in Vector3D b)
	{
		return new Vector3D
		{
			X = a.X + b.X,
			Y = a.Y + b.Y,
			Z = a.Z + b.Z
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3D operator -(in Vector3D a, in Vector3D b)
	{
		return new Vector3D
		{
			X = a.X - b.X,
			Y = a.Y - b.Y,
			Z = a.Z - b.Z
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3D operator *(in Vector3D a, in Vector3D b)
	{
		return new Vector3D
		{
			X = a.X * b.X,
			Y = a.Y * b.Y,
			Z = a.Z * b.Z
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3D operator /(in Vector3D a, in Vector3D b)
	{
		return new Vector3D
		{
			X = a.X / b.X,
			Y = a.Y / b.Y,
			Z = a.Z / b.Z
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3D operator +(in Vector3D a, double b)
	{
		return new Vector3D
		{
			X = a.X + b,
			Y = a.Y + b,
			Z = a.Z + b
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3D operator -(in Vector3D a, double b)
	{
		return new Vector3D
		{
			X = a.X - b,
			Y = a.Y - b,
			Z = a.Z - b
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3D operator *(in Vector3D a, double b)
	{
		return new Vector3D
		{
			X = a.X * b,
			Y = a.Y * b,
			Z = a.Z * b
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3D operator /(in Vector3D a, double b)
	{
		return new Vector3D
		{
			X = a.X / b,
			Y = a.Y / b,
			Z = a.Z / b
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3D operator +(double a, in Vector3D b)
	{
		return new Vector3D
		{
			X = a + b.X,
			Y = a + b.Y,
			Z = a + b.Z
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3D operator -(double a, in Vector3D b)
	{
		return new Vector3D
		{
			X = a - b.X,
			Y = a - b.Y,
			Z = a - b.Z
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3D operator *(double a, in Vector3D b)
	{
		return new Vector3D
		{
			X = a * b.X,
			Y = a * b.Y,
			Z = a * b.Z
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3D operator /(double a, in Vector3D b)
	{
		return new Vector3D
		{
			X = a / b.X,
			Y = a / b.Y,
			Z = a / b.Z
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3D operator -(in Vector3D value)
	{
		return Zero - value;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool operator ==(in Vector3D a, in Vector3D b)
	{
		if (a.X == b.X && a.Y == b.Y)
		{
			return a.Z == b.Z;
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool operator !=(in Vector3D a, in Vector3D b)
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
		return new Vector3((float)X, (float)Y, (float)Z);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3 ToVector3(double scale)
	{
		return new Vector3((float)(X * scale), (float)(Y * scale), (float)(Z * scale));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3 RelativeTo(in Vector3D v, float scale)
	{
		return new Vector3((float)(X - v.X) * scale, (float)(Y - v.Y) * scale, (float)(Z - v.Z) * scale);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void Add(in Vector3 v, float scale)
	{
		X += v.X * scale;
		Y += v.Y * scale;
		Z += v.Z * scale;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void Subtract(in Vector3 v, float scale)
	{
		X -= v.X * scale;
		Y -= v.Y * scale;
		Z -= v.Z * scale;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool IsInBoundingCube(in Vector3D size)
	{
		if (X > size.X || X < 0.0 - size.X)
		{
			return false;
		}
		if (Y > size.Y || Y < 0.0 - size.Y)
		{
			return false;
		}
		if (Z > size.Z || Z < 0.0 - size.Z)
		{
			return false;
		}
		return true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public float DistanceTo(in Vector3D p, float scale)
	{
		return RelativeTo(in p, scale).Length();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public double Length()
	{
		return Math.Sqrt(X * X + Y * Y + Z * Z);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public double LengthSq()
	{
		return X * X + Y * Y + Z * Z;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public double Component(int component)
	{
		return component switch
		{
			0 => X, 
			1 => Y, 
			2 => Z, 
			_ => X, 
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3D Ceiling(in Vector3D v)
	{
		return new Vector3D(Math.Ceiling(v.X), Math.Ceiling(v.Y), Math.Ceiling(v.Z));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3D Floor(in Vector3D v)
	{
		return new Vector3D(Math.Floor(v.X), Math.Floor(v.Y), Math.Floor(v.Z));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3D Frac(in Vector3D v)
	{
		return new Vector3D(v.X - Math.Floor(v.X), v.Y - Math.Floor(v.Y), v.Z - Math.Floor(v.Z));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3D Round(in Vector3D v)
	{
		return new Vector3D(Math.Round(v.X), Math.Round(v.Y), Math.Round(v.Z));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static double Length(in Vector3D v)
	{
		return Math.Sqrt(v.X * v.X + v.Y * v.Y + v.Z * v.Z);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static double LengthSq(in Vector3D v)
	{
		return v.X * v.X + v.Y * v.Y + v.Z * v.Z;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static double Distance(in Vector3D a, in Vector3D b)
	{
		double num = b.X - a.X;
		double num2 = b.Y - a.Y;
		double num3 = b.Z - a.Z;
		return Math.Sqrt(num * num + num2 * num2 + num3 * num3);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static double DistanceSq(in Vector3D a, in Vector3D b)
	{
		double num = b.X - a.X;
		double num2 = b.Y - a.Y;
		double num3 = b.Z - a.Z;
		return num * num + num2 * num2 + num3 * num3;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static double Dot(in Vector3D a, in Vector3D b)
	{
		return a.X * b.X + a.Y * b.Y + a.Z * b.Z;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3D Normalize(in Vector3D v)
	{
		double num = 1.0 / Math.Sqrt(v.X * v.X + v.Y * v.Y + v.Z * v.Z);
		return new Vector3D(v.X * num, v.Y * num, v.Z * num);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3D Cross(in Vector3D a, in Vector3D b)
	{
		return new Vector3D(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3D Rotate(in Vector3D v, in Vector3D axis, double angle)
	{
		double x = axis.X;
		double y = axis.Y;
		double z = axis.Z;
		double num = Math.Sin(angle);
		double num2 = Math.Cos(angle);
		double num3 = x * x;
		double num4 = y * y;
		double num5 = z * z;
		double num6 = x * y;
		double num7 = x * z;
		double num8 = y * z;
		double num9 = x * num;
		double num10 = y * num;
		double num11 = z * num;
		double num12 = num6 - num6 * num2;
		double num13 = num7 - num7 * num2;
		double num14 = num8 - num8 * num2;
		double num15 = num3 + num2 * (1.0 - num3);
		double num16 = num12 + num11;
		double num17 = num13 - num10;
		double num18 = num12 - num11;
		double num19 = num4 + num2 * (1.0 - num4);
		double num20 = num14 + num9;
		double num21 = num13 + num10;
		double num22 = num14 - num9;
		double num23 = num5 + num2 * (1.0 - num5);
		return new Vector3D(num15 * v.X + num18 * v.Y + num21 * v.Z, num16 * v.X + num19 * v.Y + num22 * v.Z, num17 * v.X + num20 * v.Y + num23 * v.Z);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3D Abs(in Vector3D v)
	{
		return new Vector3D(Math.Abs(v.X), Math.Abs(v.Y), Math.Abs(v.Z));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3D Sign(in Vector3D v)
	{
		return new Vector3D(Math.Sign(v.X), Math.Sign(v.Y), Math.Sign(v.Z));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3D Clamp(in Vector3D v, in Vector3D top, in Vector3D bot)
	{
		return new Vector3D(Math.Max(Math.Min(v.X, top.X), bot.X), Math.Max(Math.Min(v.Y, top.Y), bot.Y), Math.Max(Math.Min(v.Z, top.Z), bot.Z));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public override int GetHashCode()
	{
		return (X, Y, Z).GetHashCode();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public override bool Equals(object obj)
	{
		if (obj is Vector3D other)
		{
			return Equals(ref other);
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Equals(ref Vector3D other)
	{
		if (X == other.X && Y == other.Y)
		{
			return Z == other.Z;
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Equals(Vector3D other)
	{
		return Equals(ref other);
	}

	public override string ToString()
	{
		return X + ", " + Y + ", " + Z;
	}
}
