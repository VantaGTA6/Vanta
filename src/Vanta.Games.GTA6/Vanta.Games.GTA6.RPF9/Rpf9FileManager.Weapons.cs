#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Weapons;

namespace Vanta.Games.GTA6.RPF9;

/// <summary>Weapon list, assembly and export for the Explorer's weapon panel.</summary>
public partial class Rpf9FileManager : IWeaponProvider
{
    WeaponLoader? _weaponLoader;
    string? _weaponWhy;
    readonly object _weaponLock = new();

    WeaponLoader? WpnLoader()
    {
        lock (_weaponLock)
        {
            if (_weaponLoader != null) return _weaponLoader;
            if (AllArchives == null || AllArchives.Count == 0)
            { _weaponWhy = "game archives are still loading; try again when the Explorer has finished"; return null; }
            _weaponLoader = WeaponLoader.TryCreate(AllArchives.OfType<Rpf9File>(), out var why,
                TexturesByHash.Count > 0 ? TryLoadTextureByHash : null, TexturesByHash.Count > 0 ? TryGetTexturePng : null, TexturesByHash);
            _weaponWhy = _weaponLoader == null ? why : null;
            return _weaponLoader;
        }
    }

    public string? WeaponsUnavailableReason => WpnLoader() == null ? _weaponWhy : null;

    public IReadOnlyList<WeaponListItem> ListWeapons() =>
        WpnLoader()?.Weapons().Select(w => new WeaponListItem(w.Model, WeaponCatalog.ClassLabel(w.Class), w.Parts.Count, w.Lods)).ToList()
        ?? (IReadOnlyList<WeaponListItem>)Array.Empty<WeaponListItem>();

    public WeaponSession OpenWeapon(string model) =>
        new Gta6WeaponSession(WpnLoader() ?? throw new InvalidOperationException(_weaponWhy), model);
}

/// <summary>A weapon open in the weapon panel: its sockets, the part chosen for each, build and export.</summary>
public sealed class Gta6WeaponSession : WeaponSession
{
    readonly WeaponLoader _loader;
    readonly WeaponCatalog.Weapon _weapon;
    readonly List<string> _own, _shared;
    readonly Dictionary<string, string> _chosen = new(StringComparer.OrdinalIgnoreCase);
    List<WeaponSocketView> _sockets = new();

    public Gta6WeaponSession(WeaponLoader loader, string model)
    {
        _loader = loader;
        _weapon = loader.Weapons().FirstOrDefault(w => string.Equals(w.Model, model, StringComparison.OrdinalIgnoreCase))
            ?? new WeaponCatalog.Weapon(model, WeaponCatalog.ClassOf(model), new List<string>(), 1);
        _own = _weapon.Parts;
        _shared = loader.Attachments(_weapon.Class);
    }

    public override string Model => _weapon.Model;
    public override string Class => WeaponCatalog.ClassLabel(_weapon.Class);
    public override int Lods => Math.Max(1, _weapon.Lods);
    public override IReadOnlyList<WeaponSocketView> Sockets => _sockets;
    public override IReadOnlyList<string> AllParts => _own.Concat(_shared).ToList();

    public override IReadOnlyList<string> ClipHints
    {
        get
        {
            var w = _weapon.Model.Split('_');
            var hints = new List<string>();
            // The game animates weapons by family, not by model.
            if (w.Length > 1 && WeaponCatalog.ClipFamily(w[1].ToLowerInvariant()) is { } family) hints.Add("combat@weapon@" + family);
            hints.Add("weapon");
            return hints;
        }
    }

    public override void Choose(string socketKey, string part) => _chosen[socketKey] = part ?? "";

    public override void ResetChoices() => _chosen.Clear();

    /// <summary>Parts that fit a socket: (part, rank, own) best first.</summary>
    List<(string Part, int Rank, bool Own)> Fitting(WeaponSocket s)
    {
        var list = new List<(string, int, bool)>();
        foreach (var p in _own)
            if (WeaponAssembler.FitRank(_loader.RootOf(p), s.Bone) is int r and >= 0) list.Add((p, r, true));
        foreach (var p in _shared)
            if (WeaponAssembler.FitRank(_loader.RootOf(p), s.Bone) is int r and >= 0) list.Add((p, r, false));
        return list.OrderBy(x => x.Item3 ? 0 : 1).ThenBy(x => x.Item2)
            .ThenBy(x => x.Item1.EndsWith("_01", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(x => x.Item1, StringComparer.OrdinalIgnoreCase).ToList();
    }

    (WeaponAssemblyResult Result, List<string> Missing) AssembleNow()
    {
        var baseModel = _loader.Load(_weapon.Model, Lod) ?? throw new InvalidDataException($"{_weapon.Model}: no base model in {_loader.Index.Archive}");
        var views = new List<WeaponSocketView>();
        var missing = new List<string>();
        var r = WeaponAssembler.Assemble(_weapon.Model, baseModel.Drawable, s =>
        {
            var fit = Fitting(s);
            string pick;
            if (_chosen.TryGetValue(s.Key, out var c)) pick = c;
            else
            {
                // default: the weapon's own part that fits exactly (follower / ammo locators stay empty)
                var d = fit.FirstOrDefault(x => x.Own && x.Rank == 0);
                pick = d.Part != null && !s.Bone.StartsWith("Wpn_LOC", StringComparison.OrdinalIgnoreCase) ? d.Part : "";
            }
            var cands = fit.Select(x => x.Part).ToList();
            if (pick.Length > 0 && !cands.Contains(pick, StringComparer.OrdinalIgnoreCase)) cands.Insert(0, pick);
            var view = new WeaponSocketView { Key = s.Key, Owner = s.Owner, Candidates = cands, Chosen = pick };
            views.Add(view);
            if (pick.Length == 0) return null;
            var d2 = _loader.Load(pick, Lod);
            if (d2 is null || d2.Value.Drawable.Geometries.Count == 0 && d2.Value.Drawable.Skeleton == null)
            { missing.Add(pick); view.Notes = "no decodable model"; return null; }
            view.Notes = d2.Value.Name;
            return new WeaponPart(pick, d2.Value.Drawable);
        }, KeepShell);
        foreach (var m in r.Mounts)
            if (views.FirstOrDefault(v => v.Key == m.SocketKey) is { } v)
                v.Notes = $"{v.Notes} ({m.Root}{(m.Fits ? "" : ", forced")}, {m.Triangles} tris)";
        _sockets = views;
        foreach (var m in missing) r.Warnings.Add($"{m}: no decodable model at this LOD");
        return (r, missing);
    }

    public override (PiecePack Pack, string Report) Build()
    {
        var (r, _) = AssembleNow();
        if (r.Drawable.Geometries.Count == 0) return (null!, WeaponAssembler.Report(r));
        return (_loader.Preview(r), WeaponAssembler.Report(r));
    }

    public override string Export(string folder)
    {
        var (r, _) = AssembleNow();
        if (r.Drawable.Geometries.Count == 0) throw new InvalidDataException("Nothing to export: no geometry.");
        return _loader.Export(r, _weapon.Model, Lod, folder);
    }
}
