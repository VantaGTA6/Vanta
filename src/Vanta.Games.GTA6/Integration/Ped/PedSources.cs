using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Vanta.Games.GTA6.Integration.Ped;

/// <summary>Named resources of packs.rpf from the archive index (<c>packs.json</c>): name -&gt; every entry with that name.</summary>
public sealed class PedPackIndex
{
    public sealed record Entry(string Id, long Offset, long USize, string Rtype);

    public Dictionary<string, List<Entry>> ByName { get; } = new(StringComparer.OrdinalIgnoreCase);

    public static PedPackIndex Load(string packsJson)
    {
        using var doc = JsonDocument.Parse(File.ReadAllBytes(packsJson));
        var ix = new PedPackIndex();
        foreach (var e in doc.RootElement.GetProperty("entries").EnumerateArray())
        {
            if (!e.TryGetProperty("name", out var n) || n.ValueKind != JsonValueKind.String) continue;
            var rt = e.TryGetProperty("rtype", out var r) ? r.GetString() ?? "" : "";
            if (rt is not ("dr" or "ft")) continue;
            var name = n.GetString()!;
            if (!ix.ByName.TryGetValue(name, out var l)) ix.ByName[name] = l = new();
            l.Add(new Entry(e.GetProperty("id").GetString() ?? "", e.GetProperty("off").GetInt64(), e.TryGetProperty("usize", out var u) ? u.GetInt64() : 0, rt));
        }
        return ix;
    }

    public IEnumerable<string> DrawableNames => ByName.Where(kv => kv.Value.Any(e => e.Rtype == "dr")).Select(kv => kv.Key);

    public IReadOnlyList<Entry> Get(string name, string rtype) =>
        ByName.TryGetValue(name, out var l) ? l.Where(e => e.Rtype == rtype).OrderBy(e => e.Offset).ToList() : Array.Empty<Entry>();
}

/// <summary>
/// The master ped skeleton of a character : the fragment `ambient_femalebody`,
/// `ambient_malebody`, `ambient_kidbody` or `ambient_infantbody` by the body-fit tag of its parts: a fit whose second
/// letter is k/i is a kid/infant; otherwise male when the fit starts with 'm', else female (no fit = female).
/// </summary>
public static class PedSkeletonSource
{
    /// <summary>An animal has its bones in the fragment with its own name; a person shares those of its kind of body.</summary>
    public static string For(string model, string? fit) => PedLook.IsAnimal(model.ToLowerInvariant()) ? model.ToLowerInvariant() : BodyFor(fit);

    public static string BodyFor(string? fit)
    {
        if (fit is { Length: >= 2 })
        {
            if (fit[1] == 'k') return "ambient_kidbody";
            if (fit[1] == 'i') return "ambient_infantbody";
            if (fit[0] == 'm') return "ambient_malebody";
        }
        return "ambient_femalebody";
    }
}

/// <summary>
/// Strand-hair parts -&gt; groom resources of packs.rpf, from an imported <c>hair_links.json</c> (the exact links need the
/// archive's encrypted table of contents, which Vanta does not read).
/// </summary>
public sealed class HairLinks
{
    public sealed record Link(string Placeholder, string? Fit, string Part, double Confidence, List<long> Grooms, List<long> Shared);

    public Dictionary<string, List<Link>> ByGuid { get; } = new(StringComparer.OrdinalIgnoreCase);
    public bool Exact { get; private set; }

    public static HairLinks Load(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllBytes(path));
        var r = doc.RootElement;
        var h = new HairLinks { Exact = r.TryGetProperty("exact", out var ex) && ex.ValueKind == JsonValueKind.True };
        foreach (var kv in r.GetProperty("links").EnumerateObject())
            h.ByGuid[kv.Name] = kv.Value.EnumerateArray().Select(l => new Link(
                l.GetProperty("placeholder").GetString() ?? "",
                l.TryGetProperty("fit", out var f) && f.ValueKind == JsonValueKind.String ? f.GetString() : null,
                l.TryGetProperty("part", out var p) ? p.GetString() ?? "" : "",
                l.TryGetProperty("confidence", out var c) ? c.GetDouble() : 0,
                l.TryGetProperty("grooms", out var g) ? g.EnumerateArray().Select(x => x.GetInt64()).ToList() : new(),
                l.TryGetProperty("shared", out var s) && s.ValueKind == JsonValueKind.Array ? s.EnumerateArray().Select(x => x.GetInt64()).ToList() : new())).ToList();
        return h;
    }

    static string NoFull(string n) => n.EndsWith("_full", StringComparison.OrdinalIgnoreCase) ? n[..^5] : n;

    /// <summary>
    /// The link of a strand part: by its asset GUID (first link with grooms and the character's fit, else the first with grooms),
    /// else the most confident link whose placeholder is the part's drawable. Garment fur below confidence 0.5 is ignored.
    /// Not ported: dropping grooms a stronger link claims (the `rivals` refinement).
    /// </summary>
    public (Link Link, string By)? Resolve(string? guid, string drawable, string? fit)
    {
        if (guid is not null && ByGuid.TryGetValue(guid, out var l))
        {
            var withGrooms = l.Where(x => x.Grooms.Count > 0 && Usable(x)).ToList();
            var pick = withGrooms.FirstOrDefault(x => x.Fit == fit) ?? withGrooms.FirstOrDefault();
            if (pick is not null) return (pick, $"asset id {guid}");
        }
        var want = NoFull(drawable);
        var byName = ByGuid.Values.SelectMany(x => x).Where(x => x.Grooms.Count > 0 && Usable(x) && string.Equals(NoFull(x.Placeholder), want, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(x => x.Confidence).FirstOrDefault();
        return byName is null ? null : (byName, "placeholder name");
    }

    static bool Usable(Link l) => l.Part is "hair" or "beard" or "brows" or "lashes" || l.Confidence >= 0.5;
}
