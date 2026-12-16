using System.Numerics;
using System.Runtime.CompilerServices;

namespace Vanta.Core.Numerics;

public class Frustum
{
	public Plane[] Planes = new Plane[6];

	public Vector3 Position;

	public Vector3L Position64;

	private int ClipPlaneCount = 5;

	public bool EnableFarClip
	{
		get
		{
			return ClipPlaneCount == 6;
		}
		set
		{
			ClipPlaneCount = (value ? 6 : 5);
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void Update(ref Matrix4x4 vp)
	{
		Planes[0] = Plane.Normalize(new Plane(vp.M14 + vp.M11, vp.M24 + vp.M21, vp.M34 + vp.M31, vp.M44 + vp.M41));
		Planes[1] = Plane.Normalize(new Plane(vp.M14 - vp.M11, vp.M24 - vp.M21, vp.M34 - vp.M31, vp.M44 - vp.M41));
		Planes[2] = Plane.Normalize(new Plane(vp.M14 - vp.M12, vp.M24 - vp.M22, vp.M34 - vp.M32, vp.M44 - vp.M42));
		Planes[3] = Plane.Normalize(new Plane(vp.M14 + vp.M12, vp.M24 + vp.M22, vp.M34 + vp.M32, vp.M44 + vp.M42));
		Planes[4] = Plane.Normalize(new Plane(vp.M14 - vp.M13, vp.M24 - vp.M23, vp.M34 - vp.M33, vp.M44 - vp.M43));
		Planes[5] = Plane.Normalize(new Plane(vp.M13, vp.M23, vp.M33, vp.M43));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool ContainsSphere(ref Vector3 c, float cls, float r)
	{
		if (cls < r * r)
		{
			return true;
		}
		float num = 0f - r;
		for (int i = 0; i < ClipPlaneCount; i++)
		{
			if (Plane.DotCoordinate(Planes[i], c) < num)
			{
				return false;
			}
		}
		return true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool ContainsSphereNoOpt(ref Vector3 c, float r)
	{
		float num = 0f - r;
		for (int i = 0; i < ClipPlaneCount; i++)
		{
			if (Plane.DotCoordinate(Planes[i], c) < num)
			{
				return false;
			}
		}
		return true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool ContainsAABB(ref BoundingBox box)
	{
		Vector3 vector = (box.Maximum + box.Minimum) * 0.5f - Position;
		Vector3 vector2 = (box.Maximum - box.Minimum) * 0.5f;
		for (int i = 0; i < ClipPlaneCount; i++)
		{
			float d = Planes[i].D;
			Vector3 normal = Planes[i].Normal;
			float num = vector.X * normal.X + vector.Y * normal.Y + vector.Z * normal.Z;
			float num2 = vector2.X * ((normal.X > 0f) ? normal.X : (0f - normal.X)) + vector2.Y * ((normal.Y > 0f) ? normal.Y : (0f - normal.Y)) + vector2.Z * ((normal.Z > 0f) ? normal.Z : (0f - normal.Z));
			if (num + num2 < 0f - d)
			{
				return false;
			}
		}
		return true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool ContainsAABB(ref Vector3 cen, ref Vector3 e)
	{
		Vector3 vector = cen - Position;
		for (int i = 0; i < ClipPlaneCount; i++)
		{
			Vector3 normal = Planes[i].Normal;
			float num = vector.X * normal.X + vector.Y * normal.Y + vector.Z * normal.Z;
			float num2 = e.X * ((normal.X > 0f) ? normal.X : (0f - normal.X)) + e.Y * ((normal.Y > 0f) ? normal.Y : (0f - normal.Y)) + e.Z * ((normal.Z > 0f) ? normal.Z : (0f - normal.Z));
			if (num + num2 < 0f)
			{
				return false;
			}
		}
		return true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool ContainsAABBNoOpt(ref Vector3 bmin, ref Vector3 bmax)
	{
		Vector3 vector = (bmax + bmin) * 0.5f - Position;
		Vector3 vector2 = (bmax - bmin) * 0.5f;
		for (int i = 0; i < ClipPlaneCount; i++)
		{
			float d = Planes[i].D;
			Vector3 normal = Planes[i].Normal;
			float num = vector.X * normal.X + vector.Y * normal.Y + vector.Z * normal.Z;
			float num2 = vector2.X * ((normal.X > 0f) ? normal.X : (0f - normal.X)) + vector2.Y * ((normal.Y > 0f) ? normal.Y : (0f - normal.Y)) + vector2.Z * ((normal.Z > 0f) ? normal.Z : (0f - normal.Z));
			if (num + num2 < 0f - d)
			{
				return false;
			}
		}
		return true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool ContainsCube(ref Vector3 c, float e)
	{
		for (int i = 0; i < ClipPlaneCount; i++)
		{
			float d = Planes[i].D;
			Vector3 normal = Planes[i].Normal;
			float num = c.X * normal.X + c.Y * normal.Y + c.Z * normal.Z;
			float num2 = e * ((normal.X > 0f) ? normal.X : (0f - normal.X)) + e * ((normal.Y > 0f) ? normal.Y : (0f - normal.Y)) + e * ((normal.Z > 0f) ? normal.Z : (0f - normal.Z));
			if (num + num2 < 0f - d)
			{
				return false;
			}
		}
		return true;
	}
}
