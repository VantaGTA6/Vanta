using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Vanta.Games.GTA6.Integration.Names;

namespace Vanta.Games.GTA6.Integration.Ped;

// Biblioteca de materiais em camadas de data.rpf: registros, cores, camadas, superficies, tiles e paradas de cor.
// Sem a parte de armas.

/// <summary>Um parametro: (hash do nome, indice, sub-material, valor).</summary>
public readonly record struct Param<T>(uint Name, byte Index, byte Sub, T Value);

public sealed class MatRecord
{
    public List<Param<float>> Floats = new();
    public List<Param<ulong>> Textures = new();
    /// <summary>0xAABBGGRR</summary>
    public List<Param<uint>> Colours = new();
    public List<Param<long>> Ints = new();
    public uint[] Bases = new uint[8], Tiles = new uint[8], Profiles = new uint[8];
}

public sealed class MatLayer
{
    public byte Layer;
    public string MaskMap = "";
    public byte[]? Tint, Tint2;
    public float Opacity;
    public uint Flags;
    public bool Invert;
    public float?[] Scale = new float?[2], Translation = new float?[2];
    public float? Rotation;
}

public sealed record MatTile(string Tile, string MaterialMap, string NormalMap, float? Scale, float? Rotation);

/// <summary>Bibliotecas de materiais em camadas (data.rpf, PSO com struct raiz 8419ab01): materiais-base e presets das roupas e armas.</summary>
public sealed class MatLib
{
    public const uint Root = 0x8419ab01, BaseS = 0x6cc4c278, PresetS = 0x756aef9c, TileS = 0x83021d7a, ProfileS = 0x440c9ecb;
    public const uint Colour_ = 0xf574261b, Metallic = 0x0e555ef5, Roughness = 0x83472381;

    public Dictionary<uint, MatRecord> Base = new(), Presets = new(), Tiles = new(), Profiles = new();
    /// <summary>Weapon model name (joaat, without LOD suffix) -> the presets its component records name, in file order.</summary>
    public Dictionary<uint, List<uint>> WeaponModels = new();
    const uint WeaponComponent = 0x85492dc3, ComponentModel = 0x873ef899, ComponentPreset = 0x72f5e33e;

    static ulong? U(JsonNode? n) => Wardrobe.U64(n);
    static JsonNode? At(JsonNode? n, string key) => n is JsonObject o && o.TryGetPropertyValue(key, out var v) ? v : null;
    static double? F64(JsonNode? n)
    {
        if (n is not JsonValue v) return null;
        try
        {
            return v.GetValue<object>() switch
            {
                float f => f, double d => d, int i => i, uint ui => ui, long l => l, ulong ul => ul, short s => s, ushort us => us, byte b => b, sbyte sb => sb,
                JsonElement je when je.ValueKind == JsonValueKind.Number => je.GetDouble(),
                _ => null,
            };
        }
        catch { return null; }
    }
    static long? I64(JsonNode? n) => n is JsonValue v && v.GetValue<object>() switch { int i => i, uint ui => ui, long l => l, ulong ul => (long)ul, short s => s, ushort us => us, byte b => b, sbyte sb => sb, _ => (long?)null } is long x ? x : null;

    static List<Param<T>> Params<T>(JsonNode? v, uint list, Func<JsonNode?, T?> val) where T : struct
    {
        string sub = Meta7a.FieldName(0xaadeb53e);
        var o = new List<Param<T>>();
        if (At(v, Meta7a.FieldName(list)) is not JsonArray a) return o;
        foreach (var p in a)
        {
            if (U(At(p, "Name")) is not ulong n || U(At(p, "Index")) is not ulong ix || U(At(p, sub)) is not ulong sb) continue;
            if (val(At(p, "Value")) is not T value) continue;
            o.Add(new Param<T>((uint)n, (byte)ix, (byte)sb, value));
        }
        return o;
    }

    /// <summary>Um registro a partir do JSON decodificado (<see cref="Meta7a.Object"/>).</summary>
    public static MatRecord Record(JsonNode? v)
    {
        uint[] List(uint h, uint single)
        {
            var a = new uint[8];
            if (At(v, Meta7a.FieldName(h)) is JsonArray arr)
                for (int i = 0; i < Math.Min(8, arr.Count); i++) a[i] = (uint)(U(arr[i]) ?? 0);
            if (U(At(v, Meta7a.FieldName(single))) is ulong s) a[0] = (uint)s;
            return a;
        }
        return new MatRecord
        {
            Floats = Params(v, 0x1652fce8, x => (float?)F64(x)),
            Textures = Params(v, 0x0f208402, x => Wardrobe.Str(x) is string s && ulong.TryParse(s, System.Globalization.NumberStyles.HexNumber, null, out var h) ? (ulong?)h : null),
            Colours = Params(v, 0xfc24d9c5, x => U(x) is ulong c ? (uint?)(uint)c : null),
            Ints = Params(v, 0x9f6b5b03, x => I64(x)),
            Bases = List(0x4a1ebc36, 0), Tiles = List(0x4bee7340, 0x03e52760), Profiles = List(0xcfc17384, 0x04be3aea),
        };
    }

    /// <summary>Le os mapas de materiais-base, presets, tiles e perfis de um arquivo de biblioteca ja decodificado.</summary>
    public static MatLib FromMeta(Meta7a m)
    {
        var lib = new MatLib();
        string entries = Meta7a.FieldName(0x93c495af);
        var hs = m.Structs.Values.Where(s => s.Members.Any(x => x.Hash == 0x93c495af)).Select(s => s.Hash).OrderBy(x => x).ToList();
        foreach (var h in hs)
            foreach (var o in m.Objects(h))
            {
                var b = m.Object(h, o, 0);
                if (At(b, entries) is not JsonArray arr) continue;
                foreach (var e in arr)
                {
                    if (U(At(e, "Key")) is not ulong k) continue;
                    var it = At(e, "Item");
                    var st = Wardrobe.Str(At(it, "_struct"));
                    if (st == BaseS.ToString("x8")) lib.Base[(uint)k] = Record(it);
                    else if (st == PresetS.ToString("x8")) lib.Presets[(uint)k] = Record(it);
                    else if (st == TileS.ToString("x8")) lib.Tiles[(uint)k] = Record(it);
                    else if (st == ProfileS.ToString("x8")) lib.Profiles[(uint)k] = Record(it);
                }
            }
        return lib;
    }

    /// <summary>
    /// Todas as bibliotecas de data.rpf como uma (roupas e armas). Os PSO vem das entradas <c>kind=pso</c> do indice
    /// <c>data.json</c> (streams [offset, tamanho comprimido, tamanho]); streams com csize==usize sao brutos.
    /// </summary>
    public static MatLib LoadFromData(string dataRpf, string dataJsonIndex)
    {
        var all = new MatLib();
        foreach (var meta in Psos(dataRpf, dataJsonIndex))
        {
            if (!meta.Structs.ContainsKey(Root)) continue;
            var lib = FromMeta(meta);
            foreach (var kv in lib.Base) all.Base[kv.Key] = kv.Value;
            foreach (var kv in lib.Presets) all.Presets[kv.Key] = kv.Value;
            foreach (var kv in lib.Tiles) all.Tiles[kv.Key] = kv.Value;
            foreach (var kv in lib.Profiles) all.Profiles[kv.Key] = kv.Value;
        }
        return all;
    }

    /// <summary>Reads which preset each weapon model uses from the weapon files of packs.rpf into <see cref="WeaponModels"/>.</summary>
    public void AddWeapons(string packsRpf, string packsJsonIndex)
    {
        foreach (var meta in Psos(packsRpf, packsJsonIndex)) AddWeapons(meta);
    }

    public void AddWeapons(Meta7a meta)
    {
        foreach (var o in meta.Objects(WeaponComponent))
        {
            var f = meta.ScalarsByHash(WeaponComponent, o);
            if (!f.TryGetValue(ComponentModel, out var mn) || U(mn) is not ulong model || model == 0) continue;
            if (!f.TryGetValue(ComponentPreset, out var pn) || U(pn) is not ulong preset || preset == 0) continue;
            if (!WeaponModels.TryGetValue((uint)model, out var l)) WeaponModels[(uint)model] = l = new();
            if (!l.Contains((uint)preset)) l.Add((uint)preset);
        }
    }

    static IEnumerable<Meta7a> Psos(string archive, string jsonIndex)
    {
        using var doc = JsonDocument.Parse(File.ReadAllBytes(jsonIndex));
        using var fs = File.Open(archive, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        foreach (var e in doc.RootElement.GetProperty("entries").EnumerateArray())
        {
            if (e.GetProperty("kind").GetString() != "pso") continue;
            var buf = new MemoryStream();
            bool ok = true;
            foreach (var st in e.GetProperty("streams").EnumerateArray())
            {
                long off = st[0].GetInt64(), cs = st[1].GetInt64(), us = st[2].GetInt64();
                fs.Position = off;
                try
                {
                    var raw = new byte[cs];
                    fs.ReadExactly(raw);
                    if (cs == us && cs > 0) { buf.Write(raw); continue; }
                    using var zs = new System.IO.Compression.ZLibStream(new MemoryStream(raw), System.IO.Compression.CompressionMode.Decompress);
                    zs.CopyTo(buf);
                }
                catch (Exception ex) when (ex is InvalidDataException or EndOfStreamException) { ok = false; break; }
            }
            if (!ok) continue;
            var d = buf.ToArray();
            if (Meta7a.IsPso(d) && Meta7a.ParsePso(d) is { } meta) yield return meta;
        }
    }

    /// <summary>Base colour (sRGB) of each of the 8 sub-materials of a preset; null for an unknown preset.</summary>
    public List<byte[]?>? Colours(uint preset) =>
        Presets.ContainsKey(preset) ? Enumerable.Range(0, 8).Select(s => Colour(preset, s, 0) is { } c ? new[] { c[0], c[1], c[2] } : null).ToList() : null;

    /// <summary>The colours a weapon model is drawn with: its component's first preset.</summary>
    public List<byte[]?>? WeaponColours(string model)
    {
        var m = model.ToLowerInvariant();
        foreach (var lod in new[] { "_hi", "_mid" }) if (m.EndsWith(lod)) { m = m[..^lod.Length]; break; }
        return WeaponModels.TryGetValue(NameHash.Joaat(m), out var l) ? l.Select(Colours).FirstOrDefault(c => c != null) : null;
    }

    /// <summary>Cor <paramref name="index"/> (0..3) do sub-material <paramref name="sub"/> de um preset em sRGB RGBA: a do preset, senao a do material-base.</summary>
    public byte[]? Colour(uint preset, int sub, byte index)
    {
        if (!Presets.TryGetValue(preset, out var p) || sub >= p.Bases.Length) return null;
        var own = p.Colours.FirstOrDefault(c => c.Name == Colour_ && c.Index == index && c.Sub == sub);
        if (own.Name == 0 && Base.TryGetValue(p.Bases[sub], out var b))
            own = b.Colours.FirstOrDefault(c => c.Name == Colour_ && c.Index == index);
        return own.Name == Colour_ ? Rgba(own.Value) : null;
    }

    static T? Pick<T>(List<Param<T>> own, List<Param<T>>? bas, uint name, byte index, int sub) where T : struct
    {
        foreach (var p in own) if (p.Name == name && p.Index == index && p.Sub == sub) return p.Value;
        if (bas is not null) foreach (var p in bas) if (p.Name == name && p.Index == index) return p.Value;
        return null;
    }
    /// <summary>As camadas de mascara de tint do sub-material (com textura de mascara e opacidade nao nula).</summary>
    public List<MatLayer> Layers(uint preset, int sub)
    {
        var res = new List<MatLayer>();
        if (!Presets.TryGetValue(preset, out var p)) return res;
        MatRecord? bas = sub < p.Bases.Length && Base.TryGetValue(p.Bases[sub], out var bb) ? bb : null;
        uint J(string n) => NameHash.Joaat(n);
        float? Fl(string n, byte i) => Pick(p.Floats, bas?.Floats, J(n), i, sub);
        byte[]? C(byte i) => Pick(p.Colours, bas?.Colours, J("tintmasktint"), i, sub) is uint c ? Rgba(c) : null;
        for (byte l = 0; l < 4; l++)
        {
            if (Pick(p.Textures, bas?.Textures, J("tintmaskmap"), l, sub) is not ulong mask || mask == 0) continue;
            if (Fl("tintmaskopacity", l) is not float op || !(op > 0)) continue;
            uint flags = (uint)(Pick(p.Ints, bas?.Ints, J("tintmaskflags"), l, sub) ?? 0);
            res.Add(new MatLayer
            {
                Layer = l, MaskMap = mask.ToString("x16"), Tint = C(l), Tint2 = C((byte)(4 + l)), Opacity = op, Flags = flags, Invert = (flags & 4) != 0,
                Scale = new[] { Fl("tintmaskscale", (byte)(2 * l)), Fl("tintmaskscale", (byte)(2 * l + 1)) },
                Rotation = Fl("tintmaskrotation", l),
                Translation = new[] { Fl("tintmasktranslation", (byte)(2 * l)), Fl("tintmasktranslation", (byte)(2 * l + 1)) },
            });
        }
        return res;
    }

    /// <summary>Metalico e rugosidade do sub-material (inferidos dos dados; sem valor: metalico = tilemetallic do tile, senao 0; rugosidade 0,5).</summary>
    public float[]? Surface(uint preset, int sub)
    {
        if (!Presets.TryGetValue(preset, out var p) || sub >= p.Bases.Length) return null;
        Base.TryGetValue(p.Bases[sub], out var bas);
        float? F(uint name)
        {
            var x = p.Floats.FirstOrDefault(q => q.Name == name && q.Sub == sub);
            if (p.Floats.Any(q => q.Name == name && q.Sub == sub)) return x.Value;
            if (bas is not null && bas.Floats.Any(q => q.Name == name)) return bas.Floats.First(q => q.Name == name).Value;
            return null;
        }
        uint tileId = p.Tiles[sub] != 0 ? p.Tiles[sub] : bas?.Tiles[0] ?? 0;
        float? tileMetal = null;
        if (tileId != 0 && Tiles.TryGetValue(tileId, out var t))
        {
            uint tm = NameHash.Joaat("tilemetallic");
            if (t.Floats.Any(q => q.Name == tm)) tileMetal = t.Floats.First(q => q.Name == tm).Value;
        }
        return new[] { Math.Clamp(F(Metallic) ?? tileMetal ?? 0f, 0f, 1f), Math.Clamp(F(Roughness) ?? 0.5f, 0f, 1f) };
    }

    /// <summary>A superficie de tile do sub-material: textura de material/normal, escala e rotacao (preset, senao base, senao o proprio tile).</summary>
    public MatTile? Tile(uint preset, int sub)
    {
        if (!Presets.TryGetValue(preset, out var p) || sub >= p.Bases.Length) return null;
        Base.TryGetValue(p.Bases[sub], out var bas);
        uint id = p.Tiles[sub] != 0 ? p.Tiles[sub] : bas?.Tiles[0] ?? 0;
        if (!Tiles.TryGetValue(id, out var t)) return null;
        string Tex(string n)
        {
            uint h = NameHash.Joaat(n);
            var x = t.Textures.FirstOrDefault(q => q.Name == h);
            return t.Textures.Any(q => q.Name == h) && x.Value != 0 ? x.Value.ToString("x16") : "";
        }
        float? Num(string n)
        {
            uint h = NameHash.Joaat(n);
            if (p.Floats.Any(q => q.Name == h && q.Sub == sub)) return p.Floats.First(q => q.Name == h && q.Sub == sub).Value;
            if (bas is not null && bas.Floats.Any(q => q.Name == h)) return bas.Floats.First(q => q.Name == h).Value;
            if (t.Floats.Any(q => q.Name == h)) return t.Floats.First(q => q.Name == h).Value;
            return null;
        }
        return new MatTile(id.ToString("x8"), Tex("tilematerialmap"), Tex("tilenormalmap"), Num("tilescale"), Num("tilerotation"));
    }

    /// <summary>0xAABBGGRR -> [r, g, b, a] (ordem confirmada com as tags de cor dos itens).</summary>
    public static byte[] Rgba(uint c) => BitConverter.GetBytes(c);

    static float ToLinear(byte c)
    {
        float x = c / 255f;
        return x <= 0.04045f ? x / 12.92f : MathF.Pow((x + 0.055f) / 1.055f, 2.4f);
    }

    /// <summary>
    /// As tres paradas do gradiente que o jogo monta de uma cor (sRGB entra, RGB linear sai): escura = 0,1 x cor,
    /// media = a cor, clara = saturacao x 0,55 com valor x 0,55 + 0,45.
    /// </summary>
    public static float[][] Stops(byte[] srgb)
    {
        var lin = srgb.Take(3).Select(ToLinear).ToArray();
        float v = MathF.Max(lin[0], MathF.Max(lin[1], lin[2]));
        var light = lin.Select(c => v > 0f ? (0.55f * (c / v - 1f) + 1f) * (0.55f * v + 0.45f) : 0.45f).ToArray();
        return new[] { lin.Select(c => 0.1f * c).ToArray(), lin, light };
    }

    /// <summary>Tipos de parte de arma sob os quais os acabamentos aparecem.</summary>
    public static readonly string[] PartTypes =
    {
        "barrel", "receiver", "stock", "magazine", "frame", "trigger", "bolt", "pgrip", "muzzle", "grip", "slide", "optic", "handguard", "hguard", "dustcover", "body", "pump",
        "sight_front", "sight_rear", "sight", "scopemount", "slide_cover", "magwell", "magtube", "railmount", "safety", "lid", "charge", "ammo", "selector", "barrel_rail", "cheekriser", "sear",
        "frontrail", "front_rail", "railplate", "reel", "rod", "rail", "flashlight", "reflexmount", "heatshield", "accessory", "underbarrel", "under", "riser",
        "optics", "sight_optic", "optic_rail", "carry_handle", "mag_assist", "saddle", "accs",
    };

    public static string? PartTypeName(string hex) => PartTypes.FirstOrDefault(n => NameHash.Joaat(n).ToString("x8") == hex);
}


