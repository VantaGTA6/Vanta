using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6.Integration.Ped;

/// <summary>
/// Full characters (outfits, tints, layered materials, strand hair, head deltas). Needs the archive indices of
/// packs.rpf and data.rpf and the ped tables built from them (see <see cref="Index.IndexBuilder"/>), found with
/// <see cref="IndexFile"/>: <see cref="IndexDir"/> when set, else Vanta's index folder, else an imported one; and the
/// game in <see cref="GameDir"/> (GTA6_GAME_DIR). Without them the <c>Look*</c> methods throw; <see cref="Register"/> does not.
/// </summary>
public sealed class PedIntegration : IGta6Integration
{
    public string Name => "Ped";

    public string? GameDir { get; set; } = Environment.GetEnvironmentVariable("GTA6_GAME_DIR");
    public string? DumpsDir { get; set; } = Environment.GetEnvironmentVariable("SIXNG_DUMPS");
    /// <summary>Optional folder that wins over the normal index search (tests use it).</summary>
    public string? IndexDir { get; set; }

    public static PedIntegration? Instance { get; private set; }

    PedModelTable? _models;
    TexUsers? _tu;
    (HashSet<string> Drawables, List<string> RageObj)? _names;
    MatLib? _lib;
    AssetDrawables? _assets;

    public void Register(Rpf9FileManager manager)
    {
        Instance = this;
    }

    /// <summary>An index file: in <see cref="IndexDir"/> when set and present, else the first search folder that has it; null if none.</summary>
    public string? IndexFile(string f)
    {
        if (!string.IsNullOrEmpty(IndexDir) && File.Exists(Path.Combine(IndexDir, f))) return Path.Combine(IndexDir, f);
        return Index.IndexStore.Find(f, DumpsDir);
    }

    string Idx(string f) => IndexFile(f) ?? throw new FileNotFoundException(
        $"{f} is not in the archive index: build it in the setup (Build index) or start Vanta with --setup.");

    string Game(string f) => Path.Combine(GameDir ?? throw new InvalidOperationException("GameDir (GTA6_GAME_DIR) nao definido"), f);

    /// <summary>The layered-material libraries of data.rpf (clothing and weapons), read once.</summary>
    public MatLib Materials
    {
        get { lock (_matLock) return _lib ??= MatLib.LoadFromData(Game("data.rpf"), Idx("data.json")); }
    }
    readonly object _matLock = new();
    bool _weaponsRead;

    /// <summary><see cref="Materials"/> with the presets of the weapon models (packs.rpf, read once).</summary>
    public MatLib WeaponMaterials()
    {
        lock (_matLock)
        {
            var lib = Materials;
            if (!_weaponsRead && IndexFile("packs.json") is { } ix) lib.AddWeapons(Game("packs.rpf"), ix);
            _weaponsRead = true;
            return lib;
        }
    }

    /// <summary>A ped tint palette by name hash (read once from textures.rpf), or null.</summary>
    public Palette? TintPalette(uint name)
    {
        lock (_matLock)
            _palettes ??= IndexFile("textures.json") is { } ix && GameDir is not null ? PedTint.LoadPalettes(Game("textures.rpf"), ix) : new();
        return _palettes.GetValueOrDefault(name);
    }
    Dictionary<uint, Palette>? _palettes;

    /// <summary>Carrega um groom (cabelo, barba, sobrancelha, cilios) do packs.rpf pelo offset do recurso.</summary>
    public Groom LoadGroom(long offset)
    {
        var r = PedResource.Load(Game("packs.rpf"), offset);
        return Groom.Parse(r.Sys, r.Gfx);
    }

    /// <summary>Os outfits de um modelo da lista do jogo (<c>player_story000_00</c>, <c>cs_ali</c>), com tints e cores de preset.</summary>
    public Look LoadLook(string model)
    {
        _models ??= PedModelTable.Load(Idx("ped_models.json"));
        model = model.ToLowerInvariant();
        _names ??= PedLook.LoadPackNames(Idx("packs.json"));
        // without the texture users an item is found only by its name tags and asset GUID (no texture match, no texture remap)
        if (_tu is null && IndexFile("texture_users.jsonl.gz") is { } tu) _tu = TexUsers.Load(tu);
        _ = Materials;
        if (_assets is null && IndexFile("asset_drawables.json") is { } ad) _assets = AssetDrawables.Load(ad);
        if (_models.ByModel.TryGetValue(NameHash.Joaat(model), out var listed)) return LookOf(model, listed);

        // Listed under another model: the outfits that wear this character's own head.
        var drawables = _names.Value.Drawables;
        var own = drawables.Where(n => n.StartsWith(model + "_", StringComparison.Ordinal) && PedCatalog.ModelOf(n) == model).ToHashSet();
        Look? look = null;
        foreach (var row in PedLinks.RowsByHead(_models, own))
        {
            Look other;
            try { other = LookOf(model, row); } catch (InvalidOperationException) { continue; }
            other.Outfits.RemoveAll(o => !o.Parts.Any(p => p.Slot == "head" && own.Contains(p.Drawable)) || look?.Outfits.Any(x => x.Id == o.Id) == true);
            if (other.Outfits.Count == 0) continue;
            if (look is null) look = other; else look.Outfits.AddRange(other.Outfits);
        }
        if (look is not null) return PedLook.DressedFirst(look);

        if (PedLinks.SamePerson(_models, model) is { } person)
        {
            look = LookOf(model, person.Row);
            var (head, was) = PedLinks.WearOwnHead(look, own);
            look.Note = $"{model} is not in the outfit list. The outfits of the model named after \"{person.Name}\" ({was}) are shown"
                + (head is null ? ", head included." : " with this character's own head.") + (look.Note is null ? "" : " " + look.Note);
            return look;
        }
        return PedLinks.OwnLook(model, own, drawables.Contains)
            ?? throw new KeyNotFoundException($"the game files list no outfit and no head for {model}, so it cannot be assembled");
    }

    /// <summary>The outfits of one row of the outfit list, for <paramref name="model"/>.</summary>
    Look LookOf(string model, PedModelRow row)
    {
        var res = PedResource.Load(Game("packs.rpf"), (long)row.Resource);
        var meta = Meta7a.Parse(res) ?? throw new InvalidDataException("recurso do guarda-roupa nao e meta7a");
        var vars = Wardrobe.Variations(meta, Wardrobe.Prefixes(_names!.Value.RageObj), _tu, "packs.rpf");
        return PedLook.Build(model, row.Resource, row.Outfits, vars, _names.Value.Drawables, _lib, _assets);
    }
}
