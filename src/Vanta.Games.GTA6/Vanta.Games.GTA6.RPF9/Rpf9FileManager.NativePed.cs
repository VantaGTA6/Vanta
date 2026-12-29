using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Anim;
using Vanta.Games.GTA6.Integration.Ped;
using Vanta.Games.GTA6.Integration.Index;

namespace Vanta.Games.GTA6.RPF9;

/// <summary>Native ped list, assembly and export for the Explorer's ped panel.</summary>
public partial class Rpf9FileManager : INativePedProvider
{
    NativePedLoader _pedLoader;
    string _pedUnavailable;

    NativePedLoader PedLoader()
    {
        if (_pedLoader != null || _pedUnavailable != null) return _pedLoader;
        string index = PedIntegration.Instance?.IndexDir;
        var packs = AllArchives.OfType<Rpf9File>().FirstOrDefault(a => string.Equals(Path.GetFileName(a.Path), "packs.rpf", StringComparison.OrdinalIgnoreCase));
        _pedLoader = NativePedLoader.TryCreate(Folder, index, packs, out var why,
            TexturesByHash.Count > 0 ? TryLoadTextureByHash : null, TexturesByHash.Count > 0 ? TryGetTexturePng : null, TexturesByHash);
        if (_pedLoader == null)
        {
            if (packs == null && (AllArchives == null || AllArchives.Count == 0))
            { _pedLastWhy = "game archives are still loading; try again when the Explorer has finished"; return null; } // not cached
            _pedUnavailable = why;
        }
        return _pedLoader;
    }

    string _pedLastWhy;

    public string NativePedsUnavailableReason => PedLoader() == null ? _pedUnavailable ?? _pedLastWhy : null;

    public IReadOnlyList<NativePedListItem> ListNativePeds() =>
        PedLoader()?.Catalog().Select(e => new NativePedListItem(e.Model, e.GroupLabel, e.OutfitCount, e.DrawableCount, e.Source)).ToList()
        ?? (IReadOnlyList<NativePedListItem>)Array.Empty<NativePedListItem>();

    public NativePedSession OpenNativePed(string model) =>
        new Gta6NativePedSession(PedLoader() ?? throw new InvalidOperationException(_pedUnavailable ?? _pedLastWhy), this, model);

    public NativePedSession OpenNativeLook(string path) =>
        Gta6NativePedSession.OpenLook(PedLoader() ?? throw new InvalidOperationException(_pedUnavailable ?? _pedLastWhy), this, path);
}

/// <summary>A native ped open in the ped panel: one look, the parts of the current outfit and their choices.</summary>
public sealed partial class Gta6NativePedSession : NativePedSession
{
    readonly NativePedLoader _loader;
    readonly FileManager _manager;
    readonly Look _look;
    int _outfit;
    List<PedComponent> _components = new();
    List<NativePedPartView> _views = new();
    int _lodBuilt = -1;
    bool _strictBuilt;
    List<(uint Name, NativePedHairColour View)> _hairColours;
    Dictionary<string, List<string>> _bySlot;

    public Gta6NativePedSession(NativePedLoader loader, FileManager manager, string model)
    {
        _loader = loader;
        _manager = manager;
        _look = loader.LoadLook(model);
        LoadOutfit(0);
    }

    public override string Model => _look.Model;
    public override IReadOnlyList<string> Outfits => _look.Outfits.Select((o, i) => $"{i + 1}: {o.Label}{(string.IsNullOrEmpty(o.Id) ? "" : $" ({o.Id})")}").ToList();
    public override int Outfit { get => _outfit; set => LoadOutfit(value); }
    public override IReadOnlyList<NativePedPartView> Parts => _views;
    public override float BodyScale => UsualScale(_look.Outfits.Select(o => (float)o.Scale));

    /// <summary>The scale most outfits of a model state; a few (0, 0.25 ...) are not body sizes. 1 when none says.</summary>
    internal static float UsualScale(IEnumerable<float> scales) =>
        scales.Where(s => s > 0f).GroupBy(s => s).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault(1f);

    LookOutfit CurrentOutfit => _look.Outfits[_outfit];

    public override string LookNotes
    {
        get
        {
            var o = CurrentOutfit;
            var sb = new StringBuilder();
            if (_look.Note != null) sb.AppendLine(_look.Note);
            sb.AppendLine($"body fit {_look.Fit ?? "?"}; outfit scale {o.Scale:0.###} (not applied){(o.BodyShape != null ? $"; body shape preset {o.BodyShape} (not applied)" : "")}");
            foreach (var u in o.Unresolved) sb.AppendLine("unresolved: " + u);
            foreach (var n in o.NotShown) sb.AppendLine("not shown: " + n);
            return sb.ToString();
        }
    }

    void LoadOutfit(int i)
    {
        _outfit = Math.Clamp(i, 0, _look.Outfits.Count - 1);
        _components = _loader.Components(CurrentOutfit, Lod, Strict);
        _lodBuilt = Lod; _strictBuilt = Strict;
        _views = _components.Select(c => View(c, "outfit")).ToList();
        SyncViews();
    }

    static NativePedPartView View(PedComponent c, string origin) => new()
    {
        Slot = c.Part.Slot, Drawable = c.Part.Drawable, Strands = c.Part.Strands, Enabled = c.Enabled, Origin = origin, Dye = c.Part.Dye,
        Candidates = c.Candidates.Select((x, k) => new NativePedCandidateView(x.ResourceId, $"{k + 1}: {x.ResourceId}")).ToList(),
    };

    void SyncViews()
    {
        for (int i = 0; i < _components.Count; i++)
        {
            var c = _components[i]; var v = _views[i];
            v.Evidence = c.Evidence.ToString();
            v.EvidenceText = c.EvidenceText;
            v.ChosenCandidate = c.Chosen == null ? -1 : c.Candidates.IndexOf(c.Chosen);
        }
    }

    /// <summary>Apply the panel's edits (enabled, candidate, tint row) and the LOD / strict settings to the components.</summary>
    void ApplyViews()
    {
        bool redoRanks = Lod != _lodBuilt || Strict != _strictBuilt;
        for (int i = 0; i < _components.Count; i++)
        {
            var c = _components[i]; var v = _views[i];
            c.Enabled = v.Enabled;
            c.TintRow = v.TintRow;
            int cur = c.Chosen == null ? -1 : c.Candidates.IndexOf(c.Chosen);
            if (v.ChosenCandidate >= 0 && v.ChosenCandidate < c.Candidates.Count && v.ChosenCandidate != cur)
                c.Choose(c.Candidates[v.ChosenCandidate]);
            else if (redoRanks && !c.UserChose && c.Candidates.Count > 1 && !c.Part.Strands)
            {
                c.ClearChoice();
                if (!Strict) _loader.RankChoose(c, Lod);
            }
        }
        _lodBuilt = Lod; _strictBuilt = Strict;
    }

    /// <summary>The outfit as worn now (its parts replaced by the session's components' parts), for the hair colour lookup.</summary>
    LookOutfit Worn()
    {
        var o = CurrentOutfit;
        return new LookOutfit
        {
            Id = o.Id, OutfitType = o.OutfitType, Label = o.Label, Scale = o.Scale, BodyShape = o.BodyShape, StrandColours = o.StrandColours,
            Parts = _components.Select(c => c.Part).ToList(), Unresolved = o.Unresolved, NotShown = o.NotShown, Variations = o.Variations,
        };
    }

    PedAssemblyResult AssembleNow()
    {
        ApplyViews();
        var r = _loader.Assemble(_look.Model, _look.Fit, _components, Lod, HideCovered);
        SyncViews();
        foreach (var v in _views) { v.HiddenTriangles = 0; if (!v.Strands) v.Notes = ""; }
        foreach (var (p, v) in r.Parts.Select(p => (p, _views.FirstOrDefault(x => x.Drawable == p.Drawable))))
            if (v != null) { v.TintRows = p.TintRows; v.Notes = string.Join("; ", p.Notes); v.HiddenTriangles = p.HiddenTriangles; }
        return r;
    }

    /// <summary>Strands of fur grown for the view: more would only be skipped when they are drawn.</summary>
    const int FurShown = 60_000;

    uint? HairOverride => HairColour >= 0 && HairColours.Count > HairColour ? _hairColours[HairColour].Name : null;

    public override (PiecePack Pack, string Report) Build()
    {
        var r = AssembleNow();
        List<HairPiece> hair = null;
        var hairReport = new List<string>();
        if (ShowHair && _components.Any(c => c.Part.Strands && c.Enabled))
        {
            var (pieces, rep) = _loader.HairPieces(_look, Worn(), _components, HairOverride, r, FurShown);
            hair = pieces;
            hairReport = rep;
            foreach (var v in _views.Where(v => v.Strands))
                v.Notes = string.Join("; ", pieces.Where(p => p.Slot == v.Slot).Select(p => $"{p.Strands} strands, colour {p.ColourSource}"));
        }
        var (pack, stats) = NativePedPreview.Build(r, _loader.TextureResolver, _loader.TexturesByHash, hair, _loader.Colours);
        (_manager as Rpf9FileManager)?.RememberWardrobe(pack, _look.Resource);
        var report = NativePedLoader.Report(r) +
            $"preview: {stats.Meshes} meshes ({stats.Skinned} skinned, {stats.Static} in bind pose), {stats.DroppedInfluences} dropped influences; " +
            $"{r.Parts.Sum(p => p.HiddenTriangles)} triangles hidden under worn parts{(HideCovered ? "" : " (hiding off)")}" + Environment.NewLine +
            (hair != null ? $"hair: {stats.HairStrandsShown} of {stats.HairStrands} strands drawn as ribbons (preview stand-in for the strand renderer)" + Environment.NewLine : "") +
            string.Join(Environment.NewLine, hairReport.Select(h => "hair: " + h).Concat(stats.Warnings.Select(w => "warning: " + w)));
        return (pack, report);
    }

    public override string Export(string folder)
    {
        var r = AssembleNow();
        return NativePedLoader.Report(r) + _loader.Export(r, _look, Worn(), _components, folder, ShowHair, HairOverride);
    }

    public override string Export(string folder, GameArchiveFileInfo clipDictionary, int clip)
    {
        if (_manager is not Rpf9FileManager rm) throw new NotSupportedException("Clips need the GTA VI archives.");
        var r = AssembleNow();
        var skel = r.Drawable.Skeleton ?? throw new InvalidDataException("The assembled ped has no skeleton.");
        var d = rm.LoadClipDictionary(clipDictionary);
        var c = NativeClipPlayback.ClipAt(d, clip);
        var anim = NativeClipPlayback.Sample(d, c, skel, 30f, d.Name);
        return NativePedLoader.Report(r) + _loader.Export(r, _look, Worn(), _components, folder, ShowHair, HairOverride, anim,
            new Dictionary<string, object> { ["clip_dictionary"] = d.Name, ["clip"] = c.ShortName }, "__" + c.ShortName);
    }

    // ---- hair colours -------------------------------------------------------------------------------

    public override IReadOnlyList<NativePedHairColour> HairColours
    {
        get
        {
            if (_hairColours == null)
            {
                var t = _loader.HairColours();
                _hairColours = t == null ? new() : t.Choices().Select(c =>
                {
                    var n = Vanta.Games.GTA6.Integration.Ped.Meta7a.LookupName(c.Name);
                    string label = (n ?? c.Name.ToString("x8")) + $"  #{c.Swatch[0]:x2}{c.Swatch[1]:x2}{c.Swatch[2]:x2}";
                    return (c.Name, new NativePedHairColour(c.Name.ToString("x8"), label, c.Swatch[0], c.Swatch[1], c.Swatch[2]));
                }).ToList();
            }
            return _hairColours.Select(x => x.View).ToList();
        }
    }

    // ---- variation picker ---------------------------------------------------------------------------

    static readonly string[] AccessorySlots = { "hat", "glasses", "mask", "bag", "watch", "neck", "ears", "gloves", "bracelet", "piercing" };

    static bool Pickable(string n) =>
        !n.Contains("_cull") && !n.EndsWith("_fp", StringComparison.Ordinal) && !n.Contains("_fp_") && !n.Contains("_alt_")
        && !n.Contains("_eyecap") && !n.Contains("_eyelashes") && !n.Contains("tattooprojection") && !n.Contains("_undertshirt") && !n.Contains("hiddenpoly") && !n.Contains("eyecaps") && !n.StartsWith("slod_", StringComparison.Ordinal);

    /// <summary>What every animal has: these are changed, not added.</summary>
    static readonly string[] AnimalBody = { "body", "head", "eye", "eyes", "teeth", "tongue", "gill" };

    /// <summary>Drawables of the ped's body fit by outfit slot (names that carry the fit token); those of an animal are the ones made for its kind.</summary>
    Dictionary<string, List<string>> BySlot()
    {
        if (_bySlot != null) return _bySlot;
        var fit = _look.Fit;
        var d = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        // several animals wear the parts of the first of their kind
        var animals = PedLook.IsAnimal(_look.Model) ? _components.Select(c => PedLook.AnimalKind(c.Part.Drawable)).Append(PedLook.AnimalKind(_look.Model)).OfType<string>().ToHashSet() : null;
        if (fit != null || animals != null)
            foreach (var n in _loader.DrawableNames)
            {
                var l = n.ToLowerInvariant();
                if (!(animals != null ? PedLook.AnimalKind(l) is { } kind && animals.Contains(kind) : l.Split('_').Contains(fit)) || !Pickable(l)) continue;
                var slot = PedLook.SlotOfDrawable(l);
                if (!d.TryGetValue(slot, out var list)) d[slot] = list = new();
                list.Add(l);
            }
        string own = _look.Model + "_";
        foreach (var k in d.Keys.ToList())
            d[k] = d[k].Distinct().OrderBy(n => n.StartsWith(own, StringComparison.Ordinal) ? 0 : 1).ThenBy(n => n, StringComparer.Ordinal).ToList();
        return _bySlot = d;
    }

    public override IReadOnlyList<string> Alternatives(int part)
    {
        if (part < 0 || part >= _components.Count) return Array.Empty<string>();
        var p = _components[part].Part;
        var list = BySlot().TryGetValue(p.Slot, out var l) ? l : new List<string>();
        // same item word first (texture / cut variants of this garment), then the rest of the slot
        var word = PedLook.ItemWord(p.Drawable);
        return list.Where(n => n != p.Drawable).OrderBy(n => PedLook.ItemWord(n) == word ? 0 : 1).ThenBy(n => Known(n) ? 0 : 1).ToList();
    }

    public override IReadOnlyList<string> Accessories() =>
        (PedLook.IsAnimal(_look.Model) ? BySlot().Keys.Except(AnimalBody).OrderBy(s => s, StringComparer.Ordinal) : AccessorySlots.AsEnumerable()).SelectMany(s => BySlot().TryGetValue(s, out var l) ? l : new List<string>())
            .Where(n => !_components.Any(c => c.Part.Drawable == n)).ToList();

    LookPart NewPart(string drawable, LookPart like)
    {
        var n = drawable.ToLowerInvariant();
        if (!_loader.HasDrawable(n)) throw new ArgumentException($"{drawable} is not a drawable of packs.rpf.");
        var slot = PedLook.SlotOfDrawable(n);
        var ways = _loader.Garments?.Of(n) ?? Array.Empty<GarmentTable.Variant>();
        if ((ways.FirstOrDefault(v => v.Models.Contains(_look.Model)) ?? ways.FirstOrDefault()) is { } way)
        {
            var dressed = way.Part.Clone();
            dressed.Drawable = n;
            dressed.FoundBy = "user";
            return WithFace(dressed);
        }
        var part = new LookPart { Slot = slot, Drawable = n, Item = PedLook.ItemWord(n), Strands = PedLook.IsStrands(n), FoundBy = "user" };
        if (like != null && like.Slot == slot)
        {
            // the replaced item's layer and hide masks stand in for the new item's (not read from the wardrobe)
            part.Layer = like.Layer;
            part.Hides = like.Hides;
            part.HidesSub = like.HidesSub;
            part.Guid = part.Strands ? null : like.Guid;
            part.HairPreset = like.HairPreset;
            part.Tint = like.Tint;
        }
        return WithFace(part);
    }

    public override void ReplacePart(int part, string drawable)
    {
        if (part < 0 || part >= _components.Count) throw new ArgumentOutOfRangeException(nameof(part));
        ApplyViews();
        var old = _components[part];
        var c = _loader.Component(NewPart(drawable, old.Part), Lod, Strict);
        c.Enabled = true;
        _components[part] = c;
        _views[part] = View(c, "replaced");
        if (c.Part.Slot == "head") FollowHead(old.Part.Drawable, c.Part.Drawable);
        SyncViews();
    }

    public override void AddPart(string drawable)
    {
        ApplyViews();
        var c = _loader.Component(NewPart(drawable, null), Lod, Strict);
        _components.Add(c);
        _views.Add(View(c, "added"));
        SyncViews();
    }

    public override void RemovePart(int part)
    {
        if (part < 0 || part >= _components.Count) throw new ArgumentOutOfRangeException(nameof(part));
        ApplyViews();
        _components.RemoveAt(part);
        _views.RemoveAt(part);
    }
}
