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
}
