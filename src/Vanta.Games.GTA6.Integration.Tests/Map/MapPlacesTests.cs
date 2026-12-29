using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Vanta.Core.Editor;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Map;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Map;

public class MapPlacesTests
{
	[Theory]
	[InlineData("-334, 231.2, 4.1", -334f, 231.2f, 4.1f)]
	[InlineData("  -334 231.2 4 ", -334f, 231.2f, 4f)]
	[InlineData("vector3(1.5, -2, 3)", 1.5f, -2f, 3f)]
	[InlineData("vec4(1.0, 2.0, 3.0, 90.0)", 1f, 2f, 3f)]
	[InlineData("{ x = 1.0, y = 2.0, z = -3.0 }", 1f, 2f, -3f)]
	[InlineData("X: 10 Y: 20 Z: 30", 10f, 20f, 30f)]
	public void CoordinatesAreReadAsPeopleWriteThem(string text, float x, float y, float z)
	{
		Assert.True(MapPlaces.TryParsePoint(text, out var p));
		Assert.Equal(new Vector3(x, y, z), p);
	}

	[Theory]
	[InlineData("")]
	[InlineData(null)]
	[InlineData("bank")]
	[InlineData("12, 13")]
	[InlineData("1 2 3 4 5")]
	[InlineData("shop 1 2 3")]
	[InlineData("123")]
	[InlineData("1, 2, 9999999")]
	public void OtherTextIsASearch(string text) => Assert.False(MapPlaces.TryParsePoint(text, out _));

	[Fact]
	public void SavedPlacesComeBackAndBadTextIsNoPlace()
	{
		var places = new List<(string, CameraView)> { ("Casa \"1\"", new(new(1.25f, -2f, 3f), new(0.5f, -0.25f))), ("Praça", new(new(4f, 5f, 6f), default)) };
		string text = MapPlaces.WriteSaved(places);
		Assert.DoesNotContain('\n', text);
		Assert.Equal(places, MapPlaces.ReadSaved(text));
		Assert.Empty(MapPlaces.ReadSaved(""));
		Assert.Empty(MapPlaces.ReadSaved("[{"));
		Assert.Empty(MapPlaces.ReadSaved("[{\"Name\":\"a\",\"At\":[1,2]},null]"));
	}

	[Fact]
	public void TheViewStandsInsideTheLargestRoomAndLooksDownItsLength()
	{
		var turned = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2f);
		IndoorSpace[] rooms = [new(new(100, 0, 10), turned, new(0, 0, 0), new(2, 2, 3)), new(new(100, 0, 10), turned, new(0, 0, 0), new(12, 4, 3))];
		var (at, look) = MapPlaces.Inside(rooms).Value;
		Assert.True(Vector3.Distance(new Vector3(98, 4, 11.65f), at) < 0.001f, at.ToString());
		Assert.True(Vector3.Distance(Vector3.UnitY, look) < 0.001f, look.ToString());
		Assert.Null(MapPlaces.Inside([]));
	}

	[Fact]
	public void ARoomTheSearchNamesComesFirst()
	{
		IndoorSpace[] rooms = [new(default, Quaternion.Identity, default, new(9, 9, 3)), new(default, Quaternion.Identity, default, new(2, 2, 3))];
		string[] names = ["dock", "bank_main_1"];
		Assert.Equal([rooms[1]], MapPlaces.Named(rooms, names, ["BANK"]));
		Assert.Equal(rooms, MapPlaces.Named(rooms, names, ["dn27"]));
		Assert.Equal("retail, bank main", MapPlaces.RoomWords(["room_retail_1", "room_retail_2", "3a378850", "bank_main"]));
	}

	[Theory]
	[InlineData(0f, 1f)]
	[InlineData(1f, 0f)]
	[InlineData(-0.6f, -0.8f)]
	public void TheHeadingLooksAlongTheDirection(float x, float z)
	{
		var forward = new Vector3(x, 0f, z);
		Assert.True(Vector3.Distance(-forward, EditorFraming.Back(EditorFraming.Heading(forward), 0f)) < 0.001f);
	}

	[Fact]
	public void AChangeSaysWhatWasDone()
	{
		var before = new MapEditPlacement("a#1", "m", "Lamp", Vector3.Zero, Quaternion.Identity, Vector3.One, false);
		var moved = GTA6Map.Describe(before with { Position = new(3, 4, 0) }, before);
		Assert.Equal((MapChangeKind.Changed, 5f, false, false), (moved.Kind, moved.Moved, moved.Turned, moved.Scaled));
		var turned = GTA6Map.Describe(before with { Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.1f), Scale = new(2f) }, before);
		Assert.Equal((0f, true, true), (turned.Moved, turned.Turned, turned.Scaled));
		Assert.Equal(MapChangeKind.Deleted, GTA6Map.Describe(before with { Deleted = true }, before).Kind);
		Assert.Equal(MapChangeKind.Added, GTA6Map.Describe(before with { Key = "new:1" }, null).Kind);
	}
}
