#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Games.GTA6.Integration.Vehicles;

namespace Vanta.Games.GTA6.Integration.Interiors;

/// <summary>What an interior preview shows: which rooms and entity sets, and the room/portal guides.</summary>
public sealed class InteriorView
{
	/// <summary>Rooms to show (null = all).</summary>
	public HashSet<int>? Rooms { get; set; }
	/// <summary>Entity sets to show (null = none: the base interior only).</summary>
	public HashSet<int>? EntitySets { get; set; }
	public bool RoomBoxes { get; set; } = true;
	public bool Portals { get; set; } = true;
	/// <summary>A small box at each entity whose model is not loaded.</summary>
	public bool Markers { get; set; } = true;
	public bool Models { get; set; } = true;
	/// <summary>Most entity models merged into one preview.</summary>
	public int MaxModels { get; set; } = 4000;
}

/// <summary>Builds the preview of an interior: entity models placed in interior space, plus room boxes, portal polygons and markers.</summary>
public static class InteriorScene
{
	public static bool Shown(MloArchetype mlo, MloEntity e, InteriorView view)
	{
		if (e.Unseen) return false;
		if (e.EntitySet >= 0 && view.EntitySets?.Contains(e.EntitySet) != true) return false;
		if (view.Rooms == null) return true;
		return e.Room < 0 ? view.Rooms.Contains(0) : view.Rooms.Contains(e.Room);
	}

	public static bool Shown(MloRoom room, InteriorView view) => view.Rooms == null || view.Rooms.Contains(room.Index);

	/// <summary>Room colour: limbo grey, the rest spread round the hue circle.</summary>
	public static uint RoomRgba(int room, byte alpha = 255)
	{
		if (room <= 0) return Rgba(160, 160, 160, alpha);
		float h = (room * 0.61803398875f) % 1f;
		float r = Channel(h + 1f / 3f), g = Channel(h), b = Channel(h - 1f / 3f);
		return Rgba((byte)(r * 255), (byte)(g * 255), (byte)(b * 255), alpha);
		static float Channel(float t)
		{
			t = (t % 1f + 1f) % 1f;
			return t < 1f / 6f ? 0.35f + 0.6f * 6f * t : t < 0.5f ? 0.95f : t < 2f / 3f ? 0.35f + 0.6f * (2f / 3f - t) * 6f : 0.35f;
		}
	}

	static readonly int[] BoxTriangles = { 0, 2, 1, 1, 2, 3, 4, 5, 6, 5, 7, 6, 0, 1, 4, 1, 5, 4, 2, 6, 3, 3, 6, 7, 0, 4, 2, 2, 4, 6, 1, 3, 5, 3, 7, 5 };

	static uint Rgba(byte r, byte g, byte b, byte a) => (uint)(r | g << 8 | b << 16 | a << 24);

	/// <summary>
	/// The interior's entity models (top LOD) placed in interior space and merged, with a report. Models come from
	/// <paramref name="resolve"/> (archetype hash, asset id); repeated archetypes are decoded once. Skinned models (doors
	/// and other fragments) are shown in their rest pose: their vertices are already in model space.
	/// </summary>
	public static (Gta6DecodedDrawable? Drawable, int Placed, int Missing, List<int> MissingEntities) MergeModels(
		MloArchetype mlo, InteriorView view, Func<uint, ulong, Gta6DecodedDrawable?> resolve)
	{
		var merged = new Gta6DecodedDrawable { Name = mlo.Name };
		var merger = new VehicleAssembler.ShaderMerger(merged);
		var cache = new Dictionary<(uint, ulong), (Gta6DecodedDrawable D, List<Gta6DecodedGeometry> G, Dictionary<int, int> Map)?>();
		int placed = 0;
		var missing = new List<int>();
		for (int i = 0; i < mlo.Entities.Count; i++)
		{
			var e = mlo.Entities[i];
			if (e.FileIndex < 0 || !Shown(mlo, e, view)) continue;
			if (!view.Models || placed >= view.MaxModels) { missing.Add(i); continue; }
			var key = (e.Archetype, e.AssetId);
			if (!cache.TryGetValue(key, out var hit))
			{
				Gta6DecodedDrawable? d = null;
				try { d = resolve(e.Archetype, e.AssetId); } catch { }
				var top = d == null ? null : VehicleAssembler.Top(d);
				hit = top is { Count: > 0 } ? (d!, top, merger.Add(d!, top)) : null;
				cache[key] = hit;
			}
			if (hit is not { } h) { missing.Add(i); continue; }
			var m = Matrix4x4.CreateFromQuaternion(e.Rotation) * Matrix4x4.CreateTranslation(e.Position);
			foreach (var g in h.G)
				merged.Geometries.Add(VehicleAssembler.Place(g, $"{i}:{g.Name}", h.Map[g.ShaderIndex], m, false, -1, dropSkin: true));
			placed++;
		}
		return (merged.Geometries.Count > 0 ? merged : null, placed, missing.Count, missing);
	}

	/// <summary>Room boxes (lines), portal polygons (both faces, translucent) and markers for <paramref name="markerEntities"/>.</summary>
	public static Mesh[] Guides(MloArchetype mlo, InteriorView view, IEnumerable<int>? markerEntities)
	{
		var meshes = new List<Mesh>();
		if (view.RoomBoxes)
		{
			var verts = new List<ShapeVertex>();
			var inds = new List<ushort>();
			foreach (var room in mlo.Rooms.Where(r => !r.IsLimbo && Shown(r, view)))
			{
				if (verts.Count > 60000) break;
				var c = Colour.FromRgba(RoomRgba(room.Index));
				Vector3 a = room.BoundsMin, b = room.BoundsMax;
				int b0 = verts.Count;
				for (int k = 0; k < 8; k++)
				{
					var p = new Vector3((k & 1) != 0 ? b.X : a.X, (k & 2) != 0 ? b.Y : a.Y, (k & 4) != 0 ? b.Z : a.Z);
					verts.Add(new ShapeVertex(new Vector4(p, 1f), Vector3.UnitZ, in c));
				}
				int[] edges = { 0, 1, 2, 3, 4, 5, 6, 7, 0, 2, 1, 3, 4, 6, 5, 7, 0, 4, 1, 5, 2, 6, 3, 7 };
				foreach (int x in edges) inds.Add((ushort)(b0 + x));
			}
			if (inds.Count > 0) meshes.Add(Shape.Create("rooms", verts.ToArray(), inds.ToArray(), MeshTopology.LineList));
		}
		if (view.Portals)
		{
			var verts = new List<ShapeVertex>();
			var inds = new List<ushort>();
			foreach (var p in mlo.Portals)
			{
				if (p.Corners.Length < 3 || verts.Count > 60000) continue;
				bool from = view.Rooms == null || view.Rooms.Contains(p.RoomFrom), to = view.Rooms == null || view.Rooms.Contains(p.RoomTo);
				if (!from && !to) continue;
				uint rgba = p.IsMirror ? Rgba(120, 200, 255, 150) : p.LeadsOutside ? Rgba(255, 170, 40, 150) : Rgba(60, 230, 120, 150);
				var c = Colour.FromRgba(rgba);
				var n = Vector3.Cross(p.Corners[1] - p.Corners[0], p.Corners[2] - p.Corners[0]);
				n = n.LengthSquared() > 1e-12f ? Vector3.Normalize(n) : Vector3.UnitZ;
				int b0 = verts.Count;
				foreach (var q in p.Corners) verts.Add(new ShapeVertex(new Vector4(q, 1f), n, in c));
				int b1 = verts.Count;
				foreach (var q in p.Corners) verts.Add(new ShapeVertex(new Vector4(q, 1f), -n, in c));
				for (int i = 1; i + 1 < p.Corners.Length; i++)
				{
					inds.Add((ushort)b0); inds.Add((ushort)(b0 + i)); inds.Add((ushort)(b0 + i + 1));
					inds.Add((ushort)b1); inds.Add((ushort)(b1 + i + 1)); inds.Add((ushort)(b1 + i));
				}
			}
			if (inds.Count > 0) meshes.Add(Shape.Create("portals", verts.ToArray(), inds.ToArray()));
		}
		if (view.Markers && markerEntities != null)
		{
			var verts = new List<ShapeVertex>();
			var inds = new List<ushort>();
			foreach (int i in markerEntities)
			{
				if (verts.Count > 64000) break;
				var e = mlo.Entities[i];
				var c = Colour.FromRgba(RoomRgba(Math.Max(0, e.Room)));
				int b0 = verts.Count;
				const float h = 0.09f;
				for (int k = 0; k < 8; k++)
				{
					var o = new Vector3((k & 1) != 0 ? h : -h, (k & 2) != 0 ? h : -h, (k & 4) != 0 ? h : -h);
					verts.Add(new ShapeVertex(new Vector4(e.Position + o, 1f), Vector3.Normalize(o), in c));
				}
				foreach (int x in BoxTriangles) inds.Add((ushort)(b0 + x));
			}
			if (inds.Count > 0) meshes.Add(Shape.Create("markers", verts.ToArray(), inds.ToArray()));
		}
		return meshes.ToArray();
	}

	/// <summary>Entity counts per room for the shown entity sets: (room, base, from sets).</summary>
	public static Dictionary<int, (int Base, int Sets)> RoomCounts(MloArchetype mlo)
	{
		var d = new Dictionary<int, (int, int)>();
		foreach (var e in mlo.Entities)
		{
			int r = Math.Max(0, e.Room);
			var (b, s) = d.GetValueOrDefault(r);
			d[r] = e.EntitySet >= 0 ? (b, s + 1) : (b + 1, s);
		}
		return d;
	}
}
