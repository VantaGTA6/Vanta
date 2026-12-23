using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.RPF9;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Textures;

/// <summary>Texture tools: PNG helpers, GLB image replacement (synthetic) and the texture library on a real .ttpf (game-gated).</summary>
public class TextureToolsTests
{
	static byte[] Rgba(int w, int h, Func<int, int, (byte, byte, byte, byte)> f)
	{
		var d = new byte[w * h * 4];
		for (int y = 0; y < h; y++)
			for (int x = 0; x < w; x++)
			{
				var (r, g, b, a) = f(x, y);
				int o = (y * w + x) * 4;
				d[o] = r; d[o + 1] = g; d[o + 2] = b; d[o + 3] = a;
			}
		return d;
	}

	/// <summary>An uncompressed BGRA DDS made by Vanta's own writer.</summary>
	static byte[] Dds(int w, int h, byte r, byte g, byte b)
	{
		var bgra = Rgba(w, h, (_, _) => (b, g, r, 255));
		var tex = new Texture { Name = "t", Format = TextureFormat.A8R8G8B8, Width = (ushort)w, Height = (ushort)h, MipLevels = 1, Stride = (ushort)(w * 4), Data = bgra };
		return DDSIO.GetDDSFile(tex);
	}

	[Fact]
	public void Png_encoder_writes_a_valid_header_and_dds_converts()
	{
		var png = TexturePng.Encode(Rgba(5, 3, (x, y) => ((byte)x, (byte)y, 0, 255)), 5, 3);
		Assert.True(TexturePng.IsPng(png));
		Assert.Equal((5, 3), TexturePng.PngSize(png));

		var dds = Dds(8, 4, 200, 100, 50);
		Assert.True(TexturePng.IsDds(dds));
		var converted = TexturePng.ImageForGltf(dds, out string mime);
		Assert.Equal("image/png", mime);
		Assert.Equal((8, 4), TexturePng.PngSize(converted));

		var rgba = TexturePng.ToRgba(DDSIO.GetTexture(dds), 0, 0, false, out int w, out int h);
		Assert.Equal((8, 4), (w, h));
		Assert.Equal(new byte[] { 200, 100, 50, 255 }, rgba[..4]);
		Assert.Throws<InvalidDataException>(() => TexturePng.ImageForGltf(new byte[40], out _));
	}

	/// <summary>A .glb with one mesh buffer view, one embedded image and one external image file.</summary>
	static string MakeGlb(string folder, byte[] embeddedPng, byte[] externalPng)
	{
		var mesh = Enumerable.Range(0, 36).Select(i => (byte)i).ToArray();
		var bin = new MemoryStream();
		bin.Write(mesh);
		while (bin.Length % 4 != 0) bin.WriteByte(0);
		int imgOff = (int)bin.Length;
		bin.Write(embeddedPng);
		while (bin.Length % 4 != 0) bin.WriteByte(0);
		var json = new JsonObject
		{
			["asset"] = new JsonObject { ["version"] = "2.0" },
			["buffers"] = new JsonArray(new JsonObject { ["byteLength"] = bin.Length }),
			["bufferViews"] = new JsonArray(
				new JsonObject { ["buffer"] = 0, ["byteOffset"] = 0, ["byteLength"] = mesh.Length },
				new JsonObject { ["buffer"] = 0, ["byteOffset"] = imgOff, ["byteLength"] = embeddedPng.Length }),
			["images"] = new JsonArray(
				new JsonObject { ["name"] = "diffuse", ["bufferView"] = 1, ["mimeType"] = "image/png" },
				new JsonObject { ["uri"] = "car_tex/00000000deadbeef.png" }),
			["textures"] = new JsonArray(new JsonObject { ["source"] = 0 }, new JsonObject { ["source"] = 1 }),
			["materials"] = new JsonArray(new JsonObject
			{
				["name"] = "body",
				["pbrMetallicRoughness"] = new JsonObject { ["baseColorTexture"] = new JsonObject { ["index"] = 0 } },
				["normalTexture"] = new JsonObject { ["index"] = 1 },
			}),
		};
		Directory.CreateDirectory(Path.Combine(folder, "car_tex"));
		File.WriteAllBytes(Path.Combine(folder, "car_tex", "00000000deadbeef.png"), externalPng);
		var js = Encoding.UTF8.GetBytes(json.ToJsonString());
		int jsLen = (js.Length + 3) & ~3;
		var b = bin.ToArray();
		var o = new byte[12 + 8 + jsLen + 8 + b.Length];
		BinaryPrimitives.WriteUInt32LittleEndian(o, 0x46546C67);
		BinaryPrimitives.WriteUInt32LittleEndian(o.AsSpan(4), 2);
		BinaryPrimitives.WriteInt32LittleEndian(o.AsSpan(8), o.Length);
		BinaryPrimitives.WriteInt32LittleEndian(o.AsSpan(12), jsLen);
		BinaryPrimitives.WriteUInt32LittleEndian(o.AsSpan(16), 0x4E4F534A);
		js.CopyTo(o, 20);
		for (int i = 20 + js.Length; i < 20 + jsLen; i++) o[i] = (byte)' ';
		BinaryPrimitives.WriteInt32LittleEndian(o.AsSpan(20 + jsLen), b.Length);
		BinaryPrimitives.WriteUInt32LittleEndian(o.AsSpan(24 + jsLen), 0x004E4942);
		b.CopyTo(o, 28 + jsLen);
		string path = Path.Combine(folder, "car.glb");
		File.WriteAllBytes(path, o);
		return path;
	}

	static string TempFolder()
	{
		string d = Path.Combine(Path.GetTempPath(), "vanta-glb-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(d);
		return d;
	}

	[Fact]
	public void Glb_lists_images_with_their_materials()
	{
		string dir = TempFolder();
		try
		{
			var a = TexturePng.Encode(Rgba(2, 2, (_, _) => (255, 0, 0, 255)), 2, 2);
			var b = TexturePng.Encode(Rgba(4, 4, (_, _) => (0, 0, 255, 255)), 4, 4);
			var glb = GlbImages.Load(MakeGlb(dir, a, b));
			Assert.Equal(2, glb.Images.Count);
			Assert.True(glb.Images[0].Embedded);
			Assert.Equal(a, glb.Images[0].Bytes);
			Assert.Contains("body: baseColorTexture", glb.Images[0].UsedBy);
			Assert.False(glb.Images[1].Embedded);
			Assert.Equal(b, glb.Images[1].Bytes);
			Assert.Contains("body: normalTexture", glb.Images[1].UsedBy);
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void Glb_replace_keeps_the_mesh_data_and_places_each_image()
	{
		string dir = TempFolder();
		try
		{
			var a = TexturePng.Encode(Rgba(2, 2, (_, _) => (255, 0, 0, 255)), 2, 2);
			var b = TexturePng.Encode(Rgba(4, 4, (_, _) => (0, 0, 255, 255)), 4, 4);
			var path = MakeGlb(dir, a, b);
			var glb = GlbImages.Load(path);
			var big = TexturePng.Encode(Rgba(16, 16, (x, y) => ((byte)x, (byte)y, 9, 255)), 16, 16);
			glb.Replace(0, big);
			glb.Replace(1, Dds(8, 8, 1, 2, 3));

			// kept in place: embedded stays embedded, the external file is rewritten next to the new .glb
			string outDir = Path.Combine(dir, "out");
			Directory.CreateDirectory(outDir);
			var written = glb.Save(Path.Combine(outDir, "car.glb"), embedAll: false);
			Assert.Single(written);
			var back = GlbImages.Load(Path.Combine(outDir, "car.glb"));
			Assert.Equal(big, back.Images[0].Bytes);
			Assert.True(back.Images[0].Embedded);
			Assert.False(back.Images[1].Embedded);
			Assert.Equal((8, 8), TexturePng.PngSize(back.Images[1].Bytes));
			Assert.Equal(MeshBytes(Path.Combine(outDir, "car.glb")), Enumerable.Range(0, 36).Select(i => (byte)i).ToArray());

			// everything embedded: the .glb stands alone
			glb.Save(Path.Combine(outDir, "alone.glb"), embedAll: true);
			var alone = GlbImages.Parse(File.ReadAllBytes(Path.Combine(outDir, "alone.glb")));
			Assert.All(alone.Images, i => Assert.True(i.Embedded));
			Assert.Equal(big, alone.Images[0].Bytes);
			Assert.Equal((8, 8), TexturePng.PngSize(alone.Images[1].Bytes));
			Assert.Equal(MeshBytes(Path.Combine(outDir, "alone.glb")), Enumerable.Range(0, 36).Select(i => (byte)i).ToArray());

			var files = glb.ExportImages(Path.Combine(dir, "images"));
			Assert.Equal(2, files.Count);
		}
		finally { Directory.Delete(dir, true); }
	}

	/// <summary>Bytes of buffer view 0 (the "mesh") of a saved .glb, located through its JSON.</summary>
	static byte[] MeshBytes(string glbPath)
	{
		var d = File.ReadAllBytes(glbPath);
		int jsLen = BinaryPrimitives.ReadInt32LittleEndian(d.AsSpan(12));
		var json = JsonNode.Parse(Encoding.UTF8.GetString(d, 20, jsLen))!;
		int binStart = 20 + jsLen + 8;
		var view = json["bufferViews"]![0]!;
		int off = (int)view["byteOffset"]!, len = (int)view["byteLength"]!;
		Assert.Equal(BinaryPrimitives.ReadInt32LittleEndian(d.AsSpan(8)), d.Length);
		return d.AsSpan(binStart + off, len).ToArray();
	}

	[SkippableFact]
	public void Texture_library_lists_searches_and_exports_a_real_ttpf()
	{
		var archive = TestEnv.OpenArchive(TestEnv.FindTtpf("ttdb_weapons"));
		var manager = new Rpf9FileManager(new GTA6Game());
		manager.AllArchives ??= new List<GameArchive>();
		manager.RootArchives ??= new List<GameArchive>();
		manager.AllArchives.Add(archive);
		manager.InitArchivesComplete();
		ITextureLibrary lib = manager;
		Assert.Null(lib.TexturesUnavailableReason);

		var source = Assert.Single(lib.TextureSources());
		Assert.True(source.Count > 100, $"{source.Count} textures");
		var items = lib.Textures(source);
		Assert.Equal(source.Count, items.Count);
		Assert.All(items.Take(50), t => Assert.True(t.Width > 0 && t.Height > 0 && t.Mips >= 1 && t.Format.Length > 0));

		// a source from an Explorer texture entry is its own archive
		var firstEntry = (Rpf9FileEntry)items[0].Handle;
		Assert.Equal(source.Name, lib.TextureSourceOf(firstEntry)!.Name);

		// search by hash finds that texture first
		var pick = items.First(t => t.Width >= 64 && t.Height >= 64);
		var byHash = lib.SearchTextures($"{pick.Hash:x16}", 10);
		Assert.Equal(pick.Hash, byHash[0].Hash);

		// DDS with its mips, decoded texture, PNG of a lower mip
		var dds = lib.ExportDds(pick);
		Assert.True(TexturePng.IsDds(dds));
		var tex = lib.LoadTexture(pick);
		Assert.NotNull(tex);
		Assert.Equal(pick.Width, tex.Width);
		Assert.True(tex.MipLevels >= 1);
		var png = TexturePng.FromTexture(tex, Math.Min(1, tex.MipLevels - 1));
		var (w, h) = TexturePng.PngSize(png);
		Assert.Equal(Math.Max(1, pick.Width >> Math.Min(1, tex.MipLevels - 1)), w);
		Assert.True(h > 0);
	}
}
