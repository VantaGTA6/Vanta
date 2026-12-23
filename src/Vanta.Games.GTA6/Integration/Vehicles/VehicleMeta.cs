#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.Integration.Ped;

namespace Vanta.Games.GTA6.Integration.Vehicles;

// ---- Records of the vehicle tables (all names are 32-bit joaat hashes unless said otherwise) -------------------------

/// <summary>Model info: the game's own name of a vehicle and the name its configurations and drawable use.</summary>
public sealed record VehModelInfo(uint GameName, uint HandlingId, uint MakeName, int Type, int Res);

/// <summary>A fixed configuration: the parts a spawned vehicle is built from and its body colour (ARGB, red in byte 2).</summary>
public sealed record VehConfig(uint Name, uint Owner, uint Display, uint Colour, uint[] Parts, int Res);

public sealed record VehOption(uint Part, float Probability);
public sealed record VehSlot(uint Slot, VehOption[] Options);

/// <summary>A variation set (also a livery "brand"): parents, slots of weighted parts, a paint list, its part-set id.</summary>
public sealed record VehVariation(uint Name, uint Owner, uint[] Parents, VehSlot[] Slots, uint[] Paints, ulong PartSet, int Res);

/// <summary>A part (mod): slot, the model elements it fits and its modifier list.</summary>
public sealed record VehMod(uint Name, uint Slot, uint[] Elements, uint[] Modifiers, int Res);

/// <summary>A model placed by a part: the bone it hangs on (joaat), the stock bones it replaces, its model (asset id or joaat).</summary>
public sealed record VehElement(uint Name, uint Bone, uint[] Hides, ulong ModelAsset, uint ModelJoaat, int Res);

public sealed record VehSwitchOption(uint Key, uint Element, uint Also);
public sealed record VehSwitch(uint Name, uint Part, uint Default, VehSwitchOption[] Options, int Res);

/// <summary>Wheel fit: rim/tyre ratio, and for spacers / wide bodies an offset, spacing and width per axle (0 front, 2 rear, 3 both).</summary>
public sealed record VehWheelFit(uint Name, float Width, float Offset, float Spacing, uint Axles, bool Relative, float RimRatio);

/// <summary>Part set: per vertex part id (0-255) a colour record, a coat record and a surface record.</summary>
public sealed record VehPartSet(string Name, uint[] Colours, uint[] Coats, uint[] Surfaces);

/// <summary>Colour record: own colour (red in the low byte; 0 = read the palette), palette slice (page) and row.</summary>
public sealed record VehColour(uint Name, uint Rgb, int Page, int Row);
public sealed record VehSurface(uint Name, uint Rough);
public sealed record VehRough(uint Name, float RoughLow, float RoughHigh, float MetalLow, float MetalHigh);
public sealed record VehCoat(uint Name, bool ClearCoat, float ClearCoatIntensity, float ClearCoatRoughness, bool Flakes, float BaseRoughness);
public sealed record VehGroupDef(uint Group, byte[] Ids);
public sealed record VehBind(uint Group, uint Channel, int Priority, bool Colour, bool Surface, bool Coat);
public sealed record VehAssign(uint Channel, uint Colour, uint Surface, uint Coat);
public sealed record VehPaintType(uint Channel, uint Coat);
public sealed record VehNamedColour(uint Name, uint Rgb);

public sealed record VehLampStep(float Offset, int Track);
public sealed record VehLamp(uint Bone, VehLampStep[] Steps);
/// <summary>Light pattern: lamps (bones) with steps sampling a waveform atlas (texture id), at a speed.</summary>
public sealed record VehPattern(uint Name, uint Slot, ulong Clock, float Speed, VehLamp[] Lamps);
public sealed record VehLightLink(uint Name, uint[] Patterns, uint[] LampSets);
public sealed record VehLampSet(uint Name, uint[] Bones);

public sealed record VehPlate(uint Name, ulong BgAlbedo, ulong BgNormal, ulong FontSdf, ulong FontNormal, uint Layout, uint Format,
    int DigitStart, int LetterStart, int GlyphCount, int AtlasRows, int BlankGlyph);
public sealed record VehPlateLayout(uint Name, float[] Box, int Cols, int Rows, uint Fg, uint Outline, bool OutlineOn, float[] Thresholds);
public sealed record VehPlateFormat(uint Name, int[] Ranges);
public sealed record VehWindowTint(uint Name, uint Argb);

public sealed record VehStickerEntry(uint Name, uint Sticker, uint Layout, uint Group);
public sealed record VehSticker(uint Name, ulong Texture, ulong Normal, uint[] Colours, bool Mask, int Layer, float GlassAlpha);
public sealed record VehStickerLayout(uint Group, uint Name, int[] Zones, float X, float Y, float ScaleX, float ScaleY, float Rotation, int UvSet);

/// <summary>
/// Every vehicle table the viewer needs, read from the self-describing (0x7a) metadata resources of packs.rpf and
/// data.rpf, and the sticker layouts of data.rpf's PSO files. First record of a name wins (packs.rpf is read first).
/// <see cref="Res"/> fields index <see cref="Resources"/> (archive@offset), used to find a vehicle's own pack.
/// </summary>
public sealed class VehicleMetaTables
{
    public const int CurrentVersion = 3;
    public int Version { get; set; } = CurrentVersion;
    public string Stamp { get; set; } = "";
    public List<string> Resources { get; set; } = new();

    public Dictionary<uint, VehModelInfo> ModelInfos { get; set; } = new();
    public List<VehConfig> Configs { get; set; } = new();
    public List<VehVariation> Variations { get; set; } = new();
    public Dictionary<uint, List<VehMod>> Mods { get; set; } = new();
    public Dictionary<uint, VehElement> Elements { get; set; } = new();
    public Dictionary<uint, VehSwitch> Switches { get; set; } = new();
    public Dictionary<uint, uint> KeyMods { get; set; } = new();
    public Dictionary<uint, VehWheelFit> WheelFits { get; set; } = new();
    public Dictionary<string, VehPartSet> PartSets { get; set; } = new();

    public Dictionary<uint, VehColour> Colours { get; set; } = new();
    public Dictionary<uint, VehSurface> Surfaces { get; set; } = new();
    public Dictionary<uint, VehRough> Roughs { get; set; } = new();
    public Dictionary<uint, VehCoat> Coats { get; set; } = new();
    public Dictionary<uint, byte[]> Groups { get; set; } = new();
    public Dictionary<uint, VehGroupDef> GroupDefs { get; set; } = new();
    public Dictionary<uint, VehBind> Binds { get; set; } = new();
    public Dictionary<uint, VehAssign> Assigns { get; set; } = new();
    public Dictionary<uint, VehPaintType> PaintTypes { get; set; } = new();
    public Dictionary<uint, uint[]> OptionLists { get; set; } = new();
    public Dictionary<uint, uint> PartRefs { get; set; } = new();
    public List<VehNamedColour> NamedColours { get; set; } = new();

    public Dictionary<uint, VehPattern> Patterns { get; set; } = new();
    public Dictionary<uint, VehLightLink> LightLinks { get; set; } = new();
    public Dictionary<uint, VehLampSet> LampSets { get; set; } = new();

    public Dictionary<uint, VehPlate> Plates { get; set; } = new();
    public Dictionary<uint, VehPlateLayout> PlateLayouts { get; set; } = new();
    public Dictionary<uint, VehPlateFormat> PlateFormats { get; set; } = new();
    public Dictionary<uint, uint> PlatePresets { get; set; } = new();
    public Dictionary<uint, VehWindowTint> WindowTints { get; set; } = new();

    public Dictionary<uint, VehStickerEntry> StickerEntries { get; set; } = new();
    public Dictionary<uint, VehSticker> Stickers { get; set; } = new();
    public List<VehStickerLayout> StickerLayouts { get; set; } = new();
}

/// <summary>Reads <see cref="VehicleMetaTables"/> from the game archives and caches them as gzip JSON.</summary>
public static class VehicleMeta
{
    // struct ids
    const uint ModelInfo = 0xe59aa857, Config = 0x51019114, Variation = 0xfc1c7000, Mod = 0x0caef606, Element = 0x77f2b89e,
        Switch = 0x6191ddc2, KeyMod = 0xb21fa2e2, WheelFit = 0x9a172293, PartSet = 0xf14244fd, ColourRec = 0xf1379639,
        SurfaceRec = 0x9e4de959, RoughRec = 0x307f162c, CoatRec = 0x2b84f07e, GroupRec = 0x000639e9, GroupDefRec = 0x6225734f,
        BindRec = 0x501ff112, AssignRec = 0xb94308f5, PaintTypeRec = 0x1f6c6730, OptionRec = 0xf5e9d7df, PartRefRec = 0x51aab7c1,
        NamedColourRec = 0x4ce375e6, PatternRec = 0x0f93517e, LinkRec = 0xda592d57, LampSetRec = 0x865400aa, PlateRec = 0xaf8b78f0,
        PlateLayoutRec = 0x47cb0e95, PlateFormatRec = 0x085e175b, PlatePresetRec = 0x27118382, TintRec = 0xef71c095,
        StickerEntryRec = 0x86cdf3df, StickerRec = 0xed9cf5df, LayoutGroup = 0xb0dd20cb;

    static readonly uint[] Wanted =
    {
        ModelInfo, Config, Variation, Mod, Element, Switch, KeyMod, WheelFit, PartSet, ColourRec, SurfaceRec, RoughRec, CoatRec,
        GroupRec, GroupDefRec, BindRec, AssignRec, PaintTypeRec, OptionRec, PartRefRec, NamedColourRec, PatternRec, LinkRec,
        LampSetRec, PlateRec, PlateLayoutRec, PlateFormatRec, PlatePresetRec, TintRec, StickerEntryRec, StickerRec,
    };

    const uint Name = 0xe6e17f14;

    /// <summary>A 0x7a or PSO resource of an archive: offset and number of compressed streams.</summary>
    public sealed record Source(string Archive, long Offset, int Streams, bool Pso, long[][]? PsoStreams = null);

    /// <summary>The metadata resources listed in an archive index (entries with kind/sub/off/streams).</summary>
    public static List<Source> SourcesFromIndex(string indexJson, string archive)
    {
        var list = new List<Source>();
        if (!File.Exists(indexJson)) return list;
        using var doc = JsonDocument.Parse(File.ReadAllBytes(indexJson));
        foreach (var e in doc.RootElement.GetProperty("entries").EnumerateArray())
        {
            string kind = e.TryGetProperty("kind", out var k) ? k.GetString() ?? "" : "";
            string sub = e.TryGetProperty("sub", out var s) ? s.GetString() ?? "" : "";
            bool meta = kind == "resource" && sub == "7a", pso = kind == "pso";
            if (!meta && !pso) continue;
            bool has = e.TryGetProperty("streams", out var st) && st.ValueKind == JsonValueKind.Array;
            int streams = has ? st.GetArrayLength() : 1;
            var raw = pso && has ? st.EnumerateArray().Select(x => new[] { x[0].GetInt64(), x[1].GetInt64(), x[2].GetInt64() }).ToArray() : null;
            if (pso && raw == null) continue;
            list.Add(new Source(archive, e.GetProperty("off").GetInt64(), Math.Max(1, streams), pso, raw));
        }
        return list;
    }

    static string CachePath() => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vanta", "GTA6", "cache", "vehicle_meta.json.gz");

    static string StampOf(string gameDir) => string.Join(";", new[] { "packs.rpf", "data.rpf" }.Select(a =>
    {
        var f = new FileInfo(Path.Combine(gameDir, a));
        return f.Exists ? $"{a}:{f.Length}:{f.LastWriteTimeUtc.Ticks}" : a + ":-";
    }));

    static readonly JsonSerializerOptions JsonOpts = new() { IncludeFields = false };

    /// <summary>The tables: from the cache when it matches the archives, else read (about half a minute) and cached.</summary>
    public static VehicleMetaTables Load(string gameDir, string indexDir, Action<string>? progress = null, string? cacheFile = null)
    {
        cacheFile ??= CachePath();
        string stamp = StampOf(gameDir);
        try
        {
            if (File.Exists(cacheFile))
            {
                using var fs = File.OpenRead(cacheFile);
                using var gz = new GZipStream(fs, CompressionMode.Decompress);
                var t = JsonSerializer.Deserialize<VehicleMetaTables>(gz, JsonOpts);
                if (t != null && t.Version == VehicleMetaTables.CurrentVersion && t.Stamp == stamp) return t;
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or InvalidDataException or UnauthorizedAccessException) { }
        progress?.Invoke("Reading the vehicle tables of packs.rpf and data.rpf (first time only)...");
        var sources = SourcesFromIndex(Path.Combine(indexDir, "packs.json"), "packs.rpf")
            .Concat(SourcesFromIndex(Path.Combine(indexDir, "data.json"), "data.rpf")).ToList();
        var tables = Read(gameDir, sources);
        tables.Stamp = stamp;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(cacheFile)!);
            string tmp = cacheFile + ".tmp";
            using (var fs = File.Create(tmp))
            using (var gz = new GZipStream(fs, CompressionLevel.Fastest))
                JsonSerializer.Serialize(gz, tables, JsonOpts);
            File.Move(tmp, cacheFile, true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return tables;
    }

    /// <summary>Read the tables from explicit metadata resources (packs.rpf ones first).</summary>
    public static VehicleMetaTables Read(string gameDir, IEnumerable<Source> sources)
    {
        var t = new VehicleMetaTables();
        foreach (var src in sources)
        {
            Meta7a? m;
            try
            {
                string path = Path.Combine(gameDir, src.Archive);
                if (src.Pso)
                {
                    var bytes = ReadStreams(path, src.PsoStreams!);
                    m = bytes != null && Meta7a.IsPso(bytes) ? Meta7a.ParsePso(bytes) : null;
                    if (m == null || !m.Structs.ContainsKey(LayoutGroup)) continue;
                }
                else m = Meta7a.Parse(PedResource.Load(path, src.Offset, maxStreams: src.Streams, sysOnly: true));
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or IndexOutOfRangeException) { continue; }
            if (m == null) continue;
            int res = t.Resources.Count;
            t.Resources.Add($"{src.Archive}@{src.Offset:x}");
            if (src.Pso) { ReadLayouts(m, t); continue; }
            if (!Wanted.Any(m.Structs.ContainsKey)) continue;
            ReadMeta(m, res, t);
        }
        return t;
    }

    /// <summary>A file stored as streams of [offset, compressed size, size] (raw when both sizes match, else zlib).</summary>
    static byte[]? ReadStreams(string path, long[][] streams)
    {
        using var fs = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var buf = new MemoryStream();
        foreach (var st in streams)
        {
            if (st[1] <= 0 || st[1] > 64 << 20) return null;
            var comp = new byte[st[1]];
            fs.Position = st[0];
            fs.ReadExactly(comp);
            if (st[1] == st[2]) { buf.Write(comp); continue; }
            using var zs = new ZLibStream(new MemoryStream(comp), CompressionMode.Decompress);
            zs.CopyTo(buf);
        }
        return buf.ToArray();
    }

    // ---- JSON helpers (records as Meta7a.Object writes them; members found by hash) ----------------------------------

    static JsonNode? G(JsonObject? o, uint h) => o?[Meta7a.FieldName(h)];
    static JsonNode? G(JsonObject? o, string field) => G(o, NameHash.Joaat(field));

    internal static ulong U64(JsonNode? n)
    {
        if (n is JsonValue v && v.TryGetValue<string>(out var s))
        {
            s = s.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? s[2..] : s;
            return ulong.TryParse(s, System.Globalization.NumberStyles.HexNumber, null, out var x) ? x : 0;
        }
        if (n is JsonObject e && e["u32"] is JsonArray a && a.Count > 0) return U64(a[0]);
        if (n is JsonValue) { if (Wardrobe.U64(n) is ulong u) return u; if (n.GetValue<object>() is int i) return unchecked((ulong)(long)i); }
        return 0;
    }

    static uint U32(JsonNode? n) => (uint)U64(n);
    static int I32(JsonNode? n, int def = 0)
    {
        if (n is not JsonValue v) return def;
        return v.GetValue<object>() switch
        {
            int i => i, uint u => unchecked((int)u), short s => s, ushort us => us, sbyte sb => sb, byte b => b, long l => (int)l,
            float f => (int)f, _ => def,
        };
    }
    static float F(JsonNode? n, float def = 0)
    {
        if (n is not JsonValue v) return def;
        return v.GetValue<object>() switch { float f => f, double d => (float)d, int i => i, uint u => u, short s => s, byte b => b, _ => def };
    }
    static bool B(JsonNode? n) => n is JsonValue v && v.TryGetValue<bool>(out var b) ? b : U64(n) != 0;
    static uint[] U32s(JsonNode? n) => n is JsonArray a ? a.Select(x => U32(x)).ToArray() : Array.Empty<uint>();
    static uint LowHalf(JsonNode? n) => (uint)(U64(n) & 0xffffffff);
    static byte[] Bytes(JsonNode? n) => n is JsonArray a ? a.Select(x => (byte)U64(x)).ToArray() : Array.Empty<byte>();

    static IEnumerable<(int Off, JsonObject Obj)> All(Meta7a m, uint h, int depth = 0)
    {
        if (!m.Structs.ContainsKey(h)) yield break;
        foreach (int o in m.Objects(h))
            if (m.Object(h, o, depth) is { } obj) yield return (o, obj);
    }

    static void ReadMeta(Meta7a m, int res, VehicleMetaTables t)
    {
        foreach (var (_, o) in All(m, ModelInfo))
        {
            uint game = U32(G(o, 0x120e5836));
            if (game != 0) t.ModelInfos.TryAdd(game, new VehModelInfo(game, U32(G(o, 0xec41bd9c)), U32(G(o, 0x3db8df3e)), I32(G(o, "type"), -1), res));
        }
        foreach (var (_, o) in All(m, Config))
            t.Configs.Add(new VehConfig(U32(G(o, Name)), U32(G(o, 0xfb1f80ff)), U32(G(o, 0x73b59518)), U32(G(o, 0x5bdc13e3)), U32s(G(o, 0xe89b8540)), res));
        foreach (var (_, o) in All(m, Variation, 0))
        {
            var slots = (G(o, "slots") as JsonArray ?? new JsonArray()).OfType<JsonObject>().Select(s => new VehSlot(U32(G(s, "slot")),
                (G(s, "options") as JsonArray ?? new JsonArray()).OfType<JsonObject>()
                    .Select(x => new VehOption(U32(G(x, 0x8e6612bf)), F(G(x, "probability"), 100))).ToArray())).ToArray();
            ulong set = 0;
            foreach (var (_, v) in o) if (v is JsonValue jv && jv.TryGetValue<string>(out var s) && s.Length == 16 && U64(v) is ulong x && x != 0) { set = x; break; }
            t.Variations.Add(new VehVariation(U32(G(o, Name)), U32(G(o, 0xfb1f80ff)), U32s(G(o, 0x03ae1cb0)), slots, U32s(G(o, 0x8c866829)), set, res));
        }
        foreach (var (_, o) in All(m, Mod))
        {
            var r = new VehMod(U32(G(o, Name)), U32(G(o, 0x37a6f9ef)), U32s(G(o, 0x7e5d1612)), U32s(G(o, 0x61e1e572)), res);
            if (!t.Mods.TryGetValue(r.Name, out var l)) t.Mods[r.Name] = l = new List<VehMod>();
            if (l.Count < 4 && !l.Any(x => x.Res == res)) l.Add(r);
        }
        foreach (var (_, o) in All(m, Element))
        {
            var asset = G(o, 0x8605bf0e);
            bool hexAsset = asset is JsonValue av && av.TryGetValue<string>(out _);
            var hides = G(o, 0x2b490ab7) is JsonArray ha ? ha.Select(LowHalf).ToArray() : Array.Empty<uint>();
            var r = new VehElement(U32(G(o, Name)), LowHalf(G(o, 0x079baba7)), hides, hexAsset ? U64(asset) : 0, hexAsset ? 0 : U32(asset), res);
            t.Elements.TryAdd(r.Name, r);
        }
        foreach (var (_, o) in All(m, Switch))
        {
            var opts = (G(o, 0x99773916) as JsonArray ?? new JsonArray()).OfType<JsonObject>()
                .Select(x => new VehSwitchOption(U32(G(x, 0x3ffe5fbc)), U32(G(x, 0x58994e97)), U32(G(x, 0x295c3278)))).ToArray();
            var r = new VehSwitch(U32(G(o, Name)), U32(G(o, 0xf6f1b5b2)), U32(G(o, 0x89f7b2c6)), opts, res);
            t.Switches.TryAdd(r.Name, r);
        }
        foreach (var (_, o) in All(m, KeyMod)) t.KeyMods.TryAdd(U32(G(o, Name)), U32(G(o, 0xc3afd061)));
        foreach (var (_, o) in All(m, WheelFit))
        {
            var r = new VehWheelFit(U32(G(o, Name)), F(G(o, "width")), F(G(o, 0x534c819f)), F(G(o, "spacing")),
                (uint)(U64(G(o, 0xba434b0e)) >> 32), B(G(o, 0x0341ff8f)), F(G(o, 0x3d37e0df)));
            t.WheelFits.TryAdd(r.Name, r);
        }
        foreach (var (_, o) in All(m, PartSet, 0))
        {
            string name = (U64(G(o, Name))).ToString("x16");
            var cols = (G(o, 0x78476477) as JsonArray)?.FirstOrDefault() as JsonObject;
            var surf = (G(o, 0x9ac2b332) as JsonArray)?.FirstOrDefault() as JsonObject;
            if (G(cols, 0x2efff0ae) is not JsonArray ce || G(surf, 0x4e3e21e7) is not JsonArray se || ce.Count != 256 || se.Count != 256) continue;
            t.PartSets.TryAdd(name, new VehPartSet(name,
                ce.Select(e => U32(G(e as JsonObject, 0x4f9f7603))).ToArray(),
                ce.Select(e => U32(G(e as JsonObject, 0x96479496))).ToArray(),
                se.Select(e => U32(G(e as JsonObject, 0x8576d517))).ToArray()));
        }
        foreach (var (_, o) in All(m, ColourRec))
            t.Colours.TryAdd(U32(G(o, Name)), new VehColour(U32(G(o, Name)), U32(G(o, 0x5bdc13e3)), I32(G(o, 0xadb52ec3), -1), I32(G(o, 0xc8313558), -1)));
        foreach (var (_, o) in All(m, SurfaceRec)) t.Surfaces.TryAdd(U32(G(o, Name)), new VehSurface(U32(G(o, Name)), U32(G(o, 0x2cc72f7c))));
        foreach (var (_, o) in All(m, RoughRec))
            t.Roughs.TryAdd(U32(G(o, Name)), new VehRough(U32(G(o, Name)), F(G(o, 0xe4be3b70), .5f), F(G(o, 0x26e5d460), .5f), F(G(o, 0xf763652d)), F(G(o, 0x09dd33c1))));
        foreach (var (_, o) in All(m, CoatRec))
            t.Coats.TryAdd(U32(G(o, Name)), new VehCoat(U32(G(o, Name)), B(G(o, 0xf6d2a18e)), F(G(o, 0xf0310a8b)), F(G(o, 0xc5cb49ba)), B(G(o, 0xe57c6a65)), F(G(o, 0xc92019cc), .5f)));
        if (m.Structs.ContainsKey(GroupRec))
            foreach (int off in m.Objects(GroupRec))
            {
                var o = m.Object(GroupRec, off, 0);
                uint n = U32(G(o, Name));
                if (n != 0 && !t.Groups.ContainsKey(n) && m.RawBytes(GroupRec, off, 0x3acbce85) is { } ids) t.Groups[n] = ids;
            }
        foreach (var (_, o) in All(m, GroupDefRec))
            t.GroupDefs.TryAdd(U32(G(o, Name)), new VehGroupDef(U32(G(o, 0x662d9b79)), Bytes(G(o, 0xe9bf9f2d))));
        foreach (var (_, o) in All(m, BindRec))
            t.Binds.TryAdd(U32(G(o, Name)), new VehBind(U32(G(o, 0x662d9b79)), U32(G(o, 0x178cc382)), I32(G(o, 0x1470edc0)),
                B(G(o, 0xc8d27281)), B(G(o, 0x7a84e7bf)), B(G(o, 0xdb4bdec4))));
        foreach (var (_, o) in All(m, AssignRec))
            t.Assigns.TryAdd(U32(G(o, Name)), new VehAssign(U32(G(o, 0xca2065a9)), U32(G(o, 0x2c89a8d2)), U32(G(o, 0x7a84e7bf)), U32(G(o, 0xa8167b82))));
        foreach (var (_, o) in All(m, PaintTypeRec))
            t.PaintTypes.TryAdd(U32(G(o, Name)), new VehPaintType(U32(G(o, 0xca2065a9)), U32(G(o, 0xdb4bdec4))));
        foreach (var (_, o) in All(m, OptionRec)) t.OptionLists.TryAdd(U32(G(o, Name)), U32s(G(o, 0xbf340aab)));
        foreach (var (_, o) in All(m, PartRefRec))
        {
            var ty = G(o, 0x3165b05d);
            uint kind = ty is JsonObject to ? U32(to["tag"]) : U32(ty);
            if (kind == 5) t.PartRefs.TryAdd(U32(G(o, Name)), U32(G(o, 0x5eb5e655)));
        }
        foreach (var (_, o) in All(m, NamedColourRec))
        {
            uint n = U32(G(o, Name));
            if (!t.NamedColours.Any(c => c.Name == n)) t.NamedColours.Add(new VehNamedColour(n, U32(G(o, 0x5bdc13e3))));
        }

        foreach (var (_, o) in All(m, PatternRec, 0))
        {
            var lamps = (G(o, 0xd3d4919b) as JsonArray ?? new JsonArray()).OfType<JsonObject>().Select(l => new VehLamp(U32(G(l, 0x395039a9)),
                (G(l, 0xa478703e) as JsonArray ?? new JsonArray()).OfType<JsonObject>()
                    .Select(s => new VehLampStep(F(G(s, 0xa13c79ef)), I32(G(s, 0x5b92fa4b) ?? G(s, 0xfc46055f)))).ToArray())).ToArray();
            var r = new VehPattern(U32(G(o, Name)), U32(G(o, 0x37a6f9ef)), U64(G(o, 0x1b953013)), F(G(o, 0x699dd4d9), 1), lamps);
            t.Patterns.TryAdd(r.Name, r);
        }
        foreach (var (_, o) in All(m, LinkRec))
            t.LightLinks.TryAdd(U32(G(o, Name)), new VehLightLink(U32(G(o, Name)), U32s(G(o, 0x1ff6a884)), U32s(G(o, 0xdd466dfe))));
        foreach (var (_, o) in All(m, LampSetRec, 0))
            t.LampSets.TryAdd(U32(G(o, Name)), new VehLampSet(U32(G(o, Name)),
                (G(o, 0x804fdca7) as JsonArray ?? new JsonArray()).OfType<JsonObject>().Select(l => LowHalf(G(l, 0x079baba7))).ToArray()));

        foreach (var (_, o) in All(m, PlateRec, 0))
        {
            var font = (G(o, 0x2b002c56) as JsonArray)?.FirstOrDefault() as JsonObject;
            var bg = G(o, 0x48d0ceca) as JsonObject;
            var r = new VehPlate(U32(G(o, Name)), U64(G(bg, 0x5d97c6ec)), U64(G(bg, 0xaa94cf1f)), U64(G(font, 0x5d97c6ec)), U64(G(font, 0xaa94cf1f)),
                U32(G(font, 0x8ed43d97)), U32(G(font, 0xacb5f505)), I32(G(o, 0xff7488b5)), Math.Max(10, I32(G(o, 0x3e9dae19), 10)),
                Math.Max(36, I32(G(o, 0xaefc30ed), 36)), Math.Clamp(I32(G(o, 0xd5eb6c2a), 4), 1, 8), Math.Clamp(I32(G(o, 0x4e5a41f5), 63), 36, 63));
            if (r.BgAlbedo != 0) t.Plates.TryAdd(r.Name, r);
        }
        if (m.Structs.ContainsKey(PlateLayoutRec))
            foreach (int off in m.Objects(PlateLayoutRec))
            {
                var o = m.Object(PlateLayoutRec, off, 0);
                var box = (G(o, 0x3c152d7a) as JsonArray)?.Select(x => F(x)).ToArray() is { Length: 4 } b ? b : new[] { 0.073f, 0.288f, 0.927f, 0.696f };
                var (cols, rows) = RawPair(m, PlateLayoutRec, off, 0x4a624f27, (8, 1));
                var th = RawFloats(m, PlateLayoutRec, off, 0x4a655433) ?? new[] { 0.48f, 0.51f };
                t.PlateLayouts.TryAdd(U32(G(o, Name)), new VehPlateLayout(U32(G(o, Name)), box, Math.Clamp(cols, 1, 16), Math.Clamp(rows, 1, 4),
                    U32(G(o, 0x65c55be6)), U32(G(o, 0x8e393a79)), B(G(o, 0xd72eb171)), th));
            }
        foreach (var (_, o) in All(m, PlateFormatRec, 0))
        {
            var ranges = (G(o, 0x3e815469) as JsonArray ?? new JsonArray()).OfType<JsonArray>()
                .SelectMany(a => new[] { I32(a.ElementAtOrDefault(0)), Math.Max(I32(a.ElementAtOrDefault(0)), I32(a.ElementAtOrDefault(1))) }).ToArray();
            t.PlateFormats.TryAdd(U32(G(o, Name)), new VehPlateFormat(U32(G(o, Name)), ranges));
        }
        foreach (var (_, o) in All(m, PlatePresetRec)) t.PlatePresets.TryAdd(U32(G(o, Name)), U32(G(o, 0xa89914e5)));
        foreach (var (_, o) in All(m, TintRec)) t.WindowTints.TryAdd(U32(G(o, Name)), new VehWindowTint(U32(G(o, Name)), U32(G(o, 0x5bdc13e3))));

        foreach (var (_, o) in All(m, StickerEntryRec))
            t.StickerEntries.TryAdd(U32(G(o, Name)), new VehStickerEntry(U32(G(o, Name)), U32(G(o, "sticker")), U32(G(o, "layout")), U32(G(o, 0xb13f2c2f))));
        foreach (var (_, o) in All(m, StickerRec))
            t.Stickers.TryAdd(U32(G(o, Name)), new VehSticker(U32(G(o, Name)), U64(G(o, 0x3950a760)), U64(G(o, 0xb35f9888)),
                new[] { U32(G(o, 0x9b5dcd73)), U32(G(o, 0xb5752ae0)), U32(G(o, 0x9e679616)) }, B(G(o, 0x54ec9205)),
                Math.Min(I32(G(o, 0xb5317599), 1), 3), F(G(o, 0x9e3ba458), 1)));
    }

    /// <summary>A two-number member of a type the generic reader leaves undecoded: two u32 when sane, else two bytes.</summary>
    static (int, int) RawPair(Meta7a m, uint st, int off, uint member, (int, int) def)
    {
        var mem = m.Structs[st].Members.FirstOrDefault(x => x.Hash == member);
        if (mem is null) return def;
        int p = off + (int)mem.Off;
        var r = m.Resource;
        if (p + 8 > r.Sys.Length) return def;
        uint a = r.U32(p), b = r.U32(p + 4);
        if (a is >= 1 and <= 16 && b is >= 1 and <= 4) return ((int)a, (int)b);
        byte c = r.Sys[p], d = r.Sys[p + 1];
        if (c is >= 1 and <= 16 && d is >= 1 and <= 4) return (c, d);
        float fa = r.F32(p), fb = r.F32(p + 4);
        if (fa is >= 1 and <= 16 && fb is >= 1 and <= 4) return ((int)fa, (int)fb);
        return def;
    }

    static float[]? RawFloats(Meta7a m, uint st, int off, uint member)
    {
        var mem = m.Structs[st].Members.FirstOrDefault(x => x.Hash == member);
        if (mem is null) return null;
        int p = off + (int)mem.Off;
        if (p + 8 > m.Resource.Sys.Length) return null;
        float a = m.Resource.F32(p), b = m.Resource.F32(p + 4);
        return a is > 0 and < 1 && b is > 0 and < 1 ? new[] { a, b } : null;
    }

    static JsonNode? Cased(JsonObject? o, string name) => G(o, NameHash.JoaatExact(name)) ?? G(o, NameHash.Joaat(name));

    static void ReadLayouts(Meta7a m, VehicleMetaTables t)
    {
        const uint RootGroups = 0x3274d53f, Layouts = 0xc19c0de4;
        foreach (var sd in m.Structs.Values.Where(s => s.Members.Any(x => x.Hash == RootGroups)).ToList())
            foreach (int o in m.Objects(sd.Hash))
            {
                if (m.Object(sd.Hash, o, 4) is not { } root || G(root, RootGroups) is not JsonArray groups) continue;
                foreach (var g in groups.OfType<JsonObject>())
                {
                    uint gname = U32(Cased(g, "Name"));
                    foreach (var l in (G(g, Layouts) as JsonArray ?? new JsonArray()).OfType<JsonObject>())
                    {
                        uint lname = U32(Cased(l, "Name"));
                        if (t.StickerLayouts.Any(x => x.Group == gname && x.Name == lname)) continue;
                        var zones = (G(l, 0x20b757b6) as JsonArray ?? new JsonArray()).Select(x => I32(x)).ToArray();
                        t.StickerLayouts.Add(new VehStickerLayout(gname, lname, zones, F(G(l, 0x26bab388)), F(G(l, 0x79dd59cc)),
                            F(G(l, 0x9d2ff2b1), 1), F(G(l, 0x8eed562c), 1), F(Cased(l, "Rotation")), Math.Clamp(I32(G(l, 0x4d763aa5), 3), 1, 4)));
                    }
                }
            }
    }
}
