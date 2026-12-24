#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.Integration.Vehicles;
using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6;

/// <summary>
/// Vehicle data path for the Explorer's vehicle panel: the catalog (the imported levels.json index), decoding of bodies, parts,
/// rims and tyres from levels.rpf (cached per entry), assembly (<see cref="VehicleAssembler"/>), the preview piece and the
/// GLB export.
/// </summary>
public sealed class VehicleLoader
{
    public Rpf9File Archive { get; }
    public VehicleModelIndex Index { get; }
    public Func<ulong, Texture>? TextureResolver { get; init; }
    public Func<ulong, byte[]>? TexturePng { get; init; }
    public IReadOnlyDictionary<ulong, Rpf9FileEntry>? TexturesByHash { get; init; }
    /// <summary>Game folder and archive index folder (for the vehicle metadata).</summary>
    public string? GameDir { get; init; }
    public string? IndexDir { get; init; }

    readonly Dictionary<long, (Gta6DecodedDrawable Drawable, List<WheelDisc> Discs)> _decoded = new();
    List<VehicleCatalog.Vehicle>? _vehicles;
    List<string>? _rims, _tyres;

    public VehicleLoader(Rpf9File archive, VehicleModelIndex index)
    {
        Archive = archive; Index = index;
    }

    /// <summary>The loader, or null with the reason (no game folder, no archive index).</summary>
    public static VehicleLoader? TryCreate(string? gameDir, string? indexDir, Rpf9File? levels, out string reason,
        Func<ulong, Texture>? textures = null, Func<ulong, byte[]>? png = null, IReadOnlyDictionary<ulong, Rpf9FileEntry>? byHash = null)
    {
        reason = "";
        if (string.IsNullOrEmpty(gameDir) || !File.Exists(Path.Combine(gameDir, "levels.rpf")))
        {
            reason = "levels.rpf not found in the game folder.";
            return null;
        }
        string json = string.IsNullOrEmpty(indexDir) ? "" : Path.Combine(indexDir, "levels.json");
        if (!File.Exists(json))
        {
            reason = "The levels.rpf index is not built yet. Open the setup (start Vanta with --setup) and click Build index.";
            return null;
        }
        levels ??= new Rpf9File(Path.Combine(gameDir, "levels.rpf"), "levels.rpf") { IsConsoleTiled = true };
        return new VehicleLoader(levels, VehicleModelIndex.Load(json))
        { TextureResolver = textures, TexturePng = png, TexturesByHash = byHash, GameDir = gameDir, IndexDir = indexDir };
    }

    public List<VehicleCatalog.Vehicle> Vehicles() => _vehicles ??= VehicleCatalog.Vehicles(Index);

    public IReadOnlyList<string> Rims { get { Wheels(); return _rims!; } }
    public IReadOnlyList<string> Tyres { get { Wheels(); return _tyres!; } }

    void Wheels()
    {
        if (_rims != null) return;
        var (r, t) = VehicleCatalog.Wheels(Index);
        _rims = r.Values.SelectMany(x => x).ToList();
        _tyres = t.Values.SelectMany(x => x).ToList();
    }

    /// <summary>Decode a model at a LOD (nearest present); null when the model is not in the index.</summary>
    public (string Name, Gta6DecodedDrawable Drawable, List<WheelDisc> Discs)? Load(string stem, int lod)
    {
        if (Index.AtLod(stem, lod) is not { } hit) return null;
        lock (_decoded)
        {
            if (!_decoded.TryGetValue(hit.Entry.Offset, out var c))
            {
                var (d1, d2) = Archive.LoadResourceSegments(hit.Entry.Offset);
                var d = Gta6DrawableDecoder.DecodeDrawable(d1, d2, hit.Name) ?? new Gta6DecodedDrawable { Name = hit.Name };
                c = _decoded[hit.Entry.Offset] = (d, hit.Entry.Rtype == "ft" ? VehicleWheelDiscs.Scan(d1) : new List<WheelDisc>());
            }
            return (hit.Name, c.Drawable, c.Discs);
        }
    }

    VehicleMetaTables? _meta;
    string? _metaWhy;
    VehicleNames? _names;
    readonly Dictionary<ulong, byte[]?> _palettes = new();
    readonly object _metaLock = new();

    /// <summary>The game's vehicle metadata (read once, cached on disk per game build), or null with <see cref="MetaUnavailable"/>.</summary>
    public VehicleMetaTables? Meta(Action<string>? progress = null)
    {
        lock (_metaLock)
        {
            if (_meta != null || _metaWhy != null) return _meta;
            if (string.IsNullOrEmpty(GameDir) || string.IsNullOrEmpty(IndexDir)
                || !File.Exists(Path.Combine(IndexDir, "packs.json")) || !File.Exists(Path.Combine(IndexDir, "data.json")))
            { _metaWhy = "the archive index has no packs.json / data.json: vehicles keep the fit heuristic"; return null; }
            try { _meta = VehicleMeta.Load(GameDir, IndexDir, progress); }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException)
            { _metaWhy = "vehicle metadata could not be read: " + ex.Message; }
            return _meta;
        }
    }

    public string? MetaUnavailable => _metaWhy;

    /// <summary>The vehicle's game data (configurations, part looks), or null without metadata.</summary>
    public VehicleSetup? Setup(string model, Action<string>? progress = null)
    {
        if (Meta(progress) is not { } t) return null;
        lock (_metaLock) _names ??= new VehicleNames(Index.ByName.Keys);
        return new VehicleSetup(t, _names, model);
    }

    /// <summary>The material palette (every slice, RGBA, 128 wide) a drawable's part-coloured materials bind, or null.</summary>
    public byte[]? Palette(Gta6DecodedDrawable d)
    {
        ulong h = d.Geometries.Select(g => VehiclePaint.SamplerOf(d, g.ShaderIndex, VehiclePaint.PaletteParam)).FirstOrDefault(x => x != 0);
        if (h == 0) return null;
        lock (_palettes)
        {
            if (!_palettes.TryGetValue(h, out var p)) _palettes[h] = p = VehiclePaint.LoadPalette(TexturesByHash, h);
            return p;
        }
    }

    /// <summary>The position along a palette row: the mean green of the layer detail textures (0.5 when none decodes).</summary>
    public float RampPosition(Gta6DecodedDrawable d)
    {
        if (TextureResolver == null) return 0.5f;
        var greens = d.Geometries.Select(g => VehiclePaint.SamplerOf(d, g.ShaderIndex, VehiclePaint.LayerDetailParam)).Where(h => h != 0)
            .Distinct().Take(8).Select(h => VehiclePaint.MeanGreen(TextureResolver(h))).Where(x => x != null).Select(x => x!.Value).ToList();
        return greens.Count > 0 ? greens.Average() : 0.5f;
    }

    /// <summary>The viewer's piece of an assembled vehicle (normal material path, bind pose).</summary>
    public PiecePack Preview(VehicleAssemblyResult r, VehicleLook? look = null)
    {
        var piece = Gta6DrawableDecoder.BuildPiece(r.Drawable, TextureResolver, TexturesByHash,
            vehiclePartLook: look?.PartColours!, geometryAlbedo: look?.GeometryAlbedo!)
            ?? throw new InvalidDataException("The material builder returned no piece.");
        SeeThrough.DrawAfterSky(piece);
        // meshes follow the skeleton, so the preview can open doors and turn wheels
        if (r.Drawable.Skeleton != null && piece.Skeleton != null)
            try { Vanta.Games.GTA6.Integration.Anim.NativeSkinPreview.Apply(r.Drawable, piece); }
            catch (ArgumentException) { }
        piece.UpdateAllModels();
        piece.UpdateBounds();
        var pack = new PiecePack { Piece = piece, Pieces = new() { [new JenkHash(piece.Name)] = piece } };
        piece.SetFilePack(pack);
        return pack;
    }

    /// <summary>Write &lt;folder&gt;/&lt;model&gt;/&lt;model&gt;.glb (+ textures and an .assembly.txt report). Returns the report.</summary>
    public string Export(VehicleAssemblyResult r, string model, int lod, string folder, IReadOnlyList<string> pieces, VehicleLook? look = null)
    {
        string safe = Vanta.Games.GTA6.Export.Gta6BlenderExport.SafeName(model);
        string dir = Path.Combine(folder, safe);
        Directory.CreateDirectory(dir);
        string glb = Path.Combine(dir, safe + ".glb");
        var stats = Gta6GltfConverter.ExportGlb(r.Drawable, glb, new Gta6GltfConverter.GlbExportOptions
        {
            Skin = true, TexturePng = TexturePng, TexturesByHash = TexturesByHash, PartColours = look?.PartColours!, Animation = look?.Animation!,
            ExtraNodes = look?.Nodes!, ShaderBaseColour = look?.ShaderBaseColour!, MaterialExtras = look?.MaterialExtras!,
            SceneExtras = look?.Extras == null ? Scene() : Scene().Concat(look.Extras).GroupBy(kv => kv.Key).ToDictionary(g => g.Key, g => g.Last().Value),
        });
        Dictionary<string, object> Scene() => new Dictionary<string, object>
            {
                ["vehicle"] = model,
                ["lod"] = lod,
                ["pieces"] = pieces.ToList(),
                ["parts"] = r.Parts.Select(p => $"{p.Name} on {p.Mount} ({p.How}, fit {p.Fit:0.00})").ToList(),
                ["wheels"] = r.Wheels.ToList(),
                ["assembled_by"] = "Vanta vehicle assembly",
            };
        var sb = new StringBuilder();
        sb.AppendLine(glb);
        sb.AppendLine($"{stats.Meshes} meshes, {stats.Vertices} vertices, {stats.Triangles} triangles, {stats.Joints} joints ({stats.SkinnedMeshes} skinned), {stats.Images} textures");
        foreach (var w in stats.Warnings) sb.AppendLine("warning: " + w);
        var report = VehicleAssembler.Report(r) + sb;
        File.WriteAllText(Path.Combine(dir, safe + ".assembly.txt"), report);
        return report;
    }
}

/// <summary>What a vehicle session adds to the preview and the GLB: part colours, sticker pictures, lamps, animation.</summary>
public sealed class VehicleLook
{
    public Func<Gta6DecodedGeometry, Gta6EmbeddedTexture?>? PartColours { get; init; }
    /// <summary>Preview: a geometry's own base colour texture (sticker meshes), or null.</summary>
    public Func<Gta6DecodedGeometry, Texture?>? GeometryAlbedo { get; init; }
    /// <summary>GLB: a shader index's blended base colour texture hash (sticker meshes), or 0.</summary>
    public Func<int, ulong>? ShaderBaseColour { get; init; }
    public Func<int, Dictionary<string, object>?>? MaterialExtras { get; init; }
    public Gta6GltfConverter.GlbAnimation? Animation { get; init; }
    public IReadOnlyList<(string Name, System.Numerics.Vector3 Position, Dictionary<string, object> Extras)>? Nodes { get; init; }
    public Dictionary<string, object>? Extras { get; init; }
}
