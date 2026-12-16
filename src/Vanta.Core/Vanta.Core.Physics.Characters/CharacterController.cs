using System.Numerics;
using BepuPhysics;
using BepuPhysics.Collidables;

namespace Vanta.Core.Physics.Characters;

public struct CharacterController
{
	public Vector3 ViewDirection;

	public Vector2 TargetVelocity;

	public bool TryJump;

	public BodyHandle BodyHandle;

	public Vector3 LocalUp;

	public float JumpVelocity;

	public float MaximumHorizontalForce;

	public float MaximumVerticalForce;

	public float CosMaximumSlope;

	public float MinimumSupportDepth;

	public float MinimumSupportContinuationDepth;

	public bool Supported;

	public CollidableReference Support;

	public ConstraintHandle MotionConstraintHandle;
}
