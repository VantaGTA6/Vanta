using System;
using System.IO;
using System.Linq;
using Vanta.Games.GTA6.Integration.Index;
using Vanta.Games.GTA6.Integration.Weapons;
using Vanta.Games.GTA6.RPF9;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Weapons;

/// <summary>
/// Weapon assembly on the real game (skipped without GTA6_GAME_DIR and the data.rpf index). Names come from the entries
/// of the index tree, as in the Explorer.
/// </summary>
public class WeaponRealDataTests
{
    static WeaponLoader Loader()
    {
        TestEnv.RequireGame();
        string index = IndexStore.FindDir(TestEnv.DumpsDir, "data.json");
        Skip.If(index == null, "No archive index of data.rpf (build the index).");
        var rpf = new Rpf9File(Path.Combine(TestEnv.GameDir, "data.rpf"), "data.rpf") { IsConsoleTiled = true };
        var previous = Rpf9File.TocProvider;
        try
        {
            Rpf9File.TocProvider = new ArchiveIndexTree(new[] { index }, null);
            rpf.ReadStructure();
        }
        finally { Rpf9File.TocProvider = previous; }
        return WeaponLoader.TryCreate(new[] { rpf }, out var why) ?? throw new SkipException(why);
    }

    [SkippableFact]
    public void Kozlov_rifle_assembles_from_its_parts()
    {
        var l = Loader();
        Assert.Contains(l.Weapons(), w => w.Model == "w_ar_kozlov_01" && w.Lods == 3 && w.Parts.Count > 20);
        var s = new Gta6WeaponSession(l, "w_ar_kozlov_01");
        var (pack, report) = s.Build();
        Assert.NotNull(pack?.Piece);
        string[] expected = { "WAP_Receiver", "WAP_Barrel", "WAP_Mag", "WAP_Stock", "WAP_Pgrip", "WAP_Trigger", "WAP_Handguard", "WAP_Muzzle" };
        foreach (var key in expected)
            Assert.True(s.Sockets.Any(v => v.Key == key && v.Chosen.Length > 0), $"{key} empty:\n{report}");
        Assert.DoesNotContain("[forced]", report);
        Assert.Contains("placeholder shell hidden", report);

        // an optic on the dustcover's rail: the scope fits by alias
        var rail = s.Sockets.First(v => v.Key.StartsWith("WAP_Rail_Optics"));
        Assert.Contains("w_at_optic_scope_01", rail.Candidates);
        s.Choose(rail.Key, "w_at_optic_scope_01");
        (_, report) = s.Build();
        Assert.Contains("w_at_optic_scope_01 (AAP_Scope) on WAP_Rail_Optics", report);
    }

    [SkippableFact]
    public void Klose_pistol_assembles_on_its_frame_and_suppressor_replaces_the_muzzle()
    {
        var l = Loader();
        var s = new Gta6WeaponSession(l, "w_pi_klose_01");
        var (_, report) = s.Build();
        foreach (var key in new[] { "WAP_Frame", "WAP_Slide", "WAP_Barrel", "WAP_Mag" })
            Assert.True(s.Sockets.Any(v => v.Key == key && v.Chosen.Length > 0), $"{key} empty:\n{report}");
        var muzzle = s.Sockets.First(v => v.Key == "WAP_Muzzle");
        Assert.Contains("w_at_pi_suppressor_01", muzzle.Candidates);
        s.Choose("WAP_Muzzle", "w_at_pi_suppressor_01");
        (_, report) = s.Build();
        Assert.Contains("w_at_pi_suppressor_01 (AAP_Suppressor) on WAP_Muzzle", report);
    }

    [SkippableFact]
    public void Knife_keeps_its_own_model()
    {
        var l = Loader();
        var (pack, report) = new Gta6WeaponSession(l, "w_me_knife_01").Build();
        Assert.NotNull(pack?.Piece);
        Assert.DoesNotContain("shell hidden", report);
    }

    [SkippableFact]
    public void Assembled_rifle_exports_a_rigged_glb()
    {
        var l = Loader();
        var dir = Path.Combine(Path.GetTempPath(), "vanta_weapon_" + Guid.NewGuid().ToString("N"));
        try
        {
            var report = new Gta6WeaponSession(l, "w_ar_kozlov_01").Export(dir);
            var glb = Path.Combine(dir, "w_ar_kozlov_01", "w_ar_kozlov_01.glb");
            Assert.True(File.Exists(glb), report);
            var bytes = File.ReadAllBytes(glb);
            Assert.Equal(0x46546C67u, BitConverter.ToUInt32(bytes, 0));
            Assert.Contains("joints", report);
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }
}
