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
/// Vehicle data path for the Explorer's vehicle panel: the catalog (SixNG's levels.json index), decoding of bodies, parts,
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

    readonly Dictionary<long, (Gta6DecodedDrawable Drawable, List<WheelDisc> Discs)> _decoded = new();
    List<VehicleCatalog.Vehicle>? _vehicles;
    List<string>? _rims, _tyres;

    public VehicleLoader(Rpf9File archive, VehicleModelIndex index)
    {
        Archive = archive; Index = index;
    }

    /// <summary>The loader, or null with the reason (no game folder, no SixNG index).</summary>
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
            reason = "The SixNG index (work\\index\\levels.json) was not found. Set SIXNG_INDEX, or GTA6.SixngDumps next to tools\\SixNG.";
            return null;
        }
        levels ??= new Rpf9File(Path.Combine(gameDir, "levels.rpf"), "levels.rpf") { IsConsoleTiled = true };
        return new VehicleLoader(levels, VehicleModelIndex.Load(json)) { TextureResolver = textures, TexturePng = png, TexturesByHash = byHash };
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

    /// <summary>The viewer's piece of an assembled vehicle (normal material path, bind pose).</summary>
    public PiecePack Preview(VehicleAssemblyResult r)
    {
        var piece = Gta6DrawableDecoder.BuildPiece(r.Drawable, TextureResolver, TexturesByHash)
            ?? throw new InvalidDataException("The material builder returned no piece.");
        piece.UpdateAllModels();
        piece.UpdateBounds();
        var pack = new PiecePack { Piece = piece, Pieces = new() { [new JenkHash(piece.Name)] = piece } };
        piece.SetFilePack(pack);
        return pack;
    }

    /// <summary>Write &lt;folder&gt;/&lt;model&gt;/&lt;model&gt;.glb (+ textures and an .assembly.txt report). Returns the report.</summary>
    public string Export(VehicleAssemblyResult r, string model, int lod, string folder, IReadOnlyList<string> pieces)
    {
        string safe = Vanta.Games.GTA6.Export.Gta6BlenderExport.SafeName(model);
        string dir = Path.Combine(folder, safe);
        Directory.CreateDirectory(dir);
        string glb = Path.Combine(dir, safe + ".glb");
        var stats = Gta6GltfConverter.ExportGlb(r.Drawable, glb, new Gta6GltfConverter.GlbExportOptions
        {
            Skin = true, TexturePng = TexturePng, TexturesByHash = TexturesByHash,
            SceneExtras = new Dictionary<string, object>
            {
                ["vehicle"] = model,
                ["lod"] = lod,
                ["pieces"] = pieces.ToList(),
                ["parts"] = r.Parts.Select(p => $"{p.Name} on {p.Mount} ({p.How}, fit {p.Fit:0.00})").ToList(),
                ["wheels"] = r.Wheels.ToList(),
                ["assembled_by"] = "Vanta vehicle assembly",
            },
        });
        var sb = new StringBuilder();
        sb.AppendLine(glb);
        sb.AppendLine($"{stats.Meshes} meshes, {stats.Vertices} vertices, {stats.Triangles} triangles, {stats.Joints} joints ({stats.SkinnedMeshes} skinned), {stats.Images} textures");
        foreach (var w in stats.Warnings) sb.AppendLine("warning: " + w);
        var report = VehicleAssembler.Report(r) + sb;
        File.WriteAllText(Path.Combine(dir, safe + ".assembly.txt"), report);
        return report;
    }
}
