using Vanta.Core.Engine;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests;

public class CutsceneCastTests
{
    static readonly string[] Peds = { "player_story000_00", "player_story000_01", "cs_lucia", "cs_jason_old", "cs_andres_deleon",
        "cs_petra_navarro", "cs_benedict_halifax", "cs_brian_heder", "hc_cs_brian_bradley", "cs_sandy", "hc_cs_sandy", "hc_cs_diego_lamora" };

    [Theory]
    [InlineData("lucia", "player_story000_00")]
    [InlineData("leadin_jason", "player_story000_01")]
    [InlineData("andres", "cs_andres_deleon")]
    [InlineData("petranavarro", "cs_petra_navarro")]
    [InlineData("halifax", "cs_benedict_halifax")]
    [InlineData("sandy", "cs_sandy")]
    [InlineData("diego", "hc_cs_diego_lamora")]
    public void PeopleAreFoundByTheirCastName(string cast, string model) =>
        Assert.Equal((model, false), CutsceneCast.Find(cast, false, Peds));

    [Theory]
    [InlineData("brian", false, "player_story000_01")]
    [InlineData("css_ufoaes_women", true, "player_story000_00")]
    [InlineData(null, false, "player_story000_01")]
    public void UnknownOrAmbiguousNamesGetAStandIn(string cast, bool woman, string model) =>
        Assert.Equal((model, true), CutsceneCast.Find(cast, woman, Peds));

    [Fact]
    public void NoPeds_NoModel() => Assert.Null(CutsceneCast.Find("lucia", true, System.Array.Empty<string>()));
}
