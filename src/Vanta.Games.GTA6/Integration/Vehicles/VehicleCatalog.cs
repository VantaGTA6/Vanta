#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Vanta.Games.GTA6.Integration.Vehicles;

/// <summary>
/// Named model entries of one archive (from SixNG's index, e.g. work\index\levels.json): name -&gt; its drawable (dr) and
/// fragment (ft) entries. Vehicles, their tuning parts, rims and tyres live in levels.rpf.
/// </summary>
public sealed class VehicleModelIndex
{
    public sealed record Entry(string Id, long Offset, long USize, string Rtype);

    public string Archive { get; init; } = "levels.rpf";
    public Dictionary<string, List<Entry>> ByName { get; } = new(StringComparer.OrdinalIgnoreCase);

    public void Add(string name, Entry e)
    {
        if (!ByName.TryGetValue(name, out var l)) ByName[name] = l = new List<Entry>();
        l.Add(e);
    }

    /// <summary>Read the dr/ft entries of a SixNG archive index (streamed: levels.json is about 100 MB).</summary>
    public static VehicleModelIndex Load(string indexJson)
    {
        var ix = new VehicleModelIndex { Archive = Path.GetFileNameWithoutExtension(indexJson) + ".rpf" };
        var bytes = File.ReadAllBytes(indexJson);
        var r = new Utf8JsonReader(bytes, new JsonReaderOptions { CommentHandling = JsonCommentHandling.Skip });
        // find "entries": [
        while (r.Read())
            if (r.TokenType == JsonTokenType.PropertyName && r.CurrentDepth == 1 && r.ValueTextEquals("entries")) break;
        if (!r.Read() || r.TokenType != JsonTokenType.StartArray) return ix;
        while (r.Read() && r.TokenType == JsonTokenType.StartObject)
        {
            string? name = null, rtype = null, id = null; long off = -1, usize = 0;
            int depth = r.CurrentDepth;
            while (r.Read() && !(r.TokenType == JsonTokenType.EndObject && r.CurrentDepth == depth))
            {
                if (r.TokenType != JsonTokenType.PropertyName || r.CurrentDepth != depth + 1) continue;
                if (r.ValueTextEquals("name")) { r.Read(); name = r.TokenType == JsonTokenType.String ? r.GetString() : null; }
                else if (r.ValueTextEquals("rtype")) { r.Read(); rtype = r.TokenType == JsonTokenType.String ? r.GetString() : null; }
                else if (r.ValueTextEquals("id")) { r.Read(); id = r.TokenType == JsonTokenType.String ? r.GetString() : null; }
                else if (r.ValueTextEquals("off")) { r.Read(); if (r.TokenType == JsonTokenType.Number) off = r.GetInt64(); }
                else if (r.ValueTextEquals("usize")) { r.Read(); if (r.TokenType == JsonTokenType.Number) usize = r.GetInt64(); }
                else r.Skip();
            }
            if (name != null && off >= 0 && rtype is "dr" or "ft")
                ix.Add(name, new Entry(id ?? $"{ix.Archive}@{off:x}", off, usize, rtype!));
        }
        return ix;
    }

    /// <summary>
    /// Build the index from the Explorer's own archive entries (any TOC): <c>name.ydr</c> / <c>name.yft</c> become dr / ft
    /// entries at their resource offset. Needs no external index.
    /// </summary>
    public static VehicleModelIndex FromEntries(string archive, IEnumerable<(string FileName, long Offset, long Size)> entries)
    {
        var ix = new VehicleModelIndex { Archive = archive };
        foreach (var (file, off, size) in entries)
        {
            if (string.IsNullOrEmpty(file)) continue;
            string? rtype = file.EndsWith(".ydr", StringComparison.OrdinalIgnoreCase) ? "dr"
                : file.EndsWith(".yft", StringComparison.OrdinalIgnoreCase) ? "ft" : null;
            if (rtype == null) continue;
            ix.Add(file[..^4], new Entry($"{archive}@{off:x}", off, size, rtype));
        }
        return ix;
    }

    public IReadOnlyList<Entry> Get(string name) =>
        ByName.TryGetValue(name, out var l) ? l : (IReadOnlyList<Entry>)Array.Empty<Entry>();

    /// <summary>The entry of a model at a level: <c>&lt;stem&gt;_hi</c> (0), <c>_mid</c> (1), the bare name (2); the nearest present one.</summary>
    public (string Name, Entry Entry)? AtLod(string stem, int lod)
    {
        var names = VehicleCatalog.LodNames(stem);
        for (int d = 0; d < names.Length; d++)
            foreach (int k in new[] { lod + d, lod - d }.Distinct())
                if (k >= 0 && k < names.Length && ByName.TryGetValue(names[k], out var l) && l.Count > 0)
                    return (names[k], l.OrderByDescending(e => e.Rtype == "ft").ThenByDescending(e => e.USize).First());
        return null;
    }
}

/// <summary>
/// Vehicle catalog by name, ported from Vice Lens (MIT) lens/vehicles.rs: a vehicle is a body <c>&lt;name&gt;_hi</c>
/// (the detailed level; <c>_mid</c> and the bare name are farther levels) with tuning parts named after it
/// (<c>&lt;name&gt;_bonnet_02</c>, <c>&lt;name&gt;_spoiler_mu_04</c> ...); wheels are apart: rims <c>rim_&lt;style&gt;_&lt;nnn&gt;</c>
/// and tyres <c>tyre_&lt;kind&gt;_&lt;nnn&gt;</c>, both modelled around a unit hub and scaled to the vehicle when fitted.
/// </summary>
public static class VehicleCatalog
{
    /// <summary>Words that name tuning parts, after the vehicle's name (Vice Lens PARTS).</summary>
    public static readonly string[] PartWords =
    {
        "bonnet", "bumf", "bumr", "spoiler", "skirt", "exhaust", "exh", "roof", "grille", "wing", "splitter", "diffuser", "canard",
        "lights", "towing", "int", "mirror", "scoop", "livery", "bullbar",
    };

    /// <summary>Wheel bones a rim and tyre go on.</summary>
    public static bool IsWheelBone(string bone) =>
        bone.Length >= 8 && bone.StartsWith("wheel_", StringComparison.OrdinalIgnoreCase) && bone.Length <= 9
        && bone[6] is 'l' or 'r' && bone[7] is 'f' or 'm' or 'r' && (bone.Length == 8 || char.IsDigit(bone[8]));

    /// <summary>Base name of a model with levels: without <c>_hi</c> or <c>_mid</c>.</summary>
    public static string Stem(string n) =>
        n.EndsWith("_hi", StringComparison.OrdinalIgnoreCase) ? n[..^3]
        : n.EndsWith("_mid", StringComparison.OrdinalIgnoreCase) ? n[..^4] : n;

    public static string[] LodNames(string stem) => new[] { stem + "_hi", stem + "_mid", stem };

    public sealed record Vehicle(string Model, List<string> Parts, int Lods);

    /// <summary>Every vehicle: a base with a <c>_hi</c> fragment and tuning parts named after it.</summary>
    public static List<Vehicle> Vehicles(VehicleModelIndex ix)
    {
        var parts = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var n0 in ix.ByName.Keys)
        {
            var n = Stem(n0);
            int at = -1;
            foreach (var p in PartWords)
            {
                int i = n.IndexOf("_" + p + "_", StringComparison.OrdinalIgnoreCase);
                if (i > 0 && (at < 0 || i < at)) at = i;
            }
            if (at <= 0) continue;
            var b = n[..at];
            if (!parts.TryGetValue(b, out var set)) parts[b] = set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            set.Add(n);
        }
        // a base that is another's part (`skivvy_canvascanopy`) is not a vehicle of its own
        bool IsPart(string b)
        {
            for (int i = b.IndexOf('_'); i > 0; i = b.IndexOf('_', i + 1))
                if (parts.ContainsKey(b[..i])) return true;
            return false;
        }
        var list = new List<Vehicle>();
        foreach (var (b, p) in parts)
        {
            if (!ix.Get(b + "_hi").Any(e => e.Rtype == "ft")) continue;
            if (b.StartsWith("rim", StringComparison.OrdinalIgnoreCase) || b.StartsWith("tyre", StringComparison.OrdinalIgnoreCase) || IsPart(b)) continue;
            int lods = LodNames(b).Count(n => ix.ByName.ContainsKey(n));
            list.Add(new Vehicle(b, p.OrderBy(x => x, StringComparer.Ordinal).ToList(), lods));
        }
        return list.OrderBy(v => v.Model, StringComparer.Ordinal).ToList();
    }

    /// <summary>The kind of a part of <paramref name="vehicle"/> (the first part word after its name), or "".</summary>
    public static string PartKind(string vehicle, string part)
    {
        var rest = part.Length > vehicle.Length + 1 ? part[(vehicle.Length + 1)..] : "";
        // longest word first: "exhaust" before "exh"
        foreach (var p in PartWords.OrderByDescending(w => w.Length))
            if (rest.StartsWith(p, StringComparison.OrdinalIgnoreCase) && (rest.Length == p.Length || rest[p.Length] == '_')) return p;
        return "";
    }

    /// <summary>Rims and tyres by style: <c>rim_&lt;style&gt;_&lt;nnn&gt;</c>, <c>tyre_&lt;kind&gt;_&lt;nnn&gt;</c> (stems, sorted).</summary>
    public static (SortedDictionary<string, List<string>> Rims, SortedDictionary<string, List<string>> Tyres) Wheels(VehicleModelIndex ix)
    {
        var rims = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
        var tyres = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var n0 in ix.ByName.Keys)
        {
            var n = Stem(n0).ToLowerInvariant();
            foreach (var (what, into) in new[] { ("rim_", rims), ("tyre_", tyres) })
            {
                if (!n.StartsWith(what, StringComparison.Ordinal)) continue;
                var rest = n[what.Length..];
                int u = rest.LastIndexOf('_');
                if (u <= 0 || u == rest.Length - 1 || !rest[(u + 1)..].All(char.IsDigit) || !seen.Add(n)) continue;
                var style = rest[..u];
                if (!into.TryGetValue(style, out var l)) into[style] = l = new List<string>();
                l.Add(n);
            }
        }
        foreach (var l in rims.Values.Concat(tyres.Values)) l.Sort(StringComparer.Ordinal);
        return (rims, tyres);
    }

    /// <summary>
    /// Default wheel for a vehicle without its configuration table (not read yet): a street rim and a car tyre, as the
    /// Vice Lens showroom starts; a two-wheeler (wheel bones on the centre line) takes motorbike styles.
    /// </summary>
    public static (string? Rim, string? Tyre) DefaultWheel(IReadOnlyList<string> rims, IReadOnlyList<string> tyres, bool twoWheeler = false)
    {
        string? Pick(IReadOnlyList<string> l, params string[] prefs)
        {
            foreach (var p in prefs)
                if (l.FirstOrDefault(x => x.StartsWith(p, StringComparison.OrdinalIgnoreCase)) is { } hit) return hit;
            return l.Count > 0 ? l[0] : null;
        }
        return twoWheeler
            ? (Pick(rims, "rim_motorbike_street_", "rim_motorbike_sports_", "rim_motorbike_"), Pick(tyres, "tyre_motorbike_", "tyre_"))
            : (Pick(rims, "rim_street_", "rim_race_"), Pick(tyres, "tyre_car_", "tyre_"));
    }
}
