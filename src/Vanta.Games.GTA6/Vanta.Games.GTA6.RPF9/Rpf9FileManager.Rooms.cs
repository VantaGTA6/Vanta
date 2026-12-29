#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Anim;
using Vanta.Games.GTA6.Integration.Interiors;
using Vanta.Games.GTA6.Integration.Map;

namespace Vanta.Games.GTA6.RPF9;

/// <summary>The rooms of the buildings on the map: inside them the sky gives no light.</summary>
public partial class Rpf9FileManager
{
	readonly object _roomLock = new();
	readonly Dictionary<string, Lazy<IReadOnlyList<MloArchetype>>> _roomFiles = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>The rooms of one building, in the world; none when its file cannot be read. Slow the first time.</summary>
	public IReadOnlyList<IndoorSpace> RoomsOf(InteriorInstance building)
	{
		if (string.IsNullOrEmpty(building.InteriorFile)) return Array.Empty<IndoorSpace>();
		return InteriorFile(building.InteriorFile).FirstOrDefault(m => m.NameHash == building.Archetype) is { } mlo ? Rooms(mlo, building.Position, building.RotationWorld) : Array.Empty<IndoorSpace>();
	}

	/// <summary>What the rooms of a building are called; codes without a known word among them. Slow the first time.</summary>
	public IEnumerable<string> RoomNamesOf(InteriorInstance building) => string.IsNullOrEmpty(building.InteriorFile) ? Array.Empty<string>()
		: InteriorFile(building.InteriorFile).FirstOrDefault(m => m.NameHash == building.Archetype)?.Rooms.Where(r => !r.IsLimbo).Select(r => r.Name) ?? Array.Empty<string>();

	public string RoomWordsOf(string name, string location) => MapPlaces.RoomWords(
		InteriorFile(location).FirstOrDefault(m => string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase))?.Rooms.Where(r => !r.IsLimbo).Select(r => r.Name) ?? Array.Empty<string>());

	/// <summary>The mission scenes whose place in the world is known.</summary>
	public IReadOnlyList<(string Name, Vector3 Position)> ScenePlaces(CancellationToken cancel)
	{
		lock (sceneryLock)
		{
			var places = CutscenePlaceList(cancel);
			return ListCutscenes().Select(c => (c.Name, Place: CutscenePlaces.Find(places, c.Name))).Where(c => c.Place != null)
				.Select(c => (c.Name, c.Place!.Value.Translation)).ToList();
		}
	}

	/// <summary>The objects of an interior file that the game's camera never shows, by their place in the file.</summary>
	public IEnumerable<int> UnseenIn(string interiorFile) =>
		InteriorFile(interiorFile).SelectMany(m => m.Entities).Where(e => e.Unseen && e.FileIndex >= 0).Select(e => e.FileIndex);

	IReadOnlyList<MloArchetype> InteriorFile(string location)
	{
		Lazy<IReadOnlyList<MloArchetype>>? file;
		lock (_roomLock)
			if (!_roomFiles.TryGetValue(location, out file))
				_roomFiles[location] = file = new(() =>
				{
					try { return InteriorsAt(location).Select(i => (MloArchetype)i.Handle).ToList(); }
					catch (Exception ex) when (ex is ArgumentException or IOException or InvalidDataException or IndexOutOfRangeException) { return Array.Empty<MloArchetype>(); }
				});
		return file.Value;
	}

	/// <summary>The rooms of an interior placed in the world, without the first one, which stands for the outside.</summary>
	public static IReadOnlyList<IndoorSpace> Rooms(MloArchetype interior, Vector3 position, Quaternion rotation) =>
		interior.Rooms.Where(r => !r.IsLimbo).Select(r => new IndoorSpace(position, Quaternion.Normalize(rotation), r.BoundsMin, r.BoundsMax)).ToList();

	public IReadOnlyList<IndoorSpace> ReadCutsceneRooms(string scene)
	{
		lock (sceneryLock)
		{
			if (CutscenePlaces.Find(CutscenePlaceList(default), scene) is not { } place || MapIntegration.Dump is not { } dump) return Array.Empty<IndoorSpace>();
			ReadSceneryLists(dump);
			Matrix4x4.Invert(place, out var toScene);
			var turn = Quaternion.CreateFromRotationMatrix(toScene);
			return scenery.Buildings.Where(b => Vector3.Distance(b.Position, place.Translation) < 150f)
				.SelectMany(RoomsOf).Select(r => r.In(toScene, turn)).ToList();
		}
	}
}
