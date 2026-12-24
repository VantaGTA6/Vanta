using System;
using System.Collections.Generic;
using System.Linq;
using Vanta.Core.Editor;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Map;

namespace Vanta.Games.GTA6;

// From afar the map draws simplified models. A click on one that stands for a single object brings that object in its place.
public partial class GTA6Map
{
	private sealed record DetailRequest(EditorScene Editor, Entity Distant, bool Add);

	/// <summary>A detailed placement kept on the map at any distance while it is selected.</summary>
	private sealed class ShownDetail(MapFile file, int index, EditorScene editor)
	{
		public readonly MapFile File = file;
		public readonly string Key = $"{file.Id}#{index}";
		public readonly EditorScene Editor = editor;
		/// <summary>Set by the editor once it has selected the object.</summary>
		public volatile Entity Selected;
	}

	private volatile DetailRequest _detailRequest;

	// Only the streaming thread uses these.
	private readonly Dictionary<(string MapId, int Index), ShownDetail> _shownDetails = new();
	private readonly Dictionary<string, MapFile> _editedFarFiles = new(StringComparer.OrdinalIgnoreCase);

	public override void SelectDetail(EditorScene editor, Entity distant, bool add)
	{
		_detailRequest = new DetailRequest(editor, distant, add);
		StreamUpdateRequest = true;
	}

	/// <summary>Files of the camera's surroundings, and those of the details shown from afar.</summary>
	private List<MapFile> FilesToStream()
	{
		var files = new List<MapFile>(Streamer.Files);
		if (_shownDetails.Count > 0)
		{
			var ids = files.Select(file => file.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
			foreach (var detail in _shownDetails.Values)
				if (ids.Add(detail.File.Id))
					files.Add(detail.File);
		}
		return files;
	}

	private void UpdateShownDetails()
	{
		foreach (var (id, detail) in _shownDetails.ToArray())
			if (detail.Selected is { } entity && detail.Editor.CurrentSelection.Items?.Any(item => item.Entity == entity) != true)
				_shownDetails.Remove(id);

		if (_detailRequest is not { } request)
			return;
		_detailRequest = null;
		string key = _entityPool.FirstOrDefault(entry => entry.Value == request.Distant).Key;
		if (key == null)
			return;
		var file = Streamer.Files.FirstOrDefault(f => string.Equals(f.Id, SourceMap(key), StringComparison.OrdinalIgnoreCase));
		int index = SourceIndex(key);
		if (file != null && Streamer.FindDetail(file, index) is { } found && !Cache.IsFailed(found.File.Entities[found.Index].ModelId))
		{
			var detail = new ShownDetail(found.File, found.Index, request.Editor);
			_shownDetails[(found.File.Id, found.Index)] = detail;
			_focus = new FocusRequest(detail.Key, request.Editor, null, Environment.TickCount64 + 30_000, request.Add, detail);
			return;
		}

		// No object behind it: a large piece is left alone, a small one is selected as it is.
		bool large = file != null && MapStreamer.GetLodTier(file.Entities[index].Lod?.Level) > 1;
		request.Distant.Distant = large ? DistantModel.ManyObjects : DistantModel.None;
		request.Editor.Invoke(() => request.Editor.Select(large ? default : new EditorSelectionItem(this, request.Distant), request.Add));
	}

	/// <summary>
	/// The file an edited placement comes from. It is needed to hide the simplified model of an object that was moved, also when
	/// the camera is too far for the file to be loaded. A few are read per pass.
	/// </summary>
	private MapFile FindEditedFile(string mapId, Dictionary<string, MapFile> loaded, ref int reads)
	{
		if (loaded.TryGetValue(mapId, out var file) || _editedFarFiles.TryGetValue(mapId, out file))
			return file;
		if (reads-- <= 0)
		{
			StreamUpdateRequest = true;
			return null;
		}
		return _editedFarFiles[mapId] = _dump?.ReadMapFileIfAvailable(mapId);
	}
}
