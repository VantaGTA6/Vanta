using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Threading;
using BepuPhysics;
using BepuPhysics.Collidables;
using BepuPhysics.CollisionDetection;
using BepuUtilities;
using BepuUtilities.Collections;
using BepuUtilities.Memory;

namespace Vanta.Core.Physics.Characters;

public class CharacterControllers : IDisposable
{
	private struct SupportCandidate
	{
		public Vector3 OffsetFromCharacter;

		public float Depth;

		public Vector3 OffsetFromSupport;

		public Vector3 Normal;

		public CollidableReference Support;
	}

	private struct ContactCollectionWorkerCache
	{
		public Buffer<SupportCandidate> SupportCandidates;

		public ContactCollectionWorkerCache(int maximumCharacterCount, BufferPool pool)
		{
			pool.Take(maximumCharacterCount, out SupportCandidates);
			for (int i = 0; i < maximumCharacterCount; i++)
			{
				SupportCandidates[i].Depth = float.MinValue;
			}
		}

		public void Dispose(BufferPool pool)
		{
			pool.Return(ref SupportCandidates);
		}
	}

	private struct PendingDynamicConstraint
	{
		public int CharacterIndex;

		public DynamicCharacterMotionConstraint Description;
	}

	private struct PendingStaticConstraint
	{
		public int CharacterIndex;

		public StaticCharacterMotionConstraint Description;
	}

	private struct Jump
	{
		public int CharacterBodyIndex;

		public Vector3 CharacterVelocityChange;

		public int SupportBodyIndex;

		public Vector3 SupportImpulseOffset;
	}

	private struct AnalyzeContactsWorkerCache(int maximumCharacterCount, BufferPool pool)
	{
		public QuickList<ConstraintHandle> ConstraintHandlesToRemove = new QuickList<ConstraintHandle>(maximumCharacterCount, pool);

		public QuickList<PendingDynamicConstraint> DynamicConstraintsToAdd = new QuickList<PendingDynamicConstraint>(maximumCharacterCount, pool);

		public QuickList<PendingStaticConstraint> StaticConstraintsToAdd = new QuickList<PendingStaticConstraint>(maximumCharacterCount, pool);

		public QuickList<Jump> Jumps = new QuickList<Jump>(maximumCharacterCount, pool);

		public void Dispose(BufferPool pool)
		{
			ConstraintHandlesToRemove.Dispose(pool);
			DynamicConstraintsToAdd.Dispose(pool);
			StaticConstraintsToAdd.Dispose(pool);
			Jumps.Dispose(pool);
		}
	}

	private struct AnalyzeContactsJob
	{
		public int Start;

		public int ExclusiveEnd;
	}

	private BufferPool pool;

	private Buffer<int> bodyHandleToCharacterIndex;

	private QuickList<CharacterController> characters;

	private Buffer<ContactCollectionWorkerCache> contactCollectionWorkerCaches;

	private Buffer<(int Start, int Count)> boundingBoxExpansionJobs;

	private int boundingBoxExpansionJobIndex;

	private Action<int> expandBoundingBoxesWorker;

	private Buffer<AnalyzeContactsWorkerCache> analyzeContactsWorkerCaches;

	private int analysisJobIndex;

	private int analysisJobCount;

	private Buffer<AnalyzeContactsJob> jobs;

	private Action<int> analyzeContactsWorker;

	private bool disposed;

	public Simulation Simulation { get; private set; }

	public int CharacterCount => characters.Count;

	public CharacterControllers(BufferPool pool, int initialCharacterCapacity = 4096, int initialBodyHandleCapacity = 4096)
	{
		this.pool = pool;
		characters = new QuickList<CharacterController>(initialCharacterCapacity, pool);
		ResizeBodyHandleCapacity(initialBodyHandleCapacity);
		analyzeContactsWorker = AnalyzeContactsWorker;
		expandBoundingBoxesWorker = ExpandBoundingBoxesWorker;
	}

	public void Initialize(Simulation simulation)
	{
		Simulation = simulation;
		simulation.Solver.Register<DynamicCharacterMotionConstraint>();
		simulation.Solver.Register<StaticCharacterMotionConstraint>();
		simulation.Timestepper.BeforeCollisionDetection += PrepareForContacts;
		simulation.Timestepper.CollisionsDetected += AnalyzeContacts;
	}

	private void ResizeBodyHandleCapacity(int bodyHandleCapacity)
	{
		int length = bodyHandleToCharacterIndex.Length;
		pool.ResizeToAtLeast(ref bodyHandleToCharacterIndex, bodyHandleCapacity, bodyHandleToCharacterIndex.Length);
		if (bodyHandleToCharacterIndex.Length > length)
		{
			Unsafe.InitBlockUnaligned(ref Unsafe.As<int, byte>(ref bodyHandleToCharacterIndex[length]), byte.MaxValue, (uint)((bodyHandleToCharacterIndex.Length - length) * 4));
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public int GetCharacterIndexForBodyHandle(int bodyHandle)
	{
		return bodyHandleToCharacterIndex[bodyHandle];
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public ref CharacterController GetCharacterByIndex(int index)
	{
		return ref characters[index];
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public ref CharacterController GetCharacterByBodyHandle(BodyHandle bodyHandle)
	{
		return ref characters[bodyHandleToCharacterIndex[bodyHandle.Value]];
	}

	public ref CharacterController AllocateCharacter(BodyHandle bodyHandle)
	{
		if (bodyHandle.Value >= bodyHandleToCharacterIndex.Length)
		{
			ResizeBodyHandleCapacity(Math.Max(bodyHandle.Value + 1, bodyHandleToCharacterIndex.Length * 2));
		}
		int count = characters.Count;
		ref CharacterController reference = ref characters.Allocate(pool);
		reference = default;
		reference.BodyHandle = bodyHandle;
		bodyHandleToCharacterIndex[bodyHandle.Value] = count;
		return ref reference;
	}

	public void RemoveCharacterByIndex(int characterIndex)
	{
		ref CharacterController reference = ref characters[characterIndex];
		bodyHandleToCharacterIndex[reference.BodyHandle.Value] = -1;
		characters.FastRemoveAt(characterIndex);
		if (characters.Count > characterIndex)
		{
			bodyHandleToCharacterIndex[characters[characterIndex].BodyHandle.Value] = characterIndex;
		}
	}

	public void RemoveCharacterByBodyHandle(BodyHandle bodyHandle)
	{
		RemoveCharacterByIndex(bodyHandleToCharacterIndex[bodyHandle.Value]);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private bool TryReportContacts<TManifold>(CollidableReference characterCollidable, CollidableReference supportCollidable, CollidablePair pair, ref TManifold manifold, int workerIndex) where TManifold : struct, IContactManifold<TManifold>
	{
		if (characterCollidable.Mobility == CollidableMobility.Dynamic && characterCollidable.BodyHandle.Value < bodyHandleToCharacterIndex.Length)
		{
			BodyHandle bodyHandle = characterCollidable.BodyHandle;
			int num = bodyHandleToCharacterIndex[bodyHandle.Value];
			if (num >= 0)
			{
				ref CharacterController reference = ref characters[num];
				ref BodyMemoryLocation reference2 = ref Simulation.Bodies.HandleToLocation[reference.BodyHandle.Value];
				ref RigidPose pose = ref Simulation.Bodies.Sets[reference2.SetIndex].DynamicsState[reference2.Index].Motion.Pose;
				QuaternionEx.Transform(reference.LocalUp, pose.Orientation, out var result);
				if (manifold.Convex)
				{
					ref ConvexContactManifold reference3 = ref Unsafe.As<TManifold, ConvexContactManifold>(ref manifold);
					float num2 = Vector3.Dot(reference3.Normal, result);
					if (((pair.B.Packed == characterCollidable.Packed) ? (0f - num2) : num2) > reference.CosMaximumSlope)
					{
						float num3 = reference3.Contact0.Depth;
						int elementOffset = 0;
						for (int i = 1; i < reference3.Count; i++)
						{
							ref float depth = ref Unsafe.Add(ref reference3.Contact0, i).Depth;
							if (depth > num3)
							{
								num3 = depth;
								elementOffset = i;
							}
						}
						if (num3 >= reference.MinimumSupportDepth || (reference.Supported && num3 > reference.MinimumSupportContinuationDepth))
						{
							ref SupportCandidate reference4 = ref contactCollectionWorkerCaches[workerIndex].SupportCandidates[num];
							if (reference4.Depth < num3)
							{
								reference4.Depth = num3;
								ref ConvexContact reference5 = ref Unsafe.Add(ref reference3.Contact0, elementOffset);
								Vector3 vector = reference5.Offset - reference3.OffsetB;
								if (pair.B.Packed == characterCollidable.Packed)
								{
									reference4.Normal = -reference3.Normal;
									reference4.OffsetFromCharacter = vector;
									reference4.OffsetFromSupport = reference5.Offset;
								}
								else
								{
									reference4.Normal = reference3.Normal;
									reference4.OffsetFromCharacter = reference5.Offset;
									reference4.OffsetFromSupport = vector;
								}
								reference4.Support = supportCollidable;
							}
						}
					}
				}
				else
				{
					ref NonconvexContactManifold reference6 = ref Unsafe.As<TManifold, NonconvexContactManifold>(ref manifold);
					float num4 = float.MinValue;
					int elementOffset2 = -1;
					for (int j = 0; j < reference6.Count; j++)
					{
						ref Contact reference7 = ref Unsafe.Add(ref reference6.Contact0, j);
						if (reference7.Depth > num4)
						{
							float num5 = Vector3.Dot(reference7.Normal, result);
							if (((pair.B.Packed == characterCollidable.Packed) ? (0f - num5) : num5) > reference.CosMaximumSlope)
							{
								num4 = reference7.Depth;
								elementOffset2 = j;
							}
						}
					}
					if (num4 >= reference.MinimumSupportDepth || (reference.Supported && num4 > reference.MinimumSupportContinuationDepth))
					{
						ref SupportCandidate reference8 = ref contactCollectionWorkerCaches[workerIndex].SupportCandidates[num];
						if (reference8.Depth < num4)
						{
							ref Contact reference9 = ref Unsafe.Add(ref reference6.Contact0, elementOffset2);
							reference8.Depth = num4;
							Vector3 vector2 = reference9.Offset - reference6.OffsetB;
							if (pair.B.Packed == characterCollidable.Packed)
							{
								reference8.Normal = -reference9.Normal;
								reference8.OffsetFromCharacter = vector2;
								reference8.OffsetFromSupport = reference9.Offset;
							}
							else
							{
								reference8.Normal = reference9.Normal;
								reference8.OffsetFromCharacter = reference9.Offset;
								reference8.OffsetFromSupport = vector2;
							}
							reference8.Support = supportCollidable;
						}
					}
				}
				return true;
			}
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool TryReportContacts<TManifold>(in CollidablePair pair, ref TManifold manifold, int workerIndex, ref PairMaterialProperties materialProperties) where TManifold : struct, IContactManifold<TManifold>
	{
		if (manifold.Count == 0)
		{
			return false;
		}
		bool flag = TryReportContacts(pair.A, pair.B, pair, ref manifold, workerIndex);
		bool flag2 = TryReportContacts(pair.B, pair.A, pair, ref manifold, workerIndex);
		if (flag | flag2)
		{
			materialProperties.FrictionCoefficient = 0f;
			return true;
		}
		return false;
	}

	private unsafe void ExpandBoundingBoxes(int start, int count)
	{
		int num = start + count;
		for (int i = start; i < num; i++)
		{
			ref CharacterController reference = ref characters[i];
			BodyReference bodyReference = Simulation.Bodies[reference.BodyHandle];
			if (bodyReference.Awake)
			{
				Simulation.BroadPhase.GetActiveBoundsPointers(bodyReference.Collidable.BroadPhaseIndex, out var minPointer, out var maxPointer);
				QuaternionEx.Transform(reference.LocalUp, bodyReference.Pose.Orientation, out var result);
				Vector3 value = reference.MinimumSupportContinuationDepth * result;
				*minPointer += Vector3.Min(Vector3.Zero, value);
				*maxPointer += Vector3.Max(Vector3.Zero, value);
			}
		}
	}

	private void ExpandBoundingBoxesWorker(int workerIndex)
	{
		while (true)
		{
			int num = Interlocked.Increment(ref boundingBoxExpansionJobIndex);
			if (num < boundingBoxExpansionJobs.Length)
			{
				ref(int, int) reference = ref boundingBoxExpansionJobs[num];
				ExpandBoundingBoxes(reference.Item1, reference.Item2);
				continue;
			}
			break;
		}
	}

	private unsafe void PrepareForContacts(float dt, IThreadDispatcher threadDispatcher = null)
	{
		int num = threadDispatcher?.ThreadCount ?? 1;
		pool.Take(num, out contactCollectionWorkerCaches);
		for (int i = 0; i < contactCollectionWorkerCaches.Length; i++)
		{
			contactCollectionWorkerCaches[i] = new ContactCollectionWorkerCache(characters.Count, pool);
		}
		if (num == 1 || characters.Count < 256)
		{
			ExpandBoundingBoxes(0, characters.Count);
			return;
		}
		int num2 = Math.Min(characters.Count, num);
		int num3 = characters.Count / num2;
		int num4 = num3 * num2;
		int num5 = characters.Count - num4;
		pool.Take<(int, int)>(num2, out boundingBoxExpansionJobs);
		int num6 = 0;
		for (int j = 0; j < num2; j++)
		{
			int item = ((j < num5) ? (num3 + 1) : num3);
			ref(int, int) reference = ref boundingBoxExpansionJobs[j];
			reference.Item1 = num6;
			reference.Item2 = item;
			num6 += reference.Item2;
		}
		boundingBoxExpansionJobIndex = -1;
		threadDispatcher.DispatchWorkers(expandBoundingBoxesWorker, boundingBoxExpansionJobs.Length, null);
		pool.Return<(int, int)>(ref boundingBoxExpansionJobs);
	}

	private void AnalyzeContactsForCharacterRegion(int start, int exclusiveEnd, int workerIndex)
	{
		ref AnalyzeContactsWorkerCache reference = ref analyzeContactsWorkerCaches[workerIndex];
		Matrix3x3 r = default;
		for (int i = start; i < exclusiveEnd; i++)
		{
			ref CharacterController reference2 = ref characters[i];
			ref BodyMemoryLocation reference3 = ref Simulation.Bodies.HandleToLocation[reference2.BodyHandle.Value];
			if (reference3.SetIndex == 0)
			{
				SupportCandidate supportCandidate = contactCollectionWorkerCaches[0].SupportCandidates[i];
				for (int j = 1; j < contactCollectionWorkerCaches.Length; j++)
				{
					ref SupportCandidate reference4 = ref contactCollectionWorkerCaches[j].SupportCandidates[i];
					if (reference4.Depth > supportCandidate.Depth)
					{
						supportCandidate = reference4;
					}
				}
				if (reference2.Supported && (!Simulation.Solver.ConstraintExists(reference2.MotionConstraintHandle) || (Simulation.Solver.HandleToConstraint[reference2.MotionConstraintHandle.Value].TypeId != 51 && Simulation.Solver.HandleToConstraint[reference2.MotionConstraintHandle.Value].TypeId != 50)))
				{
					reference2.Supported = false;
				}
				bool flag = reference2.Supported && (reference2.TryJump || supportCandidate.Depth == float.MinValue || reference2.Support.Packed != supportCandidate.Support.Packed);
				if (flag)
				{
					reference.ConstraintHandlesToRemove.AllocateUnsafely() = reference2.MotionConstraintHandle;
				}
				if (supportCandidate.Depth > float.MinValue && reference2.TryJump)
				{
					QuaternionEx.Transform(reference2.LocalUp, Simulation.Bodies.ActiveSet.DynamicsState[reference3.Index].Motion.Pose.Orientation, out var result);
					float num = Vector3.Dot(Simulation.Bodies.ActiveSet.DynamicsState[reference3.Index].Motion.Velocity.Linear, result);
					if (reference2.Support.Mobility != CollidableMobility.Static)
					{
						ref BodyMemoryLocation reference5 = ref Simulation.Bodies.HandleToLocation[reference2.Support.BodyHandle.Value];
						ref BodyVelocity velocity = ref Simulation.Bodies.ActiveSet.DynamicsState[reference5.Index].Motion.Velocity;
						Vector3 vector = Vector3.Cross(velocity.Angular, supportCandidate.OffsetFromSupport);
						float num2 = Vector3.Dot(velocity.Linear + vector, result);
						ref Jump reference6 = ref reference.Jumps.AllocateUnsafely();
						reference6.CharacterBodyIndex = reference3.Index;
						reference6.CharacterVelocityChange = result * MathF.Max(0f, reference2.JumpVelocity - (num - num2));
						if (reference2.Support.Mobility == CollidableMobility.Dynamic)
						{
							reference6.SupportBodyIndex = reference5.Index;
							reference6.SupportImpulseOffset = supportCandidate.OffsetFromSupport;
						}
						else
						{
							reference6.SupportBodyIndex = -1;
						}
					}
					else
					{
						ref Jump reference7 = ref reference.Jumps.AllocateUnsafely();
						reference7.CharacterBodyIndex = reference3.Index;
						reference7.CharacterVelocityChange = result * MathF.Max(0f, reference2.JumpVelocity - num);
						reference7.SupportBodyIndex = -1;
					}
					reference2.Supported = false;
				}
				else if (supportCandidate.Depth > float.MinValue)
				{
					r.Y = supportCandidate.Normal;
					QuaternionEx.Transform(reference2.LocalUp, Simulation.Bodies.ActiveSet.DynamicsState[reference3.Index].Motion.Pose.Orientation, out var result2);
					float num3 = Vector3.Dot(reference2.ViewDirection, r.Y);
					float num4 = Vector3.Dot(result2, r.Y);
					r.Z = result2 * (num3 / num4) - reference2.ViewDirection;
					float num5 = r.Z.LengthSquared();
					if (num5 > 1E-12f)
					{
						r.Z /= MathF.Sqrt(num5);
					}
					else
					{
						QuaternionEx.GetQuaternionBetweenNormalizedVectors(Vector3.UnitY, r.Y, out var q);
						QuaternionEx.TransformUnitZ(q, out r.Z);
					}
					r.X = Vector3.Cross(r.Y, r.Z);
					QuaternionEx.CreateFromRotationMatrix(in r, out var q2);
					if (supportCandidate.Support.Mobility != CollidableMobility.Static)
					{
						DynamicCharacterMotionConstraint description = new DynamicCharacterMotionConstraint
						{
							MaximumHorizontalForce = reference2.MaximumHorizontalForce,
							MaximumVerticalForce = reference2.MaximumVerticalForce,
							OffsetFromCharacterToSupportPoint = supportCandidate.OffsetFromCharacter,
							OffsetFromSupportToSupportPoint = supportCandidate.OffsetFromSupport,
							SurfaceBasis = q2,
							TargetVelocity = reference2.TargetVelocity,
							Depth = supportCandidate.Depth
						};
						if (reference2.Supported && !flag)
						{
							Simulation.Solver.ApplyDescriptionWithoutWaking(reference2.MotionConstraintHandle, in description);
						}
						else
						{
							ref PendingDynamicConstraint reference8 = ref reference.DynamicConstraintsToAdd.AllocateUnsafely();
							reference8.Description = description;
							reference8.CharacterIndex = i;
						}
					}
					else
					{
						StaticCharacterMotionConstraint description2 = new StaticCharacterMotionConstraint
						{
							MaximumHorizontalForce = reference2.MaximumHorizontalForce,
							MaximumVerticalForce = reference2.MaximumVerticalForce,
							OffsetFromCharacterToSupportPoint = supportCandidate.OffsetFromCharacter,
							SurfaceBasis = q2,
							TargetVelocity = reference2.TargetVelocity,
							Depth = supportCandidate.Depth
						};
						if (reference2.Supported && !flag)
						{
							Simulation.Solver.ApplyDescriptionWithoutWaking(reference2.MotionConstraintHandle, in description2);
						}
						else
						{
							ref PendingStaticConstraint reference9 = ref reference.StaticConstraintsToAdd.AllocateUnsafely();
							reference9.Description = description2;
							reference9.CharacterIndex = i;
						}
					}
					reference2.Supported = true;
					reference2.Support = supportCandidate.Support;
				}
				else
				{
					reference2.Supported = false;
				}
			}
			reference2.TryJump = false;
		}
	}

	private void AnalyzeContactsWorker(int workerIndex)
	{
		int index;
		while ((index = Interlocked.Increment(ref analysisJobIndex)) < analysisJobCount)
		{
			ref AnalyzeContactsJob reference = ref jobs[index];
			AnalyzeContactsForCharacterRegion(reference.Start, reference.ExclusiveEnd, workerIndex);
		}
	}

	private unsafe void AnalyzeContacts(float dt, IThreadDispatcher threadDispatcher)
	{
		if (threadDispatcher == null)
		{
			pool.Take(1, out analyzeContactsWorkerCaches);
			analyzeContactsWorkerCaches[0] = new AnalyzeContactsWorkerCache(characters.Count, pool);
			AnalyzeContactsForCharacterRegion(0, characters.Count, 0);
		}
		else
		{
			analysisJobCount = Math.Min(characters.Count, threadDispatcher.ThreadCount * 4);
			if (analysisJobCount > 0)
			{
				pool.Take(threadDispatcher.ThreadCount, out analyzeContactsWorkerCaches);
				pool.Take(analysisJobCount, out jobs);
				for (int i = 0; i < threadDispatcher.ThreadCount; i++)
				{
					analyzeContactsWorkerCaches[i] = new AnalyzeContactsWorkerCache(characters.Count, pool);
				}
				int num = characters.Count / analysisJobCount;
				int num2 = characters.Count - num * analysisJobCount;
				int start = 0;
				for (int j = 0; j < analysisJobCount; j++)
				{
					ref AnalyzeContactsJob reference = ref jobs[j];
					reference.Start = start;
					reference.ExclusiveEnd = reference.Start + ((j < num2) ? (num + 1) : num);
					start = reference.ExclusiveEnd;
				}
				analysisJobIndex = -1;
				threadDispatcher.DispatchWorkers(analyzeContactsWorker, analysisJobCount, null);
				pool.Return(ref jobs);
			}
		}
		for (int k = 0; k < contactCollectionWorkerCaches.Length; k++)
		{
			contactCollectionWorkerCaches[k].Dispose(pool);
		}
		pool.Return(ref contactCollectionWorkerCaches);
		if (!analyzeContactsWorkerCaches.Allocated)
		{
			return;
		}
		for (int l = 0; l < analyzeContactsWorkerCaches.Length; l++)
		{
			ref AnalyzeContactsWorkerCache reference2 = ref analyzeContactsWorkerCaches[l];
			for (int m = 0; m < reference2.ConstraintHandlesToRemove.Count; m++)
			{
				Simulation.Solver.Remove(reference2.ConstraintHandlesToRemove[m]);
			}
		}
		for (int n = 0; n < analyzeContactsWorkerCaches.Length; n++)
		{
			ref AnalyzeContactsWorkerCache reference3 = ref analyzeContactsWorkerCaches[n];
			for (int num3 = 0; num3 < reference3.StaticConstraintsToAdd.Count; num3++)
			{
				ref PendingStaticConstraint reference4 = ref reference3.StaticConstraintsToAdd[num3];
				ref CharacterController reference5 = ref characters[reference4.CharacterIndex];
				reference5.MotionConstraintHandle = Simulation.Solver.Add(reference5.BodyHandle, in reference4.Description);
			}
			for (int num4 = 0; num4 < reference3.DynamicConstraintsToAdd.Count; num4++)
			{
				ref PendingDynamicConstraint reference6 = ref reference3.DynamicConstraintsToAdd[num4];
				ref CharacterController reference7 = ref characters[reference6.CharacterIndex];
				reference7.MotionConstraintHandle = Simulation.Solver.Add(reference7.BodyHandle, reference7.Support.BodyHandle, in reference6.Description);
			}
			ref BodySet activeSet = ref Simulation.Bodies.ActiveSet;
			for (int num5 = 0; num5 < reference3.Jumps.Count; num5++)
			{
				ref Jump reference8 = ref reference3.Jumps[num5];
				activeSet.DynamicsState[reference8.CharacterBodyIndex].Motion.Velocity.Linear += reference8.CharacterVelocityChange;
				if (reference8.SupportBodyIndex >= 0)
				{
					BodyReference.ApplyImpulse(in Simulation.Bodies.ActiveSet, reference8.SupportBodyIndex, reference8.CharacterVelocityChange / (0f - activeSet.DynamicsState[reference8.CharacterBodyIndex].Inertia.Local.InverseMass), reference8.SupportImpulseOffset);
				}
			}
			reference3.Dispose(pool);
		}
		pool.Return(ref analyzeContactsWorkerCaches);
	}

	public void EnsureCapacity(int characterCapacity, int bodyHandleCapacity)
	{
		characters.EnsureCapacity(characterCapacity, pool);
		if (bodyHandleToCharacterIndex.Length < bodyHandleCapacity)
		{
			ResizeBodyHandleCapacity(bodyHandleCapacity);
		}
	}

	public void Resize(int characterCapacity, int bodyHandleCapacity)
	{
		int num = -1;
		for (int num2 = bodyHandleToCharacterIndex.Length - 1; num2 >= 0; num2--)
		{
			if (bodyHandleToCharacterIndex[num2] != -1)
			{
				num = num2;
				break;
			}
		}
		int capacityForCount = BufferPool.GetCapacityForCount<int>(Math.Max(num + 1, bodyHandleCapacity));
		if (capacityForCount != bodyHandleToCharacterIndex.Length)
		{
			ResizeBodyHandleCapacity(capacityForCount);
		}
		int capacityForCount2 = BufferPool.GetCapacityForCount<int>(Math.Max(characters.Count, characterCapacity));
		if (capacityForCount2 != characters.Span.Length)
		{
			characters.Resize(capacityForCount2, pool);
		}
	}

	public void Dispose()
	{
		if (!disposed)
		{
			disposed = true;
			Simulation.Timestepper.BeforeCollisionDetection -= PrepareForContacts;
			Simulation.Timestepper.CollisionsDetected -= AnalyzeContacts;
			characters.Dispose(pool);
			pool.Return(ref bodyHandleToCharacterIndex);
		}
	}
}
