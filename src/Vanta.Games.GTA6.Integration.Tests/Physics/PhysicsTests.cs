#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.Integration.Ped;
using Vanta.Games.GTA6.Integration.Physics;
using Vanta.Games.GTA6.RPF9;
using Xunit;
using Xunit.Abstractions;

namespace Vanta.Games.GTA6.Integration.Tests.Physics;

/// <summary>
/// Feature 08: fragphys + cloth contra o SixNG (9a248114) rodando no mesmo arquivo. As referencias em Data\ saem de
/// Data\physref (bin Rust que chama sixng_core::fragphys / cloth; linha de comando em Data\physref\README.txt).
/// Sem jogo ou sem SIXNG_DUMPS (so a fiacao) o teste vira Skip.
/// </summary>
[Trait("Category", "Physics")]
public class PhysicsTests
{
    readonly ITestOutputHelper _out;
    public PhysicsTests(ITestOutputHelper o) => _out = o;

    static string DataDir([CallerFilePath] string p = "") => TestEnv.FixtureDir(p);
    static string Archive(string rel) => Path.Combine(TestEnv.GameDir, rel);

    static List<JsonElement> Lines(string file) =>
        File.ReadLines(Path.Combine(DataDir(), file)).Where(l => l.Length > 0).Select(l => JsonDocument.Parse(l).RootElement.Clone()).ToList();

    static (string Arc, long Off) Id(JsonElement e)
    {
        var s = e.GetProperty("id").GetString()!;
        int at = s.IndexOf('@');
        return (s[..at], Convert.ToInt64(s[(at + 1)..], 16));
    }

    // ---- comparacao com o JSON do SixNG (serde: f32 como double; NaN / inf viram null) ----

    static void F(JsonElement e, float v, string what)
    {
        if (e.ValueKind == JsonValueKind.Null) Assert.True(!float.IsFinite(v), $"{what}: SixNG null, C# {v}");
        else Assert.True((float)e.GetDouble() == v, $"{what}: SixNG {e.GetDouble():R}, C# {v:R}");
    }
    static void FA(JsonElement e, float[] v, string what)
    {
        Assert.Equal(v.Length, e.GetArrayLength());
        for (int i = 0; i < v.Length; i++) F(e[i], v[i], $"{what}[{i}]");
    }
    static void Opt(JsonElement e, ushort? v, string what)
    {
        if (e.ValueKind == JsonValueKind.Null) Assert.False(v.HasValue, what);
        else Assert.Equal(e.GetUInt16(), v);
    }

    static void CompareBound(JsonElement e, BoundInfo? b, string what)
    {
        if (e.ValueKind == JsonValueKind.Null) { Assert.Null(b); return; }
        Assert.NotNull(b);
        Assert.Equal(e.GetProperty("kind").GetByte(), b!.Kind);
        F(e.GetProperty("radius"), b.Radius, what + ".radius");
        F(e.GetProperty("margin"), b.Margin, what + ".margin");
        F(e.GetProperty("volume"), b.Volume, what + ".volume");
        FA(e.GetProperty("bbox")[0], b.BBox[0], what + ".min");
        FA(e.GetProperty("bbox")[1], b.BBox[1], what + ".max");
        FA(e.GetProperty("centroid"), b.Centroid, what + ".centroid");
        FA(e.GetProperty("cg"), b.Cg, what + ".cg");
    }

    static void CompareFragment(JsonElement line, FragPhysics p)
    {
        var j = line.GetProperty("p");
        var a = j.GetProperty("archetype");
        Assert.Equal(a.GetProperty("kind").GetUInt32(), p.Archetype.Kind);
        Assert.Equal(a.GetProperty("name").GetString(), p.Archetype.Name);
        F(a.GetProperty("mass"), p.Archetype.Mass, "mass");
        FA(a.GetProperty("inertia"), p.Archetype.Inertia, "inertia");
        F(a.GetProperty("gravity_factor"), p.Archetype.GravityFactor, "gravity");
        F(a.GetProperty("max_speed"), p.Archetype.MaxSpeed, "max_speed");
        F(a.GetProperty("max_ang_speed"), p.Archetype.MaxAngSpeed, "max_ang_speed");
        F(a.GetProperty("buoyancy_factor"), p.Archetype.BuoyancyFactor, "buoyancy");
        for (int k = 0; k < 6; k++) FA(a.GetProperty("damping")[k], p.Archetype.Damping[k], $"damping{k}");
        Assert.Equal(a.GetProperty("type_flags").GetUInt64(), p.Archetype.TypeFlags);
        Assert.Equal(a.GetProperty("include_flags").GetUInt64(), p.Archetype.IncludeFlags);
        FA(j.GetProperty("centre_of_gravity"), p.CentreOfGravity, "cog");
        FA(j.GetProperty("bounding_sphere"), p.BoundingSphere, "sphere");
        FA(j.GetProperty("root_tail"), p.RootTail, "root_tail");

        var gs = j.GetProperty("groups");
        Assert.Equal(gs.GetArrayLength(), p.Groups.Count);
        var flagNames = line.GetProperty("flags");
        for (int i = 0; i < p.Groups.Count; i++)
        {
            var g = gs[i]; var c = p.Groups[i];
            Assert.Equal(g.GetProperty("index").GetInt32(), c.Index);
            Assert.Equal(g.GetProperty("name_hash").GetString(), c.NameHash);
            Assert.Equal(g.GetProperty("bone").GetUInt16(), c.Bone);
            Opt(g.GetProperty("parent"), c.Parent, "parent");
            Opt(g.GetProperty("first_child_group"), c.FirstChildGroup, "first_child_group");
            Assert.Equal(g.GetProperty("child_group_count").GetUInt16(), c.ChildGroupCount);
            Assert.Equal(g.GetProperty("first_child").GetUInt16(), c.FirstChild);
            Assert.Equal(g.GetProperty("child_end").GetUInt16(), c.ChildEnd);
            F(g.GetProperty("strength"), c.Strength, "strength");
            F(g.GetProperty("force_transmission_up"), c.ForceTransmissionUp, "ftu");
            F(g.GetProperty("force_transmission_down"), c.ForceTransmissionDown, "ftd");
            F(g.GetProperty("joint_stiffness"), c.JointStiffness, "joint_stiffness");
            F(g.GetProperty("min_damage_force"), c.MinDamageForce, "min_damage_force");
            F(g.GetProperty("damage_health"), c.DamageHealth, "damage_health");
            F(g.GetProperty("mass"), c.Mass, "group mass");
            FA(g.GetProperty("tuning_raw"), c.TuningRaw, "tuning_raw");
            Assert.Equal(g.GetProperty("flags")[0].GetUInt32(), c.Flags[0]);
            Assert.Equal(g.GetProperty("flags")[1].GetUInt32(), c.Flags[1]);
            Assert.Equal(g.GetProperty("unknown_0a").GetUInt16(), c.Unknown0A);
            // nomes dos bits de flag
            var (names, unnamed) = FragTables.GroupFlagNames(c.Flags);
            Assert.Equal(flagNames[i][0].EnumerateArray().Select(x => x.GetString()!).ToList(), names);
            Assert.Equal(flagNames[i][1].EnumerateArray().Select(x => (x[0].GetInt32(), x[1].GetInt32())).ToList(), unnamed.Select(x => (x[0], x[1])).ToList());
        }
        var cs = j.GetProperty("children");
        Assert.Equal(cs.GetArrayLength(), p.Children.Count);
        for (int i = 0; i < p.Children.Count; i++)
        {
            var e = cs[i]; var c = p.Children[i];
            Assert.Equal(e.GetProperty("in_use").GetBoolean(), c.InUse);
            Opt(e.GetProperty("number"), c.Number, "number");
            Assert.Equal(e.GetProperty("group").GetUInt16(), c.Group);
            F(e.GetProperty("mass"), c.Mass, "child mass");
            FA(e.GetProperty("inertia"), c.Inertia, "child inertia");
            FA(e.GetProperty("rotation"), c.Rotation, "child rotation");
            FA(e.GetProperty("offset"), c.Offset, "child offset");
            Assert.Equal(e.GetProperty("type_flags").GetUInt64(), c.TypeFlags);
            Assert.Equal(e.GetProperty("include_flags").GetUInt64(), c.IncludeFlags);
            CompareBound(e.GetProperty("bound"), c.Bound, $"child{i}.bound");
            var pos = e.GetProperty("position");
            if (pos.ValueKind == JsonValueKind.Null) Assert.Null(c.Position); else FA(pos, c.Position!, "child position");
        }
        foreach (var (key, list) in new[] { ("rotation_limits", p.RotationLimits), ("translation_limits", p.TranslationLimits) })
        {
            var ls = j.GetProperty(key);
            Assert.Equal(ls.GetArrayLength(), list.Count);
            for (int i = 0; i < list.Count; i++)
            {
                Assert.Equal(ls[i].GetProperty("bone_hash").GetUInt32(), list[i].BoneHash);
                FA(ls[i].GetProperty("min"), list[i].Min, key + ".min");
                FA(ls[i].GetProperty("max"), list[i].Max, key + ".max");
            }
        }
        var (rn, ru) = FragTables.RootFlagNames(BitConverter.SingleToUInt32Bits(p.RootTail[0]));
        var rj = line.GetProperty("root_flag_names");
        Assert.Equal(rj[0].EnumerateArray().Select(x => x.GetString()!).ToList(), rn);
        Assert.Equal(rj[1].EnumerateArray().Select(x => x.GetInt32()).ToList(), ru);
        Assert.Equal(line.GetProperty("type_layers").EnumerateArray().Select(x => x.GetString()!).ToList(), FragTables.LayerNames(p.Archetype.TypeFlags));
    }

    /// <summary>Invariantes do review r3 4.2, sem SixNG: contagens batem com o u64 em ptr-8; massa = soma dos filhos em uso.</summary>
    static void Invariants(PedResource r, FragPhysics p)
    {
        int gp = r.SysOff(r.U64(0x20))!.Value;
        Assert.Equal((ulong)p.Groups.Count, r.U64(gp - 8));
        Assert.Equal(r.U16(0x34), p.Groups.Count);
        Assert.Equal(r.U16(0x36), p.Children.Count);
        double sum = p.Children.Where(c => c.InUse).Sum(c => (double)c.Mass);
        Assert.True(Math.Abs(sum - p.Archetype.Mass) <= 1e-3 * Math.Max(1.0, p.Archetype.Mass), $"massa {p.Archetype.Mass} vs filhos {sum}");
    }

    // ================= sem jogo: layout sintetico (porta de fragphys.rs::tests) =================

    static void Put(PedResource r, int at, byte[] b) => Array.Copy(b, 0, r.Sys, at, b.Length);
    static void U32(PedResource r, int at, uint v) => Put(r, at, BitConverter.GetBytes(v));
    static void P64(PedResource r, int at, ulong v) => Put(r, at, BitConverter.GetBytes(v));
    static void Ptr(PedResource r, int at, int to) => P64(r, at, 0x50000000UL | (uint)to);
    static void Fl(PedResource r, int at, params float[] v) { for (int k = 0; k < v.Length; k++) Put(r, at + 4 * k, BitConverter.GetBytes(v[k])); }
    static void H(PedResource r, int at, params ushort[] v) { for (int k = 0; k < v.Length; k++) Put(r, at + 2 * k, BitConverter.GetBytes(v[k])); }
    static void Bound(PedResource r, int at, byte kind, float[] half, float volume)
    {
        r.Sys[at + 0x10] = kind;
        Fl(r, at + 0x14, Math.Max(half[0], Math.Max(half[1], half[2])));
        Fl(r, at + 0x20, half[0], half[1], half[2], 0.01f);
        Fl(r, at + 0x30, -half[0], -half[1], -half[2]);
        U32(r, at + 0x3C, 1);
        Fl(r, at + 0x6C, volume);
    }

    static PedResource Fragment()
    {
        var r = new PedResource { Sys = new byte[0x1000] };
        Ptr(r, 0x10, 0x100); Ptr(r, 0x20, 0x308); P64(r, 0x300, 2); Ptr(r, 0x28, 0x410); P64(r, 0x400, 3);
        H(r, 0x30, 1, 1, 2, 3);
        Fl(r, 0x60, 0f, 0.1f, 0.5f); Fl(r, 0x80, 0f, 0f, 0.5f, 1.2f); Fl(r, 0xBC, -1f);
        U32(r, 0x110, 2); Ptr(r, 0x118, 0x800); Put(r, 0x800, System.Text.Encoding.ASCII.GetBytes("test_prop\0"));
        Ptr(r, 0x120, 0x600);
        Fl(r, 0x140, 3f, 3f, 1f, 12f, 1f / 3f, 1f / 3f, 1f, 1f / 12f, 1f, 150f, 6.283f, 1f);
        Fl(r, 0x170, 0.02f, 0.02f, 0.02f);
        Bound(r, 0x600, 6, new[] { 0.5f, 0.5f, 1f }, 0f);
        Ptr(r, 0x670, 0x700); Ptr(r, 0x678, 0xB00); H(r, 0x698, 3, 3);
        int[] ats = { 0x900, 0x980, 0xA00 };
        for (int i = 0; i < 3; i++)
        {
            Bound(r, ats[i], 3, new[] { 0.25f, 0.25f, 0.5f }, 0.25f);
            Ptr(r, 0x700 + 8 * i, ats[i]);
            Fl(r, 0xB00 + 64 * i + 48, 0f, 0f, 0.5f * i);
        }
        int g0 = 0x308;
        U32(r, g0 + 8, NameHash.Joaat("root_bone"));
        H(r, g0 + 0x10, 0, 0, 1, 0xFFFF, 1, 0, 2, 2, 2);
        H(r, g0 + 0x28, 0xBC00, 0x3400, 0x3400);
        int g1 = g0 + FragPhysicsDecoder.GroupSize;
        U32(r, g1 + 8, NameHash.Joaat("arm"));
        H(r, g1 + 0x10, 1, 0, 0xFFFF, 0, 0, 2, 3, 3, 3);
        U32(r, g1, 0x2u | 0x4u | 0x20u); U32(r, g1 + 4, 1);
        H(r, g1 + 0x28, 0x5DDC, 0x3400, 0x3400, 0, 0x5640, 0x63D0, 0, 0x3800);
        var kids = new[] { (10f, (ushort)0, (ushort)0), (1f, (ushort)0, (ushort)0xFFFF), (2f, (ushort)1, (ushort)1) };
        for (int i = 0; i < 3; i++)
        {
            int c = 0x410 + FragPhysicsDecoder.ChildSize * i;
            var (mass, group, index) = kids[i];
            Fl(r, c, 0f, 0f, 0f, 1f);
            Fl(r, c + 0x20, 0.5f * mass, 0.5f * mass, 0.25f * mass, mass);
            Ptr(r, c + 0x30, ats[i]);
            H(r, c + 0x48, group, index);
        }
        Ptr(r, 0x18, 0xC00); Ptr(r, 0xC90, 0xD00);
        H(r, 0xD28, 1, 0, 1); Ptr(r, 0xD30, 0xE00); H(r, 0xD38, 1, 0, 1); Ptr(r, 0xD40, 0xE40);
        float pi = MathF.PI;
        Fl(r, 0xE00, 0f, 0f, -1.5708f, -pi, 0f, 0f, 1.5708f, pi);
        U32(r, 0xE20, NameHash.Joaat("arm"));
        Fl(r, 0xE40, 0f, 0f, 0f, 0f, 0.5f, 0f, 0f, 0f);
        U32(r, 0xE60, NameHash.Joaat("arm"));
        return r;
    }

    [Fact]
    public void Synthetic_DecodesFragmentPhysics()
    {
        var r = Fragment();
        var p = FragPhysicsDecoder.TryDecode(r, out var why);
        Assert.True(p != null, why);
        Assert.Equal("test_prop", p!.Archetype.Name);
        Assert.Equal(12f, p.Archetype.Mass);
        Assert.Equal(150f, p.Archetype.MaxSpeed);
        Assert.Equal(new[] { 0f, 0f, 0.5f, 1.2f }, p.BoundingSphere);
        Assert.Equal(2, p.Groups.Count);
        Assert.Equal((null, (ushort?)1, -1f), (p.Groups[0].Parent, p.Groups[0].FirstChildGroup, p.Groups[0].Strength));
        var arm = p.Groups[1];
        Assert.Equal(((ushort?)0, (ushort)1, (ushort)2, (ushort)3), (arm.Parent, arm.Bone, arm.FirstChild, arm.ChildEnd));
        Assert.Equal((375f, 100f, 1000f, 0.5f), (arm.Strength, arm.MinDamageForce, arm.DamageHealth, arm.JointStiffness));
        Assert.Equal(2f, arm.Mass);
        Assert.True(!p.Children[1].InUse && p.Children[2].InUse);
        Assert.Equal((ushort?)1, p.Children[2].Number);
        Assert.Equal(new[] { 0f, 0f, 1f }, p.Children[2].Position);
        var b = p.Children[0].Bound!;
        Assert.Equal((byte)3, b.Kind);
        Assert.Equal(new[] { 0.25f, 0.25f, 0.5f }, b.BBox[1]);
        Assert.Equal(p.Archetype.Mass, p.Children.Where(c => c.InUse).Sum(c => c.Mass));
        Invariants(r, p);
        Assert.Single(p.RotationLimits);
        Assert.Equal(NameHash.Joaat("arm"), p.RotationLimits[0].BoneHash);
        Assert.Equal(new[] { 0f, 0f, 1.5708f }, p.RotationLimits[0].Max);
        Assert.Equal(0.5f, p.TranslationLimits[0].Max[0]);
        Assert.Equal("root_bone", PhysicsIntegration.GroupName(p.Groups[0], new[] { "root_bone", "arm" }));
        Assert.Null(PhysicsIntegration.GroupName(p.Groups[0], new[] { "other", "arm" }));
        var (names, rest) = FragTables.GroupFlagNames(arm.Flags);
        Assert.Equal(new[] { "made_of_glass", "damage_when_broken", "fade_with_time" }, names);
        Assert.Equal(new[] { (0, 5) }, rest.Select(x => (x[0], x[1])));
    }

    [Fact]
    public void Synthetic_NamesFlagBits()
    {
        var (n, rest) = FragTables.GroupFlagNames(new uint[] { 1u << 23 | 1u << 16 | 1u << 13, 1u << 3 });
        Assert.Equal(new[] { "disable_map_collision_until_break", "collide_convex_against_ground_or_larger_bounds" }, n);
        Assert.Equal(new[] { (0, 13) }, rest.Select(x => (x[0], x[1])));
        var (rn, rr) = FragTables.RootFlagNames(0x41130169);
        Assert.Equal(new[] { "any_group_disable_map_collision_until_break", "vegetation", "has_breakable_groups", "any_group_joint_angle_plastic_deflection" }, rn);
        Assert.Equal(new[] { 0, 5, 6, 17, 30 }, rr);
        Assert.Equal(new[] { "all" }, FragTables.LayerNames(ulong.MaxValue));
        Assert.Equal(new[] { "map_weapon", "layer_40" }, FragTables.LayerNames(1UL << 1 | 1UL << 40));
        Assert.Equal(0f, FragPhysicsDecoder.F16(0)); Assert.Equal(-1f, FragPhysicsDecoder.F16(0xBC00)); Assert.Equal(375f, FragPhysicsDecoder.F16(0x5DDC));
    }

    [Fact]
    public void Synthetic_RejectsBrokenLayouts()
    {
        var r = Fragment(); P64(r, 0x300, 5);
        Assert.Null(FragPhysicsDecoder.TryDecode(r, out var why)); Assert.Equal("arrays", why);
        r = Fragment(); Fl(r, 0x15C, 1f);
        Assert.Null(FragPhysicsDecoder.TryDecode(r, out why)); Assert.Equal("archetype", why);
        Assert.Null(FragPhysicsDecoder.Decode(new PedResource { Sys = new byte[0x200] }));
    }

    [Fact]
    public void Synthetic_DrawableBoundListsChildren()
    {
        var r = new PedResource { Sys = new byte[0x1000] };
        Ptr(r, 0xC8, 0x600); Bound(r, 0x600, 6, new[] { 1f, 1f, 1f }, 0f);
        Ptr(r, 0x670, 0x700); Ptr(r, 0x678, 0xB00); H(r, 0x698, 1, 1);
        Bound(r, 0x900, 1, new[] { 0.1f, 0.5f, 0.1f }, 0.03f);
        Ptr(r, 0x700, 0x900); Fl(r, 0xB00 + 48, 0f, 0f, 1f);
        var d = FragPhysicsDecoder.DrawableBoundOf(r)!;
        Assert.Equal("capsule", FragTables.BoundKindName(d.Children[0].Bound!.Kind));
        Assert.Equal(new[] { 0f, 0f, 1f }, d.Children[0].Position);
        Assert.Equal((byte)6, d.Composite.Kind);
    }

    [Fact]
    public void Synthetic_ClothParsesTwoSets()
    {
        var r = new PedResource { Sys = new byte[0x1000] };
        r.Sys[0x1A] = 2;
        void Set(int at, int pOff, int eOff)
        {
            Ptr(r, at, pOff); H(r, at + 8, 3, 3); Ptr(r, at + 0x10, eOff); H(r, at + 0x18, 2, 2);
            Fl(r, pOff, 0f, 0f, 0f, 1f, 1f, 0f, 0f, 1f, 1f, 1f, 0f, 1f);
            H(r, eOff, 0, 1); Fl(r, eOff + 4, 1f, 0.5f); U32(r, eOff + 12, 7);
            H(r, eOff + 16, 1, 2); Fl(r, eOff + 20, 3f, 0.5f); // repouso 3 != distancia 1
        }
        Set(0x28, 0x400, 0x500); Set(0x2C8, 0x600, 0x700);
        Assert.True(ClothDecoder.IsCloth(r.Sys));
        var c = ClothDecoder.Parse(r, out var err);
        Assert.True(c != null, err);
        Assert.False(c!.Soft);
        Assert.Equal(2, c.Sets.Count);
        Assert.Equal((3, 2, 1), (c.Sets[0].Particles.Count, c.Sets[0].Edges.Count, c.Sets[0].RestMatches()));
        Assert.Equal(new[] { new[] { 0f, 0f, 0f }, new[] { 1f, 1f, 0f } }, c.BBox());
        Fl(r, 0x500 + 12, 0f); H(r, 0x500, 9, 1); // aresta aponta para particula fora da faixa
        Assert.Null(ClothDecoder.Parse(r, out err));
        Assert.Equal("edge index past the particle count", err);
        r.Sys[0x1A] = 3;
        Assert.False(ClothDecoder.IsCloth(r.Sys));
    }

    // ================= com o jogo: fragmentos de levels.rpf =================

    static (PedResource Res, FragPhysics? P, string? Why) LoadFrag(JsonElement line)
    {
        var (arc, off) = Id(line);
        var res = PedResource.Load(Archive(arc), off);
        return (res, FragPhysicsDecoder.TryDecode(res, out var why), why);
    }

    [SkippableFact]
    public void Fragments_Samples_MatchSixngFieldByField()
    {
        TestEnv.RequireGame();
        Skip.IfNot(File.Exists(Archive("levels.rpf")), "levels.rpf ausente");
        var lines = Lines("frag_samples.jsonl");
        Assert.True(lines.Count >= 20, $"amostras: {lines.Count}");
        int withRot = 0, withTrans = 0, spare = 0;
        foreach (var line in lines)
        {
            var (res, p, why) = LoadFrag(line);
            Assert.True(p != null, $"{line.GetProperty("id").GetString()}: {why}");
            CompareFragment(line, p!);
            Invariants(res, p!);
            if (p!.RotationLimits.Count > 0) withRot++;
            if (p.TranslationLimits.Count > 0) withTrans++;
            if (p.Children.Any(c => !c.InUse)) spare++;
        }
        _out.WriteLine($"{lines.Count} fragmentos iguais ao SixNG campo a campo; com limite de rotacao {withRot}, de translacao {withTrans}, com filho reserva {spare}");
        Assert.True(withRot > 0 && withTrans > 0 && spare > 0, "a amostra deve cobrir limites de rotacao, translacao e filhos reservas");
    }

    static void CompareSummary(JsonElement line, FragPhysics? p, string? why)
    {
        bool ok = line.GetProperty("ok").GetBoolean();
        if (!ok) { Assert.Null(p); Assert.Equal(line.GetProperty("why").GetString(), why); return; }
        Assert.NotNull(p);
        F(line.GetProperty("mass"), p!.Archetype.Mass, "mass");
        Assert.Equal(line.GetProperty("groups").GetInt32(), p.Groups.Count);
        Assert.Equal(line.GetProperty("children").GetInt32(), p.Children.Count);
        Assert.Equal(line.GetProperty("in_use").GetInt32(), p.Children.Count(c => c.InUse));
        Assert.Equal(line.GetProperty("rot_limits").GetInt32(), p.RotationLimits.Count);
        Assert.Equal(line.GetProperty("trans_limits").GetInt32(), p.TranslationLimits.Count);
        Assert.Equal(line.GetProperty("bounds").GetInt32(), p.Children.Count(c => c.Bound != null));
        Assert.Equal(line.GetProperty("root_flags").GetString(), $"{BitConverter.SingleToUInt32Bits(p.RootTail[0]):x8}");
        Assert.True(Math.Abs(line.GetProperty("group_mass_sum").GetDouble() - p.Groups.Sum(g => (double)g.Mass)) < 1e-6 * Math.Max(1, p.Archetype.Mass));
    }

    [SkippableFact]
    public void Fragments_CensusSample_MatchSixngSummary()
    {
        TestEnv.RequireGame();
        Skip.IfNot(File.Exists(Archive("levels.rpf")), "levels.rpf ausente");
        var lines = Lines("frag_census_sample.jsonl");
        int ok = 0, fail = 0;
        foreach (var line in lines)
        {
            var (res, p, why) = LoadFrag(line);
            CompareSummary(line, p, why);
            if (p != null) { Invariants(res, p); ok++; } else fail++;
        }
        _out.WriteLine($"{lines.Count} entradas ft de levels.rpf (decodificam {ok}, recusadas {fail}) iguais ao SixNG");
        Assert.True(ok > 100 && fail > 10, $"amostra deve ter decodificados e recusados ({ok}/{fail})");
    }

    static string? RefDir => TestEnv.Setting("PHYS_REF_DIR");

    [SkippableFact]
    public void Fragments_Full_MatchSixngAggregates()
    {
        Skip.IfNot(Environment.GetEnvironmentVariable("PHYS_FULL") == "1", "defina PHYS_FULL=1 (varre os 50.802 ft de levels.rpf, minutos)");
        TestEnv.RequireGame();
        var census = Path.Combine(RefDir!, "frag_census.jsonl");
        Skip.IfNot(File.Exists(census), $"{census} ausente (gere com Data\\physref)");
        var agg = JsonDocument.Parse(File.ReadAllText(Path.Combine(DataDir(), "frag_aggregates.json"))).RootElement;
        var lines = File.ReadLines(census).Select(l => JsonDocument.Parse(l).RootElement.Clone()).ToList();
        var path = Archive("levels.rpf");
        var diffs = new ConcurrentBag<string>();
        var oks = new ConcurrentBag<FragPhysics>();
        System.Threading.Tasks.Parallel.ForEach(lines, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) }, line =>
        {
            try
            {
                var r = PedResource.Load(path, Id(line).Off);
                var p = FragPhysicsDecoder.TryDecode(r, out var w);
                if (p != null) oks.Add(p);
                CompareSummary(line, p, w);
            }
            catch (Exception ex) { diffs.Add($"{line.GetProperty("id").GetString()}: {ex.Message.Replace("\n"," ").Replace("\r","")}"); }
        });
        foreach (var d in diffs.Take(20)) _out.WriteLine(d);
        _out.WriteLine($"total {lines.Count}, ok {oks.Count} (SixNG {agg.GetProperty("ok").GetInt32()}), divergentes {diffs.Count}");
        Assert.Empty(diffs);
        Assert.Equal(agg.GetProperty("total").GetInt32(), lines.Count);
        Assert.Equal(agg.GetProperty("ok").GetInt32(), oks.Count);
        Assert.Equal(agg.GetProperty("rot_limits_sum").GetInt64(), oks.Sum(p => (long)p.RotationLimits.Count));
        Assert.Equal(agg.GetProperty("groups_sum").GetInt64(), oks.Sum(p => (long)p.Groups.Count));
    }
    // ================= com o jogo: cloth de packs.rpf =================

    static void CompareSet(JsonElement e, ClothSet s)
    {
        Assert.Equal(e.GetProperty("particles").GetInt32(), s.Particles.Count);
        Assert.Equal(e.GetProperty("edges").GetInt32(), s.Edges.Count);
        Assert.Equal(e.GetProperty("rest_matches").GetInt32(), s.RestMatches());
        Assert.Equal(e.GetProperty("sum_ab").GetInt64(), s.Edges.Sum(x => (long)x.A + x.B));
        Assert.True(Math.Abs(e.GetProperty("sum_rest").GetDouble() - s.Edges.Sum(x => (double)x.Rest)) < 1e-6 * Math.Max(1, e.GetProperty("sum_rest").GetDouble()));
        Assert.True(Math.Abs(e.GetProperty("sum_xyz").GetDouble() - s.Particles.Sum(x => (double)x[0])) < 1e-6 * Math.Max(1, s.Particles.Count)); // "sum_xyz" do bin = soma de x
        var w = e.GetProperty("w");
        F(w[0], s.Particles.Min(x => x[3]), "w min"); F(w[1], s.Particles.Max(x => x[3]), "w max");
        if (e.TryGetProperty("p_head", out var ph))
            for (int i = 0; i < ph.GetArrayLength(); i++) FA(ph[i], s.Particles[i], $"particle{i}");
        if (e.TryGetProperty("e_head", out var eh))
            for (int i = 0; i < eh.GetArrayLength(); i++)
            {
                var x = s.Edges[i];
                Assert.Equal((eh[i][0].GetUInt16(), eh[i][1].GetUInt16(), eh[i][4].GetUInt32()), (x.A, x.B, x.Flags));
                F(eh[i][2], x.Rest, "rest"); F(eh[i][3], x.K, "k");
            }
    }

    static void CompareCloth(JsonElement line, PedResource res)
    {
        string kind = line.GetProperty("kind").GetString()!;
        bool ok = line.GetProperty("ok").GetBoolean();
        if (kind == "volumes")
        {
            var v = ClothDecoder.ParseVolumes(res, out var err);
            if (!ok) { Assert.Null(v); Assert.Equal(line.GetProperty("why").GetString(), err); return; }
            Assert.True(v != null, err);
            var bs = line.GetProperty("boxes");
            Assert.Equal(bs.GetArrayLength(), v!.Boxes.Count);
            for (int i = 0; i < v.Boxes.Count; i++)
            {
                FA(bs[i].GetProperty("centre"), v.Boxes[i].Centre, "centre");
                FA(bs[i].GetProperty("rotation"), v.Boxes[i].Rotation, "rotation");
                FA(bs[i].GetProperty("half"), v.Boxes[i].Half, "half");
            }
            var gs = line.GetProperty("groups");
            Assert.Equal(gs.GetArrayLength(), v.Groups.Count);
            for (int i = 0; i < v.Groups.Count; i++)
            {
                Assert.Equal(gs[i][0].GetString(), v.Groups[i].Key);
                Assert.Equal(gs[i][1].EnumerateArray().Select(x => x.GetUInt16()).ToList(), v.Groups[i].Boxes);
            }
            return;
        }
        var c = ClothDecoder.Parse(res, out var cerr);
        if (!ok) { Assert.Null(c); Assert.Equal(line.GetProperty("why").GetString(), cerr); return; }
        Assert.True(c != null, cerr);
        Assert.Equal(line.GetProperty("soft").GetBoolean(), c!.Soft);
        var sets = line.GetProperty("sets");
        Assert.Equal(sets.GetArrayLength(), c.Sets.Count);
        for (int i = 0; i < c.Sets.Count; i++) CompareSet(sets[i], c.Sets[i]);
        var bb = line.GetProperty("bbox"); var cb = c.BBox();
        FA(bb[0], cb[0], "bbox min"); FA(bb[1], cb[1], "bbox max");
        // invariantes (sem SixNG): todo indice de aresta aponta para particula existente
        foreach (var s in c.Sets) Assert.All(s.Edges, e => Assert.True(e.A < s.Particles.Count && e.B < s.Particles.Count));
    }

    [SkippableFact]
    public void Cloth_Samples_MatchSixngReader()
    {
        TestEnv.RequireGame();
        Skip.IfNot(File.Exists(Archive("packs.rpf")), "packs.rpf ausente");
        var lines = Lines("cloth_samples.jsonl").Concat(Lines("cloth_census_sample.jsonl")).ToList();
        int cloth = 0, vol = 0;
        foreach (var line in lines)
        {
            var (arc, off) = Id(line);
            CompareCloth(line, PedResource.Load(Archive(arc), off, sysOnly: true));
            if (line.GetProperty("kind").GetString() == "cloth") cloth++; else vol++;
        }
        _out.WriteLine($"{lines.Count} recursos de packs.rpf iguais ao SixNG (pano {cloth}, volumes {vol})");
        Assert.True(cloth > 100 && vol > 10);
    }

    [SkippableFact]
    public void Cloth_Full_MatchSixngCensus()
    {
        Skip.IfNot(Environment.GetEnvironmentVariable("PHYS_FULL") == "1", "defina PHYS_FULL=1 (varre 18.628 recursos de packs.rpf)");
        TestEnv.RequireGame();
        var census = Path.Combine(RefDir!, "cloth_census.jsonl");
        Skip.IfNot(File.Exists(census), $"{census} ausente (gere com Data\\physref)");
        var agg = JsonDocument.Parse(File.ReadAllText(Path.Combine(DataDir(), "cloth_aggregates.json"))).RootElement;
        var lines = File.ReadLines(census).Select(l => JsonDocument.Parse(l).RootElement.Clone()).ToList();
        var path = Archive("packs.rpf");
        var diffs = new ConcurrentBag<string>();
        System.Threading.Tasks.Parallel.ForEach(lines, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) }, line =>
        {
            try { CompareCloth(line, PedResource.Load(path, Id(line).Off, sysOnly: true)); }
            catch (Exception ex) { diffs.Add($"{line.GetProperty("id").GetString()}: {ex.Message.Replace("\n", " ").Replace("\r", "")}"); }
        });
        foreach (var d in diffs.Take(20)) _out.WriteLine(d);
        _out.WriteLine($"{lines.Count} recursos (pano {agg.GetProperty("cloth_ok").GetInt32()}, volumes {agg.GetProperty("volumes_ok").GetInt32()} + {agg.GetProperty("volumes_fail").GetInt32()} recusados), divergentes {diffs.Count}");
        Assert.Empty(diffs);
        Assert.Equal(agg.GetProperty("cloth_ok").GetInt32() + agg.GetProperty("volumes_ok").GetInt32() + agg.GetProperty("volumes_fail").GetInt32(), lines.Count);
    }
    // ================= fiacao: pelo caminho do produto =================

    [SkippableFact]
    public void Wiring_CreateFileManager_ThenLoadFragmentAndCloth()
    {
        TestEnv.RequireGame();
        TestEnv.RequireDumps();
        Rpf9FileManager m;
        lock (typeof(PhysicsTests))
        {
            GTA6Game.GameFolderSetting.Set(TestEnv.GameDir);
            GTA6Game.DumpsFolderSetting.Set(TestEnv.DumpsDir);
            m = (Rpf9FileManager)new GTA6Game().CreateFileManager();
        }
        Assert.NotNull(m);
        var phys = new PhysicsIntegration();
        phys.Register(m);
        Assert.Same(m, phys.Manager);
        Assert.Equal("Physics", phys.Name);

        var frag = Lines("frag_samples.jsonl").First(l => l.GetProperty("p").GetProperty("groups").GetArrayLength() > 1);
        var (arc, off) = Id(frag);
        var p = PhysicsIntegration.LoadFragment(Archive(arc), off, out var why);
        Assert.True(p != null, why);
        CompareFragment(frag, p!);
        // o Names registrado pelo CreateFileManager continua disponivel
        Assert.NotNull(NamesIntegration.Dictionary);
        var clothLine = Lines("cloth_samples.jsonl").First(l => l.GetProperty("kind").GetString() == "cloth");
        var (carc, coff) = Id(clothLine);
        var c = PhysicsIntegration.LoadCloth(Archive(carc), coff, out var err);
        Assert.True(c != null, err);
        Assert.Equal(clothLine.GetProperty("sets").GetArrayLength(), c!.Sets.Count);
    }
}

