using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BepuPhysics;
using BepuPhysics.Collidables;
using BepuPhysics.CollisionDetection;
using BepuPhysics.CollisionDetection.CollisionTasks;
using BepuUtilities.Memory;

namespace Vanta.Core.Physics.Collidables;

[StructLayout(LayoutKind.Sequential, Size = 1)]
public struct ConvexCylinderSetContinuations : IConvexCompoundContinuationHandler<NonconvexReduction>
{
	public CollisionContinuationType CollisionContinuationType => CollisionContinuationType.NonconvexReduction;

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public ref NonconvexReduction CreateContinuation<TCallbacks>(ref CollisionBatcher<TCallbacks> collisionBatcher, int childCount, in BoundsTestedPair pair, in OverlapQueryForPair pairQuery, out int index) where TCallbacks : struct, ICollisionCallbacks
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
		nonconvexReductions.Continuations[index].Create(childCount, pool);
		return ref nonconvexReductions.Continuations[index];
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static void GetChildData<TCallbacks>(ref CollisionBatcher<TCallbacks> collisionBatcher, ref NonconvexReductionChild continuationChild, in BoundsTestedPair pair, int shapeTypeA, int childIndexB, out RigidPose childPoseB, out int childTypeB, out void* childShapeDataB) where TCallbacks : struct, ICollisionCallbacks
	{
		ref CylinderSetChild reference = ref Unsafe.AsRef<CylinderSet>(pair.B).Children[childIndexB];
		Compound.GetRotatedChildPose(in reference.LocalPose, pair.OrientationB, out childPoseB);
		childTypeB = 4;
		Cylinder value = reference.Shape;
		int shapeSizeB = 8;
		collisionBatcher.CacheShapeB(shapeTypeA, childTypeB, Unsafe.AsPointer(in value), shapeSizeB, out childShapeDataB);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe void ConfigureContinuationChild<TCallbacks>(ref CollisionBatcher<TCallbacks> collisionBatcher, ref NonconvexReduction continuation, int continuationChildIndex, in BoundsTestedPair pair, int shapeTypeA, int childIndexB, out RigidPose childPoseB, out int childTypeB, out void* childShapeDataB) where TCallbacks : struct, ICollisionCallbacks
	{
		ref NonconvexReductionChild reference = ref continuation.Children[continuationChildIndex];
		GetChildData(ref collisionBatcher, ref reference, in pair, shapeTypeA, childIndexB, out childPoseB, out childTypeB, out childShapeDataB);
		if (pair.FlipMask < 0)
		{
			reference.ChildIndexA = childIndexB;
			reference.ChildIndexB = 0;
			reference.OffsetA = childPoseB.Position;
			reference.OffsetB = default;
		}
		else
		{
			reference.ChildIndexA = 0;
			reference.ChildIndexB = childIndexB;
			reference.OffsetA = default;
			reference.OffsetB = childPoseB.Position;
		}
	}

	ref NonconvexReduction IConvexCompoundContinuationHandler<NonconvexReduction>.CreateContinuation<TCallbacks>(ref CollisionBatcher<TCallbacks> collisionBatcher, int childCount, in BoundsTestedPair pair, in OverlapQueryForPair queryForPair, out int continuationIndex)
	{
		return ref CreateContinuation(ref collisionBatcher, childCount, in pair, in queryForPair, out continuationIndex);
	}

	unsafe void IConvexCompoundContinuationHandler<NonconvexReduction>.ConfigureContinuationChild<TCallbacks>(ref CollisionBatcher<TCallbacks> collisionBatcher, ref NonconvexReduction continuation, int continuationChildIndex, in BoundsTestedPair pair, int shapeTypeA, int childIndex, out RigidPose childPoseB, out int childTypeB, out void* childShapeDataB)
	{
		ConfigureContinuationChild(ref collisionBatcher, ref continuation, continuationChildIndex, in pair, shapeTypeA, childIndex, out childPoseB, out childTypeB, out childShapeDataB);
	}
}
