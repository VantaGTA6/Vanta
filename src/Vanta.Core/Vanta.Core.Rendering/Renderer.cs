using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Threading;
using Vanta.Core.Engine;
using Vanta.Core.Rendering.DirectX;
using Vanta.Core.Shaders;
using SharpDX.Direct3D11;

namespace Vanta.Core.Rendering;

public class Renderer
{
	public VantaCore Core;

	public bool InitedOk;

	public object RenderSyncRoot = new object();

	private Thread ContentThread;

	private volatile bool ContentThreadRunning;

	public DXManager DXMan = new DXManager();

	public Device Device;

	public DeviceContext DeviceContext;

	public int WindowWidth;

	public int WindowHeight;

	public int RenderWidth;

	public int RenderHeight;

	private Stopwatch FrameTimer = new Stopwatch();

	private int FrameCount;

	private int FrameCountPrev;

	private float FrameCountElapsed;

	private float CurrentElapsedTime;

	public long CurrentFrame;

	public ShaderState CurrentShaderState = ShaderState.Solid;

	public RenderableCache RenderableCache;

	public RenderStates RenderStates;

	public RenderShapes RenderShapes;

	public List<RenderBucket> RenderBuckets = new List<RenderBucket>();

	public List<RenderableSceneView> RenderViews = new List<RenderableSceneView>();

	public List<RenderableSceneView> OverlayViews = new List<RenderableSceneView>();

	public List<Skeleton> UpdatedSkeletons = new List<Skeleton>();

	public List<Mesh> UpdatedMeshes = new List<Mesh>();

	public CommonShaders CommonShaders = new CommonShaders();

	private EnvironmentMap EnvironmentMap;

	private DeferredScene DeferredScene;

	internal int? DeferredSampleCount => DeferredScene?.GBuffers?.Textures[0].Description.SampleDescription.Count;

	internal int? ActiveDeferredDebugSample => DeferredScene?.ActiveDebugSample;

	internal bool ScreenSpaceReflectionsApplied => DeferredScene?.ScreenSpaceReflectionsApplied == true;

	internal int OceanRenderables { get; private set; }
	internal int HiddenOceanRenderables { get; private set; }

	private readonly HashSet<Entity> _drawnProjectPlacements = new(System.Collections.Generic.ReferenceEqualityComparer.Instance);
	private bool _collectProjectDraws;
	private int _projectMeshDraws;

	internal void BeginFrameStats()
	{
		_drawnProjectPlacements.Clear();
		_projectMeshDraws = 0;
		_collectProjectDraws = true;
	}

	internal void RecordProjectDraw(SceneViewType view, Entity entity)
	{
		if (_collectProjectDraws && view == SceneViewType.Screen && entity?.IsMapPlacementEdit == true)
		{
			_drawnProjectPlacements.Add(entity);
			_projectMeshDraws++;
		}
	}

	internal VantaDiagnostics.FrameStats EndFrameStats(double cpuRenderMilliseconds)
	{
		_collectProjectDraws = false;
		var stats = new VantaDiagnostics.FrameStats(CurrentFrame, _drawnProjectPlacements.Count,
			_projectMeshDraws, cpuRenderMilliseconds, WindowWidth, WindowHeight,
			MeshDraws: RenderedMeshesStat.FrameCounter, Entities: RenderedEntitiesStat.FrameCounter,
			Lights: RenderedLightsStat.FrameCounter, Views: RenderedViewsStat.FrameCounter,
			VramEstimateBytes: GraphicsMemoryUseStat.TotalBytes, VramLocalBytes: DXMan.QueryLocalVideoMemoryUsage(),
			OccludedEntities: OcclusionCulling.LastOccludedCount);
		_drawnProjectPlacements.Clear();
		return stats;
	}

	private PostScene PostScene;

	private HDRScene HDRScene;

	private Upscaler Upscaler;

	public static Setting EnableShadows = Settings.Register("Render.EnableShadows", SettingType.Bool, true);

	public static Setting EnableDeferredShading = Settings.Register("Render.EnableDeferredShading", SettingType.Bool, true);

	public static Setting EnablePostProcessing = Settings.Register("Render.EnablePostProcessing", SettingType.Bool, true);

	public static Setting EnableEnvironmentMap = Settings.Register("Render.EnableEnvironmentMap", SettingType.Bool, true);

	public static Setting EnableHDRRendering = Settings.Register("Render.EnableHDRRendering", SettingType.Bool, true);

	public static Setting SuperSampleCount = Settings.Register("Render.SuperSampleCount", SettingType.Int, 1, requireRestart: true);

	public static Setting MultiSampleCount = Settings.Register("Render.MultiSampleCount", SettingType.Int, 4, requireRestart: true);

	public static Setting MultiSampleQuality = Settings.Register("Render.MultiSampleQuality", SettingType.Int, 0, requireRestart: true);

	public Statistic GraphicsMemoryUseStat = Statistics.Register("Renderer.GraphicsMemoryUse", StatisticType.Memory);

	public Statistic RenderedEntitiesStat = Statistics.Register("Renderer.RenderedEntities", StatisticType.Counter);

	public Statistic RenderedMeshesStat = Statistics.Register("Renderer.RenderedMeshes", StatisticType.Counter);

	public Statistic RenderedLightsStat = Statistics.Register("Renderer.RenderedLights", StatisticType.Counter);

	public Statistic RenderedViewsStat = Statistics.Register("Renderer.RenderedViews", StatisticType.Counter);

	public Statistic RenderTimeStat = Statistics.Register("Renderer.RenderTime", StatisticType.Timer);

	public Statistic SyncTimeStat = Statistics.Register("Renderer.SyncTime", StatisticType.Timer);

	public Statistic FpsStat = Statistics.Register("Renderer.FPS", StatisticType.Counter);

	public Renderer()
	{
		RenderableCache = new RenderableCache(this);
	}

	public bool Init(VantaCore core)
	{
		Core = core;
		InitedOk = DXMan.Init(core, autostart: false);
		return InitedOk;
	}

	public void Start()
	{
		DXMan.Start();
	}

	public void DeviceCreated(Device device, int width, int height)
	{
		Device = device;
		InitBuckets();
		InitDeviceObjects();
		InitScreenBuffers(width, height);
		RenderableCache.OnDeviceCreated(device);
		FrameTimer.Start();
		StartContentThread();
	}

	public void DeviceDestroyed()
	{
		WaitForContentThreadToStop();
		lock (RenderSyncRoot)
		{
			RenderableCache.OnDeviceDestroyed();
			DisposeScreenBuffers();
			DestroyDeviceObjects();
			DeviceContext = null;
			Device = null;
		}
	}

	public void BuffersResized(int width, int height)
	{
		lock (RenderSyncRoot)
		{
			InitScreenBuffers(width, height);
		}
	}

	public bool ContentThreadProc()
	{
		bool result = RenderableCache.ContentThreadProc();
		long num = ((EnvironmentMap != null) ? EnvironmentMap.VramUsage : 0);
		long num2 = ((DeferredScene != null) ? DeferredScene.VramUsage : 0);
		long num3 = ((PostScene != null) ? PostScene.VramUsage : 0);
		long num4 = ((HDRScene != null) ? HDRScene.VramUsage : 0);
		long num5 = ((Upscaler != null) ? Upscaler.VramUsage : 0);
		long bytes = RenderableCache.GraphicsMemoryUseStat.TotalBytes + num + num2 + num3 + num4 + num5;
		GraphicsMemoryUseStat.SetBytes(bytes);
		return result;
	}

	internal static readonly bool DiagnosticStaticFrameAudit =
		Environment.GetEnvironmentVariable("VANTA_DIAGNOSTIC_STATIC_FRAME_AUDIT") == "1"
		&& Array.Exists(Environment.GetCommandLineArgs(), a => a == "--diagnostics");
	internal bool CollectStaticFrameAudit;
	internal readonly List<string> StaticFrameDraws = new();
	private sealed record StaticGeometryIdentity(string Hash);
	private readonly System.Runtime.CompilerServices.ConditionalWeakTable<Mesh, StaticGeometryIdentity> staticGeometryIdentities = new();
	internal void RecordStaticFrameDraw(RenderableSceneView view, ref RenderableMeshInst inst)
	{
		if (!CollectStaticFrameAudit || view.Type is not (SceneViewType.Screen or SceneViewType.ShadowMap)) return;
		var mesh = inst.Mesh.Mesh;
		var identity = staticGeometryIdentities.GetValue(mesh, m => {
			using var hash = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
			if (m.VertexData != null) hash.AppendData(m.VertexData);
			if (m.Indices != null) hash.AppendData(System.Runtime.InteropServices.MemoryMarshal.AsBytes(m.Indices.AsSpan()));
			return new StaticGeometryIdentity(Convert.ToHexString(hash.GetHashAndReset()));
		});
		var entity = inst.Inst.EntityRef;
		var world = inst.Inst.WorldMatrix;
		var batch = inst.GetInstanceBuffer();
		StaticFrameDraws.Add($"{view.Type}|{view.Params.Cascade}|{entity?.IsMapPlacementEdit}|{entity?.Name}|{mesh.Name}|{inst.Inst.LodLevel}|{identity.Hash}|{world}|{batch?.Count ?? 0}");
	}

	public void Render(DeviceContext ctx)
	{
		DeviceContext = ctx;
		RenderTimeStat.StartTimer();
		float num = (float)FrameTimer.Elapsed.TotalSeconds;
		FrameTimer.Restart();
		FrameCount++;
		FrameCountElapsed += num;
		if (FrameCountElapsed >= 0.5f)
		{
			FpsStat.SetCounter(FrameCount + FrameCountPrev);
			FrameCountPrev = FrameCount;
			FrameCount = 0;
			FrameCountElapsed -= 0.5f;
			FrameCountElapsed *= 0.5f;
		}
		if (num > 0.2f)
		{
			num = 0.2f;
		}
		CurrentElapsedTime = num;
		CurrentFrame++;
		if (CollectStaticFrameAudit) StaticFrameDraws.Clear();
		DXMan.ClearRenderTarget(ctx);
		if (Device == null)
		{
			return;
		}
		BeginFrame(ctx);
		foreach (KeyValuePair<Shader, RenderableShader> cacheItem in RenderableCache.Shaders.CacheItems)
		{
			cacheItem.Value.Shader?.PreRender(ctx, (RenderViews.Count > 0) ? RenderViews[0] : null);
		}
		for (int i = 0; i < RenderViews.Count; i++)
		{
			RenderSceneView(RenderViews[i], ctx);
		}
		RenderFinalPass(ctx);
		for (int j = 0; j < OverlayViews.Count; j++)
		{
			RenderSceneView(OverlayViews[j], ctx);
		}
		RenderTimeStat.StopTimer();
		RenderableCache.RenderThreadSync(num);
	}

	private void StartContentThread()
	{
		if (ContentThread != null)
		{
			return;
		}
		ContentThread = new Thread(() =>
		{
			ContentThreadRunning = true;
			while (DXMan.IsFormOpen())
			{
				if (!ContentThreadProc())
				{
					Thread.Sleep(1);
				}
			}
			ContentThreadRunning = false;
		});
		ContentThread.Name = "Vanta Render Content Thread";
		ContentThread.Priority = ThreadPriority.AboveNormal;
		ContentThread.Start();
	}

	private void WaitForContentThreadToStop()
	{
		int num = 0;
		while (ContentThreadRunning && num < 5000)
		{
			Thread.Sleep(1);
			num++;
		}
	}

	private void InitScreenBuffers(int w, int h)
	{
		WindowWidth = w;
		WindowHeight = h;
		RenderWidth = w;
		RenderHeight = h;
		if (Upscaler != null)
		{
			Upscaler.CreateBuffers(WindowWidth, WindowHeight);
			RenderWidth = Upscaler.RenderWidth;
			RenderHeight = Upscaler.RenderHeight;
		}
		if (DeferredScene != null)
		{
			DeferredScene.CreateBuffers(RenderWidth, RenderHeight);
		}
		if (PostScene != null)
		{
			PostScene.CreateBuffers(RenderWidth, RenderHeight);
		}
		if (HDRScene != null)
		{
			HDRScene.CreateBuffers(RenderWidth, RenderHeight);
		}
	}

	private void DisposeScreenBuffers()
	{
		if (DeferredScene != null)
		{
			DeferredScene.Dispose();
			DeferredScene = null;
		}
		if (PostScene != null)
		{
			PostScene.Dispose();
			PostScene = null;
		}
		if (HDRScene != null)
		{
			HDRScene.Dispose();
			HDRScene = null;
		}
		if (Upscaler != null)
		{
			Upscaler.Dispose();
			Upscaler = null;
		}
	}

	internal OcclusionCulling Occlusion;

	private void InitDeviceObjects()
	{
		Occlusion = new OcclusionCulling(Device);
		RenderStates = new RenderStates(Device);
		RenderShapes = new RenderShapes(Device);
		CommonShaders.Load(Device);
	}

	private void DestroyDeviceObjects()
	{
		Occlusion?.Dispose();
		Occlusion = null;
		RenderStates.Dispose();
		RenderStates = null;
		RenderShapes.Dispose();
		RenderShapes = null;
		CommonShaders.Unload();
		if (EnvironmentMap != null)
		{
			EnvironmentMap.Dispose();
			EnvironmentMap = null;
		}
	}

	private void InitBuckets()
	{
		int num = 18;
		RenderBuckets.Clear();
		for (int i = 0; i < num; i++)
		{
			RenderBuckets.Add(new RenderBucket((ShaderBucket)i));
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private bool EnsureRenderables(ref RenderableInst inst)
	{
		Entity entityRef = inst.EntityRef;
		Piece piece = entityRef.Piece;
		if (piece == null)
		{
			return false;
		}
		if (!piece.Enabled)
		{
			return false;
		}
		float distance = entityRef.CurrentDistance > 0f ? entityRef.CurrentDistance : float.MaxValue / 8f;
		RenderablePiece renderablePiece = (inst.Piece = RenderableCache.GetRenderablePiece(piece, distance));
		if (renderablePiece == null)
		{
			return false;
		}
		if (renderablePiece.RefreshReferences)
		{
			bool flag = renderablePiece.IsLoaded;
			if (piece.UpdateThisFrame & flag)
			{
				piece.UpdateThisFrame = false;
				flag = false;
				RenderableCache.Pieces.UpdateImmediate(renderablePiece);
			}
			if (renderablePiece.AllMeshes != null)
			{
				for (int i = 0; i < renderablePiece.AllMeshes.Length; i++)
				{
					RenderableMesh renderableMesh = renderablePiece.AllMeshes[i];
					Mesh mesh = renderableMesh.Mesh;
					if (mesh.UpdateThisFrame & flag)
					{
						UpdatedMeshes.Add(mesh);
						long num = renderableMesh.Update(Device);
						if (num != 0L)
						{
							RenderableModel model = renderableMesh.Model;
							if (model != null)
							{
								model.DataSize = (uint)(model.DataSize + num);
							}
							renderablePiece.DataSize += num;
							RenderableCache.Pieces.AdjustCacheUseSize(num);
						}
					}
					if (mesh.Textures == null)
					{
						continue;
					}
					for (int j = 0; j < mesh.Textures.Length; j++)
					{
						Texture texture = mesh.Textures[j];
						if (texture != null && (texture.Data != null || texture.SourceView != null))
						{
							renderableMesh.Textures[j] = RenderableCache.GetRenderableTexture(texture, distance);
						}
					}
				}
			}
			if (flag)
			{
				renderablePiece.UpdateBatches(Device);
			}
			if (renderablePiece.IsLoaded)
			{
				renderablePiece.UpdateSkeleton(this);
			}
		}
		if (entityRef.RequireRenderThreadSync)
		{
			entityRef.RenderThreadSync();
			entityRef.RequireRenderThreadSync = false;
		}
		if (entityRef.NeedsRenderable)
		{
			RenderableEntity renderableEntity = (inst.Entity = RenderableCache.GetRenderableEntity(entityRef));
			if (renderableEntity != null)
			{
				if (renderableEntity.RefreshReferences)
				{
					if (entityRef.UpdateRenderable)
					{
						entityRef.UpdateRenderable = false;
						RenderableCache.Entities.UpdateImmediate(renderableEntity);
					}
					renderableEntity.UpdateBatch(DeviceContext);
					renderableEntity.UpdateSkeleton(this, renderablePiece);
					renderableEntity.UpdateAnimateUVW();
					renderableEntity.ShaderOverride = entityRef.ShaderOverride;
				}
				if (renderableEntity.BatchLod != null && renderableEntity.BatchLod.Count == 0)
				{
					return false;
				}
			}
		}
		else
		{
			inst.Entity = null;
		}
		inst.AllOk = true;
		return true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private bool EnsureLodLevel(ref RenderableInst inst, bool forShadowView)
	{
		int lodLevel = inst.EntityRef.GetLodLevel(forShadowView);
		if (lodLevel < 0)
		{
			return false;
		}
		inst.LodLevel = (uint)lodLevel;
		return true;
	}

	public void SceneThreadSync(List<Scene> scenes)
	{
		SyncTimeStat.StartTimer();
		OcclusionCulling.NewFrame();
		LodFade.NewFrame();
		RenderableInst item = default;
		RenderViews.Clear();
		OverlayViews.Clear();
		for (int i = 0; i < scenes.Count; i++)
		{
			Scene scene = scenes[i];
			// Update authored fixed-mesh residency while the scene update thread is paused.
			// Hidden scenes cancel demand; no streamed mesh is mutated by the loader worker.
			foreach (var level in scene.AllLevels)
				level?.RenderData?.SyncAuthoredTerrainPages(scene.DontRender ? null : scene.Camera,this);
			if (scene.DontRender)
			{
				continue;
			}
			for (int j = 0; j < scene.AllLevels.Count; j++)
			{
				LevelRender levelRender = scene.AllLevels[j]?.RenderData;
				if (levelRender == null)
				{
					continue;
				}
				levelRender.RenderThreadSync();
				RenderableInst[] insts = levelRender.Insts;
				if (insts != null)
				{
					int firstStreamInst = levelRender.FirstStreamInst;
					for (int k = 0; k < firstStreamInst; k++)
					{
						ref RenderableInst reference = ref insts[k];
						EnsureRenderables(ref reference);
						reference.Entity?.UpdateLights(RenderableCache);
					}
				}
			}
			RenderableSceneView renderableSceneView = null;
			RenderableSceneView renderableSceneView2 = null;
			RenderableSceneView renderableSceneView3 = null;
			for (int l = 0; l < scene.SceneViews.Count; l++)
			{
				SceneView sceneView = scene.SceneViews[l];
				if (sceneView == null || !sceneView.RenderThreadSync())
				{
					continue;
				}
				RenderableSceneView renderableSceneView4 = null;
				while (sceneView != null)
				{
					RenderableSceneView renderableSceneView5 = RenderableCache.GetRenderableSceneView(sceneView);
					if (renderableSceneView5 == null)
					{
						break;
					}
					if (renderableSceneView4 == null)
					{
						renderableSceneView4 = renderableSceneView5;
					}
					renderableSceneView5.Update(renderableSceneView4);
					if (sceneView.Light != null)
					{
						if (renderableSceneView == null && sceneView.Light == scene.DefaultAmbientLight)
						{
							renderableSceneView = renderableSceneView5;
						}
						if (renderableSceneView2 == null && sceneView.Light == scene.DefaultDirectionalLight)
						{
							renderableSceneView2 = renderableSceneView5;
						}
					}
					if (sceneView.Type == SceneViewType.Screen && renderableSceneView3 == null)
					{
						renderableSceneView3 = renderableSceneView5;
					}
					bool forShadowView = sceneView.Type == SceneViewType.ShadowMap;
					int num = renderableSceneView5.Projections.Count - 1;
					for (int m = 0; m <= num; m++)
					{
						item.Projection = m;
						RenderableSceneViewProjection renderableSceneViewProjection = renderableSceneView5.Projections[m];
						SceneViewProjection sceneProj = renderableSceneViewProjection.SceneProj;
						Level level = sceneProj.Level;
						Level level2 = sceneProj.ChildProjection?.Level;
						bool flag = level.InBackground && sceneView.Type != SceneViewType.CubeMap;
						HashSet<Entity> backgroundLocals = level.BackgroundLocals;
						renderableSceneViewProjection.InBackground = flag;
						RenderableInst[] array = level.RenderData?.Insts;
						if (array != null)
						{
							for (int n = 0; n < sceneProj.EntityInds.Count; n++)
							{
								(int, int) tuple = sceneProj.EntityInds[n];
								ref RenderableInst reference2 = ref array[tuple.Item1];
								if (reference2.AllOk && reference2.Piece != null)
								{
									RenderableEntity entity = reference2.Entity;
									Entity entityRef = reference2.EntityRef;
									item.EntityRef = reference2.EntityRef;
									item.Entity = reference2.Entity;
									item.Piece = reference2.Piece;
									item.LodLevel = (uint)tuple.Item2;
									if ((entity?.BatchLod == null || entity.BatchLod.Count != 0) && (!flag || (backgroundLocals != null && backgroundLocals.Contains(entityRef) && entityRef != level2)))
									{
										item.UpdateWorldMatrix(sceneProj);
										renderableSceneViewProjection.Renderables.Add(in item);
									}
								}
							}
							for (int num2 = 0; num2 < sceneProj.LightInds.Count; num2++)
							{
								int num3 = sceneProj.LightInds[num2];
								ref RenderableInst reference3 = ref array[num3];
								if (reference3.EntityRef.Lights != null)
								{
									item.EntityRef = reference3.EntityRef;
									item.Entity = reference3.Entity;
									item.Piece = reference3.Piece;
									item.LodLevel = 0u;
									item.UpdateWorldMatrix(sceneProj);
									renderableSceneViewProjection.Lights.Add(in item);
								}
							}
						}
						for (int num4 = 0; num4 < sceneProj.Entities.Count; num4++)
						{
							Entity entity2 = (item.EntityRef = sceneProj.Entities[num4]);
							if (EnsureRenderables(ref item) && EnsureLodLevel(ref item, forShadowView) && (!flag || (backgroundLocals != null && backgroundLocals.Contains(entity2) && entity2 != level2)))
							{
								item.UpdateWorldMatrix(sceneProj);
								renderableSceneViewProjection.Renderables.Add(in item);
							}
						}
						for (int num5 = 0; num5 < sceneProj.Lights.Count; num5++)
						{
							Entity entity3 = sceneProj.Lights[num5];
							if (entity3 != null && entity3.Lights != null)
							{
								item.Piece = RenderableCache.GetRenderablePiece(entity3.Piece);
								if (item.Piece != null)
								{
									item.LodLevel = 0u;
									item.EntityRef = entity3;
									item.UpdateWorldMatrix(sceneProj);
									(item.Entity = RenderableCache.GetRenderableEntity(entity3))?.UpdateLights(RenderableCache);
									renderableSceneViewProjection.Lights.Add(in item);
								}
							}
						}
						if (flag)
						{
							renderableSceneViewProjection.Lights.Clear();
						}
					}
					if (sceneView.Type == SceneViewType.Overlay)
					{
						OverlayViews.Add(renderableSceneView5);
					}
					else
					{
						RenderViews.Add(renderableSceneView5);
					}
					sceneView = sceneView.Cascade;
				}
			}
			if (renderableSceneView3 != null)
			{
				renderableSceneView3.DefaultCSMShadowmap = ((!EnableShadows.GetBool()) ? null : renderableSceneView2?.Shadowmap);
				renderableSceneView3.EnvironmentMap = VantaDiagnostics.EnvironmentMapEnabled ? EnvironmentMap : null;
				renderableSceneView3.Params.Width = RenderWidth;
				renderableSceneView3.Params.Height = RenderHeight;
			}
			if (renderableSceneView != null)
			{
				renderableSceneView.EnvironmentMap = VantaDiagnostics.EnvironmentMapEnabled ? EnvironmentMap : null;
			}
		}
		for (int num6 = 0; num6 < UpdatedSkeletons.Count; num6++)
		{
			UpdatedSkeletons[num6].UpdateThisFrame = false;
		}
		UpdatedSkeletons.Clear();
		for (int num7 = 0; num7 < UpdatedMeshes.Count; num7++)
		{
			UpdatedMeshes[num7].UpdateThisFrame = false;
		}
		UpdatedMeshes.Clear();
		RenderViews.Sort((RenderableSceneView a, RenderableSceneView b) => a.Params.Order.CompareTo(b.Params.Order));
		OverlayViews.Sort((RenderableSceneView a, RenderableSceneView b) => a.Params.Order.CompareTo(b.Params.Order));
		SyncTimeStat.StopTimer();
	}

	private void BeginFrame(DeviceContext context)
	{
		RenderedEntitiesStat.NewFrame();
		RenderedMeshesStat.NewFrame();
		RenderedLightsStat.NewFrame();
		RenderedViewsStat.NewFrame();
		if (Upscaler == null)
		{
			Upscaler = new Upscaler(this, WindowWidth, WindowHeight);
			RenderWidth = Upscaler.RenderWidth;
			RenderHeight = Upscaler.RenderHeight;
		}
		if (EnableHDRRendering.GetBool() && HDRScene == null)
		{
			HDRScene = new HDRScene(Device, RenderWidth, RenderHeight, MultiSampleCount.GetInt(), MultiSampleQuality.GetInt());
		}
		if (!EnableHDRRendering.GetBool() && HDRScene != null)
		{
			HDRScene.Dispose();
			HDRScene = null;
		}
		if (HDRScene != null)
		{
			HDRScene.Clear(context);
			HDRScene.ClearDepth(context);
			HDRScene.EnsureShader(this);
		}
		if (EnableDeferredShading.GetBool() && DeferredScene == null)
		{
			DeferredScene = new DeferredScene(Device, RenderWidth, RenderHeight, SuperSampleCount.GetInt(), MultiSampleCount.GetInt());
		}
		if (!EnableDeferredShading.GetBool() && DeferredScene != null)
		{
			DeferredScene.Dispose();
			DeferredScene = null;
		}
		if (DeferredScene != null)
		{
			DeferredScene.Clear(context);
			DeferredScene.ClearDepth(context);
			DeferredScene.EnsureShader(this);
		}
		if (EnablePostProcessing.GetBool() && PostScene == null)
		{
			PostScene = new PostScene(Device, RenderWidth, RenderHeight, SuperSampleCount.GetInt(), MultiSampleCount.GetInt());
			PostScene.Renderer = this;
		}
		if (!EnablePostProcessing.GetBool() && PostScene != null)
		{
			PostScene.Dispose();
			PostScene = null;
		}
		if (PostScene != null)
		{
			PostScene.ClearPrimary(context);
			PostScene.EnsureShader(this);
		}
		bool enableEnvironmentMap = VantaDiagnostics.EnvironmentMapEnabled;
		if (enableEnvironmentMap && EnvironmentMap == null)
		{
			EnvironmentMap = new EnvironmentMap(Device);
			EnvironmentMap.Initialise(this, context);
		}
		// A diagnostic override only detaches the map from current views so an A/B can reuse the same cubemap.
		if (!enableEnvironmentMap && !EnableEnvironmentMap.GetBool() && EnvironmentMap != null)
		{
			// SceneThreadSync ran before BeginFrame and a view can still point at this resource.
			foreach (var view in RenderViews)
				view.EnvironmentMap = null;
			foreach (var view in OverlayViews)
				view.EnvironmentMap = null;
			EnvironmentMap.Dispose();
			EnvironmentMap = null;
		}
		if (EnvironmentMap != null)
		{
			EnvironmentMap.EnsureShader(this);
		}
	}

	private void RenderSceneView(RenderableSceneView view, DeviceContext context)
	{
		SceneViewType type = view.Type;
		bool flag = type == SceneViewType.Screen;
		bool flag2 = type == SceneViewType.Overlay;
		bool flag3 = type == SceneViewType.ShadowMap;
		bool flag4 = type != SceneViewType.ShadowMap && view.Shading == SceneViewShading.Deferred;
		ShaderBucket[] buckets = ShaderBuckets.GetBuckets(type);
		bool[] flags = ShaderBuckets.GetFlags(type);
		RenderBucket renderBucket = RenderBuckets[5];
		bool flag5 = true;
		RenderedViewsStat.IncrementCounter();
		for (int i = 0; i < RenderBuckets.Count; i++)
		{
			RenderBuckets[i].Clear();
		}
		if (flag)
		{
			OceanRenderables = 0;
			HiddenOceanRenderables = 0;
			view.HDRScene = HDRScene;
			view.PostScene = PostScene;
			view.DeferredScene = DeferredScene;
			view.Params.Shading = ((DeferredScene == null) ? SceneViewShading.Forward : SceneViewShading.Deferred);
		}
		if (flag2)
		{
			view.PostScene = PostScene;
			view.DeferredScene = DeferredScene;
		}
		RenderableMeshInst item = default;
		bool hideOcean = flag && !VantaDiagnostics.OceanVisible;
		double fadeNow = LodFade.Enabled.GetBool() ? LodFade.Now : -1.0;
		int fadeSamples = flag ? (view.DeferredScene?.MSAASampleCount ?? view.HDRScene?.SampleCount ?? MultiSampleCount.GetInt()) : 1;
		for (int j = 0; j < view.Projections.Count; j++)
		{
			RenderableSceneViewProjection renderableSceneViewProjection = view.Projections[j];
			RenderedEntitiesStat.AddCounter(renderableSceneViewProjection.Renderables.Count);
			for (int k = 0; k < renderableSceneViewProjection.Renderables.Count; k++)
			{
				item.Inst = renderableSceneViewProjection.Renderables[k];
				if (flag && item.Inst.EntityRef?.Name is "GTA6_Ocean_Lod" or "GTA6_Ocean_Horizon")
				{
					OceanRenderables++;
					if (hideOcean)
					{
						HiddenOceanRenderables++;
						continue;
					}
				}
				ShaderOverride shaderOverride = item.Inst.Entity?.ShaderOverride;
				RenderablePiece piece = item.Inst.Piece;
				if (piece == null || !piece.IsLoaded)
				{
					flag5 = false;
				}
				else
				{
					if (piece.Models == null)
					{
						continue;
					}
					uint lodLevel = item.Inst.LodLevel;
					if (lodLevel >= piece.Models.Length)
					{
						continue;
					}
					RenderableModel[] array = piece.Models[lodLevel];
					if (array == null)
					{
						continue;
					}
					item.FadeMask = 0;
					if (fadeNow >= 0.0 && item.Inst.EntityRef is Entity fadeEntity)
					{
						float fadeAlpha = LodFade.Alpha(fadeEntity, fadeNow, out bool fadingOut);
						if (!LodFade.SampleMask(fadeAlpha, fadingOut, fadeSamples, out item.FadeMask))
						{
							continue;
						}
					}
					item.Inst.UpdateViewProjMatrices(renderableSceneViewProjection);
					foreach (RenderableModel renderableModel in array)
					{
						if (renderableModel == null || renderableModel.Meshes == null || renderableModel.Model == null || !renderableModel.Model.RenderInView(type))
						{
							continue;
						}
						for (int m = 0; m < renderableModel.Meshes.Length; m++)
						{
							RenderableMesh renderableMesh = renderableModel.Meshes[m];
							if (renderableMesh != null && renderableMesh.Mesh != null && renderableMesh.Mesh.Enabled && (!flag3 || !renderableMesh.Mesh.DontCastShadows))
							{
								Shader shader = renderableMesh.ShaderConfig.Shader;
								int bucket = (int)renderableMesh.ShaderConfig.Bucket;
								if (shaderOverride != null)
								{
									shader = shaderOverride.ShaderConfig.Shader;
									bucket = (int)shaderOverride.ShaderConfig.Bucket;
								}
								if (shader != null && flags[bucket])
								{
									RenderBatch renderBatch = RenderBuckets[bucket].EnsureBatch(shader);
									item.Mesh = renderableMesh;
									renderBatch.Meshes.Add(in item);
								}
							}
						}
					}
				}
			}
			if (!flag4)
			{
				continue;
			}
			for (int n = 0; n < renderableSceneViewProjection.Lights.Count; n++)
			{
				item.Inst = renderableSceneViewProjection.Lights[n]; item.FadeMask = 0;
				if (item.Inst.EntityRef is Entity lightEntity && LodFade.IsGone(lightEntity, LodFade.Now))
				{
					continue;
				}
				item.Inst.UpdateViewProjMatrices(renderableSceneViewProjection);
				RenderableEntity entity = item.Inst.Entity;
				if (entity == null)
				{
					continue;
				}
				RenderableLight[] lights = entity.Lights;
				if (lights == null)
				{
					continue;
				}
				foreach (RenderableLight renderableLight in lights)
				{
					if (!renderableLight.Params.Disabled)
					{
						Shader shader2 = renderableLight.Shader;
						if (shader2 != null)
						{
							RenderedLightsStat.IncrementCounter();
							RenderBatch renderBatch2 = renderBucket.EnsureBatch(shader2);
							item.Light = renderableLight;
							item.Mesh = RenderShapes.GetLightMesh(renderableLight.Params.Type);
							renderBatch2.Meshes.Add(in item);
						}
					}
				}
			}
			item.Light = null;
		}
		if (!view.IsLoaded)
		{
			return;
		}
		if (view.Item.KeepWholePicture && view.RenderCompleted && !(PrepareMeshes(context, view, buckets) && flag5))
		{
			view.RenderComplete(context, ok: false);
			return;
		}
		SetViewRenderTarget(context, view);
		foreach (ShaderBucket shaderBucket in buckets)
		{
			RenderBucket bucket2 = RenderBuckets[(int)shaderBucket];
			bool setStates = false;
			if (flag3)
			{
				if (view.CascadeRoot == null || view.CascadeRoot.Shadowmap == null)
				{
					break;
				}
				context.Rasterizer.State = view.CascadeRoot.Shadowmap.DepthRenderRS;
				context.OutputMerger.SetBlendState(RenderStates.BSDefault);
				context.OutputMerger.SetDepthStencilState(view.CascadeRoot.Shadowmap.DepthRenderDS);
			}
			else if (flag2)
			{
				SetShaderState(context, ShaderState.FromOverlayShaderBucket(shaderBucket), force: true);
				DXMan.ClearDepth(context);
			}
			else
			{
				setStates = true;
				switch (shaderBucket)
				{
				case ShaderBucket.Lighting:
					if (view.DeferredScene != null)
					{
						view.DeferredScene.LightingPrePass(this, context, view);
					}
					setStates = false;
					break;
				case ShaderBucket.Galactic1:
					SetSceneColourRenderTargetPostMS(context, view, clear: true, msfallback: true);
					break;
				case ShaderBucket.Atmosphere:
				case ShaderBucket.CloudAndFog2:
					if (view.DeferredScene == null && view.HDRScene != null)
					{
						view.HDRScene.ResolvePrimaryMS(context, null);
					}
					break;
				case ShaderBucket.Translucency:
					if (view.DeferredScene != null)
					{
						view.DeferredScene.TranslucencyPrePass(this, context, view);
					}
					SetSceneColourRenderTargetPostMS(context, view);
					break;
				}
				SetShaderState(context, ShaderState.FromShaderBucket(shaderBucket), force: true);
			}
			flag5 = RenderBucketMeshes(context, bucket2, view, setStates) & flag5;
			if (!flag3 && !flag2)
			{
				switch (shaderBucket)
				{
				case ShaderBucket.Galactic3:
					SetSceneColourRenderTargetPostMSResolve(context, view, msfallback: true);
					break;
				case ShaderBucket.Translucency:
					SetSceneColourRenderTargetPostMSResolve(context, view);
					break;
				}
			}
		}
		if (flag)
		{
			DeferredScene?.RenderDebugOutput(this, context);
			if(CollectStaticFrameAudit && DeferredScene==null && VantaDiagnostics.PreviewMemberAudit)
			{
				if(DXMan.DrawAuditEnabled)DXMan.CaptureForwardDrawFinal(context,HDRScene?.Primary,CurrentFrame);
				else DXMan.CaptureForwardAudit(context,HDRScene?.Primary,CurrentFrame);
			}
		}
		view.RenderComplete(context, flag5);
	}

	/// <summary>Asks for everything the collected meshes need, without drawing. True when it is all there.</summary>
	private bool PrepareMeshes(DeviceContext context, RenderableSceneView view, ShaderBucket[] buckets)
	{
		bool ready = true;
		foreach (ShaderBucket bucket in buckets)
		{
			foreach (RenderBatch batch in RenderBuckets[(int)bucket].Batches)
			{
				if (batch.Meshes.Count == 0)
				{
					continue;
				}
				RenderableShader renderable = RenderableCache.GetRenderableShader(batch.Shader);
				if (renderable == null || !renderable.IsLoaded || !renderable.Shader.BeginBucket(context, view))
				{
					ready = false;
					continue;
				}
				for (int i = 0; i < batch.Meshes.Count; i++)
				{
					ready &= renderable.Shader.UpdateMeshVars(batch.Meshes[i].Mesh);
				}
				ready &= renderable.Shader.EndBucket(context, view);
			}
		}
		return ready;
	}

	private bool RenderBucketMeshes(DeviceContext context, RenderBucket bucket, RenderableSceneView view, bool setStates)
	{
		List<RenderBatch> batches = bucket.Batches;
		if (batches.Count == 0)
		{
			return true;
		}
		bool result = true;
		int samples = view.DeferredScene?.MSAASampleCount ?? view.HDRScene?.SampleCount
			?? (view.Type == SceneViewType.Screen ? MultiSampleCount.GetInt() : view.SampleCount);
		for (int i = 0; i < batches.Count; i++)
		{
			RenderBatch renderBatch = batches[i];
			RenderList<RenderableMeshInst> meshes = renderBatch.Meshes;
			if (meshes.Count == 0)
			{
				continue;
			}
			RenderableShader renderableShader = RenderableCache.GetRenderableShader(renderBatch.Shader);
			if (renderableShader == null || !renderableShader.IsLoaded)
			{
				result = false;
				continue;
			}
			renderBatch.RenderableShader = renderableShader;
			Shader shader = renderableShader.Shader;
			var originalShading = view.Params.Shading;
			bool sortedTranslucency = bucket.ID == ShaderBucket.Translucency
				&& shader is DefaultShader && originalShading != SceneViewShading.DepthOnly;
			if (sortedTranslucency)
			{
				SortTranslucentMeshes(meshes);
				if (originalShading == SceneViewShading.Deferred)
					view.Params.Shading = SceneViewShading.Forward;
			}
			try
			{
				if (!shader.BeginBucket(context, view))
				{
					result = false;
					continue;
				}
				RenderableMesh renderableMesh = null;
				bool currentClip = false;
				int num = meshes.Count - 1;
				bool drawBackToFront = shader.DrawBackToFront;
				for (int j = 0; j <= num; j++)
				{
					int i2 = (drawBackToFront ? (num - j) : j);
					ref RenderableMeshInst reference = ref meshes[i2];
					if (!VantaDiagnostics.MaterialMeshVisible(reference.Mesh?.Mesh?.Name)) continue;
					bool singleSampleClip = shader is DefaultShader && DefaultShader.UsesSingleSampleCutoutClip(view, ref reference, samples);
					if (renderableMesh != reference.Mesh || currentClip != singleSampleClip)
					{
						renderableMesh = reference.Mesh;
						currentClip = singleSampleClip;
						if (!shader.UpdateMeshVars(renderableMesh))
						{
							// A failed update can leave textures partially bound. Rebind before every subsequent draw.
							renderableMesh = null;
							result = false;
							continue;
						}
						if (setStates)
						{
							var state = renderableMesh.ShaderConfig.State;
							state = state.ForSampleCount(samples, renderableMesh.Mesh.PreviewSingleSampleCutoutDepth || singleSampleClip);
							SetShaderState(context, in state);
						}
					}
					string auditName=reference.Mesh?.Mesh?.Name;
					bool audit=CollectStaticFrameAudit && DXMan.DrawAuditEnabled && view.Type==SceneViewType.Screen && view.DeferredScene==null
						&& auditName!=null && (auditName.StartsWith("prop_am_fence_wire_01a_",StringComparison.Ordinal)||auditName.StartsWith("prop_am_construction_chute_01b_",StringComparison.Ordinal)||auditName.StartsWith("prop_am_electricbox_18a_",StringComparison.Ordinal));
					if(audit)DXMan.CaptureDrawAudit(context,CurrentFrame,auditName,bucket.ID.ToString(),"before",CurrentShaderState.ToString(),singleSampleClip);
					bool rendered;
					if(audit && (Environment.GetEnvironmentVariable("VANTA_DIAGNOSTIC_FORWARD_UNBLENDED")=="all" || (Environment.GetEnvironmentVariable("VANTA_DIAGNOSTIC_FORWARD_UNBLENDED")=="1" &&
						(auditName=="prop_am_fence_wire_01a_g01_sh01" || auditName=="prop_am_fence_wire_01a_g02_sh02" || auditName=="prop_am_construction_chute_01b_g01_sh01"))))
					{
						using var original=context.OutputMerger.GetBlendState(out var factor,out int mask);
						var desc=original.Description;
						desc.RenderTarget[0].IsBlendEnabled=false; // preserve A2C, mask and write channels.
						using var sourceOnly=new BlendState(Device,desc);
						try{
							context.OutputMerger.SetBlendState(sourceOnly,factor,unchecked((uint)mask));
							rendered=shader.Render(context,view,ref reference);
							DXMan.CaptureDrawAudit(context,CurrentFrame,auditName,bucket.ID.ToString(),"after",CurrentShaderState.ToString(),singleSampleClip);
						}finally{context.OutputMerger.SetBlendState(original,factor,unchecked((uint)mask));}
					}
					else if (reference.FadeMask != 0)
					{
						// LOD dissolve: draw into part of each pixel's samples only.
						context.OutputMerger.SetBlendState(RenderStates.GetBS(CurrentShaderState.BlendState), null, reference.FadeMask);
						try { rendered=shader.Render(context, view, ref reference); }
						finally { context.OutputMerger.SetBlendState(RenderStates.GetBS(CurrentShaderState.BlendState)); }
					}
					else
					{
						rendered=shader.Render(context, view, ref reference);
						if(audit)DXMan.CaptureDrawAudit(context,CurrentFrame,auditName,bucket.ID.ToString(),"after",CurrentShaderState.ToString(),singleSampleClip);
					}
					if (rendered)
					{
						RenderedMeshesStat.IncrementCounter();
					}
					else
					{
						result = false;
					}
				}
				if (!shader.EndBucket(context, view))
				{
					result = false;
				}
			}
			finally
			{
				if (sortedTranslucency)
					view.Params.Shading = originalShading;
			}
		}
		return result;
	}

	private static void SortTranslucentMeshes(RenderList<RenderableMeshInst> meshes)
	{
		// Stable insertion sort for the small batch of standalone glass panes.
		// Right-handed camera space places farther surfaces at more negative Z.
		for (int i = 1; i < meshes.Count; i++)
		{
			var mesh = meshes[i];
			float depth = TranslucentDepth(in mesh);
			int j = i - 1;
			while (j >= 0 && (meshes[j].Inst.Projection > mesh.Inst.Projection ||
				(meshes[j].Inst.Projection == mesh.Inst.Projection && TranslucentDepth(in meshes[j]) > depth)))
			{
				meshes[j + 1] = meshes[j];
				j--;
			}
			meshes[j + 1] = mesh;
		}
	}

	private static float TranslucentDepth(in RenderableMeshInst mesh)
		=> Vector3.Transform(mesh.Mesh.Mesh.BoundingBox.Center, mesh.Inst.WorldViewMatrix).Z;

	private void RenderFinalPass(DeviceContext context)
	{
		SetShaderState(context, in ShaderState.SolidNoDepth, force: true);
		if (HDRScene != null)
		{
			if ((DeferredScene?.SSAASampleCount ?? 1) > 1)
			{
				HDRScene.SetPrimary(context);
				DeferredScene.SSAAPass(this, context);
			}
			HDRScene.Render(this, CurrentElapsedTime, DeferredScene);
		}
		else if (DeferredScene != null)
		{
			SetFinalOutputRenderTarget(context);
			DeferredScene.SSAAPass(this, context);
		}
		if (Upscaler != null)
		{
			Upscaler.Process(context);
		}
	}

	public void SetViewRenderTarget(DeviceContext context, RenderableSceneView view, bool clear = true)
	{
		bool flag = view.Type == SceneViewType.Screen;
		if (view.Type == SceneViewType.Overlay || (flag && view.HDRScene == null && view.DeferredScene == null))
		{
			DXMan.SetDefaultRenderTarget(context);
			return;
		}
		if (clear && !flag)
		{
			view.ClearRenderTargets(context);
		}
		view.SetPrimaryRenderTarget(context);
	}

	public void SetSceneColourRenderTarget(DeviceContext context, RenderableSceneView view)
	{
		if (view.DeferredScene != null)
		{
			view.DeferredScene?.SetSceneColour(context);
		}
		else
		{
			SetViewRenderTarget(context, view, clear: false);
		}
	}

	public void SetSceneColourRenderTargetPostMS(DeviceContext context, RenderableSceneView view, bool clear = true, bool msfallback = false)
	{
		int num = ((view.SampleCount < 1) ? MultiSampleCount.GetInt() : view.SampleCount);
		if (msfallback && num <= 1)
		{
			SetSceneColourRenderTarget(context, view);
			return;
		}
		PostScene postScene = view.PostScene;
		if (postScene == null)
		{
			SetSceneColourRenderTarget(context, view);
			return;
		}
		postScene.SetPrimaryMSWithSceneDepthMS(context, view);
		if (clear)
		{
			postScene.ClearPrimaryMS(context);
		}
	}

	public void SetSceneColourRenderTargetPostMSResolve(DeviceContext context, RenderableSceneView view, bool msfallback = false)
	{
		int num = ((view.SampleCount < 1) ? MultiSampleCount.GetInt() : view.SampleCount);
		if (!msfallback || num > 1)
		{
			view.PostScene?.RenderPrimaryMSToSceneColour(context, view);
		}
	}

	public void SetFinalOutputRenderTarget(DeviceContext context)
	{
		if (Upscaler != null)
		{
			Upscaler.SetPrimaryRenderTarget(context);
		}
		else
		{
			DXMan.SetDefaultRenderTarget(context);
		}
	}

	public void CopyDirect(DeviceContext context, ShaderResourceView from)
	{
		CommonShaders commonShaders = CommonShaders;
		RenderableMesh fullscreenQuad = RenderShapes.FullscreenQuad;
		SetShaderState(context, in ShaderState.SolidNoBlendNoDepth, force: true);
		context.VertexShader.Set(commonShaders.EmptyVS.Shader);
		context.PixelShader.Set(commonShaders.CopyDirectPS.Shader);
		context.PixelShader.SetShaderResource(0, from);
		context.InputAssembler.InputLayout = commonShaders.EmptyVS.GetInputLayout(Device, fullscreenQuad.VertexLayout);
		fullscreenQuad.Render(context);
	}

	public void CopyDirectMS(DeviceContext context, ShaderResourceView from)
	{
		CommonShaders commonShaders = CommonShaders;
		RenderableMesh fullscreenQuad = RenderShapes.FullscreenQuad;
		SetShaderState(context, in ShaderState.SolidNoBlendNoDepth, force: true);
		context.VertexShader.Set(commonShaders.EmptyVS.Shader);
		context.PixelShader.Set(commonShaders.CopyDirectPSMS.Shader);
		context.PixelShader.SetShaderResource(0, from);
		context.InputAssembler.InputLayout = commonShaders.EmptyVS.GetInputLayout(Device, fullscreenQuad.VertexLayout);
		fullscreenQuad.Render(context);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void SetShaderState(DeviceContext context, in ShaderState state)
	{
		if (state.PackedVal != CurrentShaderState.PackedVal)
		{
			if (state.RasterState != CurrentShaderState.RasterState)
			{
				context.Rasterizer.State = RenderStates.GetRS(state.RasterState);
				CurrentShaderState.RasterState = state.RasterState;
				CurrentShaderState.UpdatePackedVal();
			}
			if (state.BlendState != CurrentShaderState.BlendState)
			{
				context.OutputMerger.SetBlendState(RenderStates.GetBS(state.BlendState));
				CurrentShaderState.BlendState = state.BlendState;
				CurrentShaderState.UpdatePackedVal();
			}
			if (state.DepthState != CurrentShaderState.DepthState)
			{
				context.OutputMerger.SetDepthStencilState(RenderStates.GetDS(state.DepthState));
				CurrentShaderState.DepthState = state.DepthState;
				CurrentShaderState.UpdatePackedVal();
			}
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void SetShaderState(DeviceContext context, in ShaderState state, bool force)
	{
		if (!force)
		{
			SetShaderState(context, in state);
			return;
		}
		context.Rasterizer.State = RenderStates.GetRS(state.RasterState);
		context.OutputMerger.SetBlendState(RenderStates.GetBS(state.BlendState));
		context.OutputMerger.SetDepthStencilState(RenderStates.GetDS(state.DepthState));
		CurrentShaderState = state;
	}
}
