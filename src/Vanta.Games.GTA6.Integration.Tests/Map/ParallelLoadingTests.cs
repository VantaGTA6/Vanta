using System;
using System.IO;
using System.Linq;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.RPF9;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Map;

/// <summary>Models read together must be the same as models read one by one.</summary>
public sealed class ParallelLoadingTests
{
	static readonly (string ModelId, string Name)[] Models = new[]
	{
		"levels.rpf@1069195010", "levels.rpf@fbba4a010", "levels.rpf@105e553010", "levels.rpf@fbb3f7010",
		"levels.rpf@104a6d6010", "levels.rpf@10470be010", "levels.rpf@10282b1010", "levels.rpf@fe26e2010",
		"levels.rpf@fe242f010", "levels.rpf@fe720c010", "levels.rpf@fe7228010",
		"levels.rpf@204cf3010#bk_04_highrise_lod", "levels.rpf@204cf3010#not_there", "levels.rpf@1", "not an id",
	}.Select(id => (id, id)).ToArray();

	static string Shape(Piece p) => p == null ? "none" : string.Join("|", p.AllModels.SelectMany(m => m.Meshes).Select(m =>
		$"{m.VertexCount}/{Hash(m.VertexData)}/{m.Indices?.Length}/" +
		string.Join(",", (m.Textures ?? Array.Empty<Texture>()).Select(t => t == null ? "" : $"{t.Name}:{t.Width}x{t.Height}:{Hash(t.Data)}"))));

	static string Hash(byte[] d) => d == null ? "-" : Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(d), 0, 8);

	[SkippableFact]
	public void PrefetchGivesTheSameModelsAsLoadingOneByOne()
	{
		TestEnv.RequireGame();
		var manager = new Rpf9FileManager(new GTA6Game()) { Folder = TestEnv.GameDir };
		foreach (var file in Directory.EnumerateFiles(TestEnv.GameDir, "*.ttpf", SearchOption.AllDirectories))
			manager.AllArchives.Add(TestEnv.OpenArchive(Path.GetRelativePath(TestEnv.GameDir, file)));
		manager.InitArchivesComplete();
		var one = new GTA6MapFileCache(manager);
		var many = new GTA6MapFileCache(manager);
		many.Prefetch(Models, loadTextures: true);

		int loaded = 0, textured = 0;
		foreach (var (id, name) in Models)
		{
			var expected = one.GetOrLoadPiece(id, name, loadTextures: true);
			Assert.True(many.IsKnown(id), id);
			Assert.Equal(expected == null, many.IsFailed(id));
			many.TryGetCachedPiece(id, out var got);
			Assert.Equal(Shape(expected), Shape(got));
			Assert.Same(got, many.GetOrLoadPiece(id, name, loadTextures: true));
			if (got == null) continue;
			loaded++;
			if (got.AllModels.SelectMany(m => m.Meshes).Any(m => m.Textures?.Any(t => t?.Data != null) == true)) textured++;
		}
		Assert.True(loaded >= 10, $"only {loaded} models loaded");
		Assert.True(textured > 0, "no model has textures");
		Assert.True(many.IsFailed("not an id"));
	}
}
