#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Vanta.Games.GTA6.Integration.Weapons;

/// <summary>
/// Weapons by model name. GTA VI weapons are modular: a base model <c>w_&lt;class&gt;_&lt;make&gt;_&lt;nn&gt;</c> (a skeleton and a
/// rough placeholder shell) plus part models named after it (<c>w_ar_kozlov_01_barrel_02</c>, <c>_mag_01</c>, <c>_stock_03</c> ...)
/// and attachments shared between weapons (<c>w_at_optic_scope_01</c>, <c>w_at_pi_suppressor_01</c>, <c>w_at_vertgrip_01</c> ...).
/// LODs follow the vehicle convention: <c>_hi</c>, <c>_mid</c>, the bare name.
/// </summary>
public static class WeaponCatalog
{
    public sealed record Weapon(string Model, string Class, List<string> Parts, int Lods);

    static readonly Regex LodSuffix = new("_(hi|mid)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    static readonly Regex Numbered = new(@"^(.*)_(\d+)$", RegexOptions.Compiled);

    /// <summary>The name without its LOD suffix.</summary>
    public static string Stem(string name) => LodSuffix.Replace(name, "");

    /// <summary>Weapon class code: the second word (<c>pi</c>, <c>ar</c>, <c>smg</c> ...).</summary>
    public static string ClassOf(string model)
    {
        var p = model.Split('_');
        return p.Length > 1 ? p[1].ToLowerInvariant() : "";
    }

    public static string ClassLabel(string cls) => cls switch
    {
        "pi" => "pistol",
        "rv" => "revolver",
        "ar" => "assault rifle",
        "smg" or "sb" => "SMG",
        "sg" => "shotgun",
        "sr" => "sniper rifle",
        "tr" => "rifle",
        "mg" => "machine gun",
        "lr" => "launcher",
        "me" => "melee",
        "ex" => "thrown",
        "kit" => "equipment",
        "sports" => "sports",
        "bo" => "bow",
        _ => cls,
    };

    /// <summary>Family of the game's weapon clip dictionaries (<c>...combat@weapon@autorifle@...</c>) for a class, or null.</summary>
    public static string? ClipFamily(string cls) => cls switch
    {
        "pi" => "pistol",
        "rv" => "revolver",
        "ar" => "autorifle",
        "smg" or "sb" => "smg",
        "sg" => "shotgun",
        "sr" => "sniper",
        "tr" => "tacrifle",
        "mg" => "heavy",
        "lr" => "launched",
        "ex" => "thrown",
        _ => null,
    };

    public static bool IsFirearm(string cls) => cls is "pi" or "rv" or "ar" or "smg" or "sb" or "sg" or "sr" or "tr" or "mg" or "lr";

    static bool Candidate(string stem) =>
        stem.StartsWith("w_", StringComparison.OrdinalIgnoreCase)
        && !stem.StartsWith("w_at_", StringComparison.OrdinalIgnoreCase)
        && !stem.StartsWith("w_ammo_", StringComparison.OrdinalIgnoreCase)
        && !stem.StartsWith("w_preset_", StringComparison.OrdinalIgnoreCase)
        && !stem.StartsWith("w_root_", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The weapons among <paramref name="names"/> (any LOD) and their own parts. A name is a part of the longest other
    /// name it extends (<c>w_ar_kozlov_01_mag_01</c> of <c>w_ar_kozlov_01</c>); a name left over that extends the stem of a
    /// numbered weapon without being a sibling (<c>w_ex_grenade_body_01</c> of <c>w_ex_grenade_01</c>, not
    /// <c>w_me_knife_02</c> of <c>w_me_knife_01</c>) is a part of it too.
    /// </summary>
    public static List<Weapon> Weapons(IEnumerable<string> names)
    {
        var all = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var n in names) all.Add(n);
        var stems = all.Select(Stem).Where(Candidate).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var set = new HashSet<string>(stems, StringComparer.OrdinalIgnoreCase);
        var owner = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var s in stems)
        {
            // longest proper prefix that is itself a name: walk back over the underscores
            for (int i = s.LastIndexOf('_'); i > 2; i = s.LastIndexOf('_', i - 1))
                if (set.Contains(s[..i])) { owner[s] = s[..i]; break; }
        }
        var roots = stems.Where(s => !owner.ContainsKey(s)).ToList();
        foreach (var s in roots.ToList())
        {
            foreach (var b in roots)
            {
                if (string.Equals(b, s, StringComparison.OrdinalIgnoreCase) || Numbered.Match(b) is not { Success: true } m) continue;
                string stem = m.Groups[1].Value;
                if (s.StartsWith(stem + "_", StringComparison.OrdinalIgnoreCase)
                    && !Regex.IsMatch(s[(stem.Length + 1)..], @"^\d+$"))
                { owner[s] = b; break; }
            }
        }
        string Top(string s) { for (int g = 0; owner.TryGetValue(s, out var o) && g < 16; g++) s = o; return s; }
        var parts = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var s in stems)
            if (owner.ContainsKey(s))
            {
                var t = Top(s);
                if (!parts.TryGetValue(t, out var l)) parts[t] = l = new List<string>();
                l.Add(s);
            }
        return stems.Where(s => !owner.ContainsKey(s))
            .OrderBy(s => s, StringComparer.OrdinalIgnoreCase)
            .Select(s => new Weapon(s, ClassOf(s), (parts.TryGetValue(s, out var l) ? l : new List<string>()).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList(),
                new[] { s + "_hi", s + "_mid", s }.Count(all.Contains)))
            .ToList();
    }

    /// <summary>
    /// Shared attachments offered to a weapon class: the class's own (<c>w_at_pi_*</c> for pistols and revolvers,
    /// <c>w_at_sg_*</c>, <c>w_at_sr_*</c>, <c>w_at_ar_*</c> for rifles, SMGs and machine guns) and the generic ones.
    /// None for melee, thrown, equipment and sports items. The socket each one fits is decided from its root bone.
    /// </summary>
    public static List<string> Attachments(IEnumerable<string> names, string cls)
    {
        if (!IsFirearm(cls)) return new List<string>();
        string[] classInfix = { "pi", "sg", "sr", "ar", "smg", "mg" };
        string own = cls switch { "pi" or "rv" => "pi", "sg" => "sg", "sr" => "sr", "ar" or "smg" or "sb" or "mg" or "tr" => "ar", _ => "" };
        return names.Select(Stem).Where(n => n.StartsWith("w_at_", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(n =>
            {
                var w = n.Split('_');
                string infix = w.Length > 2 ? w[2].ToLowerInvariant() : "";
                return !classInfix.Contains(infix) || infix == own || own == "ar" && infix is "smg" or "mg";
            })
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>The slot word of a part from its name: <c>w_ar_kozlov_01_barrel_02</c> -&gt; <c>barrel</c>; attachments: the words after <c>w_at_</c>.</summary>
    public static string SlotWord(string weapon, string part)
    {
        string rest = part.StartsWith(weapon + "_", StringComparison.OrdinalIgnoreCase) ? part[(weapon.Length + 1)..]
            : part.StartsWith("w_at_", StringComparison.OrdinalIgnoreCase) ? part[5..] : part;
        var m = Numbered.Match(rest);
        return m.Success ? m.Groups[1].Value : rest;
    }
}
