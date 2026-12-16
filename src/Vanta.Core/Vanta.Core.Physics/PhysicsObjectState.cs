using System.Numerics;
using BepuPhysics;

namespace Vanta.Core.Physics;

public struct PhysicsObjectState
{
	public Vector3 Position = Vector3.Zero;

	public Quaternion Orientation = Quaternion.Identity;

	public Vector3 Velocity = Vector3.Zero;

	public Vector3 AngularVelocity = Vector3.Zero;

	public PhysicsObjectState()
	{
	}

	public RigidPose GetRigidPose()
	{
		return new RigidPose(Position, Orientation);
	}
}
