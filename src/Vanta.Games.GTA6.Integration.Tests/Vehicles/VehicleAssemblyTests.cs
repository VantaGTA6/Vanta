using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Vanta.Games.GTA6.Integration.Vehicles;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Vehicles;

/// <summary>Vehicle catalog, wheel discs and assembly on synthetic data (no game files needed).</summary>
public class VehicleAssemblyTests
{
    static VehicleModelIndex Index(params (string Name, string Rtype)[] names)
    {
        var ix = new VehicleModelIndex();
        long off = 0x1000;
        foreach (var (n, t) in names) ix.Add(n, new VehicleModelIndex.Entry($"levels.rpf@{off:x}", off += 0x1000, 100, t));
        return ix;
    }

    [Fact]
    public void Catalog_lists_vehicles_with_parts_and_wheel_styles()
    {
        var ix = Index(("comet9_hi", "ft"), ("comet9_mid", "ft"), ("comet9", "ft"), ("comet9_bonnet_01_hi", "ft"), ("comet9_bonnet_01", "ft"),
            ("comet9_spoiler_mu_04_hi", "ft"), ("lamp_post_hi", "ft"), ("lamp_post_lights_01", "dr"),
            ("skivvy_hi", "ft"), ("skivvy_roof_01", "ft"), ("skivvy_canvascanopy_hi", "ft"), ("skivvy_canvascanopy_roof_02", "ft"),
            ("rim_street_001_hi", "dr"), ("rim_street_002", "dr"), ("rim_race_005_mid", "dr"), ("tyre_car_001_hi", "dr"), ("rim_no_number", "dr"));
        var v = VehicleCatalog.Vehicles(ix);
        Assert.Equal(new[] { "comet9", "lamp_post", "skivvy" }, v.Select(x => x.Model));
        var comet = v[0];
        Assert.Equal(3, comet.Lods);
        Assert.Equal(new[] { "comet9_bonnet_01", "comet9_spoiler_mu_04" }, comet.Parts);
        Assert.Equal("bonnet", VehicleCatalog.PartKind("comet9", "comet9_bonnet_01"));
        Assert.Equal("exhaust", VehicleCatalog.PartKind("x", "x_exhaust_l_01"));
        Assert.Equal("exh", VehicleCatalog.PartKind("x", "x_exh_l_01"));

        var (rims, tyres) = VehicleCatalog.Wheels(ix);
        Assert.Equal(new[] { "race", "street" }, rims.Keys);
        Assert.Equal(new[] { "rim_street_001", "rim_street_002" }, rims["street"]);
        Assert.Equal("tyre_car_001", tyres["car"].Single());
        var (rim, tyre) = VehicleCatalog.DefaultWheel(rims.Values.SelectMany(x => x).ToList(), tyres.Values.SelectMany(x => x).ToList());
        Assert.Equal("rim_street_001", rim);
        Assert.Equal("tyre_car_001", tyre);

        Assert.Equal("comet9_mid", ix.AtLod("comet9", 1)!.Value.Name);
        Assert.Equal("comet9_bonnet_01", ix.AtLod("comet9_bonnet_01", 1)!.Value.Name); // nearest present level
        Assert.Equal("infernus2", VehicleCatalog.Stem("infernus2_hi"));
        Assert.True(VehicleCatalog.IsWheelBone("wheel_lf"));
        Assert.True(VehicleCatalog.IsWheelBone("wheel_rm1"));
        Assert.False(VehicleCatalog.IsWheelBone("wheel_lf_drive"));
        Assert.False(VehicleCatalog.IsWheelBone("wheel_turn_lf"));
    }

    [Fact]
    public void Index_reads_archive_index_json()
    {
        var path = Path.Combine(Path.GetTempPath(), $"vanta_levels_{Guid.NewGuid():N}.json");
        File.WriteAllText(path, """
            {"tool_version":"x","entries":[
              {"id":"levels.rpf@10","off":16,"usize":5,"streams":[[16,1,2]],"name":"comet9_hi","rtype":"ft"},
              {"id":"levels.rpf@20","off":32,"name":"rim_street_001","rtype":"dr","extra":{"a":[1,2]}},
              {"id":"levels.rpf@30","off":48,"kind":"rageobj"},
              {"id":"levels.rpf@40","off":64,"name":"meta_thing","rtype":"txd"}],
             "stats":{"n":4}}
            """);
        try
        {
            var ix = VehicleModelIndex.Load(path);
            Assert.Equal(2, ix.ByName.Count);
            Assert.Equal(16, ix.Get("comet9_hi").Single().Offset);
            Assert.Equal("dr", ix.Get("rim_street_001").Single().Rtype);
        }
        finally { File.Delete(path); }
    }

    /// <summary>A sys page with an embedded composite bound: a wheel disc and its brake disc at each of two places.</summary>
    static byte[] SysWithDiscs(params (Vector3 Centre, float Radius, float Margin)[] discs)
    {
        var d = new byte[0x2000];
        const int at = 0x400, kp = 0x800, tp = 0xA00, k0 = 0x1000;
        d[at + 0x10] = 6;
        BinaryPrimitives.WriteUInt16LittleEndian(d.AsSpan(at + 0x98), (ushort)(discs.Length + 1));
        BinaryPrimitives.WriteUInt16LittleEndian(d.AsSpan(at + 0x9A), (ushort)(discs.Length + 1));
        BinaryPrimitives.WriteUInt64LittleEndian(d.AsSpan(at + 0x70), 0x50000000UL + kp);
        BinaryPrimitives.WriteUInt64LittleEndian(d.AsSpan(at + 0x78), 0x50000000UL + tp);
        for (int i = 0; i < discs.Length; i++)
        {
            int k = k0 + i * 0x80;
            BinaryPrimitives.WriteUInt64LittleEndian(d.AsSpan(kp + 8 * i), 0x50000000UL + (ulong)k);
            d[k + 0x10] = 8;
            var (c, r, m) = discs[i];
            BinaryPrimitives.WriteSingleLittleEndian(d.AsSpan(k + 0x14), r);
            BinaryPrimitives.WriteSingleLittleEndian(d.AsSpan(k + 0x20), m);
            BinaryPrimitives.WriteSingleLittleEndian(d.AsSpan(k + 0x24), r);
            BinaryPrimitives.WriteSingleLittleEndian(d.AsSpan(k + 0x28), r);
            BinaryPrimitives.WriteSingleLittleEndian(d.AsSpan(k + 0x2C), m);
            BinaryPrimitives.WriteSingleLittleEndian(d.AsSpan(tp + 64 * i + 48), c.X);
            BinaryPrimitives.WriteSingleLittleEndian(d.AsSpan(tp + 64 * i + 52), c.Y);
            BinaryPrimitives.WriteSingleLittleEndian(d.AsSpan(tp + 64 * i + 56), c.Z);
        }
        // the last child is a box (type 3): not a disc
        int kb = k0 + discs.Length * 0x80;
        BinaryPrimitives.WriteUInt64LittleEndian(d.AsSpan(kp + 8 * discs.Length), 0x50000000UL + (ulong)kb);
        d[kb + 0x10] = 3;
        return d;
    }

    [Fact]
    public void Wheel_discs_are_read_from_the_embedded_composite()
    {
        var sys = SysWithDiscs((new Vector3(-0.78f, 1.34f, -0.22f), 0.311f, 0.1175f), (new Vector3(-0.76f, 1.34f, -0.22f), 0.14f, 0.014f),
            (new Vector3(0.78f, 1.34f, -0.22f), 0.311f, 0.1175f));
        var discs = VehicleWheelDiscs.Scan(sys);
        Assert.Equal(3, discs.Count);
        Assert.Equal(0.311f, discs[0].Radius, 4);
        Assert.Equal(0.1175f, discs[0].HalfWidth, 4);
        // the wheel's disc is the largest near the pivot, not the brake disc
        var w = VehicleWheelDiscs.ForPivot(discs, new Vector3(-0.70f, 1.34f, -0.22f));
        Assert.Equal(0.311f, w!.Value.Radius, 4);
        Assert.Null(VehicleWheelDiscs.ForPivot(discs, new Vector3(0, -1.3f, -0.22f)));
        Assert.Empty(VehicleWheelDiscs.Scan(new byte[0x400]));
    }

    // ---- a tiny synthetic vehicle: chassis, bonnet (front lid), two wheel bones
    static Gta6DecodedBone Bone(int i, string name, int parent, Vector3 world, Vector3 local) => new()
    {
        Index = i, Name = name, ParentIndex = parent, Position = local, BindPoseInv = Matrix4x4.CreateTranslation(-world),
    };

    static Gta6DecodedGeometry Quad(string name, int shader, Vector3 min, Vector3 max, ushort bone)
    {
        var p = new[] { min, new Vector3(max.X, min.Y, min.Z), new Vector3(max.X, max.Y, max.Z), new Vector3(min.X, max.Y, max.Z) };
        return new Gta6DecodedGeometry
        {
            Name = name, ShaderIndex = shader, Positions = p, Normals = Enumerable.Repeat(Vector3.UnitZ, 4).ToArray(),
            Tangents = Enumerable.Repeat(new Vector4(1, 0, 0, 1), 4).ToArray(), Uv0 = new Vector2[4],
            Indices = new ushort[] { 0, 1, 2, 0, 2, 3 }, HasSkinning = true,
            Joints0 = Enumerable.Range(0, 16).Select(i => (ushort)(i % 4 == 0 ? bone : 0)).ToArray(),
            Weights0 = Enumerable.Range(0, 16).Select(i => (byte)(i % 4 == 0 ? 255 : 0)).ToArray(),
        };
    }

    static Gta6DecodedDrawable Body()
    {
        var sk = new Gta6DecodedSkeleton { Name = "testcar" };
        sk.Bones.Add(Bone(0, "chassis", -1, Vector3.Zero, Vector3.Zero));
        sk.Bones.Add(Bone(1, "bonnet", 0, new Vector3(0, 1.0f, 0.5f), new Vector3(0, 1.0f, 0.5f)));
        sk.Bones.Add(Bone(2, "wheel_lf", 0, new Vector3(-0.8f, 1.3f, -0.2f), new Vector3(-0.8f, 1.3f, -0.2f)));
        sk.Bones.Add(Bone(3, "wheel_rf", 0, new Vector3(0.8f, 1.3f, -0.2f), new Vector3(0.8f, 1.3f, -0.2f)));
        var d = new Gta6DecodedDrawable { Name = "testcar_hi", LayoutKind = "fragment", Skeleton = sk };
        d.Geometries.Add(Quad("shell", 0, new Vector3(-0.9f, -2f, -0.3f), new Vector3(0.9f, 2f, 0.6f), 0));
        // the stock bonnet: from the hinge (y 1.0) forward 0.8 m, slightly below it
        d.Geometries.Add(Quad("lid", 1, new Vector3(-0.5f, 1.0f, 0.3f), new Vector3(0.5f, 1.8f, 0.5f), 1));
        d.ShaderEffects[0] = 0x11u; d.ShaderEffects[1] = 0x22u;
        d.ShaderSamplers[1] = new Dictionary<int, ulong> { [0] = 0xAAu };
        return d;
    }

    static Gta6DecodedDrawable Model(string name, Vector3 min, Vector3 max, uint effect)
    {
        var d = new Gta6DecodedDrawable { Name = name };
        d.Geometries.Add(Quad(name + "_g", 0, min, max, 0));
        d.ShaderEffects[0] = effect;
        return d;
    }

    [Fact]
    public void A_part_built_around_its_bone_is_mounted_there_and_replaces_the_stock_piece()
    {
        var body = Body();
        // modelled around the bonnet bone: hinge at the origin
        var part = Model("testcar_bonnet_01", new Vector3(-0.5f, 0, -0.2f), new Vector3(0.5f, 0.8f, 0), 0x33u);
        var spoiler = Model("testcar_spoiler_01", new Vector3(-0.6f, -2.2f, 0.7f), new Vector3(0.6f, -1.9f, 0.8f), 0x44u);
        var r = VehicleAssembler.Assemble("testcar", body,
            new[] { new VehiclePartInput(part.Name, "bonnet", part), new VehiclePartInput(spoiler.Name, "spoiler", spoiler) },
            new VehicleAssemblyOptions { Wheels = false });
        var pr = r.Parts[0];
        Assert.Equal("bonnet", pr.Mount);
        Assert.True(pr.Fit > 0.9f, $"fit {pr.Fit}");
        Assert.Equal("bonnet", pr.Replaces);
        Assert.Equal("(vehicle)", r.Parts[1].Mount);
        Assert.Null(r.Parts[1].Replaces);
        Assert.Equal(2, r.HiddenBodyTriangles);
        // the stock lid is gone, the shell stays; the part sits at the hinge and is skinned to the bonnet bone
        Assert.DoesNotContain(r.Drawable.Geometries, g => g.Name == "testcar_hi/geom01");
        var placed = r.Drawable.Geometries.Single(g => g.Name.StartsWith("testcar_bonnet_01/"));
        Assert.Equal(1.0f, placed.Positions.Min(p => p.Y), 4);
        Assert.Equal(0.3f, placed.Positions.Min(p => p.Z), 4);
        Assert.All(Enumerable.Range(0, placed.Positions.Length), v => { Assert.Equal(1, (int)placed.Joints0![v * 4]); Assert.Equal(255, (int)placed.Weights0![v * 4]); });
        // shaders merged without collisions: each piece keeps its own effect
        Assert.Equal(new uint[] { 0x11, 0x33, 0x44 }, r.Drawable.Geometries.Select(g => r.Drawable.ShaderEffects[g.ShaderIndex]).OrderBy(x => x).ToArray());
        Assert.Equal(r.Drawable.Geometries.Select(g => g.ShaderIndex).Distinct().Count(), r.Drawable.Geometries.Count);
    }

    [Fact]
    public void A_user_mount_wins_and_additive_kinds_never_hide_the_body()
    {
        var body = Body();
        var part = Model("testcar_scoop_01", new Vector3(-0.5f, 0, -0.2f), new Vector3(0.5f, 0.8f, 0), 0x33u);
        var r = VehicleAssembler.Assemble("testcar", body, new[] { new VehiclePartInput(part.Name, "scoop", part, "bonnet") },
            new VehicleAssemblyOptions { Wheels = false });
        Assert.Equal("bonnet", r.Parts[0].Mount);
        Assert.Equal("chosen", r.Parts[0].How);
        Assert.Null(r.Parts[0].Replaces);
        Assert.Equal(0, r.HiddenBodyTriangles);
    }

    [Fact]
    public void Wheels_go_on_the_discs_scaled_to_the_tyre_and_mirrored_on_the_right()
    {
        var body = Body();
        var rim = Model("rim_street_001_hi", new Vector3(-0.3f, -0.5f, -0.5f), new Vector3(0.25f, 0.5f, 0.5f), 0x55u);
        var tyre = Model("tyre_car_001_hi", new Vector3(-0.27f, -0.789f, -0.789f), new Vector3(0.27f, 0.789f, 0.789f), 0x66u);
        var discs = new List<WheelDisc> { new(new Vector3(-0.8f, 1.3f, -0.2f), 0.4f, 0.12f), new(new Vector3(0.8f, 1.3f, -0.2f), 0.4f, 0.12f) };
        var r = VehicleAssembler.Assemble("testcar", body, Array.Empty<VehiclePartInput>(),
            new VehicleAssemblyOptions { Rim = rim, Tyre = tyre, Discs = discs });
        Assert.Equal(2, r.Wheels.Count);
        Assert.Contains("mirrored", r.Wheels.Single(w => w.StartsWith("wheel_rf")));

        var lt = r.Drawable.Geometries.Single(g => g.Name.StartsWith("tyre_car_001_hi@wheel_lf"));
        var rt = r.Drawable.Geometries.Single(g => g.Name.StartsWith("tyre_car_001_hi@wheel_rf"));
        // tyre outer radius = disc radius, centred on the disc
        Assert.Equal(1.3f + 0.4f, lt.Positions.Max(p => p.Y), 3);
        Assert.Equal(-0.2f - 0.4f, lt.Positions.Min(p => p.Z), 3);
        // the rim is scaled by the same factor (the models' own rim share)
        var lr = r.Drawable.Geometries.Single(g => g.Name.StartsWith("rim_street_001_hi@wheel_lf"));
        Assert.Equal(0.5f * 0.4f / 0.789f, lr.Positions.Max(p => p.Y) - 1.3f, 3);
        // the left rim keeps its outer face to -x; the right one is mirrored (face to +x) with its triangles turned round
        Assert.Equal(-0.8f - 0.3f * 0.4f / 0.789f, lr.Positions.Min(p => p.X), 3);
        var rr = r.Drawable.Geometries.Single(g => g.Name.StartsWith("rim_street_001_hi@wheel_rf"));
        Assert.Equal(0.8f + 0.3f * 0.4f / 0.789f, rr.Positions.Max(p => p.X), 3);
        Assert.Equal(new ushort[] { 0, 2, 1, 0, 3, 2 }, rr.Indices);
        Assert.Equal(-1f, rr.Tangents![0].W);
        Assert.Equal(3, (int)rt.Joints0![0]);
        Assert.Equal(2, (int)lt.Joints0![0]);
    }

    [Fact]
    public void Without_discs_no_wheels_are_fitted()
    {
        var body = Body();
        var tyre = Model("tyre_car_001_hi", new Vector3(-0.27f, -0.789f, -0.789f), new Vector3(0.27f, 0.789f, 0.789f), 0x66u);
        var r = VehicleAssembler.Assemble("testcar", body, Array.Empty<VehiclePartInput>(), new VehicleAssemblyOptions { Tyre = tyre });
        Assert.DoesNotContain(r.Drawable.Geometries, g => g.Name.StartsWith("tyre_"));
        Assert.Contains("no wheel collision discs", r.Wheels.Single());
    }

    [Fact]
    public void The_assembled_vehicle_exports_as_a_rigged_glb()
    {
        var body = Body();
        var tyre = Model("tyre_car_001_hi", new Vector3(-0.27f, -0.789f, -0.789f), new Vector3(0.27f, 0.789f, 0.789f), 0x66u);
        var discs = new List<WheelDisc> { new(new Vector3(-0.8f, 1.3f, -0.2f), 0.4f, 0.12f), new(new Vector3(0.8f, 1.3f, -0.2f), 0.4f, 0.12f) };
        var r = VehicleAssembler.Assemble("testcar", body, Array.Empty<VehiclePartInput>(), new VehicleAssemblyOptions { Tyre = tyre, Discs = discs });
        var path = Path.Combine(Path.GetTempPath(), $"vanta_vehicle_{Guid.NewGuid():N}.glb");
        try
        {
            var stats = Gta6GltfConverter.ExportGlb(r.Drawable, path, new Gta6GltfConverter.GlbExportOptions { Skin = true });
            Assert.Equal(4, stats.Joints);
            Assert.Equal(r.Drawable.Geometries.Count, stats.SkinnedMeshes);
            Assert.Equal(2 + 2 + 2 * 2, stats.Triangles); // shell, lid, two tyres
            var head = File.ReadAllBytes(path).AsSpan(0, 4).ToArray();
            Assert.Equal("glTF"u8.ToArray(), head);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }
}
