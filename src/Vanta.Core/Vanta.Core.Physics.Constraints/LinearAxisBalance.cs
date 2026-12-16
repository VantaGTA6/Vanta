using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using BepuPhysics.Constraints;
using BepuUtilities;
using BepuUtilities.Memory;

namespace Vanta.Core.Physics.Constraints;

public struct LinearAxisBalance : IThreeBodyConstraintDescription<LinearAxisBalance>, IConstraintDescription<LinearAxisBalance>
{
	public Vector3 LocalAxisA;

	public Vector3 LocalOffsetB;

	public Vector3 LocalOffsetC;

	public float TargetFraction;

	public ServoSettings ServoSettings;

	public SpringSettings SpringSettings;

	public static int ConstraintTypeId
	{
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		get
		{
			return 56;
		}
	}

	public static Type TypeProcessorType => typeof(LinearAxisBalanceTypeProcessor);

	public static TypeProcessor CreateTypeProcessor()
	{
		return new LinearAxisBalanceTypeProcessor();
	}

	public void ApplyDescription(ref TypeBatch batch, int bundleIndex, int innerIndex)
	{
		ref LinearAxisBalancePrestepData offsetInstance = ref GatherScatter.GetOffsetInstance(ref Buffer<LinearAxisBalancePrestepData>.Get(ref batch.PrestepData, bundleIndex), innerIndex);
		Vector3Wide.WriteFirst(LocalAxisA, ref offsetInstance.LocalPlaneNormal);
		Vector3Wide.WriteFirst(LocalOffsetB, ref offsetInstance.LocalOffsetB);
		Vector3Wide.WriteFirst(LocalOffsetC, ref offsetInstance.LocalOffsetC);
		GatherScatter.GetFirst(ref offsetInstance.TargetFraction) = TargetFraction;
		ServoSettingsWide.WriteFirst(in ServoSettings, ref offsetInstance.ServoSettings);
		SpringSettingsWide.WriteFirst(in SpringSettings, ref offsetInstance.SpringSettings);
	}

	public static void BuildDescription(ref TypeBatch batch, int bundleIndex, int innerIndex, out LinearAxisBalance description)
	{
		ref LinearAxisBalancePrestepData offsetInstance = ref GatherScatter.GetOffsetInstance(ref Buffer<LinearAxisBalancePrestepData>.Get(ref batch.PrestepData, bundleIndex), innerIndex);
		Vector3Wide.ReadFirst(in offsetInstance.LocalPlaneNormal, out description.LocalAxisA);
		Vector3Wide.ReadFirst(in offsetInstance.LocalOffsetB, out description.LocalOffsetB);
		Vector3Wide.ReadFirst(in offsetInstance.LocalOffsetC, out description.LocalOffsetC);
		description.TargetFraction = GatherScatter.GetFirst(ref offsetInstance.TargetFraction);
		ServoSettingsWide.ReadFirst(in offsetInstance.ServoSettings, out description.ServoSettings);
		SpringSettingsWide.ReadFirst(in offsetInstance.SpringSettings, out description.SpringSettings);
	}
}
