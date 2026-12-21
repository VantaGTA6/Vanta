using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.Integration.Ped;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Ped;

public class WardrobeTests
{
    // ---- sem jogo: vetores dos testes do proprio SixNG (wardrobe.rs / pedtint.rs) ----

    [Fact]
    public void MaskHas_ReadsRegionBits()
    {
        var m = new string('0', 32) + 1UL.ToString("x16") + 0b1001UL.ToString("x16");
        Assert.True(Wardrobe.MaskHas(m, 1) && Wardrobe.MaskHas(m, 4) && Wardrobe.MaskHas(m, 65));
        Assert.False(Wardrobe.MaskHas(m, 0) || Wardrobe.MaskHas(m, 2) || Wardrobe.MaskHas(m, 66) || Wardrobe.MaskHas(m, 300));
        Assert.True(Wardrobe.MaskHas("8000000000000000", 64));
        Assert.False(Wardrobe.MaskHas("", 1));
    }

    [Fact]
    public void PedTint_NamesHashLikeTheWardrobe()
    {
        Assert.Equal(0xa7c8d8e0u, NameHash.Joaat("ped_tint_generic_clean"));
        Assert.Equal(0x05317603u, NameHash.Joaat(PedTint.DefaultPalette));
        Assert.Equal("ped_tint_vstation_special", PedTint.PaletteName(0x2071bb12));
        Assert.Null(PedTint.PaletteName(1));
    }

    [Fact]
    public void PedTint_Resolve_SkipsInheritAndUnset()
    {
        uint clean = NameHash.Joaat("ped_tint_generic_clean");
        var t = PedTint.Resolve(new[] { new ChainItem(1, 0, new byte[] { 255, 255, 255 }), new ChainItem(2, clean, new byte[] { 0, 156, 6 }), new ChainItem(3, 0, new byte[] { 255, 255, 255 }) })!;
        Assert.Equal((2u, clean, false), (t.Item, t.Palette, t.DefaultPalette)); Assert.Equal(new byte[] { 0, 156, 6 }, t.Rows);
        t = PedTint.Resolve(new[] { new ChainItem(1, 0, new byte[] { 19, 19, 19 }), new ChainItem(2, clean, new byte[] { 0, 0, 0 }) })!;
        Assert.Equal((1u, NameHash.Joaat(PedTint.DefaultPalette), true), (t.Item, t.Palette, t.DefaultPalette));
        Assert.Equal("05317603:19.19.19", t.Spec);
        Assert.Null(PedTint.Resolve(new[] { new ChainItem(1, clean, new byte[] { 0, 0, 0 }), new ChainItem(2, 0, new byte[] { 255, 255, 255 }) }));
    }

    [Fact]
    public void PedTint_ParseSpec_RoundTrip()
    {
        var p = PedTint.ParseSpec("pants_full=05317603:19.1.255")!.Value;
        Assert.Equal(("pants_full", 0x05317603u), (p.Name, p.Palette)); Assert.Equal(new byte[] { 19, 1, 255 }, p.Rows);
        Assert.Null(PedTint.ParseSpec("pants_full=05317603:19.1"));
        Assert.Null(PedTint.ParseSpec("pants_full"));
    }

    static Palette TestPalette()
    {
        int w = 64, h = 2;
        var rgba = new byte[w * h * 4];
        for (int x = 0; x < w; x++)
        {
            int o = (w + x) * 4;
            rgba[o] = (byte)(Math.Clamp(x, PedTint.Ramp.First, PedTint.Ramp.Last) - PedTint.Ramp.First);
            rgba[o + 3] = 255;
        }
        return new Palette { W = w, H = h, Rgba = rgba };
    }

    [Fact]
    public void PedTint_SampleAndBake_UseGreenAsShade()
    {
        var p = TestPalette();
        Assert.Equal(new byte[] { 0, 0, 0 }, p.Sample(1, 0));
        Assert.Equal(new byte[] { 53, 0, 0 }, p.Sample(1, 255));
        Assert.Equal(new byte[] { 27, 0, 0 }, p.Sample(1, 128));
        Assert.Equal(new byte[] { 53, 0, 0 }, p.Sample(200, 255));
        var shade = new byte[] { 255, 255, 64, 127, 255, 0, 90, 127 };
        Assert.Equal(new byte[] { 53, 0, 0, 255, 0, 0, 0, 255 }, PedTint.Bake(shade, (p, (byte)1)));
        Assert.Equal(new byte[] { 255, 255, 255, 255, 0, 0, 0, 255 }, PedTint.Bake(shade, null));
    }

    [Fact]
    public void PedTint_Untile4K_PlacesTheFirstTexels()
    {
        int w = 64, h = 64;
        var raw = new byte[w * h * 4];
        for (int i = 0; i < raw.Length; i++) raw[i] = (byte)(i / 4);
        var lin = PedTint.Untile(raw, w, h);
        byte At(int x, int y) => lin[(y * w + x) * 4];
        Assert.Equal(new byte[] { 0, 1, 2, 3, 4 }, new[] { At(0, 0), At(1, 0), At(2, 0), At(3, 0), At(0, 1) });
    }

    [Fact]
    public void Wardrobe_PickPrefersMostTexturesThenFull()
    {
        var c = new SortedDictionary<string, int>(StringComparer.Ordinal) { ["top_fr1_000_cull_00"] = 3, ["top_fr1_000_full"] = 3, ["brows_mi1_000_full"] = 1 };
        Assert.Equal("top_fr1_000_full", Wardrobe.Pick(c));
    }

    [Fact]
    public void Wardrobe_PickFor_BreaksTiesByHeadPrefixAndBodyClass()
    {
        var body = new SortedDictionary<string, int>(StringComparer.Ordinal) { ["hand_fc1_000_full"] = 2, ["hand_fr1_000_full"] = 2 };
        Assert.Equal("hand_fr1_000_full", Wardrobe.PickFor(body, "fr1", null));
        var eyes = new SortedDictionary<string, int>(StringComparer.Ordinal) { ["cs_a_head_fr1_000_eyes_full"] = 2, ["head_fr1_001_y_eyes_full"] = 2 };
        Assert.Equal("head_fr1_001_y_eyes_full", Wardrobe.PickFor(eyes, "fr1", "head_fr1_001_y_"));
    }

    [Fact]
    public void Wardrobe_Prefixes_ResolveGarmentNames()
    {
        var m = Wardrobe.Prefixes(new[] { "tanktopcasual_fr1_028_disheveled_un_cull_00", "tanktopcasual_fr1_028_disheveled_un_full" });
        Assert.Equal(("tanktopcasual_fr1_028", "tanktopcasual_fr1_028_disheveled_un_full"), m[NameHash.JoaatExact("tanktopcasual_fr1_028")]);
    }

    // ---- contra o jogo e o SixNG: guarda-roupa da Lucia (packs.rpf@63b7010) ----

    static string? S(JsonElement e, string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    static List<Variation> LuciaVariations(out JsonElement reference)
    {
        PedRef.Require("ped_variations.json");
        TestEnv.RequireDumps();
        new NamesIntegration { DumpsDir = TestEnv.DumpsDir }.Register(null!);
        var res = PedResource.Load(Path.Combine(TestEnv.GameDir, "packs.rpf"), 0x63b7010);
        var meta = Meta7a.Parse(res);
        Assert.NotNull(meta);
        var work = Vanta.Games.GTA6.Integration.Index.IndexStore.FindDir(TestEnv.DumpsDir, "texture_users.jsonl.gz", "packs.json");
        Skip.If(work is null, "texture_users.jsonl.gz and packs.json not in any index folder");
        var tuPath = Path.Combine(work!, "texture_users.jsonl.gz");
        var packs = Path.Combine(work!, "packs.json");
        var tu = TexUsers.Load(tuPath);
        var pre = Wardrobe.Prefixes(PedRef.PackDrawableNames(packs));
        var doc = JsonDocument.Parse(File.ReadAllText(PedRef.Path_("ped_variations.json")).TrimStart('\uFEFF'));
        reference = doc.RootElement.GetProperty("packs.rpf@63b7010");
        return Wardrobe.Variations(meta!, pre, tu, "packs.rpf");
    }

    [SkippableFact]
    public void Lucia_Variations_MatchSixngPedVariations()
    {
        var vs = LuciaVariations(out var reference);
        var refVars = reference.EnumerateArray().ToList();
        Assert.Equal(279, refVars.Count);
        Assert.Equal(refVars.Count, vs.Count);
        int parts = 0, tints = 0;
        var palettes = new SortedSet<string>();
        for (int i = 0; i < vs.Count; i++)
        {
            var v = vs[i]; var r = refVars[i];
            Assert.Equal(S(r, "id"), v.Id);
            var items = r.GetProperty("items").EnumerateArray().ToList();
            Assert.Equal(items.Count, v.Parts.Count);
            for (int k = 0; k < items.Count; k++)
            {
                var p = v.Parts[k]; var it = items[k];
                string at = $"variacao {v.Id} item {p.Item}";
                Assert.True(S(it, "item") == p.Item, at);
                Assert.True(S(it, "category") == p.Category, $"{at}: category {S(it, "category")} x {p.Category}");
                Assert.True(S(it, "drawable") == p.Drawable, $"{at}: drawable {S(it, "drawable")} x {p.Drawable}");
                Assert.True(S(it, "named") == p.Named, $"{at}: named");
                Assert.True(S(it, "guid") == p.Guid, $"{at}: guid");
                Assert.True(S(it, "layer") == p.Layer, $"{at}: layer");
                Assert.True(S(it, "preset") == p.Preset, $"{at}: preset");
                Assert.True(S(it, "state") == p.State, $"{at}: state {S(it, "state")} x {p.State}");
                Assert.True(S(it, "hair_preset") == p.HairPreset, $"{at}: hair_preset");
                Assert.True(S(it, "colour_tag") == p.ColourTag, $"{at}: colour_tag");
                Assert.True(S(it, "name") == p.Name, $"{at}: name");
                // tint
                if (it.TryGetProperty("tint", out var t))
                {
                    Assert.NotNull(p.Tint);
                    Assert.Equal(S(t, "spec"), p.Tint!.Spec);
                    Assert.Equal(S(t, "palette_name"), p.Tint.PaletteName);
                    Assert.Equal(S(t, "from_item"), p.Tint.FromItem);
                    Assert.Equal(t.GetProperty("default_palette").GetBoolean(), p.Tint.DefaultPalette);
                    tints++; palettes.Add(p.Tint.Palette);
                }
                else Assert.Null(p.Tint);
                // skins, estados, mascaras, tags
                var skins = it.TryGetProperty("skins", out var sk) ? sk.EnumerateArray().Select(a => (a[0].GetString(), a[1].GetString())).ToList() : new();
                Assert.True(skins.SequenceEqual(p.Skins.Select(s => ((string?)s.Albedo, (string?)s.Normal))), $"{at}: skins");
                var sg = it.TryGetProperty("state_guids", out var sgs) ? sgs.EnumerateArray().Select(a => (a[0].GetString(), a[1].GetString())).ToList() : new();
                Assert.True(sg.SequenceEqual(p.StateGuids.Select(s => ((string?)s.State, (string?)s.Guid))), $"{at}: state_guids");
                var hides = it.TryGetProperty("hides", out var hd) ? hd.EnumerateArray().Select(a => (a[0].GetString(), a[1].GetString())).ToList() : new();
                Assert.True(hides.SequenceEqual(p.Hides.Select(s => ((string?)s.Layer, (string?)s.Mask))), $"{at}: hides");
                var tags = it.TryGetProperty("tags", out var tg) ? tg.EnumerateObject().ToDictionary(x => x.Name, x => x.Value.EnumerateArray().Select(y => y.GetString()!).ToList()) : new();
                Assert.True(tags.Keys.OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(p.Tags.Keys), $"{at}: tag keys [{string.Join(",", tags.Keys.OrderBy(x => x, StringComparer.Ordinal))}] x [{string.Join(",", p.Tags.Keys)}]");
                foreach (var (key, words) in tags) Assert.True(words.SequenceEqual(p.Tags[key]), $"{at}: tag {key}");
                parts++;
            }
            // `tints` da variacao: <drawable>=<spec>, separados por virgula
            var want = S(r, "tints") ?? "";
            var got = string.Join(",", v.Parts.Where(p => p.Tint is not null && p.Drawable is not null).Select(p => $"{p.Drawable}={p.Tint!.Spec}"));
            Assert.Equal(want, got);
        }
        Assert.Equal(2393, parts);
        Assert.Equal(713, tints);
        Assert.Equal(9, palettes.Count);
        Assert.Contains("05317603", palettes);
    }

    [SkippableFact]
    public void Lucia_Outfit_CountAndFirstOutfit_MatchSixngPedLook()
    {
        var vs = LuciaVariations(out var reference);
        using var look = PedRef.Json("ped_look.json");
        var outfits = look.RootElement.GetProperty("look").GetProperty("outfits").EnumerateArray().ToList();
        Assert.Equal(272, outfits.Count);
        var byId = vs.ToDictionary(v => v.Id);
        // cada outfit do ped-look e uma variacao do guarda-roupa; as pecas de roupa tem o mesmo tint
        int checkedParts = 0;
        foreach (var o in outfits.Take(40))
        {
            var id = S(o, "id")!;
            Assert.True(byId.ContainsKey(id), $"outfit {id} sem variacao");
            var parts = byId[id].Parts.ToDictionary(p => p.Item, p => p);
            foreach (var lp in o.GetProperty("parts").EnumerateArray())
            {
                var item = S(lp, "item")!;
                if (!parts.TryGetValue(item, out var p)) continue; // o look junta tambem as variacoes incluidas (cabeca, corpo)
                if (lp.TryGetProperty("tint", out var t)) Assert.Equal(S(t, "spec"), p.Tint?.Spec);
                Assert.Equal(S(lp, "preset"), p.Preset);
                checkedParts++;
            }
        }
        Assert.True(checkedParts > 100, $"pecas conferidas: {checkedParts}");
    }
}




