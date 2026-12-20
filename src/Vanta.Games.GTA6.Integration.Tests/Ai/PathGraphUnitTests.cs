#nullable enable
using System;
using System.Linq;
using Vanta.Games.GTA6.Integration.Ai;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Ai;

/// <summary>Logica pura de paths (sem jogo): half float, nomes de flags e resolucao das ligacoes.</summary>
public class PathGraphUnitTests
{
    [Theory]
    [InlineData(0x3C00, 1f)]
    [InlineData(0xC000, -2f)]
    [InlineData(0x0000, 0f)]
    [InlineData(0x4478, 4.4688f)]   // ~4,47 m/s (10 mph) como no comentario da referencia
    [InlineData(0x4AB3, 13.398f)]   // ~13,4 m/s (30 mph)
    public void Half_DecodesIeee754(int bits, float expected) => Assert.Equal(expected, PathGraph.Half((ushort)bits), 1e-3f);

    [Fact]
    public void Half_ExponentOf31IsInfinity() => Assert.True(float.IsPositiveInfinity(PathGraph.Half(0x7C00)));

    [Fact]
    public void FlagNames_UseGameNamesAndBitFallback()
    {
        Assert.Equal(new[] { "NoGps", "Junction", "bit8" }, PathGraph.NodeFlagNames((1UL << 0) | (1UL << 4) | (1UL << 8)).ToArray());
        Assert.Equal(new[] { "GpsCanGoBothWays", "ShortCut", "[two-way road]" }, PathGraph.LinkFlagNames(1u | 4u | 1u << 10).ToArray());
        Assert.Equal(51, PathGraph.NodeFlags.Length);
        Assert.Equal(11, PathGraph.LinkFlags.Length);
    }

    static byte[] Rec(ushort area, ushort idx, ushort len, byte lt, byte lf, uint flags)
    {
        var b = new byte[20];
        BitConverter.GetBytes(area).CopyTo(b, 0); BitConverter.GetBytes(idx).CopyTo(b, 2); BitConverter.GetBytes(len).CopyTo(b, 4);
        b[6] = lt; b[7] = lf; BitConverter.GetBytes(flags).CopyTo(b, 12);
        return b;
    }

    [Fact]
    public void Links_AreOwnedByFirstLinkRanges_AndCountUnresolved()
    {
        var nodes = new[]
        {
            new PathNode { Address = (1, 0), FirstLink = 0 },
            new PathNode { Address = (1, 1), FirstLink = 2 },
            new PathNode { Address = (2, 0), FirstLink = 3 },
        };
        var recs = new[]
        {
            Rec(1, 1, 10, 1, 2, 0), Rec(9, 9, 5, 1, 1, 0),   // no 0: um valido, um sem destino
            Rec(2, 0, 20, 2, 2, 1),                           // no 1
            Rec(1, 0, 30, 1, 1, 4),                           // no 2 (ultimo: vai ate o fim)
        };
        var links = PathGraph.Links(nodes, recs, out int bad);
        Assert.Equal(1, bad);
        Assert.Equal(new[] { (0, 1), (1, 2), (2, 0) }, links.Select(l => (l.From, l.To)).ToArray());
        Assert.Equal(new ushort[] { 10, 20, 30 }, links.Select(l => l.Length).ToArray());
        Assert.Equal((byte)2, links[0].LanesFrom);
        Assert.Equal(4u, links[2].Flags);
    }
}
