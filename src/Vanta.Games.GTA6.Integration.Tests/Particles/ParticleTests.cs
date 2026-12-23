using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using Vanta.Games.GTA6.Integration.Particles;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Particles;

/// <summary>Particle dictionaries: decoding of a synthetic system page, playback, rendering and exports.</summary>
public class ParticleTests
{
    /// <summary>A system page builder: pointers are 0x50000000 + offset.</summary>
    sealed class Page
    {
        public readonly byte[] B = new byte[0x8000];
        int _str = 0x7000, _keys = 0x5000;
        public void U16(int at, int v) => BitConverter.GetBytes((ushort)v).CopyTo(B, at);
        public void U32(int at, uint v) => BitConverter.GetBytes(v).CopyTo(B, at);
        public void I32(int at, int v) => BitConverter.GetBytes(v).CopyTo(B, at);
        public void U64(int at, ulong v) => BitConverter.GetBytes(v).CopyTo(B, at);
        public void F32(int at, float v) => BitConverter.GetBytes(v).CopyTo(B, at);
        public void Ptr(int at, int to) => U64(at, 0x5000_0000UL + (ulong)to);
        public void Str(int at, string s)
        {
            Encoding.ASCII.GetBytes(s).CopyTo(B, _str);
            Ptr(at, _str);
            _str += s.Length + 1;
        }
        /// <summary>{T* items; u16 count; u16 capacity}.</summary>
        public void Array(int at, int items, int count) { Ptr(at, items); U16(at + 8, count); U16(at + 10, count); }
        public void Prop(int at, uint hash, params (float T, Vector4 V)[] keys)
        {
            U32(at + 0x28, hash); U32(at + 0x2C, hash);
            if (keys.Length == 0) return;
            Array(at + 8, _keys, keys.Length);
            foreach (var (t, v) in keys)
            {
                F32(_keys, t); F32(_keys + 0x10, v.X); F32(_keys + 0x14, v.Y); F32(_keys + 0x18, v.Z); F32(_keys + 0x1C, v.W);
                _keys += 0x20;
            }
        }
        public void Dict(int at, int items, params int[] rules)
        {
            U16(at + 0x28, rules.Length);
            Array(at + 0x30, items, rules.Length);
            for (int i = 0; i < rules.Length; i++) Ptr(items + 8 * i, rules[i]);
        }
    }

    static uint H(string owner, string member) => ParticlePropertyNames.Hash(owner, member);

    /// <summary>
    /// test_fx: effect "test_fx_burst" (loops, 2 s) fires emitter "test_fx_emit" with particle "test_fx_spark":
    /// 10 particles/s living 1 s, spawned in a 0.5 m sphere, moving up at 2 m/s, gravity -1, 0.5 m wide, red,
    /// an 8-frame flipbook, two textures, one model, one spawned effect, a model map of two hashes.
    /// </summary>
    static byte[] Synthetic(Action<Page> tweak = null, int burstWindow = 0)
    {
        var p = new Page();
        p.Str(0x10, "test_fx");
        p.Ptr(0x28, 0x100); p.Ptr(0x30, 0x180); p.Ptr(0x38, 0x200);
        p.Dict(0x100, 0x300, 0x400);
        p.Dict(0x180, 0x320, 0x800);
        p.Dict(0x200, 0x340, 0x1000);
        // effect
        p.F32(0x400 + 0x18, 4.2f);
        p.Str(0x400 + 0x20, "test_fx_burst");
        p.Array(0x400 + 0x38, 0x360, 1); p.Ptr(0x360, 0x700);
        p.I32(0x400 + 0x50, -1);
        p.F32(0x400 + 0x78, 2); p.F32(0x400 + 0x7C, 2); p.F32(0x400 + 0x80, 1); p.F32(0x400 + 0x84, 1);
        p.Prop(0x400 + 0xC0 + 2 * 0x40, H("ptxEffectRule", "zoomScalar"), (0, new Vector4(100, 100, 0, 0)));
        // event
        p.F32(0x700 + 0x10, 0); p.F32(0x700 + 0x14, burstWindow == 0 ? 1 : 0.005f);
        p.Str(0x700 + 0x40, "test_fx_emit"); p.Str(0x700 + 0x48, "test_fx_spark");
        p.Ptr(0x700 + 0x50, 0x800); p.Ptr(0x700 + 0x58, 0x1000);
        for (int i = 0; i < 4; i++) p.F32(0x700 + 0x68 + 4 * i, 1);
        p.U32(0x700 + 0x78, 0xFFFFFFFF); p.U32(0x700 + 0x7C, 0xFFFFFFFF);
        // emitter
        p.Str(0x800 + 0x20, "test_fx_emit");
        p.Ptr(0x800 + 0x30, 0xB00); p.Ptr(0x800 + 0x38, 0xD00);
        const string E = "ptxEmitterRule";
        p.Prop(0x800 + 0x48 + 0 * 0x40, H(E, "spawnRateOverTime"), (0, new Vector4(10, 10, 0, 0)));
        p.Prop(0x800 + 0x48 + 2 * 0x40, H(E, "particleLife"), (0, new Vector4(1, 1, 0, 0)));
        p.Prop(0x800 + 0x48 + 4 * 0x40, H(E, "speedScalar"), (0, new Vector4(1, 1, 0, 0)));
        p.Prop(0x800 + 0x48 + 5 * 0x40, H(E, "sizeScalar"), (0, new Vector4(100, 100, 100, 0)));
        // creation domain: sphere of 0.5 m at the origin; target domain: box at (0, 0, 2) of no size
        p.Prop(0xB00 + 8, H("ptxCreationDomain", "position"), (0, Vector4.Zero));
        p.Prop(0xB00 + 8 + 2 * 0x40, H("ptxCreationDomain", "sizeOuter"), (0, new Vector4(0.5f, 0.5f, 0.5f, 0)));
        p.U32(0xB00 + 0x188, 0); p.U32(0xB00 + 0x18C, 1);
        p.Prop(0xD00 + 8, H("ptxTargetDomain", "position"), (0, new Vector4(0, 0, 2, 0)));
        p.U32(0xD00 + 0x188, 1); p.U32(0xD00 + 0x18C, 0);
        // particle rule: Age(1), Acceleration(2), Size(7), AnimateTexture(17), Colour(19), Sprite(27)
        int r = 0x1000;
        p.Str(r + 0x70, "other_fx");
        p.Str(r + 0x178, "test_fx_spark");
        p.U32(r + 0x180, 1u << 1 | 1u << 2 | 1u << 7 | 1u << 17 | 1u << 19 | 1u << 27);
        int[] beh = { 0x1800, 0x1A00, 0x1C00, 0x1E00, 0x2000, 0x2200 };
        p.Array(r + 0x188, 0x3600, beh.Length);
        for (int i = 0; i < beh.Length; i++) p.Ptr(0x3600 + 8 * i, beh[i]);
        p.Prop(0x1A00 + 0x08, H("ptxu_Acceleration", "xyzMin"), (0, new Vector4(0, 0, -1, 0)));
        p.Prop(0x1C00 + 0x08, H("ptxu_Size", "whdMin"), (0, new Vector4(0.5f, 0.5f, 0, 0)), (1, new Vector4(1, 1, 0, 0)));
        p.Prop(0x1E00 + 0x08, H("ptxu_AnimateTexture", "animRate"));
        p.U32(0x1E00 + 0x4C, 7);
        p.Prop(0x2000 + 0x08, ParticlePropertyNames.ColourRgbaMin, (0, new Vector4(1, 0, 0, 1)), (1, new Vector4(1, 0, 0, 0)));
        p.U64(r + 0x2F0, 0x1122334455667788UL);
        p.U64(r + 0x2F0 + 3 * 8, 0xAABBUL);
        p.Array(r + 0x3B0, 0x3000, 1);
        p.Str(0x3000, "ptfx_model_x/ptfx_model_x"); p.U32(0x3010, 0xCAFE);
        // model map: two slots, keys 9 and 7 chained in slot 0
        p.Ptr(0x40, 0x3400); p.U32(0x48, 2); p.U32(0x50, 2);
        p.Ptr(0x3400, 0x3500);
        p.U32(0x3500, 9); p.Ptr(0x3510, 0x3520);
        p.U32(0x3520, 7);
        tweak?.Invoke(p);
        return p.B;
    }

    [Fact]
    public void Synthetic_dictionary_decodes_rules_timing_domains_and_behaviours()
    {
        var sys = Synthetic();
        Assert.True(ParticleDictionary.LooksLike(sys));
        var d = ParticleDictionary.Load(sys);
        Assert.Empty(d.Issues);
        Assert.Equal("test_fx", d.Name);
        var e = Assert.Single(d.Effects);
        Assert.Equal("test_fx_burst", e.Name);
        Assert.Equal(-1, e.NumLoops);
        Assert.Equal(2f, e.DurationMax);
        var ev = Assert.Single(e.Events);
        Assert.Equal(("test_fx_emit", "test_fx_spark"), (ev.EmitterRule, ev.ParticleRule));
        Assert.Equal(1f, ev.EndRatio);
        Assert.Equal("ptxEffectRule:m_zoomScalarKFP", e.Properties[2].Name);

        var em = Assert.Single(d.Emitters);
        Assert.Equal(2, em.Domains.Count);
        Assert.Equal(ParticleDomainShape.Sphere, em.Creation!.Shape);
        Assert.Equal("target", em.Target!.Kind);
        Assert.Equal("ptxEmitterRule:m_spawnRateOverTimeKFP", em.Properties[0].Name);
        Assert.Equal(0x61C50318u, em.Properties[0].Hash);

        var pr = Assert.Single(d.Particles);
        Assert.Equal(new[] { "ptxu_Age", "ptxu_Acceleration", "ptxu_Size", "ptxu_AnimateTexture", "ptxu_Colour", "ptxd_Sprite" }, pr.Behaviours.Select(b => b.Type));
        Assert.Equal(8, pr.FlipbookFrames);
        Assert.Equal(new[] { new ParticleTextureRef(0, 0x1122334455667788UL), new ParticleTextureRef(3, 0xAABBUL) }, pr.Textures);
        Assert.Equal(new ParticleModelRef("ptfx_model_x", 0xCAFE), Assert.Single(pr.Models));
        Assert.Equal("other_fx", Assert.Single(pr.SpawnedEffects));
        Assert.Equal(new uint[] { 7, 9 }, d.ModelHashes);
        Assert.Empty(d.SamplerModelHashes);
    }

    [Fact]
    public void Keyframes_interpolate_and_clamp()
    {
        var prop = new ParticleProperty { Hash = 1, Keys = new[] { new ParticleKey(0, new Vector4(0)), new ParticleKey(0.5f, new Vector4(10)), new ParticleKey(1, new Vector4(20)) } };
        Assert.Equal(5f, prop.Evaluate(0.25f).X, 4);
        Assert.Equal(15f, prop.Evaluate(0.75f).X, 4);
        Assert.Equal(20f, prop.Evaluate(2f).X);
        Assert.Equal(0f, prop.Evaluate(-1f).X);
        Assert.Equal(new Vector4(3), new ParticleProperty().Evaluate(0.5f, new Vector4(3)));
        Assert.Equal("0x00000001", prop.Name);
    }

    [Fact]
    public void Broken_rule_is_reported_and_the_others_still_read()
    {
        var sys = Synthetic(p => p.U64(0x320, 0x5000_7FF8UL)); // emitter pointer to the page's last bytes
        var d = ParticleDictionary.Load(sys);
        Assert.Contains(d.Issues, i => i.StartsWith("emitter rule 1"));
        Assert.Single(d.Effects);
        Assert.Single(d.Particles);
        Assert.Empty(d.Emitters);
    }

    [Fact]
    public void Random_bytes_and_drawables_are_not_dictionaries()
    {
        var rnd = new Random(3);
        var junk = new byte[0x4000];
        rnd.NextBytes(junk);
        Assert.False(ParticleDictionary.LooksLike(junk));
        Assert.False(ParticleDictionary.LooksLike(new byte[0x40]));
        var mismatch = Synthetic(p => p.U16(0x180 + 0x28, 5));
        Assert.False(ParticleDictionary.LooksLike(mismatch));
    }

    [Fact]
    public void Simulation_spawns_at_the_rate_moves_up_and_is_repeatable()
    {
        var d = ParticleDictionary.Load(Synthetic());
        var a = new ParticleSimulation(d, "test_fx_burst", seed: 5);
        a.Advance(0.5f);
        // 10/s for 0.5 s
        Assert.InRange(a.Particles.Count, 4, 6);
        a.Advance(1.0f);
        // life 1 s: steady state ~10
        Assert.InRange(a.Particles.Count, 9, 11);
        Assert.All(a.Particles, p => Assert.True(p.Velocity.Z > 1f && p.Velocity.Z < 2.01f));
        var oldest = a.Particles.OrderByDescending(p => p.Age).First();
        Assert.True(oldest.Position.Z > 1f, "particles rise from the target-domain velocity");

        var b = new ParticleSimulation(d, "test_fx_burst", seed: 5);
        b.Advance(1.5f);
        Assert.Equal(a.Particles.Select(p => p.Position), b.Particles.Select(p => p.Position));

        var s = a.Sprites();
        Assert.All(s, x => Assert.InRange(x.Width, 0.49f, 1.01f));
        Assert.All(s, x => { Assert.Equal(1f, x.Colour.X); Assert.Equal(0f, x.Colour.Y); });
        Assert.All(s, x => Assert.InRange(x.Frame, 0, 7));

        a.Seek(0.5f);
        Assert.InRange(a.Particles.Count, 4, 6);
    }

    [Fact]
    public void One_shot_burst_spawns_its_count_once_and_finishes_without_loop()
    {
        var d = ParticleDictionary.Load(Synthetic(p => p.I32(0x400 + 0x50, 0), burstWindow: 1));
        var sim = new ParticleSimulation(d, "test_fx_burst") { Loop = false };
        sim.Advance(0.1f);
        Assert.Equal(10, sim.Particles.Count);
        sim.Advance(0.5f);
        Assert.Equal(10, sim.Particles.Count);
        sim.Advance(3f);
        Assert.True(sim.Finished);
        Assert.Empty(sim.Particles);

        var looping = new ParticleSimulation(d, "test_fx_burst") { Loop = true };
        looping.Advance(3.5f);
        Assert.False(looping.Finished);
    }

    [Fact]
    public void Domain_samples_stay_inside_their_shape()
    {
        var d = ParticleDictionary.Load(Synthetic());
        var sim = new ParticleSimulation(d, "test_fx_burst");
        var sphere = d.Emitters[0].Creation!;
        for (int i = 0; i < 200; i++) Assert.True(sim.Sample(sphere, 0).Length() <= 0.5001f);
        var box = d.Emitters[0].Target!;
        Assert.Equal(new Vector3(0, 0, 2), sim.Sample(box, 0));
    }

    static ParticleImage Sheet(int cols, int rows, int cell)
    {
        int w = cols * cell, h = rows * cell;
        var rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y / cell * cols + x / cell;
                byte v = (byte)(i * 25 + x % cell);
                int o = (y * w + x) * 4;
                rgba[o] = rgba[o + 1] = rgba[o + 2] = v; rgba[o + 3] = 255;
            }
        return ParticleImage.FromRgba(rgba, w, h);
    }

    [Fact]
    public void Flipbook_grid_guess_finds_the_layout()
    {
        var img = Sheet(4, 2, 32);
        Assert.True(img.LuminanceAlpha);
        Assert.Equal((4, 2), ParticleRenderer.GuessGrid(img, 8));
        Assert.Equal((1, 1), ParticleRenderer.GuessGrid(img, 1));
    }

    [Fact]
    public void Renderer_draws_a_sprite_where_it_projects_and_keeps_transparency()
    {
        var cam = new ParticleCamera { Target = Vector3.Zero, Yaw = 0, Pitch = 0, Distance = 5, Grid = false, Transparent = true };
        var sprite = new ParticleSprite(Vector3.Zero, 1, 1, 0, new Vector4(1, 0, 0, 1), 0, 0, ParticleBlend.Alpha, false);
        var rgba = ParticleRenderer.RenderRgba(new[] { sprite }, _ => null, cam, 64, 64);
        int centre = (32 * 64 + 32) * 4;
        Assert.True(rgba[centre] > 200 && rgba[centre + 1] < 10 && rgba[centre + 3] > 200);
        Assert.Equal(0, rgba[3]); // corner stays transparent

        cam.Transparent = false;
        cam.Grid = true;
        var pixels = new int[64 * 64];
        ParticleRenderer.RenderBgra(new[] { sprite with { Blend = ParticleBlend.Additive } }, _ => null, cam, 64, 64, pixels);
        Assert.True(((pixels[32 * 64 + 32] >> 16) & 0xFF) > 200);
        Assert.Equal(0xFF, (pixels[0] >> 24) & 0xFF);
        Assert.Null(ParticleRenderer.Project(cam, 64, 64, cam.Eye + (cam.Eye - cam.Target)));
    }

    [Fact]
    public void Definition_exports_as_json_and_xml()
    {
        var d = ParticleDictionary.Load(Synthetic());
        using var json = JsonDocument.Parse(ParticleExport.ToJsonText(d, "test_fx_burst"));
        var root = json.RootElement;
        Assert.Equal("test_fx", root.GetProperty("dictionary").GetString());
        Assert.Equal("test_fx_spark", root.GetProperty("particles")[0].GetProperty("name").GetString());
        Assert.Equal("0x1122334455667788", root.GetProperty("particles")[0].GetProperty("textures")[0].GetProperty("hash").GetString());
        var rate = root.GetProperty("emitters")[0].GetProperty("properties")[0];
        Assert.Equal("ptxEmitterRule:m_spawnRateOverTimeKFP", rate.GetProperty("name").GetString());
        Assert.Equal(10, rate.GetProperty("keys")[0].GetProperty("x").GetDouble());

        var xml = XDocument.Parse(ParticleExport.ToXmlText(d));
        Assert.Equal("ParticleDictionary", xml.Root!.Name.LocalName);
        Assert.Equal("test_fx_burst", xml.Root.Element("effects")!.Element("effect")!.Attribute("name")!.Value);
        Assert.Equal(2, xml.Root.Element("models")!.Elements("model").Count());
        Assert.Throws<ArgumentException>(() => ParticleExport.ToJson(d, "nope"));
    }

    [Fact]
    public void Frames_export_writes_a_png_sequence_and_a_flipbook_sheet()
    {
        var d = ParticleDictionary.Load(Synthetic());
        var sim = new ParticleSimulation(d, "test_fx_burst");
        var dir = Path.Combine(Path.GetTempPath(), "vanta_ptfx_" + Guid.NewGuid().ToString("N"));
        try
        {
            var cam = new ParticleCamera { Target = new Vector3(0, 0, 1), Distance = 6, Transparent = true, Grid = false };
            var written = ParticleExport.ExportFrames(sim, _ => null, cam, dir, "test_fx_burst", 64, 48, 10, 5, cell: 32);
            Assert.Equal(6, written.Count);
            Assert.True(File.Exists(Path.Combine(dir, "test_fx_burst_0004.png")));
            var sheet = File.ReadAllBytes(Path.Combine(dir, "test_fx_burst_flipbook.png"));
            Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, sheet.Take(4));
            // 5 frames -> 3 x 2 cells of 32 px
            Assert.Equal(96, System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(sheet.AsSpan(16)));
            Assert.Equal(64, System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(sheet.AsSpan(20)));
            Assert.Equal(0f, sim.Time); // restarted after the export
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    /// <summary>A real dictionary of data.rpf (skipped without GTA6_GAME_DIR or on another game build).</summary>
    [SkippableFact]
    public void Real_data_dictionary_decodes_and_plays()
    {
        TestEnv.RequireGame();
        var archive = TestEnv.OpenArchive("data.rpf");
        byte[] sys;
        try { sys = archive.LoadResourceSegments(0xB32010).VirtualData; }
        catch (Exception ex) when (ex is IOException or InvalidDataException) { throw new SkipException(ex.Message); }
        Skip.IfNot(ParticleDictionary.LooksLike(sys), "No particle dictionary at the known offset (another game build).");
        var d = ParticleDictionary.Load(sys);
        Assert.Empty(d.Issues);
        Assert.Equal("anm_ci_sc", d.Name);
        var e = Assert.Single(d.Effects);
        Assert.Equal("anm_ci_safe_cracking_spray", e.Name);
        Assert.Equal(2, e.Events.Count);
        Assert.All(d.Particles, p => Assert.NotEmpty(p.Textures));
        var sim = new ParticleSimulation(d, e.Name);
        sim.Advance(0.5f);
        Assert.NotEmpty(sim.Particles);
        Assert.NotEmpty(ParticleExport.ToJsonText(d));
    }

    [SkippableFact]
    public void Real_data_archive_scan_finds_the_dictionaries()
    {
        TestEnv.RequireGame();
        var archive = TestEnv.OpenArchive("data.rpf");
        string old = ParticleCatalog.CacheFolder;
        ParticleCatalog.CacheFolder = Path.Combine(Path.GetTempPath(), "vanta_particles_test_" + Guid.NewGuid().ToString("N"));
        try
        {
            var found = ParticleCatalog.Scan(archive);
            Skip.If(found.Count == 0, "No particle dictionaries in this archive (another game build).");
            int effects = found.Sum(f => f.Effects.Count);
            Assert.True(found.Count >= 50, $"{found.Count} dictionaries, {effects} effects");
            // With an index every untyped resource is a candidate, the large dictionaries included.
            if (ParticleCatalog.IndexFolders.Any(f => File.Exists(Path.Combine(f, "data.json"))))
            {
                Assert.True(found.Count >= 140, $"{found.Count} dictionaries, {effects} effects");
                Assert.Contains(found, f => f.Name == "core");
                var issues = found.SelectMany(f => ParticleDictionary.Load(archive.LoadResourceSegments(f.Offset).VirtualData).Issues.Select(i => f.Name + ": " + i)).ToList();
                Assert.True(issues.Count == 0, string.Join("\n", issues.Take(10)));
            }
        }
        finally
        {
            try { Directory.Delete(ParticleCatalog.CacheFolder, true); } catch (IOException) { }
            ParticleCatalog.CacheFolder = old;
        }
    }
}
