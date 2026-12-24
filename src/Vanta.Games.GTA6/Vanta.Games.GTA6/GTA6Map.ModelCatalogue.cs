using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Vanta.Core.Editor;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Map;

namespace Vanta.Games.GTA6;

/// <summary>The map's models in the object browser, with a picture of each and a click to place them.</summary>
public partial class GTA6Map
{
	private MapEditAsset[] SearchableAssets()
	{
		if (Volatile.Read(ref _searchableAssets) is { } known)
			return known;
		if (_dump == null)
			return [];
		_assetCatalog ??= _dump.ReadArchetypeLods();
		var models = _assetCatalog.Values.Where(model => MapEditProject.IsValidModelId(model.ModelId))
			.Select(model => new MapEditAsset(model.Name ?? model.ModelId, model.ModelId))
			.Distinct()
			.OrderBy(model => model.Name, StringComparer.OrdinalIgnoreCase).ToArray();
		Volatile.Write(ref _searchableAssets, models);
		return models;
	}

	public override List<Asset> FindAssets(string query, int limit, out int total) =>
		MapModelSearch.Find(SearchableAssets(), query, limit, out total)
			.ConvertAll<Asset>(model => new MapModelAsset(this, model));

	private sealed class MapModelAsset : Asset
	{
		/// <summary>The map streams on the same disk and processors: few pictures at a time.</summary>
		private static readonly SemaphoreSlim Readers = new(2);

		private readonly GTA6Map _map;
		private readonly string _modelId;
		private int _request;

		internal MapModelAsset(GTA6Map map, MapEditAsset model)
		{
			_map = map;
			_modelId = model.ModelId;
			Level = map;
			Name = model.Name;
			DelayLoad = true;
		}

		public override void DelayLoadPiece()
		{
			base.DelayLoadPiece();
			int request = Interlocked.Increment(ref _request);
			Task.Run(async () =>
			{
				await Readers.WaitAsync();
				try
				{
					// Scrolled out of view while waiting.
					if (Volatile.Read(ref _request) != request)
						return;
					var piece = _map.Cache?.ReadPiece(_modelId, Name, LoadTexturesSetting.GetBool());
					if (Volatile.Read(ref _request) == request)
						Piece = piece;
				}
				finally { Readers.Release(); }
			});
		}

		public override void UnloadPiece()
		{
			Interlocked.Increment(ref _request);
			base.UnloadPiece();
		}

		public override bool BeginPlacement(EditorScene editor)
		{
			editor.Invoke(() =>
			{
				try { _map.BeginGhostPlacement(editor, _modelId); }
				catch (InvalidOperationException ex) { Vanta.Core.Engine.Console.Write("GTA6Map", ex.Message); }
			});
			return true;
		}
	}
}
