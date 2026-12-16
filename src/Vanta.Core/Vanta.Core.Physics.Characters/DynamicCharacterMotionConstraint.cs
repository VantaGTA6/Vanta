using System;
using System.Numerics;
using BepuPhysics.Constraints;
using BepuUtilities;
using BepuUtilities.Memory;

namespace Vanta.Core.Physics.Characters;

public struct DynamicCharacterMotionConstraint : ITwoBodyConstraintDescription<DynamicCharacterMotionConstraint>, IConstraintDescription<DynamicCharacterMotionConstraint>
{
	public float MaximumHorizontalForce;

	public float MaximumVerticalForce;

	public Vector2 TargetVelocity;

	public float Depth;

	public Quaternion SurfaceBasis;

	public Vector3 OffsetFromCharacterToSupportPoint;

	public Vector3 OffsetFromSupportToSupportPoint;

	public static int ConstraintTypeId => 51;

	public static Type TypeProcessorType => typeof(DynamicCharacterMotionTypeProcessor);

	public static TypeProcessor CreateTypeProcessor()
	{
		return new DynamicCharacterMotionTypeProcessor();
	}

	public readonly void ApplyDescription(ref TypeBatch batch, int bundleIndex, int innerIndex)
	{
		ref DynamicCharacterMotionPrestep offsetInstance = ref GatherScatter.GetOffsetInstance(ref Buffer<DynamicCharacterMotionPrestep>.Get(ref batch.PrestepData, bundleIndex), innerIndex);
		QuaternionWide.WriteFirst(SurfaceBasis, ref offsetInstance.SurfaceBasis);
		GatherScatter.GetFirst(ref offsetInstance.MaximumHorizontalForce) = MaximumHorizontalForce;
		GatherScatter.GetFirst(ref offsetInstance.MaximumVerticalForce) = MaximumVerticalForce;
		Vector2Wide.WriteFirst(in TargetVelocity, ref offsetInstance.TargetVelocity);
		GatherScatter.GetFirst(ref offsetInstance.Depth) = Depth;
		Vector3Wide.WriteFirst(OffsetFromCharacterToSupportPoint, ref offsetInstance.OffsetFromCharacter);
		Vector3Wide.WriteFirst(OffsetFromSupportToSupportPoint, ref offsetInstance.OffsetFromSupport);
	}

	public static void BuildDescription(ref TypeBatch batch, int bundleIndex, int innerIndex, out DynamicCharacterMotionConstraint description)
	{
		ref DynamicCharacterMotionPrestep offsetInstance = ref GatherScatter.GetOffsetInstance(ref Buffer<DynamicCharacterMotionPrestep>.Get(ref batch.PrestepData, bundleIndex), innerIndex);
		QuaternionWide.ReadFirst(in offsetInstance.SurfaceBasis, out description.SurfaceBasis);
		description.MaximumHorizontalForce = GatherScatter.GetFirst(ref offsetInstance.MaximumHorizontalForce);
		description.MaximumVerticalForce = GatherScatter.GetFirst(ref offsetInstance.MaximumVerticalForce);
		Vector2Wide.ReadFirst(in offsetInstance.TargetVelocity, out description.TargetVelocity);
		description.Depth = GatherScatter.GetFirst(ref offsetInstance.Depth);
		Vector3Wide.ReadFirst(in offsetInstance.OffsetFromCharacter, out description.OffsetFromCharacterToSupportPoint);
		Vector3Wide.ReadFirst(in offsetInstance.OffsetFromSupport, out description.OffsetFromSupportToSupportPoint);
	}
}
