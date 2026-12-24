using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Names;

namespace Vanta.Games.GTA6.Integration.Ped;

/// <summary><c>ped_models.json</c>: the outfit rows by joaat(model), the wardrobes that name a head, and the models that carry a character name.</summary>
public sealed class PedModelTable
{
    public Dictionary<uint, PedModelRow> ByModel = new();
    /// <summary>joaat(head drawable) -> wardrobe resources (<see cref="PedModelRow.Resource"/>).</summary>
    public Dictionary<uint, List<ulong>> Heads = new();
    /// <summary>joaat(character name) -> joaat(model).</summary>
    public Dictionary<uint, List<uint>> Aliases = new();

    public static PedModelTable Load(string pedModelsJson)
    {
        var t = new PedModelTable { ByModel = PedLook.LoadModels(pedModelsJson) };
        using var doc = JsonDocument.Parse(File.ReadAllBytes(pedModelsJson));
        if (doc.RootElement.TryGetProperty("heads", out var heads))
            foreach (var kv in heads.EnumerateObject()) t.Heads[uint.Parse(kv.Name)] = kv.Value.EnumerateArray().Select(x => x.GetUInt64()).ToList();
        if (doc.RootElement.TryGetProperty("aliases", out var aliases))
            foreach (var kv in aliases.EnumerateObject()) t.Aliases[uint.Parse(kv.Name)] = kv.Value.EnumerateArray().Select(x => x.GetUInt32()).ToList();
        return t;
    }
}

/// <summary>
/// Where the clothes of a character come from when the outfit list does not have it under its own name: the wardrobe of another
/// model that names its head, the model named after the same person, or its own drawables. Pure: names and tables only.
/// </summary>
public static class PedLinks
{
    static bool IsPlainHead(string n) => PedLook.ItemWord(n) == "head" && !n.Contains("_eye") && !n.Contains("_earring");

    /// <summary>The rows whose wardrobe names one of the model's own drawables <paramref name="own"/> as a head.</summary>
    public static List<PedModelRow> RowsByHead(PedModelTable t, IEnumerable<string> own)
    {
        var res = own.Where(n => PedLook.ItemWord(n) == "head").SelectMany(n => t.Heads.GetValueOrDefault(NameHash.Joaat(n)) ?? new()).ToHashSet();
        return res.Count == 0 ? new() : t.ByModel.Where(r => res.Contains(r.Value.Resource)).OrderBy(r => r.Key).Select(r => r.Value).ToList();
    }

    /// <summary>
    /// The listed model of the same person: the only one whose character name is the model's name without its first word
    /// (<c>cs_lucia</c>), else a second head of a listed character (<c>hc_cs_chuck</c>) or its crowd-style name (<c>u_f_o_rhonda</c>).
    /// </summary>
    public static (PedModelRow Row, string Name)? SamePerson(PedModelTable t, string model)
    {
        int cut = model.IndexOf('_');
        if (cut < 0) return null;
        string name = model[(cut + 1)..];
        if (t.Aliases.GetValueOrDefault(NameHash.Joaat(name)) is { Count: 1 } one && t.ByModel.TryGetValue(one[0], out var row)) return (row, name);
        var others = new List<string>();
        if (model.StartsWith("hc_", StringComparison.Ordinal)) others.Add(model[3..]);
        var w = model.Split('_');
        if (w.Length >= 4 && w[0].Length == 1 && w[1].Length == 1 && w[2].Length == 1) others.Add("cs_" + string.Join("_", w[3..]));
        foreach (var o in others) if (t.ByModel.TryGetValue(NameHash.Joaat(o), out row)) return (row, o);
        return null;
    }

    /// <summary>
    /// One part per slot from the model's own drawables (first name of each): what it can show without outfit data.
    /// <c>Clothed</c> is false when they do not dress it (usually only a head is stored).
    /// </summary>
    public static (List<string> Drawables, bool Clothed) OwnParts(IEnumerable<string> own)
    {
        var chosen = new Dictionary<string, string>();
        foreach (var n in own.OrderBy(n => n, StringComparer.Ordinal))
        {
            if (new[] { "_cull", "_fp", "eyecap", "tattooprojection", "_alt_", "holster", "_eyelashes", "_earring" }.Any(n.Contains)) continue;
            var word = PedLook.ItemWord(n);
            if (!PedLook.IsOutfitWord(word) && !PedLook.IsStrandWord(word)) continue;
            chosen.TryAdd(PedLook.SlotOfDrawable(n), n);
        }
        if (chosen.ContainsKey("full")) { chosen.Remove("top"); chosen.Remove("bottom"); }
        bool clothed = chosen.ContainsKey("full") || ((chosen.ContainsKey("top") || chosen.ContainsKey("outer")) && chosen.ContainsKey("bottom"));
        return (chosen.Values.ToList(), clothed);
    }

    /// <summary>Where the look of a model comes from.</summary>
    public static NativePedSource Source(PedModelTable t, string model, IReadOnlyCollection<string> own) =>
        t.ByModel.ContainsKey(NameHash.Joaat(model)) ? NativePedSource.OutfitList
        : RowsByHead(t, own).Count > 0 || SamePerson(t, model) != null ? NativePedSource.SharedWardrobe
        : OwnParts(own).Clothed ? NativePedSource.OwnParts : NativePedSource.HeadOnly;

    /// <summary>Put the model's own head and eyes in the outfits of another; returns the replaced head.</summary>
    public static (string? Own, string? Was) WearOwnHead(Look l, IReadOnlyCollection<string> own)
    {
        string? head = own.Where(IsPlainHead).OrderBy(n => n, StringComparer.Ordinal).FirstOrDefault();
        string? was = l.Outfits.SelectMany(o => o.Parts).FirstOrDefault(p => p.Slot == "head")?.Drawable;
        if (head is null) return (null, was);
        string stem = head.EndsWith("_full", StringComparison.Ordinal) ? head[..^5] : head;
        string? eyes = new[] { stem + "_eyes_full", stem + "_eyes" }.FirstOrDefault(own.Contains);
        foreach (var p in l.Outfits.SelectMany(o => o.Parts))
        {
            if (p.Slot == "head") { p.Drawable = head; p.Skins = new(); p.FoundBy = "own"; }
            else if (p.Slot == "eyes" && eyes is not null) { p.Drawable = eyes; p.FoundBy = "own"; }
        }
        return (head, was);
    }

    /// <summary>A look made of the model's own drawables, or null when it has no head either.</summary>
    public static Look? OwnLook(string model, IReadOnlyCollection<string> own, Func<string, bool> exists)
    {
        var (names, clothed) = OwnParts(own);
        if (names.FirstOrDefault(n => PedLook.SlotOfDrawable(n) == "head") is not string head) return null;
        string? fit = head.Split('_').FirstOrDefault(PedLook.IsFit);
        LookPart Part(string n, string by) => new() { Slot = PedLook.SlotOfDrawable(n), Drawable = n, Strands = PedLook.IsStrandWord(PedLook.ItemWord(n)), FoundBy = by };
        var parts = names.Select(n => Part(n, "own")).ToList();
        if (clothed && fit is not null)
            foreach (var w in new[] { "hand", "feet" })
                if (PedLook.WholeBody(w, fit, exists) is string skin && !parts.Any(p => p.Slot == PedLook.SlotOfDrawable(skin))) parts.Add(Part(skin, "default"));
        return new Look
        {
            Model = model, Resource = "packs.rpf", Fit = fit,
            Outfits = { new LookOutfit { Label = clothed ? "own parts" : "head only", Parts = parts } },
            Note = clothed ? "The outfit list does not cover this character: it is shown in its own parts."
                : "The game files hold only the head of this character, and nothing says which body and clothes go with it.",
        };
    }
}
