using System;
using System.IO;
using System.Linq;
using Vanta.Games.GTA6.Integration.Toc;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Rendering;

public class TocCacheTests : IDisposable
{
	// Synthetic TOC in the shape of an imported listing (no game data).
	const string Json = """
	{"archive":"test.rpf","tables":[
	 {"base":0,"rows":3,"files":2,"protected":1,"resources":1,"entries":[
	  {"row":0,"offset":4096,"stored":32,"unpacked":40,"flags":1,"key_id":"0000abcd"},
	  {"row":1,"offset":8192,"stored":48,"unpacked":48,"flags":2,"resource_type":7,"id":"0123456789abcdef"}]},
	 {"base":8192,"rows":1,"files":1,"protected":0,"resources":0,"entries":[
	  {"row":0,"offset":16,"stored":16,"unpacked":10,"flags":0}]}]}
	""";

	readonly string folder = Path.Combine(Path.GetTempPath(), "vanta-toc-cache-test-" + Guid.NewGuid().ToString("N"));
	readonly string previousDirectory = TocCache.Directory;

	public TocCacheTests()
	{
		Directory.CreateDirectory(folder);
		TocCache.Directory = Path.Combine(folder, "cache");
	}

	public void Dispose()
	{
		TocCache.Directory = previousDirectory;
		try { Directory.Delete(folder, true); } catch (IOException) { }
	}

	static void AssertSame(TocArchive a, TocArchive b)
	{
		Assert.Equal(a.Archive, b.Archive);
		Assert.Equal(a.Tables.Count, b.Tables.Count);
		for (int i = 0; i < a.Tables.Count; i++)
		{
			var x = a.Tables[i]; var y = b.Tables[i];
			Assert.Equal((x.Base, x.Rows, x.DeclaredFiles, x.DeclaredProtected, x.DeclaredResources), (y.Base, y.Rows, y.DeclaredFiles, y.DeclaredProtected, y.DeclaredResources));
			Assert.Equal(x.Entries.Count, y.Entries.Count);
			for (int j = 0; j < x.Entries.Count; j++)
			{
				var e = x.Entries[j]; var f = y.Entries[j];
				Assert.Equal((e.Row, e.Offset, e.StoredSize, e.UnpackedSize, e.Flags, e.KeyId, e.ResourceType, e.Id, e.NestedBase),
					(f.Row, f.Offset, f.StoredSize, f.UnpackedSize, f.Flags, f.KeyId, f.ResourceType, f.Id, f.NestedBase));
			}
		}
	}

	[Fact]
	public void SecondLoadComesFromCacheAndMatchesJson()
	{
		string json = Path.Combine(folder, "toc_test.json");
		File.WriteAllText(json, Json);
		var parsed = JsonTocProvider.Load(json);
		Assert.Equal(8192ul, parsed.Root.Entries[1].NestedBase);

		int parses = 0;
		TocArchive Parse(string p) { parses++; return JsonTocProvider.Load(p); }
		var first = TocCache.Load(json, Parse);
		var second = TocCache.Load(json, Parse);
		Assert.Equal(1, parses);
		AssertSame(parsed, first);
		AssertSame(parsed, second);
		Assert.Single(Directory.GetFiles(TocCache.Directory, "*.bin"));
		Assert.Empty(Directory.GetFiles(folder, "*.bin")); // never next to the dump
	}

	[Fact]
	public void ChangedDumpIsReparsedAndOldCacheRemoved()
	{
		string json = Path.Combine(folder, "toc_test.json");
		File.WriteAllText(json, Json);
		int parses = 0;
		TocArchive Parse(string p) { parses++; return JsonTocProvider.Load(p); }
		TocCache.Load(json, Parse);
		File.WriteAllText(json, Json.Replace("\"rows\":3", "\"rows\":4"));
		File.SetLastWriteTimeUtc(json, DateTime.UtcNow.AddMinutes(1));
		var reloaded = TocCache.Load(json, Parse);
		Assert.Equal(2, parses);
		Assert.Equal(4, reloaded.Root.Rows);
		Assert.Single(Directory.GetFiles(TocCache.Directory, "*.bin"));
	}

	[Fact]
	public void CorruptCacheFallsBackToJson()
	{
		string json = Path.Combine(folder, "toc_test.json");
		File.WriteAllText(json, Json);
		TocCache.Load(json, JsonTocProvider.Load);
		string cache = TocCache.PathFor(json);
		File.WriteAllBytes(cache, File.ReadAllBytes(cache).Take(30).ToArray());
		var loaded = TocCache.Load(json, JsonTocProvider.Load);
		AssertSame(JsonTocProvider.Load(json), loaded);
	}
}
