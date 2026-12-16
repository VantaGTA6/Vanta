using System;
using System.Numerics;
using BepuPhysics;
using BepuPhysics.Collidables;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Utilities;

namespace Vanta.Core.Physics;

public class Collider : EditablePart
{
	public ColliderType ColliderType;

	public float Mass;

	public float SpeculativeMargin = 0.02f;

	public float SleepThreshold = 0.01f;

	public float BodyFriction = 1f;

	public float BodySpringFrequency = 30f;

	public float BodySpringDampingRatio = 1f;

	public float BodyMaxRecoveryVelocity = 2f;

	public BodyInertia BodyInertia;

	public ContinuousDetection Continuity = ContinuousDetection.Discrete;

	public ulong FilterGroups;

	public ulong FilterTargets;

	public bool DisablePhysics;

	public bool DisableDelayLoad;

	public bool ConvexAutoOffset;

	public Vector3 CenterOfMassOffset;

	public Collider[] CompoundParts;

	public Constraint[] Constraints;

	public Collider()
	{
		SelectionMode = 1053388389u;
	}

	public Collider(ColliderType type)
		: this()
	{
		InitCollider(type);
	}

	public void InitCollider(ColliderType type)
	{
		ColliderType = type;
		PartShape = GetPartShape(type);
	}

	public void ComputeBodyInertia()
	{
		if (Mass == 0f)
		{
			BodyInertia = default;
			return;
		}
		switch (ColliderType)
		{
		case ColliderType.Box:
			BodyInertia = new Box(PartSize.X, PartSize.Y, PartSize.Z).ComputeInertia(Mass);
			break;
		case ColliderType.Sphere:
			BodyInertia = new Sphere(PartSize.X).ComputeInertia(Mass);
			break;
		case ColliderType.Capsule:
			BodyInertia = new Capsule(PartSize.X, PartSize.Y).ComputeInertia(Mass);
			break;
		case ColliderType.Cylinder:
			BodyInertia = new Cylinder(PartSize.X, PartSize.Y).ComputeInertia(Mass);
			break;
		default:
			BodyInertia = default;
			break;
		}
	}

	public void ComputeBasicBodyInertia(ColliderType type, Vector3 size)
	{
		switch (type)
		{
		default:
			BodyInertia = new Box(size.X, size.Y, size.Z).ComputeInertia(Mass);
			break;
		case ColliderType.Sphere:
			BodyInertia = new Sphere(size.X).ComputeInertia(Mass);
			break;
		case ColliderType.Capsule:
			BodyInertia = new Capsule(size.X, size.Y).ComputeInertia(Mass);
			break;
		case ColliderType.Cylinder:
			BodyInertia = new Cylinder(size.X, size.Y).ComputeInertia(Mass);
			break;
		}
	}

	public void ComputeMass(ColliderType type, Vector3 size, float density)
	{
		float num = density * 1000f;
		switch (type)
		{
		default:
			Mass = num * size.X * size.Y * size.Z;
			break;
		case ColliderType.Sphere:
			Mass = num * size.X * size.X * size.X * (float)Math.PI * 1.3333334f;
			break;
		case ColliderType.Capsule:
			Mass = num * (size.X * size.X * size.X * (float)Math.PI * 1.3333334f + size.X * size.X * size.Y * (float)Math.PI);
			break;
		case ColliderType.Cylinder:
			Mass = num * size.X * size.X * size.Y * (float)Math.PI;
			break;
		}
	}

	public EditablePartShape GetPartShape(ColliderType type)
	{
		return type switch
		{
			ColliderType.Box => EditablePartShape.Box, 
			ColliderType.Sphere => EditablePartShape.Sphere, 
			ColliderType.Capsule => EditablePartShape.Capsule, 
			ColliderType.Cylinder => EditablePartShape.Cylinder, 
			ColliderType.ConvexHull => EditablePartShape.Mesh, 
			ColliderType.Compound => EditablePartShape.None, 
			ColliderType.Skeleton => EditablePartShape.None, 
			ColliderType.Cloth => EditablePartShape.None, 
			ColliderType.Mesh => EditablePartShape.Mesh, 
			_ => EditablePartShape.None, 
		};
	}

	public void ConvertToCompound()
	{
		if (ColliderType == ColliderType.Compound || PartChildren == null || !(PartChildren is Collider[] array))
		{
			return;
		}
		foreach (Collider collider in array)
		{
			if (collider != null && collider.ColliderType == ColliderType.ConvexHull)
			{
				collider.ConvexAutoOffset = true;
			}
		}
		CompoundParts = array;
		PartChildren = null;
		ColliderType = ColliderType.Compound;
	}

	public void ConvertFromCompound()
	{
		if (ColliderType == ColliderType.Compound && CompoundParts != null && PartChildren == null)
		{
			EditablePart[] compoundParts = CompoundParts;
			PartChildren = compoundParts;
			CompoundParts = null;
			ColliderType = ColliderType.None;
		}
	}

	public static Collider CreateCompound(Collider[] parts)
	{
		Collider collider = new Collider(ColliderType.Compound);
		collider.CompoundParts = parts;
		if (parts != null)
		{
			BoundingBox boundingBox = new BoundingBox(new Vector3(float.MaxValue), new Vector3(float.MinValue));
			float num = 0f;
			foreach (Collider collider2 in parts)
			{
				if (collider2 != null)
				{
					num += collider2.Mass;
					if (collider2.BoundingBox == default(BoundingBox))
					{
						collider2.UpdateBounds();
					}
					boundingBox.Minimum = Vector3.Min(boundingBox.Minimum, collider2.BoundingBox.Minimum);
					boundingBox.Maximum = Vector3.Max(boundingBox.Maximum, collider2.BoundingBox.Maximum);
				}
			}
			if (boundingBox.Minimum.X == float.MaxValue)
			{
				boundingBox = default;
			}
			collider.BoundingBox = boundingBox;
			collider.Mass = num;
		}
		return collider;
	}

	public override void Read(MetaNodeReader reader)
	{
		base.Read(reader);
		ColliderType = reader.ReadEnum("ColliderType", ColliderType.None);
		Mass = reader.ReadSingle("Mass");
		SpeculativeMargin = reader.ReadSingle("SpeculativeMargin", 0.02f);
		SleepThreshold = reader.ReadSingle("SleepThreshold", 0.01f);
		BodyFriction = reader.ReadSingle("BodyFriction", 1f);
		FilterGroups = reader.ReadUInt64("FilterGroups", 0uL);
		FilterTargets = reader.ReadUInt64("FilterTargets", 0uL);
		Constraints = reader.ReadNodeArray<Constraint>("Constraints");
		ComputeBodyInertia();
	}

	public override void Write(MetaNodeWriter writer)
	{
		base.Write(writer);
		if (ColliderType != ColliderType.None)
		{
			writer.WriteEnum("ColliderType", in ColliderType);
		}
		if (Mass != 0f)
		{
			writer.WriteSingle("Mass", Mass);
		}
		if (SpeculativeMargin != 0.02f)
		{
			writer.WriteSingle("SpeculativeMargin", SpeculativeMargin);
		}
		if (SleepThreshold != 0.01f)
		{
			writer.WriteSingle("SleepThreshold", SleepThreshold);
		}
		if (BodyFriction != 1f)
		{
			writer.WriteSingle("BodyFriction", BodyFriction);
		}
		if (FilterGroups != 0L)
		{
			writer.WriteUInt64("FilterGroups", FilterGroups);
		}
		if (FilterTargets != 0L)
		{
			writer.WriteUInt64("FilterTargets", FilterTargets);
		}
		if (Constraints != null)
		{
			writer.WriteNodeArray("Constraints", Constraints);
		}
	}

	public override string ToString()
	{
		return ColliderType.ToString();
	}
}
