#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.Integration.Ped;
using Vanta.Games.GTA6.Integration.Toc;
using Vanta.Games.GTA6.Integration.Vehicles;

namespace Vanta.Games.GTA6.RPF9;

/// <summary>Vehicle list, assembly and export for the Explorer's vehicle panel.</summary>
public partial class Rpf9FileManager : IVehicleProvider
{
    VehicleLoader? _vehicleLoader;
    string? _vehicleUnavailable, _vehicleLastWhy;
    readonly object _vehicleLock = new();

    VehicleLoader? VehLoader()
    {
        lock (_vehicleLock)
        {
            if (_vehicleLoader != null || _vehicleUnavailable != null) return _vehicleLoader;
            string? index = PedIntegration.Instance?.IndexDir;
            if (string.IsNullOrEmpty(index) || !File.Exists(Path.Combine(index, "levels.json")))
                index = Environment.GetEnvironmentVariable("SIXNG_INDEX") is { Length: > 0 } e ? e : SixngIndexTree.FindIndexDir(GTA6Game.DumpsFolder);
            var levels = AllArchives.OfType<Rpf9File>().FirstOrDefault(a => string.Equals(Path.GetFileName(a.Path), "levels.rpf", StringComparison.OrdinalIgnoreCase));
            _vehicleLoader = VehicleLoader.TryCreate(Folder, index, levels, out var why,
                TexturesByHash.Count > 0 ? TryLoadTextureByHash : null, TexturesByHash.Count > 0 ? TryGetTexturePng : null, TexturesByHash);
            if (_vehicleLoader == null)
            {
                if (AllArchives == null || AllArchives.Count == 0)
                { _vehicleLastWhy = "game archives are still loading; try again when the Explorer has finished"; return null; }
                _vehicleUnavailable = why;
            }
            return _vehicleLoader;
        }
    }

    public string? VehiclesUnavailableReason => VehLoader() == null ? _vehicleUnavailable ?? _vehicleLastWhy : null;

    public IReadOnlyList<VehicleListItem> ListVehicles() =>
        VehLoader()?.Vehicles().Select(v => new VehicleListItem(v.Model, v.Parts.Count, v.Lods)).ToList()
        ?? (IReadOnlyList<VehicleListItem>)Array.Empty<VehicleListItem>();

    public VehicleSession OpenVehicle(string model) =>
        new Gta6VehicleSession(VehLoader() ?? throw new InvalidOperationException(_vehicleUnavailable ?? _vehicleLastWhy), model);
}

/// <summary>A vehicle open in the vehicle panel: body LOD, wheel models, tuning parts and their mounts.</summary>
public sealed partial class Gta6VehicleSession : VehicleSession
{
    readonly VehicleLoader _loader;
    readonly string _model;
    readonly List<VehiclePartView> _catalogParts;
    List<VehiclePartView> _parts;
    readonly int _lods;
    List<string> _mountBones = new();
    readonly VehicleSetup? _setup;
    readonly Dictionary<uint, string> _boneByHash = new();
    int _config = -1;
    VehicleFit? _fit;
    VehicleSetup.PartLook[]? _looks;
    readonly byte[]? _palette;
    readonly float _rampU = 0.5f;
    readonly List<VehicleColourChoice> _colours = new();
    readonly List<VehiclePaintPreset> _presets = new();

    /// <summary>Why the vehicle has no game data (no metadata, no configuration), or null.</summary>
    public string? DataNote { get; }

    public Gta6VehicleSession(VehicleLoader loader, string model)
    {
        _loader = loader;
        _model = model;
        var v = loader.Vehicles().FirstOrDefault(x => string.Equals(x.Model, model, StringComparison.OrdinalIgnoreCase));
        _lods = Math.Max(1, v?.Lods ?? 1);
        _catalogParts = (v?.Parts ?? new List<string>()).Select(p => new VehiclePartView { Name = p, Kind = VehicleCatalog.PartKind(model, p) }).ToList();
        _parts = _catalogParts.ToList();
        bool twoWheeler = false;
        if (loader.Load(model, 0) is { } body)
        {
            if (body.Drawable.Skeleton is { } sk)
            {
                var world = VehicleAssembler.BindWorld(sk);
                var wheels = Enumerable.Range(0, sk.Bones.Count).Where(i => VehicleCatalog.IsWheelBone(sk.Bones[i].Name)).ToList();
                twoWheeler = wheels.Count > 0 && wheels.All(i => MathF.Abs(world[i].Translation.X) < 0.1f);
                foreach (var b in sk.Bones)
                    if (!string.IsNullOrEmpty(b.Name)) _boneByHash.TryAdd(NameHash.Joaat(b.Name.ToLowerInvariant()), b.Name);
            }
            _palette = loader.Palette(body.Drawable);
            _rampU = loader.RampPosition(body.Drawable);
        }
        var (rim, tyre) = VehicleCatalog.DefaultWheel(loader.Rims, loader.Tyres, twoWheeler);
        Rim = rim == null ? -1 : loader.Rims.ToList().IndexOf(rim);
        Tyre = tyre == null ? -1 : loader.Tyres.ToList().IndexOf(tyre);

        _setup = loader.Setup(model);
        if (_setup == null) DataNote = loader.MetaUnavailable ?? "no vehicle metadata";
        else if (!_setup.HasData) DataNote = "the game data has no configuration for this vehicle: parts are fitted by the heuristic";
        if (_setup != null)
        {
            BuildColours();
            _looks = _setup.Looks(null);
            if (_setup.HasData) Configuration = 0;
        }
    }

    void BuildColours()
    {
        var t = _setup!.Tables;
        int k = 0;
        foreach (var c in t.NamedColours)
            _colours.Add(new VehicleColourChoice(Meta7a.LookupName(c.Name) ?? $"colour {k++}", VehiclePaint.StoredToArgb(c.Rgb)));
        int n = 0;
        foreach (var c in _setup.PaintList().Take(24))
            _colours.Add(new VehicleColourChoice($"{_model} paint {++n}", VehiclePaint.StoredToArgb(c)));
        foreach (var c in _setup.Configs)
            if (ConfigBody(c.Config) is { } argb && !_presets.Any(p => p.Primary == argb))
                _presets.Add(new VehiclePaintPreset(c.Label, argb));
        n = 0;
        foreach (var c in _setup.PaintList().Take(12))
        {
            uint argb = VehiclePaint.StoredToArgb(c);
            if (!_presets.Any(p => p.Primary == argb)) _presets.Add(new VehiclePaintPreset($"paint {++n}", argb));
        }
    }

    /// <summary>A configuration's body colour as sRGB ARGB; null when it names none (0 or magenta).</summary>
    static uint? ConfigBody(VehConfig c) =>
        (c.Colour & 0xffffff) is 0 or 0xff00ff ? null : VehiclePaint.StoredToArgb(c.Colour);

    public override string Model => _model;
    public override int Lods => _lods;
    public override IReadOnlyList<string> Rims => _loader.Rims;
    public override IReadOnlyList<string> Tyres => _loader.Tyres;
    public override IReadOnlyList<VehiclePartView> Parts => _parts;
    public override IReadOnlyList<string> MountBones => _mountBones;
    public override IReadOnlyList<string> Configurations => _setup?.Configs.Select(c => c.Label).ToList() ?? (IReadOnlyList<string>)Array.Empty<string>();
    public override IReadOnlyList<VehicleColourChoice> Colours => _colours;
    public override IReadOnlyList<VehiclePaintPreset> PaintPresets => _presets;

    public override int Configuration
    {
        get => _config;
        set
        {
            if (_setup == null || value < 0 || value >= _setup.Configs.Count) { _config = -1; _fit = null; _parts = _catalogParts.ToList(); return; }
            _config = value;
            var cfg = _setup.Configs[value].Config;
            _fit = _setup.Fit(cfg, h => _boneByHash.TryGetValue(h, out var n) ? n : null);
            var rims = _loader.Rims.ToList();
            var tyres = _loader.Tyres.ToList();
            if (_fit.Rim != null && rims.IndexOf(_fit.Rim) is int ri and >= 0) Rim = ri;
            if (_fit.Tyre != null && tyres.IndexOf(_fit.Tyre) is int ti and >= 0) Tyre = ti;
            var fitted = new List<VehiclePartView>();
            foreach (var m in _fit.Models)
            {
                string kind = VehicleCatalog.PartKind(_model, m.Model);
                fitted.Add(new VehiclePartView
                {
                    Name = m.Model, Kind = kind.Length > 0 ? kind : m.Slot, Enabled = true, FromData = true,
                    MountBone = m.Bone ?? "(vehicle)", Hides = string.Join(",", m.Hides),
                });
            }
            var names = new HashSet<string>(fitted.Select(f => f.Name), StringComparer.OrdinalIgnoreCase);
            foreach (var p in _catalogParts) { p.Enabled = false; p.MountBone = ""; }
            _parts = fitted.Concat(_catalogParts.Where(p => !names.Contains(p.Name))).ToList();
            _looks = _setup.Looks(cfg);
        }
    }

    /// <summary>The body paint now: the user's, else the configuration's.</summary>
    uint? BodyColour() => Paint.Primary ?? (_setup != null && _config >= 0 ? ConfigBody(_setup.Configs[_config].Config) : null);

    /// <summary>The part colours of each geometry of an assembly (null for materials not coloured per part).</summary>
    Func<Gta6DecodedGeometry, Gta6EmbeddedTexture?>? PartLooks(VehicleAssemblyResult r)
    {
        if (_looks == null) return null;
        var body = VehiclePaint.Look(_looks, _palette, _rampU, Paint, BodyColour(), rim: false);
        var rim = VehiclePaint.Look(_looks, _palette, _rampU, Paint, BodyColour(), rim: true);
        var d = r.Drawable;
        return g => !VehiclePaint.IsPartColoured(d, g) ? null : g.Name.StartsWith("rim_", StringComparison.OrdinalIgnoreCase) ? rim : body;
    }

    (VehicleAssemblyResult Result, List<string> Pieces) AssembleNow()
    {
        var body = _loader.Load(_model, Lod) ?? throw new InvalidDataException($"{_model}: no body model in {_loader.Index.Archive}");
        var pieces = new List<string> { body.Name };
        if (body.Drawable.Skeleton is { } sk && _mountBones.Count == 0)
            _mountBones = new[] { "(vehicle)" }.Concat(sk.Bones.Select(b => b.Name)).ToList();
        var parts = new List<VehiclePartInput>();
        var missing = new List<string>();
        foreach (var p in _parts.Where(p => p.Enabled))
        {
            var d = _loader.Load(p.Name, Lod);
            if (d is null || d.Value.Drawable.Geometries.Count == 0) { missing.Add(p.Name); p.Notes = "no decodable model"; continue; }
            pieces.Add(d.Value.Name);
            bool exact = p.FromData && !string.IsNullOrEmpty(p.MountBone);
            var hides = p.FromData && p.Hides.Length > 0 ? p.Hides.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) : null;
            parts.Add(new VehiclePartInput(p.Name, p.Kind, d.Value.Drawable, string.IsNullOrEmpty(p.MountBone) ? null : p.MountBone, exact, hides));
        }
        Gta6DecodedDrawable? Wheel(IReadOnlyList<string> list, int i)
        {
            if (!ShowWheels || i < 0 || i >= list.Count) return null;
            var w = _loader.Load(list[i], Lod);
            if (w is { } ok) pieces.Add(ok.Name);
            return w?.Drawable;
        }
        Gta6DecodedDrawable? Model(string? name)
        {
            if (!ShowWheels || name == null) return null;
            var w = _loader.Load(name, Lod);
            if (w is { } ok) pieces.Add(ok.Name);
            return w?.Drawable;
        }
        var r = VehicleAssembler.Assemble(_model, body.Drawable, parts, new VehicleAssemblyOptions
        {
            Body = ShowBody, Wheels = ShowWheels, Rim = Wheel(Rims, Rim), Tyre = Wheel(Tyres, Tyre), Discs = body.Discs,
            WheelOut = _fit?.Out, WheelWide = _fit?.Wide, RimRatio = _fit?.RimRatio ?? 0,
            BrakeDiscFront = Model(_fit?.BrakeDiscFront), BrakeDiscRear = Model(_fit?.BrakeDiscRear),
            CaliperFront = Model(_fit?.CaliperFront), CaliperRear = Model(_fit?.CaliperRear),
        });
        foreach (var m in missing) r.Warnings.Add($"{m}: no decodable model at this LOD");
        if (_fit != null) foreach (var n in _fit.Notes.Take(12)) r.Warnings.Add("game data: " + n);
        if (DataNote != null) r.Warnings.Add(DataNote);
        foreach (var pr in r.Parts)
            if (_parts.FirstOrDefault(x => x.Name == pr.Name) is { } view)
                view.Notes = $"on {pr.Mount} ({pr.How}, fit {pr.Fit:0.00}){(pr.Replaces != null ? $"; replaces {pr.Replaces}" : "")}";
        LastAssembly = r;
        return (r, pieces);
    }

    /// <summary>The assembly of the last build or export.</summary>
    public VehicleAssemblyResult? LastAssembly { get; private set; }

    string ConfigReport()
    {
        if (_setup == null || _config < 0) return "";
        var c = _setup.Configs[_config];
        return $"configuration {c.Label}: {c.Config.Parts.Length} parts, body colour {(BodyColour() is { } b ? "#" + (b & 0xffffff).ToString("x6") : "the part set's")}"
            + (_looks != null ? $", part colours from {(_palette != null ? "the material palette" : "the colour records (no palette)")}" : "") + Environment.NewLine;
    }

    public override (PiecePack Pack, string Report) Build()
    {
        var (r, pieces) = AssembleNow();
        if (r.Drawable.Geometries.Count == 0) return (null!, VehicleAssembler.Report(r));
        var pack = _loader.Preview(r, PartLooks(r));
        return (pack, "models: " + string.Join(", ", pieces) + Environment.NewLine + ConfigReport() + VehicleAssembler.Report(r));
    }

    public override string Export(string folder)
    {
        var (r, pieces) = AssembleNow();
        if (r.Drawable.Geometries.Count == 0) throw new InvalidDataException("Nothing to export: every piece is turned off.");
        var extras = new Dictionary<string, object>();
        if (_setup != null && _config >= 0) extras["configuration"] = _setup.Configs[_config].Label;
        if (BodyColour() is { } bc) extras["paint_primary"] = "#" + (bc & 0xffffff).ToString("x6");
        if (Paint.Secondary is { } sc) extras["paint_secondary"] = "#" + (sc & 0xffffff).ToString("x6");
        if (Paint.Pearl is { } pc) extras["paint_pearl"] = "#" + (pc & 0xffffff).ToString("x6");
        if (Paint.Wheel is { } wc) extras["paint_wheel"] = "#" + (wc & 0xffffff).ToString("x6");
        return _loader.Export(r, _model, Lod, folder, pieces, PartLooks(r), extras);
    }
}
