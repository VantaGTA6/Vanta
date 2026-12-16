using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Vanta.Core.Numerics;

public struct Transform : IEquatable<Transform>
{
	public Quaternion Orientation;

	public Vector3 Position;

	public Vector3 Scale;

	public static Transform Identity = new Transform();

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Transform()
	{
		Orientation = Quaternion.Identity;
		Position = Vector3.Zero;
		Scale = Vector3.One;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Transform(in Vector3 pos)
	{
		Orientation = Quaternion.Identity;
		Position = pos;
		Scale = Vector3.One;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Transform(in Quaternion ori)
	{
		Orientation = ori;
		Position = Vector3.Zero;
		Scale = Vector3.One;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Transform(in Vector3 pos, in Quaternion ori)
	{
		Orientation = ori;
		Position = pos;
		Scale = Vector3.One;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Transform(in Vector3 pos, in Quaternion ori, in Vector3 sca)
	{
		Orientation = ori;
		Position = pos;
		Scale = sca;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Transform(in Matrix3x4 matrix)
	{
		matrix.To4x4().Decompose(out Scale, out Orientation, out Position);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Transform(in Matrix4x4 matrix)
	{
		matrix.Decompose(out Scale, out Orientation, out Position);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Transform TransformOut(in Transform obj)
	{
		Transform result = new Transform();
		result.Orientation = Orientation * obj.Orientation;
		result.Position = Position + Orientation.Multiply(obj.Position * Scale);
		result.Scale = Scale * obj.Scale;
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Transform TransformInv(in Transform obj)
	{
		Quaternion quaternion = Quaternion.Inverse(Orientation);
		Transform result = new Transform();
		result.Orientation = quaternion * obj.Orientation;
		result.Position = quaternion.Multiply(obj.Position - Position).SafeDivide(in Scale, default(Vector3));
		result.Scale = obj.Scale.SafeDivide(in Scale, default(Vector3));
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3 TransformOut(in Vector3 pos)
	{
		return Position + Orientation.Multiply(pos * Scale);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3 TransformInv(in Vector3 pos)
	{
		return Quaternion.Inverse(Orientation).Multiply(pos - Position).SafeDivide(in Scale, default(Vector3));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Quaternion TransformOut(in Quaternion ori)
	{
		return Orientation * ori;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Quaternion TransformInv(in Quaternion ori)
	{
		return Quaternion.Inverse(Orientation) * ori;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Matrix3x4 ToMatrix3x4()
	{
		return new Matrix3x4(Matrix4x4Ext.Transformation(Scale, Orientation, Position));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Matrix4x4 ToMatrix4x4()
	{
		return Matrix4x4Ext.Transformation(Scale, Orientation, Position);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void TransformOut(Vector3 pos, Quaternion ori, out Vector3 _pos, out Quaternion _ori)
	{
		_ori = Orientation * ori;
		_pos = Position + Orientation.Multiply(pos * Scale);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void TransformInv(Vector3 pos, Quaternion ori, out Vector3 _pos, out Quaternion _ori)
	{
		Quaternion quaternion = Quaternion.Inverse(Orientation);
		_ori = quaternion * ori;
		_pos = quaternion.Multiply(pos - Position).SafeDivide(in Scale, default(Vector3));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void TransformOut(Vector3 pos, Quaternion ori, Vector3 sca, out Vector3 _pos, out Quaternion _ori, out Vector3 _sca)
	{
		_ori = Orientation * ori;
		_pos = Position + Orientation.Multiply(pos * Scale);
		_sca = Scale * sca;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void TransformInv(Vector3 pos, Quaternion ori, Vector3 sca, out Vector3 _pos, out Quaternion _ori, out Vector3 _sca)
	{
		Quaternion quaternion = Quaternion.Inverse(Orientation);
		_ori = quaternion * ori;
		_pos = quaternion.Multiply(pos - Position).SafeDivide(in Scale, default(Vector3));
		_sca = sca.SafeDivide(in Scale, default(Vector3));
	}

	public override string ToString()
	{
		return $"{Position} : {Orientation} : {Scale}";
	}

	public override int GetHashCode()
	{
		return (Orientation, Position, Scale).GetHashCode();
	}

	public override bool Equals(object obj)
	{
		if (obj is Transform other)
		{
			return Equals(other);
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Equals(Transform other)
	{
		if (Orientation == other.Orientation && Position == other.Position)
		{
			return Scale == other.Scale;
		}
		return false;
	}
}
