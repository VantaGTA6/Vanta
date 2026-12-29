using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Vanta.Games.GTA6.Integration.Names;

namespace Vanta.Games.GTA6.Integration.Ped;

// As tabelas ped_models.json e asset_drawables.json vem de PedTables. Personagens fora da lista de outfits (por alias,
// por forma de cabeca ou so com as pecas proprias) nao sao montados aqui.

public sealed class LookPart
{
    public string Slot = "", Drawable = "", Item = "";
    public bool Strands;
    public string? Guid, Preset, HairPreset, Category, Layer, HairState;
    public PartTint? Tint;
    public byte[]? Colour;
    /// <summary>A colour (sRGB) the user gave the part in the editor; it takes the place of the item's own colours.</summary>
    public byte[]? Dye;
    public string? ColourTag;
    /// <summary>Cor base (sRGB) por sub-material do preset de peca (matlib); vazio sem preset.</summary>
    public List<byte[]?> PresetColours = new();
    public List<(string Old, string New)> TexRemap = new();
    public List<(string Albedo, string Normal)> Skins = new();
    public string FoundBy = "";
    public List<(string Layer, string Mask)> Hides = new();
    public List<(string Layer, uint Sub, string Mask)> HidesSub = new();
    public List<(string State, string Guid)> StateGuids = new();

    /// <summary>A copy whose fields can be set without touching this part (the lists are shared: replace them, do not change them).</summary>
    public LookPart Clone() => (LookPart)MemberwiseClone();
}

public sealed class LookOutfit
{
    public string Id = "", OutfitType = "", Label = "";
    public float Scale;
    public string? BodyShape;
    public List<LookPart> Parts = new();
    public List<(string Category, string Colour)> StrandColours = new();
    public List<string> Unresolved = new(), NotShown = new(), Variations = new();
}

public sealed class Look
{
    public string Model = "", Resource = "";
    public string? Fit, Note;
    public List<LookOutfit> Outfits = new();
}

/// <summary>Uma linha da lista de outfits de um modelo (<c>ped_models.json</c>): recurso do guarda-roupa e outfits em ordem.</summary>
public sealed record PedModelRow(ulong Resource, List<(uint Id, uint Type, float Scale)> Outfits);

/// <summary>Tabela GUID de ativo -> drawables que os itens resolveram (<c>asset_drawables.json</c>).</summary>
public sealed class AssetDrawables
{
    public Dictionary<string, List<(string Name, uint Count)>> ByGuid = new();

    public static AssetDrawables Load(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllBytes(path));
        var a = new AssetDrawables();
        foreach (var kv in doc.RootElement.GetProperty("by_guid").EnumerateObject())
            a.ByGuid[kv.Name] = kv.Value.EnumerateArray().Select(x => (x[0].GetString()!, x[1].GetUInt32())).ToList();
        return a;
    }

    /// <summary>O drawable de um GUID: um do encaixe do personagem antes dos outros, depois o que mais itens concordam.</summary>
    public string? Pick(string guid, string? fit, Func<string, bool> exists)
    {
        if (!ByGuid.TryGetValue(guid, out var l)) return null;
        bool HasFit(string n) => fit is not null && n.Split('_').Contains(fit);
        (string Name, uint Count)? best = null;
        foreach (var x in l.Where(x => exists(x.Name)))
        {
            if (best is null) { best = x; continue; }
            var b = best.Value;
            int cmp = HasFit(b.Name).CompareTo(HasFit(x.Name));
            if (cmp == 0) cmp = b.Count.CompareTo(x.Count);
            if (cmp == 0) cmp = string.CompareOrdinal(x.Name, b.Name);
            if (cmp <= 0) best = x; // max_by: o ultimo maximo
        }
        return best?.Name;
    }
}

public static class PedLook
{
    // ---- palavras e slots ------------------------------------------------------------------------

    public static bool IsFit(string t) => t.Length == 3 && (t[0] == 'm' || t[0] == 'f') && char.IsAsciiLetterLower(t[1]) && char.IsAsciiDigit(t[2]);

    /// <summary>Prefixo do personagem de uma parte: os tokens antes de <c>&lt;item&gt;_&lt;fit&gt;</c>, quando ha pelo menos dois.</summary>
    public static string? OutfitPrefix(string name)
    {
        var t = name.Split('_');
        if (t[0] is "char" or "fchar" or "s01" || IsAnimal(name)) return null;
        int i = Array.FindIndex(t, IsFit);
        if (i < 3) return null;
        return string.Join("_", t[..(i - 1)]);
    }

    public static bool IsAnimal(string name) => name.Length > 4 && name.StartsWith("cr", StringComparison.Ordinal) && char.IsAsciiLetterLower(name[2]) && name[3] == '_';

    static readonly (string Word, string Slot)[] Slots =
    {
        ("hair", "hair"), ("beard", "beard"), ("brows", "brows"), ("lashes", "lashes"), ("eyes", "eyes"), ("teeth", "teeth"),
        ("bodyupper", "body_upper"), ("bodylower", "body_lower"), ("fullbody", "full"), ("dress", "full"), ("jumpsuit", "full"), ("overalls", "full"),
        ("jacket", "outer"), ("coat", "outer"), ("blazer", "outer"), ("cardigan", "outer"),
        ("tshirt", "top"), ("shirt", "top"), ("sweatshirt", "top"), ("hoodie", "top"), ("tanktop", "top"), ("blouse", "top"), ("bra", "top"),
        ("pants", "bottom"), ("shorts", "bottom"), ("skirt", "bottom"), ("undies", "bottom"), ("leggings", "bottom"),
        ("boots", "feet"), ("shoes", "feet"), ("sneakers", "feet"), ("sandals", "feet"), ("heels", "feet"), ("piercing", "piercing"),
    };

    static string? SlotOf(string item)
    {
        if (item == "head") return "head";
        string? best = null; int len = -1;
        foreach (var (w, s) in Slots) if (item.StartsWith(w, StringComparison.Ordinal) && w.Length >= len) { best = s; len = w.Length; }
        return best;
    }

    /// <summary>Whether an item word belongs to an outfit slot (accessories do not).</summary>
    internal static bool IsOutfitWord(string item) => SlotOf(item) is not null;

    static readonly (string Word, string Group)[] AccessoryGroups =
    {
        ("hat", "hat"), ("cap", "hat"), ("helmet", "hat"), ("beanie", "hat"), ("sunglasses", "glasses"), ("glasses", "glasses"),
        ("backpack", "bag"), ("bag", "bag"), ("watch", "watch"), ("necklace", "neck"), ("chain", "neck"), ("earring", "ears"), ("glove", "gloves"), ("mask", "mask"),
    };

    static string SlotWord(string item)
    {
        if (SlotOf(item) is string s) return s.Replace('_', ' ');
        string? g = null; int len = -1;
        foreach (var (w, gr) in AccessoryGroups) if (item.StartsWith(w, StringComparison.Ordinal) && w.Length >= len) { g = gr; len = w.Length; }
        return g ?? item;
    }

    static readonly string[] StrandWords = { "hair", "beard", "brows", "lashes", "bodyhair", "chesthair", "armpithair", "leghair", "genitalhair", "chin", "chops", "wigs", "stubble" };

    /// <summary>Palavra de item de um drawable de ped em minusculas: o token antes do encaixe (<c>hairdreadlocks</c>, <c>hand</c>).</summary>
    public static string ItemWord(string name)
    {
        var t = name.Split('_');
        int i = Array.FindIndex(t, IsFit);
        return i > 0 ? t[i - 1] : t[0];
    }

    public static bool IsStrandWord(string w) => StrandWords.Any(p => w.StartsWith(p, StringComparison.Ordinal));

    /// <summary>Whether a drawable stands for strands (hair, or the fur of an animal) and has no mesh of its own.</summary>
    public static bool IsStrands(string name) => IsAnimal(name) ? SlotOfDrawable(name).StartsWith("fur", StringComparison.Ordinal) : IsStrandWord(ItemWord(name));

    /// <summary>Slot de outfit de um drawable de ped.</summary>
    public static string SlotOfDrawable(string name)
    {
        if (AnimalKind(name) is { } animal) return AnimalSlot(name[animal.Length..]);
        var w = ItemWord(name);
        if (w == "head") return name.Contains("_eyes") ? "eyes" : "head";
        if (w == "hand") return "body upper";
        if (w == "feet") return "body lower";
        foreach (var (p, s) in new[] { ("bracelet", "bracelet"), ("teethaccs", "teeth accessory"), ("teeth", "teeth"), ("eyecaps", "eyecaps"), ("bodyhair", "body hair"), ("hair", "hair"), ("wigs", "hair"), ("beard", "beard"), ("brows", "brows"), ("lashes", "lashes") })
            if (w.StartsWith(p, StringComparison.Ordinal)) return s;
        foreach (var (p, s) in new[] { ("swimsuit", "full"), ("bodysuit", "full"), ("lingeriebodysuit", "full"), ("basebottoms", "bottom"), ("basetops", "top") })
            if (w.StartsWith(p, StringComparison.Ordinal)) return s;
        return SlotWord(w);
    }

    /// <summary>What animal a name is about, whatever its number: <c>crr_alligator_american_m_02</c> is <c>crr_alligator_american_m</c>. Null when it is none.</summary>
    public static string? AnimalKind(string name)
    {
        if (!IsAnimal(name)) return null;
        var t = name.Split('_');
        int sex = Array.FindIndex(t, 2, x => x is "m" or "f");
        return sex > 0 ? string.Join("_", t[..(sex + 1)]) : null;
    }

    /// <summary>The part of an animal, from the end of its name: <c>_fur_body_short_00</c> is "fur body", <c>_collar_06_salon</c> is "collar".</summary>
    static string AnimalSlot(string part)
    {
        var words = part.Split('_', StringSplitOptions.RemoveEmptyEntries).SkipWhile(w => char.IsAsciiDigit(w[0])).TakeWhile(w => !char.IsAsciiDigit(w[0])).ToArray();
        return words.Length == 0 ? "body" : words[0] is "fur" or "ribbon" ? string.Join(' ', words.Take(2)) : string.Join(' ', words);
    }

    static readonly string[] GarmentWords = { "shirts", "tshirts", "tanktops", "hoodies", "jackets", "pants", "shorts", "skirts", "dresses", "shoes", "boots" };

    /// <summary>A palavra de peca de uma categoria de item do guarda-roupa (palavra ou hex do joaat), para as categorias cuja falta deixa o personagem visivelmente despido.</summary>
    public static string? GarmentCategory(string category) =>
        GarmentWords.FirstOrDefault(w => category == w || category == NameHash.Joaat(w).ToString("x8"));

    /// <summary>Estados de cabelo do item de cabelo usados sob um acessorio de cabeca.</summary>
    public static string[] HairStatesUnder(string word) =>
        word.StartsWith("helmet", StringComparison.Ordinal) ? new[] { "helmethairalt", "hairhidden" }
        : word.Contains("beanie") ? new[] { "beaniehairalt", "hathairalt" }
        : word.Contains("bandana") ? new[] { "bandanahairalt" }
        : word.StartsWith("hat", StringComparison.Ordinal) ? new[] { "hathairalt" }
        : word.StartsWith("mask", StringComparison.Ordinal) ? new[] { "maskhairalt" }
        : Array.Empty<string>();

    static readonly string[] Stems =
    {
        "tshirt", "tanktop", "sweatshirt", "shirt", "hoodie", "jacket", "coat", "blazer", "pants", "shorts", "skirt", "dress", "shoes", "boots", "fullbody", "swimsuit", "undies", "bra",
        "basetops", "basebottoms", "vest", "gilet", "bodysuit", "blouse", "leggings",
    };

    /// <summary>"jackettrack" -> "jacket track" para as raizes de peca conhecidas.</summary>
    public static string Pretty(string word)
    {
        string? best = null;
        foreach (var s in Stems)
            if (word.StartsWith(s, StringComparison.Ordinal) && word.Length > s.Length && !word.StartsWith("bracelet", StringComparison.Ordinal) && (best is null || s.Length >= best.Length)) best = s;
        return best is null ? word : $"{best} {word[best.Length..]}";
    }

    // ---- escolha do drawable ------------------------------------------------------------------------

    internal static string? WholeBody(string word, string fit, Func<string, bool> exists) =>
        new[] { "nude_cull", "full", "nude_full" }.Select(s => $"{word}_{fit}_000_{s}").FirstOrDefault(exists);

    /// <summary>O drawable de uma peca do guarda-roupa: o nome que o item da, senao o que divide mais texturas (empate: o encaixe do modelo e <c>_full</c>).</summary>
    public static (string Name, string By)? Choose(Part p, string? fit, Func<string, bool> exists)
    {
        if (p.Named is string nm && exists(nm)) return (nm, "name");
        bool Usable(string n) => exists(n) && !n.Contains("_cull") && !n.EndsWith("_fp") && !n.Contains("_fp_");
        var cand = p.Candidates.Where(c => Usable(c.Key)).ToList();
        if (cand.Count == 0) return null;
        int top = cand.Max(c => c.Value);
        bool HasFit(string n) => fit is not null && n.Split('_').Contains(fit);
        string? best = null;
        foreach (var (n, c) in p.Candidates.Where(c => c.Value == top && Usable(c.Key)))
        {
            if (best is null) { best = n; continue; }
            int cmp = HasFit(best).CompareTo(HasFit(n));
            if (cmp == 0) cmp = best.EndsWith("_full").CompareTo(n.EndsWith("_full"));
            if (cmp == 0) cmp = string.CompareOrdinal(n, best);
            if (cmp <= 0) best = n;
        }
        if (best is null) return null;
        if (IsStrandWord(ItemWord(best))) return null;
        if (ItemWord(best) is "hand" or "feet" && best.EndsWith("_full"))
        {
            var cull = best[..^5] + "_nude_cull";
            if (exists(cull)) return (cull, "textures");
        }
        return (best, "textures");
    }

    static string? NotShownReason(Part p, Dictionary<ulong, string> byGuid)
    {
        static bool Fp(string n) => n.EndsWith("_fp") || n.Contains("_fp_");
        string? named = p.Guid is not null && ulong.TryParse(p.Guid, System.Globalization.NumberStyles.HexNumber, null, out var g) && byGuid.TryGetValue(g, out var nn) ? nn : null;
        if ((named is not null && Fp(named)) || (named is null && p.Candidates.Count > 0 && p.Candidates.Keys.All(Fp))) return "first-person view only";
        if (p.Category == "2a7a13a4") return "anatomical body layer, always under clothing";
        return null;
    }

    // ---- montagem ----------------------------------------------------------------------------------

    static void Collect(Variation v, Dictionary<string, Variation> byId, HashSet<string> seen, List<Variation> o)
    {
        if (!seen.Add(v.Id)) return;
        o.Add(v);
        foreach (var i in v.Includes) if (byId.TryGetValue(i, out var n)) Collect(n, byId, seen, o);
    }

    /// <summary>
    /// Os outfits de um modelo listado, a partir do guarda-roupa (<paramref name="variations"/>) e das linhas do <c>ped_models.json</c>.
    /// <paramref name="drawables"/>: nomes (minusculas) dos drawables do packs.rpf. <paramref name="presets"/>: biblioteca de materiais (cores dos presets).
    /// </summary>
    public static Look Build(string model, ulong resource, IReadOnlyList<(uint Id, uint Type, float Scale)> listed, List<Variation> variations,
        HashSet<string> drawables, MatLib? presets, AssetDrawables? assets)
    {
        bool Exists(string n) => drawables.Contains(n);
        var byId = variations.ToDictionary(v => v.Id);
        var byGuid = new Dictionary<ulong, string>();
        foreach (var n in drawables) byGuid[NameHash.AssetId(n)] = n;

        string? fit = null;
        var flat = new List<((uint Id, uint Type, float Scale) O, List<Variation> Vs)>();
        foreach (var o in listed)
        {
            if (!byId.TryGetValue(o.Id.ToString("x8"), out var v)) continue;
            var vs = new List<Variation>();
            Collect(v, byId, new HashSet<string>(), vs);
            fit ??= vs.SelectMany(x => x.Parts).Select(p => p.Named).Where(n => n is not null && ItemWord(n) == "head")
                .Select(n => n!.Split('_').FirstOrDefault(IsFit)).FirstOrDefault(t => t is not null);
            flat.Add((o, vs));
        }
        if (flat.Count == 0) throw new InvalidOperationException($"none of the {listed.Count} outfits of {model} is in its wardrobe resource");
        string? selfHead = drawables.Where(n => n.StartsWith($"{model}_head_", StringComparison.Ordinal) && !n.Contains("_eye") && !n.Contains("_earring") && SlotOfDrawable(n) == "head").OrderBy(n => n, StringComparer.Ordinal).FirstOrDefault();
        fit ??= selfHead?.Split('_').FirstOrDefault(IsFit);

        var outfits = new List<LookOutfit>();
        foreach (var (o, vs) in flat)
        {
            var parts = new List<LookPart>();
            var unresolved = new List<string>(); var notShown = new List<string>();
            string? bodyShape = null;
            var strandColours = new List<(string, string)>();
            foreach (var v in vs)
            {
                foreach (var c in v.Parts.Where(p => p.StrandColour is not null).Select(p => p.StrandColour!.Value))
                    if (!strandColours.Any(x => x.Item1 == c.Category)) strandColours.Add((c.Category, c.Colour));
                if (v.Tags.Values.SelectMany(w => w).Any(w => w == "BodyShapePreset"))
                    bodyShape = v.Tags.Where(t => !t.Value.Contains("BodyShapePreset")).SelectMany(t => t.Value.Take(1)).FirstOrDefault();
                foreach (var p in v.Parts)
                {
                    (string, string)? Own()
                    {
                        if (p.Guid is null || !ulong.TryParse(p.Guid, System.Globalization.NumberStyles.HexNumber, null, out var g) || !byGuid.TryGetValue(g, out var n)) return null;
                        return (IsAnimal(n) || SlotOfDrawable(n) != "head") && !n.EndsWith("_fp") && !n.Contains("_fp_") ? (n, "asset id (name)") : null;
                    }
                    (string, string)? ByAsset() => p.Guid is not null && assets?.Pick(p.Guid, fit, Exists) is string d ? (d, "asset id") : null;
                    var found = Own() ?? Choose(p, fit, Exists) ?? ByAsset();
                    if (found is null)
                    {
                        string? garment = p.Guid is not null && p.Category is not null ? GarmentCategory(p.Category) : null;
                        if (NotShownReason(p, byGuid) is string why) notShown.Add($"{p.Item} ({why})");
                        else if (garment is not null) unresolved.Add($"{p.Item} ({garment}: its model is not found)");
                        else if (p.Named is not null || p.Candidates.Count > 0) unresolved.Add($"{p.Item} ({p.Category ?? ""})");
                        continue;
                    }
                    var (drawable, foundBy) = found.Value;
                    var slot = SlotOfDrawable(drawable);
                    if (slot.StartsWith("body ") && !slot.Contains("hair"))
                    {
                        var w = ItemWord(drawable);
                        if (fit is not null && WholeBody(w, fit, Exists) is string whole) drawable = whole;
                    }
                    if (slot == "eyecaps" || slot.Contains("hiddenpoly") || parts.Any(x => x.Drawable == drawable)) continue;
                    parts.Add(new LookPart
                    {
                        Strands = IsStrands(drawable), Slot = slot, Drawable = drawable, Item = p.Item, Guid = p.Guid, Tint = p.Tint, Colour = p.Colour, ColourTag = p.ColourTag,
                        HairPreset = p.HairPreset, Preset = p.Preset,
                        PresetColours = p.Preset is not null && presets is not null && uint.TryParse(p.Preset, System.Globalization.NumberStyles.HexNumber, null, out var ph) && presets.Presets.ContainsKey(ph)
                            ? Enumerable.Range(0, 8).Select(s => presets.Colour(ph, s, 0) is byte[] c ? new[] { c[0], c[1], c[2] } : null).ToList() : new(),
                        TexRemap = p.TexRemap, Skins = p.Skins, FoundBy = foundBy, Category = p.Category, Layer = p.Layer, Hides = p.Hides, HidesSub = p.HidesSub,
                        StateGuids = slot == "hair" ? p.StateGuids : new(),
                    });
                }
            }
            LookPart Plain(string slot, string drawable, string by) => new() { Slot = slot, Drawable = drawable, Strands = IsStrands(drawable), FoundBy = by };
            if (selfHead is not null && !parts.Any(p => p.Slot == "head")) parts.Add(Plain("head", selfHead, "own"));
            var headEyes = parts.FirstOrDefault(p => p.Slot == "head") is { } h
                ? new[] { (h.Drawable.EndsWith("_full") ? h.Drawable[..^5] : h.Drawable) + "_eyes_full", (h.Drawable.EndsWith("_full") ? h.Drawable[..^5] : h.Drawable) + "_eyes" }.FirstOrDefault(Exists) : null;
            if (headEyes is not null)
            {
                var e = parts.FirstOrDefault(p => p.Slot == "eyes");
                if (e is null) parts.Add(Plain("eyes", headEyes, "head"));
                else if (e.Drawable != headEyes) { e.Drawable = headEyes; e.FoundBy = "head"; }
            }
            var wanted = parts.SelectMany(p => HairStatesUnder(ItemWord(p.Drawable)).Select(s => (S: s, By: p.Drawable))).ToList();
            foreach (var hp in parts.Where(p => p.Slot == "hair"))
            {
                foreach (var (s, by) in wanted)
                {
                    var key = NameHash.Joaat(s).ToString("x8");
                    var g = hp.StateGuids.FirstOrDefault(x => x.State == key);
                    if (g.State is null) continue;
                    hp.HairState = $"{s} (under {by})";
                    hp.Guid = g.Guid;
                    break;
                }
            }
            if (parts.Any(p => p.Slot == "head"))
                foreach (var (slot, w) in new[] { ("body upper", "hand"), ("body lower", "feet") })
                    if (!parts.Any(p => p.Slot == slot) && fit is not null && WholeBody(w, fit, Exists) is string n) parts.Add(Plain(slot, n, "default"));
            var main = parts.Where(p => p.Slot is "full" or "outer" or "top" or "bottom").Select(p => Pretty(ItemWord(p.Drawable))).ToList();
            outfits.Add(new LookOutfit
            {
                Id = o.Id.ToString("x8"), OutfitType = o.Type.ToString("x8"), Scale = o.Scale, Label = main.Count == 0 ? $"outfit {outfits.Count + 1}" : string.Join(", ", main),
                BodyShape = bodyShape, Parts = parts, StrandColours = strandColours, Unresolved = unresolved, NotShown = notShown, Variations = vs.Select(v => v.Id).ToList(),
            });
        }
        if (IsAnimal(model)) LendCoats(outfits);
        return DressedFirst(new Look { Model = model, Resource = $"packs.rpf@{resource:x}", Fit = fit, Outfits = outfits });
    }

    /// <summary>Some outfits of an animal name no colour for its coat, and the coat alone is only a map of where each colour goes: they get the one of the next outfit that names it.</summary>
    public static void LendCoats(IReadOnlyList<LookOutfit> outfits)
    {
        foreach (var part in outfits.SelectMany(o => o.Parts).Where(p => p.Tint is null).ToList())
            if (outfits.SelectMany(o => o.Parts).FirstOrDefault(p => p.Drawable == part.Drawable && p.Tint is { OfAnotherOutfit: false })?.Tint is { } coat)
                part.Tint = coat with { OfAnotherOutfit = true };
    }

    /// <summary>O primeiro outfit e um vestido quando ha algum: para ~20 personagens o primeiro listado so tem acessorios e pele.</summary>
    public static Look DressedFirst(Look l)
    {
        static bool Has(LookOutfit o, string s) => o.Parts.Any(p => p.Slot == s);
        static bool Bottom(LookOutfit o) => o.Parts.Any(p => p.Slot == "bottom" && !ItemWord(p.Drawable).StartsWith("undies", StringComparison.Ordinal));
        static bool Dressed(LookOutfit o) => Has(o, "full") || ((Has(o, "top") || Has(o, "outer")) && Bottom(o));
        if (l.Outfits.Count > 0 && !Dressed(l.Outfits[0]))
        {
            int i = l.Outfits.FindIndex(o => Dressed(o) && Has(o, "feet"));
            if (i < 0) i = l.Outfits.FindIndex(Dressed);
            if (i >= 0)
            {
                var o = l.Outfits[i];
                l.Outfits.RemoveAt(i);
                l.Outfits.Insert(0, o);
                const string say = "The first listed outfit has no clothes in the data read here, so the first dressed one is shown first.";
                l.Note = l.Note is null ? say : $"{l.Note} {say}";
            }
        }
        return l;
    }

    /// <summary>Linhas de <c>ped_models.json</c> (indice): joaat do nome do modelo -> recurso do guarda-roupa e outfits em ordem.</summary>
    public static Dictionary<uint, PedModelRow> LoadModels(string pedModelsJson)
    {
        using var doc = JsonDocument.Parse(File.ReadAllBytes(pedModelsJson));
        var d = new Dictionary<uint, PedModelRow>();
        foreach (var kv in doc.RootElement.GetProperty("by_model").EnumerateObject())
        {
            var r = kv.Value;
            d[uint.Parse(kv.Name)] = new PedModelRow(r.GetProperty("resource").GetUInt64(),
                r.GetProperty("outfits").EnumerateArray().Select(a => (a[0].GetUInt32(), a[1].GetUInt32(), (float)a[2].GetDouble())).ToList());
        }
        return d;
    }

    /// <summary>Nomes (minusculas) dos drawables e (sem alterar) dos objetos RAGE nomeados do indice <c>packs.json</c>.</summary>
    public static (HashSet<string> Drawables, List<string> RageObjNames) LoadPackNames(string packsJson)
    {
        using var doc = JsonDocument.Parse(File.ReadAllBytes(packsJson));
        var dr = new HashSet<string>();
        var ro = new List<string>();
        foreach (var e in doc.RootElement.GetProperty("entries").EnumerateArray())
        {
            if (!e.TryGetProperty("name", out var n) || n.ValueKind != JsonValueKind.String) continue;
            var name = n.GetString()!;
            if (e.TryGetProperty("rtype", out var rt) && rt.GetString() == "dr") dr.Add(name.ToLowerInvariant());
            if (e.TryGetProperty("kind", out var k) && k.GetString() == "rageobj") ro.Add(name);
        }
        return (dr, ro);
    }
}
