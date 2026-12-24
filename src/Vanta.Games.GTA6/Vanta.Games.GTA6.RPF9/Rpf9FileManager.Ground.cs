#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.Integration.Index;
using Vanta.Games.GTA6.Integration.World;

namespace Vanta.Games.GTA6.RPF9;

/// <summary>Collision meshes and navigation tiles of the map for the Explorer's ground viewer.</summary>
public partial class Rpf9FileManager : IGroundProvider
{
	/// <summary>Triangles drawn at most, so that a wide area does not fill the memory.</summary>
	const int MaxGroundTriangles = 3_000_000;

	readonly object _groundLock = new();
	GroundIndex? _ground;

	static string? GroundFolder => GroundIndex.Archives.Select(a => IndexStore.Find(Path.GetFileName(IndexStore.IndexPath(a)), GTA6Game.DumpsFolder)).FirstOrDefault(p => p != null) is { } p ? Path.GetDirectoryName(p) : null;

	public string? GroundUnavailableReason => GroundFolder == null ? "the game index is not built yet (Tools, Build index)" : null;

	GroundIndex Ground(Action<string, long, long>? progress = null)
	{
		lock (_groundLock)
			return _ground ??= GroundIndex.Open(Folder, GroundFolder ?? "", progress) ?? throw new InvalidOperationException("The game index is not built yet.");
	}

	public IReadOnlyList<GroundItem> GroundItems(Action<string, long, long>? progress = null) => Ground(progress).Items.Select(i => i.Item).ToList();

	/// <summary>Triangles by surface over all the items of <paramref name="view"/>, nearest items first.</summary>
	Dictionary<uint, List<Vector3>> ReadGround(GroundView view)
	{
		var all = new Dictionary<uint, List<Vector3>>();
		int triangles = 0;
		foreach (var item in view.Items)
		{
			if (Ground().Read(item) is not { } mesh) continue;
			foreach (var (id, corners) in mesh.Surfaces)
			{
				if (!all.TryGetValue(id, out var l)) all[id] = l = new();
				int before = l.Count;
				if (view.Radius <= 0) l.AddRange(corners);
				else
					for (int i = 0; i + 2 < corners.Count; i += 3) GroundMesh.Cut(corners[i], corners[i + 1], corners[i + 2], view.Centre, view.Radius, l);
				if (l.Count == 0) all.Remove(id);
				triangles += (l.Count - before) / 3;
			}
			if (triangles >= MaxGroundTriangles) break;
		}
		return all;
	}

	/// <summary>A steady colour per surface: greens for walkable ground, blue for roads, any other hue for collision.</summary>
	static uint GroundColour(uint id)
	{
		uint h = id * 2654435761u;
		uint Mix(int shift, uint lo, uint span) => lo + ((h >> shift) & 255) * span / 255;
		if ((id & GroundMesh.Navigation) == 0) return Mix(0, 60, 180) << 16 | Mix(8, 60, 180) << 8 | Mix(16, 60, 180);
		return (id & Integration.Ai.NavMeshTile.Road) != 0 ? Mix(0, 50, 50) << 16 | Mix(8, 100, 60) << 8 | Mix(16, 190, 60) : Mix(0, 40, 90) << 16 | Mix(8, 150, 90) << 8 | Mix(16, 40, 60);
	}

	public (PiecePack Pack, IReadOnlyList<GroundSurface> Surfaces) OpenGround(GroundView view)
	{
		var all = ReadGround(view);
		var surfaces = all.OrderByDescending(s => s.Value.Count).Select(s => new GroundSurface(s.Key, Ground().SurfaceName(s.Key), GroundColour(s.Key), s.Value.Count / 3)).ToList();
		var shapes = new List<Shape>();
		foreach (var s in surfaces.Where(s => view.Hidden?.Contains(s.Id) != true))
		{
			var colour = new Colour((byte)(s.Colour >> 16), (byte)(s.Colour >> 8), (byte)s.Colour);
			foreach (var part in all[s.Id].Chunk(65532))
			{
				var verts = new ShapeVertex[part.Length];
				var inds = new ushort[part.Length];
				for (int i = 0; i < part.Length; i += 3)
				{
					var n = GroundGlb.Normal(part[i], part[i + 1], part[i + 2]);
					for (int k = 0; k < 3; k++)
					{
						verts[i + k] = new ShapeVertex(new Vector4(part[i + k] - view.Centre, 1f), n, colour);
						inds[i + k] = (ushort)(i + k);
					}
				}
				shapes.Add(Shape.Create(s.Name, verts, inds));
			}
		}
		string name = view.Items.Count == 1 ? view.Items[0].Location : $"{view.Items.Count} meshes";
		var piece = shapes.Count == 0 ? null : new Piece(name, 1e9f, shapes.ToArray()) { ImmediateLoad = true };
		var pack = new PiecePack(null) { Piece = piece, Pieces = new Dictionary<JenkHash, Piece>() };
		if (piece != null) { pack.Pieces[new JenkHash(name)] = piece; piece.SetFilePack(pack); }
		return (pack, surfaces);
	}

	public void SaveGroundGlb(GroundView view, string path) =>
		GroundGlb.Write(path, Path.GetFileNameWithoutExtension(path), ReadGround(view).Where(s => view.Hidden?.Contains(s.Key) != true)
			.Select(s => (Ground().SurfaceName(s.Key), GroundColour(s.Key), (IReadOnlyList<Vector3>)s.Value)));
}
