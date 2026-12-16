using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Threading;
using Vanta.Core.Editor;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Physics;
using Vanta.Games.GTA6.Integration.Map;
using Vanta.Games.GTA6.Integration.Names;

namespace Vanta.Games.GTA6;

public partial class GTA6Map : IMapAuthoredTerrainSession
{
	private static readonly ImmutableDictionary<string, MapEditPlacement> EmptyPlacements =
		ImmutableDictionary.Create<string, MapEditPlacement>(StringComparer.OrdinalIgnoreCase);

	private sealed record EditState(int Generation, string Path, ImmutableDictionary<string, MapEditPlacement> Placements,
		ImmutableDictionary<string, MapEditPlacement> Originals, ConcurrentDictionary<string, EditablePlacement> Entities);

	private EditState _editState = new(0, null, EmptyPlacements, EmptyPlacements, new(StringComparer.OrdinalIgnoreCase));
	private ImmutableDictionary<string, MapEditPlacement> _savedPlacements = EmptyPlacements;
	private MapTerrainPreviewSet _authoredTerrain;
	private MapTerrainPreviewSet AuthoredTerrain => _authoredTerrain ??= new(this);
	public void AddAuthoredTerrainPreview(string path, AuthoredTerrainDocument document) => AuthoredTerrain.Add(path, document);
	public int ClearAuthoredTerrainPreviews() => AuthoredTerrain.Clear();
	private Dictionary<uint, ArchetypeLod> _assetCatalog;
	private MapEditAsset[] _searchableAssets;
	private MapEditPlacement[] _copiedPlacements = [];
	private int _streamEditGeneration;
	private ImmutableDictionary<string, MapEditPlacement> _indexedEdits;
	private readonly MapEditSpatialIndex _editSpatialIndex = new();
	private readonly List<(MapEditPlacement Placement, float Distance)> _pendingProjectLoads = new();
	private readonly Dictionary<string, HashSet<int>> _editedSourceIndices = new(StringComparer.OrdinalIgnoreCase);
	private readonly bool _previewEditableCollision = Environment.GetEnvironmentVariable("VANTA_PREVIEW_EDITABLE_COLLISION") == "1";

	public string ProjectPath => Volatile.Read(ref _editState).Path;
	public bool HasUnsavedChanges => !ReferenceEquals(Volatile.Read(ref _editState).Placements, _savedPlacements)
		|| _authoredTerrain?.IsDirty == true;

	public void NewProject()
	{
		AuthoredTerrain.Replace([]);
		ReplaceProject(null, EmptyPlacements, EmptyPlacements);
	}

	public void OpenProject(string path)
	{
		path = Path.GetFullPath(path);
		var project = MapEditProject.LoadComplete(path);
		var placements = project.Placements;
		if (_dump == null)
			throw new InvalidOperationException("O mapa base ainda está carregando.");

		var originals = EmptyPlacements.ToBuilder();
		var overrides = EmptyPlacements.ToBuilder();
		foreach (var placement in placements.Where(p => IsNewPlacement(p.Key)))
			overrides.Add(placement.Key, placement);
		foreach (var group in placements.Where(p => !IsNewPlacement(p.Key)).GroupBy(p => SourceMap(p.Key), StringComparer.OrdinalIgnoreCase))
		{
			var file = _dump.ReadMapFile(group.Key);
			foreach (var placement in group)
			{
				int index = SourceIndex(placement.Key);
				if (file.Space is not (MapSpace.World or MapSpace.WorldInterior)
					|| (uint)index >= (uint)file.Entities.Count || file.Entities[index] is not { Render: true } original
					|| MapStreamer.GetLodTier(original.Lod?.Level) != 0
					|| !string.Equals(original.ModelId, placement.ModelId, StringComparison.OrdinalIgnoreCase))
					throw new InvalidDataException($"A entidade {placement.Key} não corresponde a esta versão do mapa base.");
				string key = $"{file.Id}#{index}";
				if (overrides.ContainsKey(key))
					throw new InvalidDataException($"A entidade {key} aparece mais de uma vez no projeto.");
				overrides.Add(key, placement with { Key = key });
				originals.Add(key, GetBasePlacement(key, original));
			}
		}
		// Preview documents and bindings must all be admissible before replacing native placement state.
		AuthoredTerrain.Replace(project.TerrainPreviewPaths);
		ReplaceProject(path, overrides.ToImmutable(), originals.ToImmutable());
	}

	public void SaveProject(string path)
	{
		path = Path.GetFullPath(path);
		if (!path.EndsWith(".vanta-map.json", StringComparison.OrdinalIgnoreCase))
			throw new ArgumentException("Use a extensão .vanta-map.json para salvar o projeto.");
		var state = Volatile.Read(ref _editState);
		MapEditProject.Save(path, state.Placements.Values.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase), AuthoredTerrain.Paths);
		AuthoredTerrain.MarkSaved();
		_savedPlacements = state.Placements;
		Volatile.Write(ref _editState, state with { Path = path });
	}

	private void ReplaceProject(string path, ImmutableDictionary<string, MapEditPlacement> placements,
		ImmutableDictionary<string, MapEditPlacement> originals)
	{
		ClearClothPreview();
		var previous = Volatile.Read(ref _editState);
		_savedPlacements = placements;
		Volatile.Write(ref _editState, new EditState(previous.Generation + 1, path, placements, originals, new(StringComparer.OrdinalIgnoreCase)));
		var editor = Scene?.SceneMan?.EditorScene as EditorScene;
		editor?.ClearSelection();
		editor?.ClearUndoHistory();
		StreamUpdateRequest = true;
	}

	public bool Add(EditorScene editor, string modelName)
	{
		if (editor?.CurrentPlayer?.Camera is not { } camera || Streamer == null || _dump == null)
			return false;
		modelName = modelName?.Trim();
		if (string.IsNullOrEmpty(modelName))
			return false;

		var model = ResolvePlacementModel(modelName);
		if (model == null)
			throw new InvalidOperationException($"Modelo não encontrado no catálogo do mapa: {modelName}.");
		var transform = new Transform(camera.Position + camera.ViewDirection * 12f, Quaternion.Identity, Vector3.One);
		return editor.CreateObjects(this, [new BaseCreateArgs(in transform)
		{
			Type = BaseCreateType.Entity,
			AssetName = model.Name ?? modelName,
			InstanceData = new PlacementAsset(model.ModelId)
		}]) == 1;
	}

	public bool HasCopiedPlacements => _copiedPlacements.Length > 0;

	public bool CopySelection(EditorScene editor)
	{
		var selected = GetEditableSelection(editor);
		if (selected == null)
			return false;
		_copiedPlacements = selected;
		return true;
	}

	public bool PasteSelection(EditorScene editor)
	{
		if (!HasCopiedPlacements || editor?.CurrentPlayer?.Camera is not { } camera)
			return false;
		Vector3 anchor = camera.Position + camera.ViewDirection * 12f;
		return CreatePlacementCopies(editor, _copiedPlacements, anchor - _copiedPlacements[0].Position);
	}

	public bool Duplicate(EditorScene editor)
	{
		var selected = GetEditableSelection(editor);
		return selected != null && CreatePlacementCopies(editor, selected, Vector3.UnitX * 2f);
	}

	public bool Delete(EditorScene editor)
	{
		if (GetEditableSelection(editor) == null)
			return false;
		editor.DeleteSelection();
		return true;
	}

	private MapEditPlacement[] GetEditableSelection(EditorScene editor)
	{
		if (editor?.CurrentSelection?.Items is not { Length: > 0 } items ||
			items.Any(item => item.Type != EditorSelectionType.Entity || item.InstanceID >= 0 ||
				item.Entity is not EditablePlacement placement || !Owns(placement) || placement.Accepted.Deleted))
			return null;
		return items.Select(item => ((EditablePlacement)item.Entity).Accepted).DistinctBy(placement => placement.Key).ToArray();
	}

	private bool CreatePlacementCopies(EditorScene editor, MapEditPlacement[] placements, Vector3 offset)
	{
		var objects = new BaseCreateArgs[placements.Length];
		for (int i = 0; i < placements.Length; i++)
		{
			var copy = placements[i] with { Position = placements[i].Position + offset };
			if (!ValidTransform(copy))
				return false;
			var transform = new Transform(copy.Position, copy.Rotation, copy.Scale);
			objects[i] = new BaseCreateArgs(in transform)
			{
				Type = BaseCreateType.Entity,
				AssetName = copy.Name,
				InstanceData = new PlacementAsset(copy.ModelId)
			};
		}
		return editor.CreateObjects(this, objects) == objects.Length;
	}

	private ArchetypeLod ResolvePlacementModel(string name)
	{
		if (_dump == null)
			return null;
		_assetCatalog ??= _dump.ReadArchetypeLods();
		if (MapEditProject.IsValidModelId(name))
			return _assetCatalog.Values.FirstOrDefault(model =>
				string.Equals(model.ModelId, name, StringComparison.OrdinalIgnoreCase));
		return _assetCatalog.TryGetValue(NameHash.Joaat(name), out var model) && MapEditProject.IsValidModelId(model.ModelId)
			? model : null;
	}

	public IReadOnlyList<MapEditAsset> FindAssets(string query)
	{
		if (_dump == null)
			return Array.Empty<MapEditAsset>();
		_assetCatalog ??= _dump.ReadArchetypeLods();
		_searchableAssets ??= _assetCatalog.Values.Where(model => MapEditProject.IsValidModelId(model.ModelId))
			.Select(model => new MapEditAsset(model.Name ?? model.ModelId, model.ModelId))
			.Distinct()
			.OrderBy(model => model.Name, StringComparer.OrdinalIgnoreCase).ToArray();
		query = query?.Trim() ?? "";
		return _searchableAssets.Where(model => model.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
			|| model.ModelId.Contains(query, StringComparison.OrdinalIgnoreCase)).Take(80).ToArray();
	}

	private sealed record PlacementAsset(string ModelId);

	public override BaseObject CreateObject(in BaseCreateArgs args)
	{
		if (args.Type.Name != "Entity")
			return null;
		var asset = args.InstanceData as PlacementAsset;
		var modelId = asset?.ModelId;
		if (modelId == null && !string.IsNullOrWhiteSpace(args.AssetName))
			modelId = ResolvePlacementModel(args.AssetName)?.ModelId;
		if (modelId == null)
			return null;

		var transform = args.Transform;
		var state = Volatile.Read(ref _editState);
		var placement = new MapEditPlacement($"new:{Guid.NewGuid():N}", modelId, args.AssetName,
			transform.Position, transform.Orientation, transform.Scale, false);
		if (!ValidTransform(placement))
			return null;
		var entity = new EditablePlacement(this, state.Generation, placement, piece: null, original: null);
		InsertObject(entity);
		return entity;
	}

	public override void InsertObject(BaseObject obj)
	{
		if (obj is EditablePlacement placement && Owns(placement))
			RecordEdit(placement, deleted: false);
	}

	public override void DeleteObject(BaseObject obj)
	{
		if (obj is EditablePlacement placement && Owns(placement))
			RecordEdit(placement, deleted: true);
	}

	private bool Owns(EditablePlacement entity) =>
		ReferenceEquals(entity.Owner, this) && entity.Generation == Volatile.Read(ref _editState).Generation;

	private void RecordEdit(EditablePlacement entity, bool deleted)
	{
		var state = Volatile.Read(ref _editState);
		if (entity.Owner != this || entity.Generation != state.Generation)
			return;
		var current = new MapEditPlacement(entity.Key, entity.ModelId, entity.Name,
			entity.Position, entity.Orientation, entity.Scale, deleted);
		if (!ValidTransform(current))
		{
			var accepted = entity.Accepted;
			entity.SetTransform(accepted.Position, accepted.Rotation, accepted.Scale);
			return;
		}
		entity.Accepted = current;
		var placements = current == entity.Original || (deleted && IsNewPlacement(current.Key))
			? state.Placements.Remove(entity.Key) : state.Placements.SetItem(entity.Key, current);
		if (ReferenceEquals(placements, state.Placements))
			return;
		var saved = _savedPlacements;
		if (placements.Count == saved.Count && placements.All(pair => saved.TryGetValue(pair.Key, out var value) && pair.Value == value))
			placements = saved;
		if (!deleted || !IsNewPlacement(entity.Key))
			state.Entities[entity.Key] = entity;
		else
			state.Entities.TryRemove(entity.Key, out _);
		Volatile.Write(ref _editState, state with { Placements = placements });
		StreamUpdateRequest = true;
	}

	private static MapEditPlacement GetBasePlacement(string key, MapEntity entry)
	{
		var orientation = entry.RotationWorld;
		orientation = orientation.LengthSquared() > 1e-6f ? Quaternion.Normalize(orientation) : Quaternion.Identity;
		float xy = entry.ScaleXY > 1e-4f ? entry.ScaleXY : 1f;
		float z = entry.ScaleZ > 1e-4f ? entry.ScaleZ : 1f;
		return new MapEditPlacement(key, entry.ModelId, string.IsNullOrEmpty(entry.Name) ? entry.ModelId : entry.Name,
			entry.Position, orientation, new Vector3(xy, xy, z), false);
	}

	private Entity CreateStreamedPlacement(string key, MapEntity entry, Piece piece)
	{
		var placement = GetBasePlacement(key, entry);
		if (key.StartsWith("mlo:", StringComparison.Ordinal) || MapStreamer.GetLodTier(entry.Lod?.Level) != 0)
			return new Entity(piece, placement.Position, placement.Rotation, placement.Scale) { EditorLocked = true, Name = placement.Name };
		return new EditablePlacement(this, _streamEditGeneration, placement, piece, placement);
	}

	private EditablePlacement FindTrackedPlacement(string key)
	{
		var state = Volatile.Read(ref _editState);
		return state.Generation == _streamEditGeneration && state.Entities.TryGetValue(key, out var entity) ? entity : null;
	}

	private EditState PrepareEditorStreaming()
	{
		var state = Volatile.Read(ref _editState);
		if (_streamEditGeneration != state.Generation)
		{
			_entityPool.Clear();
			_streamEditGeneration = state.Generation;
		}
		if (!ReferenceEquals(_indexedEdits, state.Placements))
		{
			_editedSourceIndices.Clear();
			_editSpatialIndex.Rebuild(state.Placements.Values);
			foreach (var key in state.Placements.Keys)
			{
				if (IsNewPlacement(key))
					continue;
				var map = SourceMap(key);
				if (!_editedSourceIndices.TryGetValue(map, out var indices))
					_editedSourceIndices.Add(map, indices = new());
				indices.Add(SourceIndex(key));
			}
			_indexedEdits = state.Placements;
		}
		return state;
	}

	private HashSet<(string MapId, int Index)> GetReplacedParents()
	{
		if (_editedSourceIndices.Count == 0)
			return null;

		var replaced = new HashSet<(string MapId, int Index)>();
		var files = Streamer.Files.ToDictionary(file => file.Id, StringComparer.OrdinalIgnoreCase);
		foreach (var (map, indices) in _editedSourceIndices)
		{
			if (!files.TryGetValue(map, out var file))
				continue;
			foreach (int index in indices)
			{
				var child = (uint)index < (uint)file.Entities.Count ? file.Entities[index] : null;
				while (child != null && Streamer.GetLodParentKey(child) is { } key && files.TryGetValue(key.MapId, out var parentFile)
					&& (uint)key.Index < (uint)parentFile.Entities.Count)
				{
					var parent = parentFile.Entities[key.Index];
					if (parent?.Lod?.NumChildren != 1 || !replaced.Add((parentFile.Id, key.Index)))
						break;
					child = parent;
				}
			}
		}
		return replaced;
	}

	private (int Candidates, int Submitted, int ModelLoads, int WaitingPlacements, int FailedPlacements) StreamEditedPlacements(
		EditState state, Vector3 camera, float drawDistance, bool loadTextures, int maxLoads, List<string> failedKeys)
	{
		int loadBudget = Math.Min(maxLoads, 8);
		int candidates = 0;
		int submitted = 0;
		int modelLoads = 0;
		int waiting = 0;
		int failed = 0;
		_pendingProjectLoads.Clear();
		foreach (var placement in _editSpatialIndex.Candidates(camera, drawDistance))
		{
			candidates++;
			float distance = Vector3.Distance(camera, placement.Position);
			if (distance > drawDistance)
				continue;

			if (Cache.TryGetCachedPiece(placement.ModelId, out var piece))
			{
				SubmitEditedPlacement(state, placement, piece, distance, drawDistance);
				submitted++;
			}
			else if (Cache.IsFailed(placement.ModelId))
			{
				failed++;
				if (failedKeys is { Count: < 60 })
					failedKeys.Add(placement.Key);
			}
			else
			{
				_pendingProjectLoads.Add((placement, distance));
			}
		}

		_pendingProjectLoads.Sort(CompareProjectLoadPriority);
		foreach (var (placement, distance) in _pendingProjectLoads)
		{
			if (!Cache.TryGetCachedPiece(placement.ModelId, out var piece) && !Cache.IsKnown(placement.ModelId))
			{
				if (modelLoads == loadBudget)
				{
					waiting++;
					continue;
				}
				modelLoads++;
				piece = Cache.GetOrLoadPiece(placement.ModelId, placement.Name, loadTextures);
				if (piece == null)
					Console.Write("GTA6Map", $"Falha ao carregar o modelo do projeto: {placement.ModelId}.");
			}
			if (piece == null)
			{
				failed++;
				if (failedKeys is { Count: < 60 })
					failedKeys.Add(placement.Key);
				continue;
			}

			SubmitEditedPlacement(state, placement, piece, distance, drawDistance);
			submitted++;
		}
		if (waiting != 0)
			StreamUpdateRequest = true;
		return (candidates, submitted, modelLoads, waiting, failed);
	}

	internal static int CompareProjectLoadPriority((MapEditPlacement Placement, float Distance) left,
		(MapEditPlacement Placement, float Distance) right)
	{
		int byDistance = left.Distance.CompareTo(right.Distance);
		return byDistance != 0 ? byDistance : StringComparer.OrdinalIgnoreCase.Compare(left.Placement.Key, right.Placement.Key);
	}

	private void SubmitEditedPlacement(EditState state, MapEditPlacement placement, Piece piece,
		float distance, float drawDistance)
	{
		var entity = state.Entities.GetOrAdd(placement.Key,
			_ => new EditablePlacement(this, state.Generation, placement, piece, state.Originals.GetValueOrDefault(placement.Key)));
		if (entity.Piece != piece)
			entity.SetPiece(piece);
		entity.LodDistMax = drawDistance;
		entity.CurrentDistance = distance;
		entity.StreamingDistance = distance;
		StreamEntities.Add(entity);

		if (_previewEditableCollision && distance <= StreamPhysicsRange
			&& entity.GetCollisionPreview(placement, piece.Collider) is { } collision)
			StreamPhysics.Add(collision);
	}

	private static bool ValidTransform(MapEditPlacement placement) =>
		float.IsFinite(placement.Position.LengthSquared()) && float.IsFinite(placement.Scale.LengthSquared())
		&& float.IsFinite(placement.Rotation.LengthSquared()) && placement.Rotation.LengthSquared() > 0f;

	private static bool IsNewPlacement(string key) => key.StartsWith("new:", StringComparison.OrdinalIgnoreCase);
	private static string SourceMap(string key) => key[..key.LastIndexOf('#')];
	private static int SourceIndex(string key) => int.Parse(key.AsSpan(key.LastIndexOf('#') + 1), CultureInfo.InvariantCulture);

	internal sealed class EditableCollisionPreview
	{
		internal const string VerifiedModelId = "levels.rpf@fe720c010";
		internal const string MirroredModelId = "levels.rpf@fe7228010";

		internal static bool SupportsModel(string modelId) =>
			string.Equals(modelId, VerifiedModelId, StringComparison.OrdinalIgnoreCase)
			|| string.Equals(modelId, MirroredModelId, StringComparison.OrdinalIgnoreCase);

		private Collider _source;
		private Vector3 _scale;
		private Entity _entity;

		public Entity GetProxy(Level level, MapEditPlacement placement, Collider source)
		{
			// Only project additions are supported. The world terrain tiles can contain an original object's collision.
			if (placement.Deleted || !IsNewPlacement(placement.Key)
				|| !SupportsModel(placement.ModelId)
				|| source is not { ColliderType: ColliderType.Compound, CompoundParts.Length: 13 }
				|| Array.Exists(source.CompoundParts, part => part is not { ColliderType: ColliderType.Box })
				|| !float.IsFinite(placement.Scale.LengthSquared())
				|| placement.Scale.X == 0f || placement.Scale.Y == 0f || placement.Scale.Z == 0f)
				return null;

			Collider collider;
			if (ReferenceEquals(source, _source) && _entity != null && _scale == placement.Scale)
			{
				if (_entity.Position == placement.Position && _entity.Orientation == placement.Rotation)
					return _entity;
				collider = _entity.Piece.Collider;
			}
			else
			{
				var boxes = source.CompoundParts;
				if (placement.Scale != Vector3.One)
				{
					boxes = new Collider[boxes.Length];
					for (int i = 0; i < boxes.Length; i++)
						boxes[i] = ScaleBox(source.CompoundParts[i], placement.Scale);
				}
				// Register the authored shapes only once, without an additional aggregate shape.
				collider = new Collider(ColliderType.Compound) { PartChildren = boxes };
			}

			// The physics stream removes the previous entity before adding its replacement.
			_entity = new Entity(new Piece { Collider = collider }, placement.Position, placement.Rotation)
			{
				Level = level,
				PhysicsType = PhysicsObjectType.Static,
			};
			_source = source;
			_scale = placement.Scale;
			return _entity;
		}

		private static Collider ScaleBox(Collider box, Vector3 scale)
		{
			if (scale.X == scale.Y && scale.X == scale.Z)
			{
				return new Collider(ColliderType.Box)
				{
					PartSize = box.PartSize * MathF.Abs(scale.X),
					PartTransform = box.PartTransform,
					Position = box.Position * scale,
				};
			}

			return CreateScaledBoxHull(box, scale);
		}
	}

	private static Collider CreateScaledBoxHull(Collider box, Vector3 scale)
	{
		// Store the corners relative to the center, with the box rotation
		// followed by scaling in placement-local space.
		Span<Vector3> corners = stackalloc Vector3[8];
		Vector3 half = box.PartSize * 0.5f;
		var rotation = box.Orientation;
		for (int i = 0; i < corners.Length; i++)
		{
			var corner = new Vector3((i & 1) == 0 ? -half.X : half.X,
				(i & 2) == 0 ? -half.Y : half.Y, (i & 4) == 0 ? -half.Z : half.Z);
			corners[i] = Vector3.Transform(corner, rotation) * scale;
		}
		return new Collider(ColliderType.ConvexHull)
		{
			Position = box.Position * scale,
			ConvexAutoOffset = true,
			PartMesh = new Mesh
			{
				VertexLayout = new VertexLayout("P"),
				VertexStride = 3 * sizeof(float),
				VertexCount = corners.Length,
				VertexData = MemoryMarshal.AsBytes(corners).ToArray(),
			},
		};
	}

	private sealed class EditablePlacement : Entity
	{
		public override bool IsMapPlacementEdit => true;

		internal GTA6Map Owner { get; }
		internal int Generation { get; }
		internal string Key { get; }
		internal string ModelId { get; }
		internal MapEditPlacement Original { get; }
		internal MapEditPlacement Accepted { get; set; }
		private EditableCollisionPreview _collisionPreview;

		internal Entity GetCollisionPreview(MapEditPlacement placement, Collider collider)
		{
			if (!EditableCollisionPreview.SupportsModel(placement.ModelId))
				return null;
			return (_collisionPreview ??= new EditableCollisionPreview()).GetProxy(Owner, placement, collider);
		}
		public override bool EditorLocked
		{
			get => base.EditorLocked || (Owner != null && !Owner.Owns(this));
			set => base.EditorLocked = value;
		}

		internal EditablePlacement(GTA6Map owner, int generation, MapEditPlacement placement, Piece piece, MapEditPlacement original)
			: base(piece, placement.Position, placement.Rotation, placement.Scale)
		{
			Owner = owner;
			Generation = generation;
			Key = placement.Key;
			ModelId = placement.ModelId;
			Original = original;
			Accepted = placement;
			Name = placement.Name ?? placement.ModelId;
			Level = owner;
			StreamAutoCleanup = false;
			DisablePhysics = true;
		}

		public override void ApplyTransforms() => Owner.RecordEdit(this, deleted: false);

		public override void SetName(string name)
		{
			base.SetName(name);
			Owner.RecordEdit(this, deleted: false);
		}
	}
}
