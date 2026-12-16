using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BepuPhysics;
using BepuPhysics.Constraints;
using BepuUtilities;

namespace Vanta.Core.Physics.Characters;

[StructLayout(LayoutKind.Sequential, Size = 1)]
public struct StaticCharacterMotionFunctions : IOneBodyConstraintFunctions<StaticCharacterMotionPrestep, CharacterMotionAccumulatedImpulse>
{
	public static bool RequiresIncrementalSubstepUpdates => true;

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private static void ComputeJacobians(in Vector3Wide offsetA, in QuaternionWide basisQuaternion, out Matrix3x3Wide basis, out Matrix2x3Wide horizontalAngularJacobianA, out Vector3Wide verticalAngularJacobianA)
	{
		Matrix3x3Wide.CreateFromQuaternion(in basisQuaternion, out basis);
		Vector3Wide.CrossWithoutOverlap(in offsetA, in basis.X, out horizontalAngularJacobianA.X);
		Vector3Wide.CrossWithoutOverlap(in offsetA, in basis.Y, out verticalAngularJacobianA);
		Vector3Wide.CrossWithoutOverlap(in offsetA, in basis.Z, out horizontalAngularJacobianA.Y);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private static void ApplyHorizontalImpulse(in Matrix3x3Wide basis, in Matrix2x3Wide angularJacobianA, in Vector2Wide constraintSpaceImpulse, in BodyInertiaWide inertiaA, ref BodyVelocityWide velocityA)
	{
		Vector3Wide.Scale(in basis.X, in constraintSpaceImpulse.X, out var result);
		Vector3Wide.Scale(in basis.Z, in constraintSpaceImpulse.Y, out var result2);
		Vector3Wide.Add(in result, in result2, out var result3);
		Vector3Wide.Scale(in result3, in inertiaA.InverseMass, out var result4);
		Vector3Wide.Add(in velocityA.Linear, in result4, out velocityA.Linear);
		Matrix2x3Wide.Transform(in constraintSpaceImpulse, in angularJacobianA, out var result5);
		Symmetric3x3Wide.TransformWithoutOverlap(in result5, in inertiaA.InverseInertiaTensor, out var result6);
		Vector3Wide.Add(in velocityA.Angular, in result6, out velocityA.Angular);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private static void ApplyVerticalImpulse(in Matrix3x3Wide basis, in Vector3Wide angularJacobianA, in Vector<float> constraintSpaceImpulse, in BodyInertiaWide inertiaA, ref BodyVelocityWide velocityA)
	{
		Vector3Wide.Scale(in basis.Y, in constraintSpaceImpulse, out var result);
		Vector3Wide.Scale(in result, in inertiaA.InverseMass, out var result2);
		Vector3Wide.Add(in velocityA.Linear, in result2, out velocityA.Linear);
		Vector3Wide.Scale(in angularJacobianA, in constraintSpaceImpulse, out var result3);
		Symmetric3x3Wide.TransformWithoutOverlap(in result3, in inertiaA.InverseInertiaTensor, out var result4);
		Vector3Wide.Add(in velocityA.Angular, in result4, out velocityA.Angular);
	}

	public static void WarmStart(in Vector3Wide positionA, in QuaternionWide orientationA, in BodyInertiaWide inertiaA, ref StaticCharacterMotionPrestep prestep, ref CharacterMotionAccumulatedImpulse accumulatedImpulses, ref BodyVelocityWide velocityA)
	{
		ComputeJacobians(in prestep.OffsetFromCharacter, in prestep.SurfaceBasis, out var basis, out var horizontalAngularJacobianA, out var verticalAngularJacobianA);
		ApplyHorizontalImpulse(in basis, in horizontalAngularJacobianA, in accumulatedImpulses.Horizontal, in inertiaA, ref velocityA);
		ApplyVerticalImpulse(in basis, in verticalAngularJacobianA, in accumulatedImpulses.Vertical, in inertiaA, ref velocityA);
	}

	public static void Solve(in Vector3Wide positionA, in QuaternionWide orientationA, in BodyInertiaWide inertiaA, float dt, float inverseDt, ref StaticCharacterMotionPrestep prestep, ref CharacterMotionAccumulatedImpulse accumulatedImpulses, ref BodyVelocityWide velocityA)
	{
		ComputeJacobians(in prestep.OffsetFromCharacter, in prestep.SurfaceBasis, out var basis, out var horizontalAngularJacobianA, out var verticalAngularJacobianA);
		Vector2Wide a = default;
		Vector3Wide.Dot(in basis.X, in velocityA.Linear, out a.X);
		Vector3Wide.Dot(in basis.Z, in velocityA.Linear, out a.Y);
		Matrix2x3Wide.TransformByTransposeWithoutOverlap(in velocityA.Angular, in horizontalAngularJacobianA, out var result);
		Vector2Wide.Add(in a, in result, out var result2);
		Symmetric3x3Wide.MatrixSandwich(in horizontalAngularJacobianA, in inertiaA.InverseInertiaTensor, out var result3);
		result3.XX += inertiaA.InverseMass;
		result3.YY += inertiaA.InverseMass;
		Symmetric2x2Wide.InvertWithoutOverlap(in result3, out var inverse);
		Vector2Wide v = default;
		v.X = prestep.TargetVelocity.X - result2.X;
		v.Y = -prestep.TargetVelocity.Y - result2.Y;
		Symmetric2x2Wide.TransformWithoutOverlap(in v, in inverse, out var result4);
		Vector2Wide b = accumulatedImpulses.Horizontal;
		Vector2Wide.Add(in accumulatedImpulses.Horizontal, in result4, out accumulatedImpulses.Horizontal);
		Vector2Wide.Length(in accumulatedImpulses.Horizontal, out var length);
		Vector<float> vector = new Vector<float>(dt);
		Vector<float> vector2 = prestep.MaximumHorizontalForce * vector;
		Vector<float> scalar = Vector.Min(Vector<float>.One, vector2 / Vector.Max(new Vector<float>(1E-16f), length));
		Vector2Wide.Scale(in accumulatedImpulses.Horizontal, in scalar, out accumulatedImpulses.Horizontal);
		Vector2Wide.Subtract(in accumulatedImpulses.Horizontal, in b, out result4);
		ApplyHorizontalImpulse(in basis, in horizontalAngularJacobianA, in result4, in inertiaA, ref velocityA);
		Vector3Wide.Dot(in basis.Y, in velocityA.Linear, out var result5);
		Vector3Wide.Dot(in velocityA.Angular, in verticalAngularJacobianA, out var result6);
		Vector<float> vector3 = Vector.Max(Vector<float>.Zero, prestep.Depth * inverseDt);
		Symmetric3x3Wide.VectorSandwich(in verticalAngularJacobianA, in inertiaA.InverseInertiaTensor, out var sandwich);
		Vector<float> vector4 = sandwich + inertiaA.InverseMass;
		Vector<float> vector5 = (vector3 - result5 - result6) / vector4;
		Vector<float> vertical = accumulatedImpulses.Vertical;
		Vector<float> vector6 = prestep.MaximumVerticalForce * vector;
		accumulatedImpulses.Vertical = Vector.Min(Vector<float>.Zero, Vector.Max(accumulatedImpulses.Vertical + vector5, -vector6));
		ApplyVerticalImpulse(in basis, in verticalAngularJacobianA, accumulatedImpulses.Vertical - vertical, in inertiaA, ref velocityA);
	}

	public static void IncrementallyUpdateForSubstep(in Vector<float> dt, in BodyVelocityWide velocityA, ref StaticCharacterMotionPrestep prestep)
	{
		Vector3Wide.CrossWithoutOverlap(in velocityA.Angular, in prestep.OffsetFromCharacter, out var result);
		Vector3Wide.Add(in result, in velocityA.Linear, out var result2);
		Vector3Wide.Dot(QuaternionWide.TransformUnitY(prestep.SurfaceBasis), in result2, out var result3);
		prestep.Depth -= result3 * dt;
	}

	static void IOneBodyConstraintFunctions<StaticCharacterMotionPrestep, CharacterMotionAccumulatedImpulse>.WarmStart(in Vector3Wide positionA, in QuaternionWide orientationA, in BodyInertiaWide inertiaA, ref StaticCharacterMotionPrestep prestep, ref CharacterMotionAccumulatedImpulse accumulatedImpulses, ref BodyVelocityWide wsvA)
	{
		WarmStart(in positionA, in orientationA, in inertiaA, ref prestep, ref accumulatedImpulses, ref wsvA);
	}

	static void IOneBodyConstraintFunctions<StaticCharacterMotionPrestep, CharacterMotionAccumulatedImpulse>.Solve(in Vector3Wide positionA, in QuaternionWide orientationA, in BodyInertiaWide inertiaA, float dt, float inverseDt, ref StaticCharacterMotionPrestep prestep, ref CharacterMotionAccumulatedImpulse accumulatedImpulses, ref BodyVelocityWide wsvA)
	{
		Solve(in positionA, in orientationA, in inertiaA, dt, inverseDt, ref prestep, ref accumulatedImpulses, ref wsvA);
	}

	static void IOneBodyConstraintFunctions<StaticCharacterMotionPrestep, CharacterMotionAccumulatedImpulse>.IncrementallyUpdateForSubstep(in Vector<float> dt, in BodyVelocityWide velocity, ref StaticCharacterMotionPrestep prestepData)
	{
		IncrementallyUpdateForSubstep(in dt, in velocity, ref prestepData);
	}
}
