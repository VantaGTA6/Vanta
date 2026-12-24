using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Vanta.Games.GTA6.Integration.Map;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Rendering;

public class VegetationImpostorTests
{
	// A 2 m x 2 m card standing in the XZ plane: seen face-on from view 0 (along +Y), edge-on from view 1.
	static Gta6DecodedDrawable Card(bool skinned = false, int lod = 0)
	{
		var d = new Gta6DecodedDrawable { Name = "card" };
		d.Geometries.Add(new Gta6DecodedGeometry
		{
			LodIndex = lod,
			Positions = new[] { new Vector3(-1, 0, 0), new Vector3(1, 0, 0), new Vector3(1, 0, 2), new Vector3(-1, 0, 2) },
			Normals = Enumerable.Repeat(-Vector3.UnitY, 4).ToArray(),
			Uv0 = new[] { new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), new Vector2(0, 0) },
			Indices = new ushort[] { 0, 1, 2, 0, 2, 3 },
			HasSkinning = skinned,
		});
		return d;
	}

	static float CellCoverage(Gta6ImpostorAtlas a, int cell)
	{
		int cw = a.Width / 2, hit = 0;
		for (int y = 0; y < a.Height; y++)
			for (int x = cell * cw; x < (cell + 1) * cw; x++)
				if (a.Rgba[(y * a.Width + x) * 4 + 3] >= 128) hit++;
		return hit / (float)(cw * a.Height);
	}

	[Fact]
	public void BakesBothViewsWithBoundsOfTheModel()
	{
		var atlas = Gta6ImpostorBaker.Bake(Card(), _ => null, 64);
		Assert.NotNull(atlas);
		Assert.Equal(1f, atlas.HalfWidth, 3);
		Assert.Equal(0f, atlas.MinZ, 3);
		Assert.Equal(2f, atlas.MaxZ, 3);
		Assert.Equal(64, atlas.Height);
		Assert.Equal(atlas.Width * atlas.Height * 4, atlas.Rgba.Length);
		Assert.True(CellCoverage(atlas, 0) > 0.9f, "face-on view should be filled");
		Assert.True(CellCoverage(atlas, 1) < 0.2f, "edge-on view should be nearly empty");
	}

	[Fact]
	public void UsesTheMostDetailedLodAndSkipsSkinnedOrEmptyModels()
	{
		Assert.Null(Gta6ImpostorBaker.Bake(Card(skinned: true), _ => null));
		Assert.Null(Gta6ImpostorBaker.Bake(new Gta6DecodedDrawable(), _ => null));
		var d = Card(lod: 0);
		var far = Card(lod: 1).Geometries[0];
		d.Geometries.Add(new Gta6DecodedGeometry
		{
			LodIndex = 1,
			Positions = far.Positions.Select(p => p * 10f).ToArray(),
			Normals = far.Normals, Uv0 = far.Uv0, Indices = far.Indices,
		});
		Assert.Equal(1f, Gta6ImpostorBaker.Bake(d, _ => null, 32).HalfWidth, 3);
	}

	[Fact]
	public void MipsKeepTheCutoutCoverage()
	{
		var atlas = Gta6ImpostorBaker.Bake(Card(), _ => null, 128);
		// Thin the atlas into sparse "leaves" so plain averaging would lose coverage.
		var rgba = (byte[])atlas.Rgba.Clone();
		var rng = new Random(7);
		for (int i = 0; i < rgba.Length / 4; i++)
			rgba[i * 4 + 3] = (byte)(rgba[i * 4 + 3] * rng.NextDouble());
		float target = Gta6ImpostorBaker.Coverage(rgba, Gta6ImpostorBaker.AlphaCutoff);
		var mips = Gta6ImpostorBaker.BuildMips(rgba, atlas.Width, atlas.Height, target);
		Assert.True(mips.Count > 2);
		foreach (var mip in mips.Skip(1))
			Assert.InRange(Gta6ImpostorBaker.Coverage(mip, Gta6ImpostorBaker.AlphaCutoff), target * 0.75f, target * 1.25f);
	}

	[Fact]
	public void DiskFormatRoundTripsAndRejectsOtherVersions()
	{
		var atlas = Gta6ImpostorBaker.Bake(Card(), _ => null, 32);
		using var ms = new MemoryStream();
		GTA6MapFileCache.WriteImpostor(ms, atlas);
		ms.Position = 0;
		var back = GTA6MapFileCache.ReadImpostor(ms);
		Assert.Equal(atlas.Width, back.Width);
		Assert.Equal(atlas.Height, back.Height);
		Assert.Equal(atlas.HalfWidth, back.HalfWidth);
		Assert.Equal(atlas.MaxZ, back.MaxZ);
		Assert.Equal(atlas.Coverage, back.Coverage);
		Assert.Equal(atlas.Rgba, back.Rgba);

		var bytes = ms.ToArray();
		bytes[4]++; // version
		Assert.Null(GTA6MapFileCache.ReadImpostor(new MemoryStream(bytes)));
		Assert.Throws<InvalidDataException>(() => GTA6MapFileCache.ReadImpostor(new MemoryStream(ms.ToArray()[..^8])));
	}

	[SkippableFact]
	public void BakedImpostorsAreKeptOnDisk()
	{
		TestEnv.RequireGame();
		string before = GTA6MapFileCache.ImpostorCacheDirectory;
		string folder = Path.Combine(Path.GetTempPath(), "vanta-impostors-" + Guid.NewGuid().ToString("N"));
		GTA6MapFileCache.ImpostorCacheDirectory = folder;
		try
		{
			var models = new[] { ("levels.rpf@1069195010", "a"), ("levels.rpf@105e553010", "b"), ("levels.rpf@1", "missing") };
			GTA6MapFileCache New() => new(new RPF9.Rpf9FileManager(new GTA6Game()) { Folder = TestEnv.GameDir });
			var first = New();
			Assert.Equal(3, first.LoadImpostors(models));
			Assert.True(first.IsImpostorFailed("levels.rpf@1"));
			var files = Directory.GetFiles(folder);
			Assert.Equal(first.CachedImpostorCount, files.Length);
			Assert.NotEmpty(files);
			var written = files.ToDictionary(f => f, File.GetLastWriteTimeUtc);

			var second = New();
			second.LoadImpostors(models);
			Assert.Equal(first.CachedImpostorCount, second.CachedImpostorCount);
			Assert.All(Directory.GetFiles(folder), f => Assert.Equal(written[f], File.GetLastWriteTimeUtc(f)));
		}
		finally
		{
			GTA6MapFileCache.ImpostorCacheDirectory = before;
			if (Directory.Exists(folder)) Directory.Delete(folder, true);
		}
	}

	[Theory]
	[InlineData(100f, 150f, true, 1000f, false)]   // HD tree drawn there
	[InlineData(100f, 150f, false, 1000f, true)]   // HD model not loaded yet: keep the impostor
	[InlineData(200f, 150f, true, 1000f, true)]    // beyond the HD range
	[InlineData(1200f, 150f, true, 1000f, false)]  // beyond the impostor range
	public void ImpostorHidesWhileTheHdTreeIsDrawn(float distance, float hdRange, bool hdReady, float range, bool shown) =>
		Assert.Equal(shown, GTA6Map.ShowImpostorAt(distance, hdRange, hdReady, range));

	[Fact]
	public void PairsImpostorBatchesWithTheirHdBatchByName()
	{
		MapBatch B(string name, string model, float lod) => new() { Kind = "prop", Name = name, ModelId = model, LodDistance = lod, Count = 3 };
		var imp = B("veg_tree_palm_01_imposter", "levels.rpf@1", 600f);
		var lonely = B("veg_bush_x_imposter", "levels.rpf@2", 600f);
		Assert.True(GTA6Map.IsVegetationImpostorBatch(imp));
		Assert.False(GTA6Map.IsVegetationImpostorBatch(B("prop_bench_imposter", "levels.rpf@3", 100f)));
		Assert.False(GTA6Map.IsVegetationImpostorBatch(B("veg_tree_palm_01", "levels.rpf@4", 100f)));

		var pairs = GTA6Map.PairImpostorBatches(new[] { imp, lonely },
			new[] { B("veg_tree_palm_01", "levels.rpf@10", 200f), B("veg_tree_palm_01", "levels.rpf@10", 160f) });
		var pair = Assert.Single(pairs);
		Assert.Same(imp, pair.Impostor);
		Assert.Equal("levels.rpf@10", pair.Hd.ModelId);
		Assert.Equal(160f, pair.HdLodDistance);
	}
}
