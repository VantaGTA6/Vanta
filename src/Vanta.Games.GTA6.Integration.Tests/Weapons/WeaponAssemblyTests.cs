using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Vanta.Games.GTA6.Integration.Weapons;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Weapons;

/// <summary>Weapon catalog, socket matching and assembly on synthetic models (no game files).</summary>
public class WeaponAssemblyTests
{
    static Gta6DecodedSkeleton Skeleton(params (string Name, int Parent, Vector3 Pos)[] bones)
    {
        var sk = new Gta6DecodedSkeleton { Name = "sk" };
        for (int i = 0; i < bones.Length; i++)
            sk.Bones.Add(new Gta6DecodedBone { Index = i, Name = bones[i].Name, Hash32 = (uint)(0x1000 + i), Tag16 = (ushort)(100 + i), ParentIndex = bones[i].Parent, Position = bones[i].Pos });
        return sk;
    }

    /// <summary>One triangle around the origin, every vertex on <paramref name="joint"/>.</summary>
    static Gta6DecodedDrawable Model(string name, Gta6DecodedSkeleton sk, int joint, ushort shader = 0)
    {
        var d = new Gta6DecodedDrawable { Name = name, Skeleton = sk };
        var j = new ushort[12]; var w = new byte[12];
        for (int v = 0; v < 3; v++) { j[v * 4] = (ushort)joint; w[v * 4] = 255; }
        d.Geometries.Add(new Gta6DecodedGeometry
        {
            Name = name + "_g0", ShaderIndex = shader,
            Positions = new[] { Vector3.Zero, new Vector3(0.01f, 0, 0), new Vector3(0, 0, 0.01f) },
            Normals = new[] { Vector3.UnitY, Vector3.UnitY, Vector3.UnitY },
            Indices = new ushort[] { 0, 1, 2 }, HasSkinning = true, Joints0 = j, Weights0 = w,
        });
        d.ShaderSamplers[shader] = new Dictionary<int, ulong> { [0] = 0xABCDEFul + shader };
        return d;
    }

    static Gta6DecodedDrawable Base() => Model("w_ar_test_01", Skeleton(("Wpn_Root", -1, Vector3.Zero), ("WAP_Receiver", 0, new Vector3(-0.1f, 0, 0.05f)), ("Wpn_Main", 0, Vector3.Zero)), 0);
    static Gta6DecodedDrawable Receiver() => Model("w_ar_test_01_receiver_01", Skeleton(("AAP_Receiver", -1, Vector3.Zero), ("WAP_Mag", 0, new Vector3(0.1f, 0, -0.02f)), ("WAP_Barrel", 0, new Vector3(0.2f, 0, 0))), 0);
    static Gta6DecodedDrawable Mag() => Model("w_ar_test_01_mag_01", Skeleton(("AAP_Mag", -1, Vector3.Zero), ("Wpn_LOC_Mag", 0, Vector3.Zero), ("Wpn_Anim_Mag", 1, new Vector3(0, 0, -0.01f))), 2);
    static Gta6DecodedDrawable Barrel() => Model("w_ar_test_01_barrel_01", Skeleton(("AAP_Barrel", -1, Vector3.Zero), ("WAP_Muzzle", 0, new Vector3(0.3f, 0, 0))), 0);
    static Gta6DecodedDrawable Suppressor() => Model("w_at_suppressor_01", Skeleton(("AAP_Suppressor", -1, Vector3.Zero), ("Wpn_VFX_Muzzle", 0, new Vector3(0.14f, 0, 0))), 0);

    [Fact]
    public void Catalog_groups_parts_under_their_weapon_and_keeps_siblings_apart()
    {
        var names = new[]
        {
            "w_ar_kozlov_01", "w_ar_kozlov_01_hi", "w_ar_kozlov_01_mid", "w_ar_kozlov_01_mag_01", "w_ar_kozlov_01_mag_01_hi",
            "w_ar_kozlov_01_barrel_02", "w_pi_klose_01", "w_pi_klose_01_slide_02", "w_pi_klose_01_slide_02_cover",
            "w_me_knife_01", "w_me_knife_02", "w_ex_grenade_01", "w_ex_grenade_body_01", "w_ex_grenade_safetypin_01",
            "w_rv_hawklittle_01", "w_rv_hawklittle_02", "w_rv_hawklittle_02_barrel_01",
            "w_at_optic_scope_01", "w_ammo_556mm_01", "w_preset_rifle_assault_01", "w_lr_speargun", "w_lr_speargun_spear",
        };
        var weapons = WeaponCatalog.Weapons(names).ToDictionary(w => w.Model);
        Assert.Equal(new[] { "w_ar_kozlov_01", "w_ex_grenade_01", "w_lr_speargun", "w_me_knife_01", "w_me_knife_02", "w_pi_klose_01", "w_rv_hawklittle_01", "w_rv_hawklittle_02" },
            weapons.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());
        Assert.Equal(new[] { "w_ar_kozlov_01_barrel_02", "w_ar_kozlov_01_mag_01" }, weapons["w_ar_kozlov_01"].Parts);
        Assert.Equal(3, weapons["w_ar_kozlov_01"].Lods);
        Assert.Equal(new[] { "w_pi_klose_01_slide_02", "w_pi_klose_01_slide_02_cover" }, weapons["w_pi_klose_01"].Parts);
        Assert.Equal(new[] { "w_ex_grenade_body_01", "w_ex_grenade_safetypin_01" }, weapons["w_ex_grenade_01"].Parts);
        Assert.Empty(weapons["w_me_knife_01"].Parts);
        Assert.Equal(new[] { "w_rv_hawklittle_02_barrel_01" }, weapons["w_rv_hawklittle_02"].Parts);
        Assert.Empty(weapons["w_rv_hawklittle_01"].Parts);
        Assert.Equal(new[] { "w_lr_speargun_spear" }, weapons["w_lr_speargun"].Parts);
        Assert.Equal("pi", weapons["w_pi_klose_01"].Class);
    }

    [Fact]
    public void Attachments_follow_the_weapon_class()
    {
        var names = new[] { "w_at_optic_scope_01", "w_at_pi_suppressor_01", "w_at_ar_mag_01a", "w_at_sg_choke_01", "w_at_suppressor_01_hi", "w_at_suppressor_01" };
        Assert.Equal(new[] { "w_at_ar_mag_01a", "w_at_optic_scope_01", "w_at_suppressor_01" }, WeaponCatalog.Attachments(names, "ar"));
        Assert.Equal(new[] { "w_at_optic_scope_01", "w_at_pi_suppressor_01", "w_at_suppressor_01" }, WeaponCatalog.Attachments(names, "pi"));
        Assert.Equal(new[] { "w_at_optic_scope_01", "w_at_sg_choke_01", "w_at_suppressor_01" }, WeaponCatalog.Attachments(names, "sg"));
        Assert.Empty(WeaponCatalog.Attachments(names, "me"));
        Assert.Equal("barrel", WeaponCatalog.SlotWord("w_ar_kozlov_01", "w_ar_kozlov_01_barrel_02"));
        Assert.Equal("optic_scope", WeaponCatalog.SlotWord("w_ar_kozlov_01", "w_at_optic_scope_01"));
    }

    [Theory]
    [InlineData("AAP_Mag", "WAP_Mag", 0)]
    [InlineData("AAP_Mag", "WAP_MAG", 0)]
    [InlineData("AAP_Rail_Optics", "WAP_Rail_Optics", 0)]
    [InlineData("AAP_Rail_Side_01", "WAP_Rail_Side_02", 0)]
    [InlineData("AAP_Suppressor", "WAP_Muzzle", 1)]
    [InlineData("AAP_Scope", "WAP_Rail_Optics", 1)]
    [InlineData("AAP_Dot", "WAP_Optics", 4)]
    [InlineData("AAP_FrontGrip", "WAP_Rail_Adaptor_Bot_01", 2)]
    [InlineData("AAP_Flashlight", "WAP_Rail_Adaptor_Side_01", 2)]
    [InlineData("Wpn_LOC_Follower", "Wpn_LOC_Follower_01", 0)]
    [InlineData("AAP_Mag", "WAP_Barrel", -1)]
    [InlineData("AAP_Scope", "WAP_Muzzle", -1)]
    [InlineData(null, "WAP_Mag", -1)]
    public void Fit_rank_prefers_the_exact_socket_then_aliases(string root, string socket, int rank) =>
        Assert.Equal(rank, WeaponAssembler.FitRank(root, socket));

    [Fact]
    public void Parts_land_on_their_sockets_and_keep_their_bones()
    {
        var parts = new Dictionary<string, Gta6DecodedDrawable>
        {
            ["WAP_Receiver"] = Receiver(), ["WAP_Mag"] = Mag(), ["WAP_Barrel"] = Barrel(), ["WAP_Muzzle"] = Suppressor(),
        };
        var asked = new List<string>();
        var r = WeaponAssembler.Assemble("w_ar_test_01", Base(), s =>
        {
            asked.Add(s.Key);
            return parts.TryGetValue(s.Bone, out var d) ? new WeaponPart(d.Name, d) : null;
        });
        Assert.Equal(new[] { "WAP_Receiver", "WAP_Mag", "WAP_Barrel", "WAP_Muzzle" }, asked);
        Assert.Equal(4, r.Mounts.Count);
        Assert.All(r.Mounts, m => Assert.True(m.Fits));
        Assert.True(r.ShellHidden);
        Assert.Empty(r.Warnings);

        var sk = r.Drawable.Skeleton;
        Assert.Equal(3 + 3 + 3 + 2 + 2, sk.Bones.Count);
        int Bone(string n) => sk.Bones.FindIndex(b => b.Name == n);
        Assert.Equal(Bone("WAP_Receiver"), sk.Bones[Bone("AAP_Receiver")].ParentIndex);
        Assert.Equal(Bone("WAP_Mag"), sk.Bones[Bone("AAP_Mag")].ParentIndex);
        Assert.Equal(Bone("Wpn_LOC_Mag"), sk.Bones[Bone("Wpn_Anim_Mag")].ParentIndex);
        Assert.Equal(Bone("WAP_Muzzle"), sk.Bones[Bone("AAP_Suppressor")].ParentIndex);

        // the magazine's triangle: receiver socket (-0.1, 0, 0.05) + mag socket (0.1, 0, -0.02), on Wpn_Anim_Mag
        var mag = r.Drawable.Geometries.Single(g => g.Name.StartsWith("w_ar_test_01_mag_01/"));
        Assert.Equal(0f, mag.Positions[0].X, 4);
        Assert.Equal(0.03f, mag.Positions[0].Z, 4);
        Assert.All(Enumerable.Range(0, 3), v => Assert.Equal(Bone("Wpn_Anim_Mag"), mag.Joints0[v * 4]));
        // the suppressor sits at the end of the barrel: -0.1 + 0.2 + 0.3
        var sup = r.Drawable.Geometries.Single(g => g.Name.StartsWith("w_at_suppressor_01/"));
        Assert.Equal(0.4f, sup.Positions[0].X, 4);
        // bind pose inverse of a part bone undoes its world position
        var world = Vanta.Games.GTA6.Integration.Vehicles.VehicleAssembler.BindWorld(sk);
        Assert.Equal(0.4f, world[Bone("AAP_Suppressor")].Translation.X, 4);
        Assert.True(Matrix4x4.Invert(sk.Bones[Bone("AAP_Suppressor")].BindPoseInv, out var w) && MathF.Abs(w.Translation.X - 0.4f) < 1e-4f);
        // one material per model, none lost
        Assert.Equal(4, r.Drawable.ShaderSamplers.Count);
        Assert.DoesNotContain(r.Drawable.Geometries, g => g.Name.StartsWith("w_ar_test_01/"));
    }

    [Fact]
    public void Base_shell_stays_when_nothing_is_mounted_and_a_forced_part_is_reported()
    {
        var empty = WeaponAssembler.Assemble("w_ar_test_01", Base(), _ => null);
        Assert.False(empty.ShellHidden);
        Assert.Single(empty.Drawable.Geometries);
        Assert.Equal(new[] { "WAP_Receiver" }, empty.Sockets.Select(s => s.Key));

        var forced = WeaponAssembler.Assemble("w_ar_test_01", Base(), s => s.Bone == "WAP_Receiver" ? new WeaponPart("mag", Mag()) : null);
        Assert.False(forced.Mounts.Single().Fits);
        Assert.Contains(forced.Warnings, w => w.Contains("does not match"));
        Assert.Contains("[forced]", WeaponAssembler.Report(forced));
    }

    [Fact]
    public void Repeated_socket_bones_get_distinct_keys()
    {
        var dust = Model("dust", Skeleton(("AAP_Receiver", -1, Vector3.Zero), ("WAP_Rail_Optics", 0, Vector3.UnitZ), ("WAP_Mag", 0, Vector3.Zero)), 0);
        var mount = Model("mount", Skeleton(("AAP_Mag", -1, Vector3.Zero), ("WAP_Rail_Optics", 0, Vector3.UnitX)), 0);
        var r = WeaponAssembler.Assemble("w", Base(), s => s.Bone switch
        {
            "WAP_Receiver" => new WeaponPart("dust", dust),
            "WAP_Mag" => new WeaponPart("mount", mount),
            _ => null,
        });
        Assert.Equal(new[] { "WAP_Receiver", "WAP_Rail_Optics", "WAP_Mag", "WAP_Rail_Optics#2" }, r.Sockets.Select(s => s.Key));
    }
}
