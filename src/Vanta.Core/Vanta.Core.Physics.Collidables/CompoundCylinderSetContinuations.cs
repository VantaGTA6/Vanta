using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BepuPhysics;
using BepuPhysics.Collidables;
using BepuPhysics.CollisionDetection;
using BepuPhysics.CollisionDetection.CollisionTasks;
using BepuUtilities.Memory;

namespace Vanta.Core.Physics.Collidables;

[StructLayout(LayoutKind.Sequential, Size = 1)]
public struct CompoundCylinderSetContinuations<TCompoundA> : ICompoundPairContinuationHandler<NonconvexReduction> where TCompoundA : ICompoundShape
{
	public CollisionContinuationType CollisionContinuationType => CollisionContinuationType.NonconvexReduction;

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public ref NonconvexReduction CreateContinuation<TCallbacks>(ref CollisionBatcher<TCallbacks> collisionBatcher, int totalChildCount, ref Buffer<ChildOverlapsCollection> pairOverlaps, ref Buffer<OverlapQueryForPair> pairQueries, in BoundsTestedPair pair, out int index) where TCallbacks : struct, ICollisionCallbacks
	{
		ref BatcherContinuations<NonconvexReduction> nonconvexReductions = ref collisionBatcher.NonconvexReductions;
		BufferPool pool = collisionBatcher.Pool;
		if (!nonconvexReductions.Continuations.Allocated)
		{
			pool.TakeAtLeast(64, out nonconvexReductions.Continuations);
			nonconvexReductions.IdPool = new IdPool(64, pool);
		}
		index = nonconvexReductions.IdPool.Take();
		if (index >= nonconvexReductions.Continuations.Length)
		{
			pool.ResizeToAtLeast(ref nonconvexReductions.Continuations, index + 1, index);
		}
		nonconvexReductions.Continuations[index].Create(totalChildCount, pool);
		return ref nonconvexReductions.Continuations[index];
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe void GetChildAData<TCallbacks>(ref CollisionBatcher<TCallbacks> collisionBatcher, ref NonconvexReduction continuation, in BoundsTestedPair pair, int childIndexA, out RigidPose childPoseA, out int childTypeA, out void* childShapeDataA) where TCallbacks : struct, ICollisionCallbacks
	{
		ref CompoundChild child = ref Unsafe.AsRef<TCompoundA>(pair.A).GetChild(childIndexA);
		Compound.GetRotatedChildPose(in child.AsPose(), pair.OrientationA, out childPoseA);
		childTypeA = child.ShapeIndex.Type;
		collisionBatcher.Shapes[childTypeA].GetShapeData(child.ShapeIndex.Index, out childShapeDataA, out var _);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe void ConfigureContinuationChild<TCallbacks>(ref CollisionBatcher<TCallbacks> collisionBatcher, ref NonconvexReduction continuation, int continuationChildIndex, in BoundsTestedPair pair, int childIndexA, int childTypeA, int childIndexB, in RigidPose childPoseA, out RigidPose childPoseB, out int childTypeB, out void* childShapeDataB) where TCallbacks : struct, ICollisionCallbacks
	{
		ref NonconvexReductionChild reference = ref continuation.Children[continuationChildIndex];
		ConvexCylinderSetContinuations.GetChildData(ref collisionBatcher, ref reference, in pair, childTypeA, childIndexB, out childPoseB, out childTypeB, out childShapeDataB);
		if (pair.FlipMask < 0)
		{
			reference.ChildIndexA = childIndexB;
			reference.ChildIndexB = childIndexA;
			reference.OffsetA = childPoseB.Position;
			reference.OffsetB = childPoseA.Position;
		}
		else
		{
			reference.ChildIndexA = childIndexA;
			reference.ChildIndexB = childIndexB;
			reference.OffsetA = childPoseA.Position;
			reference.OffsetB = childPoseB.Position;
		}
	}

	ref NonconvexReduction ICompoundPairContinuationHandler<NonconvexReduction>.CreateContinuation<TCallbacks>(ref CollisionBatcher<TCallbacks> collisionBatcher, int childCount, ref Buffer<ChildOverlapsCollection> pairOverlaps, ref Buffer<OverlapQueryForPair> pairQueries, in BoundsTestedPair pair, out int continuationIndex)
	{
		return ref CreateContinuation(ref collisionBatcher, childCount, ref pairOverlaps, ref pairQueries, in pair, out continuationIndex);
	}

	unsafe void ICompoundPairContinuationHandler<NonconvexReduction>.GetChildAData<TCallbacks>(ref CollisionBatcher<TCallbacks> collisionBatcher, ref NonconvexReduction continuation, in BoundsTestedPair pair, int childIndexA, out RigidPose childPoseA, out int childTypeA, out void* childShapeDataA)
	{
		GetChildAData(ref collisionBatcher, ref continuation, in pair, childIndexA, out childPoseA, out childTypeA, out childShapeDataA);
	}

	unsafe void ICompoundPairContinuationHandler<NonconvexReduction>.ConfigureContinuationChild<TCallbacks>(ref CollisionBatcher<TCallbacks> collisionBatcher, ref NonconvexReduction continuation, int continuationChildIndex, in BoundsTestedPair pair, int childIndexA, int childTypeA, int childIndexB, in RigidPose childPoseA, out RigidPose childPoseB, out int childTypeB, out void* childShapeDataB)
	{
		ConfigureContinuationChild(ref collisionBatcher, ref continuation, continuationChildIndex, in pair, childIndexA, childTypeA, childIndexB, in childPoseA, out childPoseB, out childTypeB, out childShapeDataB);
	}
}
