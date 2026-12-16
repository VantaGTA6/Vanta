using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;

namespace Vanta.Core.Physics;

public struct PhysicsObjectRef(Entity e, Collider c, Bone b = null)
{
	public Collider Collider = c;

	public Entity Entity = e;

	public Bone Bone = b;

	public void SyncToPhysics(out PhysicsObjectState state)
	{
		Vector3 b = Collider.CenterOfMassOffset;
		Quaternion quaternion = Quaternion.Identity;
		Vector3 velocity = Vector3.Zero;
		Vector3 angularVelocity = Vector3.Zero;
		if (!Collider.PartTransform.IsIdentity())
		{
			quaternion = Collider.Orientation;
			b = Collider.Position + quaternion.Multiply(in b);
		}
		if (Bone != null && Bone.AnimTransform.Decompose(out var _, out var rotation, out var translation))
		{
			b = translation + rotation.Multiply(in b);
			quaternion = Quaternion.Normalize(quaternion * rotation);
		}
		if (Entity != null)
		{
			b = Entity.Position + Entity.Orientation.Multiply(in b);
			quaternion = Quaternion.Normalize(Bone == null ? Entity.Orientation * quaternion : quaternion * Entity.Orientation);
			velocity = Entity.Velocity;
			angularVelocity = Entity.AngularVelocity;
		}
		state.Position = b;
		state.Orientation = quaternion;
		state.Velocity = velocity;
		state.AngularVelocity = angularVelocity;
	}

	public void SyncFromPhysics(in PhysicsObjectState state)
	{
		Vector3 position = state.Position;
		Quaternion orientation = state.Orientation;
		Vector3 velocity = state.Velocity;
		Vector3 angularVelocity = state.AngularVelocity;
		if (Collider.CenterOfMassOffset != Vector3.Zero)
		{
			position -= orientation.Multiply(in Collider.CenterOfMassOffset);
		}
		if (!Collider.PartTransform.IsIdentity())
		{
			if (!Collider.Orientation.IsIdentity)
			{
				var inverseLocalOrientation = Quaternion.Inverse(Collider.Orientation);
				orientation = Quaternion.Normalize(Bone == null ? orientation * inverseLocalOrientation : inverseLocalOrientation * orientation);
			}
			position -= orientation.Multiply(Collider.Position);
		}
		if (Bone != null)
		{
			Bone.PhysicsDriven = true;
			Bone.PhysicsTranslation = position;
			Bone.PhysicsRotation = orientation;
		}
		else if (Entity != null)
		{
			Entity.SetTransform(in position, in orientation);
			Entity.Velocity = velocity;
			Entity.AngularVelocity = angularVelocity;
			if (Entity.PieceLodForPhysics >= 0)
			{
				Entity.PieceLodOverride = Entity.PieceLodForPhysics;
			}
		}
	}

	public PhysicsObjectRef GetChild(int i)
	{
		Collider collider = Collider.PartChildren[i] as Collider;
		Bone b = null;
		if (collider != null && collider.BoneIndex >= 0 && Entity != null)
		{
			b = Entity.Skeleton?.GetBone(collider.BoneIndex);
		}
		return new PhysicsObjectRef(Entity, collider, b);
	}
}
