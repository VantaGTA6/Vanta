using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.Integration.Ped;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Ped;

/// <summary>Characters the outfit list does not have under their own name: where their clothes and faces come from (synthetic).</summary>
[Trait("Category", "Ped")]
public class PedLinksTests
{
    static PedModelTable Table()
    {
        var t = new PedModelTable();
        t.ByModel[NameHash.Joaat("cs_nate_real")] = new PedModelRow(100, new() { (1, 1, 1f) });
        t.ByModel[NameHash.Joaat("player_story000_00")] = new PedModelRow(200, new() { (2, 1, 0.942f) });
        t.ByModel[NameHash.Joaat("cs_chuck")] = new PedModelRow(300, new() { (3, 1, 1f) });
        t.Heads[NameHash.Joaat("cs_nate_head_mb1_cau_000_m_full")] = new() { 100 };
        t.Aliases[NameHash.Joaat("lucia")] = new() { NameHash.Joaat("player_story000_00") };
        return t;
    }

    [Fact]
    public void Source_FollowsHeadThenNameThenOwnParts()
    {
        var t = Table();
        NativePedSource Of(string model, params string[] own) => PedLinks.Source(t, model, own);
        Assert.Equal(NativePedSource.OutfitList, Of("cs_chuck", "cs_chuck_head_mr1_cau_000_m_full"));
        Assert.Equal(NativePedSource.SharedWardrobe, Of("cs_nate", "cs_nate_head_mb1_cau_000_m_full"));
        Assert.Equal(NativePedSource.SharedWardrobe, Of("cs_lucia", "cs_lucia_head_fr1_lat_000_m_full"));
        Assert.Equal(NativePedSource.SharedWardrobe, Of("hc_cs_chuck", "hc_cs_chuck_head_mr1_cau_000_m"));
        Assert.Equal(NativePedSource.SharedWardrobe, Of("u_m_m_chuck", "u_m_m_chuck_head_mr1_cau_000_m"));
        Assert.Equal(NativePedSource.OwnParts, Of("cs_ghost", "cs_ghost_head_mr1_cau_000_o_full", "cs_ghost_jacketsuit_mr1_000_regular", "cs_ghost_pantschinos_mr1_000_regular"));
        Assert.Equal(NativePedSource.HeadOnly, Of("cs_vern", "cs_vern_head_mr1_cau_000_o_full"));
        Assert.Equal(200ul, PedLinks.SamePerson(t, "cs_lucia")!.Value.Row.Resource);
    }

    [Fact]
    public void WearOwnHead_ReplacesHeadAndEyesOnly()
    {
        var look = new Look { Outfits = { new LookOutfit { Parts = {
            new LookPart { Slot = "head", Drawable = "player_head", Skins = { ("1", "0") } }, new LookPart { Slot = "eyes", Drawable = "player_eyes" },
            new LookPart { Slot = "top", Drawable = "shirt" } } } } };
        var own = new HashSet<string> { "cs_lucia_head_fr1_lat_000_m_full", "cs_lucia_head_fr1_lat_000_m_eyes_full" };
        Assert.Equal(("cs_lucia_head_fr1_lat_000_m_full", "player_head"), PedLinks.WearOwnHead(look, own));
        Assert.Equal(new[] { "cs_lucia_head_fr1_lat_000_m_full", "cs_lucia_head_fr1_lat_000_m_eyes_full", "shirt" }, look.Outfits[0].Parts.Select(p => p.Drawable));
        Assert.Empty(look.Outfits[0].Parts[0].Skins);
    }

    [Fact]
    public void OwnLook_DressesOnlyWithClothes()
    {
        bool Exists(string n) => n is "hand_mr1_000_full" or "feet_mr1_000_full";
        var ghost = PedLinks.OwnLook("cs_ghost", new[] { "cs_ghost_head_mr1_cau_000_o_full", "cs_ghost_head_mr1_cau_000_o_eyes_full", "cs_ghost_jacketsuit_mr1_000_regular",
            "cs_ghost_pantschinos_mr1_000_regular", "cs_ghost_pantschinos_mr1_000_regular_cull" }, Exists)!;
        Assert.Equal(new[] { "body lower", "body upper", "bottom", "eyes", "head", "outer" }, ghost.Outfits[0].Parts.Select(p => p.Slot).OrderBy(s => s, StringComparer.Ordinal));
        var vern = PedLinks.OwnLook("cs_vern", new[] { "cs_vern_head_mr1_cau_000_o_full" }, Exists)!;
        Assert.Single(vern.Outfits[0].Parts);
        Assert.Null(PedLinks.OwnLook("x_y", new[] { "x_y_shirt_mr1_000" }, Exists));
    }

    [Fact]
    public void HeadSkins_OwnFaceFirstThenTheSameKind()
    {
        var names = new[] { "cs_ali_head_mr1_afr_000_y_full", "cs_bob_head_mr1_afr_000_o_full", "cs_eve_head_fr1_lat_000_m_full" }.ToDictionary(NameHash.Joaat);
        var t = new HeadSkins();
        ulong i = 10;
        foreach (var h in names.Keys) t.Add(names, h, new FaceSkin(i++, 0));
        string path = Path.Combine(Path.GetTempPath(), $"vanta_faces_{Guid.NewGuid():N}.json");
        try
        {
            t.Save(path);
            var r = HeadSkins.Load(path);
            Assert.Equal((new FaceSkin(10, 0), true), r.Choose("cs_ali_head_mr1_afr_000_y_full", _ => true)!.Value);
            Assert.Equal((new FaceSkin(11, 0), false), r.Choose("hc_x_head_mr1_afr_003_o", _ => true)!.Value);
            Assert.Equal((new FaceSkin(12, 0), false), r.Choose("hc_x_head_fr1_cau_003_o", _ => true)!.Value);
            Assert.Null(r.Choose("hc_x_head_fr1_cau_003_o", _ => false));
        }
        finally { File.Delete(path); }
        Assert.Equal(("fo1", 'm'), HeadSkins.CodeOf("a_head_base_fo1_000_m_full"));
    }
}
