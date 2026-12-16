using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Vanta.Games.GTA6.Integration.Names;

namespace Vanta.Games.GTA6.Integration.Ped;

// Port de SixNG (GPL-3.0): crates/sixng-core/src/wardrobe.rs (variations, chain_tint, mask_has, pick, pick_for,
// prefixes, variation_lists). Ver Integration\Ped\NOTICE.md.
// Nao portado: dirt_presets (XML de common.rpf).

public sealed record PartTint(string Spec, string Palette, string? PaletteName, byte[] Rows, string FromItem, bool DefaultPalette);

/// <summary>Uma peca (item do guarda-roupa) de uma variacao.</summary>
public sealed class Part
{
    public string Item = "";
    public string? Category, Name, Drawable, Named, Guid, ColourTag, HairPreset, Preset, Layer;
    public List<(string Old, string New)> TexRemap = new();
    public SortedDictionary<string, List<string>> Tags = new(StringComparer.Ordinal);
    public PartTint? Tint;
    public byte[]? Colour;
    public (string Category, string Colour)? StrandColour;
    public string State = "";
    public List<(string Albedo, string Normal)> Skins = new();
    public SortedDictionary<string, int> Candidates = new(StringComparer.Ordinal);
    public List<(string Layer, string Mask)> Hides = new();
    public List<(string Layer, uint Sub, string Mask)> HidesSub = new();
    public List<(string State, string Guid)> StateGuids = new();
}

public sealed class Variation
{
    public string Id = "";
    public JsonNode? Scale;
    public SortedDictionary<string, List<string>> Tags = new(StringComparer.Ordinal);
    public List<Part> Parts = new();
    public List<string> Includes = new();
}

public static class Wardrobe
{
    // ---- helpers de JSON (serde_json::Value) -----------------------------------------------------
    internal static ulong? U64(JsonNode? n)
    {
        if (n is not JsonValue v) return null;
        object? o;
        try { o = v.GetValue<object>(); } catch { return null; }
        return o switch
        {
            byte b => b, sbyte sb when sb >= 0 => (ulong)sb, ushort us => us, short s when s >= 0 => (ulong)s,
            uint ui => ui, int i when i >= 0 => (ulong)i, ulong ul => ul, long l when l >= 0 => (ulong)l,
            System.Text.Json.JsonElement je when je.ValueKind == System.Text.Json.JsonValueKind.Number && je.TryGetUInt64(out var x) => x,
            _ => null,
        };
    }

    internal static string? Str(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;
    static string F(uint h) => Meta7a.FieldName(h);
    static JsonNode? At(JsonNode? n, string key) => n is JsonObject o && o.TryGetPropertyValue(key, out var v) ? v : null;
    static IEnumerable<JsonNode?> Arr(JsonNode? n) => n is JsonArray a ? a : Enumerable.Empty<JsonNode?>();
    static bool AnyNonZero(string g) => g.Any(c => c != '0');

    // ---- mascaras ------------------------------------------------------------------------------

    static string MaskOf(JsonNode? v) => Str(v)?.ToLowerInvariant() ?? "";

    /// <summary>Se a mascara de ocultar tem a regiao <paramref name="n"/> (base 1): bit n-1, digitos hex do mais alto ao mais baixo.</summary>
    public static bool MaskHas(string mask, uint n)
    {
        if (n < 1) return false;
        uint bit = n - 1;
        int i = (int)(bit / 4);
        if (i >= mask.Length) return false;
        int d = Convert.ToInt32(mask[mask.Length - 1 - i].ToString(), 16);
        return ((d >> (int)(bit % 4)) & 1) == 1;
    }

    // ---- tint ----------------------------------------------------------------------------------

    /// <summary>Tint de uma cadeia de itens (item primeiro, depois os pais).</summary>
    public static PartTint? ChainTint(IReadOnlyList<JsonNode?> chain)
    {
        ulong U(JsonNode? c, uint h) => U64(At(c, F(h))) ?? 0;
        var items = chain.Select(c => new ChainItem((uint)U(c, 0x65121749), (uint)U(c, 0x5ecf9331),
            new[] { 0xc4d75d79u, 0xf4fb3decu, 0xab5d2a85u }.Select(h => (byte)Math.Min(U(c, h), 255ul)).ToArray())).ToList();
        var t = PedTint.Resolve(items);
        return t is null ? null : new PartTint(t.Spec, t.Palette.ToString("x8"), PedTint.PaletteName(t.Palette), t.Rows, t.Item.ToString("x8"), t.DefaultPalette);
    }

    // ---- tags ----------------------------------------------------------------------------------

    static void TagWords(JsonNode? v, Dictionary<uint, (string Prefix, string Drawable)> pre, SortedDictionary<string, List<string>> o)
    {
        foreach (var t in Arr(At(v, F(0x12f85293))))
        {
            if (U64(At(t, "Key")) is not ulong k) continue;
            var words = new List<string>();
            foreach (var x in Arr(At(t, "Item")))
            {
                if (U64(x) is not ulong xv) continue;
                if (pre.TryGetValue((uint)xv, out var p)) words.Add(p.Prefix);
                else
                {
                    var n = Meta7a.LookupName((uint)xv);
                    if (!string.IsNullOrEmpty(n)) words.Add(n);
                }
            }
            if (words.Count > 0) o[((uint)k).ToString("x8")] = words;
        }
    }

    static List<(string Slot, ulong Hash)> SetTextures(IReadOnlyList<JsonNode?> chain)
    {
        foreach (var c in chain)
            foreach (var s in Arr(At(c, F(0xebacf18c))))
            {
                var e = At(s, F(0xe7cb9e1b));
                var v = new List<(string, ulong)>();
                foreach (var (k, x) in new[] { ("diffusetex", Str(At(e, F(0xead733fc)))), ("bumptex", Str(At(e, "Normal"))) })
                    if (x is not null && ulong.TryParse(x, System.Globalization.NumberStyles.HexNumber, null, out var h) && h != 0) v.Add((k, h));
                if (v.Count > 0) return v;
            }
        return new();
    }

    // ---- nomes de drawable ----------------------------------------------------------------------

    /// <summary>joaat exato de cada prefixo separado por '_' dos nomes -> (prefixo, um drawable com ele; os <c>_full</c> primeiro).</summary>
    public static Dictionary<uint, (string Prefix, string Drawable)> Prefixes(IEnumerable<string> names)
    {
        var m = new Dictionary<uint, (string, string)>();
        foreach (var n in names)
        {
            var parts = n.Split('_');
            for (int i = 1; i <= parts.Length; i++)
            {
                var p = string.Join("_", parts[..i]);
                var h = NameHash.JoaatExact(p);
                if (!m.TryGetValue(h, out var e)) m[h] = (p, n);
                else if (!e.Item2.EndsWith("_full") && n.EndsWith("_full")) m[h] = (e.Item1, n);
            }
        }
        return m;
    }

    internal static string? BodyClass(string name) =>
        name.Split('_').FirstOrDefault(t => t.Length == 3 && (t[0] == 'f' || t[0] == 'm') && "rbocki0".Contains(t[1]) && char.IsAsciiDigit(t[2]));

    /// <summary>O drawable que usa mais texturas do item (<c>_full</c> antes de cull e LOD, depois por nome).</summary>
    public static string? Pick(SortedDictionary<string, int> counts) => PickFor(counts, null, null);

    /// <summary>Melhor drawable de um item: empate de texturas decidido por prefixo de cabeca, classe de corpo, <c>_full</c> e nome.</summary>
    public static string? PickFor(IDictionary<string, int> counts, string? pedClass, string? headPrefix)
    {
        bool Hp(string n) => headPrefix is not null && n.StartsWith(headPrefix, StringComparison.Ordinal);
        bool Bc(string n) => pedClass is not null && BodyClass(n) == pedClass;
        // Iterator::max_by: compare(melhor, novo); o novo vence se nao for Less... (empate => o ultimo). Ultimo criterio: b.0.cmp(a.0)
        string? best = null; int bestN = 0;
        foreach (var (n, c) in counts.OrderBy(k => k.Key, StringComparer.Ordinal))
        {
            if (best is null) { best = n; bestN = c; continue; }
            int cmp = bestN.CompareTo(c);
            if (cmp == 0) cmp = Hp(best).CompareTo(Hp(n));
            if (cmp == 0) cmp = Bc(best).CompareTo(Bc(n));
            if (cmp == 0) cmp = best.EndsWith("_full").CompareTo(n.EndsWith("_full"));
            if (cmp == 0) cmp = string.CompareOrdinal(n, best);
            if (cmp <= 0) { best = n; bestN = c; }
        }        return best;
    }

    static string? PickWithName(SortedDictionary<string, int> counts, (string Prefix, string Drawable)? name, string? pedClass, string? headPrefix)
    {
        if (name is { } nm)
        {
            var matched = new SortedDictionary<string, int>(counts.Where(k => k.Key.StartsWith(nm.Prefix, StringComparison.Ordinal)).ToDictionary(k => k.Key, k => k.Value), StringComparer.Ordinal);
            return PickFor(matched, pedClass, headPrefix) ?? nm.Drawable;
        }
        return PickFor(counts, pedClass, headPrefix);
    }

    static List<JsonNode?> ItemChain(JsonNode? it, Dictionary<ulong, JsonNode?> items)
    {
        var chain = new List<JsonNode?> { it };
        while (chain.Count < 8)
        {
            var last = chain[^1];
            JsonNode? next = null;
            foreach (var k in new[] { 0x080eec39u, 0xe13ebaf8u })
            {
                if (U64(At(last, F(k))) is ulong x && x != 0 && items.TryGetValue(x, out var n) && !chain.Any(c => ReferenceEquals(c, n))) { next = n; break; }
            }
            if (next is null) break;
            chain.Add(next);
        }
        return chain;
    }

    static void Hashes64(JsonNode? v, List<ulong> o)
    {
        switch (v)
        {
            case JsonArray a: foreach (var x in a) Hashes64(x, o); break;
            case JsonObject ob: foreach (var kv in ob) Hashes64(kv.Value, o); break;
            case JsonValue jv when Str(jv) is string s && s.Length == 16:
                if (ulong.TryParse(s, System.Globalization.NumberStyles.HexNumber, null, out var h) && h != 0) o.Add(h);
                break;
        }
    }

    static readonly uint[] NameTags = { 0x4bfd27dd, 0x023e5a2f, 0x2a8cdb1d, 0x2cd31b46 };

    static bool IsFit(string t) => t.Length == 3 && (t[0] == 'm' || t[0] == 'f') && char.IsAsciiLetterLower(t[1]) && char.IsAsciiDigit(t[2]);

    /// <summary>Decodifica as variacoes de um recurso de guarda-roupa. <paramref name="tu"/> pode ser null (sem drawable por textura).</summary>
    public static List<Variation> Variations(Meta7a m, Dictionary<uint, (string Prefix, string Drawable)> pre, TexUsers? tu, string archive)
    {
        List<JsonNode?> Get(uint h) => m.Objects(h).Select(o => (JsonNode?)m.Object(h, o, 0)).Where(x => x is not null).ToList();
        var items = new Dictionary<ulong, JsonNode?>();
        foreach (var v in Get(0xf795e8ba)) if (U64(At(v, F(0x65121749))) is ulong id) items[id] = v;
        List<uint> Tags(JsonNode? v, uint key) =>
            Arr(At(v, F(0x12f85293))).Where(t => U64(At(t, "Key")) == key).SelectMany(t => Arr(At(t, "Item"))).Select(x => U64(x)).Where(x => x.HasValue).Select(x => (uint)x!.Value).ToList();

        var modelMats = new Dictionary<string, List<int>>();
        if (tu is not null)
            for (int mi = 0; mi < tu.MaterialModels.Count; mi++)
                foreach (var mm in tu.MaterialModels[mi])
                {
                    var (mid, mname) = tu.Models[mm];
                    if (mid.StartsWith(archive, StringComparison.Ordinal))
                    {
                        if (!modelMats.TryGetValue(mname, out var l)) modelMats[mname] = l = new List<int>();
                        l.Add(mi);
                    }
                }
        var classCounts = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var it in items.Values)
            foreach (var k in NameTags)
                foreach (var x in Tags(it, k))
                    if (pre.TryGetValue(x, out var p) && p.Prefix.Contains('_') && BodyClass(p.Prefix) is string bc)
                        classCounts[bc] = classCounts.GetValueOrDefault(bc) + 1;
        string? pedClass = classCounts.Count == 0 ? null : classCounts.OrderBy(k => k.Value).Last().Key; // max_by_key: ultimo maximo

        var outv = new List<Variation>();
        foreach (var v in Get(0xa9d57751))
        {
            var includes = new List<string>();
            var states = new List<ulong>();
            var links = new List<JsonNode?>();
            foreach (var ln in Arr(At(v, F(0xfb5bb20d))))
            {
                if (U64(At(ln, F(0x65121749))) is not ulong id) continue;
                if (items.TryGetValue(id, out var it)) { links.Add(it); states.Add(U64(At(ln, "StateName")) ?? 0); }
                else includes.Add(((uint)id).ToString("x8"));
            }
            string? headPrefix = links.Select(it => ItemChain(it, items).Select(c => Tags(c, 0x4bfd27dd).Select(x => pre.TryGetValue(x, out var p) ? p.Prefix : null).FirstOrDefault(p => p is not null)).FirstOrDefault(p => p is not null))
                .Select(p => p is null ? null : (p.EndsWith("_full") ? p[..^5] : p) + "_").FirstOrDefault(p => p is not null);

            var parts = new List<Part>();
            for (int li = 0; li < links.Count; li++)
            {
                var it = links[li];
                ulong wantState = states[li];
                var chain = ItemChain(it, items);
                var tex = new List<ulong>();
                foreach (var c in chain) Hashes64(c, tex);
                var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
                if (tu is not null)
                    foreach (var h in tex)
                    {
                        var models = tu.Users(h).SelectMany(mi => tu.MaterialModels[mi]).Distinct().OrderBy(x => x).ToList();
                        foreach (var mi in models)
                        {
                            var (cid, cname) = tu.Models[mi];
                            if (cid.StartsWith(archive, StringComparison.Ordinal) && cname.Length > 0) counts[cname] = counts.GetValueOrDefault(cname) + 1;
                        }
                    }
                (string Prefix, string Drawable)? name = null;
                foreach (var c in chain)
                {
                    foreach (var k in NameTags)
                        foreach (var x in Tags(c, k))
                            if (name is null && pre.TryGetValue(x, out var p) && p.Prefix.Contains('_')) name = p;
                    if (name is not null) break;
                }
                string? category = null;
                foreach (var c in chain)
                    if (U64(At(c, "Category")) is ulong cat && cat != 0)
                    {
                        var n = Meta7a.LookupName((uint)cat);
                        category = !string.IsNullOrEmpty(n) ? n : ((uint)cat).ToString("x8");
                        break;
                    }
                var drawable = PickWithName(counts, name, pedClass, headPrefix);
                string? named = name is { } nn && nn.Prefix.Split('_').Any(IsFit) ? nn.Drawable : null;
                JsonNode? StateOf(JsonNode? c)
                {
                    var st = Arr(At(c, F(0xebacf18c))).ToList();
                    if (st.Count == 0) return null;
                    return st.FirstOrDefault(s => U64(At(s, "StateName")) == wantState) ?? st[0];
                }
                var states_ = chain.Select(StateOf).Where(s => s is not null).ToList();
                string? guid = states_.Select(s => Str(At(At(s, F(0xe7cb9e1b)), F(0x41acf8eb)))).FirstOrDefault(g => g is not null && AnyNonZero(g));
                var skins = new List<(string, string)>();
                foreach (var s in states_)
                {
                    var e = At(s, F(0xe7cb9e1b));
                    var alb = Str(At(e, F(0xead733fc)));
                    if (alb is not null && AnyNonZero(alb)) skins.Add((alb, Str(At(e, "Normal")) ?? "0"));
                }
                string? colourTag = null;
                foreach (var c in chain)
                    foreach (var x in Tags(c, 0xe60617ae))
                        if (colourTag is null && PedTint.ColourWord(x) is string w) colourTag = w;
                byte[]? colour = null;
                foreach (var s in states_)
                    if (U64(At(s, F(0x46d26d93))) is ulong cv && cv != 0) { { uint cu = (uint)cv; colour = new[] { (byte)(cu >> 24), (byte)(cu >> 16), (byte)(cu >> 8), (byte)cu }; } break; }
                string? hairPreset = chain.Select(c => Tags(c, 0xf7b14eb8).Cast<uint?>().FirstOrDefault()).FirstOrDefault(x => x.HasValue) is { } hp ? hp.ToString("x8") : null;
                var texRemap = new List<(string, string)>();
                if (drawable is not null && modelMats.TryGetValue(drawable, out var mats))
                    foreach (var (slot, nw) in SetTextures(chain))
                    {
                        var own = mats.SelectMany(mi => tu!.Materials[mi].Slots.Where(s => s.Slot == slot).Select(s => s.Hash)).Distinct().OrderBy(x => x).ToList();
                        if (own.Count == 1 && own[0] != nw) texRemap.Add((own[0].ToString("x16"), nw.ToString("x16")));
                    }
                var tg = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
                for (int ci = chain.Count - 1; ci >= 0; ci--) TagWords(chain[ci], pre, tg);
                var tint = ChainTint(chain);
                string? preset = chain.Select(c => U64(At(c, F(0xe13ebaf8)))).FirstOrDefault(x => x.HasValue && x != 0) is { } pv ? ((uint)pv).ToString("x8") : null;
                (string, string)? strand = null;
                foreach (var c in chain)
                {
                    var tv = Tags(c, 0xb28c2b3f);
                    if (tv.Count >= 2) { strand = (tv[0].ToString("x8"), tv[1].ToString("x8")); break; }
                }
                var masked = states_.FirstOrDefault(s => new[] { 0x35ff19d7u, 0x3b7601deu }.Any(k => At(s, F(k)) is JsonArray a && a.Count > 0));
                var hides = new List<(string, string)>();
                var hidesSub = new List<(string, uint, string)>();
                if (masked is not null)
                {
                    foreach (var e in Arr(At(masked, F(0x35ff19d7)))) hides.Add((((uint)(U64(At(e, "Key")) ?? 0)).ToString("x8"), MaskOf(At(e, "Item"))));
                    foreach (var e in Arr(At(masked, F(0x3b7601de))))
                    {
                        var k = ((uint)(U64(At(e, "Key")) ?? 0)).ToString("x8");
                        foreach (var x in Arr(At(e, "Item"))) hidesSub.Add((k, (uint)(U64(At(x, "Key")) ?? 0), MaskOf(At(x, "Item"))));
                    }
                }
                string? layer = states_.Select(s => U64(At(s, F(0x1d52bc91)))).FirstOrDefault(x => x.HasValue && x != 0) is { } lv ? ((uint)lv).ToString("x8") : null;
                var stateGuids = new List<(string, string)>();
                foreach (var s in chain.SelectMany(c => Arr(At(c, F(0xebacf18c)))))
                {
                    var sn = ((uint)(U64(At(s, "StateName")) ?? 0)).ToString("x8");
                    if (Str(At(At(s, F(0xe7cb9e1b)), F(0x41acf8eb))) is string g && AnyNonZero(g) && !stateGuids.Any(x => x.Item1 == sn)) stateGuids.Add((sn, g));
                }
                var part = new Part
                {
                    Layer = layer, Hides = hides, HidesSub = hidesSub, StateGuids = stateGuids,
                    Item = ((uint)(U64(At(it, F(0x65121749))) ?? 0)).ToString("x8"), Category = category, Name = name?.Prefix, Drawable = drawable,
                    TexRemap = texRemap, Tags = tg, Tint = tint, Named = named, Guid = guid, Colour = colour, ColourTag = colourTag, HairPreset = hairPreset,
                    StrandColour = strand, Preset = preset, State = ((uint)wantState).ToString("x8"), Skins = skins, Candidates = counts,
                };
                parts.Add(part);
            }
            var vt = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
            TagWords(v, pre, vt);
            outv.Add(new Variation { Id = ((uint)(U64(At(v, F(0x65121749))) ?? 0)).ToString("x8"), Scale = At(v, "Scale")?.DeepClone(), Tags = vt, Parts = parts, Includes = includes });
        }
        return outv;
    }

    /// <summary>Listas de variacao por modelo (PSO com struct a5ea6310): id da variacao -> (hash do modelo, tipo de outfit, escala).</summary>
    public static Dictionary<uint, (uint Model, uint OutfitType, double Scale)> VariationLists(JsonNode? psoJson)
    {
        var o = new Dictionary<uint, (uint, uint, double)>();
        if (At(psoJson, "objects") is not JsonObject objs) return o;
        foreach (var (k, list) in objs)
        {
            if (!k.StartsWith("78262a67")) continue;
            foreach (var ob in Arr(list))
            {
                if (U64(At(ob, "Key")) is not ulong model) continue;
                foreach (var it in Arr(At(ob, "Item")))
                    if (U64(At(it, F(0xfc7eaa76))) is ulong v && U64(At(it, F(0xfee182a6))) is ulong c)
                        o[(uint)v] = ((uint)model, (uint)c, At(it, "Scale") is JsonValue sv && sv.TryGetValue<double>(out var d) ? d : 1.0);
            }
        }
        return o;
    }
}



