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
/// assembly, preview and in-process export (GLB + strand hair GLB). Needs the game's packs.rpf and Vanta's index
/// (packs.json, data.json and the ped tables ped_models.json, texture_users.jsonl.gz, asset_drawables.json, built by
/// the setup's Build index). Which grooms are a character's hair is worked out from names and archive order
/// (<see cref="HairLinker"/>, kept beside the index); an imported hair_links.json is used instead when there is one.
/// </summary>
public sealed class NativePedLoader
{
    public Rpf9File Packs { get; }
    public PedIntegration Ped { get; }
    public PedPackIndex Index { get; }
    /// <summary>The hair asset to groom links; worked out on first use when none were imported (some seconds, once per index).</summary>
    public HairLinks? Hair
    {
        get { lock (_hairLock) return _hair ??= Worked(); }
    }
    /// <summary>The links of fur: an imported file may have those of people only.</summary>
    HairLinks? FurLinks
    {
        get { lock (_hairLock) return _fur ??= Hair is { } h && h.ByGuid.Values.Any(l => l.Any(x => x.Part == "animal")) ? h : Worked(); }
    }

    HairLinks? Worked()
    {
        if (_hairTried) return null;
        _hairTried = true;
        try { return Ped.GameDir is { } dir && Ped.IndexFile("packs.json") is { } packs ? HairLinker.Open(dir, packs) : null; }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or AggregateException) { _hairError = ex.GetBaseException().Message; return null; }
    }

    readonly object _hairLock = new();
    HairLinks? _hair, _fur;
    bool _hairTried;
    string? _hairError;
    public Func<ulong, Texture>? TextureResolver { get; init; }
    public Func<ulong, byte[]>? TexturePng { get; init; }
    public IReadOnlyDictionary<ulong, Rpf9FileEntry>? TexturesByHash { get; init; }

    readonly Dictionary<long, (Gta6DecodedDrawable Drawable, List<PedOwnBone> Own)> _decoded = new();
    readonly Dictionary<string, (Gta6DecodedSkeleton Skeleton, string Source)> _masters = new();
    readonly Dictionary<long, (Groom Groom, GroomCoat Coat)> _grooms = new();
    List<PedCatalogEntry>? _catalog;
    HairPresets? _hairPresets;
    string? _hairPresetsError;

    NativePedLoader(Rpf9File packs, PedIntegration ped, PedPackIndex index, HairLinks? hair)
    {
        Packs = packs; Ped = ped; Index = index; _hair = hair;
    }

    /// <summary>The loader, or null with the reason (no game folder, no archive index ...).</summary>
    public static NativePedLoader? TryCreate(string? gameDir, string? indexDir, Rpf9File? packs, out string reason,
        Func<ulong, Texture>? textures = null, Func<ulong, byte[]>? png = null, IReadOnlyDictionary<ulong, Rpf9FileEntry>? byHash = null)
    {
        reason = "";
        if (string.IsNullOrEmpty(gameDir) || !File.Exists(Path.Combine(gameDir, "packs.rpf")))
        {
            reason = "packs.rpf not found in the game folder.";
            return null;
        }
        var ped = new PedIntegration { GameDir = gameDir, IndexDir = indexDir };
        string? packsJson = ped.IndexFile("packs.json"), models = ped.IndexFile("ped_models.json");
        if (packsJson is null || models is null)
        {
            reason = "The ped index is not built yet (" + (packsJson is null ? "packs.rpf index" : "ped model table") +
                " missing). Open the setup (start Vanta with --setup) and click Build index.";
            return null;
        }
        if (packs is null)
        {
            packs = new Rpf9File(Path.Combine(gameDir, "packs.rpf"), "packs.rpf") { IsConsoleTiled = true };
            packs.ReadStructure();
        }
        var hl = ped.IndexFile("hair_links.json");
        return new NativePedLoader(packs, ped, PedPackIndex.Load(packsJson), hl is not null ? HairLinks.Load(hl) : null)
        {
            TextureResolver = textures, TexturePng = png, TexturesByHash = byHash,
        };
    }

    /// <summary>Colours of the materials without a colour texture (one cache for every ped).</summary>
    public SurfaceColours Colours => _colours ??= new SurfaceColours(TextureResolver, TexturesByHash, Ped.TintPalette);
    SurfaceColours? _colours;

    public List<PedCatalogEntry> Catalog() =>
        _catalog ??= PedCatalog.Build(Index.DrawableNames, table: PedModelTable.Load(Ped.IndexFile("ped_models.json")!));

    public Look LoadLook(string model)
    {
        var look = Ped.LoadLook(model);
        PutFaces(look);
        PutBodySkins(look);
        return look;
    }

    /// <summary>A face for the heads whose wardrobe item names none that is stored.</summary>
    void PutFaces(Look look)
    {
        if (TexturesByHash is null || Ped.GameDir is null || Ped.IndexFile("packs.json") is not { } packs) return;
        bool Stored(ulong h) => TexturesByHash.ContainsKey(h);
        var bare = look.Outfits.SelectMany(o => o.Parts).Where(p => p.Slot == "head"
            && !p.Skins.Any(s => ulong.TryParse(s.Albedo, System.Globalization.NumberStyles.HexNumber, null, out var h) && Stored(h))).ToList();
        if (bare.Count == 0) return;
        _faces ??= HeadSkins.Open(Ped.GameDir, packs);
        bool borrowed = false;
        foreach (var p in bare)
        {
            if (_faces.Choose(p.Drawable, Stored) is not { } face) continue;
            p.Skins = new() { (face.Skin.Albedo.ToString("x16"), face.Skin.Normal.ToString("x16")) };
            borrowed |= !face.Own;
        }
        if (borrowed) look.Note = (look.Note is null ? "" : look.Note + " ") + "The game files name no face picture for this head: that of a head of the same kind stands in.";
    }
    HeadSkins? _faces;

    /// <summary>How the game's outfits dress each drawable, or null when that cannot be read. Built once (a few seconds), then read from the index folder.</summary>
    public GarmentTable? Garments
    {
        get
        {
            if (_garments is null && !_garmentsFailed)
            {
                try
                {
                    _garments = Ped.IndexFile("packs.json") is { } packs
                        ? GarmentTable.Open(packs, () => Catalog().Where(e => e.Source == NativePedSource.OutfitList).Select(e => e.Model).ToList(), Ped.LoadLook) : null;
                }
                catch (Exception ex) when (ex is IOException or InvalidDataException or InvalidOperationException) { }
                _garmentsFailed = _garments is null;
            }
            return _garments;
        }
    }
    GarmentTable? _garments;
    bool _garmentsFailed;

    /// <summary>Whether one of the part's pictures is in the game files.</summary>
    public bool HasStoredSkin(LookPart p) => TexturesByHash is not null && p.Skins.Any(s =>
        ulong.TryParse(s.Albedo, System.Globalization.NumberStyles.HexNumber, null, out var h) && TexturesByHash.ContainsKey(h));

    /// <summary>The face pictures of a head: the game's for it, else those of a head of the same kind. Empty when there are none.</summary>
    public List<(string Albedo, string Normal)> FaceOf(string head)
    {
        if (TexturesByHash is null || Ped.GameDir is null || Ped.IndexFile("packs.json") is not { } packs) return new();
        _faces ??= HeadSkins.Open(Ped.GameDir, packs);
        return _faces.Choose(head, TexturesByHash.ContainsKey) is { } f ? new() { (f.Skin.Albedo.ToString("x16"), f.Skin.Normal.ToString("x16")) } : new();
    }

    /// <summary>Skin for the default hands and feet: that of a listed ped of the same body and, when there is one, the same ethnicity code.</summary>
    void PutBodySkins(Look look)
    {
        if (TexturesByHash is null) return;
        bool Bare(LookPart p) => p.Slot is "body upper" or "body lower" && !p.Skins.Any(Stored);
        bool Stored((string Albedo, string Normal) s) =>
            ulong.TryParse(s.Albedo, System.Globalization.NumberStyles.HexNumber, null, out var h) && TexturesByHash.ContainsKey(h);
        foreach (var o in look.Outfits)
        {
            var bare = o.Parts.Where(Bare).ToList();
            if (bare.Count == 0) continue;
            var code = o.Parts.FirstOrDefault(p => p.Slot == "head") is { } head ? HeadSkins.CodeOf(head.Drawable)?.Code : null;
            foreach (var p in bare)
            {
                if (!_bodySkins.TryGetValue((p.Drawable, code), out var skin))
                    _bodySkins[(p.Drawable, code)] = skin = BorrowSkin(p.Drawable, code, Stored);
                if (skin.Count > 0) p.Skins = skin;
            }
        }
    }
    readonly Dictionary<(string Drawable, string? Code), List<(string Albedo, string Normal)>> _bodySkins = new();

    /// <summary>Peds read, at most, to find a skin.</summary>
    const int SkinSearch = 40;

    List<(string Albedo, string Normal)> BorrowSkin(string drawable, string? code, Func<(string, string), bool> stored)
    {
        string fit = drawable.Split('_').FirstOrDefault(PedLook.IsFit) ?? "";
        List<(string, string)>? other = null;
        int read = 0;
        foreach (var e in Catalog().Where(e => e.Source == NativePedSource.OutfitList))
        {
            if (Index.DrawableNames.FirstOrDefault(n => n.StartsWith(e.Model + "_head_", StringComparison.Ordinal)) is not { } own
                || HeadSkins.CodeOf(own) is not { } c || !c.Code.StartsWith(fit, StringComparison.Ordinal)) continue;
            if (other is not null && c.Code != code) continue;
            if (++read > SkinSearch) break;
            Look look;
            try { look = Ped.LoadLook(e.Model); } catch (Exception ex) when (ex is InvalidOperationException or KeyNotFoundException or InvalidDataException) { continue; }
            var found = look.Outfits.SelectMany(o => o.Parts).FirstOrDefault(p => p.Drawable == drawable && p.Skins.Any(stored))?.Skins;
            if (found is null) continue;
            if (c.Code == code) return found;
            other ??= found;
        }
        return other ?? new();
    }

    public (Gta6DecodedDrawable Drawable, List<PedOwnBone> Own) Decode(long offset, string name)
    {
        if (_decoded.TryGetValue(offset, out var c)) return c;
        var (d1, d2) = Packs.LoadResourceSegments(offset);
        var d = Gta6DrawableDecoder.DecodeDrawable(d1, d2, name) ?? new Gta6DecodedDrawable { Name = name };
        var own = d.LayoutKind == "phys_scan" ? new List<PedOwnBone>() : PedOwnBones.Scan(d1);
        return _decoded[offset] = (d, own);
    }

    /// <summary>The master skeleton for a body fit (largest copy of the body fragment).</summary>
    public (Gta6DecodedSkeleton? Skeleton, string Source) Master(string? fit) => MasterOf(PedSkeletonSource.BodyFor(fit));

    (Gta6DecodedSkeleton? Skeleton, string Source) MasterOf(string body)
    {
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
    /// three: LOD high/mid/low) they are ranked by vertex count, then index count, then size, then offset;
    /// outside strict mode the entry at rank <paramref name="lod"/> is chosen and the part is Provisional.
    /// </summary>
    public List<PedComponent> Components(LookOutfit outfit, int lod, bool strict)
    {
        return outfit.Parts.Select(p => Component(p, lod, strict)).ToList();
    }

    /// <summary>One component: the part's same-name archive entries, ranked as LODs outside strict mode.</summary>
    public PedComponent Component(LookPart p, int lod, bool strict)
    {
        var cands = Index.Get(p.Drawable, "dr").Select(e => new PedPartCandidate(e.Id, "packs.rpf", e.Offset, p.Drawable)).ToList();
        var c = new PedComponent(p, cands);
        if (p.Strands) c.Note = "strand hair: its mesh is a placeholder; the strands come from the groom";
        else if (cands.Count > 1 && !strict) RankChoose(c, lod);
        return c;
    }

    public void RankChoose(PedComponent c, int lod)
    {
        var ranked = Rank(c.Candidates, c.Part.Drawable);
        int at = Math.Clamp(lod, 0, ranked.Count - 1);
        c.ChooseByRank(ranked[at].Entry, $"LOD rank {at + 1} of {ranked.Count} same-name entries by vertex count ({ranked[at].Vertices} vertices)");
    }

    /// <summary>Same-name entries ranked as LODs: vertices, indices, size, offset.</summary>
    List<(PedPartCandidate Entry, long Vertices)> Rank(IReadOnlyList<PedPartCandidate> cands, string name) =>
        cands.Select(x =>
        {
            var d = Decode(x.Offset, x.Name).Drawable;
            return (x, V: d.Geometries.Sum(g => (long)g.Positions.Length), I: d.Geometries.Sum(g => (long)g.Indices.Length));
        }).OrderByDescending(t => t.V).ThenByDescending(t => t.I).ThenByDescending(t => Index.Get(name, "dr").FirstOrDefault(e => e.Offset == t.x.Offset)?.USize ?? 0)
          .ThenBy(t => t.x.Offset).Select(t => (t.x, t.V)).ToList();

    /// <summary>True when packs.rpf has a drawable of that name.</summary>
    public bool HasDrawable(string name) => Index.Get(name, "dr").Count > 0;

    /// <summary>Drawable names of packs.rpf (lower case as the index gives them).</summary>
    public IEnumerable<string> DrawableNames => Index.DrawableNames;

    public PedAssemblyResult Assemble(string model, string? fit, IReadOnlyList<PedComponent> components, int lod = 0, bool hides = true)
    {
        var (master, source) = MasterOf(PedSkeletonSource.For(model, fit));
        var inputs = new List<PedPartInput>();
        // strand parts are drawn as strands (groom), never as their placeholder mesh
        var worn = components.Where(c => c.Enabled && c.Chosen is not null && !c.Part.Strands).ToList();
        var twins = hides ? PedHides.CullTwins(worn.Select(c => c.Part).ToList(), HasDrawable) : new Dictionary<string, string>();
        foreach (var c in components)
        {
            c.DrawnAs = null;
            if (c.Chosen is not { } ch || c.Part.Strands) continue;
            long offset = ch.Offset;
            if (c.Enabled && twins.TryGetValue(c.Part.Drawable, out var twin))
            {
                var tc = Index.Get(twin, "dr").Select(e => new PedPartCandidate(e.Id, "packs.rpf", e.Offset, twin)).ToList();
                var ranked = Rank(tc, twin);
                if (ranked.Count > 0) { offset = ranked[Math.Clamp(lod, 0, ranked.Count - 1)].Entry.Offset; c.DrawnAs = twin; }
            }
            var (d, own) = Decode(offset, c.Part.Drawable);
            if (d.Geometries.Count == 0) { c.Note = $"unresolved: {ch.ResourceId} has no decodable geometry"; continue; }
            inputs.Add(new PedPartInput(c, d, own));
        }
        var r = PedAssembler.Assemble(model, master, inputs, new PedAssemblyOptions { ApplyHides = hides });
        r.MasterSkeleton = source;
        return r;
    }

    /// <summary>The hair colour presets of data.rpf (loaded once), or null with <see cref="HairPresetsError"/>.</summary>
    public HairPresets? HairColours()
    {
        if (_hairPresets is not null || _hairPresetsError is not null) return _hairPresets;
        try
        {
            var data = Path.Combine(Ped.GameDir!, "data.rpf");
            var index = Ped.IndexFile("data.json");
            if (!File.Exists(data) || index is null) { _hairPresetsError = "data.rpf or its archive index not found"; return null; }
            _hairPresets = HairPresets.LoadFromData(data, index);
            if (_hairPresets.Presets.Count == 0) { _hairPresetsError = "no hair colour preset found in data.rpf"; _hairPresets = null; }
        }
        catch (Exception ex) { _hairPresetsError = ex.Message; }
        return _hairPresets;
    }

    public string? HairPresetsError => _hairPresetsError;

    /// <summary>
    /// Strand hair of the outfit's strand parts: groom resources from hair_links.json, grown with <see cref="Groom.Coat"/>,
    /// coloured by the slot's hair colour preset (<see cref="HairPresets.ForSlot"/>, or <paramref name="colourOverride"/> for every slot).
    /// Only enabled strand parts are grown.
    /// </summary>
    public (List<HairPiece> Pieces, List<string> Report) HairPieces(Look look, LookOutfit outfit, IReadOnlyList<PedComponent> components, uint? colourOverride = null,
        PedAssemblyResult? body = null, int most = int.MaxValue)
    {
        if (PedLook.IsAnimal(look.Model)) return FurPieces(components, body, most);
        var pieces = new List<HairPiece>();
        var report = new List<string>();
        if (!components.Any(x => x.Part.Strands && x.Enabled)) return (pieces, report);
        if (Hair is null) { report.Add("no strand hair: the links between hair and grooms could not be worked out" + (_hairError is null ? "" : $" ({_hairError})")); return (pieces, report); }
        var seen = new HashSet<long>();
        var presets = components.Any(x => x.Part.Strands && x.Enabled) ? HairColours() : null;
        if (presets is null && components.Any(x => x.Part.Strands && x.Enabled)) report.Add($"hair colour: stand-in ({HairPresetsError})");
        foreach (var c in components.Where(x => x.Part.Strands && x.Enabled))
        {
            var colour = presets is null ? null : colourOverride is uint ov ? presets.Pick(ov) : presets.ForSlot(outfit, c.Part.Slot);
            if (presets is not null && colour is null) report.Add($"{c.Part.Drawable}: no hair colour preset for slot {c.Part.Slot}: stand-in colour");
            var link = Hair.Resolve(c.Part.Guid, c.Part.Drawable, look.Fit);
            if (link is null) { report.Add($"{c.Part.Drawable}: no groom link"); continue; }
            foreach (var off in link.Value.Link.Grooms)
            {
                if (!seen.Add(off)) continue;
                try
                {
                    if (!_grooms.TryGetValue(off, out var gc))
                    {
                        var g0 = ReadGroom(off);
                        gc = _grooms[off] = (g0, g0.Coat(1f));
                    }
                    var piece = HairPiece.FromGroom(gc.Groom, gc.Coat, c.Part.Slot, off, link.Value.Link.Placeholder);
                    if (colour is not null) piece.ApplyColour(colour);
                    pieces.Add(piece);
                    report.Add($"{piece.Name}: {piece.Strands} strands x {piece.K} points (link by {link.Value.By}, confidence {link.Value.Link.Confidence:0.##}{(Hair.Exact ? ", exact table" : "")}); colour {piece.ColourSource}");
                }
                catch (Exception ex) { report.Add($"groom packs.rpf@{off:x}: {ex.Message}"); }
            }
        }
        return (pieces, report);
    }

    Groom ReadGroom(long off)
    {
        var res = PedResource.Load(Path.Combine(Ped.GameDir!, "packs.rpf"), off);
        return Groom.Parse(res.Sys, res.Gfx);
    }

    /// <summary>
    /// The fur of an animal. Its strands grow from vertices of the skin: that tells whether a groom is really of this animal
    /// (the links are deductions), what the strand moves with, and its colour, which is that of the coat at its root.
    /// </summary>
    (List<HairPiece> Pieces, List<string> Report) FurPieces(IReadOnlyList<PedComponent> components, PedAssemblyResult? body, int most)
    {
        var pieces = new List<HairPiece>();
        var report = new List<string>();
        var parts = components.Where(x => x.Part.Strands).ToList();
        if (!parts.Any(x => x.Enabled) || body is null) return (pieces, report);
        if (FurLinks is not { } links) { report.Add("no fur: the links between fur and grooms could not be worked out" + (_hairError is null ? "" : $" ({_hairError})")); return (pieces, report); }
        var fur = new FurSkin(body.Drawable);
        var read = new Dictionary<long, (Groom Groom, int[]? Roots)?>();
        (Groom Groom, int[]? Roots)? Of(long off)
        {
            if (read.TryGetValue(off, out var had)) return had;
            try { var g = ReadGroom(off); return read[off] = (g, fur.Roots(g)); }
            catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or IndexOutOfRangeException) { report.Add($"groom packs.rpf@{off:x}: {ex.Message}"); return read[off] = null; }
        }
        bool Fits(long off) => Of(off) is { Roots: not null };
        var linked = new List<(PedComponent Part, string By, long Off)>();
        foreach (var c in parts)
        {
            if (links.Resolve(c.Part.Guid, c.Part.Drawable, null) is not { } link) { report.Add($"{c.Part.Drawable}: no groom link"); continue; }
            foreach (var off in link.Link.Grooms) if (linked.All(l => l.Off != off)) linked.Add((c, link.By, off));
        }
        if (2 * linked.Count(l => Fits(l.Off)) < linked.Count && links.Around(linked.Select(l => l.Off).ToList(), Fits) is { } near)
        {
            // the parts share them out in the order of their names, which is that of the grooms
            var order = linked.Select(l => l.Part).OrderBy(p => p.Part.Drawable, StringComparer.Ordinal).ToList();
            linked = near.Select((off, k) => (order[k * order.Count / near.Count], "the skin it grows from", off)).ToList();
        }
        var found = new List<(PedComponent Part, string By, long Off, Groom Groom, int[] Roots)>();
        foreach (var (c, by, off) in linked.Where(l => l.Part.Enabled))
            if (Of(off) is { } g)
            {
                if (g.Roots is { } roots) found.Add((c, by, off, g.Groom, roots));
                else report.Add($"groom packs.rpf@{off:x}: left out, it does not grow from this skin");
            }
        float share = Math.Min(1f, most / (float)Math.Max(1, found.Sum(f => (long)f.Groom.StoredStrands)));
        var coats = Colours.Coats(body);
        foreach (var (c, by, off, g, roots) in found)
        {
            var coat = g.Coat(share);
            var piece = HairPiece.FromGroom(g, coat, c.Part.Slot, off, c.Part.Drawable);
            fur.Grow(piece, coat, roots, coats);
            pieces.Add(piece);
            report.Add($"{piece.Name}: {piece.Strands} of {g.StoredStrands} strands x {piece.K} points (link by {by}); colour {piece.ColourSource}");
        }
        return (pieces, report);
    }

    /// <summary>Write &lt;folder&gt;/&lt;model&gt;/&lt;model&gt;.glb (+ .hair.glb). Returns the report.</summary>
    public string Export(PedAssemblyResult assembled, Look look, LookOutfit outfit, IReadOnlyList<PedComponent> components, string folder, bool hair = true,
        uint? hairColour = null, Gta6GltfConverter.GlbAnimation? animation = null, IDictionary<string, object>? extras = null, string suffix = "")
    {
        string safe = Vanta.Games.GTA6.Export.Gta6BlenderExport.SafeName(assembled.Drawable.Name);
        string dir = Path.Combine(folder, safe);
        Directory.CreateDirectory(dir);
        string glb = Path.Combine(dir, Vanta.Games.GTA6.Export.Gta6BlenderExport.SafeName(safe + suffix) + ".glb");
        var sceneExtras = new Dictionary<string, object>
            {
                ["outfit"] = look.Model,
                ["outfit_id"] = outfit.Id,
                ["outfit_label"] = outfit.Label,
                ["hidden_triangles"] = assembled.Parts.Sum(p => p.HiddenTriangles),
                ["parts"] = assembled.Parts.Select(p => p.Drawable).ToList(),
                ["evidence"] = assembled.Parts.Select(p => $"{p.Drawable}: {p.EvidenceText}").ToList(),
                ["master_skeleton"] = assembled.MasterSkeleton,
                ["assembled_by"] = "Vanta native ped assembly",
            };
        foreach (var kv in extras ?? new Dictionary<string, object>()) sceneExtras[kv.Key] = kv.Value;
        var pictures = Colours.Ped(assembled.Drawable, assembled.ShaderParts);
        var stats = Gta6GltfConverter.ExportGlb(assembled.Drawable, glb, new Gta6GltfConverter.GlbExportOptions
        {
            Skin = true, TexturePng = TexturePng, TexturesByHash = TexturesByHash, Animation = animation,
            GeometryPicture = g => pictures.GetValueOrDefault(g.Name)!,
            SceneExtras = sceneExtras,
        });
        var sb = new StringBuilder();
        sb.AppendLine(glb);
        sb.AppendLine($"{stats.Meshes} meshes, {stats.Vertices} vertices, {stats.Triangles} triangles, {stats.Joints} joints ({stats.SkinnedMeshes} skinned), {stats.Images} textures");
        if (animation is not null) sb.AppendLine($"animation {animation.Name}: {stats.AnimationChannels} channels, {animation.Times.Length} keys");
        if (hair)
        {
            var (pieces, rep) = HairPieces(look, outfit, components, hairColour, assembled);
            if (pieces.Count > 0)
            {
                string hg = Path.Combine(dir, safe + ".hair.glb");
                int points = HairGlb.Write(hg, assembled.Drawable.Name, pieces);
                sb.AppendLine(hg);
                sb.AppendLine($"{pieces.Count} groom pieces, {pieces.Sum(p => p.Strands)} strands, {points} points; colour: " +
                    string.Join(", ", pieces.Select(p => p.ColourSource).Distinct()));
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
                (p.HiddenTriangles > 0 ? $" ({p.HiddenTriangles} hidden)" : "") +
                (p.Notes.Count > 0 ? "; " + string.Join("; ", p.Notes) : ""));
        foreach (var w in r.Warnings) sb.AppendLine("warning: " + w);
        return sb.ToString();
    }
}
