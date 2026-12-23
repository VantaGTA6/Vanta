#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;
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
    List<VehicleLiveryInfo> _liveries = new();
    readonly Dictionary<ulong, Gta6EmbeddedTexture?> _baked = new();
    readonly Dictionary<ulong, Texture> _bakedTex = new();
    readonly Dictionary<int, (ulong Hash, LiverySticker Sticker)> _decalShaders = new();
    List<(VehPlate Plate, string Label)> _plates = new();
    readonly Dictionary<int, (ulong Albedo, ulong Normal)> _plateShaders = new();
    readonly Dictionary<ulong, VehiclePlate.Picture?> _pictures = new();
    Dictionary<int, VehicleLamp> _lamps = new();
    readonly Dictionary<ulong, LightAtlas?> _atlases = new();
    bool? _sirens, _moving;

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
            _plates = VehiclePlate.Choices(_setup.Tables);
            Plate = _plates.FindIndex(x => x.Plate.Name == VehiclePlate.Showcase);
            if (Plate < 0 && _plates.Count > 0) Plate = 0;
            if (_setup.HasData) Configuration = 0;
            else _liveries = VehicleLivery.Liveries(_setup, null);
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
    public override bool HasPlates => _plates.Count > 0;
    public override bool HasSirens => _sirens ??= BodyBones().Any(b => b.StartsWith("siren", StringComparison.OrdinalIgnoreCase));
    public override bool CanAnimate => _moving ??= BodyBones().Count > 0;

    List<string> BodyBones() =>
        _loader.Load(_model, 0)?.Drawable.Skeleton?.Bones.Select(b => b.Name ?? "").ToList() ?? new List<string>();

    public override Animator CreateAnimator(Entity target) =>
        LastAssembly is { } r ? new VehicleAnimator(target, Effects, r.Drawable, _lamps, Atlas) : null!;

    /// <summary>A light-pattern waveform atlas by texture id, or null.</summary>
    LightAtlas? Atlas(ulong id)
    {
        lock (_atlases)
        {
            if (_atlases.TryGetValue(id, out var a)) return a;
            var p = Pixels(id, 1024);
            return _atlases[id] = p != null ? new LightAtlas(p.Rgba, p.Width, p.Height) : null;
        }
    }

    public override byte[] SirenSound() => throw new InvalidOperationException(
        "the siren waves are in audio.rpf, whose file table is not indexed here, so the sound cannot be found.");

    /// <summary>The lamps of the last build, by shader index.</summary>
    public IReadOnlyDictionary<int, VehicleLamp> Lamps => _lamps;

    static int NextShader(Gta6DecodedDrawable d) =>
        d.ShaderSamplers.Keys.Concat(d.ShaderRecords.Keys).Concat(d.ShaderEffects.Keys).Concat(d.Geometries.Select(g => g.ShaderIndex)).DefaultIfEmpty(-1).Max() + 1;

    /// <summary>A clip for the GLB: doors, bonnet and boot open and close, the wheels roll two turns and the front ones steer.</summary>
    static Gta6GltfConverter.GlbAnimation? MotionClip(Gta6DecodedDrawable d)
    {
        var sk = d.Skeleton;
        if (sk == null || sk.Bones.Count == 0 || !VehicleMotion.HasMovingParts(sk.Bones.Select(b => b.Name))) return null;
        var names = sk.Bones.Select(b => b.Name ?? "").ToList();
        var parents = sk.Bones.Select(b => b.ParentIndex).ToList();
        var rest = sk.Bones.Select(b => System.Numerics.Matrix4x4.Invert(b.BindPoseInv, out var w) ? w : System.Numerics.Matrix4x4.Identity).ToList();
        var times = new List<float>();
        var world = new List<System.Numerics.Matrix4x4[]>();
        for (int k = 0; k <= 40; k++)
        {
            float t = k * 0.1f;
            float open = t < 1.5f ? t / 1.5f : t < 2.5f ? 1 : (4 - t) / 1.5f;
            open = open * open * (3 - 2 * open);
            times.Add(t);
            world.Add(VehicleMotion.Pose(names, parents, rest,
                new VehicleMotionState(open, open, open, -MathF.PI * 4 * t / 4, MathF.Sin(t / 4 * MathF.PI * 2))));
        }
        return new Gta6GltfConverter.GlbAnimation
        {
            Name = "doors_bonnet_boot_wheels", Times = times.ToArray(), World = world.ToArray(),
            Extras = new Dictionary<string, object> { ["note"] = "doors, bonnet and boot open over 0-1.5 s and close over 2.5-4 s; wheels roll two turns; front wheels steer one cycle" },
        };
    }
    public override IReadOnlyList<string> Plates => _plates.Select(p => p.Label).ToList();
    public override IReadOnlyList<string> Liveries => _liveries.Select(l => $"{l.Name} ({l.Stickers.Count})").ToList();

    public override int Configuration
    {
        get => _config;
        set
        {
            if (_setup == null || value < 0 || value >= _setup.Configs.Count)
            {
                _config = -1; _fit = null; _parts = _catalogParts.ToList();
                if (_setup != null) { _looks = _setup.Looks(null); _liveries = VehicleLivery.Liveries(_setup, null); }
                Livery = -1;
                return;
            }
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
            _liveries = VehicleLivery.Liveries(_setup, _fit);
            Livery = _liveries.Count > 0 && _liveries[0].Name == "configuration stickers" ? 0 : -1;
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
        return g => !VehiclePaint.IsPartColoured(d, g) || IsPlateFace(d, g) ? null : g.Name.StartsWith("rim_", StringComparison.OrdinalIgnoreCase) ? rim : body;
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
        if (ShowBody && Livery >= 0 && Livery < _liveries.Count) AddStickers(r, body.Name);
        AddPlate(r);
        _lamps = VehicleLights.SplitLamps(r.Drawable, _fit != null && _setup != null ? _setup.Patterns(_fit) : Enumerable.Empty<VehPattern>(), NextShader(r.Drawable));
        if (_lamps.Count > 0)
            r.Wheels.Add("lamps: " + string.Join(", ", _lamps.Values.GroupBy(l => l.Category).OrderBy(g => g.Key).Select(g => $"{g.Count()} {g.Key}"))
                + $" ({_lamps.Values.Count(l => l.Steps?.Any(s => s.Track > 1) == true)} on a light pattern)");
        LastAssembly = r;
        return (r, pieces);
    }

    /// <summary>True for the face of a plate model (its material binds the plate placeholder texture).</summary>
    static bool IsPlateFace(Gta6DecodedDrawable d, Gta6DecodedGeometry g) =>
        d.ShaderSamplers.TryGetValue(g.ShaderIndex, out var sm) && sm.ContainsValue(VehiclePlate.Placeholder);

    /// <summary>A game texture as RGBA (largest mip at most <paramref name="max"/> wide), or null.</summary>
    VehiclePlate.Picture? Pixels(ulong hash, int max)
    {
        if (hash == 0) return null;
        lock (_pictures)
        {
            if (_pictures.TryGetValue(hash, out var pic)) return pic;
            VehiclePlate.Picture? outp = null;
            try
            {
                if (_loader.TextureResolver?.Invoke(hash) is { Depth: 1, IsCube: false } tex && tex.Width >= 4)
                {
                    int mip = 0, w = tex.Width, h = tex.Height;
                    while (mip + 1 < tex.MipLevels && w > max) { mip++; w = Math.Max(1, w >> 1); h = Math.Max(1, h >> 1); }
                    var bgra = DDSIO.GetPixels(tex, mip);
                    if (bgra != null && bgra.Length == w * h * 4)
                    {
                        for (int i = 0; i < bgra.Length; i += 4) (bgra[i], bgra[i + 2]) = (bgra[i + 2], bgra[i]);
                        outp = new VehiclePlate.Picture(bgra, w, h);
                    }
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IndexOutOfRangeException or NotSupportedException) { }
            return _pictures[hash] = outp;
        }
    }

    /// <summary>The text written on the plate: the user's, else the game's sample for this vehicle and configuration.</summary>
    public string PlateShown()
    {
        if (Plate < 0 || Plate >= _plates.Count || _setup == null) return "";
        var p = _plates[Plate].Plate;
        var l = _setup.Tables.PlateLayouts.GetValueOrDefault(p.Layout);
        int n = Math.Clamp((l?.Cols ?? 8) * (l?.Rows ?? 1), 1, 16);
        return PlateText.Trim().Length > 0 ? VehiclePlate.FormatText(PlateText.Trim(), n)
            : VehiclePlate.SampleText(_setup.Tables.PlateFormats.GetValueOrDefault(p.Format)?.Ranges, n, VehiclePlate.Seed(_model, Math.Max(Configuration, 0)));
    }

    /// <summary>Compose the chosen plate and bind it to every plate face of the assembly.</summary>
    void AddPlate(VehicleAssemblyResult r)
    {
        _plateShaders.Clear();
        if (Plate < 0 || Plate >= _plates.Count || _setup == null) return;
        var d = r.Drawable;
        var faces = d.Geometries.Where(g => IsPlateFace(d, g)).Select(g => g.ShaderIndex).Distinct().ToList();
        if (faces.Count == 0) return;
        var (p, label) = _plates[Plate];
        string text = PlateShown();
        ulong key = 0xcbf29ce484222325UL;
        foreach (char c in $"{p.Name:x8}|{text}") { key ^= c; key *= 0x100000001b3UL; }
        ulong albedoHash = key | 0x8000000000000000UL, normalHash = (key * 31) | 0x8000000000000000UL;
        if (!d.EmbeddedTextures.ContainsKey(albedoHash))
        {
            var bg = Pixels(p.BgAlbedo, 2048);
            if (bg == null) { r.Warnings.Add($"plate {label}: background {p.BgAlbedo:x16} not found"); return; }
            var (a, n) = VehiclePlate.Compose(p, _setup.Tables.PlateLayouts.GetValueOrDefault(p.Layout), text, bg,
                VehiclePlate.UsableNormal(Pixels(p.BgNormal, 2048)), Pixels(p.FontSdf, 4096), VehiclePlate.UsableNormal(Pixels(p.FontNormal, 4096)));
            d.EmbeddedTextures[albedoHash] = new Gta6EmbeddedTexture(albedoHash, (ushort)a.Width, (ushort)a.Height, a.Rgba);
            if (n != null) d.EmbeddedTextures[normalHash] = new Gta6EmbeddedTexture(normalHash, (ushort)n.Width, (ushort)n.Height, n.Rgba);
        }
        foreach (var si in faces) _plateShaders[si] = (albedoHash, d.EmbeddedTextures.ContainsKey(normalHash) ? normalHash : 0);
        r.Wheels.Add($"plate {label}: \"{text.Trim()}\" on {faces.Count} material(s)");
    }

    /// <summary>A stable id of a baked sticker picture (its texture, kind and colours).</summary>
    static ulong StickerHash(LiverySticker s)
    {
        ulong h = 0xcbf29ce484222325UL;
        void Mix(ulong v) { for (int i = 0; i < 8; i++) { h ^= (byte)(v >> (i * 8)); h *= 0x100000001b3UL; } }
        Mix(s.Texture); Mix(s.Mask ? 1UL : 0UL);
        foreach (var c in s.Colours) Mix(c);
        return h | 0x8000000000000000UL;
    }

    /// <summary>The sticker's picture baked with its colours (RGBA, at most 1024 wide), or null when it cannot be read.</summary>
    Gta6EmbeddedTexture? Baked(LiverySticker s, ulong hash)
    {
        lock (_baked)
        {
            if (_baked.TryGetValue(hash, out var b)) return b;
            Gta6EmbeddedTexture? outp = null;
            try
            {
                if (_loader.TextureResolver?.Invoke(s.Texture) is { Depth: 1, IsCube: false } tex && tex.Width >= 8)
                {
                    int mip = 0, w = tex.Width, h = tex.Height;
                    while (mip + 1 < tex.MipLevels && w > 1024) { mip++; w = Math.Max(1, w >> 1); h = Math.Max(1, h >> 1); }
                    var bgra = DDSIO.GetPixels(tex, mip);
                    if (bgra != null && bgra.Length == w * h * 4)
                    {
                        for (int i = 0; i < bgra.Length; i += 4) (bgra[i], bgra[i + 2]) = (bgra[i + 2], bgra[i]);
                        outp = new Gta6EmbeddedTexture(hash, (ushort)w, (ushort)h, VehicleLivery.Bake(s, bgra));
                    }
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IndexOutOfRangeException or NotSupportedException) { }
            return _baked[hash] = outp;
        }
    }

    /// <summary>Add the chosen livery's sticker meshes to an assembly (each sticker its own material).</summary>
    void AddStickers(VehicleAssemblyResult r, string bodyName)
    {
        var d = r.Drawable;
        var stickers = _liveries[Livery].Stickers;
        int first = (d.ShaderSamplers.Keys.Concat(d.ShaderRecords.Keys).DefaultIfEmpty(-1).Max()) + 1;
        var shaders = new Dictionary<int, int>();
        var usable = new List<LiverySticker>();
        _decalShaders.Clear();
        foreach (var s in stickers)
        {
            ulong h = StickerHash(s);
            if (Baked(s, h) is not { } pic) { r.Warnings.Add($"livery: sticker {s.Name}: picture {s.Texture:x16} not found"); continue; }
            int si = first + usable.Count;
            d.ShaderSamplers[si] = new Dictionary<int, ulong> { [0] = h };
            d.EmbeddedTextures[h] = pic;
            _decalShaders[si] = (h, s);
            shaders[usable.Count] = si;
            usable.Add(s);
        }
        var notes = new List<string>();
        var decals = VehicleLivery.Decals(d, usable, bodyName, g => VehiclePaint.IsPartColoured(d, g), n => shaders[n], notes);
        d.Geometries.AddRange(decals);
        r.Wheels.Add($"livery {_liveries[Livery].Name}: {usable.Count} sticker(s), {decals.Sum(g => g.Indices.Length / 3)} triangles");
        foreach (var n in notes.Take(8)) r.Warnings.Add("livery: " + n);
    }

    VehicleLook Look(VehicleAssemblyResult r, Dictionary<string, object>? extras = null) => new()
    {
        PartColours = PartLooks(r),
        GeometryAlbedo = g =>
        {
            ulong h; string name;
            if (_decalShaders.TryGetValue(g.ShaderIndex, out var ds)) { h = ds.Hash; name = $"sticker {ds.Sticker.Name}"; }
            else if (_plateShaders.TryGetValue(g.ShaderIndex, out var ps)) { h = ps.Albedo; name = "plate"; }
            else return null;
            if (!r.Drawable.EmbeddedTextures.TryGetValue(h, out var pic)) return null;
            lock (_bakedTex)
            {
                if (_bakedTex.TryGetValue(h, out var t)) return t;
                var bgra = (byte[])pic.Rgba.Clone();
                for (int i = 0; i < bgra.Length; i += 4) (bgra[i], bgra[i + 2]) = (bgra[i + 2], bgra[i]);
                return _bakedTex[h] = Texture.Create(name, (ushort)pic.Width, (ushort)pic.Height, TextureFormat.A8R8G8B8, bgra,
                    genmips: true, name == "plate" ? TextureSamplerPreset.AnisotropicWrap : TextureSamplerPreset.AnisotropicClamp);
            }
        },
        ShaderBaseColour = si => _decalShaders.TryGetValue(si, out var ds) ? ds.Hash : _plateShaders.TryGetValue(si, out var ps) ? ps.Albedo : 0,
        MaterialExtras = si => _plateShaders.TryGetValue(si, out var ps)
            ? new Dictionary<string, object>
            {
                ["name"] = "plate", ["alphaMode"] = "OPAQUE", ["normalTexture"] = ps.Normal,
                ["plate"] = new Dictionary<string, object> { ["design"] = _plates[Plate].Label, ["id"] = _plates[Plate].Plate.Name.ToString("x8"), ["text"] = PlateShown() },
            }
            : _decalShaders.TryGetValue(si, out var ds)
            ? new Dictionary<string, object>
            {
                ["name"] = $"livery/{ds.Sticker.Name}",
                ["livery"] = new Dictionary<string, object>
                {
                    ["sticker"] = ds.Sticker.Name, ["texture"] = ds.Sticker.Texture.ToString("x16"), ["mask"] = ds.Sticker.Mask,
                    ["layer"] = ds.Sticker.Layer, ["zones"] = ds.Sticker.Zones, ["uv_set"] = ds.Sticker.UvSet, ["game_uv"] = ds.Sticker.Uv,
                },
            }
            : LampMaterial(si),
        Extras = extras,
        Animation = extras != null ? MotionClip(r.Drawable) : null,
    };

    /// <summary>GLB material of a lamp: lit (emissive) when its toggle is on.</summary>
    Dictionary<string, object>? LampMaterial(int si)
    {
        if (!_lamps.TryGetValue(si, out var l)) return null;
        bool on = VehicleLights.Active(l.Category, Effects);
        var m = new Dictionary<string, object>
        {
            ["name"] = $"lamp/{l.Category}/{l.Bone}",
            ["lamp"] = new Dictionary<string, object>
            {
                ["category"] = l.Category, ["bone"] = l.Bone, ["rgb"] = new[] { l.Rgb.X, l.Rgb.Y, l.Rgb.Z }, ["strength"] = l.Strength, ["lit"] = on,
                ["pattern_steps"] = l.Steps?.Select(s => new[] { s.Offset, s.Track }).ToArray() ?? Array.Empty<float[]>(),
                ["pattern_speed"] = l.Speed, ["pattern_clock"] = l.Clock.ToString("x16"),
            },
        };
        if (on) { m["emissiveFactor"] = new[] { l.Rgb.X, l.Rgb.Y, l.Rgb.Z }; m["emissiveStrength"] = l.Strength; }
        return m;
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
        var pack = _loader.Preview(r, Look(r));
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
        if (Livery >= 0 && Livery < _liveries.Count) extras["livery"] = _liveries[Livery].Name;
        if (Plate >= 0 && Plate < _plates.Count) extras["plate"] = new Dictionary<string, object> { ["design"] = _plates[Plate].Label, ["text"] = PlateShown() };
        return _loader.Export(r, _model, Lod, folder, pieces, Look(r, extras));
    }
}
