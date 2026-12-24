using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Vanta.Games.GTA6.Integration.Index;
using Vanta.Games.GTA6.Integration.Names;

namespace Vanta.Games.GTA6.Integration.Ped;

/// <summary>
/// The ped tables built from the packs.rpf index (index steps): the outfit list per model (<c>ped_models.json</c>),
/// which materials use each texture (<c>texture_users.jsonl.gz</c>) and which drawable each wardrobe asset GUID
/// resolves to (<c>asset_drawables.json</c>).
/// </summary>
public static class PedTables
{
    public const string Packs = "packs.rpf";
    const uint Variation = 0xa9d57751, ListItem = 0xa5ea6310, OutfitList = 0x78262a67, ModelInfo = 0xeb66d086, Item = 0xf795e8ba;
    const uint IdField = 0x65121749, TagsField = 0x12f85293;

    /// <summary>The steps, in build order (asset drawables read the texture users).</summary>
    public static IIndexStep[] Steps => new IIndexStep[] { new PedModelsStep(), new TextureUsersStep(), new AssetDrawablesStep() };

    static JsonNode? At(JsonNode? n, string key) => n is JsonObject o && o.TryGetPropertyValue(key, out var v) ? v : null;
    static IEnumerable<JsonNode?> Arr(JsonNode? n) => n is JsonArray a ? a : Enumerable.Empty<JsonNode?>();
    static string F(uint h) => Meta7a.FieldName(h);

    static bool HasHash(byte[] b, uint h)
    {
        Span<byte> le = stackalloc byte[4], be = stackalloc byte[4];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(le, h);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(be, h);
        return b.AsSpan().IndexOf(le) >= 0 || b.AsSpan().IndexOf(be) >= 0;
    }

    /// <summary>Runs <paramref name="work"/> over the items in parallel; results keep the item order.</summary>
    static List<T>[] ForAll<TItem, T>(IReadOnlyList<TItem> items, IndexContext ctx, string stage, Func<TItem, List<T>> work)
    {
        var res = new List<T>[items.Count];
        long done = 0;
        Parallel.For(0, items.Count, new ParallelOptions { CancellationToken = ctx.Cancel, MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) }, i =>
        {
            try { res[i] = work(items[i]); }
            catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or IndexOutOfRangeException or OverflowException) { res[i] = new(); }
            long d = Interlocked.Increment(ref done);
            if (d % 256 == 0) ctx.Report(stage, d, items.Count);
        });
        return res;
    }

    internal static void WriteAtomic(string path, Action<Stream> write)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20)) write(fs);
        File.Move(tmp, path, true);
    }

    // ---- ped_models.json ---------------------------------------------------------------------------

    public sealed class Models
    {
        /// <summary>joaat(model) -> wardrobe resource offset and outfits (variation id, outfit type, body scale) in the stored order.</summary>
        public SortedDictionary<uint, PedModelRow> ByModel = new();
        /// <summary>joaat of a head drawable or strand-hair placeholder named by a wardrobe item -> wardrobe resources.</summary>
        public SortedDictionary<uint, List<long>> Heads = new();
        /// <summary>Character name of the ped model table -> the models that carry it.</summary>
        public SortedDictionary<uint, List<uint>> Aliases = new();
    }

    /// <summary>
    /// The outfit list of every model. A packs PSO with records <c>78262a67…</c> (Key, Item: records <c>a5ea6310</c>) maps joaat(model) to its outfits; the
    /// wardrobe meta resource of a model is the one that defines most of those variation ids. The ped model table
    /// (records <c>eb66d086</c>) gives each model a character name (field <c>dc3dfe39</c>).
    /// </summary>
    public static Models BuildModels(IndexContext ctx, ArchiveIndex ix)
    {
        var t = new Models();
        var lists = new SortedDictionary<uint, List<(uint, uint, float)>>();
        using var pe = new PackEntries(ctx.ArchivePath(Packs));
        var psos = ix.Entries.Where(e => e.Kind == EntryKind.Pso).ToList();
        var parsed = ForAll(psos, ctx, "ped model table: outfit lists", e =>
        {
            var b = pe.Read(e);
            bool info = HasHash(b, ModelInfo), list = HasHash(b, ListItem);
            if (!info && !list) return new List<Meta7a>();
            return Meta7a.ParsePso(b) is { } m ? new List<Meta7a> { m } : new List<Meta7a>();
        });
        string key = F(NameHash.JoaatExact("Key")), item = F(NameHash.JoaatExact("Item")), name = F(NameHash.JoaatExact("Name"));
        foreach (var m in parsed.SelectMany(x => x))
        {
            foreach (var o in m.Objects(ModelInfo))
            {
                var ob = m.Object(ModelInfo, o, 0);
                if (Wardrobe.U64(At(ob, name)) is ulong nm && Wardrobe.U64(At(ob, F(0xdc3dfe39))) is ulong al && al != 0)
                {
                    if (!t.Aliases.TryGetValue((uint)al, out var v)) t.Aliases[(uint)al] = v = new();
                    if (!v.Contains((uint)nm)) v.Add((uint)nm);
                }
            }
            // the list record is the one whose 64-bit schema hash starts with 78262a67 (its low half is a generic 00000100)
            foreach (var h in m.PsoHashes.Where(x => x.Value >> 32 == OutfitList).Select(x => x.Key).OrderBy(x => x))
            foreach (var o in m.Objects(h))
            {
                var ob = m.Object(h, o, 0);
                if (Wardrobe.U64(At(ob, key)) is not ulong model) continue;
                var v = new List<(uint, uint, float)>();
                foreach (var it in Arr(At(ob, item)))
                    if (Wardrobe.U64(At(it, F(0xfc7eaa76))) is ulong id && Wardrobe.U64(At(it, F(0xfee182a6))) is ulong ty)
                        v.Add(((uint)id, (uint)ty, At(it, F(0x3cba3fe6)) is JsonValue sv && sv.TryGetValue<float>(out var s) ? s : 0f));
                if (v.Count > 0) lists[(uint)model] = v;
            }
        }

        var metas = ix.Entries.Where(e => e.Sub == "7a").ToList();
        var found = ForAll(metas, ctx, "ped model table: wardrobes", e =>
        {
            var v = new List<(bool Head, uint Id, long Off)>();
            if (Meta7a.Parse(pe.LoadMeta(e)) is not { } m) return v;
            var vars = m.Objects(Variation);
            foreach (var o in vars)
                if (m.ScalarsByHash(Variation, o).TryGetValue(IdField, out var idv) && Wardrobe.U64(idv) is ulong id)
                    v.Add((false, (uint)id, e.Off));
            if (vars.Count > 0)
                foreach (var o in m.Objects(Item))
                {
                    var p = m.Object(Item, o, 1);
                    foreach (var tg in Arr(At(p, F(TagsField))))
                    {
                        if (Wardrobe.U64(At(tg, key)) is not (0x4bfd27dd or 0x023e5a2f or 0x2cd31b46)) continue;
                        foreach (var x in Arr(At(tg, item))) if (Wardrobe.U64(x) is ulong h) v.Add((true, (uint)h, e.Off));
                    }
                }
            return v;
        });
        var byVar = new Dictionary<uint, List<long>>();
        foreach (var (head, id, off) in found.SelectMany(x => x))
        {
            if (head)
            {
                if (!t.Heads.TryGetValue(id, out var l)) t.Heads[id] = l = new();
                if (!l.Contains(off)) l.Add(off);
            }
            else
            {
                if (!byVar.TryGetValue(id, out var l)) byVar[id] = l = new();
                l.Add(off);
            }
        }
        foreach (var (model, outfits) in lists)
        {
            var n = new SortedDictionary<long, int>();
            foreach (var (v, _, _) in outfits)
                if (byVar.TryGetValue(v, out var offs))
                    foreach (var off in offs) n[off] = n.GetValueOrDefault(off) + 1;
            if (n.Count == 0) continue;
            // most variations; on a tie the lowest offset
            var best = n.OrderByDescending(x => x.Value).ThenBy(x => x.Key).First().Key;
            t.ByModel[model] = new PedModelRow((ulong)best, outfits);
        }
        return t;
    }

    /// <summary>The face each wardrobe preset puts on the heads it lists (tag <c>4bfd27dd</c>; the albedo and normal map of its "base" state).</summary>
    public static HeadSkins BuildHeadSkins(IndexContext ctx, ArchiveIndex ix)
    {
        using var pe = new PackEntries(ctx.ArchivePath(Packs));
        string key = F(NameHash.JoaatExact("Key")), item = F(NameHash.JoaatExact("Item"));
        static ulong Hex(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) && ulong.TryParse(s, System.Globalization.NumberStyles.HexNumber, null, out var h) ? h : 0;
        var found = ForAll(ix.Entries.Where(e => e.Sub == "7a").ToList(), ctx, "head faces", e =>
        {
            var v = new List<(uint Head, FaceSkin Skin)>();
            if (Meta7a.Parse(pe.LoadMeta(e)) is not { } m) return v;
            foreach (var o in m.Objects(Item))
            {
                var p = m.Object(Item, o, 3);
                var heads = Arr(At(p, F(TagsField))).Where(t => Wardrobe.U64(At(t, key)) is 0x4bfd27dd).SelectMany(t => Arr(At(t, item)))
                    .Select(x => Wardrobe.U64(x)).OfType<ulong>().Select(x => (uint)x).ToList();
                if (heads.Count == 0) continue;
                foreach (var s in Arr(At(p, F(0xebacf18c))))
                {
                    if (Wardrobe.U64(At(s, F(0x3eaddcd7))) is not 0x44e21c90) continue; // the "base" state
                    var t = At(s, F(0xe7cb9e1b));
                    var skin = new FaceSkin(Hex(At(t, F(0xead733fc))), Hex(At(t, F(0xd689b17f))));
                    if (skin.Albedo != 0) v.AddRange(heads.Select(h => (h, skin)));
                }
            }
            return v;
        });
        var names = new Dictionary<uint, string>();
        foreach (var e in ix.Entries) if (e.Name is { Length: > 0 } n) names[NameHash.Joaat(n)] = n;
        var r = new HeadSkins();
        foreach (var (h, s) in found.SelectMany(x => x)) r.Add(names, h, s);
        return r;
    }

    public static void SaveModels(Models t, string path) => WriteAtomic(path, fs =>
    {
        using var w = new Utf8JsonWriter(fs);
        w.WriteStartObject();
        w.WriteNumber("version", 4);
        w.WriteStartObject("by_model");
        foreach (var (k, r) in t.ByModel)
        {
            w.WriteStartObject(k.ToString());
            w.WriteNumber("resource", r.Resource);
            w.WriteStartArray("outfits");
            foreach (var (id, ty, sc) in r.Outfits)
            {
                w.WriteStartArray();
                w.WriteNumberValue(id);
                w.WriteNumberValue(ty);
                w.WriteNumberValue(sc);
                w.WriteEndArray();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        w.WriteEndObject();
        w.WriteStartObject("heads");
        foreach (var (k, l) in t.Heads)
        {
            w.WriteStartArray(k.ToString());
            foreach (var x in l) w.WriteNumberValue(x);
            w.WriteEndArray();
        }
        w.WriteEndObject();
        w.WriteStartObject("aliases");
        foreach (var (k, l) in t.Aliases)
        {
            w.WriteStartArray(k.ToString());
            foreach (var x in l) w.WriteNumberValue(x);
            w.WriteEndArray();
        }
        w.WriteEndObject();
        w.WriteEndObject();
    });

    // ---- texture_users.jsonl.gz --------------------------------------------------------------------

    sealed record Material(string Shader, (string Slot, ulong Hash)[] Slots)
    {
        public bool Equals(Material? o) => o is not null && Shader == o.Shader && Slots.AsSpan().SequenceEqual(o.Slots);
        public override int GetHashCode()
        {
            var h = new HashCode();
            h.Add(Shader);
            foreach (var s in Slots) h.Add(s);
            return h.ToHashCode();
        }
    }

    static readonly string[] ParamWords =
    {
        "diffusetex", "diffusetex2", "bumptex", "speculartex", "speculartex2", "diffusetexanimatedblend", "materialctexture", "extinctionlut",
        "materialid", "anisotex", "refractionbumptexture", "wrinkleocclusionmask", "translucencytex", "iridescencetex", "liquidextinctionlut", "emissivetex",
        "detailtex", "detailbumptex", "normaltex", "heighttex", "alphatex", "masktex", "wrinklemasktex",
    };
    static Dictionary<uint, string>? _params;

    static string ParamName(uint h)
    {
        var n = NamesIntegration.Dictionary?.Lookup(h, NameContext.Param);
        if (!string.IsNullOrEmpty(n)) return n;
        _params ??= ParamWords.GroupBy(NameHash.Joaat).ToDictionary(g => g.Key, g => g.First());
        return _params.TryGetValue(h, out var w) ? w : h.ToString("x8");
    }

    static string ShaderName(uint h)
    {
        var n = NamesIntegration.Dictionary?.Lookup(h, NameContext.Shader);
        return string.IsNullOrEmpty(n) ? h.ToString("x8") : n;
    }

    static bool IsShader(PedResource r, ulong p) =>
        r.SysOff(p) is int o && o + 8 <= r.Sys.Length && r.Sys[o + 4] == 'a' && r.Sys[o + 5] == 't' && r.Sys[o + 6] == 'e' && r.Sys[o + 7] == 'm';

    /// <summary>
    /// The materials of a drawable or fragment with textures. Its shaders are the longest run of system pointers to
    /// shader records (a record is tagged "atem" at +4; +0x00 shader hash, +0x10 pointer to one texture slot pointer
    /// per parameter, +0x20 pointer to the parameter table: byte 1 = count, then u32 parameter hash every 8 bytes from +8).
    /// A slot points (at +0x30) to a texture reference whose type at +0x10 is 6, with the texture's 64-bit hash at +8.
    /// </summary>
    static List<Material> Materials(PedResource r)
    {
        int bestAt = 0, best = 0;
        for (int o = 0; o + 8 <= r.Sys.Length;)
        {
            int n = 0;
            while (IsShader(r, r.U64(o + 8 * n))) n++;
            if (n > best) { best = n; bestAt = o; }
            o += 8 * Math.Max(n, 1);
        }
        var mats = new List<Material>();
        for (int k = 0; k < best; k++)
        {
            int s = r.SysOff(r.U64(bestAt + 8 * k))!.Value;
            if (r.SysOff(r.U64(s + 0x20)) is not int pt || pt + 1 >= r.Sys.Length) continue;
            int np = r.Sys[pt + 1];
            if (r.SysOff(r.U64(s + 0x10)) is not int ta) continue;
            var slots = new List<(string, ulong)>();
            for (int i = 0; i < np; i++)
            {
                if (r.SysOff(r.U64(ta + 8 * i)) is not int tx || r.SysOff(r.U64(tx + 0x30)) is not int tr || r.U32(tr + 0x10) != 6) continue;
                slots.Add((ParamName(r.U32(pt + 8 + 8 * i)), r.U64(tr + 8)));
            }
            if (slots.Count > 0) mats.Add(new Material(ShaderName(r.U32(s)), slots.ToArray()));
        }
        return mats;
    }

    /// <summary>
    /// Every drawable and fragment of packs.rpf with its textured materials. Written as a header line, one line per
    /// distinct material (<c>{"m": [shader, [[parameter, hash64], …]]}</c>) and one line per model
    /// (<c>{"id", "name", "mats": [material index, …]}</c>).
    /// </summary>
    public static (int Models, int Materials) BuildTextureUsers(IndexContext ctx, ArchiveIndex ix, string path)
    {
        using var pe = new PackEntries(ctx.ArchivePath(Packs));
        var models = ix.Entries.Where(e => e.Kind == EntryKind.RageObj && e.RType is "dr" or "ft").ToList();
        var found = ForAll(models, ctx, "texture users", e => Materials(pe.LoadSys(e)));
        var ids = new Dictionary<Material, int>();
        var mats = new List<Material>();
        var rows = new List<(IndexEntry E, List<int> Mats)>();
        for (int i = 0; i < models.Count; i++)
        {
            if (found[i].Count == 0) continue;
            var row = new List<int>();
            foreach (var m in found[i])
            {
                if (!ids.TryGetValue(m, out var k)) { ids[m] = k = mats.Count; mats.Add(m); }
                row.Add(k);
            }
            rows.Add((models[i], row));
        }
        WriteAtomic(path, fs =>
        {
            using var gz = new GZipStream(fs, CompressionLevel.Optimal);
            using var sw = new StreamWriter(gz, new UTF8Encoding(false)) { NewLine = "\n" };
            sw.WriteLine(JsonSerializer.Serialize(new { materials = mats.Count, models = rows.Count, texture_users = 1 }));
            foreach (var m in mats)
                sw.WriteLine(new JsonObject { ["m"] = new JsonArray(m.Shader, new JsonArray(m.Slots.Select(s => (JsonNode)new JsonArray(s.Slot, s.Hash.ToString("x16"))).ToArray())) }.ToJsonString());
            foreach (var (e, row) in rows)
                sw.WriteLine(new JsonObject { ["id"] = $"{Packs}@{e.Off:x}", ["mats"] = new JsonArray(row.Select(x => (JsonNode)x).ToArray()), ["name"] = e.Name ?? "" }.ToJsonString());
        });
        return (rows.Count, mats.Count);
    }

    // ---- asset_drawables.json ----------------------------------------------------------------------

    /// <summary>
    /// GUID -> drawables, over every wardrobe resource: an item names its drawable by asset GUID only, and that
    /// drawable is found through the item's textures. Where one wardrobe's item resolves, another's with the same
    /// GUID can borrow the answer. Each item counts once per resource.
    /// </summary>
    public static AssetDrawables BuildAssetDrawables(IndexContext ctx, ArchiveIndex ix, TexUsers tu)
    {
        using var pe = new PackEntries(ctx.ArchivePath(Packs));
        var pre = Wardrobe.Prefixes(ix.Entries.Where(e => e.Kind == EntryKind.RageObj && e.Name is not null).Select(e => e.Name));
        var names = ix.Entries.Where(e => e.RType == "dr" && e.Name is not null).Select(e => e.Name.ToLowerInvariant()).ToHashSet();
        bool Exists(string n) => names.Contains(n);
        var metas = ix.Entries.Where(e => e.Sub == "7a").ToList();
        var found = ForAll(metas, ctx, "asset drawables", e =>
        {
            var v = new List<(string Guid, string Drawable)>();
            if (Meta7a.Parse(pe.LoadMeta(e)) is not { } m || m.Objects(Variation).Count == 0) return v;
            var seen = new HashSet<string>();
            foreach (var va in Wardrobe.Variations(m, pre, tu, Packs))
                foreach (var p in va.Parts)
                {
                    if (p.Guid is null || !seen.Add(p.Item)) continue;
                    if (PedLook.Choose(p, null, Exists) is { } c) v.Add((p.Guid, c.Name));
                }
            return v;
        });
        var a = new AssetDrawables();
        foreach (var (g, d) in found.SelectMany(x => x))
        {
            if (!a.ByGuid.TryGetValue(g, out var l)) a.ByGuid[g] = l = new();
            int i = l.FindIndex(x => x.Name == d);
            if (i >= 0) l[i] = (d, l[i].Count + 1);
            else l.Add((d, 1));
        }
        return a;
    }

    public static void SaveAssetDrawables(AssetDrawables a, string path) => WriteAtomic(path, fs =>
    {
        using var w = new Utf8JsonWriter(fs);
        w.WriteStartObject();
        w.WriteNumber("version", 1);
        w.WriteStartObject("by_guid");
        foreach (var (g, l) in a.ByGuid.OrderBy(x => x.Key, StringComparer.Ordinal))
        {
            w.WriteStartArray(g);
            foreach (var (n, c) in l)
            {
                w.WriteStartArray();
                w.WriteStringValue(n);
                w.WriteNumberValue(c);
                w.WriteEndArray();
            }
            w.WriteEndArray();
        }
        w.WriteEndObject();
        w.WriteEndObject();
    });
}

public sealed class PedModelsStep : IIndexStep
{
    public string Name => "ped model table";
    public string Output => "ped_models.json";
    public IReadOnlyList<string> Archives => new[] { PedTables.Packs };

    public void Build(IndexContext ctx)
    {
        var ix = ctx.Index(PedTables.Packs) ?? throw new FileNotFoundException("packs.rpf is not indexed");
        var t = PedTables.BuildModels(ctx, ix);
        if (t.ByModel.Count == 0) throw new InvalidDataException("no outfit lists found in packs.rpf");
        PedTables.SaveModels(t, ctx.OutputPath(Output));
    }
}

public sealed class TextureUsersStep : IIndexStep
{
    public string Name => "texture users";
    public string Output => "texture_users.jsonl.gz";
    public IReadOnlyList<string> Archives => new[] { PedTables.Packs };

    public void Build(IndexContext ctx)
    {
        var ix = ctx.Index(PedTables.Packs) ?? throw new FileNotFoundException("packs.rpf is not indexed");
        var (models, _) = PedTables.BuildTextureUsers(ctx, ix, ctx.OutputPath(Output));
        if (models == 0) throw new InvalidDataException("no textured drawable found in packs.rpf");
    }
}

public sealed class AssetDrawablesStep : IIndexStep
{
    public string Name => "wardrobe asset drawables";
    public string Output => "asset_drawables.json";
    public IReadOnlyList<string> Archives => new[] { PedTables.Packs };

    public void Build(IndexContext ctx)
    {
        var ix = ctx.Index(PedTables.Packs) ?? throw new FileNotFoundException("packs.rpf is not indexed");
        var tuPath = ctx.OutputPath("texture_users.jsonl.gz");
        if (!File.Exists(tuPath)) throw new FileNotFoundException("texture_users.jsonl.gz is needed first");
        var a = PedTables.BuildAssetDrawables(ctx, ix, TexUsers.Load(tuPath));
        if (a.ByGuid.Count == 0) throw new InvalidDataException("no wardrobe item of packs.rpf resolved to a drawable");
        PedTables.SaveAssetDrawables(a, ctx.OutputPath(Output));
    }
}
