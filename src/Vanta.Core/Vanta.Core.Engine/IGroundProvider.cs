using System;
using System.Collections.Generic;
using System.Numerics;

namespace Vanta.Core.Engine;

public enum GroundKind { Collision, Navigation }

/// <summary>A collision mesh or navigation tile of the map: where it lies and how many bytes it takes.</summary>
public sealed record GroundItem(GroundKind Kind, string Archive, long Offset, Vector3 Min, Vector3 Max, long Size)
{
	public Vector3 Centre => (Min + Max) * 0.5f;

	/// <summary>False for one in the space of a prop or interior (it lies around the origin, not on the map).</summary>
	public bool OnMap { get; init; } = true;

	public string Location => $"{Archive}@{Offset:x}";
}

/// <summary>One surface of what is shown: its name, its colour (0xRRGGBB) and how many triangles it has.</summary>
public sealed record GroundSurface(uint Id, string Name, uint Colour, int Triangles);

/// <summary>What to show: meshes, without the surfaces in <paramref name="Hidden"/> and, with a radius, only what lies that near the centre.</summary>
public sealed record GroundView(IReadOnlyList<GroundItem> Items, Vector3 Centre, float Radius = 0, IReadOnlySet<uint> Hidden = null);

/// <summary>A game whose collision meshes and navigation tiles can be looked at. GTA VI: Rpf9FileManager.</summary>
public interface IGroundProvider
{
	string GroundUnavailableReason { get; }

	/// <summary>Every collision mesh and navigation tile. The first call reads the archives and takes a while.</summary>
	IReadOnlyList<GroundItem> GroundItems(Action<string, long, long> progress = null);

	/// <summary>The view in one piece, coloured by surface and with its centre at the origin, and every surface in it (hidden ones too).</summary>
	(PiecePack Pack, IReadOnlyList<GroundSurface> Surfaces) OpenGround(GroundView view);

	/// <summary>The view as a GLB file in map coordinates, one material per surface.</summary>
	void SaveGroundGlb(GroundView view, string path);
}
