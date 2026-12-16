using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6.Integration.Ped;

/// <summary>
/// Feature 04: personagem completo (outfits, tints, materiais em camadas, cabelo em fios, deltas de cabeca).
/// Precisa dos indices do SixNG (`sixng index packs data textures`, `texture-users`, `materials`) em <see cref="IndexDir"/>
/// (padrao: variavel SIXNG_INDEX, senao `&lt;SIXNG_DUMPS&gt;\..\..\tools\SixNG\work\index`) e do jogo em <see cref="GameDir"/>
/// (variavel GTA6_GAME_DIR). Sem eles os metodos <c>Look*</c> lancam; <see cref="Register"/> nao falha.
/// </summary>
public sealed class PedIntegration : IGta6Integration
{
    public string Name => "Ped";

    public string? GameDir { get; set; } = Environment.GetEnvironmentVariable("GTA6_GAME_DIR");
    public string? DumpsDir { get; set; } = Environment.GetEnvironmentVariable("SIXNG_DUMPS");
    public string? IndexDir { get; set; } = Environment.GetEnvironmentVariable("SIXNG_INDEX");

    public static PedIntegration? Instance { get; private set; }

    Dictionary<uint, PedModelRow>? _models;
    TexUsers? _tu;
    (HashSet<string> Drawables, List<string> RageObj)? _names;
    MatLib? _lib;
    AssetDrawables? _assets;

    public void Register(Rpf9FileManager manager)
    {
        if (string.IsNullOrEmpty(IndexDir) && !string.IsNullOrEmpty(DumpsDir))
            IndexDir = Path.GetFullPath(Path.Combine(DumpsDir, "..", "..", "tools", "SixNG", "work", "index"));
        Instance = this;
    }

    string Idx(string f)
    {
        if (string.IsNullOrEmpty(IndexDir)) throw new InvalidOperationException("IndexDir (SIXNG_INDEX) nao definido");
        var p = Path.Combine(IndexDir, f);
        return File.Exists(p) ? p : throw new FileNotFoundException($"indice do SixNG ausente: {p}");
    }

    string Game(string f) => Path.Combine(GameDir ?? throw new InvalidOperationException("GameDir (GTA6_GAME_DIR) nao definido"), f);

    /// <summary>Carrega um groom (cabelo, barba, sobrancelha, cilios) do packs.rpf pelo offset do recurso.</summary>
    public Groom LoadGroom(long offset)
    {
        var r = PedResource.Load(Game("packs.rpf"), offset);
        return Groom.Parse(r.Sys, r.Gfx);
    }

    /// <summary>Os outfits de um modelo da lista do jogo (<c>player_story000_00</c>, <c>cs_ali</c>), com tints e cores de preset.</summary>
    public Look LoadLook(string model)
    {
        _models ??= PedLook.LoadModels(Idx("ped_models.json"));
        if (!_models.TryGetValue(NameHash.Joaat(model.ToLowerInvariant()), out var row))
            throw new KeyNotFoundException($"{model} nao esta na lista de outfits (ped_models.json)");
        _names ??= PedLook.LoadPackNames(Idx("packs.json"));
        _tu ??= TexUsers.Load(Idx("texture_users.jsonl.gz"));
        _lib ??= MatLib.LoadFromData(Game("data.rpf"), Idx("data.json"));
        if (_assets is null && File.Exists(Path.Combine(IndexDir!, "asset_drawables.json"))) _assets = AssetDrawables.Load(Idx("asset_drawables.json"));
        var res = PedResource.Load(Game("packs.rpf"), (long)row.Resource);
        var meta = Meta7a.Parse(res) ?? throw new InvalidDataException("recurso do guarda-roupa nao e meta7a");
        var vars = Wardrobe.Variations(meta, Wardrobe.Prefixes(_names.Value.RageObj), _tu, "packs.rpf");
        return PedLook.Build(model.ToLowerInvariant(), row.Resource, row.Outfits, vars, _names.Value.Drawables, _lib, _assets);
    }
}
