using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using System.Threading;
using Vanta.Core.Rendering;
using Vanta.Core.Utilities;
using SharpDX.Direct3D11;

namespace Vanta.Core.Engine;

public class LevelRender
{
	public struct StreamUpdateResult
	{
		public RenderablePiece[] AddPieces;

		public RenderableEntity[] AddEntities;

		public RenderableTexture[] AddTextures;

		public RenderablePiece[] RemPieces;

		public RenderableEntity[] RemEntities;

		public RenderableTexture[] RemTextures;

		public bool HasValue
		{
			get
			{
				if (AddPieces == null && AddEntities == null && AddTextures == null && RemPieces == null && RemEntities == null)
				{
					return RemTextures != null;
				}
				return true;
			}
		}
	}

	public Level Level;

	public List<Entity> Entities = new List<Entity>();

	public List<int> MainViewInsts = new List<int>();

	public List<int> ShadowViewInsts = new List<int>();

	public List<int> EnvmapViewInsts = new List<int>();

	public RenderableInst[] Insts;

	public Dictionary<Entity, int> EntityLookup = new Dictionary<Entity, int>();

	public int InstCount;

	public int FirstStreamInst;

	public long MainFrame;

	public long StreamFrame;

	public List<Entity> StreamRenderEntities = new List<Entity>();

	public SimpleCache<Piece, RenderablePiece> StreamPieceCache = new SimpleCache<Piece, RenderablePiece>();

	public SimpleCache<Entity, RenderableEntity> StreamEntityCache = new SimpleCache<Entity, RenderableEntity>();

	public SimpleCache<Texture, RenderableTexture> StreamTextureCache = new SimpleCache<Texture, RenderableTexture>();

	public ConcurrentQueue<StreamUpdateResult> StreamResults = new ConcurrentQueue<StreamUpdateResult>();

	public Dictionary<Piece, RenderablePiece> MainPieces = new Dictionary<Piece, RenderablePiece>();

	public Dictionary<Entity, RenderableEntity> MainEntities = new Dictionary<Entity, RenderableEntity>();

	public Dictionary<Texture, RenderableTexture> MainTextures = new Dictionary<Texture, RenderableTexture>();

	public Dictionary<Texture, RenderableTexture> MainAddTextures = new Dictionary<Texture, RenderableTexture>();

	public Dictionary<Piece, RenderablePiece> MainRemPieces = new Dictionary<Piece, RenderablePiece>();

	public Dictionary<Entity, RenderableEntity> MainRemEntities = new Dictionary<Entity, RenderableEntity>();

	public Dictionary<Texture, RenderableTexture> MainRemTextures = new Dictionary<Texture, RenderableTexture>();

	public HashSet<RenderablePiece> MainDeferRemPieces = new HashSet<RenderablePiece>();

	public HashSet<RenderableEntity> MainDeferRemEntities = new HashSet<RenderableEntity>();

	public HashSet<RenderableTexture> MainDeferRemTextures = new HashSet<RenderableTexture>();

	public List<Entity> SyncEntities = new List<Entity>();

	public List<RenderableEntity> SyncUpdateEntities = new List<RenderableEntity>();

	public List<RenderableEntity> SyncUpdateEntityUVs = new List<RenderableEntity>();

	public List<RenderableEntity> SyncUpdateEntityLights = new List<RenderableEntity>();

	public List<RenderableEntity> SyncUpdateEntityShaders = new List<RenderableEntity>();

	public List<RenderableEntity> SyncUpdateEntityBatches = new List<RenderableEntity>();

	public List<(RenderableEntity, RenderablePiece)> SyncUpdateEntitySkeletons = new List<(RenderableEntity, RenderablePiece)>();

	public List<RenderablePiece> SyncUpdatePieces = new List<RenderablePiece>();

	public List<RenderablePiece> SyncUpdatePieceBatches = new List<RenderablePiece>();

	public List<RenderablePiece> SyncUpdatePieceSkeletons = new List<RenderablePiece>();

	public List<RenderableMesh> SyncUpdateMeshes = new List<RenderableMesh>();

	public long StreamPieceVramDelta;

	public long StreamEntityVramDelta;

	public long StreamTextureVramDelta;

	public int StreamPieceCount;

	public int StreamEntityCount;

	public int StreamTextureCount;

	public LevelRender(Level level)
	{
		Level = level;
	}

    // Only explicit author-owned meshes from the fixed Level.Entities collection.
    // Register before creating renderables, or at the same synchronized frame boundary.
    private readonly List<TerrainWorldPageBinding> authoredTerrainPages = new();

    /// <summary>Admission budget for active authored page table/atlas snapshots in this level.
    /// Old cache entries, worker data and feedback staging are not included in this estimate.</summary>
    public long AuthoredTerrainTextureBudgetBytes {get;set;}=128L*1024*1024;
    public long AuthoredTerrainReservedTextureBytes
    {
        get
        {
            long sum=0;
            foreach(var binding in authoredTerrainPages)sum+=binding.ReservedTextureBytes;
            return sum;
        }
    }

    public TerrainWorldPageBinding RegisterAuthoredTerrainPages(Entity entity, Mesh mesh,
        Vector2 worldMin, Vector2 worldMax, float demandRadius, int requestsPerFrame,
        int columns, int rows, int pageSize, int residentLimit, int maxInFlight,
        Func<int,int,CancellationToken,Task<TerrainPreviewPage>> source)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(mesh);
        if (!Level.Entities.Contains(entity) || entity.Batch!=null || entity.BatchLod!=null
            || mesh.FilePack!=null || !OwnsMesh(entity,mesh))
            throw new ArgumentException("Register a uniquely owned, fixed authored terrain mesh.");
        foreach(var existing in authoredTerrainPages)
            if(ReferenceEquals(existing.Mesh,mesh))
                throw new ArgumentException("Terrain mesh already has a page binding.");
        foreach(var other in Level.Entities)
            if(other!=null && !ReferenceEquals(other,entity) && OwnsMesh(other,mesh))
                throw new ArgumentException("A shared mesh cannot have per-entity terrain residency.");
        long reserved=TerrainPreviewPages.EstimateResidentTextureBytes(columns,rows,pageSize,residentLimit);
        if(AuthoredTerrainTextureBudgetBytes<0 || reserved>AuthoredTerrainTextureBudgetBytes-AuthoredTerrainReservedTextureBytes)
            throw new InvalidOperationException("Authored terrain active texture budget exceeded for this level.");
        var binding=new TerrainWorldPageBinding(entity,mesh,worldMin,worldMax,demandRadius,requestsPerFrame,
            columns,rows,pageSize,residentLimit,maxInFlight,source);
        authoredTerrainPages.Add(binding);
        return binding;
    }

    private static bool OwnsMesh(Entity entity,Mesh mesh)
    {
        var models=entity?.Piece?.AllModels;
        if(models==null)return false;
        foreach(var model in models)
            if(model?.Meshes!=null)
                foreach(var candidate in model.Meshes)
                    if(ReferenceEquals(candidate,mesh))return true;
        return false;
    }

    /// <summary>Called by Renderer.SceneThreadSync, before the fixed-mesh cache is refreshed.</summary>
    public void SyncAuthoredTerrainPages(Camera camera,Renderer renderer=null)
    {
        for(int i=authoredTerrainPages.Count-1;i>=0;i--)
        {
            var binding=authoredTerrainPages[i];
            if(!Level.Entities.Contains(binding.Entity) || !OwnsMesh(binding.Entity,binding.Mesh) || !binding.IsAttached)
            {
                authoredTerrainPages.RemoveAt(i);
                binding.Stop(evict:true);
                continue;
            }
            bool shared=false;
            foreach(var other in Level.Entities)
                if(other!=null && !ReferenceEquals(other,binding.Entity) && OwnsMesh(other,binding.Mesh))
                { shared=true; break; }
            if(shared)
            {
                authoredTerrainPages.RemoveAt(i);
                binding.Fail(new InvalidOperationException("The authored terrain mesh is now shared."));
                continue;
            }
            try { binding.SyncAutomaticGpuFeedback(renderer,camera);binding.Sync(camera); }
            catch(Exception error) when(error is ArgumentException or InvalidOperationException)
            {
                // A bad authored source or invalidated binding must not fail the entire scene.
                authoredTerrainPages.RemoveAt(i);
                binding.Fail(error);
            }
        }
    }

    /// <summary>Explicit removal at the synchronized frame boundary; cancel and evict.</summary>
    public bool UnregisterAuthoredTerrainPages(TerrainWorldPageBinding binding)
    {
        if(!authoredTerrainPages.Remove(binding))return false;
        binding.Stop(evict:true);
        return true;
    }
	public void GetEntities(SceneViewProjection proj)
	{
		if (proj.View.ViewEntities != null)
		{
			foreach (Entity viewEntity in proj.View.ViewEntities)
			{
				if (EntityLookup.TryGetValue(viewEntity, out var value))
				{
					proj.CullOrAddEntity(viewEntity, value);
				}
			}
			return;
		}
		List<int> list = proj.View.Type switch
		{
			SceneViewType.ShadowMap => ShadowViewInsts, 
			SceneViewType.EnviroMap => EnvmapViewInsts, 
			_ => MainViewInsts, 
		};
		for (int i = 0; i < list.Count; i++)
		{
			int index = list[i];
			proj.CullOrAddEntity(Entities[index], index);
		}
	}

	public void Update()
	{
		MainFrame++;
		Entities.Clear();
		MainViewInsts.Clear();
		ShadowViewInsts.Clear();
		EnvmapViewInsts.Clear();
		EntityLookup.Clear();
		SyncEntities.Clear();
		SyncUpdateEntities.Clear();
		SyncUpdateEntityUVs.Clear();
		SyncUpdateEntityLights.Clear();
		SyncUpdateEntityShaders.Clear();
		SyncUpdateEntityBatches.Clear();
		SyncUpdateEntitySkeletons.Clear();
		SyncUpdatePieces.Clear();
		SyncUpdatePieceBatches.Clear();
		SyncUpdatePieceSkeletons.Clear();
		SyncUpdateMeshes.Clear();
		MainAddTextures.Clear();
		MainRemPieces.Clear();
		MainRemEntities.Clear();
		MainRemTextures.Clear();
		foreach (RenderablePiece mainDeferRemPiece in MainDeferRemPieces)
		{
			MainRemPieces[mainDeferRemPiece.Item] = mainDeferRemPiece;
		}
		foreach (RenderableEntity mainDeferRemEntity in MainDeferRemEntities)
		{
			MainRemEntities[mainDeferRemEntity.Item] = mainDeferRemEntity;
		}
		foreach (RenderableTexture mainDeferRemTexture in MainDeferRemTextures)
		{
			MainRemTextures[mainDeferRemTexture.Item] = mainDeferRemTexture;
		}
		MainDeferRemPieces.Clear();
		MainDeferRemEntities.Clear();
		MainDeferRemTextures.Clear();
		StreamUpdateResult result;
		while (StreamResults.TryDequeue(out result))
		{
			if (result.AddPieces != null)
			{
				RenderablePiece[] addPieces = result.AddPieces;
				foreach (RenderablePiece renderablePiece in addPieces)
				{
					MainPieces[renderablePiece.Item] = renderablePiece;
				}
			}
			if (result.AddEntities != null)
			{
				RenderableEntity[] addEntities = result.AddEntities;
				foreach (RenderableEntity renderableEntity in addEntities)
				{
					MainEntities[renderableEntity.Item] = renderableEntity;
				}
			}
			if (result.AddTextures != null)
			{
				RenderableTexture[] addTextures = result.AddTextures;
				foreach (RenderableTexture renderableTexture in addTextures)
				{
					MainTextures[renderableTexture.Item] = renderableTexture;
					MainAddTextures[renderableTexture.Item] = renderableTexture;
				}
			}
			if (result.RemPieces != null)
			{
				RenderablePiece[] addPieces = result.RemPieces;
				foreach (RenderablePiece renderablePiece2 in addPieces)
				{
					MainRemPieces[renderablePiece2.Item] = renderablePiece2;
				}
			}
			if (result.RemEntities != null)
			{
				RenderableEntity[] addEntities = result.RemEntities;
				foreach (RenderableEntity renderableEntity2 in addEntities)
				{
					MainRemEntities[renderableEntity2.Item] = renderableEntity2;
				}
			}
			if (result.RemTextures != null)
			{
				RenderableTexture[] addTextures = result.RemTextures;
				foreach (RenderableTexture renderableTexture2 in addTextures)
				{
					MainRemTextures[renderableTexture2.Item] = renderableTexture2;
				}
			}
		}
		foreach (Entity entity3 in Level.Entities)
		{
			if (entity3 != null && entity3.Enabled && entity3.Piece != null && entity3.Piece.Enabled)
			{
				Entities.Add(entity3);
			}
		}
		if (Level.TempEntities != null)
		{
			foreach (Entity tempEntity in Level.TempEntities)
			{
				if (tempEntity != null && tempEntity.Enabled && tempEntity.Piece != null && tempEntity.Piece.Enabled)
				{
					Entities.Add(tempEntity);
				}
			}
		}
		FirstStreamInst = Entities.Count;
		if (Level is StreamingLevelBase streamingLevelBase)
		{
			foreach (Entity item in streamingLevelBase.StreamEntities.ActiveSet)
			{
				if (item == null || !item.Enabled || item.Piece == null || !item.Piece.Enabled)
				{
					continue;
				}
				item.CurrentDistance = item.StreamingDistance;
				if (item.Batch?.Lods != null)
				{
					for (int j = 0; j < item.Batch.Lods.Length; j++)
					{
						EntityBatchLod entityBatchLod = item.Batch.Lods[j];
						if (entityBatchLod?.RenderEntity != null)
						{
							entityBatchLod.RenderEntity.CurrentDistance = item.CurrentDistance;
							Entities.Add(entityBatchLod.RenderEntity);
						}
					}
				}
				else
				{
					Entities.Add(item);
				}
			}
		}
		InstCount = Entities.Count;
		if (InstCount == 0)
		{
			Insts = null;
			return;
		}
		ArrayUtil.Expand(ref Insts, Entities.Count);
		Array.Clear(Insts);
		for (int k = 0; k < Entities.Count; k++)
		{
			Entity entity = Entities[k];
			Piece piece = entity.Piece;
			ref RenderableInst reference = ref Insts[k];
			reference.EntityRef = entity;
			if (entity.RenderInMainView)
			{
				MainViewInsts.Add(k);
			}
			if (entity.RenderInShadowView)
			{
				ShadowViewInsts.Add(k);
			}
			if (entity.RenderInEnvmapView)
			{
				EnvmapViewInsts.Add(k);
			}
			EntityLookup[entity] = k;
			if (k < FirstStreamInst)
			{
				continue;
			}
			if (piece != null)
			{
				MainPieces.TryGetValue(piece, out reference.Piece);
			}
			MainEntities.TryGetValue(entity, out reference.Entity);
			reference.IsStreamed = true;
			reference.AllOk = reference.Piece != null && piece != null && piece.Enabled;
			if (entity.RequireRenderThreadSync)
			{
				SyncEntities.Add(entity);
			}
			RenderableEntity entity2 = reference.Entity;
			if (entity2 != null)
			{
				if (entity.UpdateRenderable)
				{
					SyncUpdateEntities.Add(entity2);
				}
				if (entity2.AnimateUVW != null)
				{
					SyncUpdateEntityUVs.Add(entity2);
				}
				if (entity2.Lights != null)
				{
					SyncUpdateEntityLights.Add(entity2);
				}
				if (entity2.ShaderOverride != null)
				{
					SyncUpdateEntityShaders.Add(entity2);
				}
				if (entity2.BatchLod != null)
				{
					if (entity.BatchLod != null && entity.BatchLod.UpdateRequired)
					{
						SyncUpdateEntityBatches.Add(entity2);
					}
				}
				else if (entity2.Batch != null && entity.Batch != null && entity.Batch.UpdateRequired)
				{
					SyncUpdateEntityBatches.Add(entity2);
				}
				if (reference.Piece?.AllRigs != null)
				{
					SyncUpdateEntitySkeletons.Add((entity2, reference.Piece));
				}
				else if (entity2.Skeleton != null)
				{
					Skeleton skeleton = entity2.Skeleton?.Skeleton;
					if (skeleton != null && (skeleton.AnimateRenderables || skeleton.UpdateThisFrame))
					{
						SyncUpdateEntitySkeletons.Add((entity2, reference.Piece));
					}
				}
			}
			if (MainRemEntities.Remove(entity, out var value))
			{
				MainDeferRemEntities.Add(value);
			}
			if (piece == null || !MainRemPieces.Remove(piece, out var value2))
			{
				continue;
			}
			MainDeferRemPieces.Add(value2);
			Model[] allModels = piece.AllModels;
			if (allModels == null)
			{
				continue;
			}
			Model[] array = allModels;
			for (int i = 0; i < array.Length; i++)
			{
				Mesh[] array2 = array[i]?.Meshes;
				if (array2 == null)
				{
					continue;
				}
				Mesh[] array3 = array2;
				for (int l = 0; l < array3.Length; l++)
				{
					Texture[] array4 = array3[l]?.Textures;
					if (array4 == null)
					{
						continue;
					}
					Texture[] array5 = array4;
					foreach (Texture texture in array5)
					{
						if (texture != null && MainRemTextures.Remove(texture, out var value3))
						{
							MainDeferRemTextures.Add(value3);
						}
					}
				}
			}
		}
	}

	public void PreRender()
	{
		foreach (KeyValuePair<Piece, RenderablePiece> mainPiece in MainPieces)
		{
			Piece key = mainPiece.Key;
			RenderablePiece value = mainPiece.Value;
			if (value == null || !value.IsLoaded)
			{
				continue;
			}
			if (key.UpdateThisFrame)
			{
				SyncUpdatePieces.Add(value);
			}
			RenderableMesh[] allMeshes = value.AllMeshes;
			if (allMeshes != null)
			{
				RenderableMesh[] array = allMeshes;
				foreach (RenderableMesh renderableMesh in array)
				{
					Mesh mesh = renderableMesh?.Mesh;
					if (mesh != null && mesh.UpdateThisFrame)
					{
						SyncUpdateMeshes.Add(renderableMesh);
					}
				}
			}
			RenderableBatch[] allBatches = value.AllBatches;
			if (allBatches != null)
			{
				RenderableBatch[] array2 = allBatches;
				for (int i = 0; i < array2.Length; i++)
				{
					ModelBatch modelBatch = array2[i]?.ModelBatch;
					if (modelBatch != null && modelBatch.UpdateThisFrame)
					{
						SyncUpdatePieceBatches.Add(value);
						break;
					}
				}
			}
			Skeleton skeleton = value.Skeleton?.Skeleton;
			RenderableSkeleton[] allRigs = value.AllRigs;
			if (skeleton != null && (skeleton.AnimateRenderables || skeleton.UpdateThisFrame))
			{
				SyncUpdatePieceSkeletons.Add(value);
			}
			else
			{
				if (allRigs == null)
				{
					continue;
				}
				RenderableSkeleton[] array3 = allRigs;
				for (int i = 0; i < array3.Length; i++)
				{
					skeleton = array3[i]?.Rig?.Skeleton;
					if (skeleton != null && (skeleton.AnimateRenderables || skeleton.UpdateThisFrame))
					{
						SyncUpdatePieceSkeletons.Add(value);
						break;
					}
				}
			}
		}
	}

	public void StreamingUpdate()
	{
		if (!(Level is StreamingLevelBase { Scene: var scene } streamingLevelBase))
		{
			return;
		}
		Renderer renderer = scene?.SceneMan?.Renderer;
		if (renderer == null)
		{
			return;
		}
		Device device = renderer.Device;
		if (device == null)
		{
			return;
		}
		StreamFrame++;
		StreamPieceCache.BeginFrame();
		StreamEntityCache.BeginFrame();
		StreamTextureCache.BeginFrame();
		StreamRenderEntities.Clear();
		foreach (Entity item2 in streamingLevelBase.StreamEntities.CurrentSet)
		{
			if (item2 == null || !item2.Enabled)
			{
				continue;
			}
			item2.CurrentDistance = item2.StreamingDistance;
			if (item2.Batch?.Lods != null)
			{
				for (int i = 0; i < item2.Batch.Lods.Length; i++)
				{
					EntityBatchLod entityBatchLod = item2.Batch.Lods[i];
					if (entityBatchLod?.RenderEntity != null)
					{
						entityBatchLod.RenderEntity.CurrentDistance = item2.CurrentDistance;
						StreamRenderEntities.Add(entityBatchLod.RenderEntity);
					}
				}
			}
			else
			{
				StreamRenderEntities.Add(item2);
			}
		}
		foreach (Entity streamRenderEntity in StreamRenderEntities)
		{
			Entity key = streamRenderEntity;
			Piece key2 = key.Piece;
			if (key2 != null && key2.Enabled)
			{
				if (!StreamPieceCache.TryGet(in key2, out var val))
				{
					val = new RenderablePiece();
					val.Init(key2);
					val.Load(device);
					val.IsLoaded = true;
					Interlocked.Add(ref StreamPieceVramDelta, val.DataSize);
					StreamPieceCache.Create(in key2, in val);
				}
				if (val.LastStreamFrame != StreamFrame)
				{
					val.LastStreamFrame = StreamFrame;
					RenderableMesh[] allMeshes = val.AllMeshes;
					if (allMeshes != null)
					{
						foreach (RenderableMesh renderableMesh in allMeshes)
						{
							Mesh mesh = renderableMesh.Mesh;
							if (mesh.Textures == null)
							{
								continue;
							}
							for (int k = 0; k < mesh.Textures.Length; k++)
							{
								Texture key3 = mesh.Textures[k];
								if (key3 != null && (key3.Data != null || key3.SourceView != null))
								{
									if (!StreamTextureCache.TryGet(in key3, out var val2))
									{
										val2 = new RenderableTexture();
										val2.Init(key3);
										val2.Load(device);
										val2.IsLoaded = true;
										Interlocked.Add(ref StreamTextureVramDelta, val2.DataSize);
										StreamTextureCache.Create(in key3, in val2);
									}
									val2.LastStreamFrame = StreamFrame;
									renderableMesh.Textures[k] = val2;
								}
							}
						}
					}
				}
			}
			if (key.NeedsRenderable)
			{
				if (!StreamEntityCache.TryGet(in key, out var val3))
				{
					val3 = new RenderableEntity();
					val3.Init(key);
					val3.Load(device);
					val3.IsLoaded = true;
					Interlocked.Add(ref StreamEntityVramDelta, val3.DataSize);
					StreamEntityCache.Create(in key, in val3);
				}
				val3.LastStreamFrame = StreamFrame;
			}
		}
		StreamPieceCache.UpdateAddedRemoved();
		StreamEntityCache.UpdateAddedRemoved();
		StreamTextureCache.UpdateAddedRemoved();
		StreamUpdateResult item = new StreamUpdateResult
		{
			AddPieces = StreamPieceCache.GetAddedArray(),
			AddEntities = StreamEntityCache.GetAddedArray(),
			AddTextures = StreamTextureCache.GetAddedArray(),
			RemPieces = StreamPieceCache.GetRemovedArray(),
			RemEntities = StreamEntityCache.GetRemovedArray(),
			RemTextures = StreamTextureCache.GetRemovedArray()
		};
		if (item.HasValue)
		{
			StreamResults.Enqueue(item);
		}
		StreamPieceCache.ClearAddedRemoved();
		StreamEntityCache.ClearAddedRemoved();
		StreamTextureCache.ClearAddedRemoved();
	}

	public void RenderThreadSync()
	{
		Renderer renderer = Level.Scene?.SceneMan?.Renderer;
		if (renderer == null)
		{
			return;
		}
		Device device = renderer.Device;
		if (device == null)
		{
			return;
		}
		DeviceContext deviceContext = renderer.DeviceContext;
		if (deviceContext == null)
		{
			return;
		}
		RenderableCache renderableCache = renderer.RenderableCache;
		if (renderableCache == null)
		{
			return;
		}
		foreach (Entity syncEntity in SyncEntities)
		{
			if (syncEntity.RequireRenderThreadSync)
			{
				syncEntity.RequireRenderThreadSync = false;
				syncEntity.RenderThreadSync();
			}
		}
		foreach (RenderableEntity syncUpdateEntity in SyncUpdateEntities)
		{
			if (syncUpdateEntity.IsLoaded)
			{
				syncUpdateEntity.Item.UpdateRenderable = false;
				Interlocked.Add(ref StreamEntityVramDelta, -syncUpdateEntity.DataSize);
				syncUpdateEntity.Unload();
				syncUpdateEntity.Init(syncUpdateEntity.Item);
				syncUpdateEntity.Load(device);
				Interlocked.Add(ref StreamEntityVramDelta, syncUpdateEntity.DataSize);
			}
		}
		foreach (RenderableEntity syncUpdateEntityLight in SyncUpdateEntityLights)
		{
			if (syncUpdateEntityLight.IsLoaded)
			{
				syncUpdateEntityLight.UpdateLights(renderableCache);
			}
		}
		foreach (RenderableEntity syncUpdateEntityShader in SyncUpdateEntityShaders)
		{
			if (syncUpdateEntityShader.IsLoaded)
			{
				syncUpdateEntityShader.ShaderOverride = syncUpdateEntityShader.Item.ShaderOverride;
			}
		}
		foreach (RenderableEntity syncUpdateEntityBatch in SyncUpdateEntityBatches)
		{
			if (syncUpdateEntityBatch.IsLoaded)
			{
				syncUpdateEntityBatch.UpdateBatch(deviceContext);
			}
		}
		foreach (var syncUpdateEntitySkeleton in SyncUpdateEntitySkeletons)
		{
			if (syncUpdateEntitySkeleton.Item1.IsLoaded)
			{
				syncUpdateEntitySkeleton.Item1.UpdateSkeleton(renderer, syncUpdateEntitySkeleton.Item2);
			}
		}
		foreach (RenderableEntity syncUpdateEntityUV in SyncUpdateEntityUVs)
		{
			if (syncUpdateEntityUV.IsLoaded)
			{
				syncUpdateEntityUV.UpdateAnimateUVW();
			}
		}
		foreach (RenderablePiece syncUpdatePiece in SyncUpdatePieces)
		{
			if (syncUpdatePiece.IsLoaded)
			{
				syncUpdatePiece.Item.UpdateThisFrame = false;
				Interlocked.Add(ref StreamPieceVramDelta, -syncUpdatePiece.DataSize);
				syncUpdatePiece.Unload();
				syncUpdatePiece.Init(syncUpdatePiece.Item);
				syncUpdatePiece.Load(device);
				Interlocked.Add(ref StreamPieceVramDelta, syncUpdatePiece.DataSize);
			}
		}
		foreach (RenderablePiece syncUpdatePieceBatch in SyncUpdatePieceBatches)
		{
			if (syncUpdatePieceBatch.IsLoaded)
			{
				syncUpdatePieceBatch.UpdateBatches(device);
			}
		}
		foreach (RenderablePiece syncUpdatePieceSkeleton in SyncUpdatePieceSkeletons)
		{
			if (syncUpdatePieceSkeleton.IsLoaded)
			{
				syncUpdatePieceSkeleton.UpdateSkeleton(renderer);
			}
		}
		foreach (RenderableMesh syncUpdateMesh in SyncUpdateMeshes)
		{
			renderer.UpdatedMeshes.Add(syncUpdateMesh.Mesh);
			syncUpdateMesh.Update(device);
			Texture[] textures = syncUpdateMesh.Mesh.Textures;
			if (textures == null || syncUpdateMesh.Textures == null)
			{
				continue;
			}
			for (int i = 0; i < textures.Length; i++)
			{
				Texture texture = textures[i];
				if (texture != null)
				{
					MainTextures.TryGetValue(texture, out syncUpdateMesh.Textures[i]);
				}
			}
		}
		foreach (KeyValuePair<Texture, RenderableTexture> mainAddTexture in MainAddTextures)
		{
			mainAddTexture.Value.Sampler = renderableCache.GetSamplerState(mainAddTexture.Key.Sampler);
		}
		foreach (KeyValuePair<Piece, RenderablePiece> mainRemPiece in MainRemPieces)
		{
			MainPieces.Remove(mainRemPiece.Key);
			RenderablePiece value = mainRemPiece.Value;
			if (value.IsLoaded)
			{
				Interlocked.Add(ref StreamPieceVramDelta, -value.DataSize);
				value.IsLoaded = false;
				value.Unload();
			}
		}
		foreach (KeyValuePair<Entity, RenderableEntity> mainRemEntity in MainRemEntities)
		{
			MainEntities.Remove(mainRemEntity.Key);
			RenderableEntity value2 = mainRemEntity.Value;
			if (value2.IsLoaded)
			{
				Interlocked.Add(ref StreamEntityVramDelta, -value2.DataSize);
				value2.IsLoaded = false;
				value2.Unload();
			}
		}
		foreach (KeyValuePair<Texture, RenderableTexture> mainRemTexture in MainRemTextures)
		{
			MainTextures.Remove(mainRemTexture.Key);
			RenderableTexture value3 = mainRemTexture.Value;
			if (value3.IsLoaded)
			{
				Interlocked.Add(ref StreamTextureVramDelta, -value3.DataSize);
				value3.IsLoaded = false;
				value3.Unload();
			}
		}
		MainRemPieces.Clear();
		MainRemEntities.Clear();
		MainRemTextures.Clear();
		long delta = Interlocked.Exchange(ref StreamPieceVramDelta, 0L);
		long delta2 = Interlocked.Exchange(ref StreamEntityVramDelta, 0L);
		long delta3 = Interlocked.Exchange(ref StreamTextureVramDelta, 0L);
		renderableCache.Pieces.AdjustCacheUseSize(delta);
		renderableCache.Entities.AdjustCacheUseSize(delta2);
		renderableCache.Textures.AdjustCacheUseSize(delta3);
		renderableCache.Pieces.ExtraLoadedCount += MainPieces.Count - StreamPieceCount;
		renderableCache.Entities.ExtraLoadedCount += MainEntities.Count - StreamEntityCount;
		renderableCache.Textures.ExtraLoadedCount += MainTextures.Count - StreamTextureCount;
		StreamPieceCount = MainPieces.Count;
		StreamEntityCount = MainEntities.Count;
		StreamTextureCount = MainTextures.Count;
	}

	public void Dispose()
	{
		foreach(var binding in authoredTerrainPages) binding.Stop(evict:false);
		authoredTerrainPages.Clear();
		RenderableCache renderableCache = (Level.Scene?.SceneMan?.Renderer)?.RenderableCache;
		foreach (KeyValuePair<Piece, RenderablePiece> item in StreamPieceCache.Current)
		{
			RenderablePiece value = item.Value;
			if (value.IsLoaded)
			{
				renderableCache?.Pieces.AdjustCacheUseSize(-value.DataSize);
				value.IsLoaded = false;
				value.Unload();
			}
		}
		foreach (KeyValuePair<Entity, RenderableEntity> item2 in StreamEntityCache.Current)
		{
			RenderableEntity value2 = item2.Value;
			if (value2.IsLoaded)
			{
				renderableCache?.Entities.AdjustCacheUseSize(-value2.DataSize);
				value2.IsLoaded = false;
				value2.Unload();
			}
		}
		foreach (KeyValuePair<Texture, RenderableTexture> item3 in StreamTextureCache.Current)
		{
			RenderableTexture value3 = item3.Value;
			if (value3.IsLoaded)
			{
				renderableCache?.Textures.AdjustCacheUseSize(-value3.DataSize);
				value3.IsLoaded = false;
				value3.Unload();
			}
		}
		if (renderableCache != null)
		{
			renderableCache.Pieces.ExtraLoadedCount -= StreamPieceCount;
			renderableCache.Entities.ExtraLoadedCount -= StreamEntityCount;
			renderableCache.Textures.ExtraLoadedCount -= StreamTextureCount;
		}
		StreamPieceCount = 0;
		StreamEntityCount = 0;
		StreamTextureCount = 0;
		StreamPieceCache.Clear();
		StreamEntityCache.Clear();
		StreamTextureCache.Clear();
		StreamResults.Clear();
		MainPieces.Clear();
		MainEntities.Clear();
		MainAddTextures.Clear();
		MainRemPieces.Clear();
		MainRemEntities.Clear();
		MainRemTextures.Clear();
		MainDeferRemPieces.Clear();
		MainDeferRemEntities.Clear();
		MainDeferRemTextures.Clear();
		SyncEntities.Clear();
		SyncUpdateEntities.Clear();
		SyncUpdateEntityUVs.Clear();
		SyncUpdateEntityLights.Clear();
		SyncUpdateEntityShaders.Clear();
		SyncUpdateEntityBatches.Clear();
		SyncUpdateEntitySkeletons.Clear();
		SyncUpdatePieces.Clear();
		SyncUpdatePieceBatches.Clear();
		SyncUpdatePieceSkeletons.Clear();
		SyncUpdateMeshes.Clear();
		StreamPieceVramDelta = 0L;
		StreamEntityVramDelta = 0L;
		StreamTextureVramDelta = 0L;
		Entities.Clear();
		MainViewInsts.Clear();
		ShadowViewInsts.Clear();
		EnvmapViewInsts.Clear();
		Insts = null;
		EntityLookup.Clear();
	}
}
