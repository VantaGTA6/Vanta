using System;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Vanta.Core.Numerics;

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct BoundingBox(Vector3 minimum, Vector3 maximum) : IEquatable<BoundingBox>, IFormattable
{
	public Vector3 Minimum = minimum;

	public Vector3 Maximum = maximum;

	public float Width => Maximum.X - Minimum.X;

	public float Height => Maximum.Y - Minimum.Y;

	public float Depth => Maximum.Z - Minimum.Z;

	public Vector3 Size => Maximum - Minimum;

	public Vector3 Center => (Maximum + Minimum) * 0.5f;

	public Vector3[] GetCorners()
	{
		Vector3[] array = new Vector3[8];
		GetCorners(array);
		return array;
	}

	public void GetCorners(Vector3[] corners)
	{
		corners[0] = new Vector3(Minimum.X, Maximum.Y, Maximum.Z);
		corners[1] = new Vector3(Maximum.X, Maximum.Y, Maximum.Z);
		corners[2] = new Vector3(Maximum.X, Minimum.Y, Maximum.Z);
		corners[3] = new Vector3(Minimum.X, Minimum.Y, Maximum.Z);
		corners[4] = new Vector3(Minimum.X, Maximum.Y, Minimum.Z);
		corners[5] = new Vector3(Maximum.X, Maximum.Y, Minimum.Z);
		corners[6] = new Vector3(Maximum.X, Minimum.Y, Minimum.Z);
		corners[7] = new Vector3(Minimum.X, Minimum.Y, Minimum.Z);
	}

	public bool Intersects(ref Ray ray)
	{
		float distance;
		return Collision.RayIntersectsBox(ref ray, ref this, out distance);
	}

	public bool Intersects(ref Ray ray, out float distance)
	{
		return Collision.RayIntersectsBox(ref ray, ref this, out distance);
	}

	public bool Intersects(ref Ray ray, out Vector3 point)
	{
		return Collision.RayIntersectsBox(ref ray, ref this, out point);
	}

	public PlaneIntersectionType Intersects(ref Plane plane)
	{
		return Collision.PlaneIntersectsBox(ref plane, ref this);
	}

	public bool Intersects(ref BoundingBox box)
	{
		return Collision.BoxIntersectsBox(ref this, ref box);
	}

	public bool Intersects(BoundingBox box)
	{
		return Intersects(ref box);
	}

	public bool Intersects(ref BoundingSphere sphere)
	{
		return Collision.BoxIntersectsSphere(ref this, ref sphere);
	}

	public bool Intersects(BoundingSphere sphere)
	{
		return Intersects(ref sphere);
	}

	public ContainmentType Contains(ref Vector3 point)
	{
		return Collision.BoxContainsPoint(ref this, ref point);
	}

	public ContainmentType Contains(Vector3 point)
	{
		return Contains(ref point);
	}

	public ContainmentType Contains(ref BoundingBox box)
	{
		return Collision.BoxContainsBox(ref this, ref box);
	}

	public ContainmentType Contains(BoundingBox box)
	{
		return Contains(ref box);
	}

	public ContainmentType Contains(ref BoundingSphere sphere)
	{
		return Collision.BoxContainsSphere(ref this, ref sphere);
	}

	public ContainmentType Contains(BoundingSphere sphere)
	{
		return Contains(ref sphere);
	}

	public BoundingBox Transform(in Vector3 position, in Quaternion orientation, in Vector3 scale)
	{
		Matrix4x4 matrix4x = Matrix4x4Ext.Transformation(scale, orientation, position);
		Matrix4x4 matrix = matrix4x.Abs();
		Vector3 coordinate = (Maximum + Minimum) * 0.5f;
		Vector3 normal = (Maximum - Minimum) * 0.5f;
		Vector3 vector = Matrix4x4Ext.TransformCoordinate(coordinate, matrix4x);
		Vector3 vector2 = Vector3.Abs(Vector3.TransformNormal(normal, matrix));
		return new BoundingBox(vector - vector2, vector + vector2);
	}

	public BoundingBox Transform(in Matrix4x4 mat)
	{
		Matrix4x4 matrix = mat.Abs();
		Vector3 coordinate = (Maximum + Minimum) * 0.5f;
		Vector3 normal = (Maximum - Minimum) * 0.5f;
		Vector3 vector = Matrix4x4Ext.TransformCoordinate(coordinate, mat);
		Vector3 vector2 = Vector3.Abs(Vector3.TransformNormal(normal, matrix));
		return new BoundingBox(vector - vector2, vector + vector2);
	}

	public BoundingBox ProjectCorners(in Matrix4x4 wvp)
	{
		Vector3 v = new Vector3(Minimum.X, Maximum.Y, Maximum.Z);
		Vector3 v2 = new Vector3(Maximum.X, Maximum.Y, Maximum.Z);
		Vector3 v3 = new Vector3(Maximum.X, Minimum.Y, Maximum.Z);
		Vector3 v4 = new Vector3(Minimum.X, Minimum.Y, Maximum.Z);
		Vector3 v5 = new Vector3(Minimum.X, Maximum.Y, Minimum.Z);
		Vector3 v6 = new Vector3(Maximum.X, Maximum.Y, Minimum.Z);
		Vector3 v7 = new Vector3(Maximum.X, Minimum.Y, Minimum.Z);
		Vector3 v8 = new Vector3(Minimum.X, Minimum.Y, Minimum.Z);
		Vector3 value = wvp.MultiplyW(in v);
		Vector3 value2 = wvp.MultiplyW(in v2);
		Vector3 value3 = wvp.MultiplyW(in v3);
		Vector3 value4 = wvp.MultiplyW(in v4);
		Vector3 value5 = wvp.MultiplyW(in v5);
		Vector3 value6 = wvp.MultiplyW(in v6);
		Vector3 value7 = wvp.MultiplyW(in v7);
		Vector3 value8 = wvp.MultiplyW(in v8);
		Vector3 value9 = Vector3.Min(value, value2);
		value9 = Vector3.Min(value9, value3);
		value9 = Vector3.Min(value9, value4);
		value9 = Vector3.Min(value9, value5);
		value9 = Vector3.Min(value9, value6);
		value9 = Vector3.Min(value9, value7);
		value9 = Vector3.Min(value9, value8);
		Vector3 value10 = Vector3.Max(value, value2);
		value10 = Vector3.Max(value10, value3);
		value10 = Vector3.Max(value10, value4);
		value10 = Vector3.Max(value10, value5);
		value10 = Vector3.Max(value10, value6);
		value10 = Vector3.Max(value10, value7);
		value10 = Vector3.Max(value10, value8);
		return new BoundingBox(value9, value10);
	}

	public float BoxDistance(Vector3 p)
	{
		float val = Minimum.X - p.X;
		float val2 = p.X - Maximum.X;
		float val3 = Minimum.Y - p.Y;
		float val4 = p.Y - Maximum.Y;
		float val5 = Minimum.Z - p.Z;
		float val6 = p.Z - Maximum.Z;
		float val7 = Math.Max(val, val2);
		float num = Math.Max(val3, val4);
		float val8 = Math.Max(val5, val6);
		Math.Max(val7, Math.Max(num, val8));
		return num;
	}

	public static void FromPoints(Vector3[] points, out BoundingBox result)
	{
		if (points == null)
		{
			throw new ArgumentNullException("points");
		}
		Vector3 vector = new Vector3(float.MaxValue);
		Vector3 vector2 = new Vector3(float.MinValue);
		for (int i = 0; i < points.Length; i++)
		{
			vector = Vector3.Min(vector, points[i]);
			vector2 = Vector3.Max(vector2, points[i]);
		}
		result = new BoundingBox(vector, vector2);
	}

	public static BoundingBox FromPoints(Vector3[] points)
	{
		if (points == null)
		{
			throw new ArgumentNullException("points");
		}
		Vector3 vector = new Vector3(float.MaxValue);
		Vector3 vector2 = new Vector3(float.MinValue);
		for (int i = 0; i < points.Length; i++)
		{
			vector = Vector3.Min(vector, points[i]);
			vector2 = Vector3.Max(vector2, points[i]);
		}
		return new BoundingBox(vector, vector2);
	}

	public static void FromSphere(ref BoundingSphere sphere, out BoundingBox result)
	{
		result.Minimum = new Vector3(sphere.Center.X - sphere.Radius, sphere.Center.Y - sphere.Radius, sphere.Center.Z - sphere.Radius);
		result.Maximum = new Vector3(sphere.Center.X + sphere.Radius, sphere.Center.Y + sphere.Radius, sphere.Center.Z + sphere.Radius);
	}

	public static BoundingBox FromSphere(BoundingSphere sphere)
	{
		BoundingBox result = default;
		result.Minimum = new Vector3(sphere.Center.X - sphere.Radius, sphere.Center.Y - sphere.Radius, sphere.Center.Z - sphere.Radius);
		result.Maximum = new Vector3(sphere.Center.X + sphere.Radius, sphere.Center.Y + sphere.Radius, sphere.Center.Z + sphere.Radius);
		return result;
	}

	public static void Merge(ref BoundingBox value1, ref BoundingBox value2, out BoundingBox result)
	{
		result.Minimum = Vector3.Min(value1.Minimum, value2.Minimum);
		result.Maximum = Vector3.Max(value1.Maximum, value2.Maximum);
	}

	public static BoundingBox Merge(BoundingBox value1, BoundingBox value2)
	{
		BoundingBox result = default;
		result.Minimum = Vector3.Min(value1.Minimum, value2.Minimum);
		result.Maximum = Vector3.Max(value1.Maximum, value2.Maximum);
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool operator ==(BoundingBox left, BoundingBox right)
	{
		return left.Equals(ref right);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool operator !=(BoundingBox left, BoundingBox right)
	{
		return !left.Equals(ref right);
	}

	public override string ToString()
	{
		return string.Format(CultureInfo.CurrentCulture, "Minimum:{0} Maximum:{1}", Minimum.ToString(), Maximum.ToString());
	}

	public string ToString(string format)
	{
		if (format == null)
		{
			return ToString();
		}
		return string.Format(CultureInfo.CurrentCulture, "Minimum:{0} Maximum:{1}", Minimum.ToString(format, CultureInfo.CurrentCulture), Maximum.ToString(format, CultureInfo.CurrentCulture));
	}

	public string ToString(IFormatProvider formatProvider)
	{
		return string.Format(formatProvider, "Minimum:{0} Maximum:{1}", Minimum.ToString(), Maximum.ToString());
	}

	public string ToString(string format, IFormatProvider formatProvider)
	{
		if (format == null)
		{
			return ToString(formatProvider);
		}
		return string.Format(formatProvider, "Minimum:{0} Maximum:{1}", Minimum.ToString(format, formatProvider), Maximum.ToString(format, formatProvider));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public override int GetHashCode()
	{
		return (Minimum.GetHashCode() * 397) ^ Maximum.GetHashCode();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Equals(ref BoundingBox value)
	{
		if (Minimum == value.Minimum)
		{
			return Maximum == value.Maximum;
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Equals(BoundingBox value)
	{
		return Equals(ref value);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public override bool Equals(object value)
	{
		if (!(value is BoundingBox value2))
		{
			return false;
		}
		return Equals(ref value2);
	}
}
