using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Vanta.Core.Utilities;

/// <summary>One image of a glTF binary: embedded (a buffer view) or an external file next to the .glb.</summary>
public sealed class GlbImage
{
	public int Index { get; init; }
	public string Name { get; init; }
	public string Uri { get; internal set; }
	public int? BufferView { get; internal set; }
	public string MimeType { get; internal set; }
	/// <summary>Materials and slots that sample this image ("body: baseColorTexture").</summary>
	public IReadOnlyList<string> UsedBy { get; init; }
	/// <summary>The image bytes (null when an external file is missing).</summary>
	public byte[] Bytes { get; internal set; }
	public bool Replaced { get; internal set; }
	public bool Embedded => BufferView.HasValue;
	public string Label => !string.IsNullOrEmpty(Name) ? Name : !string.IsNullOrEmpty(Uri) ? Path.GetFileName(Uri) : $"image {Index}";
}

/// <summary>
/// Lists and replaces the images of an exported .glb without touching anything else in it: no game archive is written.
/// Replaced images keep their place (embedded stays embedded, an external file is written next to the saved .glb),
/// or every image can be embedded so the .glb stands alone.
/// </summary>
public sealed class GlbImages
{
	const uint Magic = 0x46546C67, ChunkJson = 0x4E4F534A, ChunkBin = 0x004E4942;

	JsonObject _json;
	byte[] _bin;
	string _folder;

	public string SourcePath { get; private set; }
	public List<GlbImage> Images { get; } = new();

	public static GlbImages Load(string path)
	{
		var g = Parse(File.ReadAllBytes(path), Path.GetDirectoryName(Path.GetFullPath(path)));
		g.SourcePath = path;
		return g;
	}

	/// <summary>Parse .glb bytes; external images are read from <paramref name="folder"/> when given.</summary>
	public static GlbImages Parse(byte[] glb, string folder = null)
	{
		if (glb.Length < 20 || BinaryPrimitives.ReadUInt32LittleEndian(glb) != Magic)
			throw new InvalidDataException("Not a glTF binary (.glb).");
		var g = new GlbImages { _folder = folder };
		int off = 12;
		while (off + 8 <= glb.Length)
		{
			int len = BinaryPrimitives.ReadInt32LittleEndian(glb.AsSpan(off));
			uint type = BinaryPrimitives.ReadUInt32LittleEndian(glb.AsSpan(off + 4));
			if (len < 0 || off + 8 + len > glb.Length) throw new InvalidDataException("Truncated .glb chunk.");
			var data = glb.AsSpan(off + 8, len);
			if (type == ChunkJson && g._json == null) g._json = JsonNode.Parse(Encoding.UTF8.GetString(data).TrimEnd('\0', ' '))!.AsObject();
			else if (type == ChunkBin && g._bin == null) g._bin = data.ToArray();
			off += 8 + len;
		}
		if (g._json == null) throw new InvalidDataException("The .glb has no JSON chunk.");
		g._bin ??= Array.Empty<byte>();
		g.ReadImages();
		return g;
	}

	void ReadImages()
	{
		var images = _json["images"] as JsonArray ?? new JsonArray();
		var users = new Dictionary<int, List<string>>();
		var textures = _json["textures"] as JsonArray;
		if (_json["materials"] is JsonArray materials && textures != null)
		{
			for (int m = 0; m < materials.Count; m++)
			{
				string mname = (string)materials[m]?["name"] ?? $"material {m}";
				Walk(materials[m], "", (slot, texIndex) =>
				{
					if (texIndex < 0 || texIndex >= textures.Count) return;
					int? src = (int?)textures[texIndex]?["source"];
					if (src == null) return;
					if (!users.TryGetValue(src.Value, out var l)) users[src.Value] = l = new List<string>();
					l.Add($"{mname}: {slot}");
				});
			}
		}
		for (int i = 0; i < images.Count; i++)
		{
			var img = images[i]?.AsObject() ?? new JsonObject();
			int? view = (int?)img["bufferView"];
			string uri = (string)img["uri"];
			byte[] bytes = null;
			if (view != null) bytes = ViewBytes(view.Value);
			else if (uri != null && uri.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
			{
				int comma = uri.IndexOf(',');
				if (comma > 0 && uri[..comma].EndsWith(";base64", StringComparison.OrdinalIgnoreCase))
					bytes = Convert.FromBase64String(uri[(comma + 1)..]);
			}
			else if (uri != null && _folder != null)
			{
				string file = Path.Combine(_folder, System.Uri.UnescapeDataString(uri).Replace('/', Path.DirectorySeparatorChar));
				if (File.Exists(file)) bytes = File.ReadAllBytes(file);
			}
			Images.Add(new GlbImage
			{
				Index = i,
				Name = (string)img["name"],
				Uri = uri,
				BufferView = view,
				MimeType = (string)img["mimeType"] ?? Guess(bytes, uri),
				Bytes = bytes,
				UsedBy = users.TryGetValue(i, out var u) ? u : Array.Empty<string>(),
			});
		}
	}

	static void Walk(JsonNode node, string key, Action<string, int> found)
	{
		if (node is JsonObject o)
		{
			if (key.EndsWith("Texture", StringComparison.Ordinal) && o["index"] is JsonValue v && v.TryGetValue(out int idx))
				found(key, idx);
			foreach (var kv in o) Walk(kv.Value, kv.Key, found);
		}
		else if (node is JsonArray a)
			foreach (var n in a) Walk(n, key, found);
	}

	static string Guess(byte[] bytes, string uri)
	{
		if (bytes != null && TexturePng.IsJpeg(bytes)) return "image/jpeg";
		if (uri != null && (uri.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) || uri.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase))) return "image/jpeg";
		return "image/png";
	}

	byte[] ViewBytes(int view)
	{
		var bv = (_json["bufferViews"] as JsonArray)?[view];
		if (bv == null || ((int?)bv["buffer"] ?? 0) != 0) return null;
		int o = (int?)bv["byteOffset"] ?? 0, n = (int?)bv["byteLength"] ?? 0;
		return o >= 0 && n >= 0 && o + n <= _bin.Length ? _bin.AsSpan(o, n).ToArray() : null;
	}

	/// <summary>Replace an image with a PNG, JPEG or DDS file's bytes (DDS is converted to PNG).</summary>
	public void Replace(int index, byte[] file)
	{
		var img = Images[index];
		img.Bytes = TexturePng.ImageForGltf(file, out string mime);
		img.MimeType = mime;
		img.Replaced = true;
	}

	/// <summary>
	/// Write the .glb. With <paramref name="embedAll"/> every image goes into the binary chunk; otherwise external
	/// images stay files next to <paramref name="path"/> (written when replaced or when saving to another folder).
	/// Returns the external files written.
	/// </summary>
	public List<string> Save(string path, bool embedAll)
	{
		string folder = Path.GetDirectoryName(Path.GetFullPath(path));
		var written = new List<string>();
		var json = _json.DeepClone().AsObject();
		var views = json["bufferViews"] as JsonArray ?? new JsonArray();
		json["bufferViews"] = views;
		var imagesJson = json["images"] as JsonArray ?? new JsonArray();

		// Bytes for each buffer view of buffer 0, by index; images override theirs.
		var viewData = new Dictionary<int, byte[]>();
		for (int v = 0; v < views.Count; v++)
			if (((int?)views[v]?["buffer"] ?? 0) == 0) viewData[v] = ViewBytes(v) ?? Array.Empty<byte>();

		foreach (var img in Images)
		{
			var ij = imagesJson[img.Index]!.AsObject();
			bool embed = img.Embedded || embedAll || img.Uri == null || (img.Uri.StartsWith("data:", StringComparison.OrdinalIgnoreCase));
			if (img.Bytes == null)
			{
				if (!img.Embedded && img.Uri != null && !img.Uri.StartsWith("data:", StringComparison.OrdinalIgnoreCase) && _folder != null
					&& !string.Equals(Path.GetFullPath(_folder), folder, StringComparison.OrdinalIgnoreCase))
					throw new FileNotFoundException($"Image file missing: {img.Uri}");
				continue;
			}
			if (embed)
			{
				int view = img.BufferView ?? -1;
				if (view < 0)
				{
					view = views.Count;
					views.Add(new JsonObject { ["buffer"] = 0, ["byteLength"] = 0 });
				}
				viewData[view] = img.Bytes;
				ij["bufferView"] = view;
				ij.Remove("uri");
				ij["mimeType"] = img.MimeType;
			}
			else
			{
				string rel = System.Uri.UnescapeDataString(img.Uri);
				if (img.Replaced && img.MimeType == "image/png" && !rel.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
				{
					rel = Path.ChangeExtension(rel, ".png");
					ij["uri"] = rel.Replace('\\', '/');
				}
				string file = Path.Combine(folder, rel.Replace('/', Path.DirectorySeparatorChar));
				bool sameFolder = _folder != null && string.Equals(Path.GetFullPath(_folder), folder, StringComparison.OrdinalIgnoreCase);
				if (img.Replaced || !sameFolder || !File.Exists(file))
				{
					Directory.CreateDirectory(Path.GetDirectoryName(file)!);
					File.WriteAllBytes(file, img.Bytes);
					written.Add(file);
				}
				if (img.MimeType != null) ij["mimeType"] = img.MimeType;
			}
		}

		// Rebuild buffer 0 in view order, 4-byte aligned.
		using var bin = new MemoryStream();
		for (int v = 0; v < views.Count; v++)
		{
			if (!viewData.TryGetValue(v, out var data)) continue;
			while (bin.Length % 4 != 0) bin.WriteByte(0);
			views[v]!["byteOffset"] = bin.Length;
			views[v]!["byteLength"] = data.Length;
			bin.Write(data);
		}
		while (bin.Length % 4 != 0) bin.WriteByte(0);
		if (json["buffers"] is JsonArray buffers && buffers.Count > 0)
			buffers[0]!["byteLength"] = bin.Length;
		else if (bin.Length > 0)
			json["buffers"] = new JsonArray(new JsonObject { ["byteLength"] = bin.Length });

		File.WriteAllBytes(path, Write(json, bin.ToArray()));
		return written;
	}

	static byte[] Write(JsonObject json, byte[] bin)
	{
		var js = Encoding.UTF8.GetBytes(json.ToJsonString(new JsonSerializerOptions { WriteIndented = false }));
		int jsLen = (js.Length + 3) & ~3;
		int total = 12 + 8 + jsLen + (bin.Length > 0 ? 8 + bin.Length : 0);
		var o = new byte[total];
		BinaryPrimitives.WriteUInt32LittleEndian(o, Magic);
		BinaryPrimitives.WriteUInt32LittleEndian(o.AsSpan(4), 2);
		BinaryPrimitives.WriteInt32LittleEndian(o.AsSpan(8), total);
		BinaryPrimitives.WriteInt32LittleEndian(o.AsSpan(12), jsLen);
		BinaryPrimitives.WriteUInt32LittleEndian(o.AsSpan(16), ChunkJson);
		js.CopyTo(o, 20);
		for (int i = 20 + js.Length; i < 20 + jsLen; i++) o[i] = (byte)' ';
		if (bin.Length > 0)
		{
			int b = 20 + jsLen;
			BinaryPrimitives.WriteInt32LittleEndian(o.AsSpan(b), bin.Length);
			BinaryPrimitives.WriteUInt32LittleEndian(o.AsSpan(b + 4), ChunkBin);
			bin.CopyTo(o, b + 8);
		}
		return o;
	}

	/// <summary>Write every image to <paramref name="folder"/> as a file; returns the paths.</summary>
	public List<string> ExportImages(string folder)
	{
		Directory.CreateDirectory(folder);
		var files = new List<string>();
		var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (var img in Images.Where(i => i.Bytes != null))
		{
			string stem = Path.GetFileNameWithoutExtension(img.Label);
			foreach (char c in Path.GetInvalidFileNameChars()) stem = stem.Replace(c, '_');
			string ext = img.MimeType == "image/jpeg" ? ".jpg" : ".png";
			string name = stem + ext;
			for (int k = 2; !used.Add(name); k++) name = $"{stem}_{k}{ext}";
			string file = Path.Combine(folder, name);
			File.WriteAllBytes(file, img.Bytes);
			files.Add(file);
		}
		return files;
	}
}
