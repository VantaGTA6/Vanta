using System;
using System.ComponentModel;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Vanta.Core.Numerics;

[TypeConverter(typeof(ExpandableObjectConverter))]
public struct Matrix3x4 : IEquatable<Matrix3x4>
{
	public Vector4 Row1;

	public Vector4 Row2;

	public Vector4 Row3;

	public static readonly Matrix3x4 Identity = new Matrix3x4(new Vector4(1f, 0f, 0f, 0f), new Vector4(0f, 1f, 0f, 0f), new Vector4(0f, 0f, 1f, 0f));

	public Vector4 _Row1 => Row1;

	public Vector4 _Row2 => Row2;

	public Vector4 _Row3 => Row3;

	public Vector3 Translation
	{
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		get
		{
			return new Vector3(Row1.W, Row2.W, Row3.W);
		}
		set
		{
			Row1.W = value.X;
			Row2.W = value.Y;
			Row3.W = value.Z;
		}
	}

	public Vector3 Scale
	{
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		get
		{
			To4x4().Decompose(out var scale, out var _, out var _);
			return scale;
		}
		set
		{
			To4x4().Decompose(out var _, out var rotation, out var translation);
			Matrix4x4 m = Matrix4x4Ext.Transformation(value, rotation, translation);
			Row1 = m.Column1();
			Row2 = m.Column2();
			Row3 = m.Column3();
		}
	}

	public Quaternion Orientation
	{
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		get
		{
			return ToQuaternion();
		}
		set
		{
			To4x4().Decompose(out var scale, out var _, out var translation);
			Matrix4x4 m = Matrix4x4Ext.Transformation(scale, value, translation);
			Row1 = m.Column1();
			Row2 = m.Column2();
			Row3 = m.Column3();
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Matrix3x4(in Vector4 r1, in Vector4 r2, in Vector4 r3)
	{
		Row1 = r1;
		Row2 = r2;
		Row3 = r3;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Matrix3x4(Vector4[] a)
	{
		if (a != null && a.Length == 3)
		{
			Row1 = a[0];
			Row2 = a[1];
			Row3 = a[2];
		}
		else
		{
			Row1 = new Vector4(1f, 0f, 0f, 0f);
			Row2 = new Vector4(0f, 1f, 0f, 0f);
			Row3 = new Vector4(0f, 0f, 1f, 0f);
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Matrix3x4(float[] a)
	{
		if (a != null && a.Length == 12)
		{
			Row1 = new Vector4(a[0], a[1], a[2], a[3]);
			Row2 = new Vector4(a[4], a[5], a[6], a[7]);
			Row3 = new Vector4(a[8], a[9], a[10], a[11]);
		}
		else
		{
			Row1 = new Vector4(1f, 0f, 0f, 0f);
			Row2 = new Vector4(0f, 1f, 0f, 0f);
			Row3 = new Vector4(0f, 0f, 1f, 0f);
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Matrix3x4(in Vector3 c1, in Vector3 c2, in Vector3 c3, in Vector3 c4)
	{
		Row1 = new Vector4(c1.X, c2.X, c3.X, c4.X);
		Row2 = new Vector4(c1.Y, c2.Y, c3.Y, c4.Y);
		Row3 = new Vector4(c1.Z, c2.Z, c3.Z, c4.Z);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Matrix3x4(in Matrix4x4 m)
	{
		Row1 = m.Column1();
		Row2 = m.Column2();
		Row3 = m.Column3();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public float[] ToArray()
	{
		return new float[12]
		{
			Row1.X, Row1.Y, Row1.Z, Row1.W, Row2.X, Row2.Y, Row2.Z, Row2.W, Row3.X, Row3.Y,
			Row3.Z, Row3.W
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Matrix4x4 To4x4()
	{
		return new Matrix4x4(Row1.X, Row2.X, Row3.X, 0f, Row1.Y, Row2.Y, Row3.Y, 0f, Row1.Z, Row2.Z, Row3.Z, 0f, Row1.W, Row2.W, Row3.W, 1f);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Transform ToTransform()
	{
		To4x4().Decompose(out var scale, out var rotation, out var translation);
		return new Transform(in translation, in rotation, in scale);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Quaternion ToQuaternion()
	{
		To4x4().Decompose(out var _, out var rotation, out var _);
		return rotation;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3 Transform(in Vector3 v)
	{
		float x = Row1.X * v.X + Row1.Y * v.Y + Row1.Z * v.Z + Row1.W;
		float y = Row2.X * v.X + Row2.Y * v.Y + Row2.Z * v.Z + Row2.W;
		float z = Row3.X * v.X + Row3.Y * v.Y + Row3.Z * v.Z + Row3.W;
		return new Vector3(x, y, z);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3 Rotate(in Vector3 v)
	{
		float x = Row1.X * v.X + Row1.Y * v.Y + Row1.Z * v.Z;
		float y = Row2.X * v.X + Row2.Y * v.Y + Row2.Z * v.Z;
		float z = Row3.X * v.X + Row3.Y * v.Y + Row3.Z * v.Z;
		return new Vector3(x, y, z);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3 RotateNormal(in Vector3 v)
	{
		float x = Row1.X * v.X + Row1.Y * v.Y + Row1.Z * v.Z;
		float y = Row2.X * v.X + Row2.Y * v.Y + Row2.Z * v.Z;
		float z = Row3.X * v.X + Row3.Y * v.Y + Row3.Z * v.Z;
		return Vector3.Normalize(new Vector3(x, y, z));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3 TransformInv(in Vector3 v)
	{
		Vector3 vector = v - new Vector3(Row1.W, Row2.W, Row3.W);
		float x = Row1.X * vector.X + Row2.X * vector.Y + Row3.X * vector.Z;
		float y = Row1.Y * vector.X + Row2.Y * vector.Y + Row3.Y * vector.Z;
		float z = Row1.Z * vector.X + Row2.Z * vector.Y + Row3.Z * vector.Z;
		return new Vector3(x, y, z);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3 RotateInv(in Vector3 v)
	{
		float x = Row1.X * v.X + Row2.X * v.Y + Row3.X * v.Z;
		float y = Row1.Y * v.X + Row2.Y * v.Y + Row3.Y * v.Z;
		float z = Row1.Z * v.X + Row2.Z * v.Y + Row3.Z * v.Z;
		return new Vector3(x, y, z);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool IsIdentity()
	{
		if (Row1 != Vector4.UnitX)
		{
			return false;
		}
		if (Row2 != Vector4.UnitY)
		{
			return false;
		}
		if (Row3 != Vector4.UnitZ)
		{
			return false;
		}
		return true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Matrix3x4 CreateTranslation(in Vector3 t)
	{
		return new Matrix3x4(new Vector4(1f, 0f, 0f, t.X), new Vector4(0f, 1f, 0f, t.Y), new Vector4(0f, 0f, 1f, t.Z));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Matrix3x4 CreateScale(in Vector3 s)
	{
		return new Matrix3x4(new Vector4(s.X, 0f, 0f, 0f), new Vector4(0f, s.Y, 0f, 0f), new Vector4(0f, 0f, s.Z, 0f));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Matrix3x4 CreateTransform(in Vector3 p, in Vector3 s)
	{
		return new Matrix3x4(new Vector4(s.X, 0f, 0f, p.X), new Vector4(0f, s.Y, 0f, p.Y), new Vector4(0f, 0f, s.Z, p.Z));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Matrix3x4 CreateTransform(in Vector3 p, in Quaternion o)
	{
		Matrix4x4 m = Matrix4x4.CreateFromQuaternion(o);
		m.Translation = p;
		return new Matrix3x4(in m);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Matrix3x4 CreateTransform(in Vector3 p, in Quaternion o, in Vector3 s)
	{
		return new Matrix3x4(Matrix4x4Ext.Transformation(s, o, p));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool operator ==(in Matrix3x4 a, in Matrix3x4 b)
	{
		if (a.Row1 == b.Row1 && a.Row2 == b.Row2)
		{
			return a.Row3 == b.Row3;
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool operator !=(in Matrix3x4 a, in Matrix3x4 b)
	{
		if (!(a.Row1 != b.Row1) && !(a.Row2 != b.Row2))
		{
			return a.Row3 != b.Row3;
		}
		return true;
	}

	public override int GetHashCode()
	{
		return (Row1, Row2, Row3).GetHashCode();
	}

	public override bool Equals(object obj)
	{
		if (obj is Matrix3x4 b)
		{
			return this == b;
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Equals(Matrix3x4 other)
	{
		return this == other;
	}

	public override string ToString()
	{
		return $"{Row1}, {Row2}, {Row3}";
	}
}
