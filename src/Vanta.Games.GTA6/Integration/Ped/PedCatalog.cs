using System;
using System.Collections.Generic;
using System.Linq;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Names;

namespace Vanta.Games.GTA6.Integration.Ped;

/// <summary>Catalog group of a ped model, from its name prefix only (a naming convention, not game data).</summary>
public enum PedGroup { Protagonist, StoryCharacter, Ambient, Animal, Other }

/// <summary>One ped model the Explorer can list.</summary>
public sealed record PedCatalogEntry(string Model, PedGroup Group, bool HasOutfitList, int OutfitCount, int DrawableCount, NativePedSource Source = NativePedSource.OutfitList)
{
    public string GroupLabel => Group switch
    {
        PedGroup.Protagonist => "Protagonists",
        PedGroup.StoryCharacter => "Story characters",
        PedGroup.Ambient => "Ambient peds",
        PedGroup.Animal => "Animals",
        _ => "Other",
    };
}

/// <summary>
/// The list of native peds: model names come from the drawable names of packs.rpf (`&lt;model&gt;_head_&lt;fit&gt;_...`
/// and the other parts that carry the model prefix), joined with the game's outfit list (<c>ped_models.json</c>)
/// by joaat when it is available. The parts of an animal have no body fit: its model ends in the sex and a number. Pure: no archive access, so it is testable offline.
/// </summary>
public static class PedCatalog
{
    /// <summary>The model a ped drawable name belongs to: the tokens before the item word and the body fit
    /// (<c>player_story000_00_head_fwm1_000</c> -&gt; <c>player_story000_00</c>). Null for shared parts and non-ped names.</summary>
    public static string? ModelOf(string drawable)
    {
        if (string.IsNullOrEmpty(drawable)) return null;
        var name = drawable.ToLowerInvariant();
        int dot = name.IndexOf('.');
        if (dot > 0) name = name[..dot];
        var t = name.Split('_');
        if (PedLook.IsAnimal(name))
        {
            // <kind>_<animal>_<m|f>_<number>, then the part: crm_dog_boxer_m_00_fur_head_00
            int sex = Array.FindIndex(t, 1, x => x is "m" or "f");
            return sex > 1 && sex + 1 < t.Length && t[sex + 1].Length == 2 && t[sex + 1].All(char.IsAsciiDigit) ? string.Join("_", t[..(sex + 2)]) : null;
        }
        int fit = Array.FindIndex(t, PedLook.IsFit);
        if (fit >= 2)
        {
            // <model>_<item>_<fit>: the model is everything before the item word
            var model = string.Join("_", t[..(fit - 1)]);
            return LooksLikeModel(model) ? model : null;
        }
        return null;
    }

    static bool LooksLikeModel(string m)
    {
        if (m.Length < 4) return false;
        var t = m.Split('_');
        if (t[0] is "char" or "fchar" or "s01") return false; // shared body/clothing libraries
        // at least two tokens (`cs_ali_00`, `player_story000_00`); Build lists only prefixes with a head or an outfit row
        return t.Length >= 2 && t.All(x => x.Length > 0);
    }

    public static PedGroup GroupOf(string model)
    {
        var m = model.ToLowerInvariant();
        if (m.StartsWith("player_", StringComparison.Ordinal)) return PedGroup.Protagonist;
        if (PedLook.IsAnimal(m)) return PedGroup.Animal;
        foreach (var p in new[] { "cs_", "csb_", "ig_" }) if (m.StartsWith(p, StringComparison.Ordinal)) return PedGroup.StoryCharacter;
        foreach (var p in new[] { "a_", "s_", "u_", "mp_", "hc_", "sc_" }) if (m.StartsWith(p, StringComparison.Ordinal)) return PedGroup.Ambient;
        return PedGroup.Other;
    }

    /// <summary>
    /// Build the catalog. <paramref name="drawables"/>: drawable names (any case, extension allowed).
    /// <paramref name="outfitRows"/>: <c>ped_models.json</c> rows by joaat(model), or null.
    /// <paramref name="table"/>: the whole of it, to tell how the other models are dressed.
    /// Only models with a head drawable or an outfit row are listed (a bare prefix is not a character).
    /// </summary>
    public static List<PedCatalogEntry> Build(IEnumerable<string> drawables, IReadOnlyDictionary<uint, PedModelRow>? outfitRows = null, PedModelTable? table = null)
    {
        outfitRows ??= table?.ByModel;
        var parts = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var withHead = new HashSet<string>(StringComparer.Ordinal);
        foreach (var d in drawables)
        {
            if (ModelOf(d) is not string m) continue;
            if (!parts.TryGetValue(m, out var own)) parts[m] = own = new();
            own.Add(d.ToLowerInvariant().Split('.')[0]);
            if (PedLook.ItemWord(d.ToLowerInvariant().Split('.')[0]) == "head") withHead.Add(m);
        }
        var list = new List<PedCatalogEntry>();
        foreach (var (m, own) in parts)
        {
            PedModelRow? row = null;
            outfitRows?.TryGetValue(NameHash.Joaat(m), out row);
            if (!withHead.Contains(m) && row is null) continue;
            list.Add(new PedCatalogEntry(m, GroupOf(m), row is not null, row?.Outfits.Count ?? 0, own.Count,
                table is not null ? PedLinks.Source(table, m, own) : row is not null ? NativePedSource.OutfitList : NativePedSource.HeadOnly));
        }
        return list.OrderBy(e => e.Group).ThenBy(e => e.Model, StringComparer.Ordinal).ToList();
    }

    /// <summary>Case-insensitive search: every space-separated word must appear in the model name or its group label.</summary>
    public static IEnumerable<PedCatalogEntry> Search(IEnumerable<PedCatalogEntry> entries, string? query)
    {
        var words = (query ?? "").ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return entries;
        return entries.Where(e => words.All(w => e.Model.Contains(w, StringComparison.Ordinal) || e.GroupLabel.ToLowerInvariant().Contains(w)));
    }
}
