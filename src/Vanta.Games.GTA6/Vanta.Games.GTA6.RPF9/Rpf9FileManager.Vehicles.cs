#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Vanta.Core.Engine;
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
public sealed class Gta6VehicleSession : VehicleSession
{
    readonly VehicleLoader _loader;
    readonly string _model;
    readonly List<VehiclePartView> _parts;
    readonly int _lods;
    List<string> _mountBones = new();

    public Gta6VehicleSession(VehicleLoader loader, string model)
    {
        _loader = loader;
        _model = model;
        var v = loader.Vehicles().FirstOrDefault(x => string.Equals(x.Model, model, StringComparison.OrdinalIgnoreCase));
        _lods = Math.Max(1, v?.Lods ?? 1);
        _parts = (v?.Parts ?? new List<string>()).Select(p => new VehiclePartView { Name = p, Kind = VehicleCatalog.PartKind(model, p) }).ToList();
        bool twoWheeler = false;
        if (loader.Load(model, 0)?.Drawable.Skeleton is { } sk)
        {
            var world = VehicleAssembler.BindWorld(sk);
            var wheels = Enumerable.Range(0, sk.Bones.Count).Where(i => VehicleCatalog.IsWheelBone(sk.Bones[i].Name)).ToList();
            twoWheeler = wheels.Count > 0 && wheels.All(i => MathF.Abs(world[i].Translation.X) < 0.1f);
        }
        var (rim, tyre) = VehicleCatalog.DefaultWheel(loader.Rims, loader.Tyres, twoWheeler);
        Rim = rim == null ? -1 : loader.Rims.ToList().IndexOf(rim);
        Tyre = tyre == null ? -1 : loader.Tyres.ToList().IndexOf(tyre);
    }

    public override string Model => _model;
    public override int Lods => _lods;
    public override IReadOnlyList<string> Rims => _loader.Rims;
    public override IReadOnlyList<string> Tyres => _loader.Tyres;
    public override IReadOnlyList<VehiclePartView> Parts => _parts;
    public override IReadOnlyList<string> MountBones => _mountBones;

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
            parts.Add(new VehiclePartInput(p.Name, p.Kind, d.Value.Drawable, string.IsNullOrEmpty(p.MountBone) ? null : p.MountBone));
        }
        Gta6DecodedDrawable? Wheel(IReadOnlyList<string> list, int i)
        {
            if (!ShowWheels || i < 0 || i >= list.Count) return null;
            var w = _loader.Load(list[i], Lod);
            if (w is { } ok) pieces.Add(ok.Name);
            return w?.Drawable;
        }
        var r = VehicleAssembler.Assemble(_model, body.Drawable, parts, new VehicleAssemblyOptions
        {
            Body = ShowBody, Wheels = ShowWheels, Rim = Wheel(Rims, Rim), Tyre = Wheel(Tyres, Tyre), Discs = body.Discs,
        });
        foreach (var m in missing) r.Warnings.Add($"{m}: no decodable model at this LOD");
        foreach (var pr in r.Parts)
            if (_parts.FirstOrDefault(x => x.Name == pr.Name) is { } view)
                view.Notes = $"on {pr.Mount} ({pr.How}, fit {pr.Fit:0.00}){(pr.Replaces != null ? $"; replaces {pr.Replaces}" : "")}";
        return (r, pieces);
    }

    public override (PiecePack Pack, string Report) Build()
    {
        var (r, pieces) = AssembleNow();
        if (r.Drawable.Geometries.Count == 0) return (null!, VehicleAssembler.Report(r));
        var pack = _loader.Preview(r);
        return (pack, "models: " + string.Join(", ", pieces) + Environment.NewLine + VehicleAssembler.Report(r));
    }

    public override string Export(string folder)
    {
        var (r, pieces) = AssembleNow();
        if (r.Drawable.Geometries.Count == 0) throw new InvalidDataException("Nothing to export: every piece is turned off.");
        return _loader.Export(r, _model, Lod, folder, pieces);
    }
}
