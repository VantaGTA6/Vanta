using System.Linq;
using Vanta.Core.Engine;
using Vanta.Forms.Explorer;
using Vanta.Forms.Utilities;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Explorer;

public class ExplorerSettingsTests
{
    [Fact]
    public void NewestFirstWithoutRepeatsAndWithinTheLimit()
    {
        var list = PathList.AddTo(PathList.Parse(@"a\1|a\2|A\1||"), @"a\2", 3);
        Assert.Equal(new[] { @"a\2", @"a\1" }, list);
        Assert.Equal(new[] { @"b\3", @"a\2" }, PathList.AddTo(list, @"b\3", 2));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("a|b")]
    public void PathThatCannotBeKeptIsIgnored(string path) => Assert.Equal(new[] { "x" }, PathList.AddTo(new[] { "x" }, path, 5));

    [Fact]
    public void PathsWithSpacesSurviveTheSetting()
    {
        var list = new PathList(new Setting("Test.Paths", ""), 5);
        list.Add(@"GTA6\packs.rpf\drawables (ydr)\a b.ydr");
        list.Add(@"C:\My files\door.ydr");
        Assert.Equal(new[] { @"C:\My files\door.ydr", @"GTA6\packs.rpf\drawables (ydr)\a b.ydr" }, list.Items);
        Assert.True(list.Contains(@"gta6\PACKS.rpf\drawables (ydr)\a b.ydr"));
        list.Remove(@"c:\my files\DOOR.ydr");
        Assert.Single(list.Items);
        list.Clear();
        Assert.Empty(list.Items);
    }

    [Fact]
    public void SettingsOfAnOlderVersionStillHaveUsableDefaults()
    {
        // A settings file written before these existed leaves them at their defaults.
        var defaults = new[] { ExploreForm.PreviewVisibleSetting, ExploreForm.PreviewWidthSetting, ExploreForm.SideBarLabelsSetting, ExploreForm.GallerySetting, ExploreForm.FavouritesSetting, ExploreForm.RecentSetting };
        Assert.Equal(defaults.Length, defaults.Select(s => s.Name).Distinct().Count());
        Assert.All(defaults, s => Assert.StartsWith("Explorer.", s.Name));
        Assert.All(defaults, s => Assert.False(s.RequireRestart));
        Assert.True(ExploreForm.PreviewWidthSetting.GetInt() >= 220);
        Assert.Empty(PathList.Parse(ExploreForm.RecentSetting.GetString()));
    }
}
