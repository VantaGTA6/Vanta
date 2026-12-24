using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Vanta.Games.GTA6.Integration.Ped;
using Vanta.Games.GTA6.RPF9;
using Xunit;
using Xunit.Abstractions;

namespace Vanta.Games.GTA6.Integration.Tests.Ped;

/// <summary>The clothes and face editor: the game's variants of a part, own colours, heads with their eyes and skin, and saved looks.</summary>
public class PedEditorTests
{
    readonly ITestOutputHelper _out;
    public PedEditorTests(ITestOutputHelper o) => _out = o;

    static LookPart Part(string slot, string drawable, string? tag, byte[]? colour = null) => new() { Slot = slot, Drawable = drawable, ColourTag = tag, Colour = colour };

    static GarmentTable Table() => GarmentTable.Build(new[] { "a", "missing", "b" }, m => m == "missing" ? throw new KeyNotFoundException() : new Look
    {
        Model = m,
        Outfits =
        {
            new LookOutfit { Parts = { Part("head", m == "a" ? "x_head_mr1_afr_000_m_full" : "x_head_mr1_cau_000_m_full", null), Part("top", "Shirt_mr1_000_full", m == "a" ? "blue" : "red", new byte[] { 1, 2, 3 }) } },
            new LookOutfit { Parts = { Part("top", "shirt_mr1_000_full", "red", new byte[] { 1, 2, 3 }) } },
        },
    });

    [Fact]
    public void Garments_KeepEachWayOfWearing_MostWornFirst()
    {
        var t = Table();
        var ways = t.Of("SHIRT_mr1_000_full");
        Assert.Equal(new[] { "red", "blue" }, ways.Select(w => w.Part.ColourTag));
        Assert.Equal(new[] { 3, 1 }, ways.Select(w => w.Outfits));
        Assert.Equal(new[] { "a", "b" }, ways[0].Models);
        Assert.Equal(new[] { "mr1_cau" }, ways[0].HeadCodes);
        Assert.Empty(t.Of("nothing"));
    }

    [Fact]
    public void Garments_AreTheSameAfterSaving()
    {
        var path = Path.Combine(Path.GetTempPath(), $"vanta_garments_{Guid.NewGuid():N}.json");
        try
        {
            var t = Table();
            t.ByDrawable["shirt_mr1_000_full"][0].Part.Skins.Add(("0a", "0b"));
            t.ByDrawable["shirt_mr1_000_full"][0].Part.Hides.Add(("layer", "ff"));
            t.Save(path);
            var w = GarmentTable.Load(path).Of("shirt_mr1_000_full")[0];
            Assert.Equal(("0a", "0b"), w.Part.Skins.Single());
            Assert.Equal(("layer", "ff"), w.Part.Hides.Single());
            Assert.Equal(new byte[] { 1, 2, 3 }, w.Part.Colour);
            Assert.Equal(3, w.Outfits);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Dye_KeepsLightAndDark_AndTransparency()
    {
        var p = new SurfaceColours.Pixels(2, 1, new byte[] { 50, 50, 50, 255, 150, 150, 150, 100 });
        var d = SurfaceColours.Dye(p, new byte[] { 200, 100, 0 }).Rgba;
        Assert.True(d[0] < 200 && d[4] > 200, $"{d[0]} {d[4]}");
        Assert.Equal(0, d[2]);
        Assert.Equal(new byte[] { 255, 100 }, new[] { d[3], d[7] });
        Assert.InRange(d[0] / (float)d[1], 1.9f, 2.1f);
    }

    [SkippableFact]
    public void Editor_VariantsColoursHeadAndSavedLook_WithTheGame()
    {
        TestEnv.RequireGame();
        var idx = Vanta.Games.GTA6.Integration.Index.IndexStore.FindDir(TestEnv.DumpsDir, "packs.json");
        Skip.If(idx == null, "archive index not built");
        var loader = NativePedLoader.TryCreate(TestEnv.GameDir, idx, TestEnv.OpenArchive("packs.rpf"), out var why)!;
        Skip.If(loader == null, why);
        var s = new Gta6NativePedSession(loader!, null!, "player_story000_00") { ShowHair = false };
        _out.WriteLine(string.Join(", ", s.Slots().Select(x => $"{x} {s.DrawablesOf(x).Count}")));
        Assert.Contains("top", s.Slots());
        Assert.Contains("feet", s.Slots());
        foreach (var (p, k) in s.Parts.Select((p, k) => (p, k))) _out.WriteLine($"{p.Slot} {p.Drawable}: wears {s.VariantOf(k)} of {string.Join(" | ", s.Variants(k).Take(4).Select(v => v.Label))}");

        // skins name both pictures even without a names dictionary, and the outfit's own parts are among the variants
        Assert.Contains(loader!.Garments!.ByDrawable.Values.SelectMany(v => v), v => v.Part.Skins.Any(k => k.Normal != "0"));
        Assert.All(Enumerable.Range(0, s.Parts.Count).Where(k => s.Variants(k).Count > 0 && !s.Parts[k].Slot.StartsWith("body")), k => Assert.True(s.VariantOf(k) >= 0, s.Parts[k].Drawable));

        // a part of the game with more than one variant
        int i = Enumerable.Range(0, s.Parts.Count).First(k => s.Variants(k).Count > 1);
        int worn = s.VariantOf(i), other = worn == 0 ? 1 : 0;
        s.SetVariant(i, other);
        Assert.Equal(other, s.VariantOf(i));
        s.SetDye(i, new byte[] { 10, 200, 30 });
        Assert.Equal(new byte[] { 10, 200, 30 }, s.Parts[i].Dye);
        s.Parts[^1].Enabled = false;

        // another head brings its eyes
        int h = s.Parts.ToList().FindIndex(p => p.Slot == "head");
        var head = s.Alternatives(h).First(n => n.Contains("_afr_") && n.EndsWith("_m_full") && loader!.HasDrawable(n[..^5] + "_eyes_full"));
        s.ReplacePart(h, head);
        Assert.Equal(head[..^5] + "_eyes_full", s.Parts.First(p => p.Slot == "eyes").Drawable);

        var path = Path.Combine(Path.GetTempPath(), $"vanta_look_{Guid.NewGuid():N}.vantalook");
        try
        {
            s.SaveLook(path);
            var back = Gta6NativePedSession.OpenLook(loader!, null!, path);
            Assert.Equal(s.Model, back.Model);
            Assert.Equal(s.Parts.Select(p => (p.Slot, p.Drawable, p.Origin, p.Enabled)), back.Parts.Select(p => (p.Slot, p.Drawable, p.Origin, p.Enabled)));
            Assert.Equal(new byte[] { 10, 200, 30 }, back.Parts[i].Dye);
            var (pack, report) = back.Build();
            Assert.NotEmpty(pack.Pieces);
            Assert.Contains(head, report);
            File.WriteAllText(path, "{}");
            Assert.Throws<InvalidDataException>(() => Gta6NativePedSession.OpenLook(loader!, null!, path));
        }
        finally { File.Delete(path); }
    }
}
