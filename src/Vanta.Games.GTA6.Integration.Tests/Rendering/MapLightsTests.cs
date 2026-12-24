using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Map;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Rendering;

// Synthetic lines in the shape of an external lights export's lights/<archive>/world.jsonl (no game data).
public class MapLightsTests
{
	const string Spot = """{"p":[10.0,20.0,5.0],"dir":[0,0,-1],"tangent":[1,0,0],"colour":"ff8000","type":2,"intensity":4.0,"range":12.5,"falloff_exponent":8.0,"cone":[20.0,40.0],"time_flags":16773120,"night_only":true,"space":"world"}""";
	const string Interior = """{"p":[1,2,3],"colour":"ffffff","type":1,"intensity":1,"range":5,"space":"group_local"}""";

	[Fact]
	public void ParsesWorldSpotLight()
	{
		var l = MapLightGrid.Parse(Spot);
		Assert.NotNull(l);
		Assert.Equal(new Vector3(10, 20, 5), l.Position);
		Assert.Equal(2, l.Type);
		Assert.Equal(12.5f, l.Range);
		Assert.Equal((20f, 40f), (l.ConeInnerDeg, l.ConeOuterDeg));
		Assert.Equal(1f, l.Colour.X, 3);
		Assert.Equal(128f / 255f, l.Colour.Y, 3);
		Assert.True(l.NightOnly);
		// 16773120 = 0xFFF000: hours 12..23 on.
		Assert.False(l.IsOnAt(6));
		Assert.True(l.IsOnAt(20));
	}

	[Fact]
	public void ReadsHexTimeMaskAsWrittenInTheFile()
	{
		// The mask is written as hex: e0007f = hours 0-6 and 21-23 (a night-only lamp).
		var l = MapLightGrid.Parse(Spot.Replace("\"time_flags\":16773120", "\"time_flags\":\"e0007f\""));
		Assert.Equal(0xE0007Fu, l.TimeFlags);
		Assert.True(l.IsOnAt(2));
		Assert.False(l.IsOnAt(12));
		Assert.True(l.IsOnAt(22));
		var always = MapLightGrid.Parse(Spot.Replace("\"time_flags\":16773120", "\"time_flags\":\"ffffff\""));
		Assert.True(always.IsOnAt(12));
	}

	[Fact]
	public void BinaryCacheRoundTripsEveryField()
	{
		var grid = new MapLightGrid();
		var a = MapLightGrid.Parse(Spot);
		a.Extents = new Vector3(1, 2, 3);
		grid.Add(a);
		grid.Add(MapLightGrid.Parse(Spot.Replace("[10.0,20.0,5.0]", "[300.0,-20.0,1.0]")));
		using var stream = new MemoryStream();
		MapLightCache.Write(stream, grid);
		stream.Position = 0;
		var back = MapLightCache.Read(stream);
		Assert.Equal(2, back.Count);
		var near = new List<MapLight>();
		back.Query(new Vector3(10, 20, 5), 1f, near);
		var b = Assert.Single(near);
		Assert.Equal(a.Position, b.Position);
		Assert.Equal(a.Direction, b.Direction);
		Assert.Equal(a.Extents, b.Extents);
		Assert.Equal(a.Colour, b.Colour);
		Assert.Equal((a.Type, a.Intensity, a.Range, a.FalloffExponent), (b.Type, b.Intensity, b.Range, b.FalloffExponent));
		Assert.Equal((a.ConeInnerDeg, a.ConeOuterDeg, a.TimeFlags, a.NightOnly), (b.ConeInnerDeg, b.ConeOuterDeg, b.TimeFlags, b.NightOnly));
	}

	[Fact]
	public void LoadWritesThenUsesTheCache()
	{
		string dir = Path.Combine(Path.GetTempPath(), "vanta-light-cache-" + System.Guid.NewGuid().ToString("N"));
		string path = Path.Combine(dir, "world.jsonl");
		string old = MapLightCache.Directory;
		try
		{
			Directory.CreateDirectory(dir);
			MapLightCache.Directory = Path.Combine(dir, "cache");
			File.WriteAllLines(path, new[] { Spot, Interior });
			Assert.Equal(1, MapLightGrid.Load(path).Count);
			string cache = MapLightCache.PathFor(path);
			Assert.True(File.Exists(cache));
			var cached = MapLightCache.TryRead(cache);
			Assert.Equal(1, cached.Count);
			Assert.Equal(1, cached.Skipped);
		}
		finally
		{
			MapLightCache.Directory = old;
			Directory.Delete(dir, true);
		}
	}

	[Fact]
	public void SkipsGroupLocalLightsAndBadLines()
	{
		Assert.Null(MapLightGrid.Parse(Interior));
		string path = Path.GetTempFileName();
		string oldCache = MapLightCache.Directory;
		MapLightCache.Directory = null;
		try
		{
			File.WriteAllLines(path, new[] { Spot, Interior, "{not json", "" });
			var grid = MapLightGrid.Load(path);
			Assert.Equal(1, grid.Count);
			Assert.Equal(2, grid.Skipped);
			var near = new List<MapLight>();
			grid.Query(new Vector3(0, 0, 0), 30f, near);
			Assert.Single(near);
			near.Clear();
			grid.Query(new Vector3(500, 0, 0), 30f, near);
			Assert.Empty(near);
		}
		finally { File.Delete(path); MapLightCache.Directory = oldCache; }
	}

	[Fact]
	public void BrightnessFallsWithTheSquareOfTheDistance()
	{
		const float range = 30f;
		var (peak, power) = GTA6Map.EngineFalloff(560f, range);
		// What the light shaders compute, without the fade towards the range.
		float At(float d) => peak / (1f + power * (d / range) * (d / range));
		Assert.Equal(4f, At(4f) / At(8f), 1);
		Assert.Equal(At(8f), GTA6Map.EngineFalloff(560f, 12f) is var (p, w) ? p / (1f + w * (8f / 12f) * (8f / 12f)) : 0f, 4); // the range does not change it
		Assert.True(float.IsFinite(GTA6Map.EngineFalloff(100f, 0.01f).Power));
	}

	[Theory]
	[InlineData(560f, 30f, 100f, true)]
	[InlineData(0f, 30f, 5f, false)] // switched off
	[InlineData(560f, 0f, 5f, false)]
	[InlineData(50f, 0.1f, 5f, true)]
	[InlineData(50f, 0.1f, 50f, false)] // a few centimetres of light, far away
	public void LightsThatCannotBeSeenLeaveTheirPlaceToOthers(float intensity, float range, float distance, bool placed) =>
		Assert.Equal(placed, GTA6Map.IsWorthPlacing(new MapLight { Intensity = intensity, Range = range }, distance));

	[Fact]
	public void SpotBecomesEngineSpotWithRadians()
	{
		var light = GTA6Map.CreateMapLight(MapLightGrid.Parse(Spot), 2f);
		Assert.Equal(LightType.Spot, light.Params.Type);
		// The shaders ignore Params.Intensity, so the brightness is in the colour: twice the scale, twice the colour.
		Assert.Equal(1f, light.Params.Intensity);
		var single = GTA6Map.CreateMapLight(MapLightGrid.Parse(Spot), 1f);
		Assert.True(single.Params.Colour1.X > 0f);
		Assert.Equal(2f * single.Params.Colour1.X, light.Params.Colour1.X, 4);
		Assert.Equal(40f * System.MathF.PI / 180f, light.Params.Angle2, 4);
		Assert.Equal(Vector3.Zero, light.Params.Position); // placed by its entity
	}
}
