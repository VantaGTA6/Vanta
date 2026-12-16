using System.Numerics;
using Vanta.Core.Numerics;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public class Bone : BaseObject, MetaNode
{
	public Vector4 DisplaySize;

	public Quaternion AnimRotation = Quaternion.Identity;

	public Vector3 AnimTranslation = Vector3.Zero;

	public Vector3 AnimScale = Vector3.One;

	public Matrix4x4 AnimTransform = Matrix4x4.Identity;

	public Matrix4x4 AnimTransformInv = Matrix4x4.Identity;

	public Matrix4x4 BindTransformInv = Matrix4x4.Identity;

	public Matrix4x4 SkinTransform = Matrix4x4.Identity;

	public Matrix4x4 AbsTransform = Matrix4x4.Identity;

	public Quaternion PhysicsRotation = Quaternion.Identity;

	public Vector3 PhysicsTranslation = Vector3.Zero;

	public bool PhysicsDriven;

	public Bone PieceBone;

	public int BoneIndex => Index;

	public Bone Parent { get; set; }

	public Vector3 Scale { get; set; } = Vector3.One;

	public Vector3 Position { get; set; } = Vector3.Zero;

	public Quaternion Rotation { get; set; } = Quaternion.Identity;

	public Matrix4x4 LocalTransform { get; set; } = Matrix4x4.Identity;

	public BoneLimit PhysicsLimit { get; set; }

	public void ResetAnimTransform()
	{
		AnimRotation = Rotation;
		AnimTranslation = Position;
		AnimScale = Scale;
		UpdateAnimTransform();
		UpdateSkinTransform();
	}

	public void UpdateAnimTransform()
	{
		AnimTransform = Matrix4x4Ext.Transformation(AnimScale, AnimRotation, AnimTranslation);
		if (Parent != null)
		{
			AnimTransform *= Parent.AnimTransform;
		}
		Matrix4x4.Invert(AnimTransform, out AnimTransformInv);
	}

	public void UpdateSkinTransform()
	{
		SkinTransform = BindTransformInv * AnimTransform;
	}

	public virtual void Read(MetaNodeReader reader)
	{
		Index = reader.ReadInt32("Index");
		Scale = reader.ReadVector3("Scale", default(Vector3));
		Position = reader.ReadVector3("Position", default(Vector3));
		Rotation = reader.ReadVector4("Rotation", default(Vector4)).ToQuaternion();
		ResetAnimTransform();
	}

	public virtual void Write(MetaNodeWriter writer)
	{
		writer.WriteInt32("Index", Index);
		writer.WriteVector3("Scale", Scale);
		writer.WriteVector3("Position", Position);
		writer.WriteVector4("Rotation", Rotation.ToVector4());
	}
}
