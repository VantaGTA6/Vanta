using System.Collections.Generic;
using System.Numerics;
using Vanta.Games.GTA6.Integration.Ped;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Ped;

public class PedCoverTests
{
    /// <summary>A flat sheet facing +Y, 1 cm grid, from x = 0 to <paramref name="cells"/> cm.</summary>
    static (Vector3[] P, Vector3[] N, ushort[] I) Sheet(float y, int cells)
    {
        var p = new List<Vector3>(); var n = new List<Vector3>(); var i = new List<ushort>();
        for (int a = 0; a <= cells; a++) for (int b = 0; b <= 4; b++) { p.Add(new Vector3(a * 0.01f, y, b * 0.01f)); n.Add(Vector3.UnitY); }
        for (int a = 0; a < cells; a++) for (int b = 0; b < 4; b++)
        {
            ushort q = (ushort)(a * 5 + b);
            i.AddRange(new[] { q, (ushort)(q + 1), (ushort)(q + 5), (ushort)(q + 1), (ushort)(q + 6), (ushort)(q + 5) });
        }
        return (p.ToArray(), n.ToArray(), i.ToArray());
    }

    [Fact]
    public void Cull_DropsOnlyWhatTheGarmentOnTopCovers()
    {
        var (p, n, i) = Sheet(0f, 20);
        var over = new PedCover.Surface();
        var (q, m, j) = Sheet(0.01f, 10);
        over.Add(q, m, j);
        var kept = PedCover.Cull(p, n, i, over, out int dropped);
        Assert.InRange(dropped, 80, 100);
        Assert.Equal(i.Length / 3 - dropped, kept.Length / 3);

        var far = new PedCover.Surface();
        var (r, s, k) = Sheet(0.2f, 20);
        far.Add(r, s, k);
        Assert.Same(i, PedCover.Cull(p, n, i, far, out dropped));
        Assert.Equal(0, dropped);
    }

    [Theory]
    [InlineData("outer", "top", true)]
    [InlineData("top", "outer", false)]
    [InlineData("feet", "body lower", true)]
    [InlineData("top", "bottom", false)]
    public void IsOver_KnowsTheOrderOfTheClothes(string over, string under, bool yes) => Assert.Equal(yes, PedCover.IsOver(over, under));
}
