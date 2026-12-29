using System.Collections.Generic;
using System.Numerics;

namespace Vanta.Core.Engine;

/// <summary>
/// A room of a building: a box in the building's own space. Under a roof the open sky lights nothing, so a view from inside
/// a room gets an even, colourless light of the same strength instead of the sky's (<see cref="Vanta.Core.Rendering.EnvironmentMap.IndoorCube"/>).
/// </summary>
public readonly record struct IndoorSpace(Vector3 Position, Quaternion Rotation, Vector3 Min, Vector3 Max)
{
	public bool Contains(Vector3 point)
	{
		var p = Vector3.Transform(point - Position, Quaternion.Conjugate(Rotation));
		return p.X >= Min.X && p.Y >= Min.Y && p.Z >= Min.Z && p.X <= Max.X && p.Y <= Max.Y && p.Z <= Max.Z;
	}

	/// <summary>The same room seen from another space.</summary>
	public IndoorSpace In(in Matrix4x4 space, Quaternion turn) => this with { Position = Vector3.Transform(Position, space), Rotation = Quaternion.Normalize(turn * Rotation) };

	public static bool AnyContains(IReadOnlyList<IndoorSpace> rooms, Vector3 point)
	{
		for (int i = 0; i < (rooms?.Count ?? 0); i++)
			if (rooms[i].Contains(point)) return true;
		return false;
	}
}
