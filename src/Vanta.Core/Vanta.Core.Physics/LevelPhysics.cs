using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using BepuPhysics;
using BepuPhysics.Collidables;
using BepuPhysics.CollisionDetection;
using BepuPhysics.Constraints;
using BepuPhysics.Trees;
using BepuUtilities;
using BepuUtilities.Memory;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Physics.Characters;
using Vanta.Core.Physics.Collidables;
using Vanta.Core.Physics.Constraints;

namespace Vanta.Core.Physics;

public class LevelPhysics
{
	private struct NarrowPhaseCallbacks(LevelPhysics physics) : INarrowPhaseCallbacks
	{
		public LevelPhysics Physics = physics;

		public CharacterControllers Characters = physics.Characters;

		public CollidableProperty<PhysicsBodyProperties> Properties = physics.Properties;

		public void Initialize(Simulation simulation)
		{
		}

		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool AllowContactGeneration(int workerIndex, CollidableReference a, CollidableReference b, ref float speculativeMargin)
		{
			if (b.Mobility != CollidableMobility.Static)
			{
				return PhysicsCollisionFilter.AllowCollision(in Properties[a.BodyHandle].Filter, in Properties[b.BodyHandle].Filter);
			}
			if (a.Mobility != CollidableMobility.Dynamic)
			{
				return b.Mobility == CollidableMobility.Dynamic;
			}
			return true;
		}

		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool AllowContactGeneration(int workerIndex, CollidablePair pair, int childIndexA, int childIndexB)
		{
			return true;
		}

		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool ConfigureContactManifold<TManifold>(int workerIndex, CollidablePair pair, ref TManifold manifold, out PairMaterialProperties pairMaterial) where TManifold : unmanaged, IContactManifold<TManifold>
		{
			ref PhysicsBodyProperties reference = ref Properties[pair.A.BodyHandle];
			if (pair.B.Mobility != CollidableMobility.Static)
			{
				ref PhysicsBodyProperties reference2 = ref Properties[pair.B.BodyHandle];
				pairMaterial.FrictionCoefficient = (reference.Friction + reference2.Friction) * 0.5f;
				pairMaterial.MaximumRecoveryVelocity = (reference.MaxRecoveryVelocity + reference2.MaxRecoveryVelocity) * 0.5f;
				pairMaterial.SpringSettings = new SpringSettings((reference.SpringFrequency + reference2.SpringFrequency) * 0.5f, (reference.SpringDampingRatio + reference2.SpringDampingRatio) * 0.5f);
			}
			else
			{
				pairMaterial.FrictionCoefficient = reference.Friction;
				pairMaterial.MaximumRecoveryVelocity = reference.MaxRecoveryVelocity;
				pairMaterial.SpringSettings = new SpringSettings(reference.SpringFrequency, reference.SpringDampingRatio);
			}
			Characters.TryReportContacts(in pair, ref manifold, workerIndex, ref pairMaterial);
			return true;
		}

		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool ConfigureContactManifold(int workerIndex, CollidablePair pair, int childIndexA, int childIndexB, ref ConvexContactManifold manifold)
		{
			return true;
		}

		public void Dispose()
		{
		}
	}

	private struct PoseIntegratorCallbacks : IPoseIntegratorCallbacks
	{
		public LevelPhysics Physics;

		public CollidableProperty<PhysicsBodyProperties> Properties;

		private Vector3Wide gravityDt;

		public AngularIntegrationMode AngularIntegrationMode => AngularIntegrationMode.ConserveMomentum;

		public bool AllowSubstepsForUnconstrainedBodies => false;

		public bool IntegrateVelocityForKinematics => false;

		public PoseIntegratorCallbacks(LevelPhysics physics)
		{
			this = default;
			Physics = physics;
			Properties = physics.Properties;
		}

		public void Initialize(Simulation simulation)
		{
		}

		public void PrepareForIntegration(float dt)
		{
			if (!Gravity.GetBool())
			{
				gravityDt = Vector3Wide.Broadcast(Vector3.Zero);
			}
			else
			{
				gravityDt = Vector3Wide.Broadcast(Physics.GravityVec * dt);
			}
		}

		public void IntegrateVelocity(Vector<int> bodyIndices, Vector3Wide position, QuaternionWide orientation, BodyInertiaWide localInertia, Vector<int> integrationMask, int workerIndex, Vector<float> dt, ref BodyVelocityWide velocity)
		{
			velocity.Linear += gravityDt;
		}
	}

	public class SimpleInterpolator
	{
		public Dictionary<int, RigidPose> PrevPoses = new Dictionary<int, RigidPose>();

		public List<RigidPose> CurPoses = new List<RigidPose>();

		public float Weight;

		public void CapturePoses(Simulation s)
		{
			BodySet activeSet = s.Bodies.ActiveSet;
			PrevPoses.Clear();
			for (int i = 0; i < activeSet.Count; i++)
			{
				PrevPoses[activeSet.IndexToHandle[i].Value] = activeSet.DynamicsState[i].Motion.Pose;
			}
			_ = PrevPoses.Count;
			_ = activeSet.Count;
		}

		public void Interpolate(Simulation s, float weight)
		{
			Weight = Math.Max(Math.Min(weight, 1f), 0f);
			BodySet activeSet = s.Bodies.ActiveSet;
			CurPoses.Clear();
			_ = PrevPoses.Count;
			_ = activeSet.Count;
			for (int i = 0; i < activeSet.Count; i++)
			{
				RigidPose pose = activeSet.DynamicsState[i].Motion.Pose;
				int value = activeSet.IndexToHandle[i].Value;
				if (!PrevPoses.TryGetValue(value, out var value2))
				{
					value2 = pose;
				}
				Vector3 position = Vector3.Lerp(value2.Position, pose.Position, weight);
				Quaternion orientation = Quaternion.Normalize(Quaternion.Slerp(value2.Orientation, pose.Orientation, weight));
				CurPoses.Add(new RigidPose(position, orientation));
			}
		}
	}

	public class DelayLoadSet<T> where T : unmanaged, IShape, IDisposableShape
	{
		public LevelPhysics Physics;

		public Dictionary<Collider, (T, bool)> Loaded = new Dictionary<Collider, (T, bool)>();

		public List<T> Unloaded = new List<T>();

		public object LoadedSyncRoot = new object();

		public DelayLoadSet(LevelPhysics p)
		{
			Physics = p;
		}

		public void SetLoaded(Collider c, T shape, bool shapeValid)
		{
			lock (LoadedSyncRoot)
			{
				Loaded[c] = (shape, shapeValid);
			}
		}

		public void AddLoadedToSimulation()
		{
			lock (LoadedSyncRoot)
			{
				if (Loaded.Count <= 0)
				{
					return;
				}
				foreach (KeyValuePair<Collider, (T, bool)> item in Loaded)
				{
					(T, bool) value = item.Value;
					PhysicsCacheItem value2 = default;
					if (value.Item2)
					{
						value2.Shape = Physics.Simulation.Shapes.Add(in value.Item1);
					}
					else
					{
						value2.Shape = default;
					}
					Physics.ColliderCache[item.Key] = value2;
				}
				Loaded.Clear();
			}
		}

		public void Unload(Collider c, TypedIndex shapeid)
		{
			if (shapeid.Exists)
			{
				T shape = Physics.Simulation.Shapes.GetShape<T>(shapeid.Index);
				Unloaded.Add(shape);
			}
		}

		public void DisposeUnloaded()
		{
			if (Unloaded.Count > 0)
			{
				T[] arr = Unloaded.ToArray();
				Unloaded.Clear();
				DisposeUnloadedTask(arr);
			}
		}

		private void DisposeUnloadedTask(T[] arr)
		{
			Task.Run(() =>
			{
				lock (Physics.DelayLoadBufferPoolSyncRoot)
				{
					for (int i = 0; i < arr.Length; i++)
					{
						arr[i].Dispose(Physics.DelayLoadBufferPool);
					}
				}
			});
		}
	}

	public struct SimpleRayHitHandler : IRayHitHandler
	{
		public int IgnoreStaticHandle = -1;

		public int IgnoreDynamicHandle = -1;

		public int IgnoreKinematicHandle = -1;

		public bool IgnoreDynamicFlag = false;

		public PhysicsObjectConfig[] IgnoreObjects = null;

		public bool Hit = false;

		public float HitT = float.MaxValue;

		public Vector3 HitNormal = default;

		public CollidableReference HitCollidable = default;

		public int HitChildIndex = -1;

		public SimpleRayHitHandler()
		{
		}

		public void SetIgnoreConfig(ref PhysicsObjectConfig ignoreConfig)
		{
			if (ignoreConfig.Type == PhysicsObjectType.Static)
			{
				IgnoreStaticHandle = ignoreConfig.Handle;
			}
			else if (ignoreConfig.Type == PhysicsObjectType.Dynamic)
			{
				IgnoreDynamicHandle = ignoreConfig.Handle;
			}
			else
			{
				IgnoreKinematicHandle = ignoreConfig.Handle;
			}
			IgnoreObjects = ignoreConfig.Children;
		}

		public bool AllowTest(CollidableReference collidable)
		{
			if (collidable.Mobility == CollidableMobility.Static)
			{
				if (collidable.RawHandleValue == IgnoreStaticHandle)
				{
					return false;
				}
			}
			else if (collidable.Mobility == CollidableMobility.Dynamic)
			{
				if (IgnoreDynamicFlag)
				{
					return false;
				}
				if (collidable.RawHandleValue == IgnoreDynamicHandle)
				{
					return false;
				}
			}
			else if (collidable.RawHandleValue == IgnoreKinematicHandle)
			{
				return false;
			}
			if (IgnoreObjects != null)
			{
				PhysicsObjectType physicsObjectType = ((collidable.Mobility != CollidableMobility.Static) ? ((collidable.Mobility == CollidableMobility.Dynamic) ? PhysicsObjectType.Dynamic : PhysicsObjectType.Kinematic) : PhysicsObjectType.Static);
				for (int i = 0; i < IgnoreObjects.Length; i++)
				{
					ref PhysicsObjectConfig reference = ref IgnoreObjects[i];
					if (reference.Type == physicsObjectType && reference.Handle == collidable.RawHandleValue)
					{
						return false;
					}
				}
			}
			return true;
		}

		public bool AllowTest(CollidableReference collidable, int childIndex)
		{
			return true;
		}

		public void OnRayHit(in RayData ray, ref float maximumT, float t, Vector3 normal, CollidableReference collidable, int childIndex)
		{
			if (!(t > HitT))
			{
				maximumT = ((t < maximumT) ? t : maximumT);
				Hit = true;
				HitT = t;
				HitNormal = normal;
				HitCollidable = collidable;
				HitChildIndex = childIndex;
			}
		}

		void IRayHitHandler.OnRayHit(in RayData ray, ref float maximumT, float t, Vector3 normal, CollidableReference collidable, int childIndex)
		{
			OnRayHit(in ray, ref maximumT, t, normal, collidable, childIndex);
		}
	}

	public struct RaycastResult
	{
		public bool Hit;

		public float HitT;

		public Vector3 HitNormal;

		public Vector3 HitPosition;

		public Entity HitEntity;
	}

	[StructLayout(LayoutKind.Sequential, Size = 1)]
	public struct StaticsShouldntAwakenAnything : IStaticChangeAwakeningFilter
	{
		public bool AllowAwakening => false;

		public bool ShouldAwaken(BodyReference body)
		{
			return !body.Kinematic;
		}
	}

	public Level Level;

	public Vector3 GravityVec = new Vector3(0f, 0f, -9.8f);

	public Simulation Simulation;

	private BufferPool BufferPool;

	private ThreadDispatcher ThreadDispatcher;

	private float TimeAccumulator;

	private SimpleInterpolator Interpolator = new SimpleInterpolator();

	private object CommandsSyncRoot = new object();

	private List<PhysicsCommand> Commands = new List<PhysicsCommand>();

	private List<PhysicsCommand> CommandsProc = new List<PhysicsCommand>();

	private Dictionary<Entity, PhysicsObjectConfig> Entities = new Dictionary<Entity, PhysicsObjectConfig>();

	private Dictionary<int, PhysicsObjectRef> DynamicObjects = new Dictionary<int, PhysicsObjectRef>();

	private Dictionary<int, PhysicsObjectRef> KinematicObjects = new Dictionary<int, PhysicsObjectRef>();

	private Dictionary<int, PhysicsObjectRef> StaticKinematics = new Dictionary<int, PhysicsObjectRef>();

	private Dictionary<int, Constraint> DynamicConstraints = new Dictionary<int, Constraint>();

	private HashSet<Entity> SkeletonEntities = new HashSet<Entity>();

	private Dictionary<Collider, PhysicsCacheItem> ColliderCache = new Dictionary<Collider, PhysicsCacheItem>();

	private Dictionary<Collider, PhysicsCacheItem[]> CompoundCache = new Dictionary<Collider, PhysicsCacheItem[]>();

	private int ActiveCountValue;

	private CollidableProperty<PhysicsBodyProperties> Properties;

	public CharacterControllers Characters;

	private BufferPool DelayLoadBufferPool;

	private object DelayLoadBufferPoolSyncRoot = new object();

	private long DelayLoadTaskCount;

	private Dictionary<Entity, Collider> DelayLoadEntities = new Dictionary<Entity, Collider>();

	private HashSet<Collider> DelayLoadColliders = new HashSet<Collider>();

	private DelayLoadSet<BepuPhysics.Collidables.Mesh> DelayLoadMeshes;

	private DelayLoadSet<BoxSet> DelayLoadBoxSets;

	private DelayLoadSet<SphereSet> DelayLoadSphereSets;

	private DelayLoadSet<CapsuleSet> DelayLoadCapsuleSets;

	private DelayLoadSet<CylinderSet> DelayLoadCylinderSets;

	private Dictionary<Entity, Collider> DelayLoadCancelEntities = new Dictionary<Entity, Collider>();

	private List<Entity> DelayLoadTemp = new List<Entity>();

	public static Setting StepRate = Settings.Register("Physics.StepRate", SettingType.Float, 60f);

	public static Setting TimeWarp = Settings.Register("Physics.TimeWarp", SettingType.Float, 1f);

	public static Setting MaxSteps = Settings.Register("Physics.MaxSteps", SettingType.Float, 5f);

	public static Setting Running = Settings.Register("Physics.Running", SettingType.Bool, true);

	public static Setting Gravity = Settings.Register("Physics.Gravity", SettingType.Bool, true);

	public Statistic UpdateTimeStat = Statistics.Register("Physics.UpdateTime", StatisticType.Timer);

	public Statistic EntityCountStat = Statistics.Register("Physics.EntityCount", StatisticType.Counter);

	public Statistic ActiveCountStat = Statistics.Register("Physics.ActiveCount", StatisticType.Counter);

	public Statistic SkeletonCountStat = Statistics.Register("Physics.SkeletonCount", StatisticType.Counter);

	public Statistic ColliderCountStat = Statistics.Register("Physics.ColliderCount", StatisticType.Counter);

	public Statistic DelayLoadCountStat = Statistics.Register("Physics.DelayLoadCount", StatisticType.Counter);

	public LevelPhysics(Level level)
	{
		Level = level;
		BufferPool = new BufferPool();
		DelayLoadBufferPool = new BufferPool();
		Characters = new CharacterControllers(BufferPool);
		Properties = new CollidableProperty<PhysicsBodyProperties>();
		Simulation = Simulation.Create(solveDescription: new SolveDescription(8, 4), bufferPool: BufferPool, narrowPhaseCallbacks: new NarrowPhaseCallbacks(this), poseIntegratorCallbacks: new PoseIntegratorCallbacks(this));
		Characters.Initialize(Simulation);
		Properties.Initialize(Simulation);
		DelayLoadMeshes = new DelayLoadSet<BepuPhysics.Collidables.Mesh>(this);
		DelayLoadBoxSets = new DelayLoadSet<BoxSet>(this);
		DelayLoadSphereSets = new DelayLoadSet<SphereSet>(this);
		DelayLoadCapsuleSets = new DelayLoadSet<CapsuleSet>(this);
		DelayLoadCylinderSets = new DelayLoadSet<CylinderSet>(this);
		BoxSet.RegisterTypes(Simulation);
		SphereSet.RegisterTypes(Simulation);
		CapsuleSet.RegisterTypes(Simulation);
		CylinderSet.RegisterTypes(Simulation);
		Simulation.Solver.Register<LinearAxisLookAt>();
		Simulation.Solver.Register<LinearAxisBalance>();
	}

	public void Add(Entity e)
	{
		if (e != null && e.Piece != null && e.Piece.Collider != null && !e.DisablePhysics)
		{
			SendCommand(PhysicsCommandType.AddEntity, e);
		}
	}

	public void Remove(Entity e)
	{
		if (e != null && e.Piece != null && e.Piece.Collider != null)
		{
			SendCommand(PhysicsCommandType.RemoveEntity, e);
		}
	}

	public void SendCommand(PhysicsCommandType type, object target = null, params object[] args)
	{
		lock (CommandsSyncRoot)
		{
			Commands.Add(new PhysicsCommand(type, target, args));
		}
	}

	public RaycastResult RayCast(in Ray ray, float maxDist = 20f, Entity ignoreEntity = null, bool ignoreDynamic = false)
	{
		RaycastResult result = default;
		SimpleRayHitHandler simpleRayHitHandler = new SimpleRayHitHandler();
		simpleRayHitHandler.IgnoreDynamicFlag = ignoreDynamic;
		SimpleRayHitHandler hitHandler = simpleRayHitHandler;
		if (ignoreEntity != null && Entities.TryGetValue(ignoreEntity, out var value))
		{
			hitHandler.SetIgnoreConfig(ref value);
		}
		Simulation.RayCast(ray.Position, ray.Direction, maxDist, BufferPool, ref hitHandler);
		if (hitHandler.Hit)
		{
			result.Hit = true;
			result.HitT = hitHandler.HitT;
			result.HitNormal = hitHandler.HitNormal;
			result.HitPosition = ray.Position + ray.Direction * hitHandler.HitT;
			if (hitHandler.HitCollidable.Mobility != CollidableMobility.Static && DynamicObjects.TryGetValue(hitHandler.HitCollidable.RawHandleValue, out var value2))
			{
				result.HitEntity = value2.Entity;
			}
		}
		return result;
	}

	public void Dispose()
	{
		Task.Run(() =>
		{
			int num = 0;
			while (Interlocked.Read(in DelayLoadTaskCount) != 0L && num < 100)
			{
				Thread.Sleep(100);
				num++;
			}
			Simulation?.Dispose();
			Characters?.Dispose();
			Properties?.Dispose();
			ThreadDispatcher?.Dispose();
			BufferPool?.Clear();
			DelayLoadBufferPool?.Clear();
			Simulation = null;
			BufferPool = null;
			DelayLoadBufferPool = null;
			ThreadDispatcher = null;
		});
	}

	public void Update(float elapsed)
	{
		if (Simulation == null)
		{
			return;
		}
		UpdateTimeStat.StartTimer();
		ProcessCommands();
		RunTasks();
		EntityCountStat.SetCounter(Entities.Count);
		ActiveCountStat.SetCounter(ActiveCountValue);
		ColliderCountStat.SetCounter(ColliderCache.Count);
		SkeletonCountStat.SetCounter(SkeletonEntities.Count);
		DelayLoadCountStat.SetCounter(DelayLoadEntities.Count);
		SyncKinematicObjects();
		if (Running.GetBool())
		{
			float num = 1f / StepRate.GetFloat();
			float num2 = TimeWarp.GetFloat();
			float num3 = MaxSteps.GetFloat();
			TimeAccumulator += elapsed * num2;
			if (TimeAccumulator > num * num3)
			{
				TimeAccumulator = num * num3;
			}
			while (TimeAccumulator >= num)
			{
				float num4 = TimeAccumulator - num;
				if (num4 < num)
				{
					Interpolator.CapturePoses(Simulation);
				}
				Simulation.Timestep(num, ThreadDispatcher);
				TimeAccumulator = num4;
			}
			float weight = TimeAccumulator / num;
			Interpolator.Interpolate(Simulation, weight);
			SyncDynamicObjects();
		}
		UpdateTimeStat.StopTimer();
	}

	private void ProcessCommands()
	{
		lock (CommandsSyncRoot)
		{
			CommandsProc.Clear();
			CommandsProc.AddRange(Commands);
			Commands.Clear();
		}
		for (int i = 0; i < CommandsProc.Count; i++)
		{
			PhysicsCommand physicsCommand = CommandsProc[i];
			switch (physicsCommand.Type)
			{
			case PhysicsCommandType.AddEntity:
				AddToSimulation(physicsCommand.Target as Entity);
				break;
			case PhysicsCommandType.RemoveEntity:
				RemoveFromSimulation(physicsCommand.Target as Entity);
				break;
			case PhysicsCommandType.PauseEntity:
				PauseEntitySimulation(physicsCommand.Target as Entity);
				break;
			case PhysicsCommandType.ResumeEntity:
				ResumeEntitySimulation(physicsCommand.Target as Entity);
				break;
			case PhysicsCommandType.UpdateEntity:
				UpdateEntitySimulation(physicsCommand.Target as Entity);
				break;
			case PhysicsCommandType.ResetEntity:
				ResetEntitySimulation(physicsCommand.Target as Entity);
				break;
			case PhysicsCommandType.ResetAll:
				ResetSimulation();
				break;
			}
		}
	}

	private void AddToSimulation(Entity e)
	{
		if (Entities.ContainsKey(e))
		{
			return;
		}
		Collider collider = e.Piece?.Collider;
		if (collider == null)
		{
			return;
		}
		if (NeedsDelayLoad(collider))
		{
			DelayLoadEntities[e] = collider;
			DelayLoadColliders.Add(collider);
			return;
		}
		PhysicsObjectConfig value = Add(new PhysicsObjectRef(e, collider), e.PhysicsType);
		Entities[e] = value;
		e.PhysicsHandle = value.Handle;
		if (e is Character c)
		{
			AllocateCharacter(c, value.Handle);
		}
		if (e.PhysicsType == PhysicsObjectType.Dynamic && value.Children != null && e.Skeleton != null)
		{
			SkeletonEntities.Add(e);
		}
	}

	private void RemoveFromSimulation(Entity e)
	{
		PhysicsObjectConfig value2;
		if (DelayLoadEntities.Remove(e, out var value))
		{
			DelayLoadCancelEntities[e] = value;
		}
		else if (Entities.TryGetValue(e, out value2))
		{
			Remove(in value2);
			Entities.Remove(e);
			e.PhysicsHandle = -1;
			if (e is Character c)
			{
				RemoveCharacter(c, value2.Handle);
			}
			SkeletonEntities.Remove(e);
		}
	}

	private void PauseEntitySimulation(Entity e)
	{
		if (!Entities.TryGetValue(e, out var value))
		{
			return;
		}
		int handle = value.Handle;
		if (handle >= 0)
		{
			switch (value.Type)
			{
			case PhysicsObjectType.Static:
				StaticKinematics[handle] = value.Object;
				break;
			case PhysicsObjectType.Dynamic:
				new BodyReference(new BodyHandle(handle), Simulation.Bodies).BecomeKinematic();
				DynamicObjects.Remove(handle);
				KinematicObjects[handle] = value.Object;
				break;
			}
		}
	}

	private void ResumeEntitySimulation(Entity e)
	{
		if (!Entities.TryGetValue(e, out var value))
		{
			return;
		}
		int handle = value.Handle;
		if (handle < 0)
		{
			return;
		}
		switch (value.Type)
		{
		case PhysicsObjectType.Static:
			StaticKinematics.Remove(handle);
			break;
		case PhysicsObjectType.Dynamic:
		{
			Collider collider = value.Object.Collider;
			if (collider != null)
			{
				new BodyReference(new BodyHandle(handle), Simulation.Bodies).SetLocalInertia(in collider.BodyInertia);
				KinematicObjects.Remove(handle);
				DynamicObjects[handle] = value.Object;
			}
			break;
		}
		}
	}

	private void UpdateEntitySimulation(Entity e)
	{
		if (Entities.TryGetValue(e, out var value))
		{
			UpdateObject(ref value);
			Entities[e] = value;
		}
	}

	private void ResetEntitySimulation(Entity e)
	{
		if (Entities.TryGetValue(e, out var value))
		{
			ResetObject(ref value);
		}
	}

	private void ResetSimulation()
	{
		foreach (KeyValuePair<Entity, PhysicsObjectConfig> entity in Entities)
		{
			_ = entity.Key;
			PhysicsObjectConfig config = entity.Value;
			ResetObject(ref config);
		}
	}

	private void ResetObject(ref PhysicsObjectConfig config)
	{
		if (config.Collider == null)
		{
			return;
		}
		config.Object.SyncFromPhysics(in config.InitialState);
		UpdateSimulationObjectState(in config, in config.InitialState);
		if (config.Children != null && config.Type == PhysicsObjectType.Dynamic)
		{
			for (int i = 0; i < config.Children.Length; i++)
			{
				ResetObject(ref config.Children[i]);
			}
		}
	}

	private void UpdateObject(ref PhysicsObjectConfig config)
	{
		if (config.Collider == null)
		{
			return;
		}
		config.Object.SyncToPhysics(out var state);
		UpdateSimulationObjectState(in config, in state);
		if (config.Children != null)
		{
			for (int i = 0; i < config.Children.Length; i++)
			{
				UpdateObject(ref config.Children[i]);
			}
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private void UpdateSimulationObjectState(in PhysicsObjectConfig config, in PhysicsObjectState state)
	{
		if (config.Handle < 0)
		{
			return;
		}
		switch (config.Type)
		{
		case PhysicsObjectType.Static:
		{
			StaticReference staticReference = new StaticReference(new StaticHandle(config.Handle), Simulation.Statics);
			staticReference.Pose = state.GetRigidPose();
			staticReference.UpdateBounds();
			break;
		}
		case PhysicsObjectType.Dynamic:
		case PhysicsObjectType.Kinematic:
		{
			BodyReference bodyReference = new BodyReference(new BodyHandle(config.Handle), Simulation.Bodies);
			bodyReference.Pose = state.GetRigidPose();
			bodyReference.Velocity.Linear = state.Velocity;
			bodyReference.Velocity.Angular = state.AngularVelocity;
			bodyReference.UpdateBounds();
			if (!config.Object.Entity.PhysicsStartAsleep)
			{
				bodyReference.Awake = true;
			}
			break;
		}
		}
	}

	private PhysicsObjectConfig Add(in PhysicsObjectRef o, PhysicsObjectType type, int parentHandle = -1, Collider parentCollider = null)
	{
		Collider collider = o.Collider;
		if (collider == null)
		{
			PhysicsObjectConfig result = new PhysicsObjectConfig(in o, type);
			result.Handle = -1;
			return result;
		}
		if (collider.DisablePhysics)
		{
			PhysicsObjectConfig result = new PhysicsObjectConfig(in o, type);
			result.Handle = -1;
			return result;
		}
		Entity entity = o.Entity;
		if (!ColliderCache.TryGetValue(collider, out var value))
		{
			value = CreateSimulationShape(collider);
		}
		value.RefCount++;
		ColliderCache[collider] = value;
		TypedIndex shape = value.Shape;
		o.SyncToPhysics(out var state);
		int num = -1;
		BodyVelocity velocity = new BodyVelocity(state.Velocity, state.AngularVelocity);
		PhysicsObjectConfig config = new PhysicsObjectConfig(in o, type);
		config.InitialState = state;
		if (shape.Exists)
		{
			RigidPose rigidPose = state.GetRigidPose();
			CollidableDescription collidable = new CollidableDescription(shape, collider.SpeculativeMargin, collider.Continuity);
			BodyActivityDescription activity = new BodyActivityDescription(collider.SleepThreshold, 32);
			switch (type)
			{
			case PhysicsObjectType.Static:
			{
				StaticsShouldntAwakenAnything filter = default;
				num = Simulation.Statics.Add(new StaticDescription(rigidPose, shape), ref filter).Value;
				break;
			}
			case PhysicsObjectType.Kinematic:
				num = AddBody(BodyDescription.CreateKinematic(rigidPose, velocity, collidable, activity), collider, entity, parentHandle);
				KinematicObjects[num] = o;
				break;
			case PhysicsObjectType.Dynamic:
				if (collider.BodyInertia.InverseMass == 0f)
				{
					collider.ComputeBodyInertia();
				}
				num = AddBody(BodyDescription.CreateDynamic(rigidPose, velocity, collider.BodyInertia, collidable, activity), collider, entity, parentHandle);
				DynamicObjects[num] = o;
				break;
			}
		}
		config.Handle = num;
		if (collider.PartChildren != null)
		{
			int num2 = collider.PartChildren.Length;
			PhysicsObjectConfig[] array = new PhysicsObjectConfig[num2];
			for (int i = 0; i < num2; i++)
			{
				array[i] = Add(o.GetChild(i), type, num, collider);
			}
			config.Children = array;
		}
		if (type != PhysicsObjectType.Static)
		{
			config.Constraints = AddConstraints(in config, parentHandle, parentCollider);
		}
		return config;
	}

	private void Remove(in PhysicsObjectConfig config)
	{
		if (config.Collider == null)
		{
			return;
		}
		if (config.Children != null)
		{
			for (int i = 0; i < config.Children.Length; i++)
			{
				Remove(in config.Children[i]);
			}
		}
		if (config.Handle >= 0)
		{
			switch (config.Type)
			{
			case PhysicsObjectType.Static:
			{
				StaticsShouldntAwakenAnything filter = default;
				Simulation.Statics.Remove(new StaticHandle(config.Handle), ref filter);
				break;
			}
			case PhysicsObjectType.Kinematic:
				Simulation.Bodies.Remove(new BodyHandle(config.Handle));
				KinematicObjects.Remove(config.Handle);
				break;
			case PhysicsObjectType.Dynamic:
				Simulation.Bodies.Remove(new BodyHandle(config.Handle));
				DynamicObjects.Remove(config.Handle);
				break;
			}
			if (config.Type != PhysicsObjectType.Static)
			{
				RemoveConstraints(in config);
			}
		}
		if (ColliderCache.TryGetValue(config.Collider, out var value))
		{
			value.RefCount--;
			if (value.RefCount <= 0)
			{
				ColliderCache.Remove(config.Collider);
				RemoveSimulationShape(config.Collider, in value);
			}
			else
			{
				ColliderCache[config.Collider] = value;
			}
		}
	}

	private int AddBody(in BodyDescription bd, Collider c, Entity e, int parentHandle)
	{
		BodyHandle bodyHandle = Simulation.Bodies.Add(in bd);
		int groupId = ((parentHandle >= 0) ? parentHandle : bodyHandle.Value);
		ref PhysicsBodyProperties reference = ref Properties.Allocate(bodyHandle);
		reference.Filter = new PhysicsCollisionFilter(groupId, c.FilterGroups, c.FilterTargets);
		reference.Friction = c.BodyFriction;
		reference.SpringFrequency = c.BodySpringFrequency;
		reference.SpringDampingRatio = c.BodySpringDampingRatio;
		reference.MaxRecoveryVelocity = c.BodyMaxRecoveryVelocity;
		BodyReference bodyReference = new BodyReference(bodyHandle, Simulation.Bodies);
		if (e.PhysicsStartAsleep)
		{
			bodyReference.Awake = false;
		}
		return bodyHandle.Value;
	}

	private int[] AddConstraints(in PhysicsObjectConfig config, int parentHandle, Collider parent)
	{
		Collider collider = config.Collider;
		if (collider.Constraints == null)
		{
			return null;
		}
		if (collider.Constraints.Length == 0)
		{
			return null;
		}
		int[] array = new int[collider.Constraints.Length];
		for (int i = 0; i < collider.Constraints.Length; i++)
		{
			Constraint constraint = collider.Constraints[i];
			array[i] = constraint.AddToSimulation(Simulation, in config, parentHandle, parent);
			if (constraint.IsDynamic && array[i] >= 0)
			{
				DynamicConstraints.Add(array[i], constraint);
			}
		}
		return array;
	}

	private void RemoveConstraints(in PhysicsObjectConfig config)
	{
		if (config.Constraints == null)
		{
			return;
		}
		for (int i = 0; i < config.Constraints.Length; i++)
		{
			int num = config.Constraints[i];
			if (num >= 0)
			{
				DynamicConstraints.Remove(num);
			}
		}
	}

	private PhysicsCacheItem CreateSimulationConvexHull(Collider c)
	{
		PhysicsCacheItem result = default;
		Vanta.Core.Engine.Mesh partMesh = c.PartMesh;
		if (partMesh == null)
		{
			return result;
		}
		try
		{
			int vertexCount = partMesh.VertexCount;
			HashSet<Vector3> hashSet = new HashSet<Vector3>();
			for (int i = 0; i < vertexCount; i++)
			{
				hashSet.Add(partMesh.GetVertexPosition(i).Sanitize());
			}
			if (hashSet.Count < 4)
			{
				return result;
			}
			Vector3[] array = new Vector3[hashSet.Count];
			int num = 0;
			foreach (Vector3 item in hashSet)
			{
				array[num] = item;
				num++;
			}
			_ = hashSet.Count;
			bool flag = false;
			ConvexHull hullShape;
			if (c.ConvexAutoOffset)
			{
				flag = ConvexHullHelper.CreateShape(array, BufferPool, out var center, out hullShape);
				c.CenterOfMassOffset = center;
			}
			else
			{
				flag = CreateConvexHull(array, BufferPool, out hullShape);
			}
			if (flag)
			{
				result.Shape = Simulation.Shapes.Add(in hullShape);
			}
			else
			{
				result.Shape = default;
			}
		}
		catch (Exception value)
		{
			Vanta.Core.Engine.Console.Write("LevelPhysics", $"Error creating convex hull:\n{c.FilePack?.FileInfo?.ToString() ?? c.Name}\n{value}");
		}
		return result;
	}

	private PhysicsCacheItem CreateSimulationCompound(Collider c)
	{
		PhysicsCacheItem result = default;
		int num = c.CompoundParts?.Length ?? 0;
		if (num == 0)
		{
			return result;
		}
		CompoundBuilder compoundBuilder = new CompoundBuilder(BufferPool, Simulation.Shapes, num);
		PhysicsCacheItem[] array = new PhysicsCacheItem[num];
		int num2 = 0;
		for (int i = 0; i < num; i++)
		{
			Collider collider = c.CompoundParts[i];
			if (collider != null && !collider.DisablePhysics && collider.PartInstances == null && collider.ColliderType != ColliderType.Compound)
			{
				PhysicsCacheItem physicsCacheItem = (array[i] = CreateSimulationShape(collider));
				Matrix3x4 partTransform = collider.PartTransform;
				RigidPose localPose = new RigidPose(partTransform.Translation + collider.CenterOfMassOffset, partTransform.Orientation);
				compoundBuilder.Add(physicsCacheItem.Shape, in localPose, in collider.BodyInertia.InverseInertiaTensor, collider.Mass);
				num2++;
			}
		}
		if (num2 == 0)
		{
			compoundBuilder.Dispose();
			return result;
		}
		CompoundCache[c] = array;
		compoundBuilder.BuildDynamicCompound(out var children, out var inertia, out var center);
		compoundBuilder.Dispose();
		c.CenterOfMassOffset = center;
		c.BodyInertia = inertia;
		Compound shape = new Compound(children);
		result.Shape = Simulation.Shapes.Add(in shape);
		return result;
	}

	private PhysicsCacheItem CreateSimulationShape<TShape>(in TShape shape) where TShape : unmanaged, IShape
	{
		return new PhysicsCacheItem
		{
			Shape = Simulation.Shapes.Add(in shape)
		};
	}

	private PhysicsCacheItem CreateSimulationShape(Collider c)
	{
		if (c.PartInstances != null)
		{
			return default;
		}
		Vector3 partSize = c.PartSize;
		switch (c.ColliderType)
		{
		case ColliderType.Box:
			return CreateSimulationShape<Box>(new Box(partSize.X, partSize.Y, partSize.Z));
		case ColliderType.Sphere:
			return CreateSimulationShape<Sphere>(new Sphere(partSize.X));
		case ColliderType.Capsule:
			return CreateSimulationShape<Capsule>(new Capsule(partSize.X, partSize.Y));
		case ColliderType.Cylinder:
			return CreateSimulationShape<Cylinder>(new Cylinder(partSize.X, partSize.Y));
		case ColliderType.ConvexHull:
			return CreateSimulationConvexHull(c);
		case ColliderType.Compound:
			return CreateSimulationCompound(c);
		case ColliderType.Skeleton:
			return default;
		case ColliderType.Cloth:
			return default;
		case ColliderType.Mesh:
			if (c.DisableDelayLoad)
			{
				if (CreateBepuMesh(c, out var mesh, BufferPool))
				{
					return CreateSimulationShape(in mesh);
				}
				return default;
			}
			return default;
		default:
			return default;
		}
	}

	private void RemoveSimulationShape(Collider c, in PhysicsCacheItem cacheItem)
	{
		TypedIndex shape = cacheItem.Shape;
		bool flag = false;
		if (!shape.Exists)
		{
			return;
		}
		if (c.PartInstances != null)
		{
			switch (c.ColliderType)
			{
			case ColliderType.Box:
				DelayLoadBoxSets.Unload(c, shape);
				break;
			case ColliderType.Sphere:
				DelayLoadSphereSets.Unload(c, shape);
				break;
			case ColliderType.Capsule:
				DelayLoadCapsuleSets.Unload(c, shape);
				break;
			case ColliderType.Cylinder:
				DelayLoadCylinderSets.Unload(c, shape);
				break;
			}
		}
		else
		{
			switch (c.ColliderType)
			{
			case ColliderType.Mesh:
				if (c.DisableDelayLoad)
				{
					flag = true;
				}
				else
				{
					DelayLoadMeshes.Unload(c, shape);
				}
				break;
			case ColliderType.ConvexHull:
				flag = true;
				break;
			case ColliderType.Compound:
				RemoveSimulationCompound(c, in cacheItem);
				flag = true;
				break;
			}
		}
		if (flag)
		{
			Simulation.Shapes.RemoveAndDispose(shape, BufferPool);
		}
		else
		{
			Simulation.Shapes.Remove(shape);
		}
	}

	private void RemoveSimulationCompound(Collider c, in PhysicsCacheItem cacheItem)
	{
		if (!CompoundCache.TryGetValue(c, out var value))
		{
			return;
		}
		CompoundCache.Remove(c);
		if (value == null)
		{
			return;
		}
		for (int i = 0; i < value.Length; i++)
		{
			ref PhysicsCacheItem reference = ref value[i];
			if (reference.Shape.Exists)
			{
				bool flag = false;
				int type = reference.Shape.Type;
				if (type == 5 || type == 8)
				{
					flag = true;
				}
				if (flag)
				{
					Simulation.Shapes.RemoveAndDispose(reference.Shape, BufferPool);
				}
				else
				{
					Simulation.Shapes.Remove(reference.Shape);
				}
			}
		}
	}

	private void AllocateCharacter(Character c, int handle)
	{
		if (handle >= 0)
		{
			BodyHandle bodyHandle = new BodyHandle(handle);
			ref CharacterController reference = ref Characters.AllocateCharacter(bodyHandle);
			reference.LocalUp = c.LocalUp;
			reference.CosMaximumSlope = MathF.Cos(c.MaximumSlope);
			reference.JumpVelocity = c.JumpVelocity;
			reference.MaximumVerticalForce = c.MaximumVerticalForce;
			reference.MaximumHorizontalForce = c.MaximumHorizontalForce;
			reference.MinimumSupportDepth = c.MinimumSupportDepth;
			reference.MinimumSupportContinuationDepth = c.MinimumSupportContinuationDepth;
			c.Characters = Characters;
		}
	}

	private void RemoveCharacter(Character c, int handle)
	{
		if (handle >= 0)
		{
			BodyHandle bodyHandle = new BodyHandle(handle);
			Characters.RemoveCharacterByBodyHandle(bodyHandle);
			if (c.Characters == Characters)
			{
				c.Characters = null;
			}
		}
	}

	private void SyncKinematicObjects()
	{
		foreach (KeyValuePair<int, PhysicsObjectRef> kinematicObject in KinematicObjects)
		{
			BodyReference bodyReference = new BodyReference(new BodyHandle(kinematicObject.Key), Simulation.Bodies);
			kinematicObject.Value.SyncToPhysics(out var state);
			bodyReference.Pose = state.GetRigidPose();
			bodyReference.Velocity.Linear = state.Velocity;
			bodyReference.Velocity.Angular = state.AngularVelocity;
			bodyReference.Awake = true;
			bodyReference.UpdateBounds();
		}
		foreach (KeyValuePair<int, PhysicsObjectRef> staticKinematic in StaticKinematics)
		{
			StaticReference staticReference = new StaticReference(new StaticHandle(staticKinematic.Key), Simulation.Statics);
			staticKinematic.Value.SyncToPhysics(out var state2);
			staticReference.Pose = state2.GetRigidPose();
			staticReference.UpdateBounds();
		}
		foreach (KeyValuePair<int, Constraint> dynamicConstraint in DynamicConstraints)
		{
			Constraint value = dynamicConstraint.Value;
			if (value.NeedsUpdate)
			{
				value.UpdateSimulation(Simulation, dynamicConstraint.Key);
				value.NeedsUpdate = false;
			}
		}
	}

	private void SyncDynamicObjects()
	{
		BodySet activeSet = Simulation.Bodies.ActiveSet;
		for (int i = 0; i < activeSet.Count; i++)
		{
			BodyHandle handle = activeSet.IndexToHandle[i];
			if (DynamicObjects.TryGetValue(handle.Value, out var value))
			{
				RigidPose rigidPose = Interpolator.CurPoses[i];
				BodyReference bodyReference = new BodyReference(handle, Simulation.Bodies);
				PhysicsObjectState state = new PhysicsObjectState();
				state.Position = rigidPose.Position;
				state.Orientation = rigidPose.Orientation;
				state.Velocity = bodyReference.Velocity.Linear;
				state.AngularVelocity = bodyReference.Velocity.Angular;
				value.SyncFromPhysics(in state);
			}
		}
		foreach (Entity skeletonEntity in SkeletonEntities)
		{
			Skeleton skeleton = skeletonEntity.Skeleton;
			if (skeleton == null || skeleton.Bones == null)
			{
				continue;
			}
			Quaternion orientationInv = skeletonEntity.OrientationInv;
			Vector3 position = skeletonEntity.Position;
			bool flag = false;
			for (int j = 1; j < skeleton.Bones.Length; j++)
			{
				Bone bone = skeleton.Bones[j];
				if (bone.PhysicsDriven)
				{
					Vector3 translation = orientationInv.Multiply(bone.PhysicsTranslation - position);
					Quaternion rotation = orientationInv * bone.PhysicsRotation;
					bone.AnimTransform = Matrix4x4Ext.Transformation(bone.Scale, rotation, translation);
					Matrix4x4.Invert(bone.AnimTransform, out bone.AnimTransformInv);
					bone.UpdateSkinTransform();
					flag = true;
				}
			}
			if (flag)
			{
				skeleton.UpdateBoneTransforms(updateAnimTransforms: false);
				skeletonEntity.Piece?.UpdateBounds();
				skeletonEntity.UpdateBounds();
				if (skeletonEntity.PieceLodForPhysics >= 0)
				{
					skeletonEntity.PieceLodOverride = skeletonEntity.PieceLodForPhysics;
				}
			}
		}
		ActiveCountValue = activeSet.Count;
	}

	private void RunTasks()
	{
		foreach (Collider c in DelayLoadColliders)
		{
			Interlocked.Increment(ref DelayLoadTaskCount);
			Task.Run(() =>
			{
				DoDelayLoad(c);
				Interlocked.Decrement(ref DelayLoadTaskCount);
			});
		}
		DelayLoadColliders.Clear();
		DelayLoadMeshes.AddLoadedToSimulation();
		DelayLoadBoxSets.AddLoadedToSimulation();
		DelayLoadSphereSets.AddLoadedToSimulation();
		DelayLoadCapsuleSets.AddLoadedToSimulation();
		DelayLoadCylinderSets.AddLoadedToSimulation();
		if (DelayLoadEntities.Count > 0)
		{
			foreach (KeyValuePair<Entity, Collider> delayLoadEntity in DelayLoadEntities)
			{
				if (!NeedsDelayLoad(delayLoadEntity.Value))
				{
					AddToSimulation(delayLoadEntity.Key);
					DelayLoadTemp.Add(delayLoadEntity.Key);
				}
			}
			foreach (Entity item in DelayLoadTemp)
			{
				DelayLoadEntities.Remove(item);
			}
			DelayLoadTemp.Clear();
		}
		if (DelayLoadCancelEntities.Count > 0)
		{
			foreach (KeyValuePair<Entity, Collider> delayLoadCancelEntity in DelayLoadCancelEntities)
			{
				if (!NeedsDelayLoad(delayLoadCancelEntity.Value))
				{
					TryCleanupCollider(delayLoadCancelEntity.Value);
					DelayLoadTemp.Add(delayLoadCancelEntity.Key);
				}
			}
			foreach (Entity item2 in DelayLoadTemp)
			{
				DelayLoadCancelEntities.Remove(item2);
			}
			DelayLoadTemp.Clear();
		}
		DelayLoadMeshes.DisposeUnloaded();
		DelayLoadBoxSets.DisposeUnloaded();
		DelayLoadSphereSets.DisposeUnloaded();
		DelayLoadCapsuleSets.DisposeUnloaded();
		DelayLoadCylinderSets.DisposeUnloaded();
	}

	private bool NeedsDelayLoad(Collider c)
	{
		if (ColliderCache.ContainsKey(c))
		{
			return false;
		}
		if (c.DisablePhysics)
		{
			return false;
		}
		if (c.PartChildren != null)
		{
			for (int i = 0; i < c.PartChildren.Length; i++)
			{
				if (c.PartChildren[i] is Collider c2 && NeedsDelayLoad(c2))
				{
					return true;
				}
			}
		}
		if (c.PartInstances != null)
		{
			switch (c.ColliderType)
			{
			case ColliderType.Box:
				return true;
			case ColliderType.Sphere:
				return true;
			case ColliderType.Capsule:
				return true;
			case ColliderType.Cylinder:
				return true;
			}
		}
		else if (c.ColliderType == ColliderType.Mesh)
		{
			if (c.PartMesh != null)
			{
				return !c.DisableDelayLoad;
			}
			return false;
		}
		return false;
	}

	private void DoDelayLoad(Collider c)
	{
		if (c.DisablePhysics)
		{
			return;
		}
		if (c.PartChildren != null)
		{
			for (int i = 0; i < c.PartChildren.Length; i++)
			{
				if (c.PartChildren[i] is Collider c2)
				{
					DoDelayLoad(c2);
				}
			}
		}
		bool flag = false;
		if (c.PartInstances != null)
		{
			switch (c.ColliderType)
			{
			case ColliderType.Box:
			{
				flag = CreateBoxSet(c, out var boxset);
				DelayLoadBoxSets.SetLoaded(c, boxset, flag);
				break;
			}
			case ColliderType.Sphere:
			{
				flag = CreateSphereSet(c, out var sphereset);
				DelayLoadSphereSets.SetLoaded(c, sphereset, flag);
				break;
			}
			case ColliderType.Capsule:
			{
				flag = CreateCapsuleSet(c, out var capsuleset);
				DelayLoadCapsuleSets.SetLoaded(c, capsuleset, flag);
				break;
			}
			case ColliderType.Cylinder:
			{
				flag = CreateCylinderSet(c, out var cylinderset);
				DelayLoadCylinderSets.SetLoaded(c, cylinderset, flag);
				break;
			}
			case ColliderType.Capsule2:
				break;
			}
		}
		else if (c.ColliderType == ColliderType.Mesh && c.PartMesh != null)
		{
			flag = CreateBepuMesh(c, out var mesh);
			DelayLoadMeshes.SetLoaded(c, mesh, flag);
		}
	}

	private void TryCleanupCollider(Collider c)
	{
		if (c == null)
		{
			return;
		}
		if (c.PartChildren != null)
		{
			for (int i = 0; i < c.PartChildren.Length; i++)
			{
				TryCleanupCollider(c.PartChildren[i] as Collider);
			}
		}
		if (ColliderCache.TryGetValue(c, out var value) && value.RefCount <= 0)
		{
			ColliderCache.Remove(c);
			RemoveSimulationShape(c, in value);
		}
	}

	private bool CreateBepuMesh(Collider c, out BepuPhysics.Collidables.Mesh mesh, BufferPool pool = null)
	{
		Vanta.Core.Engine.Mesh partMesh = c.PartMesh;
		ushort[] indices = partMesh.Indices;
		Vector3 scale = c.Scale;
		int num = indices.Length / 3;
		if (num < 1)
		{
			mesh = default;
			return false;
		}
		Buffer<Triangle> buffer;
		if (pool != null)
		{
			pool.Take(num, out buffer);
		}
		else
		{
			lock (DelayLoadBufferPoolSyncRoot)
			{
				DelayLoadBufferPool.Take(num, out buffer);
			}
		}
		for (int i = 0; i < num; i++)
		{
			ref Triangle reference = ref buffer[i];
			int num2 = i * 3;
			reference.A = partMesh.GetVertexPosition(indices[num2]).Sanitize();
			reference.B = partMesh.GetVertexPosition(indices[num2 + 2]).Sanitize();
			reference.C = partMesh.GetVertexPosition(indices[num2 + 1]).Sanitize();
		}
		if (pool != null)
		{
			mesh = new BepuPhysics.Collidables.Mesh(buffer, scale, pool);
		}
		else
		{
			lock (DelayLoadBufferPoolSyncRoot)
			{
				mesh = new BepuPhysics.Collidables.Mesh(buffer, scale, DelayLoadBufferPool);
			}
		}
		return true;
	}

	private bool CreateBoxSet(Collider c, out BoxSet boxset)
	{
		ModelBatchInstance[] partInstances = c.PartInstances;
		int num = partInstances.Length;
		if (num < 1)
		{
			boxset = default;
			return false;
		}
		Buffer<BoxSetChild> buffer;
		lock (DelayLoadBufferPoolSyncRoot)
		{
			DelayLoadBufferPool.Take(num, out buffer);
		}
		for (int i = 0; i < num; i++)
		{
			ref ModelBatchInstance reference = ref partInstances[i];
			ref BoxSetChild reference2 = ref buffer[i];
			reference.GetTransform(out var pos, out var ori, out var _);
			float width = MathF.Max(FloatUtil.Sanitize(reference.ParamX), 1E-05f);
			float height = MathF.Max(FloatUtil.Sanitize(reference.ParamY), 1E-05f);
			float length = MathF.Max(FloatUtil.Sanitize(reference.ParamZ), 1E-05f);
			reference2.Shape = new Box(width, height, length);
			reference2.LocalPose = new RigidPose(pos.Sanitize(), ori.NormalizeSafe());
		}
		lock (DelayLoadBufferPoolSyncRoot)
		{
			boxset = new BoxSet(buffer, DelayLoadBufferPool);
		}
		return true;
	}

	private bool CreateSphereSet(Collider c, out SphereSet sphereset)
	{
		ModelBatchInstance[] partInstances = c.PartInstances;
		int num = partInstances.Length;
		if (num < 1)
		{
			sphereset = default;
			return false;
		}
		Buffer<SphereSetChild> buffer;
		lock (DelayLoadBufferPoolSyncRoot)
		{
			DelayLoadBufferPool.Take(num, out buffer);
		}
		for (int i = 0; i < num; i++)
		{
			ref ModelBatchInstance reference = ref partInstances[i];
			ref SphereSetChild reference2 = ref buffer[i];
			reference.GetTransform(out var pos, out var ori, out var _);
			float radius = MathF.Max(FloatUtil.Sanitize(reference.ParamX), 1E-05f);
			reference2.Shape = new Sphere(radius);
			reference2.LocalPose = new RigidPose(pos.Sanitize(), ori.NormalizeSafe());
		}
		lock (DelayLoadBufferPoolSyncRoot)
		{
			sphereset = new SphereSet(buffer, DelayLoadBufferPool);
		}
		return true;
	}

	private bool CreateCapsuleSet(Collider c, out CapsuleSet capsuleset)
	{
		ModelBatchInstance[] partInstances = c.PartInstances;
		int num = partInstances.Length;
		if (num < 1)
		{
			capsuleset = default;
			return false;
		}
		Buffer<CapsuleSetChild> buffer;
		lock (DelayLoadBufferPoolSyncRoot)
		{
			DelayLoadBufferPool.Take(num, out buffer);
		}
		for (int i = 0; i < num; i++)
		{
			ref ModelBatchInstance reference = ref partInstances[i];
			ref CapsuleSetChild reference2 = ref buffer[i];
			Matrix4x4 transform = reference.GetTransform();
			transform.Decompose(out var _, out var rotation, out var translation);
			float radius = MathF.Max(FloatUtil.Sanitize(reference.ParamX), 1E-05f);
			float num2 = FloatUtil.Sanitize(reference.ParamY);
			translation += transform.Row2().XYZ() * (num2 * 0.5f);
			reference2.Shape = new Capsule(radius, num2);
			reference2.LocalPose = new RigidPose(translation.Sanitize(), rotation.NormalizeSafe());
		}
		lock (DelayLoadBufferPoolSyncRoot)
		{
			capsuleset = new CapsuleSet(buffer, DelayLoadBufferPool);
		}
		return true;
	}

	private bool CreateCylinderSet(Collider c, out CylinderSet cylinderset)
	{
		ModelBatchInstance[] partInstances = c.PartInstances;
		int num = partInstances.Length;
		if (num < 1)
		{
			cylinderset = default;
			return false;
		}
		Buffer<CylinderSetChild> buffer;
		lock (DelayLoadBufferPoolSyncRoot)
		{
			DelayLoadBufferPool.Take(num, out buffer);
		}
		for (int i = 0; i < num; i++)
		{
			ref ModelBatchInstance reference = ref partInstances[i];
			ref CylinderSetChild reference2 = ref buffer[i];
			Matrix4x4 transform = reference.GetTransform();
			transform.Decompose(out var _, out var rotation, out var translation);
			float radius = MathF.Max(FloatUtil.Sanitize(reference.ParamX), 1E-05f);
			float num2 = FloatUtil.Sanitize(reference.ParamY);
			translation += transform.Row2().XYZ() * (num2 * 0.5f);
			reference2.Shape = new Cylinder(radius, num2);
			reference2.LocalPose = new RigidPose(translation.Sanitize(), rotation.NormalizeSafe());
		}
		lock (DelayLoadBufferPoolSyncRoot)
		{
			cylinderset = new CylinderSet(buffer, DelayLoadBufferPool);
		}
		return true;
	}

	private bool CreateConvexHull(Span<Vector3> points, BufferPool pool, out ConvexHull hullShape)
	{
		hullShape = default;
		if (points.Length < 3)
		{
			return false;
		}
		ConvexHullHelper.ComputeHull(points, pool, out var hullData);
		if (hullData.FaceStartIndices.Length == 2)
		{
			return false;
		}
		int bundleCount = BundleIndexing.GetBundleCount(hullData.OriginalVertexMapping.Length);
		pool.Take(bundleCount, out hullShape.Points);
		int num = hullData.OriginalVertexMapping.Length - 1;
		for (int i = 0; i < hullShape.Points.Length; i++)
		{
			ref Vector3Wide target = ref hullShape.Points[i];
			for (int j = 0; j < Vector<float>.Count; j++)
			{
				int num2 = (i << BundleIndexing.VectorShift) + j;
				if (num2 > num)
				{
					num2 = num;
				}
				Vector3Wide.WriteSlot(points[hullData.OriginalVertexMapping[num2]], j, ref target);
			}
		}
		pool.Take(hullData.FaceStartIndices.Length, out hullShape.FaceToVertexIndicesStart);
		hullData.FaceStartIndices.CopyTo(0, in hullShape.FaceToVertexIndicesStart, 0, hullShape.FaceToVertexIndicesStart.Length);
		pool.Take(hullData.FaceVertexIndices.Length, out hullShape.FaceVertexIndices);
		for (int k = 0; k < hullShape.FaceVertexIndices.Length; k++)
		{
			BundleIndexing.GetBundleIndices(hullData.FaceVertexIndices[k], out var bundleIndex, out var indexInBundle);
			ref HullVertexIndex reference = ref hullShape.FaceVertexIndices[k];
			reference.BundleIndex = (ushort)bundleIndex;
			reference.InnerIndex = (ushort)indexInBundle;
		}
		int bundleCount2 = BundleIndexing.GetBundleCount(hullShape.FaceToVertexIndicesStart.Length);
		pool.Take(bundleCount2, out hullShape.BoundingPlanes);
		for (int l = 0; l < hullShape.FaceToVertexIndicesStart.Length; l++)
		{
			hullShape.GetVertexIndicesForFace(l, out var faceVertexIndices);
			Vector3 vector = default;
			hullShape.GetPoint(faceVertexIndices[0], out var point);
			hullShape.GetPoint(faceVertexIndices[1], out var point2);
			Vector3 vector2 = point2 - point;
			for (int m = 2; m < faceVertexIndices.Length; m++)
			{
				hullShape.GetPoint(faceVertexIndices[m], out point2);
				Vector3 vector3 = point2 - point;
				vector += Vector3.Cross(vector2, vector3);
				vector2 = vector3;
			}
			float num3 = vector.Length();
			vector /= num3;
			BundleIndexing.GetBundleIndices(l, out var bundleIndex2, out var indexInBundle2);
			ref HullBoundingPlanes offsetInstance = ref GatherScatter.GetOffsetInstance(ref hullShape.BoundingPlanes[bundleIndex2], indexInBundle2);
			Vector3Wide.WriteFirst(vector, ref offsetInstance.Normal);
			GatherScatter.GetFirst(ref offsetInstance.Offset) = Vector3.Dot(point, vector);
		}
		int num4 = hullShape.BoundingPlanes.Length * Vector<float>.Count;
		for (int n = hullShape.FaceToVertexIndicesStart.Length; n < num4; n++)
		{
			BundleIndexing.GetBundleIndices(n, out var bundleIndex3, out var indexInBundle3);
			ref HullBoundingPlanes offsetInstance2 = ref GatherScatter.GetOffsetInstance(ref hullShape.BoundingPlanes[bundleIndex3], indexInBundle3);
			Vector3Wide.WriteFirst(default, ref offsetInstance2.Normal);
			GatherScatter.GetFirst(ref offsetInstance2.Offset) = float.MinValue;
		}
		return true;
	}
}
