using System.IO;
using System.Linq;
using Vanta.Games.GTA6.Integration.Vehicles;
using Vanta.Games.GTA6.RPF9;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Vehicles;

/// <summary>
/// The vehicle data on the real game: configurations, parts on their data bones, wheels and part colours (skipped
/// without GTA6_GAME_DIR and SIXNG_INDEX; the first run reads and caches the vehicle metadata, about a minute).
/// </summary>
[Trait("Category", "VehicleExtras")]
public class VehicleExtrasRealDataTests
{
    static VehicleLoader _loader;

    static VehicleLoader Loader()
    {
        TestEnv.RequireGame();
        var index = TestEnv.Setting("SIXNG_INDEX");
        Skip.IfNot(index.Length > 0 && File.Exists(Path.Combine(index, "packs.json")), "archive index with packs.json not found (set SIXNG_INDEX).");
        _loader ??= VehicleLoader.TryCreate(TestEnv.GameDir, index, null, out var why) ?? throw new SkipException(why);
        Skip.If(_loader.Meta() == null, _loader.MetaUnavailable ?? "no vehicle metadata");
        return _loader;
    }

    [SkippableFact]
    public void Metadata_has_the_tables_the_viewer_uses()
    {
        var t = Loader().Meta()!;
        Assert.True(t.Configs.Count > 3000);
        Assert.True(t.PartSets.Count > 200);
        Assert.True(t.Colours.Count > 1000);
        Assert.True(t.Patterns.Count > 100);
        Assert.True(t.StickerEntries.Count > 1000);
        Assert.True(t.NamedColours.Count > 100);
    }

    [SkippableFact]
    public void Infernus2_opens_on_its_first_configuration_with_data_parts_and_wheels()
    {
        var l = Loader();
        var s = new Gta6VehicleSession(l, "infernus2");
        Assert.True(s.Configurations.Count > 1);
        Assert.Equal(0, s.Configuration);
        Assert.StartsWith("rim_", s.Rims[s.Rim]);
        Assert.StartsWith("tyre_", s.Tyres[s.Tyre]);
        Assert.Contains(s.Parts, p => p.FromData && p.Enabled);
        Assert.NotEmpty(s.PaintPresets);
        Assert.True(s.Colours.Count > 100);
        var (pack, report) = s.Build();
        Assert.NotNull(pack?.Piece);
        Assert.Contains("configuration", report);
        Assert.Contains(s.LastAssembly!.Parts, p => p.How.StartsWith("game data"));
        Assert.Equal(4, s.LastAssembly.Wheels.Count(w => w.Contains("collision disc")));
        // brakes from the configuration sit on every wheel
        Assert.Contains(s.LastAssembly.Drawable.Geometries, g => g.Name.StartsWith("brakedisc_") || g.Name.StartsWith("drumbrake_"));
    }

    [SkippableFact]
    public void Part_colours_take_the_body_paint_and_the_users_colour()
    {
        var l = Loader();
        var setup = l.Setup("infernus2")!;
        var looks = setup.Looks(setup.Configs[0].Config)!;
        Assert.Contains(looks, p => p.IsPrimary);
        var paint = new Vanta.Core.Engine.VehiclePaintSettings { Primary = 0xffff0000u };
        var look = VehiclePaint.Look(looks, null, 0.5f, paint, paint.Primary, rim: false);
        int id = System.Array.FindIndex(looks, p => p.IsPrimary);
        Assert.Equal(new byte[] { 255, 0, 0, 255 }, look.Rgba.Skip(id * 4).Take(4).ToArray());
        int other = System.Array.FindIndex(looks, p => !p.IsPrimary && p.Page == 3);
        if (other >= 0) Assert.NotEqual(new byte[] { 255, 0, 0, 255 }, look.Rgba.Skip(other * 4).Take(4).ToArray());
    }

    static VehicleLoader _textured;

    /// <summary>A loader that reads textures from the game's texture archives (sticker pictures live there).</summary>
    static VehicleLoader TexturedLoader()
    {
        Loader();
        if (_textured != null) return _textured;
        var manager = new Rpf9FileManager(new GTA6Game());
        foreach (var file in Directory.EnumerateFiles(TestEnv.GameDir, "*.ttpf", SearchOption.AllDirectories))
            manager.AllArchives.Add(TestEnv.OpenArchive(Path.GetRelativePath(TestEnv.GameDir, file)));
        manager.InitArchivesComplete();
        Skip.If(manager.TexturesByHash.Count == 0, "no texture archives");
        return _textured = VehicleLoader.TryCreate(TestEnv.GameDir, TestEnv.Setting("SIXNG_INDEX"), null, out _,
            manager.TryLoadTextureByHash, manager.TryGetTexturePng, manager.TexturesByHash)!;
    }

    [SkippableFact]
    public void Liveries_cut_sticker_meshes_out_of_the_body()
    {
        var l = TexturedLoader();
        string found = null; System.Collections.Generic.List<VehicleLiveryInfo> liveries = null;
        foreach (var v in l.Vehicles().Select(v => v.Model).OrderBy(m => m).Take(400))
        {
            var setup = l.Setup(v);
            if (setup == null) continue;
            var fit = setup.HasData ? setup.Fit(setup.Configs[0].Config, _ => null) : null;
            var ls = VehicleLivery.Liveries(setup, fit);
            if (ls.Any(x => x.Stickers.Count > 0)) { found = v; liveries = ls; break; }
        }
        Skip.If(found == null, "no vehicle with stickers among the first 400");
        var s = new Gta6VehicleSession(l, found);
        Assert.NotEmpty(s.Liveries);
        s.Livery = -1;
        s.Build();
        var d = s.LastAssembly!.Drawable;
        var stickers = liveries.SelectMany(x => x.Stickers).Take(64).ToList();
        var decals = VehicleLivery.Decals(d, stickers, l.Load(found, 0)!.Value.Name,
            g => VehiclePaint.IsPartColoured(d, g), n => 1000 + n);
        Assert.NotEmpty(decals);
        // the preview draws them with the sticker pictures
        int pick = s.Liveries.Count - 1;
        s.Livery = pick;
        var (pack, report) = s.Build();
        Assert.Contains("livery ", report);
        var meshes = pack.Piece.AllModels.SelectMany(m => m.Meshes).ToList();
        Assert.Contains(meshes, m => m.Textures?.Any(t => t?.Name?.StartsWith("sticker ") == true) == true);
        // and the GLB carries them as blended materials with their pictures
        string dir = Path.Combine(Path.GetTempPath(), "vanta-livery-" + System.Guid.NewGuid().ToString("N"));
        try
        {
            s.Export(dir);
            var glb = Directory.GetFiles(dir, "*.glb", SearchOption.AllDirectories).Single();
            string json = System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(glb));
            Assert.Contains("\"name\":\"livery/", json);
            Assert.Contains("\"game_uv\"", json);
            Assert.Contains("BLEND", json);
        }
        finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
        foreach (var g in decals)
        {
            Assert.StartsWith("livery/", g.Name);
            Assert.All(g.Uv0, uv => Assert.InRange(uv.X, -1e-4f, 1.0001f));
            Assert.Equal(0, g.Indices.Length % 3);
        }
    }

    [SkippableFact]
    public void Plates_carry_the_chosen_design_and_text_in_preview_and_glb()
    {
        var l = TexturedLoader();
        var s = new Gta6VehicleSession(l, "infernus2");
        Skip.IfNot(s.HasPlates, "no plate table");
        Assert.Contains(s.Plates, p => p.StartsWith("Leonida"));
        Assert.Equal(8, s.PlateShown().Length);
        s.PlateText = "vanta 6";
        Assert.Equal("VANTA 6 ", s.PlateShown());
        s.Livery = -1;
        var (pack, report) = s.Build();
        Assert.Contains("plate ", report);
        var d = s.LastAssembly!.Drawable;
        var meshes = pack.Piece.AllModels.SelectMany(m => m.Meshes).ToList();
        Assert.Contains(meshes, m => m.Textures?.FirstOrDefault()?.Name == "plate");
        // only the plate's face: body, rims, tyres and plate mounts bind the same default texture and keep their colours
        Assert.All(meshes.Where(m => m.Textures?.FirstOrDefault()?.Name == "plate"), m => Assert.Matches("^veh_(bike_)?plate_", m.Name));
        var withText = d.EmbeddedTextures.Values.Where(t => t.Hash >= 0x8000000000000000UL && t.Height > 1).ToList();
        Assert.NotEmpty(withText);
        // another text gives another picture
        s.PlateText = "12345678";
        s.Build();
        var other = s.LastAssembly!.Drawable.EmbeddedTextures.Values.Where(t => t.Hash >= 0x8000000000000000UL && t.Height > 1).ToList();
        Assert.DoesNotContain(other, t => withText.Any(w => w.Hash == t.Hash));
        string dir = Path.Combine(Path.GetTempPath(), "vanta-plate-" + System.Guid.NewGuid().ToString("N"));
        try
        {
            s.Export(dir);
            string json = System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(Directory.GetFiles(dir, "*.glb", SearchOption.AllDirectories).Single()));
            Assert.Contains("\"name\":\"plate\"", json);
            Assert.Contains("12345678", json);
        }
        finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    [Fact]
    public void Plate_text_is_centred_and_samples_follow_the_format()
    {
        Assert.Equal("  VICE  ", VehiclePlate.FormatText("vice", 8));
        Assert.Equal("AB C    ", VehiclePlate.FormatText("ab-c    x", 8));
        var t = VehiclePlate.SampleText(new int[] { 'A', 'I', '0', '9', ' ', ' ' }, 8, 7);
        Assert.InRange(t[0], 'A', 'I');
        Assert.InRange(t[1], '0', '9');
        Assert.Equal(' ', t[2]);
        Assert.Equal(8, t.Length);
    }

    [SkippableFact]
    public void Lamps_light_up_and_doors_open_in_preview_and_glb()
    {
        var l = TexturedLoader();
        var s = new Gta6VehicleSession(l, "infernus2");
        Assert.True(s.CanAnimate);
        s.Livery = -1;
        var (pack, report) = s.Build();
        Assert.Contains("lamps: ", report);
        var kinds = s.Lamps.Values.Select(x => x.Category).ToHashSet();
        Assert.Contains("head", kinds);
        Assert.Contains("tail", kinds);
        Assert.True(kinds.Contains("left") || kinds.Contains("right"));
        var entity = new Vanta.Core.Engine.Entity(pack.Piece);
        var anim = s.CreateAnimator(entity);
        Assert.NotNull(anim);
        var bones = entity.Skeleton.Bones;
        int door = System.Array.FindIndex(bones, b => b.Name == "door_dside_f");
        Assert.True(door >= 0);
        var closed = bones[door].AnimTransform;
        var lamps = pack.Piece.AllModels.SelectMany(m => m.Meshes).Where(m => m.Name.Contains("#headlight")).ToList();
        Assert.NotEmpty(lamps);
        var off = lamps[0].Textures[0];
        s.Effects.DoorsOpen = true; s.Effects.Lights = true; s.Effects.WheelsSpin = true;
        anim.Update(1f);
        Assert.NotEqual(closed, bones[door].AnimTransform);
        Assert.StartsWith("lamp ", lamps[0].Textures[0].Name);
        s.Effects.Lights = false;
        anim.Update(0.1f);
        Assert.Same(off, lamps[0].Textures[0]);

        s.Effects.Lights = true;
        string dir = Path.Combine(Path.GetTempPath(), "vanta-lamps-" + System.Guid.NewGuid().ToString("N"));
        try
        {
            s.Export(dir);
            string json = System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(Directory.GetFiles(dir, "*.glb", SearchOption.AllDirectories).Single()));
            Assert.Contains("\"name\":\"lamp/head/", json);
            Assert.Contains("emissiveFactor", json);
            Assert.Contains("\"animations\"", json);
            Assert.Contains("doors_bonnet_boot_wheels", json);
        }
        finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    [Fact]
    public void Lamp_bones_are_classified_by_name()
    {
        Assert.Equal("head", VehicleLights.Classify("headlight_l")!.Value.Category);
        Assert.Equal("brake", VehicleLights.Classify("breaklight_r_glass")!.Value.Category);
        Assert.Equal("tail", VehicleLights.Classify("taillight_l")!.Value.Category);
        Assert.Equal("right", VehicleLights.Classify("indicator_rf")!.Value.Category);
        Assert.Equal("left", VehicleLights.Classify("indicator_lf")!.Value.Category);
        var blue = VehicleLights.Classify("siren2")!.Value;
        Assert.Equal("siren", blue.Category);
        Assert.True(blue.Rgb.Z > blue.Rgb.X);
        Assert.Null(VehicleLights.Classify("headlightcase_l"));
        Assert.Null(VehicleLights.Classify("bodyshell"));
    }

    [Fact]
    public void Doors_swing_outward_and_children_follow()
    {
        var names = new[] { "chassis", "door_dside_f", "handle_dside_f", "door_pside_f", "wheel_lf" };
        var parents = new[] { -1, 0, 1, 0, 0 };
        var rest = new[]
        {
            System.Numerics.Matrix4x4.Identity,
            System.Numerics.Matrix4x4.CreateTranslation(-0.9f, 1f, 0.5f),
            System.Numerics.Matrix4x4.CreateTranslation(-0.95f, 0f, 0.7f),
            System.Numerics.Matrix4x4.CreateTranslation(0.9f, 1f, 0.5f),
            System.Numerics.Matrix4x4.CreateTranslation(-0.8f, 1.4f, 0.3f),
        };
        var pose = VehicleMotion.Pose(names, parents, rest, new VehicleMotionState(1, 0, 0, 0, 0));
        Assert.Equal(rest[1].Translation, pose[1].Translation);          // the hinge stays
        Assert.True(pose[2].Translation.X < rest[2].Translation.X);      // the handle (behind the hinge) moves out on the left
        var back = System.Numerics.Vector3.Transform(new System.Numerics.Vector3(0, -1, 0), pose[3]);
        Assert.True(back.X > 0.9f);                                       // the right door's back edge moves out to the right
        var steer = VehicleMotion.Pose(names, parents, rest, new VehicleMotionState(0, 0, 0, 0, 1));
        Assert.NotEqual(rest[4], steer[4]);
        Assert.Equal(rest[4].Translation, steer[4].Translation);
    }

    [Fact]
    public void Light_atlas_tracks_are_rows_from_the_bottom()
    {
        int w = 8, h = 40;
        var px = new byte[w * h * 4];
        int row = h - 1 - (2 * 12 + 2);                                   // track 2
        for (int x = 0; x < w; x += 2) { int o = (row * w + x) * 4; px[o] = 255; px[o + 1] = 255; px[o + 2] = 255; }
        var a = new LightAtlas(px, w, h);
        Assert.Equal(1f, a.Sample(2, 0, 1, 0), 3);
        Assert.Equal(0f, a.Sample(2, 1 / 30.0, 1, 0), 3);
        Assert.Equal(0f, a.Sample(1, 0, 1, 0), 3);
        Assert.Equal(0f, a.Sample(0, 0, 1, 0), 3);
    }

    [Fact]
    public void Game_uv_puts_the_sticker_centre_at_half_minus_its_position()
    {
        var m = VehicleLivery.GameUv(0.3f, 0.6f, 2f, 4f, 30f);
        float U = 0.5f - 0.3f, V = 0.5f - 0.6f;
        Assert.Equal(0.5f, U * m[0] + V * m[1] + m[4], 4);
        Assert.Equal(0.5f, U * m[2] + V * m[3] + m[5], 4);
        // larger scale = smaller sticker: one picture width spans 1/2 of the UV range
        var n = VehicleLivery.GameUv(0.5f, 0.5f, 2f, 2f, 0f);
        Assert.Equal(2.5f, 1f * n[0] + 0f * n[1] + n[4], 4);
    }
}
