using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Physics;

namespace Vanta.Core.Editor;

public abstract class BuildNode : BaseObject
{
	public bool HasChanged;

	public BuildEntity BuildEntity;

	public Vector3 Position;

	public Quaternion Orientation = Quaternion.Identity;

	public BoundingBox BoundingBox;

	public Vector3 WorldPosition;

	public Quaternion WorldOrientation;

	public ShapePatch[] Patches;

	public Model FinalModel;

	public Model FinalModelLod;

	public Collider Collider;

	public virtual bool IsEmpty => true;

	public BuildNode(BuildEntity be, string name)
	{
		BuildEntity = be;
		Name = name;
	}

	public virtual void GetTransform(out Vector3 position, out Quaternion orientation)
	{
		position = Position;
		orientation = Orientation;
	}

	public virtual void SetTransform(in Vector3 position, in Quaternion orientation)
	{
		Position = position;
		Orientation = orientation;
		UpdateWorldTransform();
	}

	public virtual void UpdateBounds()
	{
	}

	public virtual void UpdateWorldTransform()
	{
		WorldPosition = BuildEntity.Position + BuildEntity.Orientation.Multiply(in Position);
		WorldOrientation = BuildEntity.Orientation * Orientation;
	}

	public virtual void EnsureGeometry()
	{
		if (HasChanged)
		{
			BuildGeometry();
		}
	}

	public virtual void BuildGeometry()
	{
		HasChanged = false;
		BuildModelsFromPatches();
	}

	public virtual void BuildModelsFromPatches()
	{
		if (Patches == null)
		{
			FinalModel = null;
			FinalModelLod = null;
		}
		else
		{
			string name = Name ?? "BuildNode";
			FinalModel = ShapeBuilder.CreateModelFromPatches(Patches, name);
			FinalModelLod = null;
		}
	}
}
