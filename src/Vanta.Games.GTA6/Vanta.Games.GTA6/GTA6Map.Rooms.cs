using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Vanta.Core.Engine;

namespace Vanta.Games.GTA6;

public partial class GTA6Map
{
	/// <summary>Rooms this near are known before the camera gets there (the map streams again only after some metres).</summary>
	const float RoomDistance = 120f;

	int[] _roomBuildings = Array.Empty<int>();
	Task _roomRead = Task.CompletedTask;

	/// <summary>Tells the scene which rooms are near the camera, so that the sky does not light the inside of buildings.</summary>
	void UpdateRooms(Vector3 camera)
	{
		if (FileManager == null || !_roomRead.IsCompleted) return;
		var buildings = _interiors;
		var near = Enumerable.Range(0, buildings.Count).Where(i => Vector3.Distance(camera, buildings[i].Position) < RoomDistance).ToArray();
		if (near.AsSpan().SequenceEqual(_roomBuildings)) return;
		_roomBuildings = near;
		// the files are read once each, away from the thread that moves the camera
		_roomRead = Task.Run(() =>
		{
			List<IndoorSpace> rooms = near.SelectMany(i => FileManager.RoomsOf(buildings[i])).ToList();
			if (Scene is { } scene) scene.Rooms = rooms;
		});
	}
}
