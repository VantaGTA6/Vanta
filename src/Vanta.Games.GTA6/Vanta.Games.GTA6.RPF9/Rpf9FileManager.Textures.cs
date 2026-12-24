#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;

namespace Vanta.Games.GTA6.RPF9;

/// <summary>Texture dictionaries for the Explorer's texture panel: every archive that holds ETPF textures, a model's textures, search, DDS export.</summary>
public partial class Rpf9FileManager : ITextureLibrary
{
	public string? TexturesUnavailableReason =>
		AllArchives == null || AllArchives.Count == 0 ? "game archives are still loading; try again when the Explorer has finished"
		: TexturesByHash.Count == 0 ? "no texture archive is loaded (textures.rpf or .ttpf files)" : null;

	static IEnumerable<Rpf9FileEntry> TextureEntries(GameArchive archive) =>
		(archive.AllEntries ?? new List<GameArchiveEntry>()).OfType<Rpf9FileEntry>().Where(e => e.TextureInfo != null);

	public IReadOnlyList<TextureSourceItem> TextureSources()
	{
		var list = new List<TextureSourceItem>();
		foreach (var archive in (AllArchives ?? new List<GameArchive>()).OfType<Rpf9File>())
		{
			int n = TextureEntries(archive).Count();
			if (n > 0) list.Add(new TextureSourceItem(SourceName(archive), "archive", n, archive));
		}
		return list.OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase).ToList();
	}

	static string SourceName(GameArchive archive)
	{
		string p = archive.Path ?? archive.Name ?? "?";
		int i = p.IndexOf(".rpf", StringComparison.OrdinalIgnoreCase);
		// Keep the path below the root archive, which tells the .ttpf files apart (ttdb/maps/..., weapons/...).
		return i >= 0 && i + 5 < p.Length ? p[(i + 5)..].Replace('\\', '/') : Path.GetFileName(p);
	}

	public TextureSourceItem? TextureSourceOf(GameArchiveFileInfo file)
	{
		if (file is Rpf9FileEntry { TextureInfo: not null } tex && tex.Archive is Rpf9File own)
			return new TextureSourceItem(SourceName(own), "archive", TextureEntries(own).Count(), own);
		if (file?.Path is string path)
		{
			var archive = (AllArchives ?? new List<GameArchive>()).OfType<Rpf9File>()
				.FirstOrDefault(a => string.Equals(a.Path, path, StringComparison.OrdinalIgnoreCase));
			if (archive != null && TextureEntries(archive).Any())
				return new TextureSourceItem(SourceName(archive), "archive", TextureEntries(archive).Count(), archive);
		}
		if (file != null && CanInspectMaterials(file))
		{
			var hashes = ModelTextureHashes((Rpf9FileEntry)file);
			var entries = hashes.Select(h => TexturesByHash.TryGetValue(h, out var e) ? e : null).Where(e => e != null).Distinct().ToList();
			return new TextureSourceItem(Path.GetFileName(file.Name), "model", entries.Count, entries);
		}
		return null;
	}

	List<ulong> ModelTextureHashes(Rpf9FileEntry entry)
	{
		var result = new List<ulong>();
		if (entry.Archive is not Rpf9File rpf) return result;
		var (sys, gfx) = rpf.LoadResourceSegments((long)entry.Offset);
		if (sys.Length == 0) return result;
		void Add(Gta6DecodedDrawable? d)
		{
			if (d == null) return;
			foreach (var h in d.ShaderSamplers.Values.SelectMany(x => x.Values))
				if (h != 0 && !result.Contains(h)) result.Add(h);
		}
		var members = entry.Name.EndsWith(".ydd", StringComparison.OrdinalIgnoreCase) ? Gta6DrawableDecoder.FindDictionaryMembers(sys) : null;
		if (members != null && members.Count > 0)
		{
			foreach (var m in members)
				try { Add(Gta6DrawableDecoder.DecodeDrawable(sys, gfx, m.Key, m.Key, members)); } catch { }
		}
		else
			Add(Gta6DrawableDecoder.DecodeDrawable(sys, gfx, Path.GetFileNameWithoutExtension(entry.Name)));
		return result;
	}

	public IReadOnlyList<TextureListItem> Textures(TextureSourceItem source)
	{
		IEnumerable<Rpf9FileEntry> entries = source.Handle switch
		{
			Rpf9File archive => TextureEntries(archive),
			IEnumerable<Rpf9FileEntry?> list => list.OfType<Rpf9FileEntry>(),
			_ => Enumerable.Empty<Rpf9FileEntry>(),
		};
		return entries.Select(e => Item(e, source.Name)).ToList();
	}

	public IReadOnlyList<TextureListItem> SearchTextures(string text, int limit)
	{
		text = (text ?? "").Trim();
		if (text.Length == 0) return Array.Empty<TextureListItem>();
		string hex = text.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? text[2..] : text;
		bool isHash = hex.Length is >= 8 and <= 16 && ulong.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out _);
		ulong hash = isHash ? ulong.Parse(hex, System.Globalization.NumberStyles.HexNumber) : 0;
		var found = new List<TextureListItem>();
		var seen = new HashSet<Rpf9FileEntry>();
		if (isHash && TexturesByHash.TryGetValue(hash, out var byHash) && seen.Add(byHash))
			found.Add(Item(byHash, byHash.Archive is GameArchive a ? SourceName(a) : ""));
		foreach (var archive in (AllArchives ?? new List<GameArchive>()).OfType<Rpf9File>())
		{
			if (found.Count >= limit) break;
			string src = SourceName(archive);
			foreach (var e in TextureEntries(archive))
			{
				if (found.Count >= limit) break;
				if ((e.Name?.Contains(text, StringComparison.OrdinalIgnoreCase) == true
					|| $"{e.TextureInfo.Hash64:x16}".Contains(hex, StringComparison.OrdinalIgnoreCase)) && seen.Add(e))
					found.Add(Item(e, src));
			}
		}
		return found;
	}

	public TextureListItem? DescribeTexture(GameArchiveFileInfo file) => file is Rpf9FileEntry { TextureInfo: not null } entry ? Item(entry, "") : null;

	static TextureListItem Item(Rpf9FileEntry e, string source)
	{
		var t = e.TextureInfo;
		return new TextureListItem(Path.GetFileNameWithoutExtension(e.Name ?? ""), t.Hash64, t.Width, t.Height,
			Math.Max(t.MipCount, t.EffectiveMipCount), Math.Max(1, t.Slices), DxgiName(t.DxgiFormat), source, e);
	}

	public Texture? LoadTexture(TextureListItem item, int slice = 0)
	{
		var dds = ExportDds(item, slice);
		if (dds == null || !TexturePng.IsDds(dds)) return null;
		try
		{
			var tex = DDSIO.GetTexture(dds);
			if (tex != null)
			{
				tex.Name = item.Name;
				if (tex.Sampler.Value == 0) tex.Sampler = TextureSampler.AnisotropicWrap;
			}
			return tex;
		}
		catch
		{
			return null;
		}
	}

	public byte[]? ExportDds(TextureListItem item, int slice = 0)
	{
		if (item.Handle is not Rpf9FileEntry e) return null;
		if (slice == 0 && Replacements.Read(item.Hash) is { } own) return own;
		try
		{
			return e.Archive is Rpf9File rpf ? rpf.ExtractEtpfTextureWithMips(e, slice) : e.Archive?.ExtractFile(e);
		}
		catch
		{
			return null;
		}
	}

	/// <summary>The user's own versions of textures, shown in place of the originals.</summary>
	public TextureReplacements Replacements { get; init; } = new();

	public string ReplacementFolder => Replacements.Folder;

	public bool IsReplaced(TextureListItem item) => Replacements.FileOf(item.Hash) != null;

	public string? WhyNotReplaceable(TextureListItem item) =>
		item.Handle is not Rpf9FileEntry { TextureInfo: { } t } ? "not a game texture"
		: item.Slices > 1 ? "it has several slices"
		: !Gta6TextureEncoder.CanEncode(t.DxgiFormat) ? $"a picture cannot be turned into {item.Format}" : null;

	public string ReplaceTexture(TextureListItem item, byte[] picture)
	{
		if (WhyNotReplaceable(item) is { } why) throw new NotSupportedException($"{item.Name} cannot be replaced: {why}.");
		byte[] rgba;
		int w, h;
		if (TexturePng.IsDds(picture))
		{
			var tex = DDSIO.GetTexture(picture) ?? throw new InvalidDataException("the DDS could not be read");
			(w, h) = (tex.Width, tex.Height);
			rgba = DDSIO.GetPixels(tex, 0, 0);
			for (int i = 0; i + 3 < rgba.Length; i += 4) (rgba[i], rgba[i + 2]) = (rgba[i + 2], rgba[i]);
		}
		else
		{
			var tex = Texture.CreateFromImageFile(item.Name, picture);
			(w, h, rgba) = (tex.Width, tex.Height, tex.Data);
		}
		var info = ((Rpf9FileEntry)item.Handle).TextureInfo;
		int mips = Replacements.FileOf(item.Hash) == null && LoadTexture(item) is { } was ? Math.Max(1, (int)was.MipLevels) : Math.Max(1, item.Mips);
		return Replacements.Set(item.Hash, item.FileStem, Gta6TextureEncoder.Encode(rgba, w, h, info.Width, info.Height, mips, info.DxgiFormat));
	}

	public bool UndoReplacement(TextureListItem item) => Replacements.Remove(item.Hash);

	/// <summary>DXGI format name of an ETPF descriptor (bits 3..9 of d1), sRGB and SNORM kept.</summary>
	public static string DxgiName(uint dxgi) => dxgi switch
	{
		2 => "RGBA32F",
		10 => "RGBA16F",
		11 => "RGBA16",
		24 => "RGB10A2",
		26 => "R11G11B10F",
		28 => "RGBA8",
		29 => "RGBA8 sRGB",
		31 => "RGBA8 SNORM",
		34 => "RG16F",
		35 => "RG16",
		41 => "R32F",
		49 => "RG8",
		51 => "RG8 SNORM",
		54 => "R16F",
		56 => "R16",
		61 => "R8",
		63 => "R8 SNORM",
		65 => "A8",
		70 or 71 => "BC1",
		72 => "BC1 sRGB",
		73 or 74 => "BC2",
		75 => "BC2 sRGB",
		76 or 77 => "BC3",
		78 => "BC3 sRGB",
		79 or 80 => "BC4",
		81 => "BC4 SNORM",
		82 or 83 => "BC5",
		84 => "BC5 SNORM",
		87 => "BGRA8",
		91 => "BGRA8 sRGB",
		94 or 95 => "BC6H UF16",
		96 => "BC6H SF16",
		97 or 98 => "BC7",
		99 => "BC7 sRGB",
		_ => $"DXGI {dxgi}",
	};
}
