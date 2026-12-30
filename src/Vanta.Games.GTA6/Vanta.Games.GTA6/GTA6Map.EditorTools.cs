using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using Vanta.Core.Editor;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Games.GTA6.Export;
using Vanta.Games.GTA6.Integration.Map;
using Vanta.Games.GTA6.Integration.Names;

namespace Vanta.Games.GTA6;

/// <summary>Map editor tools: ghost placement, "where" search, scene text and the Blender round-trip.</summary>
public partial class GTA6Map : IMapEditorToolsSession
{
	private EditorGhostPlacementTool _ghostTool;

	public bool BeginGhostPlacement(EditorScene editor, string modelId)
	{
		if (editor?.CurrentPlayer == null || _dump == null)
			return false;
		var model = ResolvePlacementModel(modelId?.Trim() ?? "")
			?? throw new InvalidOperationException($"Modelo não encontrado no catálogo do mapa: {modelId}.");
		return BeginGhost(editor, model.ModelId, model.Name, Quaternion.Identity, Vector3.One);
	}

	private bool BeginGhost(EditorScene editor, string id, string name, Quaternion rotation, Vector3 scale)
	{
		var piece = Cache.ReadPiece(id, name, LoadTexturesSetting.GetBool())
			?? throw new InvalidOperationException($"Não foi possível carregar o modelo {name ?? id}.");
		name ??= id;
		var ghost = new Entity(piece, Vector3.Zero, Quaternion.Identity, Vector3.One)
		{
			Level = this,
			Name = name,
			EditorLocked = true,
			DisablePhysics = true,
			StreamAutoCleanup = false,
		};
		int generation = Volatile.Read(ref _editState).Generation;
		_ghostTool ??= new EditorGhostPlacementTool(editor);
		_ghostTool.Begin(ghost, transform =>
		{
			// A project opened while placing invalidates the ghost.
			if (Volatile.Read(ref _editState).Generation != generation)
			{
				editor.CurrentPlayer?.EquipTool(editor.SelectTool);
				return false;
			}
			var placed = new Transform(transform.Position, transform.Orientation, transform.Scale);
			return editor.CreateObjects(this, [new BaseCreateArgs(in placed)
			{
				Type = BaseCreateType.Entity,
				AssetName = name,
				InstanceData = new PlacementAsset(id)
			}]) == 1;
		}, rotation, scale);
		return true;
	}

	public IReadOnlyList<MapPlacementMatch> FindPlacements(string query, bool wholeMap, int limit, CancellationToken cancellation)
	{
		query = query?.Trim() ?? "";
		if (query.Length == 0 || _dump is not { } dump)
			return Array.Empty<MapPlacementMatch>();
		limit = Math.Clamp(limit, 1, 5000);
		uint? hash = TryParseArchetypeHash(query);
		bool Matches(string name, string modelId, uint archetype) =>
			(name != null && name.Contains(query, StringComparison.OrdinalIgnoreCase))
			|| (modelId != null && modelId.Contains(query, StringComparison.OrdinalIgnoreCase))
			|| (hash is { } h && archetype == h);

		var state = Volatile.Read(ref _editState);
		var results = new List<MapPlacementMatch>();
		foreach (var placement in state.Placements.Values.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase))
		{
			if (!placement.Deleted && Matches(placement.Name, placement.ModelId, NameHash.Joaat(placement.Name ?? "")))
				results.Add(new MapPlacementMatch(placement.Key, placement.Name ?? placement.ModelId, placement.ModelId, placement.Position, true));
			if (results.Count >= limit)
				return results;
		}

		IEnumerable<MapFile> files;
		if (wholeMap)
		{
			files = dump.ReadIndex().Where(info => info.Space is MapSpace.World or MapSpace.WorldInterior)
				.Select(info => dump.ReadMapFileIfAvailable(info.Id)).Where(file => file != null);
		}
		else
		{
			files = SnapshotLoadedFiles();
		}
		foreach (var file in files)
		{
			cancellation.ThrowIfCancellationRequested();
			if (file.Space is not (MapSpace.World or MapSpace.WorldInterior))
				continue;
			for (int i = 0; i < file.Entities.Count; i++)
			{
				var entity = file.Entities[i];
				if (entity is not { Render: true } || MapStreamer.GetLodTier(entity.Lod?.Level) != 0
					|| !Matches(entity.Name, entity.ModelId, entity.Archetype))
					continue;
				string key = $"{file.Id}#{i}";
				if (state.Placements.ContainsKey(key))
					continue; // Listed above with its edited transform, or deleted.
				results.Add(new MapPlacementMatch(key, entity.Name ?? entity.ModelId ?? $"0x{entity.Archetype:x8}",
					entity.ModelId, entity.Position, false));
				if (results.Count >= limit)
					return results;
			}
		}
		return results;
	}

	private sealed record FocusRequest(string Key, EditorScene Editor, Vector3? CameraPosition, long Until, bool Add = false, ShownDetail Detail = null);

	/// <summary>The placement to select when the map shows it.</summary>
	private volatile FocusRequest _focus;

	public bool FocusPlacement(EditorScene editor, MapPlacementMatch match)
	{
		if (match == null || editor?.FrameView(match.Position, 3f) is not { } camera)
			return false;
		_focus = new FocusRequest(match.Key, editor, camera, Environment.TickCount64 + 30_000);
		StreamUpdateRequest = true;
		return true;
	}

	/// <summary>Called by the streaming thread for the placements it shows.</summary>
	private void SelectFocused(string key, Entity entity)
	{
		if (_focus is not { } focus || !string.Equals(focus.Key, key, StringComparison.OrdinalIgnoreCase))
			return;
		_focus = null;
		focus.Editor.Invoke(() =>
		{
			// The user went somewhere else in the meantime.
			if (Environment.TickCount64 > focus.Until || focus.Editor.CurrentPlayer is not { } player
				|| (focus.CameraPosition is { } camera && Vector3.Distance(player.Position, camera) > 1f)
				|| (entity is EditablePlacement placement && !Owns(placement)))
				return;
			focus.Editor.Select(new EditorSelectionItem(this, entity), focus.Add);
			if (focus.Detail != null)
				focus.Detail.Selected = entity;
			else
				focus.Editor.FrameSelection();
		});
	}

	private static uint? TryParseArchetypeHash(string query)
	{
		var digits = query.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? query.AsSpan(2) : query.AsSpan();
		return digits.Length is > 0 and <= 8 && (query.Length > digits.Length || digits.Length == 8)
			&& uint.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint value) ? value : null;
	}

	private MapFile[] SnapshotLoadedFiles()
	{
		// The streamer replaces its set while streaming; retry a torn enumeration.
		for (int attempt = 0; ; attempt++)
		{
			try { return Streamer?.Files.ToArray() ?? []; }
			catch (InvalidOperationException) when (attempt < 3) { Thread.Sleep(5); }
		}
	}

	public string CopySelectionAsText(EditorScene editor)
	{
		var selected = GetEditableSelection(editor);
		return selected == null ? null : MapSceneText.Write(selected);
	}

	public MapScenePasteResult PasteSceneText(EditorScene editor, string text, bool atCamera)
	{
		if (editor?.CurrentPlayer?.Camera is not { } camera || _dump == null)
			throw new InvalidOperationException("O editor de mapa não está pronto.");
		var document = MapSceneText.Parse(text);
		// Without an anchor line the positions are already absolute.
		Vector3 anchor = atCamera ? camera.Position + camera.ViewDirection * 12f : document.Anchor ?? Vector3.Zero;
		int skipped = document.SkippedLines;
		var objects = new List<BaseCreateArgs>();
		foreach (var item in document.Objects)
		{
			var model = ResolvePlacementModel(item.ModelId);
			if (model == null)
			{
				skipped++;
				continue;
			}
			var transform = new Transform(anchor + item.Position, item.Rotation, item.Scale);
			objects.Add(new BaseCreateArgs(in transform)
			{
				Type = BaseCreateType.Entity,
				AssetName = item.Name ?? model.Name ?? model.ModelId,
				InstanceData = new PlacementAsset(model.ModelId)
			});
		}
		if (objects.Count == 0)
			throw new InvalidDataException("Nenhum modelo do texto existe no catálogo deste mapa.");
		int created = editor.CreateObjects(this, objects);
		return new MapScenePasteResult(created, skipped + objects.Count - created);
	}

	public int ExportBlenderScene(string path, Vector3 center, float radius)
	{
		if (_dump == null)
			throw new InvalidOperationException("O mapa base ainda está carregando.");
		var state = Volatile.Read(ref _editState);
		var placements = new List<MapEditPlacement>();
		if (!(radius > 0f))
		{
			placements.AddRange(state.Placements.Values.Where(p => !p.Deleted).OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase));
		}
		else
		{
			// The origin of a building or a floor is often far from the part next to the camera: the size of its model counts too,
			// when it is loaded, as it is for what is drawn nearby.
			bool InArea(MapEditPlacement p) => Vector3.DistanceSquared(p.Position, center) <= radius * radius
				|| Cache.TryGetCachedPiece(p.ModelId, out var piece) && MapBlenderScene.Touches(p, piece.BoundingBox, center, radius);
			placements.AddRange(state.Placements.Values.Where(p => !p.Deleted && InArea(p))
				.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase));
			foreach (var file in SnapshotLoadedFiles().OrderBy(file => file.Id, StringComparer.OrdinalIgnoreCase))
			{
				if (file.Space is not (MapSpace.World or MapSpace.WorldInterior))
					continue;
				for (int i = 0; i < file.Entities.Count; i++)
				{
					var entity = file.Entities[i];
					string key = $"{file.Id}#{i}";
					if (entity is not { Render: true } || MapStreamer.GetLodTier(entity.Lod?.Level) != 0
						|| !MapEditProject.IsValidModelId(entity.ModelId) || state.Placements.ContainsKey(key))
						continue;
					var placement = GetBasePlacement(key, entity);
					if (InArea(placement))
						placements.Add(placement);
				}
			}
		}
		if (placements.Count == 0)
			throw new InvalidOperationException(radius > 0f
				? "Nenhum objeto editável nesta área. Aproxime a câmera ou aumente o raio."
				: "O projeto ainda não tem objetos editados ou adicionados.");
		var origin = radius > 0f
			? new Vector3(MathF.Round(center.X), MathF.Round(center.Y), MathF.Round(center.Z))
			: MapBlenderScene.SuggestOrigin(placements);
		MapBlenderScene.Write(path, state.Path, origin, placements);
		return placements.Count;
	}

	public MapSceneModelsResult ExportBlenderModels(string scenePath, int textureSize, IProgress<(int Done, int Total, long Bytes)> progress, CancellationToken cancellation)
	{
		if (FileManager == null)
			throw new InvalidOperationException("Os arquivos do jogo não estão carregados.");
		string path = Path.GetFullPath(scenePath);
		string stem = Path.GetFileName(path);
		if (stem.EndsWith(MapBlenderScene.Extension, StringComparison.OrdinalIgnoreCase))
			stem = stem[..^MapBlenderScene.Extension.Length];
		string folder = $"{stem}-modelos";
		var scene = MapBlenderScene.Read(path);
		var models = scene.Entries.OrderBy(e => Vector3.DistanceSquared(e.Position, scene.Origin)).Select(e => (e.ModelId, e.Name)).ToList();
		var files = SceneModelExport.Write(models, Path.Combine(Path.GetDirectoryName(path), folder), DecodeModel,
			FileManager.TryLoadTextureByHash, textureSize, progress, cancellation);
		MapBlenderScene.WriteModels(path, files.ToDictionary(f => f.Key, f => $"{folder}/{f.Value}"));
		int total = models.Select(m => m.ModelId).Distinct(StringComparer.OrdinalIgnoreCase).Count();
		return new MapSceneModelsResult(files.Count, total - files.Count, folder);
	}

	private Gta6DecodedDrawable DecodeModel(string modelId, string name)
	{
		if (!GTA6MapFileCache.TryParseModelId(modelId, out var archiveName, out var offset, out var member)
			|| Cache.GetArchive(archiveName) is not { } rpf)
			return null;
		var (d1, d2) = rpf.LoadResourceSegments(offset);
		if (d1.Length == 0)
			return null;
		var members = string.IsNullOrEmpty(member) ? null : Gta6DrawableDecoder.FindDictionaryMembers(d1);
		return Gta6DrawableDecoder.DecodeDrawable(d1, d2, name ?? modelId, member, members);
	}

	private sealed record BlenderImportToken(EditState State, MapSceneDiff Diff, IReadOnlyDictionary<string, MapEditPlacement> Bases);

	public MapSceneImportPreview PreviewBlenderImport(string path)
	{
		if (_dump == null)
			throw new InvalidOperationException("O mapa base ainda está carregando.");
		var document = MapBlenderScene.Read(path);
		var state = Volatile.Read(ref _editState);
		var files = new Dictionary<string, MapFile>(StringComparer.OrdinalIgnoreCase);
		var bases = new Dictionary<string, MapEditPlacement>(StringComparer.OrdinalIgnoreCase);
		MapEditPlacement Current(string key)
		{
			if (state.Placements.TryGetValue(key, out var edited))
				return edited.Deleted ? null : edited;
			if (IsNewPlacement(key))
				return null;
			var basePlacement = ReadBasePlacement(key, files);
			if (basePlacement != null)
				bases[basePlacement.Key] = basePlacement;
			return basePlacement;
		}
		var diff = MapBlenderScene.Compute(document, Current, () => $"new:{Guid.NewGuid():N}");
		var lines = MapBlenderScene.Describe(diff).Take(2000).ToList();
		if (diff.Changes.Count > lines.Count)
			lines.Add($"… e mais {diff.Changes.Count - lines.Count} alteração(ões).");
		return new MapSceneImportPreview(Path.GetFullPath(path), diff.Count(MapSceneChangeKind.Moved), diff.Count(MapSceneChangeKind.Added),
			diff.Count(MapSceneChangeKind.Deleted), diff.Unchanged, lines, diff.Warnings, new BlenderImportToken(state, diff, bases));
	}

	/// <summary>The unedited map placement for a source key, or null when the map no longer has an editable entity there.</summary>
	private MapEditPlacement ReadBasePlacement(string key, Dictionary<string, MapFile> files)
	{
		int separator = key.LastIndexOf('#');
		if (separator <= 0)
			return null;
		string map = key[..separator];
		if (!files.TryGetValue(map, out var file))
			files.Add(map, file = _dump.ReadMapFileIfAvailable(map));
		if (file == null || file.Space is not (MapSpace.World or MapSpace.WorldInterior)
			|| !int.TryParse(key.AsSpan(separator + 1), NumberStyles.None, CultureInfo.InvariantCulture, out int index)
			|| (uint)index >= (uint)file.Entities.Count || file.Entities[index] is not { Render: true } entity
			|| MapStreamer.GetLodTier(entity.Lod?.Level) != 0 || !MapEditProject.IsValidModelId(entity.ModelId))
			return null;
		return GetBasePlacement($"{file.Id}#{index}", entity);
	}

	public int ApplyBlenderImport(EditorScene editor, MapSceneImportPreview preview)
	{
		if (preview?.Token is not BlenderImportToken token)
			throw new ArgumentException("Prévia de importação inválida.", nameof(preview));
		var state = Volatile.Read(ref _editState);
		if (!ReferenceEquals(state, token.State))
			throw new InvalidOperationException("O projeto mudou depois da prévia. Abra a importação de novo.");
		var placements = state.Placements.ToBuilder();
		var originals = OriginalsOf(state).ToBuilder();
		foreach (var change in token.Diff.Changes)
		{
			var target = change.After ?? change.Before with { Deleted = true };
			string key = target.Key;
			if (IsNewPlacement(key))
			{
				if (change.Kind == MapSceneChangeKind.Deleted)
					placements.Remove(key);
				else
					placements[key] = target;
				continue;
			}
			if (!originals.TryGetValue(key, out var original))
			{
				if (!token.Bases.TryGetValue(key, out original))
					throw new InvalidOperationException($"A entidade {key} não foi encontrada no mapa base.");
				originals[key] = original;
			}
			if (target == original)
				placements.Remove(key);
			else
				placements[key] = target;
		}
		// A new generation rebuilds the streamed entities from the new placements; the saved snapshot stays, so the project is dirty.
		var after = new EditState(NextGeneration(), state.Path, placements.ToImmutable(), originals.ToImmutable(), new(StringComparer.OrdinalIgnoreCase));
		RestoreEditState(after);
		// Each state keeps its generation and entities, so the undo steps before and after this one stay valid.
		editor?.AddStateStep("Blender", redo => RestoreEditState(redo ? after : state));
		return token.Diff.Changes.Count;
	}

	private void RestoreEditState(EditState target)
	{
		ClearClothPreview();
		Volatile.Write(ref _editState, target with { Path = Volatile.Read(ref _editState).Path });
		StreamUpdateRequest = true;
	}
}
