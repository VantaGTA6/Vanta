using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.Integration.Ped;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Ped;

public class PedLookTests
{
    // ---- sem jogo (vetores dos testes de pedlook.rs) ----

    [Fact]
    public void SlotsAndWords()
    {
        Assert.Equal("hairdreadlocks", PedLook.ItemWord("cs_ali_hairdreadlocks_fr1_000_curly_l05_f02_sb_n_full"));
        Assert.Equal("eyes", PedLook.SlotOfDrawable("cs_ali_head_fr1_afr_000_m_eyes_full"));
        Assert.Equal("head", PedLook.SlotOfDrawable("cs_ali_head_fr1_afr_000_m_full"));
        Assert.Equal("body upper", PedLook.SlotOfDrawable("hand_fr1_000_full"));
        Assert.Equal("body lower", PedLook.SlotOfDrawable("feet_fr1_000_full"));
        Assert.Equal("outer", PedLook.SlotOfDrawable("jackettrack_fr1_001_regular_h_hl_long_full"));
        Assert.Equal("feet", PedLook.SlotOfDrawable("shoessneakers_fr1_031_mid_fh_full"));
        Assert.Equal("teeth accessory", PedLook.SlotOfDrawable("teethaccsgrills_mr1_004_regular_ws00_full"));
        Assert.Equal("teeth", PedLook.SlotOfDrawable("teethmodular_mr1_000_regular_ws00_full"));
        Assert.Equal("bracelet", PedLook.SlotOfDrawable("braceletchain_fr1_004_small_ws00_full"));
        Assert.Equal("top", PedLook.SlotOfDrawable("brabalcony_fr1_000_regular_ws00_full"));
        Assert.Equal("brows", PedLook.SlotOfDrawable("browsangle_fr1_000_medium_n_full"));
        Assert.True(PedLook.IsStrandWord("hairafro") && !PedLook.IsStrandWord("hand"));
        Assert.Equal("jacket track", PedLook.Pretty("jackettrack"));
        Assert.Equal("tshirt crewneck", PedLook.Pretty("tshirtcrewneck"));
    }

    [Fact]
    public void SwimwearAndGarmentCategories()
    {
        Assert.Equal("full", PedLook.SlotOfDrawable("swimsuitplunge_fr1_000_slim_full"));
        Assert.Equal("full", PedLook.SlotOfDrawable("bodysuitbaby_mi1_000_regular_full"));
        Assert.Equal("bottom", PedLook.SlotOfDrawable("basebottomssports_fr1_000_slim_full"));
        Assert.Equal("shoes", PedLook.GarmentCategory("d7c6badd"));
        Assert.Equal("skirts", PedLook.GarmentCategory("skirts"));
        Assert.Null(PedLook.GarmentCategory("864b03ae"));
    }

    [Fact]
    public void Choose_PrefersNameThenFit()
    {
        var p = new Part { Item = "1" };
        p.Candidates["hand_fc1_000_full"] = 3;
        p.Candidates["hand_fr1_000_full"] = 3;
        p.Candidates["hand_fr1_000_nude_cull"] = 3;
        p.Candidates["hand_fr1_000_tshirt_a02"] = 3;
        Assert.Equal("hand_fr1_000_nude_cull", PedLook.Choose(p, "fr1", _ => true)!.Value.Name);
        Assert.Equal("hand_fr1_000_full", PedLook.Choose(p, "fr1", n => !n.Contains("_cull"))!.Value.Name);
        p.Named = "x_head_fr1_000_full";
        Assert.Equal(("x_head_fr1_000_full", "name"), PedLook.Choose(p, "fr1", _ => true)!.Value);
        var h = new Part { Item = "2" };
        h.Candidates["browsflat_mi1_000_short_n_full"] = 2;
        Assert.Null(PedLook.Choose(h, "fr1", _ => true));
    }

    [Fact]
    public void AssetTable_PrefersTheFitThenTheCount()
    {
        var t = new AssetDrawables();
        t.ByGuid["ab"] = new() { ("shoes_mr1_000_low_fh_full", 9), ("shoes_fr1_000_low_fh_full", 2), ("shoes_fr1_001_low_fh_full", 5), ("gone_fr1_000_full", 50) };
        Func<string, bool> exists = n => !n.StartsWith("gone");
        Assert.Equal("shoes_fr1_001_low_fh_full", t.Pick("ab", "fr1", exists));
        Assert.Equal("shoes_mr1_000_low_fh_full", t.Pick("ab", null, exists));
        Assert.Null(t.Pick("cd", "fr1", exists));
    }

    [Fact]
    public void OutfitPrefix_AndHairStates()
    {
        Assert.Equal("cs_ali", PedLook.OutfitPrefix("cs_ali_head_fr1_000_full"));
        Assert.Null(PedLook.OutfitPrefix("tshirtcrewneck_mr1_000_full"));
        Assert.Equal(new[] { "hathairalt" }, PedLook.HairStatesUnder("hatflatcap"));
        Assert.Equal(new[] { "helmethairalt", "hairhidden" }, PedLook.HairStatesUnder("helmetfull"));
    }

    // ---- Lucia (player_story000_00): todos os 272 outfits contra `sixng ped-look` ----

    static string? S(JsonElement e, string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    internal static Look LuciaLook(out List<Variation> variations)
    {
        TestEnv.RequireGame();
        PedRef.Require("ped_look.json");
        new NamesIntegration { DumpsDir = TestEnv.DumpsDir }.Register(null!);
        var work = Path.GetFullPath(Path.Combine(TestEnv.DumpsDir, "..", "..", "tools", "SixNG", "work", "index"));
        foreach (var f in new[] { "texture_users.jsonl.gz", "packs.json", "ped_models.json", "material_presets.json", "data.json" })
            Skip.IfNot(File.Exists(Path.Combine(work, f)), $"Indice do SixNG ausente: {f}");
        var ped = new PedIntegration { GameDir = TestEnv.GameDir, DumpsDir = TestEnv.DumpsDir, IndexDir = work };
        ped.Register(null!);
        variations = new List<Variation>();
        return ped.LoadLook("player_story000_00");
    }
    [SkippableFact]
    public void Lucia_AllOutfits_MatchSixngPedLook()
    {
        var look = LuciaLook(out _);
        using var doc = PedRef.Json("ped_look.json");
        var r = doc.RootElement.GetProperty("look");
        Assert.Equal(S(r, "fit"), look.Fit);
        Assert.Equal(S(r, "resource"), look.Resource);
        var outs = r.GetProperty("outfits").EnumerateArray().ToList();
        Assert.Equal(272, outs.Count);
        Assert.Equal(outs.Count, look.Outfits.Count);
        int parts = 0, withTint = 0, withPreset = 0;
        for (int i = 0; i < outs.Count; i++)
        {
            var o = outs[i]; var m = look.Outfits[i];
            string at = $"outfit {i} {m.Id}";
            Assert.True(S(o, "id") == m.Id, $"{at}: id");
            Assert.True(S(o, "label") == m.Label, $"{at}: label '{S(o, "label")}' x '{m.Label}'");
            Assert.True(S(o, "outfit_type") == m.OutfitType, $"{at}: outfit_type");
            Assert.True(S(o, "body_shape") == m.BodyShape, $"{at}: body_shape");
            var ps = o.GetProperty("parts").EnumerateArray().ToList();
            Assert.True(ps.Count == m.Parts.Count, $"{at}: partes {ps.Count} x {m.Parts.Count}");
            for (int k = 0; k < ps.Count; k++)
            {
                var p = ps[k]; var q = m.Parts[k];
                string pt = $"{at} parte {k} {S(p, "drawable")}";
                Assert.True(S(p, "slot") == q.Slot, $"{pt}: slot");
                Assert.True(S(p, "drawable") == q.Drawable, $"{pt}: drawable x {q.Drawable}");
                Assert.True(S(p, "item") == q.Item || (S(p, "item") is null && q.Item == ""), $"{pt}: item");
                Assert.True(S(p, "found_by") == q.FoundBy, $"{pt}: found_by {S(p, "found_by")} x {q.FoundBy}");
                Assert.True(S(p, "guid") == q.Guid, $"{pt}: guid");
                Assert.True(S(p, "preset") == q.Preset, $"{pt}: preset");
                Assert.True(S(p, "category") == q.Category, $"{pt}: category");
                Assert.True(S(p, "layer") == q.Layer, $"{pt}: layer");
                Assert.True(S(p, "colour_tag") == q.ColourTag, $"{pt}: colour_tag");
                Assert.True(S(p, "hair_preset") == q.HairPreset, $"{pt}: hair_preset");
                Assert.True(S(p, "hair_state") == q.HairState, $"{pt}: hair_state");
                Assert.True((p.TryGetProperty("strands", out var sv) && sv.GetBoolean()) == q.Strands, $"{pt}: strands");
                if (p.TryGetProperty("tint", out var t)) { Assert.Equal(S(t, "spec"), q.Tint?.Spec); withTint++; } else Assert.Null(q.Tint);
                var pc = p.TryGetProperty("preset_colours", out var pcs) ? pcs.EnumerateArray().Select(a => a.ValueKind == JsonValueKind.Null ? null : a.EnumerateArray().Select(x => (byte)x.GetInt32()).ToArray()).ToList() : new List<byte[]?>();
                Assert.True(pc.Count == q.PresetColours.Count, $"{pt}: preset_colours n");
                for (int s = 0; s < pc.Count; s++) Assert.True((pc[s] is null && q.PresetColours[s] is null) || (pc[s] is not null && q.PresetColours[s] is not null && pc[s]!.SequenceEqual(q.PresetColours[s]!)), $"{pt}: preset_colours[{s}]");
                if (pc.Count > 0) withPreset++;
                var tr = p.TryGetProperty("tex_remap", out var trs) ? trs.EnumerateArray().Select(a => (a[0].GetString(), a[1].GetString())).ToList() : new();
                Assert.True(tr.SequenceEqual(q.TexRemap.Select(x => ((string?)x.Old, (string?)x.New))), $"{pt}: tex_remap");
                var hides = p.TryGetProperty("hides", out var hd) ? hd.EnumerateArray().Select(a => (a[0].GetString(), a[1].GetString())).ToList() : new();
                Assert.True(hides.SequenceEqual(q.Hides.Select(x => ((string?)x.Layer, (string?)x.Mask))), $"{pt}: hides");
                parts++;
            }
            var un = o.TryGetProperty("unresolved", out var us) ? us.EnumerateArray().Select(x => x.GetString()!).ToList() : new();
            Assert.True(un.SequenceEqual(m.Unresolved), $"{at}: unresolved");
            var ns = o.TryGetProperty("not_shown", out var nss) ? nss.EnumerateArray().Select(x => x.GetString()!).ToList() : new();
            Assert.True(ns.SequenceEqual(m.NotShown), $"{at}: not_shown");
        }
        Assert.Equal(4133, parts);
        Assert.Equal(969, withTint);
        Assert.True(withPreset > 0);
    }
}


