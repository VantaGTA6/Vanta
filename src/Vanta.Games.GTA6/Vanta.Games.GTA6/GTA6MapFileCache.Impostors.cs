using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Vanta.Core.Engine;

namespace Vanta.Games.GTA6;

// Vegetation impostors (see Gta6ImpostorBaker): one baked atlas per HD tree model, kept in memory for the
// session and on disk in %LOCALAPPDATA%\Vanta\cache\impostors (never in the game or dump folder).
public partial class GTA6MapFileCache
{
	private readonly Dictionary<string, Piece> _impostors = new(StringComparer.OrdinalIgnoreCase);
	private readonly HashSet<string> _failedImpostors = new(StringComparer.OrdinalIgnoreCase);
	private readonly System.Collections.Concurrent.ConcurrentDictionary<ulong, Lazy<(byte[] Rgba, int Width, int Height)?>> _bakeTextures = new();

	/// <summary>Bumped when the bake changes, so old disk caches are not reused.</summary>
	internal const int ImpostorBakeVersion = 2;

	/// <summary>Disk cache folder of baked impostors; null disables it.</summary>
	public static string ImpostorCacheDirectory { get; set; } = DefaultImpostorCacheDirectory();

	static string DefaultImpostorCacheDirectory()
	{
		string root = Environment.GetEnvironmentVariable("VANTA_CACHE_DIR");
		if (string.IsNullOrWhiteSpace(root))
		{
			string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
			if (string.IsNullOrEmpty(local)) return null;
			root = Path.Combine(local, "Vanta", "cache");
		}
		return Path.Combine(root, "impostors");
	}

	public int CachedImpostorCount => _impostors.Count;

	public bool TryGetImpostor(string modelId, out Piece piece) => _impostors.TryGetValue(modelId ?? "", out piece);

	public bool IsImpostorFailed(string modelId) => _failedImpostors.Contains(modelId ?? "");

	/// <summary>Loads or bakes several impostors on several threads; returns how many were asked for.
	/// Call it from the streaming thread, which waits here.</summary>
	public int LoadImpostors(IReadOnlyList<(string ModelId, string Name)> models)
	{
		var pieces = new Piece[models.Count];
		if (_bakeTextures.Count > 32)
			_bakeTextures.Clear();
		System.Threading.Tasks.Parallel.For(0, models.Count, ReadersInParallel, i => pieces[i] = LoadImpostor(models[i].ModelId, models[i].Name));
		for (int i = 0; i < pieces.Length; i++)
			KeepImpostor(models[i].ModelId, pieces[i]);
		return models.Count;
	}

	private Piece KeepImpostor(string modelId, Piece piece)
	{
		if (piece == null)
			_failedImpostors.Add(modelId);
		else
			_impostors[modelId] = piece;
		return piece;
	}

	/// <summary>The impostor piece of an HD vegetation model: from memory, the disk cache, or a new bake
	/// (reads and decodes the model and its albedo textures). Null when the model cannot be baked.</summary>
	public Piece GetOrBakeImpostor(string modelId, string name)
	{
		if (string.IsNullOrEmpty(modelId))
			return null;
		if (_impostors.TryGetValue(modelId, out var cached))
			return cached;
		return _failedImpostors.Contains(modelId) ? null : KeepImpostor(modelId, LoadImpostor(modelId, name));
	}

	private Piece LoadImpostor(string modelId, string name)
	{
		Piece piece = null;
		try
		{
			long bench = VantaBench.Stamp();
			string diskPath = ImpostorDiskPath(modelId);
			var atlas = diskPath != null ? ReadImpostor(diskPath) : null;
			if (atlas == null)
			{
				atlas = BakeImpostor(modelId, name);
				if (atlas != null && diskPath != null)
					WriteImpostor(diskPath, atlas);
				VantaBench.AddTime("impostor.bake", bench);
			}
			else
				VantaBench.AddTime("impostor.disk_hit", bench);
			if (atlas != null)
				piece = Gta6ImpostorBaker.BuildPiece(atlas, string.IsNullOrEmpty(name) ? modelId : name);
		}
		catch (Exception ex) when (ex is IOException or InvalidDataException or IndexOutOfRangeException or ArgumentException or OverflowException)
		{
			piece = null;
		}
		return piece;
	}

	private Gta6ImpostorAtlas BakeImpostor(string modelId, string name)
	{
		if (!TryParseModelId(modelId, out var archiveName, out var offset, out var memberName) || !string.IsNullOrEmpty(memberName))
			return null;
		var rpf = GetArchive(archiveName);
		if (rpf == null)
			return null;
		var (d1, d2) = rpf.LoadResourceSegments(offset);
		if (d1.Length == 0 && d2.Length == 0)
			return null;
		var decoded = Gta6DrawableDecoder.DecodeDrawable(d1, d2, string.IsNullOrEmpty(name) ? modelId : name);
		return Gta6ImpostorBaker.Bake(decoded, asked => _bakeTextures.GetOrAdd(asked, hash => new Lazy<(byte[], int, int)?>(() =>
		{
			(byte[], int, int)? result = null;
			var tex = TryGetTexture(hash);
			if (tex != null)
			{
				try
				{
					var rgba = Export.Gta6Png.ToRgba(tex, out int w, out int h);
					if (rgba != null && w > 0 && h > 0)
						result = (rgba, w, h);
				}
				catch (Exception ex) when (ex is NotSupportedException or InvalidDataException or ArgumentException or IndexOutOfRangeException) { }
			}
			return result;
		})).Value);
	}

	private string ImpostorDiskPath(string modelId)
	{
		if (ImpostorCacheDirectory == null || !TryParseModelId(modelId, out var archiveName, out _, out _))
			return null;
		var rpf = GetArchive(archiveName);
		string file = rpf?.GetPhysicalFilePath(); // Path is relative to the game folder
		if (file == null || !File.Exists(file))
			return null;
		var info = new FileInfo(file);
		string key = $"{ImpostorBakeVersion}|{modelId.ToLowerInvariant()}|{info.Length}|{info.LastWriteTimeUtc.Ticks}";
		string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)), 0, 12).ToLowerInvariant();
		return Path.Combine(ImpostorCacheDirectory, hash + ".bin");
	}

	const uint ImpostorMagic = 0x504D4956; // "VIMP"

	internal static void WriteImpostor(string path, Gta6ImpostorAtlas atlas)
	{
		string temp = path + "." + Environment.ProcessId + ".tmp";
		try
		{
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			using (var stream = File.Create(temp))
				WriteImpostor(stream, atlas);
			File.Move(temp, path, overwrite: true);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			try { File.Delete(temp); } catch (IOException) { } catch (UnauthorizedAccessException) { }
		}
	}

	internal static void WriteImpostor(Stream stream, Gta6ImpostorAtlas atlas)
	{
		using var w = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
		w.Write(ImpostorMagic);
		w.Write(ImpostorBakeVersion);
		w.Write(atlas.Width); w.Write(atlas.Height);
		w.Write(atlas.HalfWidth); w.Write(atlas.MinZ); w.Write(atlas.MaxZ); w.Write(atlas.Coverage);
		w.Write(atlas.Rgba.Length);
		using var packed = new MemoryStream();
		using (var z = new System.IO.Compression.DeflateStream(packed, System.IO.Compression.CompressionLevel.Fastest, leaveOpen: true))
			z.Write(atlas.Rgba);
		w.Write((int)packed.Length);
		packed.Position = 0;
		packed.CopyTo(stream);
		w.Write(ImpostorMagic);
	}

	internal static Gta6ImpostorAtlas ReadImpostor(string path)
	{
		if (!File.Exists(path)) return null;
		try
		{
			using var stream = File.OpenRead(path);
			return ReadImpostor(stream);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or EndOfStreamException or InvalidDataException)
		{
			return null;
		}
	}

	internal static Gta6ImpostorAtlas ReadImpostor(Stream stream)
	{
		using var r = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
		if (r.ReadUInt32() != ImpostorMagic || r.ReadInt32() != ImpostorBakeVersion) return null;
		var atlas = new Gta6ImpostorAtlas
		{
			Width = r.ReadInt32(), Height = r.ReadInt32(),
			HalfWidth = r.ReadSingle(), MinZ = r.ReadSingle(), MaxZ = r.ReadSingle(), Coverage = r.ReadSingle(),
		};
		int n = r.ReadInt32();
		if (atlas.Width is < 4 or > 4096 || atlas.Height is < 4 or > 4096 || n != atlas.Width * atlas.Height * 4)
			throw new InvalidDataException("bad impostor size");
		int size = r.ReadInt32();
		if (size is < 0 or > 64 * 1024 * 1024)
			throw new InvalidDataException("bad impostor size");
		var packed = r.ReadBytes(size);
		if (packed.Length != size || r.ReadUInt32() != ImpostorMagic)
			throw new InvalidDataException("truncated impostor");
		atlas.Rgba = new byte[n];
		using (var z = new System.IO.Compression.DeflateStream(new MemoryStream(packed), System.IO.Compression.CompressionMode.Decompress))
			z.ReadExactly(atlas.Rgba);
		return atlas;
	}
}
