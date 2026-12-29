using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using Vanta.Core.Editor;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Map;

namespace Vanta.Games.GTA6;

/// <summary>Places to go to and the list of changes of the project.</summary>
public partial class GTA6Map : IMapPlacesSession
{
	public IReadOnlyList<MapPlace> ListPlaces(CancellationToken cancellation)
	{
		var interiors = Volatile.Read(ref _interiors) ?? new List<InteriorInstance>();
		var places = interiors.AsParallel().AsOrdered().WithCancellation(cancellation)
			.Select(i => new MapPlace(InteriorName(i), MapPlaceKind.Interior, FileManager == null ? "" : MapPlaces.RoomWords(FileManager.RoomNamesOf(i)), i.Position, i)).ToList();
		try
		{
			if (FileManager != null)
				places.AddRange(FileManager.ScenePlaces(cancellation).Select(s => new MapPlace(s.Name, MapPlaceKind.Scene, "", s.Position)));
		}
		// an index without the story pack: the interiors are still there
		catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { Console.Write("GTA6Map", "Scenes left out of the places: " + ex.Message); }
		return places;
	}

	public (Vector3 Position, Vector3 Direction)? ViewInside(MapPlace place, IReadOnlyList<string> words) =>
		place?.Handle is InteriorInstance interior && FileManager != null
			? MapPlaces.Inside(MapPlaces.Named(FileManager.RoomsOf(interior), FileManager.RoomNamesOf(interior).ToList(), words)) : null;

	public IReadOnlyList<MapChange> ListChanges()
	{
		var state = Volatile.Read(ref _editState);
		var originals = OriginalsOf(state);
		return state.Placements.Values.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ThenBy(p => p.Key, StringComparer.OrdinalIgnoreCase)
			.Select(p => Describe(p, originals.GetValueOrDefault(p.Key))).ToList();
	}

	/// <summary>The objects of the project as the base map has them; those edited on the map since it was opened are known by their entities.</summary>
	private static ImmutableDictionary<string, MapEditPlacement> OriginalsOf(EditState state) => state.Originals.SetItems(state.Entities.Values
		.Where(e => e.Original != null && !IsNewPlacement(e.Key) && state.Placements.ContainsKey(e.Key))
		.Select(e => KeyValuePair.Create(e.Key, e.Original)));

	internal static MapChange Describe(MapEditPlacement now, MapEditPlacement before)
	{
		var kind = now.Deleted ? MapChangeKind.Deleted : IsNewPlacement(now.Key) ? MapChangeKind.Added : MapChangeKind.Changed;
		bool compare = kind == MapChangeKind.Changed && before != null;
		return new MapChange(now.Key, now.Name ?? now.ModelId, now.ModelId, kind, now.Position,
			compare ? Vector3.Distance(now.Position, before.Position) : 0f,
			compare && MathF.Abs(Quaternion.Dot(now.Rotation, before.Rotation)) < 0.99999f,
			compare && Vector3.Distance(now.Scale, before.Scale) > 1e-4f);
	}

	public int RevertChanges(EditorScene editor, IReadOnlyCollection<string> keys)
	{
		var state = Volatile.Read(ref _editState);
		var placements = state.Placements.RemoveRange(keys);
		int reverted = state.Placements.Count - placements.Count;
		if (reverted == 0)
			return 0;
		var saved = _savedPlacements;
		if (placements.Count == saved.Count && placements.All(pair => saved.TryGetValue(pair.Key, out var value) && pair.Value == value))
			placements = saved;
		var after = new EditState(NextGeneration(), state.Path, placements, OriginalsOf(state), new(StringComparer.OrdinalIgnoreCase));
		editor?.ClearSelection();
		RestoreEditState(after);
		editor?.AddStateStep("Reverter", redo => RestoreEditState(redo ? after : state));
		return reverted;
	}
}
