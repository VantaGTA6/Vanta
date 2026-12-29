using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Games.GTA6.Integration.Map;
using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6;

/// <summary>
/// Bounded cache for GTA VI map archives, decoded drawables (Pieces), and shared ETPF textures.
/// Keeps memory usage predictable while flying across the 60 m sector grid.
/// </summary>
public partial class GTA6MapFileCache : StreamingCache
{
	public Rpf9FileManager FileManager;

	private readonly bool _decodeEditableCollision;
	private readonly bool _decodeDynamicPreview;

	public int MaxCachedPieces { get; set; } = 8192;
	public int MaxCachedTextures { get; set; } = 4096;

	private readonly Dictionary<string, Rpf9File> _archives = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<string, (Piece Piece, long LastFrame)> _pieces = new(StringComparer.OrdinalIgnoreCase);
	private readonly HashSet<string> _failedModels = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<ulong, (Texture Tex, long LastFrame)> _textures = new();
	private readonly HashSet<ulong> _failedTextures = new();
	// Small LRU cache for decompressed drawable dictionaries (.#dd) shared by dozens of #member LOD/SLOD models
	private readonly Dictionary<string, (Lazy<(byte[] D1, byte[] D2, Dictionary<string, int> Members)> Data, long LastFrame)> _dictCache = new(StringComparer.OrdinalIgnoreCase);
	// Models are read on several threads (Prefetch): _textures guards the texture tables, _dictCache and _archives themselves.
	private readonly Dictionary<ulong, Lazy<Texture>> _texturesLoading = new();

	/// <summary>At least 16 dictionaries are kept, and more while together they take less than this.</summary>
	public long DictionaryBytes { get; set; }

	public int CachedPieceCount => _pieces.Count;

	private static readonly bool CacheAuditEnabled=Environment.GetEnvironmentVariable("VANTA_DIAGNOSTIC_STATIC_CACHE")=="1";
	private long auditPieceTicks,auditTextureTicks,auditReadTicks,auditDecodeTicks,auditBuildTicks,auditLoads,auditTextureLoads,auditPieceEvictions,auditTextureEvictions;
	private static bool IsStaticProp(Piece piece)=>piece?.Name?.StartsWith("prop_",StringComparison.OrdinalIgnoreCase)==true &&
		piece.Skeleton==null && piece.Collider==null && piece.Navmesh==null;

	// Diagnostic census of retained payloads, not a managed heap size estimate.
	internal object InspectStaticCache(IEnumerable<Entity> pool,IEnumerable<Entity> active,IEnumerable<Entity> current)
	{
		if(!CacheAuditEnabled)return null;
		var propPieces=new HashSet<Piece>(ReferenceEqualityComparer.Instance);
		var otherPieces=new HashSet<Piece>(ReferenceEqualityComparer.Instance);
		var usedPieces=new HashSet<Piece>(ReferenceEqualityComparer.Instance);
		var poolPieces=new HashSet<Piece>(ReferenceEqualityComparer.Instance);
		foreach(var e in active.Concat(current))if(e?.Piece!=null)usedPieces.Add(e.Piece);
		foreach(var e in pool)if(e?.Piece!=null)poolPieces.Add(e.Piece);
		var cachedSet=new HashSet<Piece>(_pieces.Values.Select(x=>x.Piece),ReferenceEqualityComparer.Instance);
		foreach(var piece in cachedSet.Concat(poolPieces).Concat(usedPieces))
			(IsStaticProp(piece)?propPieces:otherPieces).Add(piece);
		var propTextures=new HashSet<Texture>(ReferenceEqualityComparer.Instance);
		var otherTextures=new HashSet<Texture>(ReferenceEqualityComparer.Instance);
		var liveTextures=new HashSet<Texture>(ReferenceEqualityComparer.Instance);
		var arrays=new HashSet<byte[]>(ReferenceEqualityComparer.Instance);
		var geom=new HashSet<Mesh>(ReferenceEqualityComparer.Instance);
		long Geometry(IEnumerable<Piece> ps,HashSet<Texture> tex)
		{
			long n=0;
			foreach(var piece in ps)
			{
				if(piece?.AllModels==null)continue;
				foreach(var m in piece.AllModels)
				foreach(var mesh in m?.Meshes??Array.Empty<Mesh>())
				{
					if(mesh==null)continue;
					if(geom.Add(mesh))n+=(mesh.VertexData?.LongLength??0)+2*(mesh.Indices?.LongLength??0)+(mesh.ShaderInputs?.Data?.LongLength??0);
					foreach(var t in mesh.Textures??Array.Empty<Texture>())if(t!=null)tex.Add(t);
				}
			}
			return n;
		}
		long propGeom=Geometry(propPieces,propTextures);long otherGeom=Geometry(otherPieces,otherTextures);
		Geometry(usedPieces,liveTextures);
		long Bytes(IEnumerable<Texture> ts){arrays.Clear();long n=0;foreach(var t in ts)if(t?.Data!=null&&arrays.Add(t.Data))n+=t.Data.LongLength;return n;}
		var cacheTextures=new HashSet<Texture>(_textures.Values.Select(x=>x.Tex),ReferenceEqualityComparer.Instance);
		var exclusive=propTextures.Where(t=>!otherTextures.Contains(t)).ToArray();
		var inactive=_pieces.Where(x=>IsStaticProp(x.Value.Piece)&&!usedPieces.Contains(x.Value.Piece)&&!poolPieces.Contains(x.Value.Piece)).ToArray();
		return new {Frame=CurrentFrame,PropPieces=propPieces.Count,OtherPieces=otherPieces.Count,PropGeometryBytes=propGeom,OtherGeometryBytes=otherGeom,
			PropTextureObjects=propTextures.Count,OtherTextureObjects=otherTextures.Count,PropExclusiveTextureBytes=Bytes(exclusive),SharedTextureBytes=Bytes(propTextures.Where(otherTextures.Contains)),
			CacheTextureBytes=Bytes(cacheTextures),CacheOnlyTextureBytes=Bytes(cacheTextures.Where(t=>!propTextures.Contains(t)&&!otherTextures.Contains(t))),
			PropTextureOutsideHashCacheBytes=Bytes(exclusive.Where(t=>!cacheTextures.Contains(t))),PropExclusiveInactiveTextureBytes=Bytes(exclusive.Where(t=>!liveTextures.Contains(t))),
			InactivePropCacheEntries=inactive.Length,InactivePropOlderThan4=inactive.Count(x=>x.Value.LastFrame<CurrentFrame-4),
			PoolPiecesNotCached=poolPieces.Count(x=>!cachedSet.Contains(x)),PoolPropPiecesNotCached=poolPieces.Count(x=>IsStaticProp(x)&&!cachedSet.Contains(x)),
			ActivePropPieces=usedPieces.Count(IsStaticProp),PoolPropPieces=poolPieces.Count(IsStaticProp),
			DictBytes=_dictCache.Values.Sum(x=>x.Data.Value.D1.LongLength+x.Data.Value.D2.LongLength),PieceLoads=auditLoads,TextureLoads=auditTextureLoads,
			PieceEvictions=auditPieceEvictions,TextureEvictions=auditTextureEvictions,PieceMs=auditPieceTicks*1000.0/System.Diagnostics.Stopwatch.Frequency,
			TextureMs=auditTextureTicks*1000.0/System.Diagnostics.Stopwatch.Frequency,ReadMs=auditReadTicks*1000.0/System.Diagnostics.Stopwatch.Frequency,
			DecodeMs=auditDecodeTicks*1000.0/System.Diagnostics.Stopwatch.Frequency,BuildMs=auditBuildTicks*1000.0/System.Diagnostics.Stopwatch.Frequency,
			Managed=GC.GetTotalMemory(false),Gen0=GC.CollectionCount(0),Gen1=GC.CollectionCount(1),Gen2=GC.CollectionCount(2)};
	}

	public int CachedTextureCount => _textures.Count;

	public GTA6MapFileCache(Rpf9FileManager fileManager)
		: this(fileManager, false)
	{
	}

	internal GTA6MapFileCache(Rpf9FileManager fileManager, bool decodeEditableCollision, bool decodeDynamicPreview = false)
	{
		FileManager = fileManager;
		_decodeEditableCollision = decodeEditableCollision;
		_decodeDynamicPreview = decodeDynamicPreview;
	}

	public static bool TryParseModelId(string modelId, out string archiveName, out long offset)
		=> TryParseModelId(modelId, out archiveName, out offset, out _);

	public static bool TryParseModelId(string modelId, out string archiveName, out long offset, out string memberName)
	{
		archiveName = null;
		offset = 0;
		memberName = null;
		if (string.IsNullOrEmpty(modelId))
			return false;
		int at = modelId.IndexOf('@');
		if (at <= 0 || at + 1 >= modelId.Length)
			return false;
		int hash = modelId.IndexOf('#', at + 1);
		ReadOnlySpan<char> hexSpan = hash > at
			? modelId.AsSpan(at + 1, hash - at - 1)
			: modelId.AsSpan(at + 1);
		if (!long.TryParse(hexSpan, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out offset))
			return false;
		archiveName = modelId.Substring(0, at);
		if (hash > at && hash + 1 < modelId.Length)
			memberName = modelId.Substring(hash + 1);
		return offset >= 0;
	}

	public Rpf9File GetArchive(string archiveName)
	{
		if (string.IsNullOrEmpty(archiveName))
			return null;
		lock (_archives)
		{
			if (!_archives.TryGetValue(archiveName, out var cached))
				_archives[archiveName] = cached = FindArchive(archiveName);
			return cached;
		}
	}

	private Rpf9File FindArchive(string archiveName)
	{
		string normalized = archiveName.Replace('/', '\\');
		Rpf9File found = null;
		if (FileManager?.AllArchives != null)
		{
			foreach (var a in FileManager.AllArchives)
			{
				if (a is Rpf9File rpf && !rpf.IsRds5Container &&
					string.Equals(rpf.Path, normalized, StringComparison.OrdinalIgnoreCase))
				{
					found = rpf;
					break;
				}
			}
			if (found == null)
			{
				foreach (var a in FileManager.AllArchives)
				{
					if (a is Rpf9File rpf && !rpf.IsRds5Container &&
						(string.Equals(rpf.Name, archiveName, StringComparison.OrdinalIgnoreCase) ||
						 string.Equals(Path.GetFileName(rpf.FilePath), Path.GetFileName(normalized), StringComparison.OrdinalIgnoreCase)))
					{
						found = rpf;
						break;
					}
				}
			}
		}

		if (found == null && !string.IsNullOrEmpty(FileManager?.Folder))
		{
			string direct = Path.Combine(FileManager.Folder, normalized);
			if (File.Exists(direct))
			{
				found = new Rpf9File(direct, normalized)
				{
					IsConsoleTiled = (FileManager.Game as GTA6Game)?.IsConsoleBuild ?? true
				};
			}
		}

		return found;
	}

	public bool IsKnown(string modelId)
	{
		return !string.IsNullOrEmpty(modelId) && (_pieces.ContainsKey(modelId) || _failedModels.Contains(modelId));
	}

	public bool IsFailed(string modelId)
	{
		return !string.IsNullOrEmpty(modelId) && _failedModels.Contains(modelId);
	}

	public bool TryGetCachedPiece(string modelId, out Piece piece)
	{
		if (!string.IsNullOrEmpty(modelId) && _pieces.TryGetValue(modelId, out var entry))
		{
			_pieces[modelId] = (entry.Piece, CurrentFrame);
			piece = entry.Piece;
			return piece != null;
		}
		piece = null;
		return false;
	}

	public Texture TryGetTexture(ulong hash64)
	{
		if (hash64 == 0 || FileManager == null)
			return null;
		Lazy<Texture> loading;
		lock (_textures)
		{
			if (_textures.TryGetValue(hash64, out var cached))
			{
				_textures[hash64] = (cached.Tex, CurrentFrame);
				return cached.Tex;
			}
			if (_failedTextures.Contains(hash64))
				return null;
			// models read at the same time share a texture instead of decoding it twice
			if (!_texturesLoading.TryGetValue(hash64, out loading))
				_texturesLoading[hash64] = loading = new Lazy<Texture>(() => LoadTexture(hash64));
		}
		return loading.Value;
	}

	private Texture LoadTexture(ulong hash64)
	{
		long started=CacheAuditEnabled?System.Diagnostics.Stopwatch.GetTimestamp():0;
		long benchStart=VantaBench.Stamp();
		var tex = FileManager.TryLoadTextureByHash(hash64);
		VantaBench.AddTime("texture.load",benchStart);
		lock (_textures)
		{
			if(CacheAuditEnabled){auditTextureLoads++;auditTextureTicks+=System.Diagnostics.Stopwatch.GetTimestamp()-started;}
			if (tex != null && tex.Width >= 4 && tex.Height >= 4 && tex.Data != null && tex.Data.Length > 0)
			{
				EvictTexturesIfNeeded();
				_textures[hash64] = (tex, CurrentFrame);
			}
			else
			{
				tex = null;
				_failedTextures.Add(hash64);
			}
			_texturesLoading.Remove(hash64);
		}
		return tex;
	}

	private void EvictTexturesIfNeeded()
	{
		if (_textures.Count < MaxCachedTextures)
			return;

		int targetRemove = Math.Max(64, MaxCachedTextures / 8);
		var victims = new List<(ulong Key, long Frame)>(_textures.Count);
		foreach (var kv in _textures)
			victims.Add((kv.Key, kv.Value.LastFrame));
		victims.Sort((a, b) => a.Frame.CompareTo(b.Frame));

		for (int i = 0; i < targetRemove && i < victims.Count; i++)
		{
			if (victims[i].Frame >= CurrentFrame - 1)
				break;
			if(_textures.Remove(victims[i].Key)&&CacheAuditEnabled)auditTextureEvictions++;
		}
	}

	public Piece GetOrLoadPiece(string modelId, string name, bool loadTextures)
	{
		if (string.IsNullOrEmpty(modelId))
			return null;
		if (TryGetCachedPiece(modelId, out var existing))
			return existing;
		if (_failedModels.Contains(modelId))
			return null;
		return Keep(modelId, LoadPiece(modelId, name, loadTextures));
	}

	/// <summary>Reads models on several threads and keeps them, so that <see cref="GetOrLoadPiece"/> has them at hand.
	/// Call it from the streaming thread, which waits here.</summary>
	public void Prefetch(IReadOnlyList<(string ModelId, string Name)> models, bool loadTextures)
	{
		if (models.Count < 2)
		{
			foreach (var (id, name) in models) GetOrLoadPiece(id, name, loadTextures);
			return;
		}
		var pieces = new Piece[models.Count];
		System.Threading.Tasks.Parallel.For(0, models.Count, ReadersInParallel, i => pieces[i] = LoadPiece(models[i].ModelId, models[i].Name, loadTextures));
		for (int i = 0; i < pieces.Length; i++)
			if (!IsKnown(models[i].ModelId)) Keep(models[i].ModelId, pieces[i]);
	}

	/// <summary>Some processors stay free for drawing.</summary>
	internal static readonly System.Threading.Tasks.ParallelOptions ReadersInParallel = new() { MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount * 2 / 3, 1, 8) };

	/// <summary>Reads a model for the editor's tools without keeping it here. Safe on any thread.</summary>
	public Piece ReadPiece(string modelId, string name, bool loadTextures) =>
		string.IsNullOrEmpty(modelId) ? null : LoadPiece(modelId, name, loadTextures);

	/// <summary>The same with the caller's own textures. Safe on any thread.</summary>
	public Piece ReadPiece(string modelId, string name, Func<ulong, Texture> textures) =>
		string.IsNullOrEmpty(modelId) ? null : LoadPiece(modelId, name, loadTextures: true, textures);

	private Piece Keep(string modelId, Piece piece)
	{
		if (piece == null)
		{
			_failedModels.Add(modelId);
			return null;
		}
		EvictIfNeeded();
		_pieces[modelId] = (piece, CurrentFrame);
		return piece;
	}

	private (byte[] D1, byte[] D2, Dictionary<string, int> Members) ReadDictionary(Rpf9File rpf, string key, long offset)
	{
		Lazy<(byte[], byte[], Dictionary<string, int>)> data;
		lock (_dictCache)
		{
			if (_dictCache.TryGetValue(key, out var known))
			{
				_dictCache[key] = (known.Data, CurrentFrame);
			}
			else
			{
				if (_dictCache.Count >= 16 && _dictCache.Values.Sum(x => x.Data.IsValueCreated ? x.Data.Value.D1.LongLength + x.Data.Value.D2.LongLength : 0L) >= DictionaryBytes)
					_dictCache.Remove(_dictCache.MinBy(kv => kv.Value.LastFrame).Key);
				known.Data = new(() =>
				{
					var (d1, d2) = rpf.LoadResourceSegments(offset);
					return (d1, d2, d1.Length > 0 ? Gta6DrawableDecoder.FindDictionaryMembers(d1) : new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase));
				});
				_dictCache[key] = (known.Data, CurrentFrame);
			}
			data = known.Data;
		}
		return data.Value;
	}

	/// <summary>Reads and builds a model; null when it cannot be read. Safe on several threads: only the caller keeps the result.</summary>
	private Piece LoadPiece(string modelId, string name, bool loadTextures, Func<ulong, Texture> textures = null)
	{
		if (!TryParseModelId(modelId, out var archiveName, out var offset, out var memberName))
			return null;
		Rpf9File rpf = GetArchive(archiveName);
		if (rpf == null)
			return null;

		try
		{
			long started=CacheAuditEnabled?System.Diagnostics.Stopwatch.GetTimestamp():0;
			long benchRead=VantaBench.Stamp();
			byte[] d1, d2;
			Dictionary<string, int> dictMembers = null;
			if (!string.IsNullOrEmpty(memberName))
			{
				(d1, d2, dictMembers) = ReadDictionary(rpf, $"{archiveName}@{offset:x}", offset);
			}
			else
			{
				(d1, d2) = rpf.LoadResourceSegments(offset);
			}

			if (d1.Length == 0 && d2.Length == 0)
				return null;

			long beforeDecode=CacheAuditEnabled?System.Diagnostics.Stopwatch.GetTimestamp():0;
			VantaBench.AddTime("piece.read",benchRead);
			long benchDecode=VantaBench.Stamp();
			var decoded = Gta6DrawableDecoder.DecodeDrawable(d1, d2, string.IsNullOrEmpty(name) ? modelId : name, memberName, dictMembers);
			long beforeBuild=CacheAuditEnabled?System.Diagnostics.Stopwatch.GetTimestamp():0;
			VantaBench.AddTime("piece.decode",benchDecode);
			long benchBuild=VantaBench.Stamp();
			if(CacheAuditEnabled){System.Threading.Interlocked.Add(ref auditReadTicks,beforeDecode-started);System.Threading.Interlocked.Add(ref auditDecodeTicks,beforeBuild-beforeDecode);}
			if (decoded == null || decoded.Geometries.Count == 0)
				return null;

			Func<ulong, Texture> texResolver = (loadTextures && FileManager != null && FileManager.TexturesByHash.Count > 0)
				? textures ?? TryGetTexture
				: null;

			var previewPalette = Gta6VehicleMaterialPreview.LoadPalette(rpf, offset);
			Piece piece = Gta6DrawableDecoder.BuildPiece(decoded, texResolver, FileManager?.TexturesByHash, previewPalette);
			if (piece == null)
				return null;

			if (_decodeEditableCollision && GTA6Map.EditableCollisionPreview.SupportsModel(modelId))
				piece.Collider = Gta6BoundsDecoder.DecodeBounds(d1)?.ToEngineCollider(name);
			else if (_decodeDynamicPreview && GTA6Map.SupportsDynamicPreview(modelId))
				piece.Collider = GTA6Map.DecodeDynamicPreviewBounds(modelId, Gta6BoundsDecoder.DecodeBounds(d1));

			VantaBench.AddTime("piece.build_with_textures",benchBuild);
			if(CacheAuditEnabled){long end=System.Diagnostics.Stopwatch.GetTimestamp();System.Threading.Interlocked.Increment(ref auditLoads);System.Threading.Interlocked.Add(ref auditPieceTicks,end-started);System.Threading.Interlocked.Add(ref auditBuildTicks,end-beforeBuild);}
			return piece;
		}
		catch
		{
			return null;
		}
	}

	private void EvictIfNeeded()
	{
		if (_pieces.Count < MaxCachedPieces)
			return;

		int targetRemove = Math.Max(64, MaxCachedPieces / 8);
		var victims = new List<(string Key, long Frame)>(_pieces.Count);
		foreach (var kv in _pieces)
			victims.Add((kv.Key, kv.Value.LastFrame));
		victims.Sort((a, b) => a.Frame.CompareTo(b.Frame));

		for (int i = 0; i < targetRemove && i < victims.Count; i++)
		{
			// Never evict pieces used in the current or previous streaming frame
			if (victims[i].Frame >= CurrentFrame - 1)
				break;
			if(_pieces.Remove(victims[i].Key)&&CacheAuditEnabled)auditPieceEvictions++;
		}
	}

	public override void Invalidate(string gamepath)
	{
		if (string.IsNullOrEmpty(gamepath))
			return;
		_pieces.Remove(gamepath);
		_failedModels.Remove(gamepath);
	}
}

public partial class GTA6Map : StreamingLevel<GTA6Game, GTA6MapFileCache, Rpf9FileManager>, IMapEditSession
{
	private const string UtilityPoleModel = "levels.rpf@1069195010";
	private const string UtilityPoleSlodModel = "levels.rpf@fbba4a010";
	private const string WoodFenceModel = "levels.rpf@105e553010";
	private const string WoodFenceSlodModel = "levels.rpf@fbb3f7010";
	private static string GetVerifiedBatchSlod(string modelId) => modelId?.ToLowerInvariant() switch
	{
		UtilityPoleModel => UtilityPoleSlodModel,
		WoodFenceModel => WoodFenceSlodModel,
		_ => null
	};
	private readonly HashSet<(string ModelId, Vector3 Position)> _coveredBatchSlods = new();
	public static Setting EnabledSetting = Settings.Register("GTA6Map.Enabled", SettingType.Bool, true, requireRestart: true);

	// Downtown Vice City street/skyline cluster (sector cell -1,-16 has 5,120+ resolved world entities)
	public static Setting StartPositionSetting = Settings.Register("GTA6Map.StartPosition", SettingType.Vector3, new Vector3(-80f, -930f, 60f));

	public static Setting RadiusCellsSetting = Settings.Register("GTA6Map.RadiusCells", SettingType.Int, 4);

	public static Setting MaxDrawDistanceSetting = Settings.Register("GTA6Map.MaxDrawDistance", SettingType.Float, 2500f);

	public static Setting LoadTexturesSetting = Settings.Register("GTA6Map.LoadTextures", SettingType.Bool, true);

	public static Setting MaxLoadsPerUpdateSetting = Settings.Register("GTA6Map.MaxLoadsPerUpdate", SettingType.Int, 64);

	public static Setting EnableOceanSetting = Settings.Register("GTA6Map.EnableOcean", SettingType.Bool, true);

	/// <summary>Entidades do dump de mapa ao redor de StreamPosition; null sem a pasta map dos dumps.</summary>
	public MapStreamer Streamer { get; private set; }

	private MapDump _dump;
	private List<MapBatch> _propBatches;
	private List<InteriorInstance> _interiors;
	private readonly Dictionary<int, int[]> _authoredInteriorGroups = new();
	private readonly bool _previewJasonTerrarium = Environment.GetEnvironmentVariable("VANTA_PREVIEW_JASON_TERRARIUM") == "1";
	private readonly Dictionary<string, (MapFile File, long LastFrame)> _interiorFileCache = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<int, PropInstance[]> _batchPropsCache = new();
	private readonly Dictionary<string, Entity> _entityPool = new(StringComparer.Ordinal);
	/// <summary>Entities of the prop batches (trees, street furniture), one place per instance.</summary>
	private readonly Dictionary<int, Entity[]> _batchEntities = new();
	private int _batchEntityCount;
	private readonly List<(string ModelId, string Name)> _loadsNow = new();
	private readonly HashSet<string> _loadsNowIds = new(StringComparer.OrdinalIgnoreCase);
	private readonly HashSet<string> _activeFileIds = new(StringComparer.Ordinal);
	private readonly List<(string Key, MapEntity Data, float Dist, float MaxDist, int Priority)> _pendingLoads = new();
	private readonly List<(MapFile File, int Index, MapEntity Entity, float Dist, float Dist2d)>[] _tierBuckets =
		{ new(), new(), new(), new(), new(), new() };
	private readonly Dictionary<(string MapId, int Index), int> _parentChildTotal = new();
	private readonly Dictionary<(string MapId, int Index), int> _parentChildExpected = new();
	private readonly Dictionary<(string MapId, int Index), int> _parentChildReady = new();
	private readonly Dictionary<(string MapId, int Index), TerrainLodTile> _terrainLodTiles = new();
	private readonly Dictionary<(string MapId, int Index), int> _terrainLodReady = new();
	private readonly HashSet<string> _terrainLodSuppressed = new(StringComparer.Ordinal);
	private readonly HashSet<string> _diagnosticHiddenPlacements = new(StringComparer.OrdinalIgnoreCase);
	private Vector3? _lastEnvironmentRefreshPosition;
	private int _environmentRefreshRequested;

	public GTA6Map(GTA6Game game)
		: base(game, "GTA6 Map Level")
	{
		DefaultSpawnPoint = StartPositionSetting.GetVector3();
		BoundingBox = new BoundingBox(new Vector3(-100000f), new Vector3(100000f));
		InitRenderData();
		InitPhysicsSim();
	}

	protected override bool StreamingInit()
	{
		FileManager = Game.GetFileManager() as Rpf9FileManager;
		if (FileManager == null)
		{
			return false;
		}
		Cache = new GTA6MapFileCache(FileManager, _previewEditableCollision, _previewEditableDynamics);
		LoadWorldCollisionIndex();
		StreamPosition = DefaultSpawnPoint;
		if (MapIntegration.Dump is { } dump)
		{
			_dump = dump;
			if (FileManager is { } files) dump.UnseenIn = files.UnseenIn;
			try
			{
				long benchInit=VantaBench.Stamp();
				Streamer = new MapStreamer(dump)
				{
					RadiusCells = Math.Clamp(RadiusCellsSetting.GetInt(), 0, 24),
					FarLodDistance = Math.Clamp(MaxDrawDistanceSetting.GetFloat(), 50f, 6000f)
				};
				_propBatches = new List<MapBatch>();
				foreach (var b in dump.ReadBatches(requireData: true))
				{
					if (IsVegetationImpostorBatch(b) && !Streamer.IsPreviewExcluded(b.Map))
						_impostorSources.Add(b);
					if (b.Count <= 0 || string.IsNullOrEmpty(b.ModelId) || IsBatchProxy(b.Name) || Streamer.IsPreviewExcluded(b.Map))
						continue;
					if (b.Kind == "prop")
						_propBatches.Add(b);
					else if (b.Kind == "grass" && IsValidGrassBounds(b))
						_grassBatches.Add(b);
				}
				InitImpostorBatches();
				if (File.Exists(dump.InteriorsPath))
				{
					var interiors = new List<InteriorInstance>();
					foreach (var inst in dump.ReadInteriors())
					{
						if (inst.EntityIndices is { Length: > 0 } && !string.IsNullOrEmpty(inst.InteriorFile) && !Streamer.IsPreviewExcluded(inst.Map))
							interiors.Add(inst);
					}
					System.Threading.Volatile.Write(ref _interiors, interiors);
				}
				VantaBench.AddTime("map.world_index",benchInit);
				Console.Write("GTA6Map", $"MapStreamer ready (RadiusCells={Streamer.RadiusCells}, PropBatches={_propBatches?.Count ?? 0}, Interiors={_interiors?.Count ?? 0}, Start={StreamPosition}).");
			}
			catch (Exception ex)
			{
				Console.Write("GTA6Map", $"MapStreamer init failed: {ex.Message}");
				Streamer = null;
			}
		}
		if (EnableOceanSetting.GetBool())
		{
			InitOceanWater();
		}
		return true;
	}

	private void InitOceanWater()
	{
		try
		{
			var levelsRpf = Cache?.GetArchive("levels.rpf");
			bool isConsole = Game?.IsConsoleBuild ?? true;
			var patches = Gta6WaterMaskBuilder.BuildMaskedPatches(levelsRpf, isConsole, Game?.GameFolder, GTA6Game.DumpsFolder, out string waterSource);
			if (patches == null || patches.Length == 0)
			{
				Console.Write("GTA6Map", "Ocean init skipped: could not load WaterSystemHeightMap or MHIU mask (avoiding inland flooding).");
				return;
			}

			Water = new Water
			{
				SeaLevelZ = 0f,
				PatchLodDist = 0f,
				AbsorbColour = new ColourF(0.12f, 0.035f, 0.022f, 0f),
				RippleSize = new Vector3(0.75f, 0.75f, 0.5f),
				RippleSpeed = 1.2f,
				Patches = patches,
				PatchesChanged = true
			};
			Water.StreamUpdate(StreamPosition);

			void RegisterOceanEntity(Entity ent, string label)
			{
				if (ent == null) return;
				ent.Name = label;
				ent.Level = this;
				ent.StreamAutoCleanup = false;
				ent.DisablePhysics = true;
				ent.DisableMouseSelect = true;
				ent.RenderInShadowView = false;
				ent.LodDistMax = 1E+09f;
				AddStreamExtra(ent);
			}

			RegisterOceanEntity(Water.LodEntity, "GTA6_Ocean_Lod");
			RegisterOceanEntity(Water.OceanEntity, "GTA6_Ocean_Horizon");
			Console.Write("GTA6Map", $"Ocean water ready ({patches.Length} masked patches from {waterSource}).");
		}
		catch (Exception ex)
		{
			Console.Write("GTA6Map", $"Ocean init failed: {ex.Message}");
		}
	}

	internal static bool IsInvisibleProxyModel(string name)
	{
		// The static map has no mission state. Use the intact Pegassi tower and its LOD chain.
		return name.StartsWith("bk_04_building_02d_des", StringComparison.OrdinalIgnoreCase)
			|| name.Contains("_gi_proxy", StringComparison.OrdinalIgnoreCase)
			|| name.Contains("_reflection_proxy", StringComparison.OrdinalIgnoreCase)
			|| name.Contains("_refl_proxy", StringComparison.OrdinalIgnoreCase)
			|| name.Contains("_shadow_proxy", StringComparison.OrdinalIgnoreCase)
			|| name.Contains("_shadowproxy", StringComparison.OrdinalIgnoreCase)
			|| name.Contains("_occluder", StringComparison.OrdinalIgnoreCase)
			|| name.Contains("_lowdetailproxy", StringComparison.OrdinalIgnoreCase)
			|| name.Contains("_imposter", StringComparison.OrdinalIgnoreCase)
			|| name.Contains("_batchlod", StringComparison.OrdinalIgnoreCase)
			|| name.Contains("_batch_lod", StringComparison.OrdinalIgnoreCase)
			|| name.Contains("des_bil_pent_crane_smash_", StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>
	/// Decides whether a placement should be rendered at <paramref name="dist"/> meters from the camera,
	/// avoiding HD + LOD overlap while respecting <paramref name="maxDrawDist"/>.
	/// </summary>
	public static bool ShouldRenderAtDistance(MapEntity e, float dist, float maxDrawDist, out float effectiveLodDist)
	{
		effectiveLodDist = 0f;
		if (e == null || !e.Render || string.IsNullOrEmpty(e.ModelId))
			return false;
		if (!float.IsFinite(e.Position.X) || !float.IsFinite(e.Position.Y) || !float.IsFinite(e.Position.Z))
			return false;

		float eff = (e.Lod != null && e.Lod.EffectiveLodDist > 0f) ? e.Lod.EffectiveLodDist : 250f;
		effectiveLodDist = MathF.Min(eff, maxDrawDist);
		if (dist > effectiveLodDist)
			return false;

		string lvl = e.Lod?.Level;
		if (!string.IsNullOrEmpty(lvl) && lvl.Contains("LOD", StringComparison.OrdinalIgnoreCase))
		{
			float childDist = e.Lod.ChildLodDist;
			// Only show LOD/SLOD proxies outside their children's HD range to prevent z-fighting
			if (childDist > 0f && dist < childDist * 0.9f)
				return false;
		}

		return true;
	}

	private Entity GetOrCreateEntity(string key, MapEntity e, Piece piece, float dist, float lodDistMax)
	{
		Entity ent;
		if (FindTrackedPlacement(key) is { } tracked)
		{
			ent = tracked;
			_entityPool[key] = ent;
		}
		else if (!_entityPool.TryGetValue(key, out ent))
		{
			ent = CreateStreamedPlacement(key, e, piece);
			ent.Level = this;
			ent.StreamAutoCleanup = false;
			ent.DisablePhysics = true;
			_entityPool[key] = ent;
		}
		if (ent.Piece != piece)
		{
			ent.SetPiece(piece);
		}

		if (e.ModelId == Gta6DrawableDecoder.GroundDecalTintModelId)
			ent.ColourTintValue = Gta6DrawableDecoder.GroundDecalTintCoordinate(e.TintPaletteRow);
		ent.CurrentDistance = dist;
		ent.StreamingDistance = dist;
		ent.LodDistMax = lodDistMax;
		if (_focus != null)
			SelectFocused(key, ent);
		return ent;
	}

	protected override void StreamingUpdate()
	{
		var inspection = VantaDiagnostics.Take("inspect_lod");
		var hidePlacements = VantaDiagnostics.Take("set_hidden_placements");
		try
		{
			if (hidePlacements != null)
			{
				_diagnosticHiddenPlacements.Clear();
				_diagnosticHiddenPlacements.UnionWith(hidePlacements.Keys);
			}
			StreamingUpdateCore(inspection);
			hidePlacements?.Complete(new { HiddenPlacements = _diagnosticHiddenPlacements.ToArray() });
		}
		catch (Exception ex)
		{
			inspection?.Fail(ex);
			hidePlacements?.Fail(ex);
			Console.Write("GTA6Map", $"StreamingUpdate error: {ex}");
			try
			{
				File.AppendAllText(Path.Combine(AppContext.BaseDirectory, "Vanta_MapError.log"),
					$"[{DateTime.Now:O}] {ex}\r\n");
			}
			catch { }
		}
	}

	private MapFile GetOrLoadInteriorFile(string interiorFileId)
	{
		if (string.IsNullOrEmpty(interiorFileId) || _dump == null)
			return null;
		if (_interiorFileCache.TryGetValue(interiorFileId, out var cached))
		{
			_interiorFileCache[interiorFileId] = (cached.File, Cache.CurrentFrame);
			return cached.File;
		}
		MapFile mf = _dump.ReadInteriorFile(interiorFileId);

		if (_interiorFileCache.Count >= 32)
		{
			string oldestKey = null;
			long oldestFrame = long.MaxValue;
			foreach (var kv in _interiorFileCache)
			{
				if (kv.Value.LastFrame < oldestFrame)
				{
					oldestFrame = kv.Value.LastFrame;
					oldestKey = kv.Key;
				}
			}
			if (oldestKey != null)
				_interiorFileCache.Remove(oldestKey);
		}
		_interiorFileCache[interiorFileId] = (mf, Cache.CurrentFrame);
		return mf;
	}

	protected override void CheckNeedsStreamUpdate()
	{
		base.CheckNeedsStreamUpdate();
		if (VantaDiagnostics.IsPending("inspect_lod") || VantaDiagnostics.IsPending("set_hidden_placements"))
			StreamUpdate = true;
	}

	protected override void StreamingIterationEnd()
	{
		base.StreamingIterationEnd();
		if (Streamer == null || StreamUpdateRequest || _pendingLoads.Count != 0)
			return;

		// Refresh after streaming settles. A short climb can expose the horizon that a
		// cubemap captured at ground level cannot see through nearby geometry.
		const float refreshDistance = 120f;
		const float refreshElevation = 6f;
		var position = StreamPosition;
		if (_lastEnvironmentRefreshPosition is { } previous &&
			Vector3.DistanceSquared(previous, position) < refreshDistance * refreshDistance &&
			MathF.Abs(previous.Z - position.Z) < refreshElevation)
			return;

		_lastEnvironmentRefreshPosition = position;
		Interlocked.Exchange(ref _environmentRefreshRequested, 1);
	}

	public override void PreRender()
	{
		base.PreRender();
		if (Interlocked.Exchange(ref _environmentRefreshRequested, 0) != 0)
			Scene?.InvalidateEnvironmentMap();
	}

	private sealed record LodDecision(string Key, MapEntity Entity, float Distance, float EvaluationDistance,
		float Limit, string Decision, int LinkedChildren, int ExpectedChildren, int ReadyChildren);

	private readonly record struct TerrainLodTile(string Key, (string MapId, int Index)? Parent, int RequiredChildren);

	private static readonly System.Text.RegularExpressions.Regex TerrainLodName =
		new("^[ns][0-9]{2}_[we][0-9]{2}(?:_[0-9]{3}_(?:hd|lod|slod)|_slod2|_[ns][0-9]{2}_[we][0-9]{2}_slod[34])$",
			System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

	private void SuppressTerrainFallbackDescendants()
	{
		// A submitted fallback covers its entire tile. Keep one level for that
		// footprint, even when a selected descendant skips an intermediate mesh.
		foreach (var tile in _terrainLodTiles.Values)
		{
			var parent = tile.Parent;
			for (int level = 0; level < _tierBuckets.Length - 1 && parent.HasValue
				&& _terrainLodTiles.TryGetValue(parent.Value, out var ancestor); level++)
			{
				if (ancestor.RequiredChildren > 0 && _entityPool.TryGetValue(ancestor.Key, out var fallback)
					&& StreamEntities.CurrentSet.Contains(fallback))
				{
					if (_entityPool.TryGetValue(tile.Key, out var entity))
						_terrainLodSuppressed.Add(tile.Key);
					break;
				}
				parent = ancestor.Parent;
			}
		}
		foreach (string key in _terrainLodSuppressed)
			StreamEntities.CurrentSet.Remove(_entityPool[key]);
	}

	private void StreamingUpdateCore(VantaDiagnostics.Request inspection)
	{
		if (Streamer == null || Cache == null)
		{
			inspection?.Fail(new InvalidOperationException("The GTA VI map streamer is unavailable."));
			return;
		}
		long passStart=System.Diagnostics.Stopwatch.GetTimestamp();
		long benchPass=VantaBench.Stamp();
		var decisions = inspection == null ? null : new List<LodDecision>();

		int radius = Math.Clamp(RadiusCellsSetting.GetInt(), 0, 24);
		float maxDrawDist = Math.Clamp(MaxDrawDistanceSetting.GetFloat(), 50f, 6000f);
		if (Streamer.RadiusCells != radius)
			Streamer.RadiusCells = radius;
		if (MathF.Abs(Streamer.FarLodDistance - maxDrawDist) >= 1f)
			Streamer.FarLodDistance = maxDrawDist;

		bool cellChanged = Streamer.Update(StreamPosition);
		UpdateShownDetails();
		var streamedFiles = FilesToStream();

		float cellSpan = (radius + 0.5f) * 60f;

		// Evict pooled Entity objects belonging to map files that left the active ring
		if (cellChanged && _entityPool.Count > 0)
		{
			_activeFileIds.Clear();
			foreach (var mf in streamedFiles)
				_activeFileIds.Add(mf.Id);

			var staleKeys = new List<string>();
			foreach (var kv in _entityPool)
			{
				if (kv.Key.StartsWith("mlo:", StringComparison.Ordinal))
				{
					if (Vector3.Distance(StreamPosition, kv.Value.Position) > 160f)
						staleKeys.Add(kv.Key);
					continue;
				}
				int sep = kv.Key.IndexOf('#');
				string fileId = sep > 0 ? kv.Key.Substring(0, sep) : kv.Key;
				if (!_activeFileIds.Contains(fileId))
					staleKeys.Add(kv.Key);
			}
			foreach (var k in staleKeys)
			{
				// Do not call StreamingCleanup() here: the entity may still be in StreamEntities.ActiveSet
				// on the update thread (LevelRender.Update reads entity.Piece concurrently). Removing it
				// from _entityPool drops it cleanly on the next EndIteration swap.
				_entityPool.Remove(k);
			}
		}
		if (cellChanged)
			DropFarBatches(cellSpan + 40f);

		bool loadTextures = LoadTexturesSetting.GetBool();
		int maxLoads = Math.Clamp(MaxLoadsPerUpdateSetting.GetInt(), 1, 256);

		_pendingLoads.Clear();
		for (int t = 0; t < _tierBuckets.Length; t++)
			_tierBuckets[t].Clear();
		_parentChildTotal.Clear();
		_parentChildExpected.Clear();
		_parentChildReady.Clear();
		_terrainLodTiles.Clear();
		_terrainLodReady.Clear();
		_terrainLodSuppressed.Clear();
		_coveredBatchSlods.Clear();

		Vector3 camPos = StreamPosition;
		var editState = PrepareEditorStreaming();
		var replacedParents = GetReplacedParents();

		// Pass 1: Bucket all valid renderable entities by LOD tier (0=HD/ORPHAN, 1=LOD, 2=SLOD1, 3=SLOD2, 4=SLOD3, 5=SLOD4)
		// and count linked renderable children per parent so parents only hide once their children actually render.
		foreach (var mf in streamedFiles)
		{
			var ents = mf.Entities;
			_editedSourceIndices.TryGetValue(mf.Id, out var editedIndices);
			for (int i = 0; i < ents.Count; i++)
			{
				var e = ents[i];
				if (e == null || !e.Render || string.IsNullOrEmpty(e.ModelId))
					continue;
				if (!string.IsNullOrEmpty(e.Name) && IsInvisibleProxyModel(e.Name))
					continue;
				if (!float.IsFinite(e.Position.X) || !float.IsFinite(e.Position.Y) || !float.IsFinite(e.Position.Z))
					continue;
				if (_diagnosticHiddenPlacements.Count > 0 && _diagnosticHiddenPlacements.Contains($"{mf.Id}#{i}"))
					continue;
				if (editedIndices?.Contains(i) == true || replacedParents?.Contains((mf.Id, i)) == true)
				{
					if (GetVerifiedBatchSlod(e.ModelId) is string batchSlod)
						_coveredBatchSlods.Add((batchSlod, e.Position));
					continue;
				}

				float dx = camPos.X - e.Position.X;
				float dy = camPos.Y - e.Position.Y;
				float dist2d = MathF.Sqrt(dx * dx + dy * dy);
				float dist = Vector3.Distance(camPos, e.Position);
				int tier = MapStreamer.GetLodTier(e.Lod?.Level);
				_tierBuckets[tier].Add((mf, i, e, dist, dist2d));
				var parentKey = Streamer.GetLodParentKey(e);
				if (e.Name != null && TerrainLodName.IsMatch(e.Name))
				{
					int requiredChildren = (tier, e.Lod?.NumChildren) switch
					{
						(2, 4) => 4,
						(4 or 5, >= 1 and <= 4) => e.Lod.NumChildren,
						(3, 16) => 16,
						_ => 0
					};
					_terrainLodTiles[(mf.Id, i)] = new TerrainLodTile($"{mf.Id}#{i}", parentKey, requiredChildren);
				}
				if (parentKey is { } pKey)
				{
					_parentChildTotal.TryGetValue(pKey, out int cur);
					_parentChildTotal[pKey] = cur + 1;
				}
			}
		}

		// Pass 2: Evaluate bottom-up (HD -> LOD -> SLOD1 -> SLOD2 -> SLOD3 -> SLOD4).
		// Using consistent Z-damped evalDist across HD/LOD/SLOD1 + child-ready parent gating eliminates
		// 118m dead bands, aerial Z=400m voids, and pop-in holes while preventing HD/LOD z-fighting.
		for (int tier = 0; tier < _tierBuckets.Length; tier++)
		{
			var bucket = _tierBuckets[tier];
			for (int bi = 0; bi < bucket.Count; bi++)
			{
				var (mf, i, e, dist, dist2d) = bucket[bi];
				string lvl = e.Lod?.Level ?? "";
				bool isOrphan = tier == 0 && string.Equals(lvl, "ORPHAN_HD", StringComparison.OrdinalIgnoreCase);

				float baseEff = (e.Lod != null && e.Lod.EffectiveLodDist > 0f) ? e.Lod.EffectiveLodDist : 250f;
				float effLodDist = MapStreamer.GetRenderDistance(tier, baseEff, maxDrawDist);

				float evalDist = isOrphan
					? dist2d
					: (tier <= 2 ? MathF.Min(dist, MathF.Max(dist2d, dist * 0.65f)) : dist);

				if (tier == 0 && _shownDetails.Count > 0 && _shownDetails.ContainsKey((mf.Id, i)))
					effLodDist = MathF.Max(effLodDist, dist * 1.5f);

				bool inspect = decisions != null && (string.IsNullOrWhiteSpace(inspection.Filter)
					? dist2d <= 350f
					: e.Name?.Contains(inspection.Filter, StringComparison.OrdinalIgnoreCase) == true
						|| e.ModelId.Contains(inspection.Filter, StringComparison.OrdinalIgnoreCase));
				if (evalDist > effLodDist)
				{
					if (inspect)
						decisions.Add(new LodDecision($"{mf.Id}#{i}", e, dist, evalDist, effLodDist, "out_of_range", 0, 0, 0));
					continue;
				}

				bool hiddenByReadyChildren = false;
				int linkedTotal = 0, linkedExpected = 0, linkedReady = 0;
				if (tier >= 1)
				{
					var selfKey = (mf.Id, i);
					_parentChildTotal.TryGetValue(selfKey, out linkedTotal);
					_parentChildExpected.TryGetValue(selfKey, out linkedExpected);
					_parentChildReady.TryGetValue(selfKey, out linkedReady);
					if (_terrainLodTiles.TryGetValue(selfKey, out var tile) && tile.RequiredChildren > 0)
					{
						hiddenByReadyChildren = _terrainLodReady.GetValueOrDefault(selfKey) == tile.RequiredChildren;
					}
					else if (linkedExpected > 0)
					{
						// Hide parent once its in-range decodable children are rendered (so out-of-range trim
						// or 0-mesh lightmap children never trap the coarse LOD building on top of HD geometry)
						if (linkedReady >= linkedExpected || (linkedExpected >= 8 && linkedReady * 10 >= linkedExpected * 9))
							hiddenByReadyChildren = true;
					}
					else if (linkedTotal == 0)
					{
						// Unlinked or batch-parent LOD fallback (e.g. palm trees in batches.jsonl, unlinked drawbridges):
						// hide inside ChildLodDist even when NumChildren > 0 once we are inside the loaded HD ring
						float childDist = e.Lod?.ChildLodDist ?? 0f;
						if (childDist > 0f && evalDist < childDist * 0.80f && (tier >= 2 || dist2d < cellSpan - 20f))
							hiddenByReadyChildren = true;
					}
				}

				bool covered = hiddenByReadyChildren;
				if (!hiddenByReadyChildren)
				{
					string key = $"{mf.Id}#{i}";
					if (Cache.TryGetCachedPiece(e.ModelId, out var piece))
					{
						var ent = GetOrCreateEntity(key, e, piece, dist, effLodDist);
						StreamEntities.Add(ent);
						covered = true;
						if (GetVerifiedBatchSlod(e.ModelId) is string batchSlod)
							_coveredBatchSlods.Add((batchSlod, e.Position));
					}
					else if (!Cache.IsKnown(e.ModelId))
					{
						int priority = MapStreamer.GetLoadPriority(tier, dist, baseEff, _terrainLodTiles.ContainsKey((mf.Id, i)));
						_pendingLoads.Add((key, e, dist, effLodDist, priority));
					}
				}

				if (inspect)
				{
					string decision = hiddenByReadyChildren ? (linkedReady > 0 ? "covered_by_children" : "hidden_by_distance")
						: covered ? "selected" : Cache.IsFailed(e.ModelId) ? "decode_failed" : "queued";
					decisions.Add(new LodDecision($"{mf.Id}#{i}", e, dist, evalDist, effLodDist, decision,
						linkedTotal, linkedExpected, linkedReady));
				}

				if (Streamer.GetLodParentKey(e) is { } pKey)
				{
					if (covered || !Cache.IsFailed(e.ModelId))
					{
						_parentChildExpected.TryGetValue(pKey, out int curExp);
						_parentChildExpected[pKey] = curExp + 1;
					}
					if (covered)
					{
						_parentChildReady.TryGetValue(pKey, out int cur);
						_parentChildReady[pKey] = cur + 1;
						if (_terrainLodTiles.ContainsKey((mf.Id, i)))
							_terrainLodReady[pKey] = _terrainLodReady.GetValueOrDefault(pKey) + 1;
					}
				}
			}
		}

		// Stream nearby MLO interiors (interiors.jsonl) transformed into world space so doorways/windows aren't hollow
		if (_interiors != null && _dump != null)
		{
			var interiorPreviews = System.Threading.Volatile.Read(ref _interiorPreviews);
			UpdateRooms(camPos);
			for (int ii = 0; ii < _interiors.Count; ii++)
			{
				var inst = _interiors[ii];
				float instDist = Vector3.Distance(camPos, inst.Position);
				if (instDist > InteriorStreamingDistance(inst))
					continue;

				var imf = GetOrLoadInteriorFile(inst.InteriorFile);
				if (imf == null || imf.Entities.Count == 0)
					continue;

				Quaternion instQ = NormalizeInteriorRotation(inst.RotationWorld);

				bool explicitPreview = interiorPreviews.TryGetValue(ii, out var chosen);
				bool preview = !explicitPreview && inst.AuthoredEntitySets == null && _previewJasonTerrarium && InteriorEntityPreview.IsJasonHouse(inst, imf);
				var indices = preview ? InteriorEntityPreview.Select(inst, imf, true) : inst.EntityIndices;
				int[] optionalIndices = chosen?.Indices;
				if (!explicitPreview && inst.AuthoredEntitySets is { Length: > 0 } &&
					!_authoredInteriorGroups.TryGetValue(ii, out optionalIndices))
				{
					optionalIndices = InteriorEntityPreview.SelectAuthoredGroups(inst, imf);
					_authoredInteriorGroups.Add(ii, optionalIndices);
				}
				int optionalCount = optionalIndices?.Length ?? 0;
				for (int k = 0; k < indices.Length + optionalCount; k++)
				{
					bool optional = k >= indices.Length;
					int entIdx = optional ? optionalIndices[k - indices.Length] : indices[k];
					if ((uint)entIdx >= (uint)imf.Entities.Count)
						continue;
					var ie = imf.Entities[entIdx];
					if (ie == null || !ie.Render || string.IsNullOrEmpty(ie.ModelId))
						continue;
					if (!preview && !optional && !string.IsNullOrEmpty(ie.EntitySetHash))
						continue;
					if (!string.IsNullOrEmpty(ie.Name) && IsInvisibleProxyModel(ie.Name))
						continue;

					Vector3 worldPos = inst.Position + Vector3.Transform(ie.Position, instQ);
					if (!float.IsFinite(worldPos.X) || !float.IsFinite(worldPos.Y) || !float.IsFinite(worldPos.Z))
						continue;

					float d = Vector3.Distance(camPos, worldPos);
					float eff = InteriorEntityPreview.GetStreamingLodDistance(ie);
					if (d > eff + 20f)
						continue;

					string mKey = $"mlo:{ii}#{entIdx}";
					if (_diagnosticHiddenPlacements.Contains(mKey))
						continue;
					if (Cache.TryGetCachedPiece(ie.ModelId, out var mPiece))
					{
						if (_curtainPreview.Piece is { } curtain && ie.ModelId == _curtainPreview.ModelId)
							mPiece = curtain;
						if (!_entityPool.TryGetValue(mKey, out var mEnt))
						{
							var worldPlacement = CreateInteriorWorldPlacement(ie, worldPos, instQ);
							mEnt = GetOrCreateEntity(mKey, worldPlacement, mPiece, d, eff + 20f);
						}
						else if (mEnt.Piece != mPiece)
						{
							mEnt.SetPiece(mPiece);
						}
						mEnt.CurrentDistance = d;
						mEnt.StreamingDistance = d;
						StreamEntities.Add(mEnt);
					}
					else if (!Cache.IsKnown(ie.ModelId))
					{
						var worldPlacement = CreateInteriorWorldPlacement(ie, worldPos, instQ);
						_pendingLoads.Add((mKey, worldPlacement, d, eff + 20f, MapStreamer.GetLoadPriority(0, d, 0f)));
					}
				}
			}
		}

		// Stream instanced prop batches (trees, streetlights, street furniture) clamped to loaded world cells
		int propBatchesSubmitted = 0;
		int propInstancesSubmitted = 0;
		if (_propBatches != null && _dump != null)
		{
			float propRange = MathF.Min(maxDrawDist, MathF.Min(220f, cellSpan));
			for (int bi = 0; bi < _propBatches.Count; bi++)
			{
				var b = _propBatches[bi];
				float bDist = MathF.Min(b.LodDistance > 0f ? b.LodDistance : 180f, propRange);
				if (camPos.X < b.BoundsMin.X - bDist || camPos.X > b.BoundsMax.X + bDist ||
					camPos.Y < b.BoundsMin.Y - bDist || camPos.Y > b.BoundsMax.Y + bDist)
					continue;

				if (!Cache.TryGetCachedPiece(b.ModelId, out var bPiece))
				{
					if (!Cache.IsKnown(b.ModelId))
					{
						var stub = new MapEntity
						{
							Name = b.Name,
							ModelId = b.ModelId,
							Position = (b.BoundsMin + b.BoundsMax) * 0.5f,
							RotationWorld = Quaternion.Identity,
							Render = true
						};
						float distance = Vector3.Distance(camPos, Vector3.Clamp(camPos, b.BoundsMin, b.BoundsMax));
						_pendingLoads.Add(($"batch:{bi}#0", stub, distance, bDist, MapStreamer.GetLoadPriority(0, distance, 0f)));
					}
					continue;
				}

				if (!_batchPropsCache.TryGetValue(bi, out var insts))
				{
					try { insts = _dump.ReadProps(b); }
					catch { insts = Array.Empty<PropInstance>(); }
					_batchPropsCache[bi] = insts;
				}
				if (!_batchEntities.TryGetValue(bi, out var made))
					_batchEntities[bi] = made = new Entity[insts.Length];
				int instancesBefore = propInstancesSubmitted;
				string batchModelId = b.ModelId.ToLowerInvariant();
				bool hasVerifiedReplacement = batchModelId is UtilityPoleSlodModel or WoodFenceSlodModel;
				for (int pi = 0; pi < insts.Length; pi++)
				{
					var inst = insts[pi];
					if (!float.IsFinite(inst.Position.X) || !float.IsFinite(inst.Position.Y) || !float.IsFinite(inst.Position.Z))
						continue;
					// Allow for quantization in the exported SLOD origin of the same placement.
					if (hasVerifiedReplacement && _coveredBatchSlods.Any(covered =>
						covered.ModelId == batchModelId && Vector3.DistanceSquared(covered.Position, inst.Position) <= 0.0001f))
						continue;
					float d = Vector3.Distance(camPos, inst.Position);
					if (d > bDist)
						continue;

					var ent = made[pi];
					if (ent == null)
					{
						Quaternion ori = inst.Rotation;
						ori = ori.LengthSquared() > 1e-6f ? Quaternion.Normalize(ori) : Quaternion.Identity;
						float sx = float.IsFinite(inst.Scale.X) && inst.Scale.X > 0.01f && inst.Scale.X < 10f ? inst.Scale.X : 1f;
						float sy = float.IsFinite(inst.Scale.Y) && inst.Scale.Y > 0.01f && inst.Scale.Y < 10f ? inst.Scale.Y : 1f;
						float sz = float.IsFinite(inst.Scale.Z) && inst.Scale.Z > 0.01f && inst.Scale.Z < 10f ? inst.Scale.Z : 1f;
						float sMin = MathF.Min(sx, MathF.Min(sy, sz));
						float sMax = MathF.Max(sx, MathF.Max(sy, sz));
						if (sMax > sMin * 4f)
							sx = sy = sz = Math.Clamp(sMin, 0.25f, 3f);
						var sc = new Vector3(sx, sy, sz);
						ent = new Entity(bPiece, inst.Position, ori, sc)
						{
							Name = b.Name ?? b.ModelId,
							Level = this,
							StreamAutoCleanup = false,
							EditorLocked = true,
							DisablePhysics = true,
							LodDistMax = bDist
						};
						made[pi] = ent;
						_batchEntityCount++;
					}
					ent.CurrentDistance = d;
					ent.StreamingDistance = d;
					StreamEntities.Add(ent);
					propInstancesSubmitted++;
				}
				if (propInstancesSubmitted > instancesBefore)
					propBatchesSubmitted++;
			}
		}

		var grassStats = StreamGrass(camPos, maxDrawDist);
		var impostorStats = StreamImpostors(camPos, maxDrawDist, MathF.Min(maxDrawDist, MathF.Min(220f, cellSpan)));
		StreamMapLights(camPos);

		// Decode the local scene first, then fill in the skyline and more distant details.
		int loadedUnique = 0;
		int idx = 0;
		if (_pendingLoads.Count > 0)
		{
			_pendingLoads.Sort((a, b) =>
			{
				int c = a.Priority.CompareTo(b.Priority);
				return c != 0 ? c : a.Dist.CompareTo(b.Dist);
			});
			_loadsNow.Clear();
			_loadsNowIds.Clear();
			foreach (var item in _pendingLoads)
			{
				if (_loadsNow.Count >= maxLoads)
					break;
				if (!string.IsNullOrEmpty(item.Data.ModelId) && !Cache.IsKnown(item.Data.ModelId) && _loadsNowIds.Add(item.Data.ModelId))
					_loadsNow.Add((item.Data.ModelId, item.Data.Name));
			}
			Cache.Prefetch(_loadsNow, loadTextures);
			loadedUnique = _loadsNow.Count;
			for (; idx < _pendingLoads.Count; idx++)
			{
				var item = _pendingLoads[idx];
				if (!Cache.IsKnown(item.Data.ModelId) && loadedUnique >= maxLoads)
					break;
				Piece piece = Cache.GetOrLoadPiece(item.Data.ModelId, item.Data.Name, loadTextures);
				if (piece != null)
				{
					if (item.Key.StartsWith("batch:", StringComparison.Ordinal) || item.Key.StartsWith("grass:", StringComparison.Ordinal))
					{
						StreamUpdateRequest = true;
					}
					else
					{
						// Submit a newly loaded model in the next pass so it replaces its batch SLOD in one update.
						if (GetVerifiedBatchSlod(item.Data.ModelId) != null)
						{
							StreamUpdateRequest = true;
							continue;
						}
						var ent = GetOrCreateEntity(item.Key, item.Data, piece, item.Dist, item.MaxDist);
						StreamEntities.Add(ent);
					}
				}
			}

			// More models remain in range (or newly decoded children may now supersede a parent LOD/SLOD): schedule next pass
			if (idx < _pendingLoads.Count || loadedUnique > 0)
			{
				StreamUpdateRequest = true;
			}
		}

		SuppressTerrainFallbackDescendants();
		VantaBench.AddTime("map.streaming_pass",benchPass);
		List<string> failedProjectKeys = inspection != null ? [] : null;
		var editStreaming = StreamEditedPlacements(editState, camPos, maxDrawDist, loadTextures, maxLoads, failedProjectKeys);

		if (inspection != null)
		{
			inspection.Complete(new
			{
				StreamPosition = VantaDiagnostics.Coordinates(camPos),
				Filter = inspection.Filter,
				HiddenPlacements = _diagnosticHiddenPlacements.ToArray(),
				MapFiles = Streamer.Files.Count,
				SelectedEntities = StreamEntities.CurrentSet.Count,
				CachedPieces = Cache.CachedPieceCount,
				CachedTextures = Cache.CachedTextureCount,
				StaticCache = Cache.InspectStaticCache(_entityPool.Values.Concat(_batchEntities.Values.SelectMany(x=>x).Where(x=>x!=null)),StreamEntities.ActiveSet,StreamEntities.CurrentSet),
				EntityPoolCount=_entityPool.Count+_batchEntityCount,BatchInstanceCacheEntries=_batchPropsCache.Count,
				BatchInstanceCacheItems=_batchPropsCache.Values.Sum(x=>(long)x.Length),
				PassMs=(System.Diagnostics.Stopwatch.GetTimestamp()-passStart)*1000.0/System.Diagnostics.Stopwatch.Frequency,
				GraphicsCache=Environment.GetEnvironmentVariable("VANTA_DIAGNOSTIC_STATIC_CACHE")=="1"?
					Scene?.SceneMan?.Renderer?.RenderableCache?.AllLookups?.Select(x=>new {Kind=x.GetType().Name,Bytes=System.Threading.Interlocked.Read(ref x.CacheUse),x.CurrentCacheCount,x.CurrentLoadedCount,x.QueueLength}).ToArray():null,
				LoadCandidates = _pendingLoads.Count,
				LoadsAttemptedThisPass = loadedUnique,
				RemainingCandidates = _pendingLoads.Count - idx,
				PropBatchesSubmitted = propBatchesSubmitted,
				PropInstancesSubmitted = propInstancesSubmitted,
				GrassBatchesInRange = grassStats.InRange,
				GrassBatchesSubmitted = grassStats.Submitted,
				GrassInstancesSubmitted = grassStats.Instances,
				ImpostorBatchesSubmitted = impostorStats.Batches,
				ImpostorInstancesSubmitted = impostorStats.Instances,
				ImpostorsBakedThisPass = impostorStats.Baked,
				ImpostorsCached = Cache.CachedImpostorCount,
				GrassBatches = InspectGrassBatches(inspection.Filter, camPos, maxDrawDist),
				InteriorPlacements = InspectInteriorPlacements(inspection.Filter, camPos),
				AnotherPassRequested = StreamUpdateRequest,
				ProjectPlacementCount = editState.Placements.Count,
				ProjectStreamingCandidates = editStreaming.Candidates,
				ProjectStreamingSubmitted = editStreaming.Submitted,
				ProjectModelLoadsThisPass = editStreaming.ModelLoads,
				ProjectWaitingPlacements = editStreaming.WaitingPlacements,
				ProjectFailedPlacements = editStreaming.FailedPlacements,
				ProjectFailedPlacementKeys = failedProjectKeys,
				Matches = decisions.Count,
				ProjectPlacements = editState.Placements.Values.Where(placement =>
					string.IsNullOrWhiteSpace(inspection.Filter) ||
					placement.Name?.Contains(inspection.Filter, StringComparison.OrdinalIgnoreCase) == true ||
					placement.ModelId.Contains(inspection.Filter, StringComparison.OrdinalIgnoreCase) ||
					placement.Key.Contains(inspection.Filter, StringComparison.OrdinalIgnoreCase))
					.OrderBy(placement => Vector3.DistanceSquared(placement.Position, camPos)).Take(60).Select(placement => new
					{
						placement.Key, placement.ModelId, placement.Name, placement.Deleted,
						Position = VantaDiagnostics.Coordinates(placement.Position),
						SubmittedToStream = !placement.Deleted && editState.Entities.TryGetValue(placement.Key, out var entity)
							&& StreamEntities.CurrentSet.Contains(entity),
						DecodeFailed = Cache.IsFailed(placement.ModelId)
					}).ToArray(),
				Entities = decisions.OrderBy(row => row.Distance).Take(60).Select(row =>
				{
					var parent = Streamer.GetLodParentKey(row.Entity);
					var lod = row.Entity.Lod;
					bool submitted = _entityPool.TryGetValue(row.Key, out var entity) && StreamEntities.CurrentSet.Contains(entity);
					return new
					{
						row.Key, row.Entity.Name, row.Entity.ModelId,
						Position = VantaDiagnostics.Coordinates(row.Entity.Position),
						Level = lod?.Level, row.Distance, row.EvaluationDistance, row.Limit,
						ChildLodDistance = lod?.ChildLodDist,
						Decision = _terrainLodSuppressed.Contains(row.Key) && row.Decision == "selected"
							? "covered_by_terrain_fallback" : row.Decision,
						SubmittedToStream = submitted, DecodeFailed = Cache.IsFailed(row.Entity.ModelId),
						row.LinkedChildren, row.ExpectedChildren, row.ReadyChildren,
						ResolvedParent = parent.HasValue ? $"{parent.Value.MapId}#{parent.Value.Index}" : null,
						DumpParent = lod?.Parent?.Name
					};
				}).ToArray()
			});
		}
	}
}
