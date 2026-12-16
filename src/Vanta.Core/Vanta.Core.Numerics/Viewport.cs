using System;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using SharpDX.Mathematics.Interop;

namespace Vanta.Core.Numerics;

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct Viewport : IEquatable<Viewport>
{
	public float X;

	public float Y;

	public float Width;

	public float Height;

	public float MinDepth;

	public float MaxDepth;

	public float AspectRatio
	{
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		get
		{
			if (!FloatUtil.IsZero(Height))
			{
				return Width / Height;
			}
			return 0f;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Viewport(float x, float y, float width, float height)
	{
		X = x;
		Y = y;
		Width = width;
		Height = height;
		MinDepth = 0f;
		MaxDepth = 1f;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Viewport(float x, float y, float width, float height, float minDepth, float maxDepth)
	{
		X = x;
		Y = y;
		Width = width;
		Height = height;
		MinDepth = minDepth;
		MaxDepth = maxDepth;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Equals(ref Viewport other)
	{
		if (FloatUtil.NearEqual(X, other.X) && FloatUtil.NearEqual(Y, other.Y) && FloatUtil.NearEqual(Width, other.Width) && FloatUtil.NearEqual(Height, other.Height) && FloatUtil.NearEqual(MinDepth, other.MinDepth))
		{
			return FloatUtil.NearEqual(MaxDepth, other.MaxDepth);
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Equals(Viewport other)
	{
		return Equals(ref other);
	}

	public override bool Equals(object obj)
	{
		if (!(obj is Viewport other))
		{
			return false;
		}
		return Equals(ref other);
	}

	public override int GetHashCode()
	{
		return (((((((((X.GetHashCode() * 397) ^ Y.GetHashCode()) * 397) ^ Width.GetHashCode()) * 397) ^ Height.GetHashCode()) * 397) ^ MinDepth.GetHashCode()) * 397) ^ MaxDepth.GetHashCode();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool operator ==(Viewport left, Viewport right)
	{
		return left.Equals(ref right);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool operator !=(Viewport left, Viewport right)
	{
		return !left.Equals(ref right);
	}

	public override string ToString()
	{
		CultureInfo currentCulture = CultureInfo.CurrentCulture;
		InlineArray6<object> buffer = default;
		buffer[0] = X;
		buffer[1] = Y;
		buffer[2] = Width;
		buffer[3] = Height;
		buffer[4] = MinDepth;
		buffer[5] = MaxDepth;
		return string.Format((IFormatProvider?)currentCulture, "{{X:{0} Y:{1} Width:{2} Height:{3} MinDepth:{4} MaxDepth:{5}}}", (ReadOnlySpan<object?>)buffer);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3 Project(Vector3 source, Matrix4x4 projection, Matrix4x4 view, Matrix4x4 world)
	{
		Matrix4x4 value = Matrix4x4.Multiply(world, view);
		value = Matrix4x4.Multiply(value, projection);
		Project(ref source, ref value, out var vector);
		return vector;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void Project(ref Vector3 source, ref Matrix4x4 matrix, out Vector3 vector)
	{
		vector = Vector3.Transform(source, matrix);
		float num = source.X * matrix.M14 + source.Y * matrix.M24 + source.Z * matrix.M34 + matrix.M44;
		if (!FloatUtil.IsOne(num))
		{
			vector /= num;
		}
		vector.X = (vector.X + 1f) * 0.5f * Width + X;
		vector.Y = (0f - vector.Y + 1f) * 0.5f * Height + Y;
		vector.Z = vector.Z * (MaxDepth - MinDepth) + MinDepth;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3 Unproject(Vector3 source, Matrix4x4 projection, Matrix4x4 view, Matrix4x4 world)
	{
		Matrix4x4 value = Matrix4x4.Multiply(world, view);
		value = Matrix4x4.Multiply(value, projection);
		Matrix4x4.Invert(value, out value);
		Unproject(ref source, ref value, out var vector);
		return vector;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void Unproject(ref Vector3 source, ref Matrix4x4 matrix, out Vector3 vector)
	{
		vector.X = (source.X - X) / Width * 2f - 1f;
		vector.Y = 0f - ((source.Y - Y) / Height * 2f - 1f);
		vector.Z = (source.Z - MinDepth) / (MaxDepth - MinDepth);
		float num = vector.X * matrix.M14 + vector.Y * matrix.M24 + vector.Z * matrix.M34 + matrix.M44;
		vector = Vector3.Transform(vector, matrix);
		if (!FloatUtil.IsOne(num))
		{
			vector /= num;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static implicit operator RawViewportF(Viewport value)
	{
		return *(RawViewportF*)(&value);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static implicit operator Viewport(RawViewportF value)
	{
		return *(Viewport*)(&value);
	}
}
