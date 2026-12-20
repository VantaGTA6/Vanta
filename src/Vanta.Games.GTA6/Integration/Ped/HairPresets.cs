using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Vanta.Games.GTA6.Integration.Ped;

// Hair colour presets of the appearance library (data.rpf PSO, struct 6f03dd54) and the colour of a strand slot.
// Ported from SixNG (GPL-3.0, read at commit cee1b17a): hairtone.rs `Table::add` (presets, sets 0xcb8380c7 of four
// variant references), `preset`, `variants`, `ramp` (stops raised to 2.4, mixed, back by 1/2.4), `display` (square root
// per channel for a viewer without a hair scattering shader); hairexport.rs `slot_colour` (outfit strand colour of the
// slot's category, else the item's hair preset tag f7b14eb8) and SLOT_CATEGORY. Not ported: the game's ramp tables
// (hair_tables.json, not in the SixNG index here), family fallback presets, the noise texture mix and the painted
// under-layers. See Integration\Ped\NOTICE.md.

/// <summary>One hair colour preset: root colour <see cref="A"/> and tip colour <see cref="B"/> (sRGB bytes as stored, dark).</summary>
public sealed record HairColourPreset(uint Name, byte[] A, byte[] B, ulong Texture, bool Flag);

/// <summary>The colour of a strand slot: the presets of strand variants 0..3 and where they came from.</summary>
public sealed record HairColourChoice(uint Name, HairColourPreset[] Variants, string Source)
{
    /// <summary>Linear RGB at <paramref name="t"/> (0 root, 1 tip) of strand variant <paramref name="variant"/>, as SixNG writes COLOR_0.</summary>
    public Vector3 Linear(int variant, float t)
    {
        var p = Variants[Math.Clamp(variant, 0, 3)];
        return HairPresets.Ramp(p.A, p.B, t);
    }

    /// <summary>sRGB colour for the preview (display square root of the stored colour), root to tip.</summary>
    public Vector3 Display(int variant, float t)
    {
        var p = Variants[Math.Clamp(variant, 0, 3)];
        return HairPresets.Ramp(HairPresets.DisplayRgb(p.A), HairPresets.DisplayRgb(p.B), t);
    }
}

public sealed class HairPresets
{
    public const uint PresetStruct = 0x6f03dd54;
    public const uint SetStruct = 0xcb8380c7;
    static readonly uint[] SetSlots = { 0x115ff942, 0xb308b4a8, 0xc13c74b5, 0xeda9786c };

    /// <summary>Wardrobe strand colour category per strand slot (SixNG hairexport SLOT_CATEGORY).</summary>
    public static readonly (string Slot, string Category)[] SlotCategory =
    {
        ("hair", "864b03ae"), ("brows", "7c50ad43"), ("lashes", "83a664e7"), ("beard", "44d2709f"), ("body hair", "a228cc57"),
    };

    public Dictionary<uint, HairColourPreset> Presets { get; } = new();
    public Dictionary<uint, uint[]> Sets { get; } = new();

    /// <summary>The presets of strand variants 0..3 of <paramref name="name"/> (the preset of that name where the set or a reference is missing).</summary>
    public HairColourPreset[]? Variants(uint name)
    {
        if (!Presets.TryGetValue(name, out var own))
        {
            // a set may exist without a preset of its own name
            if (!Sets.TryGetValue(name, out var only)) return null;
            var first = only.Select(h => Presets.GetValueOrDefault(h)).FirstOrDefault(p => p is not null);
            if (first is null) return null;
            own = first;
        }
        var v = new HairColourPreset[4];
        for (int i = 0; i < 4; i++)
            v[i] = Sets.TryGetValue(name, out var s) && Presets.TryGetValue(s[i], out var p) ? p : own;
        return v;
    }

    /// <summary>
    /// The colour of strand slot <paramref name="slot"/> of an outfit: the outfit's strand colour for the slot's category,
    /// else the strand part's hair preset. Presets whose flag is set (white placeholders) are skipped, as SixNG does.
    /// </summary>
    public HairColourChoice? ForSlot(LookOutfit outfit, string slot)
    {
        static uint? Hex(string? h) => h is not null && uint.TryParse(h, System.Globalization.NumberStyles.HexNumber, null, out var v) ? v : null;
        var part = outfit.Parts.FirstOrDefault(p => p.Strands && p.Slot == slot);
        var cat = SlotCategory.FirstOrDefault(c => c.Slot == slot).Category;
        var outfitSet = cat is null ? null : Hex(outfit.StrandColours.FirstOrDefault(x => x.Category == cat).Colour);
        if (outfitSet is uint o && Variants(o) is { } ov && !ov[0].Flag) return new HairColourChoice(o, ov, "outfit strand colour");
        if (Hex(part?.HairPreset) is uint p && Variants(p) is { } pv && !pv[0].Flag) return new HairColourChoice(p, pv, "hair item preset");
        return null;
    }

    /// <summary>A preset picked by the user, as a choice.</summary>
    public HairColourChoice? Pick(uint name) => Variants(name) is { } v ? new HairColourChoice(name, v, "user choice") : null;

    /// <summary>Presets a user can pick (flag not set), darkest last: name and display swatch (sRGB root colour).</summary>
    public IReadOnlyList<(uint Name, byte[] Swatch)> Choices() =>
        Presets.Values.Where(p => !p.Flag).OrderBy(p => p.Name)
            .Select(p => (p.Name, DisplayRgb(p.A))).ToList();

    /// <summary>The square root of each channel (SixNG hairtone::display): stored hair colours are very dark.</summary>
    public static byte[] DisplayRgb(byte[] c) => c.Select(x => (byte)(MathF.Sqrt(x / 255f) * 255f + 0.5f)).ToArray();

    /// <summary>The colour between root <paramref name="a"/> and tip <paramref name="b"/> at <paramref name="t"/>, 0..1 per channel.</summary>
    public static Vector3 Ramp(byte[] a, byte[] b, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        float C(int i)
        {
            float x = MathF.Pow(a[i] / 255f, 2.4f), y = MathF.Pow(b[i] / 255f, 2.4f);
            return MathF.Pow(x + (y - x) * t, 1f / 2.4f);
        }
        return new Vector3(C(0), C(1), C(2));
    }

    static byte[] Rgb(JsonNode? v) => v is JsonValue jv && jv.TryGetValue<uint>(out var c) ? new[] { (byte)c, (byte)(c >> 8), (byte)(c >> 16) }
        : v is JsonValue jl && jl.TryGetValue<long>(out var l) ? new[] { (byte)l, (byte)(l >> 8), (byte)(l >> 16) } : new byte[3];

    static uint? NameOf(JsonNode? v)
    {
        if (v is JsonObject o) v = o["name"];
        if (v is JsonValue jv)
        {
            if (jv.TryGetValue<uint>(out var u)) return u;
            if (jv.TryGetValue<long>(out var l)) return (uint)l;
            if (jv.TryGetValue<string>(out var s) && ulong.TryParse(s, System.Globalization.NumberStyles.HexNumber, null, out var h)) return (uint)h;
        }
        return null;
    }

    static ulong TexRef(JsonNode? m)
    {
        if (m is not JsonObject o) return 0;
        var en = o[Meta7a.FieldName(0x91053a31)] ?? o["91053a31"] ?? o["enable"];
        if (en is not JsonValue ev || !ev.TryGetValue<bool>(out var b) || !b) return 0;
        return o["name"] is JsonValue nv && nv.TryGetValue<string>(out var s) && ulong.TryParse(s, System.Globalization.NumberStyles.HexNumber, null, out var h) ? h : 0;
    }

    /// <summary>Add the presets and sets of one decoded PSO.</summary>
    public void Add(Meta7a m)
    {
        if (m.Structs.ContainsKey(PresetStruct))
            foreach (var o in m.Objects(PresetStruct))
            {
                if (m.Object(PresetStruct, o, 1) is not { } p || NameOf(p["name"]) is not uint n) continue;
                bool flag = p[Meta7a.FieldName(0xe7dff641)] is JsonValue fv && fv.TryGetValue<bool>(out var f) && f;
                Presets[n] = new HairColourPreset(n, Rgb(p[Meta7a.FieldName(0x143a8221)]), Rgb(p[Meta7a.FieldName(0x88466a37)]), TexRef(p[Meta7a.FieldName(0x00557ff5)]), flag);
            }
        if (m.Structs.ContainsKey(SetStruct))
            foreach (var o in m.Objects(SetStruct))
            {
                if (m.Object(SetStruct, o, 2) is not { } s || NameOf(s["name"]) is not uint n) continue;
                Sets[n] = SetSlots.Select(h => NameOf(s[Meta7a.FieldName(h)]) ?? 0u).ToArray();
            }
    }

    /// <summary>The presets of every data.rpf PSO listed in the SixNG <c>data.json</c> index (streams [offset, csize, usize]).</summary>
    public static HairPresets LoadFromData(string dataRpf, string dataJsonIndex)
    {
        var t = new HairPresets();
        using var doc = JsonDocument.Parse(File.ReadAllBytes(dataJsonIndex));
        using var fs = File.Open(dataRpf, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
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
                catch { ok = false; break; }
            }
            if (!ok) continue;
            var d = buf.ToArray();
            if (!Meta7a.IsPso(d)) continue;
            var meta = Meta7a.ParsePso(d);
            if (meta is null || !(meta.Structs.ContainsKey(PresetStruct) || meta.Structs.ContainsKey(SetStruct))) continue;
            t.Add(meta);
        }
        return t;
    }
}
