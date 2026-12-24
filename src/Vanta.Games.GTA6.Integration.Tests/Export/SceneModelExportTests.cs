using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Threading;
using Vanta.Core.Engine;
using Vanta.Forms;
using Vanta.Games.GTA6.Export;
using Vanta.Games.GTA6.Integration.Map;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Export;

public sealed class SceneModelExportTests : IDisposable
{
	private readonly string _directory = Directory.CreateTempSubdirectory("vanta-scene-models-").FullName;

	public void Dispose() => Directory.Delete(_directory, true);

	[Fact]
	public void FileNamesAreOnePerModelAndNeverClash()
	{
		var files = SceneModelExport.FileNames([("levels.rpf@1", "poste"), ("LEVELS.RPF@1", "poste"), ("levels.rpf@2", "Poste"),
			("levels.rpf@3", null), ("levels.rpf@4", "a/b:c"), ("levels.rpf@5", "...")]);
		Assert.Equal(["poste.glb", "Poste_2.glb", "levels.rpf@3.glb", "a_b_c.glb", "modelo.glb"], files.Select(f => f.File));
	}

	[Theory]
	[InlineData(4096, 2048, 13, 1024, 2)]
	[InlineData(4096, 2048, 13, int.MaxValue, 0)]
	[InlineData(512, 512, 10, 512, 0)]
	[InlineData(4096, 4096, 1, 512, 0)] // no smaller mip: the whole picture
	public void PicturesAreNoLargerThanAsked(int width, int height, int mips, int size, int expected) =>
		Assert.Equal(expected, SceneModelExport.MipFor(width, height, mips, size));

	[Fact]
	public void APngDecodesBackToTheSamePixels()
	{
		var pixels = new byte[13 * 7 * 4];
		new Random(5).NextBytes(pixels);
		using var stream = new MemoryStream(Vanta.Core.Utilities.TexturePng.Encode(pixels, 13, 7));
		using var image = new System.Drawing.Bitmap(stream);
		for (int i = 0; i < 13 * 7; i++)
			Assert.Equal(System.Drawing.Color.FromArgb(pixels[i * 4 + 3], pixels[i * 4], pixels[i * 4 + 1], pixels[i * 4 + 2]), image.GetPixel(i % 13, i / 13));
	}

	[Fact]
	public void AModelThatCannotBeReadIsLeftOut()
	{
		var reports = new List<int>();
		var progress = new Direct(p => { lock (reports) reports.Add(p.Done); Assert.Equal(2, p.Total); });
		var written = SceneModelExport.Write([("levels.rpf@1", "a"), ("levels.rpf@2", "b")], _directory,
			(id, _) => id.EndsWith('1') ? null : throw new InvalidDataException("bad"), _ => null, 512, progress);
		Assert.Empty(written);
		Assert.Equal([1, 2], reports.Order());
		using var stop = new CancellationTokenSource();
		stop.Cancel();
		Assert.Empty(SceneModelExport.Write([("levels.rpf@1", "a")], _directory,
			(_, _) => throw new InvalidOperationException("not reached"), _ => null, 512, null, stop.Token));
	}

	[Fact]
	public void TheSceneFileLinksTheModelsAndStillReadsBack()
	{
		string path = Path.Combine(_directory, "rua.vanta-blender.json");
		var placement = new MapEditPlacement("new:00000000000000000000000000000001", "levels.rpf@1456", "poste",
			Vector3.One, Quaternion.Identity, Vector3.One, false);
		MapBlenderScene.Write(path, null, Vector3.Zero, [placement]);
		MapBlenderScene.WriteModels(path, new Dictionary<string, string> { ["levels.rpf@1456"] = "rua-modelos/poste.glb" });
		using (var json = JsonDocument.Parse(File.ReadAllText(path)))
			Assert.Equal("rua-modelos/poste.glb", json.RootElement.GetProperty("models").GetProperty("levels.rpf@1456").GetString());
		var entry = Assert.Single(MapBlenderScene.Read(path).Entries);
		Assert.Equal(placement.Key, entry.Key);
		Assert.Equal(placement.Position, entry.Position);
	}

	[Fact]
	public void TheProgramCarriesTheBlenderAddon()
	{
		using var file = new MemoryStream();
		BlenderAddon.WriteZip(file);
		using var zip = new ZipArchive(file, ZipArchiveMode.Read);
		var entry = Assert.Single(zip.Entries);
		Assert.Equal("vanta_gta6_blender/__init__.py", entry.FullName);
		using var text = new StreamReader(entry.Open());
		Assert.Contains("bl_info", text.ReadToEnd());
	}

	private sealed class Direct(Action<(int Done, int Total, long Bytes)> report) : IProgress<(int Done, int Total, long Bytes)>
	{
		public void Report((int Done, int Total, long Bytes) value) => report(value);
	}
}
