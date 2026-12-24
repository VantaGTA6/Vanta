using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Ped;

namespace Vanta.Games.GTA6.RPF9;

/// <summary>The clothes and face editor of the ped panel: slots, the game's colour variants, own colours, and saved looks.</summary>
public sealed partial class Gta6NativePedSession
{
    bool Known(string drawable) => _loader.Garments?.ByDrawable.ContainsKey(drawable) == true;

    // the usual slots first, in the order one dresses
    static readonly string[] SlotOrder =
    {
        "head", "eyes", "hair", "beard", "brows", "lashes", "top", "outer", "bottom", "full", "socks", "feet",
        "hat", "glasses", "mask", "neck", "ears", "bag", "watch", "bracelet", "gloves", "piercing",
    };

    /// <summary>Slots with fewer drawables than this and no usual name are joined in "other".</summary>
    const int SmallSlot = 8;
    const string OtherSlot = "other";

    static bool Usual(string slot, int count) => SlotOrder.Contains(slot) || count >= SmallSlot;

    public override IReadOnlyList<string> Slots()
    {
        var by = BySlot();
        var named = by.Where(k => Usual(k.Key, k.Value.Count)).Select(k => k.Key)
            .OrderBy(k => Array.IndexOf(SlotOrder, k) is var i && i >= 0 ? i : SlotOrder.Length).ThenBy(k => k, StringComparer.Ordinal).ToList();
        if (named.Count < by.Count) named.Add(OtherSlot);
        return named;
    }

    public override IReadOnlyList<string> DrawablesOf(string slot)
    {
        var by = BySlot();
        var list = slot == OtherSlot ? by.Where(k => !Usual(k.Key, k.Value.Count)).SelectMany(k => k.Value)
            : by.TryGetValue(slot, out var l) ? l : Enumerable.Empty<string>();
        return list.OrderBy(n => Known(n) ? 0 : 1).ToList();
    }

    // ---- the game's variants of a part --------------------------------------------------------------

    IReadOnlyList<GarmentTable.Variant> Ways(int part) =>
        part < 0 || part >= _components.Count || _components[part].Part.Strands ? Array.Empty<GarmentTable.Variant>()
            : _loader.Garments?.Of(_components[part].Part.Drawable) ?? Array.Empty<GarmentTable.Variant>();

    public override IReadOnlyList<NativePedVariant> Variants(int part) =>
        Ways(part).Select((v, i) => new NativePedVariant(
            $"{i + 1}: {(v.Part.ColourTag is { } tag ? tag + ", " : "")}{string.Join(", ", v.Models.Take(2))}{(v.Models.Count > 2 ? " ..." : "")} ({v.Outfits} {(v.Outfits == 1 ? "outfit" : "outfits")})",
            Swatch(v.Part))).ToList();

    static byte[] Swatch(LookPart p) =>
        p.PresetColours.FirstOrDefault(c => c != null) ?? p.Colour ?? PedTint.ColourWords.FirstOrDefault(w => w.Word == p.ColourTag).Rgb;

    static bool SameWay(LookPart a, LookPart b) =>
        a.ColourTag == b.ColourTag && a.Tint?.Spec == b.Tint?.Spec && Same(a.Colour, b.Colour) && a.TexRemap.SequenceEqual(b.TexRemap)
        && a.Skins.SequenceEqual(b.Skins) && a.PresetColours.Count == b.PresetColours.Count && a.PresetColours.Zip(b.PresetColours).All(x => Same(x.First, x.Second));

    static bool Same(byte[] a, byte[] b) => a == null ? b == null : b != null && a.AsSpan().SequenceEqual(b);

    public override int VariantOf(int part)
    {
        var ways = Ways(part);
        for (int i = 0; i < ways.Count; i++) if (SameWay(ways[i].Part, _components[part].Part)) return i;
        return -1;
    }

    public override void SetVariant(int part, int variant)
    {
        var ways = Ways(part);
        if (variant < 0 || variant >= ways.Count) throw new ArgumentOutOfRangeException(nameof(variant));
        var p = ways[variant].Part.Clone();
        p.Slot = _components[part].Part.Slot;
        Swap(part, WithFace(p));
    }

    public override void SetDye(int part, byte[] rgb)
    {
        if (part < 0 || part >= _components.Count) throw new ArgumentOutOfRangeException(nameof(part));
        if (_components[part].Part.Strands) throw new InvalidOperationException("hair takes its colour from Hair colour");
        var p = _components[part].Part.Clone();
        p.Dye = rgb;
        Swap(part, p);
    }

    /// <summary>The same drawable with other data: the choices made on the part (shown, archive entry, tint row) stay.</summary>
    void Swap(int i, LookPart part)
    {
        ApplyViews();
        var (old, view) = (_components[i], _views[i]);
        var c = new PedComponent(part, old.Candidates) { Enabled = old.Enabled, TintRow = old.TintRow, Note = old.Note };
        if (old.Chosen != null && c.Chosen != old.Chosen)
        {
            if (old.UserChose || old.RankedBy == null) c.Choose(old.Chosen);
            else c.ChooseByRank(old.Chosen, old.RankedBy);
        }
        _components[i] = c;
        _views[i] = View(c, view.Origin);
        _views[i].TintRow = view.TintRow;
        _views[i].TintRows = view.TintRows;
        SyncViews();
    }

    // ---- faces --------------------------------------------------------------------------------------

    LookPart WithFace(LookPart p)
    {
        if (p.Slot != "head" || _loader.HasStoredSkin(p)) return p;
        var face = _loader.FaceOf(p.Drawable);
        if (face.Count > 0) p.Skins = face;
        return p;
    }

    /// <summary>A head comes with its own eyes, and hands and feet take the skin that goes with it.</summary>
    void FollowHead(string from, string to)
    {
        static string Eyes(string head) => head.EndsWith("_full", StringComparison.Ordinal) ? head[..^5] + "_eyes_full" : head + "_eyes";
        int e = _components.FindIndex(c => c.Part.Slot == "eyes");
        if (e >= 0 && _loader.HasDrawable(Eyes(to)) && _components[e].Part.Drawable != Eyes(to))
        {
            var eyes = _loader.Component(NewPart(Eyes(to), _components[e].Part), Lod, Strict);
            eyes.Enabled = _components[e].Enabled;
            _components[e] = eyes;
            _views[e] = View(eyes, "replaced");
        }
        var code = HeadSkins.CodeOf(to)?.Code;
        if (code == null || code == HeadSkins.CodeOf(from)?.Code) return;
        for (int i = 0; i < _components.Count; i++)
        {
            var p = _components[i].Part;
            if (!p.Slot.StartsWith("body", StringComparison.Ordinal)) continue;
            var skin = _loader.Garments?.Of(p.Drawable).FirstOrDefault(v => v.HeadCodes.Contains(code) && _loader.HasStoredSkin(v.Part));
            if (skin == null) continue;
            var other = p.Clone();
            other.Skins = skin.Part.Skins;
            Swap(i, other);
        }
    }

    // ---- saved looks --------------------------------------------------------------------------------

    sealed class SavedPart { public string Origin; public bool Enabled; public int TintRow; public string Entry; public LookPart Part; }
    sealed class SavedLook { public int VantaLook = 1; public string Model, Outfit, HairColour; public List<SavedPart> Parts = new(); }

    static readonly JsonSerializerOptions LookJson = new() { IncludeFields = true, WriteIndented = true };

    public override void SaveLook(string path)
    {
        ApplyViews();
        var look = new SavedLook
        {
            Model = Model, Outfit = CurrentOutfit.Id, HairColour = HairOverride?.ToString("x8"),
            Parts = _components.Select((c, i) => new SavedPart { Origin = _views[i].Origin, Enabled = c.Enabled, TintRow = c.TintRow, Entry = c.UserChose ? c.Chosen?.ResourceId : null, Part = c.Part }).ToList(),
        };
        File.WriteAllText(path, JsonSerializer.Serialize(look, LookJson));
    }

    public static Gta6NativePedSession OpenLook(NativePedLoader loader, FileManager manager, string path)
    {
        SavedLook look;
        try { look = JsonSerializer.Deserialize<SavedLook>(File.ReadAllText(path), LookJson); }
        catch (JsonException) { look = null; }
        if (look?.Model == null || look.Parts == null || look.VantaLook != 1) throw new InvalidDataException("This file is not a look saved by Vanta.");
        var s = new Gta6NativePedSession(loader, manager, look.Model);
        int outfit = s._look.Outfits.FindIndex(o => o.Id == look.Outfit);
        if (outfit >= 0) s.LoadOutfit(outfit);
        s._components = new();
        s._views = new();
        foreach (var p in look.Parts.Where(p => p.Part?.Drawable != null))
        {
            var c = loader.Component(p.Part, s.Lod, s.Strict);
            c.Enabled = p.Enabled;
            c.TintRow = p.TintRow;
            if (p.Entry != null && c.Candidates.FirstOrDefault(x => x.ResourceId == p.Entry) is { } e) c.Choose(e);
            s._components.Add(c);
            s._views.Add(View(c, p.Origin ?? "outfit"));
            s._views[^1].TintRow = p.TintRow;
        }
        s.SyncViews();
        if (look.HairColour != null) s.HairColour = s.HairColours.ToList().FindIndex(c => c.Id == look.HairColour);
        return s;
    }
}
