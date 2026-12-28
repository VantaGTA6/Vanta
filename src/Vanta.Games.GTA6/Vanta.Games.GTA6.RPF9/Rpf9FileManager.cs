using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Utilities;

namespace Vanta.Games.GTA6.RPF9;

public partial class Rpf9FileManager : FileManager
{
	public override string ArchiveTypeName => "RPF9";

	public override string ArchiveExtension => ".rpf";

	public Dictionary<ulong, Rpf9FileEntry> TexturesByHash { get; } = new Dictionary<ulong, Rpf9FileEntry>();

	public Rpf9FileManager(GTA6Game game)
		: base(game)
	{
	}

	public override void InitFileTypes()
	{
		InitGenericFileTypes();
		InitFileType(".rpf", "Rage Package File (RPF9)", FileTypeIcon.Archive);
		InitFileType(".ttpf", "RAGE Streaming TTDB (RDS5)", FileTypeIcon.Archive);
		InitFileType(".dds", "DirectDraw Surface", FileTypeIcon.Image, FileTypeAction.ViewTextures);
		InitFileType(".meta", "Metadata (XML)", FileTypeIcon.XmlFile, FileTypeAction.ViewXml);
		InitFileType(".ymt", "Metadata (Binary)", FileTypeIcon.XmlFile, FileTypeAction.ViewXml, xmlConvertible: true);
		InitFileType(".pso", "Metadata (PSO)", FileTypeIcon.XmlFile, FileTypeAction.ViewXml, xmlConvertible: true);
		InitFileType(".rsc.bin", "RAGE 9 Carved Resource", FileTypeIcon.Piece, FileTypeAction.ViewModels);
		InitFileType(".ycd9", "Clip Dictionary (GTA6)", FileTypeIcon.Piece, FileTypeAction.ViewModels);
		InitFileType(".ydr", "Drawable", FileTypeIcon.Piece, FileTypeAction.ViewModels, xmlConvertible: true);
		InitFileType(".ydd", "Drawable Dictionary", FileTypeIcon.Level, FileTypeAction.ViewModels, xmlConvertible: true);
		InitFileType(".yft", "Fragment", FileTypeIcon.Piece, FileTypeAction.ViewModels, xmlConvertible: true);
		InitFileType(".ytd", "Texture Dictionary", FileTypeIcon.Image, FileTypeAction.ViewTextures, xmlConvertible: true);
		InitFileType(".ybn", "Static Collisions", FileTypeIcon.Collisions, FileTypeAction.ViewModels, xmlConvertible: true);
		InitFileType(".ytyp", "Archetype Definitions", FileTypeIcon.Library, FileTypeAction.ViewXml, xmlConvertible: true);
		InitFileType(".ymap", "Map Data", FileTypeIcon.Process, FileTypeAction.ViewXml, xmlConvertible: true);
		InitFileType(".awc", "Audio Wave Container (ADAT)", FileTypeIcon.Audio, FileTypeAction.ViewAudio);
		InitFileType(".bk2", "Bink 2 Video", FileTypeIcon.Movie);
		InitFileType(".bik", "Bink Video", FileTypeIcon.Movie);
		InitFileType(".zscript", "Compiled Script", FileTypeIcon.Script, FileTypeAction.ViewScript);
		InitFileType(".rbf", "Metadata (RBF0 binary XML)", FileTypeIcon.XmlFile, FileTypeAction.ViewXml, xmlConvertible: true);
	}

	public override void InitCreateInfos()
	{
	}

	public override bool Init()
	{
		JenkIndex.LoadStringsFile("GTA6");
		LoadStartupCache();
		return true;
	}

	public override void LoadStartupCache()
	{
	}

	public override void SaveStartupCache()
	{
	}

	public override bool IsArchive(string filename)
	{
		string lower = filename.ToLowerInvariant();
		return lower.EndsWith(".rpf") || lower.EndsWith(".ttpf");
	}

	public override GameArchive GetArchive(string path, string relpath)
	{
		Rpf9File archive = new Rpf9File(path, relpath)
		{
			IsConsoleTiled = (Game as GTA6Game)?.IsConsoleBuild ?? true
		};
		archive.ReadStructure();
		return archive;
	}

	public override GameArchive CreateArchive(string gamefolder, string relpath)
	{
		return new Rpf9File(Path.Combine(gamefolder, relpath), relpath);
	}

	public override GameArchive CreateArchive(GameArchiveDirectory dir, string name)
	{
		throw new NotSupportedException("Creating encrypted RPF9 archives is not supported.");
	}

	public override GameArchiveFileInfo CreateFile(GameArchiveDirectory dir, string name, byte[] data, bool overwrite = true)
	{
		throw new NotSupportedException("Writing to RPF9 archives is not supported.");
	}

	public override GameArchiveDirectory CreateDirectory(GameArchiveDirectory dir, string name)
	{
		throw new NotSupportedException("Writing to RPF9 archives is not supported.");
	}

	public override void RenameArchive(GameArchive file, string newname)
	{
		throw new NotSupportedException("Renaming RPF9 archives is not supported.");
	}

	public override void RenameEntry(GameArchiveEntry entry, string newname)
	{
		throw new NotSupportedException("Renaming RPF9 entries is not supported.");
	}

	public override void DeleteEntry(GameArchiveEntry entry)
	{
		throw new NotSupportedException("Deleting RPF9 entries is not supported.");
	}

	public override void Defragment(GameArchive file, Action<string, float> progress = null, bool recursive = true)
	{
		throw new NotSupportedException("Defragmenting RPF9 archives is not supported.");
	}

	public override GameArchiveFileInfo CreateFileEntry(string name, string path, ref byte[] data)
	{
		return new Rpf9FileEntry
		{
			Name = name,
			Path = path,
			Size = data?.Length ?? 0,
			UncompressedSize = (uint)(data?.Length ?? 0)
		};
	}

	public override void InitArchives(string[] files)
	{
		foreach (string text in files)
		{
			if (!File.Exists(text) || !IsArchive(text))
			{
				continue;
			}
			string relPath = text.Replace(Folder + "\\", "");
			Console.Write("Rpf9FileManager", Game.GamePathPrefix + relPath + "...");
			GameArchive archive = GetArchive(text, relPath);
			if (archive?.AllEntries == null)
			{
				continue;
			}
			RootArchives.Add(archive);
			Queue<GameArchive> queue = new Queue<GameArchive>();
			queue.Enqueue(archive);
			while (queue.Count > 0)
			{
				GameArchive cur = queue.Dequeue();
				if (cur.Children != null)
				{
					foreach (GameArchive child in cur.Children)
					{
						queue.Enqueue(child);
					}
				}
				AllArchives.Add(cur);
			}
		}
	}

	public override void InitArchivesComplete()
	{
		TexturesByHash.Clear();
		foreach (GameArchive archive in AllArchives)
		{
			if (archive.AllEntries == null)
			{
				continue;
			}
			ArchiveDict[archive.Path] = archive;
			foreach (GameArchiveEntry entry in archive.AllEntries)
			{
				if (entry is Rpf9FileEntry fileEntry)
				{
					EntryDict[fileEntry.Path] = fileEntry;
					if (fileEntry.TextureInfo != null && fileEntry.TextureInfo.Hash64 != 0)
					{
						TexturesByHash[fileEntry.TextureInfo.Hash64] = fileEntry;
					}
				}
			}
		}
		var texturesArchive = RootArchives.OfType<Rpf9File>().FirstOrDefault(archive =>
			string.Equals(Path.GetFileName(archive.Path), "textures.rpf", StringComparison.OrdinalIgnoreCase));
		EtpfTextureAliases.Load(texturesArchive, TexturesByHash);
	}

	public Texture TryLoadTextureByHash(ulong hash64) => TryLoadTextureByHash(hash64, int.MaxValue);

	/// <summary>The texture without its mips larger than <paramref name="maxSize"/> pixels, which are not read.</summary>
	public Texture TryLoadTextureByHash(ulong hash64, int maxSize)
	{
		if (hash64 == 0 || !TexturesByHash.TryGetValue(hash64, out var entry))
			return null;
		byte[] dds = Replacements.Read(hash64) ?? (entry.Archive is Rpf9File rpf
			? rpf.ExtractEtpfTextureWithMips(entry, 0, false, maxSize)
			: entry.Archive?.ExtractFile(entry));
		if (dds == null || dds.Length < 148 || BufferUtil.ReadUint(dds, 0) != 0x20534444u)
			return null;
		try
		{
			Texture tex = DDSIO.GetTexture(dds);
			if (tex != null)
			{
				tex.Name = $"0x{hash64:X16}";
				if (tex.Sampler.Value == 0)
					tex.Sampler = TextureSampler.AnisotropicWrap;
			}
			return tex;
		}
		catch
		{
			return null;
		}
	}

	/// <summary>PNG (mip 0, RGBA8) of the texture with this 64-bit hash, or null.</summary>
	public byte[] TryGetTexturePng(ulong hash64)
	{
		Texture tex = TryLoadTextureByHash(hash64);
		if (tex == null)
			return null;
		try
		{
			return Export.Gta6Png.FromTexture(tex);
		}
		catch
		{
			return null;
		}
	}

	static bool IsModelResource(GameArchiveFileInfo file)
	{
		if (file is not Rpf9FileEntry rfe || rfe.Archive is not Rpf9File rpf || rpf.IsRds5Container || rfe.TextureInfo != null)
			return false;
		return true;
	}

	bool IsModelFile(GameArchiveFileInfo file)
	{
		if (!IsModelResource(file))
			return false;
		string n = file.Name ?? "";
		// carved resources: the type lookup only sees ".bin"
		if (n.EndsWith(".rsc.bin", StringComparison.OrdinalIgnoreCase))
			return true;
		var ft = GetFileType(n);
		return ft != null && ft.DefaultAction == FileTypeAction.ViewModels;
	}

	public override bool CanInspectMaterials(GameArchiveFileInfo file) =>
		IsModelFile(file) && (file.Name.EndsWith(".ydr", StringComparison.OrdinalIgnoreCase)
			|| file.Name.EndsWith(".yft", StringComparison.OrdinalIgnoreCase)
			|| file.Name.EndsWith(".ydd", StringComparison.OrdinalIgnoreCase)
			|| file.Name.EndsWith(".rsc.bin", StringComparison.OrdinalIgnoreCase));

	public override MaterialInspectionRow[] InspectMaterials(GameArchiveFileInfo file)
	{
		if (!CanInspectMaterials(file)) return Array.Empty<MaterialInspectionRow>();
		var entry = (Rpf9FileEntry)file;
		var (sys, gfx) = ((Rpf9File)entry.Archive).LoadResourceSegments((long)entry.Offset);
		MaterialInspectionRow[] Describe(Gta6DecodedDrawable drawable)
		{
			var wanted = drawable?.ShaderSamplers.Values.SelectMany(x => x.Values).ToHashSet();
			var descriptors = Integration.Materials.EmbeddedTextureDescriptors.FindReferenced(sys, gfx.Length, wanted);
			return Integration.Materials.DrawableMaterialInspection.Describe(drawable, TexturesByHash, TryLoadTextureByHash, descriptors);
		}
		MaterialInspectionRow[] DescribeDictionary(Dictionary<string, int> members)
		{
			var rows = new List<MaterialInspectionRow>();
			foreach (var member in members.Keys.OrderBy(n => n, StringComparer.Ordinal))
			{
				var decoded = Gta6DrawableDecoder.DecodeDrawable(sys, gfx, member, member, members);
				if (decoded?.Geometries.Count > 0)
					rows.AddRange(Describe(decoded).Select(r => r with { DrawableMember = member }));
			}
			return rows.ToArray();
		}
		// Match the model loader's dictionary routing; never infer membership for a structured YDR/YFT.
		bool explicitDictionary = file.Name.EndsWith(".ydd", StringComparison.OrdinalIgnoreCase);
		bool carved = file.Name.EndsWith(".rsc.bin", StringComparison.OrdinalIgnoreCase);
		if (explicitDictionary || carved)
		{
			var members = Gta6DrawableDecoder.FindDictionaryMembers(sys);
			if (explicitDictionary || members.Count > 1) return DescribeDictionary(members);
		}
		var drawable = Gta6DrawableDecoder.DecodeDrawable(sys, gfx, Path.GetFileNameWithoutExtension(file.Name));
		if (file.Name.EndsWith(".ydr", StringComparison.OrdinalIgnoreCase) && drawable?.LayoutKind == "phys_scan")
		{
			var members = Gta6DrawableDecoder.FindDictionaryMembers(sys);
			if (members.Count > 1) return DescribeDictionary(members);
		}
		return Describe(drawable);
	}

	public override string[] GetBlenderExports(GameArchiveFileInfo file)
	{
		if (!IsModelFile(file))
			return Array.Empty<string>();
		string ped = Export.Gta6BlenderExport.PedModelFromName(file.Name);
		return ped == null
			? new[] { "Exportar para Blender (.glb)..." }
			: new[] { "Exportar para Blender (.glb)...", $"Exportar ped inteiro {ped} para Blender (.glb + cabelo)..." };
	}

	public override string ExportForBlender(GameArchiveFileInfo file, int option, string folder)
	{
		var rfe = (Rpf9FileEntry)file;
		string name = Path.GetFileNameWithoutExtension(file.Name ?? "gta6_drawable");
		Export.Gta6BlenderExport.Result r;
		if (option == 1 && Export.Gta6BlenderExport.PedModelFromName(file.Name) is { } ped)
		{
			var loader = PedLoader() ?? throw new InvalidOperationException(_pedUnavailable);
			r = Export.Gta6BlenderExport.ExportPed(loader, ped, 0, folder);
		}
		else
		{
			r = Export.Gta6BlenderExport.ExportDrawable((Rpf9File)rfe.Archive, (long)rfe.Offset, name, folder,
				TexturesByHash.Count > 0 ? TryGetTexturePng : null, TexturesByHash);
		}
		return r.Report();
	}

	public override string GetXmlFormatName(string filename, out int trimlength)
	{
		trimlength = 0;
		return Path.GetExtension(filename).ToLowerInvariant();
	}

	public override string ConvertToText(GameArchiveFileInfo file, byte[] data, out string newfilename)
	{
		newfilename = file?.Name ?? "file.txt";
		return TextUtil.GetUTF8Text(data ?? Array.Empty<byte>());
	}

	public override byte[] ConvertFromText(string text, string filename)
	{
		return Encoding.UTF8.GetBytes(text ?? string.Empty);
	}

	public override T LoadMetaNode<T>(GameArchiveFileInfo file, byte[] data = null)
	{
		return default;
	}

	public override DataBagPack LoadDataBagPack(GameArchiveFileInfo file, byte[] data = null)
	{
		data = EnsureFileData(file, data);
		if (data == null || data.Length < 4)
		{
			return null;
		}
		string xml = Gta6PsoDecoder.DecodeToXml(data);
		if (!string.IsNullOrEmpty(xml))
		{
			return DataBagPack.FromXml(file, xml);
		}
		return null;
	}

	public override TexturePack LoadTexturePackForViewer(GameArchiveFileInfo file, byte[] data = null)
	{
		if (file is Rpf9FileEntry entry && entry.TextureInfo is { } info && entry.Archive is Rpf9File archive)
		{
			Texture LoadSlice(int slice)
			{
				var dds = archive.ExtractEtpfTextureWithMips(entry, slice, compactArrayRead: true);
				if (dds == null) return null;
				var t = DDSIO.GetTexture(dds);
				if (t != null)
				{
					t.Name = Path.GetFileNameWithoutExtension(entry.Name);
					if (t.Sampler.Value == 0) t.Sampler = TextureSampler.AnisotropicWrap;
				}
				return t;
			}
			var first = LoadSlice(0);
			if (first != null)
			{
				var result = new TexturePack(file);
				result.BuildFromTextureList(new List<Texture> { first });
				result.ViewerSliceCount = info.Slices;
				result.LoadViewerSlice = LoadSlice;
				return result;
			}
		}
		return LoadTexturePack(file, data);
	}

	public override TexturePack LoadTexturePack(GameArchiveFileInfo file, byte[] data = null)
	{
		data = EnsureFileData(file, data);
		if (data == null || data.Length < 128)
		{
			return null;
		}
		Texture tex = DDSIO.GetTexture(data);
		if (tex == null)
		{
			return null;
		}
		tex.Name = Path.GetFileNameWithoutExtension(file?.Name ?? "texture");
		if (tex.Sampler.Value == 0)
			tex.Sampler = TextureSampler.AnisotropicWrap;
		var pack = new TexturePack(file);
		pack.BuildFromTextureList(new List<Texture> { tex });
		return pack;
	}

	public override PiecePack LoadPiecePack(GameArchiveFileInfo file, byte[] data = null, bool loadDependencies = false)
	{
		// Clip dictionaries hold no geometry: the Animation Viewer opens them (see Rpf9FileManager.NativeClips).
		if (IsClipDictionary(file))
			return null;
		string pieceName = Path.GetFileNameWithoutExtension(file?.Name ?? "gta6_drawable");
		Gta6DecodedDrawable decoded = null;
		Gta6EmbeddedTexture vehiclePreviewPalette = null;

		byte[] d1ForBounds = null;
		if (file is Rpf9FileEntry rfe && rfe.Archive is Rpf9File rpf && !rpf.IsRds5Container && rfe.TextureInfo == null)
		{
			var (d1, d2) = rpf.LoadResourceSegments((long)rfe.Offset);
			d1ForBounds = d1;
			if (d1.Length > 0 || d2.Length > 0)
			{
				// Dictionaries require decoding each named drawable root, not a physical
				// scan of the container. Restrict the new path to explicit dictionaries
				// and untyped carved resources with multiple valid named roots.
				bool explicitDictionary = file.Name.EndsWith(".ydd", StringComparison.OrdinalIgnoreCase);
				bool carvedResource = file.Name.EndsWith(".rsc.bin", StringComparison.OrdinalIgnoreCase);
				if (explicitDictionary || carvedResource)
				{
					var members = Gta6DrawableDecoder.FindDictionaryMembers(d1);
					if (explicitDictionary || members.Count > 1)
					{
						var dictionaryPack = LoadDrawableDictionary(file, d1, d2, members, loadDependencies);
						if (dictionaryPack != null || explicitDictionary)
							return dictionaryPack;
					}
				}
				decoded = Gta6DrawableDecoder.DecodeDrawable(d1, d2, pieceName);
                // Some indexed dictionary containers are classified as dr. Recover
                // only after a structured drawable decode has fallen back to a scan.
                if (file.Name.EndsWith(".ydr", StringComparison.OrdinalIgnoreCase)
                    && decoded?.LayoutKind == "phys_scan")
                {
                    var members = Gta6DrawableDecoder.FindDictionaryMembers(d1);
                    if (members.Count > 1 && LoadDrawableDictionary(file, d1, d2, members, loadDependencies) is PiecePack dictionaryPack)
                        return dictionaryPack;
                }
				if (decoded != null && loadDependencies)
					vehiclePreviewPalette = Gta6VehicleMaterialPreview.LoadPalette(rpf, (long)rfe.Offset);
			}
		}

		if (decoded == null || decoded.Geometries.Count == 0)
		{
			data = EnsureFileData(file, data);
			if (data != null && data.Length >= 0x100)
				decoded = Gta6DrawableDecoder.DecodePhysicalScan(data, pieceName);
		}

		if (decoded == null || decoded.Geometries.Count == 0)
		{
			// Standalone collision bound (#bn / #ft without drawable meshes)
			var boundOnly = Gta6BoundsDecoder.DecodeBounds(d1ForBounds ?? data);
			if (boundOnly == null)
				return null;
			var boundPiece = new Piece
			{
				Name = pieceName,
				Collider = boundOnly.ToEngineCollider(pieceName),
				BoundingBox = new BoundingBox(boundOnly.BoxMin, boundOnly.BoxMax),
				BoundingSphere = new BoundingSphere(boundOnly.SphereCenter, boundOnly.SphereRadius),
			};
			var bpack = new PiecePack(file)
			{
				Piece = boundPiece,
				Pieces = new Dictionary<JenkHash, Piece> { [new JenkHash(pieceName)] = boundPiece }
			};
			boundPiece.SetFilePack(bpack);
			return bpack;
		}

		Func<ulong, Texture> texResolver = loadDependencies && TexturesByHash.Count > 0 ? TryLoadTextureByHash : null;
		Piece piece = Gta6DrawableDecoder.BuildPiece(decoded, texResolver, TexturesByHash, vehiclePreviewPalette);
		if (piece == null)
			return null;
		if (Environment.GetEnvironmentVariable("VANTA_MATERIAL_RC_TRACE") is {Length: >0} tracePath)
		{
			try
			{
				var rows = piece.AllModels.SelectMany(m => m.Meshes).Select(m =>
					$"{m.Name} stride={m.VertexStride} marker={m.ShaderInputs?.GetUInt32(JenkHash.GenHash("MeshPadding1")):X8} slots={string.Join(",", (m.Textures ?? Array.Empty<Texture>()).Select(t => t?.Name ?? "-"))}");
				System.IO.File.AppendAllText(tracePath, $"LOAD {pieceName} index={TexturesByHash.Count}" + Environment.NewLine + string.Join(Environment.NewLine, rows) + Environment.NewLine);
			}
			catch (System.IO.IOException) { }
		}
		if (d1ForBounds != null)
		{
			var bound = Gta6BoundsDecoder.DecodeBounds(d1ForBounds);
			if (bound != null)
				piece.Collider = bound.ToEngineCollider(pieceName);
		}

		var pack = new PiecePack(file)
		{
			Piece = piece,
			Pieces = new Dictionary<JenkHash, Piece>
			{
				[new JenkHash(pieceName)] = piece
			}
		};
		piece.SetFilePack(pack);
		return pack;
	}

	private PiecePack LoadDrawableDictionary(GameArchiveFileInfo file, byte[] system, byte[] graphics,
		Dictionary<string, int> members, bool loadDependencies)
	{
		var pieces = new Dictionary<JenkHash, Piece>();
		Func<ulong, Texture> resolve = loadDependencies && TexturesByHash.Count > 0 ? TryLoadTextureByHash : null;
		foreach (string member in members.Keys.OrderBy(n => n, StringComparer.Ordinal))
		{
			var decoded = Gta6DrawableDecoder.DecodeDrawable(system, graphics, member, member, members);
			if (decoded?.Geometries.Count > 0 && Gta6DrawableDecoder.BuildPiece(decoded, resolve, TexturesByHash) is Piece piece)
			{
				JenkHash key = new JenkHash(member);
				// The pack key is 32-bit; retain colliding pieces rather than silently overwrite.
				while (pieces.ContainsKey(key))
					key = new JenkHash(unchecked((uint)key + 1));
				pieces.Add(key, piece);
			}
		}
		if (pieces.Count == 0)
			return null;
		var pack = new PiecePack(file) { Piece = pieces.Values.First(), Pieces = pieces, NamedDrawableDictionary = true };
		foreach (var piece in pieces.Values)
			piece.SetFilePack(pack);
		return pack;
	}

	public override string ConvertToXml(GameArchiveFileInfo file, byte[] data, out string newfilename, out object infoObject, string folder = "")
	{
		infoObject = null;
		newfilename = file.Name + ".xml";
		data = EnsureFileData(file, data);
		if (Gta6PsoDecoder.IsPso(data))
		{
			var doc = Gta6PsoDecoder.ParsePso(data);
			if (doc != null)
			{
				infoObject = doc;
				return Gta6PsoDecoder.ToXml(doc);
			}
		}
		// RBF0 binary XML (GTA VI's 64-bit variant included), read-only
		if (Integration.Meta.RbfFile.IsRbf(data))
		{
			return Integration.Meta.RbfFile.ToXml(data);
		}
		DataBagPack pack = LoadDataBagPack(file, data);
		if (pack?.Bag != null)
		{
			infoObject = pack;
			return pack.Bag.ToXml();
		}
		return TextUtil.GetUTF8Text(data ?? Array.Empty<byte>());
	}

	public override byte[] ConvertFromXml(string xml, string filename, string folder = "")
	{
		return Encoding.UTF8.GetBytes(xml ?? "");
	}
}
