using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Interiors;
using Vanta.Games.GTA6.Integration.Ped;
using Vanta.Games.GTA6.RPF9;
using Xunit;
using Xunit.Abstractions;

namespace Vanta.Games.GTA6.Integration.Tests.Interiors;

/// <summary>Interiors: room/entity-set filtering and guides on a synthetic interior, native decoding of real interiors (game-gated).</summary>
public class InteriorTests(ITestOutputHelper output)
{
	static MloArchetype Synthetic()
	{
		var mlo = new MloArchetype { NameHash = 1, Name = "test_int", BoundsMin = new(-5, -5, 0), BoundsMax = new(5, 5, 3) };
		mlo.Entities.Add(new MloEntity { FileIndex = 0, Archetype = 10, Position = new(1, 1, 0), Rotation = Quaternion.Identity, Room = 1 });
		mlo.Entities.Add(new MloEntity { FileIndex = 1, Archetype = 11, Position = new(-1, 2, 0), Rotation = Quaternion.Identity, Room = 2 });
		mlo.Entities.Add(new MloEntity { FileIndex = 2, Archetype = 12, Position = new(0, 0, 1), Rotation = Quaternion.Identity, Room = -1 });
		mlo.BaseEntityCount = 3;
		mlo.Entities.Add(new MloEntity { FileIndex = 3, Archetype = 13, Position = new(2, 2, 0), Rotation = Quaternion.Identity, Room = 1, EntitySet = 0 });
		mlo.Rooms.Add(new MloRoom { Index = 0, Name = "limbo" });
		mlo.Rooms.Add(new MloRoom { Index = 1, Name = "kitchen", BoundsMin = new(0, 0, 0), BoundsMax = new(5, 5, 3), Entities = new[] { 0 } });
		mlo.Rooms.Add(new MloRoom { Index = 2, Name = "hall", BoundsMin = new(-5, 0, 0), BoundsMax = new(0, 5, 3), Entities = new[] { 1 } });
		mlo.Portals.Add(new MloPortal { Index = 0, RoomFrom = 1, RoomTo = 2, Corners = new Vector3[] { new(0, 1, 0), new(0, 2, 0), new(0, 2, 2), new(0, 1, 2) } });
		mlo.Portals.Add(new MloPortal { Index = 1, RoomFrom = 2, RoomTo = 0, Corners = new Vector3[] { new(-5, 1, 0), new(-5, 2, 0), new(-5, 2, 2) } });
		mlo.EntitySets.Add(new MloEntitySet { Index = 0, Name = "party", Entities = new[] { 3 } });
		return mlo;
	}

	[Fact]
	public void Rooms_and_entity_sets_filter_what_is_shown()
	{
		var mlo = Synthetic();
		var all = new InteriorView();
		Assert.Equal(new[] { true, true, true, false }, mlo.Entities.Select(e => InteriorScene.Shown(mlo, e, all)));

		var kitchenParty = new InteriorView { Rooms = new() { 1 }, EntitySets = new() { 0 } };
		Assert.Equal(new[] { true, false, false, true }, mlo.Entities.Select(e => InteriorScene.Shown(mlo, e, kitchenParty)));

		// entities no room lists count as limbo (outside)
		var limbo = new InteriorView { Rooms = new() { 0 } };
		Assert.Equal(new[] { false, false, true, false }, mlo.Entities.Select(e => InteriorScene.Shown(mlo, e, limbo)));
	}

	[Fact]
	public void Models_are_placed_and_missing_ones_become_markers()
	{
		var mlo = Synthetic();
		mlo.Entities[1] = new MloEntity { FileIndex = 1, Archetype = 11, Position = new(-1, 2, 0), Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2), Room = 2 };
		Gta6DecodedDrawable Cube(uint a)
		{
			var d = new Gta6DecodedDrawable { Name = $"m{a}" };
			d.Geometries.Add(new Gta6DecodedGeometry
			{
				Name = "g", ShaderIndex = 0, Positions = new[] { new Vector3(1, 0, 0), new Vector3(0, 1, 0), new Vector3(0, 0, 1) },
				Normals = new[] { Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ }, Indices = new ushort[] { 0, 1, 2 },
			});
			return d;
		}
		int calls = 0;
		var (merged, placed, missing, list) = InteriorScene.MergeModels(mlo, new InteriorView(), (a, _) => { calls++; return a == 11 ? Cube(a) : null; });
		Assert.Equal(1, placed);
		Assert.Equal(2, missing);
		Assert.Equal(new[] { 0, 2 }, list);
		var g = Assert.Single(merged!.Geometries);
		// rotated 90 degrees about Z then moved to (-1, 2, 0): (1,0,0) -> (0,1,0) -> (-1,3,0)
		Assert.True(Vector3.Distance(new Vector3(-1, 3, 0), g.Positions[0]) < 1e-4f);

		var guides = InteriorScene.Guides(mlo, new InteriorView(), list);
		Assert.Equal(new[] { "rooms", "portals", "markers" }, guides.Select(m => m.Name));
		Assert.Equal(2 * 24, guides[0].Indices.Length);      // two room boxes (limbo has none), 12 edges each
		Assert.Equal((2 + 1) * 2 * 3, guides[1].Indices.Length); // quad (2 tris) + triangle (1), both faces
		Assert.Equal(2 * 36, guides[2].Indices.Length);      // two marker boxes

		// only the hall: the kitchen box goes, the portal between them stays (one side is shown)
		guides = InteriorScene.Guides(mlo, new InteriorView { Rooms = new() { 2 } }, null);
		Assert.Equal(24, guides[0].Indices.Length);
		Assert.Equal(18, guides[1].Indices.Length);
	}

	[Fact]
	public void Locations_parse_and_points_go_to_world()
	{
		Assert.Equal(("levels.rpf", 0x1e1c8f010L), Rpf9FileManager.ParseLocation("levels.rpf@1e1c8f010"));
		Assert.Equal(("levels.rpf", 0x10L), Rpf9FileManager.ParseLocation(" levels.rpf@0x10 "));
		Assert.Throws<ArgumentException>(() => Rpf9FileManager.ParseLocation("levels.rpf"));
		var w = MloDecoder.ToWorld(new Vector3(1, 0, 0), new Vector3(10, 20, 30), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2));
		Assert.True(Vector3.Distance(new Vector3(10, 21, 30), w) < 1e-4f);
	}

	static MloArchetype Real(long offset)
	{
		var rpf = TestEnv.OpenArchive("levels.rpf");
		var (d1, d2) = rpf.LoadResourceSegments(offset);
		Skip.If(d1.Length == 0, "interior file not found in this build of levels.rpf");
		var meta = Meta7a.Parse(new PedResource { Sys = d1, Gfx = d2 });
		Assert.NotNull(meta);
		Assert.True(MloDecoder.HasMlo(meta));
		return Assert.Single(MloDecoder.Decode(meta));
	}

	[SkippableFact]
	public void Small_real_interior_has_limbo_a_room_and_two_doorways_out()
	{
		var mlo = Real(0x1e1c8f010);
		Assert.Equal(0x5c573267u, mlo.NameHash);
		Assert.Equal(2, mlo.Rooms.Count);
		Assert.True(mlo.Rooms[0].IsLimbo);
		Assert.Equal(2, mlo.Portals.Count);
		Assert.All(mlo.Portals, p =>
		{
			Assert.Equal((1, 0), (p.RoomFrom, p.RoomTo));
			Assert.Equal(4, p.Corners.Length);
			Assert.True(p.LeadsOutside);
		});
		Assert.InRange(mlo.Rooms[1].BoundsMax.Y, 7.5f, 7.7f);
		Assert.Equal(-1.8457f, mlo.BoundsMin.X, 3);
	}

	[SkippableFact]
	public void Large_real_interior_places_entities_in_rooms_and_sets()
	{
		var mlo = Real(0x138568010);
		Assert.True(mlo.Rooms.Count > 5, mlo.ToString());
		Assert.True(mlo.BaseEntityCount > 1000, mlo.ToString());
		Assert.True(mlo.EntitySets.Count > 0, mlo.ToString());
		// most base entities belong to a room; every entity points at a CEntityDef of the file
		int inRoom = mlo.Entities.Take(mlo.BaseEntityCount).Count(e => e.Room > 0);
		Assert.True(inRoom > mlo.BaseEntityCount / 2, $"{inRoom}/{mlo.BaseEntityCount} in rooms");
		Assert.All(mlo.Entities, e => Assert.True(e.FileIndex >= 0 && e.Archetype != 0));
		// entity positions sit inside the interior's bounds (with a margin)
		var lo = mlo.BoundsMin - new Vector3(5);
		var hi = mlo.BoundsMax + new Vector3(5);
		int inside = mlo.Entities.Count(e => e.Position.X >= lo.X && e.Position.Y >= lo.Y && e.Position.Z >= lo.Z && e.Position.X <= hi.X && e.Position.Y <= hi.Y && e.Position.Z <= hi.Z);
		Assert.True(inside > mlo.Entities.Count * 9 / 10, $"{inside}/{mlo.Entities.Count} inside");
		Assert.All(mlo.Portals, p => Assert.True(p.RoomFrom < mlo.Rooms.Count && p.RoomTo < mlo.Rooms.Count && p.Corners.Length >= 3));

		// the session builds a preview with markers when no model is named
		var session = new Gta6InteriorSession(mlo, (_, _) => null);
		session.VisibleEntitySets.Add(0);
		var (pack, report) = session.Build();
		Assert.NotNull(pack.Piece);
		Assert.Contains("as markers", report);
	}

	/// <summary>With Vanta's own index of levels.rpf, most entities of a real interior get their model.</summary>
	[SkippableFact]
	public void Real_interior_shows_models_named_by_the_index()
	{
		TestEnv.RequireGame();
		Skip.If(Vanta.Games.GTA6.Integration.Index.IndexStore.Find("levels.json") == null, "levels.rpf index not built.");
		var manager = new Vanta.Games.GTA6.RPF9.Rpf9FileManager(new GTA6Game()) { Folder = TestEnv.GameDir };
		manager.InitArchives(new[] { System.IO.Path.Combine(TestEnv.GameDir, "levels.rpf") });
		var session = (Gta6InteriorSession)manager.OpenInterior(Assert.Single(manager.InteriorsAt("levels.rpf@138568010")));
		var (pack, report) = session.Build();
		output.WriteLine(report);
		Assert.NotNull(pack.Piece);
		var m = System.Text.RegularExpressions.Regex.Match(report, @"(\d+) models placed, (\d+) as markers");
		int placed = int.Parse(m.Groups[1].Value), missing = int.Parse(m.Groups[2].Value);
		Assert.True(placed > missing, report);
	}
}
