using System.IO;
using System.Linq;
using Vanta.Games.GTA6.Integration.Vehicles;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Vehicles;

/// <summary>Vehicle assembly on the real game (skipped without GTA6_GAME_DIR and SIXNG_INDEX, the imported index folder).</summary>
public class VehicleRealDataTests
{
    static VehicleLoader Loader()
    {
        TestEnv.RequireGame();
        var index = TestEnv.Setting("SIXNG_INDEX");
        Skip.IfNot(index.Length > 0 && File.Exists(Path.Combine(index, "levels.json")), "Imported index not found (set SIXNG_INDEX).");
        return VehicleLoader.TryCreate(TestEnv.GameDir, index, null, out var why) ?? throw new SkipException(why);
    }

    [SkippableFact]
    public void Infernus2_assembles_with_wheels_on_its_discs_and_its_lid_on_the_boot()
    {
        var l = Loader();
        Assert.True(l.Vehicles().Count > 100);
        Assert.Contains(l.Vehicles(), v => v.Model == "infernus2" && v.Lods == 3);
        var body = l.Load("infernus2", 0)!.Value;
        Assert.Equal("infernus2_hi", body.Name);
        Assert.Equal(4, body.Discs.Count(d => d.Radius > 0.3f && d.Radius < 0.32f));
        var lid = l.Load("infernus2_bonnet_01", 0)!.Value.Drawable;
        var r = VehicleAssembler.Assemble("infernus2", body.Drawable, new[] { new VehiclePartInput("infernus2_bonnet_01", "bonnet", lid) },
            new VehicleAssemblyOptions { Rim = l.Load("rim_street_001", 0)!.Value.Drawable, Tyre = l.Load("tyre_car_001", 0)!.Value.Drawable, Discs = body.Discs });
        Assert.Equal(4, r.Wheels.Count(w => w.Contains("collision disc")));
        Assert.StartsWith("boot", r.Parts.Single().Mount);
        Assert.True(r.Parts.Single().Fit > 0.9f);
        Assert.True(r.HiddenBodyTriangles > 0);
    }
}
