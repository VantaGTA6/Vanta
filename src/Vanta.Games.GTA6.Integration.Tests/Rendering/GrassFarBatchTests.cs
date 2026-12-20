using System.Linq;
using Vanta.Games.GTA6.Integration.Map;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Rendering;

public class GrassFarBatchTests
{
	[Fact]
	public void ThinningKeepsAboutTheRequestedShareAndIsStable()
	{
		var all = Enumerable.Range(0, 10000).Select(_ => new GrassInstance()).ToArray();
		var half = GTA6Map.ThinGrass(all, 0.5f);
		Assert.InRange(half.Length, 4700, 5300);
		Assert.Equal(half, GTA6Map.ThinGrass(all, 0.5f));
		Assert.Same(all, GTA6Map.ThinGrass(all, 1f));
		// A smaller share is a subset of a larger one, so density steps never reshuffle the grass.
		var quarter = GTA6Map.ThinGrass(all, 0.25f);
		Assert.True(quarter.All(half.Contains));
	}

	[Fact]
	public void ThinningSpreadsAcrossTheBatch()
	{
		var all = Enumerable.Range(0, 4000).Select(_ => new GrassInstance()).ToArray();
		var kept = GTA6Map.ThinGrass(all, 0.5f).Select(g => System.Array.IndexOf(all, g)).ToArray();
		// Every contiguous quarter of the batch keeps a similar share (no clumping by index).
		for (int q = 0; q < 4; q++)
			Assert.InRange(kept.Count(i => i / 1000 == q), 400, 600);
	}
}
