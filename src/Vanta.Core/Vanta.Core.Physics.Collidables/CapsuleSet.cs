using System.Numerics;
using System.Runtime.CompilerServices;
using BepuPhysics;
using BepuPhysics.Collidables;
using BepuPhysics.CollisionDetection;
using BepuPhysics.CollisionDetection.CollisionTasks;
using BepuPhysics.CollisionDetection.SweepTasks;
using BepuPhysics.Trees;
using BepuUtilities;
using BepuUtilities.Memory;

namespace Vanta.Core.Physics.Collidables;

public struct CapsuleSet : IHomogeneousCompoundShape<Capsule, CapsuleWide>, IDisposableShape, IShape, IBoundsQueryableCompound
{
	private unsafe struct LeafTester<TRayHitHandler>(in Buffer<CapsuleSetChild> children, in TRayHitHandler handler, in Matrix3x3 orientation, in RayData originalRay) : IRayLeafTester where TRayHitHandler : struct, IShapeRayHitHandler
	{
		public unsafe CapsuleSetChild* Children = children.Memory;

		public TRayHitHandler Handler = handler;

		public Matrix3x3 Orientation = orientation;

		public RayData OriginalRay = originalRay;

		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public unsafe void TestLeaf(int leafIndex, RayData* ray, float* maximumT, BufferPool pool)
		{
			if (Handler.AllowTest(leafIndex))
			{
				ref CapsuleSetChild reference = ref Children[leafIndex];
				if (reference.Shape.RayTest(in reference.LocalPose, ray->Origin, ray->Direction, out var t, out var normal) && t <= *maximumT)
				{
					Matrix3x3.Transform(normal, in Orientation, out normal);
					Handler.OnRayHit(in OriginalRay, ref *maximumT, t, normal, leafIndex);
				}
			}
		}
	}

	public Tree Tree;

	public Buffer<CapsuleSetChild> Children;

	public static int TypeId => 14;

	public readonly int ChildCount => Children.Length;

	public CapsuleSet(Buffer<CapsuleSetChild> children, BufferPool pool)
	{
		Children = children;
		Tree = new Tree(pool, children.Length);
		pool.Take(children.Length, out Buffer<BoundingBox> buffer);
		for (int i = 0; i < children.Length; i++)
		{
			ref CapsuleSetChild reference = ref children[i];
			ref BoundingBox reference2 = ref buffer[i];
			reference.Shape.ComputeBounds(reference.LocalPose.Orientation, out var min, out var max);
			reference2.Min = min + reference.LocalPose.Position;
			reference2.Max = max + reference.LocalPose.Position;
		}
		Tree.SweepBuild(pool, buffer);
		pool.Return(ref buffer);
	}

	public static ShapeBatch CreateShapeBatch(BufferPool pool, int initialCapacity, Shapes shapeBatches)
	{
		return new HomogeneousCompoundShapeBatch<CapsuleSet, Capsule, CapsuleWide>(pool, initialCapacity);
	}

	public readonly void ComputeBounds(Quaternion orientation, out Vector3 min, out Vector3 max)
	{
		Matrix3x3.CreateFromQuaternion(orientation, out var _);
		min = new Vector3(float.MaxValue);
		max = new Vector3(float.MinValue);
		int num = 0;
		while (true)
		{
			int num2 = num;
			Buffer<CapsuleSetChild> children = Children;
			if (num2 < children.Length)
			{
				children = Children;
				ref CapsuleSetChild reference = ref children[num];
				Compound.GetRotatedChildPose(in reference.LocalPose, orientation, out var rotatedChildPose);
				reference.Shape.ComputeBounds(rotatedChildPose.Orientation, out var min2, out var max2);
				min2 += rotatedChildPose.Position;
				max2 += rotatedChildPose.Position;
				BoundingBox.CreateMerged(min, max, min2, max2, out min, out max);
				num++;
				continue;
			}
			break;
		}
	}

	public unsafe readonly void RayTest<TRayHitHandler>(in RigidPose pose, in RayData ray, ref float maximumT, BufferPool pool, ref TRayHitHandler hitHandler) where TRayHitHandler : struct, IShapeRayHitHandler
	{
		LeafTester<TRayHitHandler> leafTester = default;
		leafTester.Children = Children.Memory;
		leafTester.Handler = hitHandler;
		Matrix3x3.CreateFromQuaternion(pose.Orientation, out leafTester.Orientation);
		leafTester.OriginalRay = ray;
		Matrix3x3.TransformTranspose(ray.Origin - pose.Position, in leafTester.Orientation, out var result);
		Matrix3x3.TransformTranspose(ray.Direction, in leafTester.Orientation, out var result2);
		Tree.RayCast(result, result2, ref maximumT, pool, ref leafTester);
		hitHandler = leafTester.Handler;
	}

	public unsafe readonly void RayTest<TRayHitHandler>(in RigidPose pose, ref RaySource rays, BufferPool pool, ref TRayHitHandler hitHandler) where TRayHitHandler : struct, IShapeRayHitHandler
	{
		LeafTester<TRayHitHandler> leafTester = default;
		leafTester.Children = Children.Memory;
		leafTester.Handler = hitHandler;
		Matrix3x3.CreateFromQuaternion(pose.Orientation, out leafTester.Orientation);
		Matrix3x3.Transpose(in leafTester.Orientation, out var transposed);
		for (int i = 0; i < rays.RayCount; i++)
		{
			rays.GetRay(i, out var ray, out var maximumT);
			leafTester.OriginalRay = *ray;
			Matrix3x3.Transform(ray->Origin - pose.Position, in transposed, out var result);
			Matrix3x3.Transform(ray->Direction, in transposed, out var result2);
			Tree.RayCast(result, result2, ref *maximumT, pool, ref leafTester);
		}
		hitHandler = leafTester.Handler;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public readonly void GetLocalChild(int childIndex, out Capsule childData)
	{
		childData = Children[childIndex].Shape;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public readonly void GetPosedLocalChild(int childIndex, out Capsule childData, out RigidPose childPose)
	{
		ref CapsuleSetChild reference = ref Children[childIndex];
		childData = reference.Shape;
		childPose = reference.LocalPose;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public readonly void GetLocalChild(int childIndex, ref CapsuleWide childData)
	{
		ref Capsule shape = ref Children[childIndex].Shape;
		GatherScatter.GetFirst(ref childData.Radius) = shape.Radius;
		GatherScatter.GetFirst(ref childData.HalfLength) = shape.HalfLength;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe readonly void FindLocalOverlaps<TOverlaps, TSubpairOverlaps>(ref Buffer<OverlapQueryForPair> pairs, BufferPool pool, Shapes shapes, ref TOverlaps overlaps) where TOverlaps : struct, ICollisionTaskOverlaps<TSubpairOverlaps> where TSubpairOverlaps : struct, ICollisionTaskSubpairOverlaps
	{
		ShapeTreeOverlapEnumerator<TSubpairOverlaps> leafEnumerator = default;
		leafEnumerator.Pool = pool;
		for (int i = 0; i < pairs.Length; i++)
		{
			ref OverlapQueryForPair reference = ref pairs[i];
			ref CapsuleSet reference2 = ref Unsafe.AsRef<CapsuleSet>(reference.Container);
			leafEnumerator.Overlaps = Unsafe.AsPointer(in overlaps.GetOverlapsForPair(i));
			reference2.Tree.GetOverlaps(reference.Min, reference.Max, pool, ref leafEnumerator);
		}
	}

	public unsafe readonly void FindLocalOverlaps<TOverlaps>(Vector3 min, Vector3 max, Vector3 sweep, float maximumT, BufferPool pool, Shapes shapes, void* overlaps) where TOverlaps : ICollisionTaskSubpairOverlaps
	{
		ShapeTreeSweepLeafTester<TOverlaps> sweepTester = default;
		sweepTester.Pool = pool;
		sweepTester.Overlaps = overlaps;
		Tree.Sweep(min, max, sweep, maximumT, pool, ref sweepTester);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public readonly void FindLocalOverlaps<TEnumerator>(Vector3 min, Vector3 max, BufferPool pool, Shapes shapes, ref TEnumerator enumerator) where TEnumerator : IBreakableForEach<int>
	{
		Tree.GetOverlaps(min, max, pool, ref enumerator);
	}

	public void Dispose(BufferPool pool)
	{
		Tree.Dispose(pool);
		pool.Return(ref Children);
	}

	public static void RegisterTypes(Simulation s)
	{
		s.NarrowPhase.CollisionTaskRegistry.Register(new ConvexCompoundCollisionTask<Sphere, CapsuleSet, ConvexCompoundOverlapFinder<Sphere, SphereWide, CapsuleSet>, ConvexCapsuleSetContinuations, NonconvexReduction>());
		s.NarrowPhase.CollisionTaskRegistry.Register(new ConvexCompoundCollisionTask<Capsule, CapsuleSet, ConvexCompoundOverlapFinder<Capsule, CapsuleWide, CapsuleSet>, ConvexCapsuleSetContinuations, NonconvexReduction>());
		s.NarrowPhase.CollisionTaskRegistry.Register(new ConvexCompoundCollisionTask<Box, CapsuleSet, ConvexCompoundOverlapFinder<Box, BoxWide, CapsuleSet>, ConvexCapsuleSetContinuations, NonconvexReduction>());
		s.NarrowPhase.CollisionTaskRegistry.Register(new ConvexCompoundCollisionTask<Triangle, CapsuleSet, ConvexCompoundOverlapFinder<Triangle, TriangleWide, CapsuleSet>, ConvexCapsuleSetContinuations, NonconvexReduction>());
		s.NarrowPhase.CollisionTaskRegistry.Register(new ConvexCompoundCollisionTask<Cylinder, CapsuleSet, ConvexCompoundOverlapFinder<Cylinder, CylinderWide, CapsuleSet>, ConvexCapsuleSetContinuations, NonconvexReduction>());
		s.NarrowPhase.CollisionTaskRegistry.Register(new ConvexCompoundCollisionTask<ConvexHull, CapsuleSet, ConvexCompoundOverlapFinder<ConvexHull, ConvexHullWide, CapsuleSet>, ConvexCapsuleSetContinuations, NonconvexReduction>());
		s.NarrowPhase.CollisionTaskRegistry.Register(new CompoundPairCollisionTask<Compound, CapsuleSet, CompoundPairOverlapFinder<Compound, CapsuleSet>, CompoundCapsuleSetContinuations<Compound>, NonconvexReduction>());
		s.NarrowPhase.CollisionTaskRegistry.Register(new CompoundPairCollisionTask<BigCompound, CapsuleSet, CompoundPairOverlapFinder<BigCompound, CapsuleSet>, CompoundCapsuleSetContinuations<BigCompound>, NonconvexReduction>());
		s.NarrowPhase.SweepTaskRegistry.Register(new ConvexHomogeneousCompoundSweepTask<Sphere, SphereWide, CapsuleSet, Capsule, CapsuleWide, ConvexCompoundSweepOverlapFinder<Sphere, CapsuleSet>>());
		s.NarrowPhase.SweepTaskRegistry.Register(new ConvexHomogeneousCompoundSweepTask<Capsule, CapsuleWide, CapsuleSet, Capsule, CapsuleWide, ConvexCompoundSweepOverlapFinder<Capsule, CapsuleSet>>());
		s.NarrowPhase.SweepTaskRegistry.Register(new ConvexHomogeneousCompoundSweepTask<Box, BoxWide, CapsuleSet, Capsule, CapsuleWide, ConvexCompoundSweepOverlapFinder<Box, CapsuleSet>>());
		s.NarrowPhase.SweepTaskRegistry.Register(new ConvexHomogeneousCompoundSweepTask<Triangle, TriangleWide, CapsuleSet, Capsule, CapsuleWide, ConvexCompoundSweepOverlapFinder<Triangle, CapsuleSet>>());
		s.NarrowPhase.SweepTaskRegistry.Register(new ConvexHomogeneousCompoundSweepTask<Cylinder, CylinderWide, CapsuleSet, Capsule, CapsuleWide, ConvexCompoundSweepOverlapFinder<Cylinder, CapsuleSet>>());
		s.NarrowPhase.SweepTaskRegistry.Register(new ConvexHomogeneousCompoundSweepTask<ConvexHull, ConvexHullWide, CapsuleSet, Capsule, CapsuleWide, ConvexCompoundSweepOverlapFinder<ConvexHull, CapsuleSet>>());
		s.NarrowPhase.SweepTaskRegistry.Register(new CompoundHomogeneousCompoundSweepTask<Compound, CapsuleSet, Capsule, CapsuleWide, CompoundPairSweepOverlapFinder<Compound, CapsuleSet>>());
		s.NarrowPhase.SweepTaskRegistry.Register(new CompoundHomogeneousCompoundSweepTask<BigCompound, CapsuleSet, Capsule, CapsuleWide, CompoundPairSweepOverlapFinder<BigCompound, CapsuleSet>>());
	}

	void IHomogeneousCompoundShape<Capsule, CapsuleWide>.RayTest<TRayHitHandler>(in RigidPose pose, in RayData ray, ref float maximumT, BufferPool pool, ref TRayHitHandler hitHandler)
	{
		RayTest(in pose, in ray, ref maximumT, pool, ref hitHandler);
	}

	void IHomogeneousCompoundShape<Capsule, CapsuleWide>.RayTest<TRayHitHandler>(in RigidPose pose, ref RaySource rays, BufferPool pool, ref TRayHitHandler hitHandler)
	{
		RayTest(in pose, ref rays, pool, ref hitHandler);
	}
}
