using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BepuPhysics;
using BepuPhysics.Constraints;
using BepuUtilities;

namespace Vanta.Core.Physics.Constraints;

[StructLayout(LayoutKind.Sequential, Size = 1)]
public struct LinearAxisLookAtFunctions : IThreeBodyConstraintFunctions<LinearAxisLookAtPrestepData, Vector<float>>
{
	public static bool RequiresIncrementalSubstepUpdates => false;

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private static void ComputeJacobians(in Vector3Wide ab, in Vector3Wide bc, in QuaternionWide orientationA, in QuaternionWide orientationB, in QuaternionWide orientationC, in Vector3Wide localAxisA, in Vector3Wide localOffsetB, in Vector3Wide localOffsetC, out Vector<float> planeNormalDot, out Vector3Wide normal, out Vector3Wide angularJA, out Vector3Wide angularJB)
	{
		QuaternionWide.TransformWithoutOverlap(in localAxisA, in orientationA, out var result);
		QuaternionWide.TransformWithoutOverlap(in localOffsetB, in orientationB, out var result2);
		QuaternionWide.TransformWithoutOverlap(in localOffsetC, in orientationC, out var result3);
		Vector3Wide.Normalize(bc + result3, out var result4);
		Vector3Wide.Cross(in result4, in result, out var result5);
		Vector3Wide.Normalize(in result5, out normal);
		Vector3Wide vector3Wide = ab;
		Vector3Wide vector3Wide2 = ab + result2;
		Vector3Wide.Dot(vector3Wide2 - vector3Wide, in normal, out planeNormalDot);
		Vector3Wide.CrossWithoutOverlap(vector3Wide2 - planeNormalDot * normal, in normal, out angularJA);
		Vector3Wide.CrossWithoutOverlap(in normal, in result2, out angularJB);
	}

	public static void WarmStart(in Vector3Wide positionA, in QuaternionWide orientationA, in BodyInertiaWide inertiaA, in Vector3Wide positionB, in QuaternionWide orientationB, in BodyInertiaWide inertiaB, in Vector3Wide positionC, in QuaternionWide orientationC, in BodyInertiaWide inertiaC, ref LinearAxisLookAtPrestepData prestep, ref Vector<float> accumulatedImpulses, ref BodyVelocityWide wsvA, ref BodyVelocityWide wsvB, ref BodyVelocityWide wsvC)
	{
		ComputeJacobians(positionB - positionA, positionC - positionB, in orientationA, in orientationB, in orientationC, in prestep.LocalAxisA, in prestep.LocalOffsetB, in prestep.LocalOffsetC, out var _, out var normal, out var angularJA, out var angularJB);
		Symmetric3x3Wide.TransformWithoutOverlap(in angularJA, in inertiaA.InverseInertiaTensor, out var result);
		Symmetric3x3Wide.TransformWithoutOverlap(in angularJB, in inertiaB.InverseInertiaTensor, out var result2);
		LinearAxisServoFunctions.ApplyImpulse(in normal, in result, in result2, in inertiaA, in inertiaB, in accumulatedImpulses, ref wsvA, ref wsvB);
	}

	public static void Solve(in Vector3Wide positionA, in QuaternionWide orientationA, in BodyInertiaWide inertiaA, in Vector3Wide positionB, in QuaternionWide orientationB, in BodyInertiaWide inertiaB, in Vector3Wide positionC, in QuaternionWide orientationC, in BodyInertiaWide inertiaC, float dt, float inverseDt, ref LinearAxisLookAtPrestepData prestep, ref Vector<float> accumulatedImpulses, ref BodyVelocityWide wsvA, ref BodyVelocityWide wsvB, ref BodyVelocityWide wsvC)
	{
		ComputeJacobians(positionB - positionA, positionC - positionB, in orientationA, in orientationB, in orientationC, in prestep.LocalAxisA, in prestep.LocalOffsetB, in prestep.LocalOffsetC, out var planeNormalDot, out var normal, out var angularJA, out var angularJB);
		SpringSettingsWide.ComputeSpringiness(in prestep.SpringSettings, dt, out var positionErrorToVelocity, out var effectiveMassCFMScale, out var softnessImpulseScale);
		LinearAxisServoFunctions.ComputeEffectiveMass(in angularJA, in angularJB, in inertiaA, in inertiaB, in effectiveMassCFMScale, out var angularImpulseToVelocityA, out var angularImpulseToVelocityB, out var effectiveMass);
		ServoSettingsWide.ComputeClampedBiasVelocity(planeNormalDot - prestep.TargetOffset, in positionErrorToVelocity, in prestep.ServoSettings, dt, inverseDt, out var clampedBiasVelocity, out var maximumImpulse);
		Vector<float> vector = Vector3Wide.Dot(wsvA.Linear - wsvB.Linear, normal) + Vector3Wide.Dot(wsvA.Angular, angularJA) + Vector3Wide.Dot(wsvB.Angular, angularJB);
		Vector<float> csi = effectiveMass * (clampedBiasVelocity - vector) - accumulatedImpulses * softnessImpulseScale;
		ServoSettingsWide.ClampImpulse(in maximumImpulse, ref accumulatedImpulses, ref csi);
		LinearAxisServoFunctions.ApplyImpulse(in normal, in angularImpulseToVelocityA, in angularImpulseToVelocityB, in inertiaA, in inertiaB, in csi, ref wsvA, ref wsvB);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void IncrementallyUpdateForSubstep(in Vector<float> dt, in BodyVelocityWide wsvA, in BodyVelocityWide wsvB, in BodyVelocityWide wsvC, ref LinearAxisLookAtPrestepData prestepData)
	{
	}

	static void IThreeBodyConstraintFunctions<LinearAxisLookAtPrestepData, Vector<float>>.WarmStart(in Vector3Wide positionA, in QuaternionWide orientationA, in BodyInertiaWide inertiaA, in Vector3Wide positionB, in QuaternionWide orientationB, in BodyInertiaWide inertiaB, in Vector3Wide positionC, in QuaternionWide orientationC, in BodyInertiaWide inertiaC, ref LinearAxisLookAtPrestepData prestep, ref Vector<float> accumulatedImpulses, ref BodyVelocityWide wsvA, ref BodyVelocityWide wsvB, ref BodyVelocityWide wsvC)
	{
		WarmStart(in positionA, in orientationA, in inertiaA, in positionB, in orientationB, in inertiaB, in positionC, in orientationC, in inertiaC, ref prestep, ref accumulatedImpulses, ref wsvA, ref wsvB, ref wsvC);
	}

	static void IThreeBodyConstraintFunctions<LinearAxisLookAtPrestepData, Vector<float>>.Solve(in Vector3Wide positionA, in QuaternionWide orientationA, in BodyInertiaWide inertiaA, in Vector3Wide positionB, in QuaternionWide orientationB, in BodyInertiaWide inertiaB, in Vector3Wide positionC, in QuaternionWide orientationC, in BodyInertiaWide inertiaC, float dt, float inverseDt, ref LinearAxisLookAtPrestepData prestep, ref Vector<float> accumulatedImpulses, ref BodyVelocityWide wsvA, ref BodyVelocityWide wsvB, ref BodyVelocityWide wsvC)
	{
		Solve(in positionA, in orientationA, in inertiaA, in positionB, in orientationB, in inertiaB, in positionC, in orientationC, in inertiaC, dt, inverseDt, ref prestep, ref accumulatedImpulses, ref wsvA, ref wsvB, ref wsvC);
	}

	static void IThreeBodyConstraintFunctions<LinearAxisLookAtPrestepData, Vector<float>>.IncrementallyUpdateForSubstep(in Vector<float> dt, in BodyVelocityWide wsvA, in BodyVelocityWide wsvB, in BodyVelocityWide wsvC, ref LinearAxisLookAtPrestepData prestepData)
	{
		IncrementallyUpdateForSubstep(in dt, in wsvA, in wsvB, in wsvC, ref prestepData);
	}
}
