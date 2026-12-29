using System;
using System.Collections.Generic;

namespace Vanta.Core.Engine;

/// <summary>An interior (MLO archetype) found in a map meta file.</summary>
public sealed record InteriorListItem(string Name, string Location, int Rooms, int Portals, int EntitySets, int Entities, object Handle)
{
	public override string ToString() => $"{Name}  ({Rooms} rooms, {Portals} portals, {EntitySets} sets, {Entities} entities)";
}

public sealed record InteriorRoomView(int Index, string Name, int Entities, int SetEntities, string Info);

public sealed record InteriorEntitySetView(int Index, string Name, int Entities, string Rooms);

public sealed record InteriorPortalView(int Index, int RoomFrom, int RoomTo, string Kind, int Entities);

/// <summary>A game whose interiors (rooms, portals, entity sets) can be opened from their map files. GTA VI: Rpf9FileManager.</summary>
public interface IInteriorProvider
{
	string InteriorsUnavailableReason { get; }

	/// <summary>Interiors defined in an Explorer file (a map meta resource); empty when it holds none.</summary>
	IReadOnlyList<InteriorListItem> InteriorsIn(GameArchiveFileInfo file);

	/// <summary>Interiors in the resource at "archive.rpf@hexoffset" (the form map tools and the World Editor use).</summary>
	IReadOnlyList<InteriorListItem> InteriorsAt(string location);

	/// <summary>The interiors placed on the map, from the game index; empty when it is not built.</summary>
	IReadOnlyList<(string Name, string Where, string Location)> KnownInteriors() => Array.Empty<(string, string, string)>();

	/// <summary>What the rooms of a listed interior are called, in a few words. Reads its file.</summary>
	string RoomWordsOf(string name, string location) => "";

	InteriorSession OpenInterior(InteriorListItem item);
}

/// <summary>An open interior: what to show (rooms, entity sets, guides) and the preview built from it.</summary>
public abstract class InteriorSession
{
	public string Name { get; protected set; }
	public IReadOnlyList<InteriorRoomView> Rooms { get; protected set; }
	public IReadOnlyList<InteriorEntitySetView> EntitySets { get; protected set; }
	public IReadOnlyList<InteriorPortalView> Portals { get; protected set; }

	/// <summary>Rooms shown (every room when opened).</summary>
	public HashSet<int> VisibleRooms { get; } = new();
	/// <summary>Entity sets shown (none when opened: the base interior).</summary>
	public HashSet<int> VisibleEntitySets { get; } = new();
	public bool ShowRoomBoxes { get; set; } = true;
	public bool ShowPortals { get; set; } = true;
	public bool ShowMarkers { get; set; } = true;
	public bool ShowModels { get; set; } = true;

	/// <summary>The preview (interior space, Z-up) and a report of what was placed.</summary>
	public abstract (PiecePack Pack, string Report) Build();
}
