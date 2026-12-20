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
	public void SkipsGroupLocalLightsAndBadLines()
	{
		Assert.Null(MapLightGrid.Parse(Interior));
		string path = Path.GetTempFileName();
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
		finally { File.Delete(path); }
	}

	[Fact]
	public void SpotBecomesEngineSpotWithRadians()
	{
		var light = GTA6Map.CreateMapLight(MapLightGrid.Parse(Spot), 2f);
		Assert.Equal(LightType.Spot, light.Params.Type);
		Assert.Equal(8f, light.Params.Intensity);
		Assert.Equal(40f * System.MathF.PI / 180f, light.Params.Angle2, 4);
		Assert.Equal(Vector3.Zero, light.Params.Position); // placed by its entity
	}
}
