using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BepuPhysics;
using BepuPhysics.Constraints;
using BepuUtilities;

namespace Vanta.Core.Physics.Characters;

[StructLayout(LayoutKind.Sequential, Size = 1)]
public struct DynamicCharacterMotionFunctions : ITwoBodyConstraintFunctions<DynamicCharacterMotionPrestep, CharacterMotionAccumulatedImpulse>
{
	public static bool RequiresIncrementalSubstepUpdates => true;

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private static void ComputeJacobians(in Vector3Wide offsetA, in Vector3Wide offsetB, in QuaternionWide basisQuaternion, out Matrix3x3Wide basis, out Matrix2x3Wide horizontalAngularJacobianA, out Matrix2x3Wide horizontalAngularJacobianB, out Vector3Wide verticalAngularJacobianA, out Vector3Wide verticalAngularJacobianB)
	{
		Matrix3x3Wide.CreateFromQuaternion(in basisQuaternion, out basis);
		Vector3Wide.CrossWithoutOverlap(in offsetA, in basis.X, out horizontalAngularJacobianA.X);
		Vector3Wide.CrossWithoutOverlap(in offsetA, in basis.Y, out verticalAngularJacobianA);
		Vector3Wide.CrossWithoutOverlap(in offsetA, in basis.Z, out horizontalAngularJacobianA.Y);
		Vector3Wide.CrossWithoutOverlap(in basis.X, in offsetB, out horizontalAngularJacobianB.X);
		Vector3Wide.CrossWithoutOverlap(in basis.Y, in offsetB, out verticalAngularJacobianB);
		Vector3Wide.CrossWithoutOverlap(in basis.Z, in offsetB, out horizontalAngularJacobianB.Y);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private static void ApplyHorizontalImpulse(in Matrix3x3Wide basis, in Matrix2x3Wide angularJacobianA, in Matrix2x3Wide angularJacobianB, in Vector2Wide constraintSpaceImpulse, in BodyInertiaWide inertiaA, in BodyInertiaWide inertiaB, ref BodyVelocityWide velocityA, ref BodyVelocityWide velocityB)
	{
		Vector3Wide.Scale(in basis.X, in constraintSpaceImpulse.X, out var result);
		Vector3Wide.Scale(in basis.Z, in constraintSpaceImpulse.Y, out var result2);
		Vector3Wide.Add(in result, in result2, out var result3);
		Vector3Wide.Scale(in result3, in inertiaA.InverseMass, out var result4);
		Vector3Wide.Add(in velocityA.Linear, in result4, out velocityA.Linear);
		Vector3Wide.Scale(in result3, in inertiaB.InverseMass, out var result5);
		Vector3Wide.Subtract(in velocityB.Linear, in result5, out velocityB.Linear);
		Matrix2x3Wide.Transform(in constraintSpaceImpulse, in angularJacobianA, out var result6);
		Symmetric3x3Wide.TransformWithoutOverlap(in result6, in inertiaA.InverseInertiaTensor, out var result7);
		Vector3Wide.Add(in velocityA.Angular, in result7, out velocityA.Angular);
		Matrix2x3Wide.Transform(in constraintSpaceImpulse, in angularJacobianB, out var result8);
		Symmetric3x3Wide.TransformWithoutOverlap(in result8, in inertiaB.InverseInertiaTensor, out var result9);
		Vector3Wide.Add(in velocityB.Angular, in result9, out velocityB.Angular);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private static void ApplyVerticalImpulse(in Matrix3x3Wide basis, in Vector3Wide angularJacobianA, in Vector3Wide angularJacobianB, in Vector<float> constraintSpaceImpulse, in BodyInertiaWide inertiaA, in BodyInertiaWide inertiaB, ref BodyVelocityWide velocityA, ref BodyVelocityWide velocityB)
	{
		Vector3Wide.Scale(in basis.Y, in constraintSpaceImpulse, out var result);
		Vector3Wide.Scale(in result, in inertiaA.InverseMass, out var result2);
		Vector3Wide.Add(in velocityA.Linear, in result2, out velocityA.Linear);
		Vector3Wide.Scale(in result, in inertiaB.InverseMass, out var result3);
		Vector3Wide.Subtract(in velocityB.Linear, in result3, out velocityB.Linear);
		Vector3Wide.Scale(in angularJacobianA, in constraintSpaceImpulse, out var result4);
		Symmetric3x3Wide.TransformWithoutOverlap(in result4, in inertiaA.InverseInertiaTensor, out var result5);
		Vector3Wide.Add(in velocityA.Angular, in result5, out velocityA.Angular);
		Vector3Wide.Scale(in angularJacobianB, in constraintSpaceImpulse, out var result6);
		Symmetric3x3Wide.TransformWithoutOverlap(in result6, in inertiaB.InverseInertiaTensor, out var result7);
		Vector3Wide.Add(in velocityB.Angular, in result7, out velocityB.Angular);
	}

	public static void WarmStart(in Vector3Wide positionA, in QuaternionWide orientationA, in BodyInertiaWide inertiaA, in Vector3Wide positionB, in QuaternionWide orientationB, in BodyInertiaWide inertiaB, ref DynamicCharacterMotionPrestep prestep, ref CharacterMotionAccumulatedImpulse accumulatedImpulses, ref BodyVelocityWide velocityA, ref BodyVelocityWide velocityB)
	{
		ComputeJacobians(in prestep.OffsetFromCharacter, in prestep.OffsetFromSupport, in prestep.SurfaceBasis, out var basis, out var horizontalAngularJacobianA, out var horizontalAngularJacobianB, out var verticalAngularJacobianA, out var verticalAngularJacobianB);
		ApplyHorizontalImpulse(in basis, in horizontalAngularJacobianA, in horizontalAngularJacobianB, in accumulatedImpulses.Horizontal, in inertiaA, in inertiaB, ref velocityA, ref velocityB);
		ApplyVerticalImpulse(in basis, in verticalAngularJacobianA, in verticalAngularJacobianB, in accumulatedImpulses.Vertical, in inertiaA, in inertiaB, ref velocityA, ref velocityB);
	}

	public static void Solve(in Vector3Wide positionA, in QuaternionWide orientationA, in BodyInertiaWide inertiaA, in Vector3Wide positionB, in QuaternionWide orientationB, in BodyInertiaWide inertiaB, float dt, float inverseDt, ref DynamicCharacterMotionPrestep prestep, ref CharacterMotionAccumulatedImpulse accumulatedImpulses, ref BodyVelocityWide velocityA, ref BodyVelocityWide velocityB)
	{
		ComputeJacobians(in prestep.OffsetFromCharacter, in prestep.OffsetFromSupport, in prestep.SurfaceBasis, out var basis, out var horizontalAngularJacobianA, out var horizontalAngularJacobianB, out var verticalAngularJacobianA, out var verticalAngularJacobianB);
		Vector2Wide a = default;
		Vector3Wide.Dot(in basis.X, in velocityA.Linear, out a.X);
		Vector3Wide.Dot(in basis.Z, in velocityA.Linear, out a.Y);
		Matrix2x3Wide.TransformByTransposeWithoutOverlap(in velocityA.Angular, in horizontalAngularJacobianA, out var result);
		Vector2Wide b = default;
		Vector3Wide.Dot(in basis.X, in velocityB.Linear, out b.X);
		Vector3Wide.Dot(in basis.Z, in velocityB.Linear, out b.Y);
		Matrix2x3Wide.TransformByTransposeWithoutOverlap(in velocityB.Angular, in horizontalAngularJacobianB, out var result2);
		Vector2Wide.Add(in result, in result2, out var result3);
		Vector2Wide.Subtract(in a, in b, out var result4);
		Vector2Wide.Add(in result3, in result4, out var result5);
		Symmetric3x3Wide.MatrixSandwich(in horizontalAngularJacobianA, in inertiaA.InverseInertiaTensor, out var result6);
		Symmetric3x3Wide.MatrixSandwich(in horizontalAngularJacobianB, in inertiaB.InverseInertiaTensor, out var result7);
		Symmetric2x2Wide.Add(in result6, in result7, out var result8);
		Vector<float> vector = inertiaA.InverseMass + inertiaB.InverseMass;
		result8.XX += vector;
		result8.YY += vector;
		Symmetric2x2Wide.InvertWithoutOverlap(in result8, out var inverse);
		Vector2Wide v = default;
		v.X = prestep.TargetVelocity.X - result5.X;
		v.Y = -prestep.TargetVelocity.Y - result5.Y;
		Symmetric2x2Wide.TransformWithoutOverlap(in v, in inverse, out var result9);
		Vector2Wide b2 = accumulatedImpulses.Horizontal;
		Vector2Wide.Add(in accumulatedImpulses.Horizontal, in result9, out accumulatedImpulses.Horizontal);
		Vector2Wide.Length(in accumulatedImpulses.Horizontal, out var length);
		Vector<float> vector2 = new Vector<float>(dt);
		Vector<float> vector3 = prestep.MaximumHorizontalForce * vector2;
		Vector<float> scalar = Vector.Min(Vector<float>.One, vector3 / Vector.Max(new Vector<float>(1E-16f), length));
		Vector2Wide.Scale(in accumulatedImpulses.Horizontal, in scalar, out accumulatedImpulses.Horizontal);
		Vector2Wide.Subtract(in accumulatedImpulses.Horizontal, in b2, out result9);
		ApplyHorizontalImpulse(in basis, in horizontalAngularJacobianA, in horizontalAngularJacobianB, in result9, in inertiaA, in inertiaB, ref velocityA, ref velocityB);
		Vector3Wide.Dot(in basis.Y, in velocityA.Linear, out var result10);
		Vector3Wide.Dot(in velocityA.Angular, in verticalAngularJacobianA, out var result11);
		Vector3Wide.Dot(in basis.Y, in velocityB.Linear, out var result12);
		Vector3Wide.Dot(in velocityB.Angular, in verticalAngularJacobianB, out var result13);
		Vector<float> vector4 = Vector.Max(Vector<float>.Zero, prestep.Depth * inverseDt);
		Symmetric3x3Wide.VectorSandwich(in verticalAngularJacobianA, in inertiaA.InverseInertiaTensor, out var sandwich);
		Symmetric3x3Wide.VectorSandwich(in verticalAngularJacobianB, in inertiaB.InverseInertiaTensor, out var sandwich2);
		Vector<float> vector5 = sandwich + sandwich2 + vector;
		Vector<float> vector6 = (vector4 - result10 + result12 - result11 - result13) / vector5;
		Vector<float> vertical = accumulatedImpulses.Vertical;
		Vector<float> vector7 = prestep.MaximumVerticalForce * vector2;
		accumulatedImpulses.Vertical = Vector.Min(Vector<float>.Zero, Vector.Max(accumulatedImpulses.Vertical + vector6, -vector7));
		ApplyVerticalImpulse(in basis, in verticalAngularJacobianA, in verticalAngularJacobianB, accumulatedImpulses.Vertical - vertical, in inertiaA, in inertiaB, ref velocityA, ref velocityB);
	}

	public static void IncrementallyUpdateForSubstep(in Vector<float> dt, in BodyVelocityWide velocityA, in BodyVelocityWide velocityB, ref DynamicCharacterMotionPrestep prestep)
	{
		Vector3Wide.CrossWithoutOverlap(in velocityA.Angular, in prestep.OffsetFromCharacter, out var result);
		Vector3Wide.Add(in result, in velocityA.Linear, out var result2);
		Vector3Wide a = QuaternionWide.TransformUnitY(prestep.SurfaceBasis);
		Vector3Wide.CrossWithoutOverlap(in velocityB.Angular, in prestep.OffsetFromSupport, out var result3);
		Vector3Wide.Add(in result3, in velocityB.Linear, out var result4);
		Vector3Wide.Subtract(in result2, in result4, out var result5);
		Vector3Wide.Dot(in a, in result5, out var result6);
		prestep.Depth -= result6 * dt;
	}

	static void ITwoBodyConstraintFunctions<DynamicCharacterMotionPrestep, CharacterMotionAccumulatedImpulse>.WarmStart(in Vector3Wide positionA, in QuaternionWide orientationA, in BodyInertiaWide inertiaA, in Vector3Wide positionB, in QuaternionWide orientationB, in BodyInertiaWide inertiaB, ref DynamicCharacterMotionPrestep prestep, ref CharacterMotionAccumulatedImpulse accumulatedImpulses, ref BodyVelocityWide wsvA, ref BodyVelocityWide wsvB)
	{
		WarmStart(in positionA, in orientationA, in inertiaA, in positionB, in orientationB, in inertiaB, ref prestep, ref accumulatedImpulses, ref wsvA, ref wsvB);
	}

	static void ITwoBodyConstraintFunctions<DynamicCharacterMotionPrestep, CharacterMotionAccumulatedImpulse>.Solve(in Vector3Wide positionA, in QuaternionWide orientationA, in BodyInertiaWide inertiaA, in Vector3Wide positionB, in QuaternionWide orientationB, in BodyInertiaWide inertiaB, float dt, float inverseDt, ref DynamicCharacterMotionPrestep prestep, ref CharacterMotionAccumulatedImpulse accumulatedImpulses, ref BodyVelocityWide wsvA, ref BodyVelocityWide wsvB)
	{
		Solve(in positionA, in orientationA, in inertiaA, in positionB, in orientationB, in inertiaB, dt, inverseDt, ref prestep, ref accumulatedImpulses, ref wsvA, ref wsvB);
	}

	static void ITwoBodyConstraintFunctions<DynamicCharacterMotionPrestep, CharacterMotionAccumulatedImpulse>.IncrementallyUpdateForSubstep(in Vector<float> dt, in BodyVelocityWide wsvA, in BodyVelocityWide wsvB, ref DynamicCharacterMotionPrestep prestepData)
	{
		IncrementallyUpdateForSubstep(in dt, in wsvA, in wsvB, ref prestepData);
	}
}
