using System.Linq;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Map;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Map;

public class MapModelSearchTests
{
    private static readonly MapEditAsset[] Models = new[]
    {
        "airbus_batchlod", "bk04_foyer_bench", "explode_box", "prop_am_bench_22a", "prop_am_bench_22a_lod", "prop_am_bin_01", "s02_w01_040_slod2",
    }.Select((name, i) => new MapEditAsset(name, $"levels.rpf@{i:x}")).ToArray();

    private static string[] Find(string query, int limit, out int total) =>
        MapModelSearch.Find(Models, query, limit, out total).Select(m => m.Name).ToArray();

    [Fact]
    public void Every_word_counts_in_any_order()
    {
        Assert.Equal(["prop_am_bench_22a", "prop_am_bench_22a_lod"], Find("bench prop", 10, out int total));
        Assert.Equal(2, total);
        Assert.Empty(Find("bench airbus", 10, out _));
    }

    [Fact]
    public void Props_come_first_and_distant_models_last()
    {
        Assert.Equal(["prop_am_bench_22a", "prop_am_bin_01", "bk04_foyer_bench", "explode_box", "prop_am_bench_22a_lod", "airbus_batchlod", "s02_w01_040_slod2"],
            Find("  ", 10, out _));
        Assert.Equal(["prop_am_bench_22a", "bk04_foyer_bench"], Find("prop_am_bench", 1, out _).Concat(Find("bk04", 1, out _)));
    }

    [Fact]
    public void The_total_counts_what_the_limit_leaves_out()
    {
        Assert.Equal(2, Find(null, 2, out int total).Length);
        Assert.Equal(Models.Length, total);
    }

    [Theory]
    [InlineData("airbus_batchlod", true)]
    [InlineData("s02_slod2", true)]
    [InlineData("explode_box", false)]
    [InlineData("lodge_sign", false)]
    public void Distant_models_are_told_by_their_name(string name, bool distant) => Assert.Equal(distant, MapModelSearch.IsDistant(name));
}
