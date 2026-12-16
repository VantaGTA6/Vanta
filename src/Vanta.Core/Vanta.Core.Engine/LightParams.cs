using System;
using System.ComponentModel;
using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.Engine;

[TypeConverter(typeof(ExpandableObjectConverter))]
public struct LightParams
{
	public LightType Type;

	public Vector3 Extents;

	public Vector3 Position;

	public Vector3 Direction;

	public Vector3 TangentX;

	public Vector3 TangentY;

	public Vector3 Colour1;

	public Vector3 Colour2;

	public Vector3 Colour3;

	public Vector3 Colour4;

	public Vector4 CullPlane;

	public float Intensity;

	public float Range;

	public float Power;

	public float Angle1;

	public float Angle2;

	public float ShadowNearClip;

	public bool CastShadows;

	public bool UseEnvironmentMap;

	public bool UseEnvironmentBasis;

	public int BoneIndex;

	public bool UseBone;

	public bool Disabled;

	public Vector4 AmbientBasisX => new Vector4(TangentX, UseEnvironmentBasis ? 1f : 0f);

	public bool RayIntersect(SceneRayIntersection ri)
	{
		float distance;
		switch (Type)
		{
		case LightType.Spot:
		{
			BoundingSphere sphere = new BoundingSphere(Position, Range);
			if (ri.Ray.Intersects(ref sphere, out distance) && distance < ri.CurrentHitDist && distance <= ri.MaxHitDist)
			{
				float num = MathF.Sin(Angle2);
				float num2 = MathF.Cos(Angle2);
				bool flag = num2 < 0.01f;
				BoundingCone cone = new BoundingCone
				{
					PointA = Position,
					PointB = Position + Direction * (num2 * Range),
					RadiusA = (flag ? Range : 0f),
					RadiusB = (flag ? Range : (num * Range)),
					Capped = flag
				};
				if (ri.Ray.Intersects(ref cone, out var distance2) && distance2 > 0f && distance2 < ri.CurrentHitDist && distance2 > ri.MinHitDist && distance2 <= ri.MaxHitDist)
				{
					ri.CurrentHitDist = distance2;
					return true;
				}
				if (distance > 0f && distance > ri.MinHitDist && Vector3.Dot(Vector3.Normalize(ri.Ray.Position + ri.Ray.Direction * distance - Position), Direction) > num2)
				{
					ri.CurrentHitDist = distance;
					return true;
				}
			}
			break;
		}
		case LightType.Point:
		{
			BoundingSphere sphere2 = new BoundingSphere(Position, Range);
			if (ri.Ray.Intersects(ref sphere2, out distance) && distance > 0f && distance < ri.CurrentHitDist && distance > ri.MinHitDist && distance <= ri.MaxHitDist)
			{
				ri.CurrentHitDist = distance;
				return true;
			}
			break;
		}
		case LightType.Capsule:
		{
			Vector3 vector = Direction * Extents.Y;
			BoundingCapsule capsule = new BoundingCapsule(Position - vector, Position + vector, Range);
			if (ri.Ray.Intersects(ref capsule, out distance) && distance > 0f && distance < ri.CurrentHitDist && distance > ri.MinHitDist && distance <= ri.MaxHitDist)
			{
				ri.CurrentHitDist = distance;
				return true;
			}
			break;
		}
		}
		return false;
	}

	public BoundingBox GetBoundingBox()
	{
		Vector3 vector = new Vector3(Range);
		switch (Type)
		{
		default:
			return new BoundingBox(new Vector3(-1E+30f), new Vector3(1E+30f));
		case LightType.Spot:
			return new BoundingBox(Position - vector, Position + vector);
		case LightType.Point:
			return new BoundingBox(Position - vector, Position + vector);
		case LightType.Capsule:
		{
			Vector3 vector2 = Direction * Extents.Y;
			Vector3 value = Position - vector2;
			Vector3 value2 = Position + vector2;
			return new BoundingBox(Vector3.Min(value, value2) - vector, Vector3.Max(value, value2) + vector);
		}
		}
	}
}
