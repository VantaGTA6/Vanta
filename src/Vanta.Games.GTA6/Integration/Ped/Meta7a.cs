using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Vanta.Games.GTA6.Integration.Names;

namespace Vanta.Games.GTA6.Integration.Ped;

/// <summary>Recurso de metadados auto-descritivo (PRD0, tipo 0x7a): esquema proprio + blocos de instancias.</summary>
public sealed class Meta7a
{
    public sealed record Member(uint Hash, uint Off, byte Ty, byte Sub, ushort Reference, uint Extra);
    public sealed record StructDef(uint Hash, uint Size, Member[] Members);

    readonly PedResource _r;
    bool _pso;
    /// <summary>The bytes the schema and blocks refer to (system page, with the graphics pages appended when present).</summary>
    public PedResource Resource => _r;
    public Dictionary<uint, StructDef> Structs { get; } = new();
    /// <summary>PSO only: the full 64-bit schema hash of each struct (keyed by its low 32 bits, the key of <see cref="Structs"/>).</summary>
    public Dictionary<uint, ulong> PsoHashes { get; } = new();
    /// <summary>(hash da struct, tamanho em bytes, offset em sys; -1 = bloco fora das paginas lidas)</summary>
    public List<(uint Hash, uint Size, int Off)> Blocks { get; } = new();
    /// <summary>Paginas graficas anexadas a sys neste offset (0 = nenhuma).</summary>
    public int GfxBase { get; private set; }

    static readonly string[] Known = { "name", "position", "rotation", "flags", "extensions", "entities", "parent", "block", "guid", "scale", "instances", "archetypes", "archetype" };
    /// <summary>Field names the wardrobe reader asks for by name, so that they do not depend on a names dictionary being loaded.</summary>
    static readonly string[] KnownExact = { "Normal", "Category", "Key", "Item", "StateName", "Scale", "Value", "Name" };
    static Dictionary<uint, string>? _known, _derived, _lower;

    /// <summary>Nome por hash para valores de tag: dicionario de nomes, depois as listas embutidas (nomes exatos e em minusculas); null sem nome.</summary>
    public static string? LookupName(uint h)
    {
        var n = NamesIntegration.Dictionary?.Lookup(h, NameContext.Field);
        if (!string.IsNullOrEmpty(n)) return n;
        _derived ??= DerivedExactNames.All.GroupBy(NameHash.JoaatExact).ToDictionary(g => g.Key, g => g.First());
        if (_derived.TryGetValue(h, out var d)) return d;
        _lower ??= DerivedExactNames.Lower.Concat(Interiors.RoomNames.All).GroupBy(NameHash.Joaat).ToDictionary(g => g.Key, g => g.First());
        return _lower.TryGetValue(h, out var l) ? l : null;
    }

    /// <summary>Nome do campo (joaat): nomes fixos, depois o dicionario de nomes, senao hex de 8 digitos.</summary>
    public static string FieldName(uint h)
    {
        if (_known is null)
        {
            var known = Known.ToDictionary(NameHash.Joaat, n => n);
            foreach (var n in KnownExact) known.TryAdd(NameHash.JoaatExact(n), n);
            _known = known;
        }
        if (_known.TryGetValue(h, out var s)) return s;
        return LookupName(h) ?? h.ToString("x8");
    }

    Meta7a(PedResource r) { _r = r; }

    public static bool IsMeta(PedResource r) => r.Sys.Length >= 0x15 && r.Sys[0x10] == (byte)'0' && r.Sys[0x11] == (byte)'D' && r.Sys[0x12] == (byte)'R' && r.Sys[0x13] == (byte)'P' && r.Sys[0x14] == (byte)'z';

    /// <summary>Resolve ponteiro de sistema ou, se as paginas graficas foram anexadas, grafico.</summary>
    int? MetaOff(ulong ptr)
    {
        if (_r.SysOff(ptr) is int s) return s;
        int o = GfxBase + (int)(ptr & 0x0FFFFFFF);
        return ptr >> 28 == 6 && GfxBase > 0 && o < _r.Sys.Length ? o : null;
    }

    /// <summary>Le o recurso (pagina de sistema + paginas graficas anexadas, como <c>Resource::load_meta</c>).</summary>
    public static Meta7a? Parse(PedResource r)
    {
        if (!IsMeta(r)) return null;
        // anexa as paginas graficas a sys (alinhadas em 16): blocos de instancias podem morar nelas
        var m = new Meta7a(r);
        if (r.Gfx.Length > 0)
        {
            int bas = (r.Sys.Length + 15) & ~15;
            var sys = new byte[bas + r.Gfx.Length];
            Array.Copy(r.Sys, sys, r.Sys.Length);
            Array.Copy(r.Gfx, 0, sys, bas, r.Gfx.Length);
            r = new PedResource { Sys = sys, Gfx = Array.Empty<byte>() };
            m = new Meta7a(r) { GfxBase = bas };
        }
        int nst = r.U16(0x48), nbl = r.U16(0x4C);
        if (r.SysOff(r.U64(0x28)) is not int st) return null;
        for (int i = 0; i < nst; i++)
        {
            int o = st + 32 * i;
            uint hash = r.U32(o);
            if (r.SysOff(r.U64(o + 0x10)) is not int mp) return null;
            uint size = r.U32(o + 0x18);
            int mc = r.U16(o + 0x1E);
            var members = new Member[mc];
            for (int k = 0; k < mc; k++)
            {
                int q = mp + 16 * k;
                members[k] = new Member(r.U32(q), r.U32(q + 4), q + 8 < r.Sys.Length ? r.Sys[q + 8] : (byte)0, q + 9 < r.Sys.Length ? r.Sys[q + 9] : (byte)0, r.U16(q + 10), r.U32(q + 12));
            }
            m.Structs[hash] = new StructDef(hash, size, members);
        }
        if (r.SysOff(r.U64(0x38)) is not int it) return null;
        for (int i = 0; i < nbl; i++)
        {
            int o = it + 16 * i;
            m.Blocks.Add((r.U32(o), r.U32(o + 4), m.MetaOff(r.U64(o + 8)) ?? -1));
        }
        return m;
    }

    (uint, int)? PoolRef(ulong v)
    {
        int bi = (int)(v & 0xFFF);
        long off = (long)(v >> 20);
        if (bi < 1 || bi > Blocks.Count) return null;
        var (h, size, o) = Blocks[bi - 1];
        return off < size && o != -1 ? (h, o + (int)off) : null;
    }

    /// <summary>
    /// A pointer field: a pool reference (1-based block index in bits 0..11, byte offset from bit 20) first, else a
    /// real system / graphics pointer. Returns (struct hash of the block, 0 for a real pointer; offset).
    /// </summary>
    public (uint, int)? Ptr(ulong v)
    {
        if (PoolRef(v) is { } p) return p;
        if (!_pso && MetaOff(v) is int o) return (0, o);
        return null;
    }

    /// <summary>The resource as read (system pages with the graphics pages appended).</summary>
    internal PedResource Raw => _r;

    /// <summary>Sys offset a pointer (pool reference or page pointer) points to, or null.</summary>
    internal int? Pointer(ulong v) => Ptr(v)?.Item2;

    /// <summary>
    /// Raw bytes of an array member stored as pointer (u64) + count (u16 at +8), the layout of byte lists that
    /// <see cref="Object"/> does not decode (e.g. part id lists); null when the member or its data is missing.
    /// </summary>
    public byte[]? RawBytes(uint structHash, int o, uint memberHash)
    {
        if (!Structs.TryGetValue(structHash, out var sd)) return null;
        var m = sd.Members.FirstOrDefault(x => x.Hash == memberHash);
        if (m is null) return null;
        int p = o + (int)m.Off;
        if (p + 10 > _r.Sys.Length) return null;
        int n = _r.U16(p + 8);
        if (n == 0) return Array.Empty<byte>();
        if (Ptr(_r.U64(p)) is not { } bp || bp.Item2 < 0 || bp.Item2 + n > _r.Sys.Length) return null;
        return _r.Sys.AsSpan(bp.Item2, n).ToArray();
    }

    /// <summary>Offsets (em sys) dos objetos de um tipo de struct.</summary>
    public List<int> Objects(uint hash)
    {
        var v = new List<int>();
        if (!Structs.TryGetValue(hash, out var sd)) return v;
        int sz = (int)Math.Max(sd.Size, 1u);
        foreach (var (h, size, o) in Blocks)
        {
            if (h != hash || o == -1) continue;
            for (int k = 0; k < size / sz; k++)
                if (o + (k + 1) * sz <= _r.Sys.Length) v.Add(o + k * sz);
        }
        return v;
    }

    /// <summary>Campos escalares de um objeto (por hash do membro); arrays/ponteiros/structs ficam de fora.</summary>
    public Dictionary<uint, JsonNode?> ScalarsByHash(uint hash, int o)
    {
        var d = new Dictionary<uint, JsonNode?>();
        if (!Structs.TryGetValue(hash, out var sd)) return d;
        foreach (var m in sd.Members)
        {
            if (m.Hash == 0x100) continue;
            int p = o + (int)m.Off;
            JsonNode? v = m.Ty switch
            {
                0x10 => p < _r.Sys.Length ? JsonValue.Create((sbyte)_r.Sys[p]) : null,
                0x11 or 0x60 => p < _r.Sys.Length ? JsonValue.Create(_r.Sys[p]) : null,
                0x12 => JsonValue.Create((short)_r.U16(p)),
                0x13 => JsonValue.Create(_r.U16(p)),
                0x15 or 0x4a => JsonValue.Create(_r.U32(p)),
                0x21 => JsonValue.Create(_r.F32(p)),
                0x08 or 0x4f => JsonValue.Create(_r.U64(p).ToString("x16")),
                _ => null,
            };
            if (v is not null || m.Ty is 0x10 or 0x11 or 0x60) d[m.Hash] = v;
        }
        return d;
    }

    int ElemSize(Member el) => el.Ty switch
    {
        0x01 or 0x10 or 0x11 or 0x60 => 1,
        0x12 or 0x13 => 2,
        0x14 or 0x15 or 0x4a or 0x21 => 4,
        0x31 or 0x32 or 0x33 or 0x34 => 16,
        0x08 or 0x4f or 0x07 or 0x4d => 8,
        0x52 => 16,
        0x05 => Structs.TryGetValue(el.Extra, out var s) ? (int)s.Size : 0,
        _ => 0,
    };

    JsonArray F(int p, int n) => new(Enumerable.Range(0, n).Select(i => (JsonNode?)JsonValue.Create(_r.F32(p + 4 * i))).ToArray());

    JsonNode? Value(StructDef sd, Member m, int p, int depth)
    {
        var r = _r;
        switch (m.Ty)
        {
            case 0x10: return p < r.Sys.Length ? JsonValue.Create((sbyte)r.Sys[p]) : null;
            case 0x11: case 0x60: return p < r.Sys.Length ? JsonValue.Create(r.Sys[p]) : null;
            case 0x12: return JsonValue.Create((short)r.U16(p));
            case 0x13: return JsonValue.Create(r.U16(p));
            case 0x14: return JsonValue.Create((int)r.U32(p));
            case 0x15: case 0x4a: return JsonValue.Create(r.U32(p));
            case 0x21: return JsonValue.Create(r.F32(p));
            case 0x32: case 0x33: return F(p, 3);
            case 0x34: case 0x31: return F(p, 4);
            case 0x08: case 0x4f: return JsonValue.Create(r.U64(p).ToString("x16"));
            case 0x05: return Object(m.Extra, p, depth + 1) ?? new JsonObject { ["struct"] = m.Extra.ToString("x8") };
            case 0x07:
            {
                if (Ptr(r.U64(p)) is { } pr)
                    return Object(m.Extra != 0 ? m.Extra : pr.Item1, pr.Item2, depth + 1) ?? new JsonObject { ["ptr"] = pr.Item2 };
                return null;
            }
            case 0x52:
            {
                int n = r.U16(p + 8);
                if (m.Reference >= sd.Members.Length) return null;
                var el = sd.Members[m.Reference];
                if (Ptr(r.U64(p)) is not { } bp) return new JsonArray();
                int esz = ElemSize(el);
                if (esz == 0 || n > 100_000) return new JsonObject { ["array"] = n, ["elem_type"] = el.Ty, ["elem_extra"] = el.Extra.ToString("x8") };
                return new JsonArray(Enumerable.Range(0, n).Select(i => Value(sd, el, bp.Item2 + i * esz, depth)).Where(x => x is not null || true).Cast<JsonNode?>().ToArray());
            }
            case 0x01: return p < r.Sys.Length ? JsonValue.Create(r.Sys[p] != 0) : null;
            case 0x75:
            {
                if (Ptr(r.U64(p + 8)) is not { } hp) return new JsonArray();
                var t = Object(hp.Item1, hp.Item2, depth + 1);
                if (t is not JsonObject to) return t;
                if (to[FieldName(0xb8794c89)] is JsonArray ctrl && to[FieldName(0x93c495af)] is JsonArray slots)
                {
                    var res = new JsonArray();
                    for (int i = 0; i < Math.Min(ctrl.Count, slots.Count); i++)
                    {
                        if (ctrl[i] is JsonValue cv && cv.TryGetValue<long>(out var c) && c < 0x80 && slots[i] is JsonObject sl)
                            res.Add(new JsonObject { ["key"] = sl[FieldName(0x6098a50e)]?.DeepClone(), ["value"] = sl[FieldName(0x063fa3f2)]?.DeepClone() });
                    }
                    return res;
                }
                return t;
            }
            case 0x71:
            {
                int n = r.U16(p + 16);
                if (Ptr(r.U64(p + 8)) is not { } mp) return new JsonArray();
                int esz = Structs.TryGetValue(mp.Item1, out var es) ? (int)es.Size : 0;
                if (esz == 0 || n > 100_000) return new JsonObject { ["map"] = n, ["struct"] = mp.Item1.ToString("x8") };
                var res = new JsonArray();
                for (int i = 0; i < n; i++) if (Object(mp.Item1, mp.Item2 + i * esz, depth + 1) is { } ob) res.Add(ob);
                return res;
            }
            case 0x65:
            {
                int words = Math.Clamp((m.Reference + 63) / 64, 1, 16);
                return JsonValue.Create(string.Concat(Enumerable.Range(0, words).Reverse().Select(w => r.U64(p + 8 * w).ToString("x16"))));
            }
            case 0x62:
                return new JsonObject
                {
                    ["tag"] = r.U32(p),
                    ["u32"] = new JsonArray(r.U32(p + 4), r.U32(p + 8), r.U32(p + 12)),
                    ["f32"] = new JsonArray(r.F32(p + 4), r.F32(p + 8), r.F32(p + 12)),
                };
            case 0x4d: return JsonValue.Create(r.U64(p).ToString("x16"));
            case 0x5c:
            {
                int n = (int)r.U32(p);
                if (m.Reference >= sd.Members.Length) return null;
                var el = sd.Members[m.Reference];
                int esz = ElemSize(el);
                if (Ptr(r.U64(p + 8)) is not { } bp) return new JsonArray();
                if (esz == 0 || n > 100_000) return new JsonObject { ["array"] = n, ["elem_type"] = el.Ty, ["elem_extra"] = el.Extra.ToString("x8") };
                return new JsonArray(Enumerable.Range(0, n).Select(i => Value(sd, el, bp.Item2 + i * esz, depth)).ToArray());
            }
            case 0x50:
            {
                if (m.Reference >= sd.Members.Length) return null;
                var el = sd.Members[m.Reference];
                int esz = ElemSize(el), n = (int)m.Extra;
                if (esz == 0 || n > 100_000) return new JsonObject { ["inline_array"] = n, ["elem_type"] = el.Ty };
                return new JsonArray(Enumerable.Range(0, n).Select(i => Value(sd, el, p + i * esz, depth)).ToArray());
            }
            case 0x20: return JsonValue.Create(Half(r.U16(p)));
            default:
                return new JsonObject { ["type"] = m.Ty, ["sub"] = m.Sub };
        }
    }

    public static float Half(ushort h)
    {
        float s = (h & 0x8000) != 0 ? -1f : 1f;
        int e = (h >> 10) & 0x1f;
        float f = h & 0x3ff;
        float x = e switch { 0 => f / 1024f * MathF.Pow(2f, -14), 31 => float.MaxValue, _ => (1f + f / 1024f) * MathF.Pow(2f, e - 15) };
        return s * x;
    }

    /// <summary>Todos os campos de um objeto, descendo em structs, ponteiros e arrays (profundidade limitada).</summary>
    public JsonObject? Object(uint hash, int o, int depth)
    {
        if (!Structs.TryGetValue(hash, out var sd)) return null;
        if (depth > 16) return new JsonObject { ["struct"] = hash.ToString("x8"), ["depth_limit"] = true };
        var obj = new JsonObject { ["_struct"] = hash.ToString("x8") };
        foreach (var m in sd.Members)
        {
            if (m.Hash == 0x100) continue;
            var v = Value(sd, m, o + (int)m.Off, depth);
            obj[FieldName(m.Hash)] = v;
        }
        return obj;
    }

    // ---- PSO (arquivo plano `PSIN`, a forma em arquivo do mesmo formato) ----------------------------

    static uint Be32(byte[] d, int o) => o + 4 <= d.Length ? System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(d.AsSpan(o)) : 0;
    static uint Le32(byte[] d, int o) => o + 4 <= d.Length ? BitConverter.ToUInt32(d, o) : 0;
    static ushort Le16(byte[] d, int o) => o + 2 <= d.Length ? BitConverter.ToUInt16(d, o) : (ushort)0;
    static ulong Le64(byte[] d, int o) => o + 8 <= d.Length ? BitConverter.ToUInt64(d, o) : 0;

    /// <summary>Secoes de um PSO: magic -> (offset dos dados, tamanho dos dados).</summary>
    public static Dictionary<string, (int Off, int Len)> PsoSections(byte[] d)
    {
        var m = new Dictionary<string, (int, int)>();
        int o = 0;
        while (o + 8 <= d.Length)
        {
            int sz = (int)Be32(d, o + 4);
            if (sz < 8 || o + sz > d.Length) break;
            m[System.Text.Encoding.ASCII.GetString(d, o, 4)] = (o + 8, sz - 8);
            o += sz;
        }
        return m;
    }

    public static bool IsPso(byte[] d) => d.Length >= 4 && d[0] == 'P' && d[1] == 'S' && d[2] == 'I' && d[3] == 'N';

    /// <summary>Le um arquivo PSO : esquema LSCH, blocos PSIN; ponteiros sao so referencias de pool.</summary>
    public static Meta7a? ParsePso(byte[] d)
    {
        var sec = PsoSections(d);
        if (!sec.TryGetValue("PSIN", out var psin) || !sec.TryGetValue("LSCH", out var lsch)) return null;
        var sys = d[(psin.Off - 8)..(psin.Off + psin.Len)];
        var s = d[lsch.Off..(lsch.Off + lsch.Len)];
        var ents = new List<(ulong H, uint Size, int Mc)>();
        int k = 0;
        while (k + 32 <= s.Length && s.AsSpan(k + 16, 8).SequenceEqual(new byte[] { 0xaa, 0xaa, 0xaa, 0xaa, 0xaa, 0xaa, 0xaa, 0xaa }))
        {
            ents.Add((Le64(s, k), Le32(s, k + 24), Le16(s, k + 30)));
            k += 32;
        }
        var res = new PedResource { Sys = sys };
        var m = new Meta7a(res) { _pso = true };
        foreach (var (h, size, mc) in ents)
        {
            var members = new Member[mc];
            for (int i = 0; i < mc; i++)
            {
                int q = k + 16 * i;
                members[i] = new Member(Le32(s, q), Le32(s, q + 4), q + 8 < s.Length ? s[q + 8] : (byte)0, q + 9 < s.Length ? s[q + 9] : (byte)0, Le16(s, q + 10), Le32(s, q + 12));
            }
            k += 16 * mc;
            uint h32 = (uint)h;
            m.Structs[h32] = new StructDef(h32, size, members);
            m.PsoHashes[h32] = h;
        }
        var tab = new List<(uint, uint)>();
        int o = 8;
        var aa = new byte[] { 0xaa, 0xaa, 0xaa, 0xaa, 0xaa, 0xaa, 0xaa, 0xaa };
        while (o + 16 <= sys.Length && sys.AsSpan(o + 8, 8).SequenceEqual(aa))
        {
            tab.Add((Le32(sys, o), Le32(sys, o + 4)));
            o += 16;
        }
        foreach (var (h, len) in tab)
        {
            o = (o + 15) & ~15;
            m.Blocks.Add((h, len, o + (long)len <= sys.Length ? o : -1));
            o += (int)len;
        }
        return m;
    }
}
