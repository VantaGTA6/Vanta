using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using BepuPhysics.Constraints;
using BepuUtilities;
using BepuUtilities.Memory;

namespace Vanta.Core.Physics.Constraints;

public struct LinearAxisLookAt : IThreeBodyConstraintDescription<LinearAxisLookAt>, IConstraintDescription<LinearAxisLookAt>
{
	public Vector3 LocalAxisA;

	public Vector3 LocalOffsetB;

	public Vector3 LocalOffsetC;

	public float TargetOffset;

	public ServoSettings ServoSettings;

	public SpringSettings SpringSettings;

	public static int ConstraintTypeId
	{
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		get
		{
			return 57;
		}
	}

	public static Type TypeProcessorType => typeof(LinearAxisLookAtTypeProcessor);

	public static TypeProcessor CreateTypeProcessor()
	{
		return new LinearAxisLookAtTypeProcessor();
	}

	public void ApplyDescription(ref TypeBatch batch, int bundleIndex, int innerIndex)
	{
		ref LinearAxisLookAtPrestepData offsetInstance = ref GatherScatter.GetOffsetInstance(ref Buffer<LinearAxisLookAtPrestepData>.Get(ref batch.PrestepData, bundleIndex), innerIndex);
		Vector3Wide.WriteFirst(LocalAxisA, ref offsetInstance.LocalAxisA);
		Vector3Wide.WriteFirst(LocalOffsetB, ref offsetInstance.LocalOffsetB);
		Vector3Wide.WriteFirst(LocalOffsetC, ref offsetInstance.LocalOffsetC);
		GatherScatter.GetFirst(ref offsetInstance.TargetOffset) = TargetOffset;
		ServoSettingsWide.WriteFirst(in ServoSettings, ref offsetInstance.ServoSettings);
		SpringSettingsWide.WriteFirst(in SpringSettings, ref offsetInstance.SpringSettings);
	}

	public static void BuildDescription(ref TypeBatch batch, int bundleIndex, int innerIndex, out LinearAxisLookAt description)
	{
		ref LinearAxisLookAtPrestepData offsetInstance = ref GatherScatter.GetOffsetInstance(ref Buffer<LinearAxisLookAtPrestepData>.Get(ref batch.PrestepData, bundleIndex), innerIndex);
		Vector3Wide.ReadFirst(in offsetInstance.LocalAxisA, out description.LocalAxisA);
		Vector3Wide.ReadFirst(in offsetInstance.LocalOffsetB, out description.LocalOffsetB);
		Vector3Wide.ReadFirst(in offsetInstance.LocalOffsetC, out description.LocalOffsetC);
		description.TargetOffset = GatherScatter.GetFirst(ref offsetInstance.TargetOffset);
		ServoSettingsWide.ReadFirst(in offsetInstance.ServoSettings, out description.ServoSettings);
		SpringSettingsWide.ReadFirst(in offsetInstance.SpringSettings, out description.SpringSettings);
	}
}
