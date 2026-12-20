using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.Integration.Ped;
using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6;

/// <summary>
/// Native ped data path: list (catalog), look (wardrobe outfits), parts (archive entries, LOD ranking, own bones),
/// assembly, preview and in-process export (GLB + strand hair GLB). Needs the game's packs.rpf and the SixNG index
/// (packs.json, ped_models.json, texture_users, data.json; hair_links.json for strand hair).
/// </summary>
public sealed class NativePedLoader
{
    public Rpf9File Packs { get; }
    public PedIntegration Ped { get; }
    public PedPackIndex Index { get; }
    public HairLinks? Hair { get; }
    public Func<ulong, Texture>? TextureResolver { get; init; }
    public Func<ulong, byte[]>? TexturePng { get; init; }
    public IReadOnlyDictionary<ulong, Rpf9FileEntry>? TexturesByHash { get; init; }

    readonly Dictionary<long, (Gta6DecodedDrawable Drawable, List<PedOwnBone> Own)> _decoded = new();
    readonly Dictionary<string, (Gta6DecodedSkeleton Skeleton, string Source)> _masters = new();
    List<PedCatalogEntry>? _catalog;

    NativePedLoader(Rpf9File packs, PedIntegration ped, PedPackIndex index, HairLinks? hair)
    {
        Packs = packs; Ped = ped; Index = index; Hair = hair;
    }

    /// <summary>The loader, or null with the reason (no game folder, no SixNG index ...).</summary>
    public static NativePedLoader? TryCreate(string? gameDir, string? indexDir, Rpf9File? packs, out string reason,
        Func<ulong, Texture>? textures = null, Func<ulong, byte[]>? png = null, IReadOnlyDictionary<ulong, Rpf9FileEntry>? byHash = null)
    {
        reason = "";
        if (string.IsNullOrEmpty(gameDir) || !File.Exists(Path.Combine(gameDir, "packs.rpf")))
        {
            reason = "packs.rpf not found in the game folder.";
            return null;
        }
        if (string.IsNullOrEmpty(indexDir) || !File.Exists(Path.Combine(indexDir, "packs.json")) || !File.Exists(Path.Combine(indexDir, "ped_models.json")))
        {
            reason = "The SixNG index (work\\index: packs.json, ped_models.json) was not found. Set SIXNG_INDEX, or GTA6.SixngDumps next to tools\\SixNG.";
            return null;
        }
        if (packs is null)
        {
            packs = new Rpf9File(Path.Combine(gameDir, "packs.rpf"), "packs.rpf") { IsConsoleTiled = true };
            packs.ReadStructure();
        }
        var ped = new PedIntegration { GameDir = gameDir, IndexDir = indexDir };
        var hl = Path.Combine(indexDir, "hair_links.json");
        return new NativePedLoader(packs, ped, PedPackIndex.Load(Path.Combine(indexDir, "packs.json")), File.Exists(hl) ? HairLinks.Load(hl) : null)
        {
            TextureResolver = textures, TexturePng = png, TexturesByHash = byHash,
        };
    }

    public List<PedCatalogEntry> Catalog() =>
        _catalog ??= PedCatalog.Build(Index.DrawableNames, PedLook.LoadModels(Path.Combine(Ped.IndexDir!, "ped_models.json")));

    public Look LoadLook(string model) => Ped.LoadLook(model);

    public (Gta6DecodedDrawable Drawable, List<PedOwnBone> Own) Decode(long offset, string name)
    {
        if (_decoded.TryGetValue(offset, out var c)) return c;
        var (d1, d2) = Packs.LoadResourceSegments(offset);
        var d = Gta6DrawableDecoder.DecodeDrawable(d1, d2, name) ?? new Gta6DecodedDrawable { Name = name };
        var own = d.LayoutKind == "phys_scan" ? new List<PedOwnBone>() : PedOwnBones.Scan(d1);
        return _decoded[offset] = (d, own);
    }

    /// <summary>The master skeleton for a body fit (largest copy of the body fragment, as SixNG pedskel does).</summary>
    public (Gta6DecodedSkeleton? Skeleton, string Source) Master(string? fit)
    {
        var body = PedSkeletonSource.BodyFor(fit);
        if (_masters.TryGetValue(body, out var m)) return m;
        var entries = Index.Get(body, "ft");
        if (entries.Count == 0) return (null, $"{body}: not in packs.rpf");
        var e = entries.OrderByDescending(x => x.USize).ThenBy(x => x.Offset).First();
        var (d1, _) = Packs.LoadResourceSegments(e.Offset);
        var sk = Gta6SkeletonDecoder.DecodeSkeleton(d1, body);
        if (sk is null) return (null, $"{body}: no skeleton in {e.Id}");
        return _masters[body] = (sk, $"{body} ({e.Id}, largest of {entries.Count} same-name entries; {sk.Bones.Count} bones)");
    }

    /// <summary>
    /// Components of an outfit: each part's same-name archive entries. With several entries (packs ped parts normally have
    /// three: LOD high/mid/low) they are ranked by vertex count, then index count, then size, then offset (SixNG
    /// rank_entries_lods); outside strict mode the entry at rank <paramref name="lod"/> is chosen and the part is Provisional.
    /// </summary>
    public List<PedComponent> Components(LookOutfit outfit, int lod, bool strict)
    {
        var list = new List<PedComponent>();
        foreach (var p in outfit.Parts)
        {
            var cands = Index.Get(p.Drawable, "dr").Select(e => new PedPartCandidate(e.Id, "packs.rpf", e.Offset, p.Drawable)).ToList();
            var c = new PedComponent(p, cands);
            if (p.Strands) { c.Enabled = false; c.Note = "strand hair: its mesh is a placeholder; the strands come from the groom (hair export)"; }
            if (cands.Count > 1 && !strict) RankChoose(c, lod);
            list.Add(c);
        }
        return list;
    }

    public void RankChoose(PedComponent c, int lod)
    {
        var ranked = c.Candidates.Select(x =>
        {
            var d = Decode(x.Offset, x.Name).Drawable;
            return (x, V: d.Geometries.Sum(g => (long)g.Positions.Length), I: d.Geometries.Sum(g => (long)g.Indices.Length));
        }).OrderByDescending(t => t.V).ThenByDescending(t => t.I).ThenByDescending(t => Index.Get(c.Part.Drawable, "dr").FirstOrDefault(e => e.Offset == t.x.Offset)?.USize ?? 0)
          .ThenBy(t => t.x.Offset).ToList();
        int at = Math.Clamp(lod, 0, ranked.Count - 1);
        c.ChooseByRank(ranked[at].x, $"LOD rank {at + 1} of {ranked.Count} same-name entries by vertex count ({ranked[at].V} vertices)");
    }

    public PedAssemblyResult Assemble(string model, string? fit, IReadOnlyList<PedComponent> components)
    {
        var (master, source) = Master(fit);
        var inputs = new List<PedPartInput>();
        foreach (var c in components)
        {
            if (c.Chosen is not { } ch) continue;
            var (d, own) = Decode(ch.Offset, c.Part.Drawable);
            if (d.Geometries.Count == 0) { c.Note = $"unresolved: {ch.ResourceId} has no decodable geometry"; continue; }
            inputs.Add(new PedPartInput(c, d, own));
        }
        var r = PedAssembler.Assemble(model, master, inputs);
        r.MasterSkeleton = source;
        return r;
    }

    /// <summary>Strand hair of the outfit's strand parts: groom resources from hair_links.json, grown with <see cref="Groom.Coat"/>.</summary>
    public (List<HairPiece> Pieces, List<string> Report) HairPieces(Look look, IReadOnlyList<PedComponent> components)
    {
        var pieces = new List<HairPiece>();
        var report = new List<string>();
        if (Hair is null) { report.Add("hair_links.json not in the SixNG index: no strand hair"); return (pieces, report); }
        var seen = new HashSet<long>();
        foreach (var c in components.Where(x => x.Part.Strands))
        {
            var link = Hair.Resolve(c.Part.Guid, c.Part.Drawable, look.Fit);
            if (link is null) { report.Add($"{c.Part.Drawable}: no groom link"); continue; }
            foreach (var off in link.Value.Link.Grooms)
            {
                if (!seen.Add(off)) continue;
                try
                {
                    var res = PedResource.Load(Path.Combine(Ped.GameDir!, "packs.rpf"), off);
                    var g = Groom.Parse(res.Sys, res.Gfx);
                    var coat = g.Coat(1f);
                    var piece = HairPiece.FromGroom(g, coat, c.Part.Slot, off, link.Value.Link.Placeholder);
                    pieces.Add(piece);
                    report.Add($"{piece.Name}: {piece.Strands} strands x {piece.K} points (link by {link.Value.By}, confidence {link.Value.Link.Confidence:0.##}{(Hair.Exact ? ", exact table" : "")})");
                }
                catch (Exception ex) { report.Add($"groom packs.rpf@{off:x}: {ex.Message}"); }
            }
        }
        return (pieces, report);
    }

    /// <summary>Write &lt;folder&gt;/&lt;model&gt;/&lt;model&gt;.glb (+ .hair.glb). Returns the report.</summary>
    public string Export(PedAssemblyResult assembled, Look look, IReadOnlyList<PedComponent> components, string folder, bool hair = true)
    {
        string safe = Vanta.Games.GTA6.Export.Gta6BlenderExport.SafeName(assembled.Drawable.Name);
        string dir = Path.Combine(folder, safe);
        Directory.CreateDirectory(dir);
        string glb = Path.Combine(dir, safe + ".glb");
        var stats = Gta6GltfConverter.ExportGlb(assembled.Drawable, glb, new Gta6GltfConverter.GlbExportOptions
        {
            Skin = true, TexturePng = TexturePng, TexturesByHash = TexturesByHash,
            SceneExtras = new Dictionary<string, object>
            {
                ["outfit"] = look.Model,
                ["parts"] = assembled.Parts.Select(p => p.Drawable).ToList(),
                ["evidence"] = assembled.Parts.Select(p => $"{p.Drawable}: {p.EvidenceText}").ToList(),
                ["master_skeleton"] = assembled.MasterSkeleton,
                ["assembled_by"] = "Vanta native ped assembly",
            },
        });
        var sb = new StringBuilder();
        sb.AppendLine(glb);
        sb.AppendLine($"{stats.Meshes} meshes, {stats.Vertices} vertices, {stats.Triangles} triangles, {stats.Joints} joints ({stats.SkinnedMeshes} skinned), {stats.Images} textures");
        if (hair)
        {
            var (pieces, rep) = HairPieces(look, components);
            if (pieces.Count > 0)
            {
                string hg = Path.Combine(dir, safe + ".hair.glb");
                int points = HairGlb.Write(hg, assembled.Drawable.Name, pieces);
                sb.AppendLine(hg);
                sb.AppendLine($"{pieces.Count} groom pieces, {pieces.Sum(p => p.Strands)} strands, {points} points (colour: stand-in, the game's hair ramps are not ported)");
            }
            foreach (var r in rep) sb.AppendLine("hair: " + r);
        }
        foreach (var w in stats.Warnings.Concat(assembled.Warnings)) sb.AppendLine("warning: " + w);
        File.WriteAllText(Path.Combine(dir, safe + ".assembly.txt"), Report(assembled) + Environment.NewLine + sb);
        return sb.ToString();
    }

    public static string Report(PedAssemblyResult r)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"master skeleton: {r.MasterSkeleton}");
        sb.AppendLine($"union skeleton: {r.Drawable.Skeleton?.Bones.Count ?? 0} bones ({r.AddedBones.Count} helper bones from parts)");
        foreach (var p in r.Parts)
            sb.AppendLine($"[{p.Evidence}] {p.Slot}: {p.Drawable} - {p.EvidenceText}; {p.Geometries} geometries, {p.Triangles} triangles" +
                (p.Notes.Count > 0 ? "; " + string.Join("; ", p.Notes) : ""));
        foreach (var w in r.Warnings) sb.AppendLine("warning: " + w);
        return sb.ToString();
    }
}
