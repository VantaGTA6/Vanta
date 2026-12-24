#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.Integration.Index;
using Vanta.Games.GTA6.Integration.Interiors;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.Integration.Ped;

namespace Vanta.Games.GTA6.RPF9;

/// <summary>Interiors (MLO) for the Explorer's interior viewer: rooms, portals, entity sets, read natively from map meta files.</summary>
public partial class Rpf9FileManager : IInteriorProvider
{
	Dictionary<uint, Rpf9FileEntry>? _modelsByName;
	Dictionary<ulong, Rpf9FileEntry>? _modelsById;
	Dictionary<uint, (string Name, string Id)>? _indexModels;
	readonly object _interiorLock = new();

	public string? InteriorsUnavailableReason =>
		AllArchives == null || AllArchives.Count == 0 ? "game archives are still loading; try again when the Explorer has finished" : null;

	public IReadOnlyList<InteriorListItem> InteriorsIn(GameArchiveFileInfo file)
	{
		if (file is not Rpf9FileEntry { TextureInfo: null } entry || entry.Archive is not Rpf9File rpf || rpf.IsRds5Container)
			return Array.Empty<InteriorListItem>();
		return Read(rpf, (long)entry.Offset, $"{Path.GetFileName(rpf.Path)}@{entry.Offset:x}");
	}

	public IReadOnlyList<InteriorListItem> InteriorsAt(string location)
	{
		var (archive, offset) = ParseLocation(location);
		var rpf = (AllArchives ?? new List<GameArchive>()).OfType<Rpf9File>()
			.FirstOrDefault(a => string.Equals(Path.GetFileName(a.Path), archive, StringComparison.OrdinalIgnoreCase))
			?? throw new ArgumentException($"{archive} is not loaded.");
		return Read(rpf, offset, $"{Path.GetFileName(rpf.Path)}@{offset:x}");
	}

	public IReadOnlyList<(string Name, string Where, string Location)> KnownInteriors()
	{
		string? path = IndexStore.SearchDirs(GTA6Game.DumpsFolder).Select(d => Path.Combine(d, "map", "placements", "levels", "interiors.jsonl")).FirstOrDefault(File.Exists);
		var list = new List<(string Name, string Where, string Location)>();
		var unnamed = new HashSet<string>();
		if (path == null) return list;
		var seen = new HashSet<string>();
		foreach (string line in File.ReadLines(path))
		{
			using var doc = System.Text.Json.JsonDocument.Parse(line);
			var r = doc.RootElement;
			if (!r.TryGetProperty("interior_file", out var file) || r.GetProperty("archetype").GetString() is not { } hash || !seen.Add(hash)) continue;
			var p = r.GetProperty("position");
			string name = uint.TryParse(hash, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint h) ? Meta7a.LookupName(h) ?? hash : hash;
			if (name == hash) unnamed.Add(name);
			list.Add((name, $"{p[0].GetDouble():0}, {p[1].GetDouble():0}, {p[2].GetDouble():0}", file.GetString()!));
		}
		// The ones without a known name show their hash: after the named ones.
		return list.OrderBy(i => unnamed.Contains(i.Name)).ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ToList();
	}

	/// <summary>"levels.rpf@1e1c8f010" → ("levels.rpf", 0x1e1c8f010).</summary>
	public static (string Archive, long Offset) ParseLocation(string location)
	{
		var parts = (location ?? "").Trim().Split('@');
		if (parts.Length != 2 || !long.TryParse(parts[1].StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? parts[1][2..] : parts[1],
				NumberStyles.HexNumber, CultureInfo.InvariantCulture, out long off))
			throw new ArgumentException("Write the location as archive.rpf@hexoffset, for example levels.rpf@1e1c8f010.");
		return (parts[0].Trim(), off);
	}

	static IReadOnlyList<InteriorListItem> Read(Rpf9File rpf, long offset, string location)
	{
		var (sys, gfx) = rpf.LoadResourceSegments(offset);
		if (sys.Length == 0) return Array.Empty<InteriorListItem>();
		var meta = Meta7a.Parse(new PedResource { Sys = sys, Gfx = gfx });
		if (meta == null || !MloDecoder.HasMlo(meta)) return Array.Empty<InteriorListItem>();
		return MloDecoder.Decode(meta).Select(m => new InteriorListItem(m.Name, location, m.Rooms.Count, m.Portals.Count, m.EntitySets.Count, m.Entities.Count, m)).ToList();
	}

	public InteriorSession OpenInterior(InteriorListItem item) =>
		new Gta6InteriorSession((MloArchetype)item.Handle, ResolveInteriorModel, TryLoadTextureByHash, TexturesByHash);

	/// <summary>
	/// The drawable of an entity's model: by the archive entry's file id, else by joaat of the model name, first in
	/// Vanta's own index of levels.rpf (which also names the members of drawable dictionaries), then in the loaded trees.
	/// </summary>
	Gta6DecodedDrawable? ResolveInteriorModel(uint archetype, ulong assetId)
	{
		lock (_interiorLock)
		{
			if (_modelsByName == null)
			{
				_modelsByName = new();
				_modelsById = new();
				foreach (var a in (AllArchives ?? new List<GameArchive>()).OfType<Rpf9File>().Where(a => !a.IsRds5Container))
					foreach (var e in (a.AllEntries ?? new List<GameArchiveEntry>()).OfType<Rpf9FileEntry>())
					{
						string n = e.Name ?? "";
						if (!(n.EndsWith(".ydr", StringComparison.OrdinalIgnoreCase) || n.EndsWith(".yft", StringComparison.OrdinalIgnoreCase))) continue;
						_modelsByName.TryAdd(NameHash.Joaat(n[..^4]), e);
						if (e.FileId64 != 0) _modelsById.TryAdd(e.FileId64, e);
					}
				_indexModels = ReadIndexModels();
			}
		}
		Rpf9FileEntry? hit = null;
		if (assetId != 0) _modelsById!.TryGetValue(assetId, out hit);
		if (hit == null && _indexModels!.TryGetValue(archetype, out var known) && DecodeModel(known.Name, known.Id) is { } indexed) return indexed;
		if (hit == null) _modelsByName!.TryGetValue(archetype, out hit);
		if (hit?.Archive is not Rpf9File rpf) return null;
		var (d1, d2) = rpf.LoadResourceSegments((long)hit.Offset);
		return d1.Length == 0 ? null : Gta6DrawableDecoder.DecodeDrawable(d1, d2, Path.GetFileNameWithoutExtension(hit.Name));
	}

	/// <summary>joaat(model name) to the models of levels.rpf in the archive index; empty when the index is not built.</summary>
	static Dictionary<uint, (string Name, string Id)> ReadIndexModels()
	{
		const string levels = Integration.Map.Build.MapDataStep.ArchiveId;
		try
		{
			// Loaded directly, not through ArchiveIndexes: only the names are kept, not the half million entries.
			if (IndexStore.Find(IndexStore.Stem(levels) + ".json") is { } path)
				return Integration.Map.Build.MapDataStep.ModelNames(ArchiveIndex.Load(path));
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException) { }
		return new();
	}

	/// <summary>Decodes a model by its id ("levels.rpf@offset" or "levels.rpf@offset#member"); null when its archive is not loaded.</summary>
	Gta6DecodedDrawable? DecodeModel(string name, string id)
	{
		if (!GTA6MapFileCache.TryParseModelId(id, out string archive, out long offset, out string member)) return null;
		var rpf = (AllArchives ?? new List<GameArchive>()).OfType<Rpf9File>()
			.FirstOrDefault(a => string.Equals(Path.GetFileName(a.Path), archive, StringComparison.OrdinalIgnoreCase));
		if (rpf == null) return null;
		var (d1, d2) = rpf.LoadResourceSegments(offset);
		if (d1.Length == 0) return null;
		return string.IsNullOrEmpty(member)
			? Gta6DrawableDecoder.DecodeDrawable(d1, d2, name)
			: Gta6DrawableDecoder.DecodeDrawable(d1, d2, name, member, Gta6DrawableDecoder.FindDictionaryMembers(d1));
	}
}

/// <summary>An interior opened in the viewer: rooms and entity sets toggled, guides, entity models where the archives name them.</summary>
public sealed class Gta6InteriorSession : InteriorSession
{
	readonly MloArchetype _mlo;
	readonly Func<uint, ulong, Gta6DecodedDrawable?> _resolve;
	readonly Func<ulong, Texture>? _textures;
	readonly IReadOnlyDictionary<ulong, Rpf9FileEntry>? _byHash;
	readonly Dictionary<(uint, ulong), Gta6DecodedDrawable?> _models = new();

	public MloArchetype Mlo => _mlo;

	public Gta6InteriorSession(MloArchetype mlo, Func<uint, ulong, Gta6DecodedDrawable?> resolve, Func<ulong, Texture>? textures = null,
		IReadOnlyDictionary<ulong, Rpf9FileEntry>? byHash = null)
	{
		_mlo = mlo;
		_resolve = resolve;
		_textures = textures;
		_byHash = byHash;
		Name = mlo.Name;
		var counts = InteriorScene.RoomCounts(mlo);
		Rooms = mlo.Rooms.Select(r =>
		{
			var (b, s) = counts.GetValueOrDefault(r.Index);
			var size = r.BoundsMax - r.BoundsMin;
			string info = r.IsLimbo ? "outside the interior" : $"{size.X:0.#} x {size.Y:0.#} x {size.Z:0.#} m, floor {r.FloorId}, {r.PortalCount} portals"
				+ (r.Timecycle != 0 ? $", timecycle {Meta7a.LookupName(r.Timecycle) ?? r.Timecycle.ToString("x8")}" : "");
			return new InteriorRoomView(r.Index, r.Name, b, s, info);
		}).ToList();
		EntitySets = mlo.EntitySets.Select(s => new InteriorEntitySetView(s.Index, s.Name, s.Entities.Length,
			string.Join(", ", s.Entities.Select(i => mlo.Entities[i].Room).Where(r => r >= 0 && r < mlo.Rooms.Count).Distinct().Select(r => mlo.Rooms[r].Name)))).ToList();
		Portals = mlo.Portals.Select(p => new InteriorPortalView(p.Index, p.RoomFrom, p.RoomTo,
			p.IsMirror ? "mirror" : p.LeadsOutside ? "to outside" : "between rooms", p.Entities.Length)).ToList();
		foreach (var r in mlo.Rooms) VisibleRooms.Add(r.Index);
	}

	public InteriorView View() => new()
	{
		Rooms = VisibleRooms.Count == _mlo.Rooms.Count ? null : new HashSet<int>(VisibleRooms),
		EntitySets = new HashSet<int>(VisibleEntitySets),
		RoomBoxes = ShowRoomBoxes,
		Portals = ShowPortals,
		Markers = ShowMarkers,
		Models = ShowModels,
	};

	public override (PiecePack Pack, string Report) Build()
	{
		var view = View();
		var (drawable, placed, missing, missingList) = InteriorScene.MergeModels(_mlo, view, Cached);
		var guides = InteriorScene.Guides(_mlo, view, missingList);
		Piece? piece = drawable != null ? Gta6DrawableDecoder.BuildPiece(drawable, _textures, _byHash) : null;
		if (piece == null && guides.Length == 0)
			throw new InvalidDataException("Nothing to show: no room or entity set is on.");
		if (piece == null)
			piece = new Piece(_mlo.Name, 10000f, guides);
		else if (guides.Length > 0)
		{
			var lod = piece.Lods[0];
			lod.Models = lod.Models.Append(new Model(guides) { Name = "interior guides" }).ToArray();
		}
		piece.Name = _mlo.Name;
		piece.UpdateAllModels();
		piece.UpdateBounds();
		var pack = new PiecePack { Piece = piece, Pieces = new() { [new JenkHash(piece.Name)] = piece } };
		piece.SetFilePack(pack);

		var sb = new StringBuilder();
		sb.AppendLine($"{_mlo.Name}: {_mlo.Rooms.Count} rooms, {_mlo.Portals.Count} portals, {_mlo.EntitySets.Count} entity sets, {_mlo.Entities.Count} entities ({_mlo.BaseEntityCount} base)");
		int shown = _mlo.Entities.Count(e => e.FileIndex >= 0 && InteriorScene.Shown(_mlo, e, view));
		sb.AppendLine($"shown: {shown} entities in {VisibleRooms.Count} rooms and {VisibleEntitySets.Count} entity sets; {placed} models placed, {missing} as markers");
		if (missing > 0 && placed == 0 && ShowModels)
			sb.AppendLine("No entity model was found by name in the loaded archives: the entities are drawn as markers coloured by room.");
		sb.AppendLine("colours: each room has its own colour (boxes, markers); portals: green between rooms, orange to the outside, blue mirrors.");
		return (pack, sb.ToString());
	}

	Gta6DecodedDrawable? Cached(uint archetype, ulong asset)
	{
		if (_models.TryGetValue((archetype, asset), out var d)) return d;
		try { d = _resolve(archetype, asset); } catch { d = null; }
		_models[(archetype, asset)] = d;
		return d;
	}
}
