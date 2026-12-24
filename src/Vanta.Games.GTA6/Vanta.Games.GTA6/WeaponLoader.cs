#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Vanta.Games.GTA6.Integration.Ped;
using System.Text;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.Integration.Vehicles;
using Vanta.Games.GTA6.Integration.Weapons;
using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6;

/// <summary>
/// Weapon data path for the Explorer's weapon panel: the catalog (weapon, part and attachment names of the archive
/// that holds them, from the Explorer's own entries), decoding (cached per entry), each part's root bone (which
/// socket it fits), assembly (<see cref="WeaponAssembler"/>), the preview piece and the GLB export.
/// </summary>
public sealed class WeaponLoader
{
    public Rpf9File Archive { get; }
    public VehicleModelIndex Index { get; }
    public Func<ulong, Texture>? TextureResolver { get; init; }
    public Func<ulong, byte[]>? TexturePng { get; init; }
    public IReadOnlyDictionary<ulong, Rpf9FileEntry>? TexturesByHash { get; init; }

    /// <summary>The material library that holds the weapons' colours, or null when it cannot be read.</summary>
    public Func<MatLib?>? Materials { get; init; }
    SurfaceColours? _colours;

    readonly Dictionary<long, Gta6DecodedDrawable> _decoded = new();
    readonly Dictionary<string, string?> _roots = new(StringComparer.OrdinalIgnoreCase);
    List<WeaponCatalog.Weapon>? _weapons;

    public WeaponLoader(Rpf9File archive, VehicleModelIndex index)
    {
        Archive = archive; Index = index;
    }

    /// <summary>
    /// The loader over the archive among <paramref name="archives"/> that holds the most weapon models (data.rpf, or the
    /// weapons.rpf inside it), or null with the reason.
    /// </summary>
    public static WeaponLoader? TryCreate(IEnumerable<Rpf9File> archives, out string reason,
        Func<ulong, Texture>? textures = null, Func<ulong, byte[]>? png = null, IReadOnlyDictionary<ulong, Rpf9FileEntry>? byHash = null)
    {
        reason = "";
        Rpf9File? best = null; int bestCount = 0;
        foreach (var a in archives)
        {
            if (a.AllEntries == null) continue;
            int n = a.AllEntries.OfType<Rpf9FileEntry>().Count(e => e.Name != null && e.Name.StartsWith("w_", StringComparison.OrdinalIgnoreCase)
                && (e.Name.EndsWith(".ydr", StringComparison.OrdinalIgnoreCase) || e.Name.EndsWith(".yft", StringComparison.OrdinalIgnoreCase)));
            if (n > bestCount) { best = a; bestCount = n; }
        }
        if (best == null)
        {
            reason = "No archive lists weapon models (w_*.ydr / w_*.yft). The weapons are in data.rpf: open the game folder and let the Explorer finish loading.";
            return null;
        }
        var ix = VehicleModelIndex.FromEntries(Path.GetFileName(best.Path ?? best.Name ?? "data.rpf"),
            best.AllEntries.OfType<Rpf9FileEntry>().Select(e => (e.Name ?? "", (long)e.Offset, e.GetFileSize())));
        return new WeaponLoader(best, ix) { TextureResolver = textures, TexturePng = png, TexturesByHash = byHash, Materials = LibraryOrNull };
    }

    static MatLib? LibraryOrNull()
    {
        try { return PedIntegration.Instance?.WeaponMaterials(); }
        catch (Exception ex) when (ex is IOException or InvalidOperationException) { return null; } // no index or game folder: no colours
    }

    public List<WeaponCatalog.Weapon> Weapons() => _weapons ??= WeaponCatalog.Weapons(Index.ByName.Keys);

    public List<string> Attachments(string cls) => WeaponCatalog.Attachments(Index.ByName.Keys, cls);

    /// <summary>Decode a model at a LOD (nearest present); null when the name is not in the archive.</summary>
    public (string Name, Gta6DecodedDrawable Drawable)? Load(string stem, int lod)
    {
        if (Index.AtLod(stem, lod) is not { } hit) return null;
        lock (_decoded)
        {
            if (!_decoded.TryGetValue(hit.Entry.Offset, out var d))
            {
                var (d1, d2) = Archive.LoadResourceSegments(hit.Entry.Offset);
                d = Gta6DrawableDecoder.DecodeDrawable(d1, d2, hit.Name) ?? new Gta6DecodedDrawable { Name = hit.Name };
                _decoded[hit.Entry.Offset] = d;
            }
            return (hit.Name, d);
        }
    }

    /// <summary>The root bone of a part (the socket it fits), decoded once at the lightest LOD.</summary>
    public string? RootOf(string part)
    {
        lock (_roots)
            if (_roots.TryGetValue(part, out var r)) return r;
        var root = Load(part, 2) is { } d ? WeaponAssembler.RootName(d.Drawable) : null;
        lock (_roots) _roots[part] = root;
        return root;
    }

    /// <summary>Colour picture of each geometry (splits the numbered geometries in place), or null without the material library.</summary>
    Dictionary<string, Texture>? Pictures(WeaponAssemblyResult r) => Materials?.Invoke() is { } lib
        ? (_colours ??= new SurfaceColours(TextureResolver, TexturesByHash)).Weapon(r.Drawable, lib.WeaponColours) : null;

    /// <summary>The viewer's piece of an assembled weapon (normal material path, bind pose).</summary>
    public PiecePack Preview(WeaponAssemblyResult r)
    {
        var pictures = Pictures(r);
        var piece = Gta6DrawableDecoder.BuildPiece(r.Drawable, TextureResolver, TexturesByHash, geometryAlbedo: g => pictures?.GetValueOrDefault(g.Name)!)
            ?? throw new InvalidDataException("The material builder returned no piece.");
        SeeThrough.DrawAfterSky(piece);
        // meshes follow the skeleton, so clips can move the bolt, the trigger and the magazine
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
    public string Export(WeaponAssemblyResult r, string model, int lod, string folder)
    {
        string safe = Vanta.Games.GTA6.Export.Gta6BlenderExport.SafeName(model);
        string dir = Path.Combine(folder, safe);
        Directory.CreateDirectory(dir);
        string glb = Path.Combine(dir, safe + ".glb");
        var pictures = Pictures(r);
        var stats = Gta6GltfConverter.ExportGlb(r.Drawable, glb, new Gta6GltfConverter.GlbExportOptions
        {
            Skin = true, TexturePng = TexturePng, TexturesByHash = TexturesByHash,
            GeometryPicture = g => pictures?.GetValueOrDefault(g.Name)!,
            SceneExtras = new Dictionary<string, object>
            {
                ["weapon"] = model,
                ["lod"] = lod,
                ["parts"] = r.Mounts.Select(m => $"{m.Part} on {m.SocketKey}").ToList(),
                ["assembled_by"] = "Vanta weapon assembly",
            },
        });
        var sb = new StringBuilder();
        sb.AppendLine(glb);
        sb.AppendLine($"{stats.Meshes} meshes, {stats.Vertices} vertices, {stats.Triangles} triangles, {stats.Joints} joints ({stats.SkinnedMeshes} skinned), {stats.Images} textures");
        foreach (var w in stats.Warnings) sb.AppendLine("warning: " + w);
        var report = WeaponAssembler.Report(r) + sb;
        File.WriteAllText(Path.Combine(dir, safe + ".assembly.txt"), report);
        return report;
    }
}
