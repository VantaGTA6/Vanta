using System.IO;
using System.Linq;
using Vanta.Games.GTA6.Integration.Index;
using Vanta.Games.GTA6.Integration.Vehicles;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Vehicles;

/// <summary>Vehicle assembly on the real game (skipped without GTA6_GAME_DIR and the levels.rpf index).</summary>
public class VehicleRealDataTests
{
    static VehicleLoader Loader()
    {
        TestEnv.RequireGame();
        string index = IndexStore.FindDir(TestEnv.DumpsDir, "levels.json");
        Skip.If(index == null, "No archive index of levels.rpf (build the index).");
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
