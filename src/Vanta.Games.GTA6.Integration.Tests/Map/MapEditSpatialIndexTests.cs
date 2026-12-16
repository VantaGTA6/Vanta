using System;
using System.Linq;
using System.Numerics;
using Vanta.Games.GTA6.Integration.Map;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Map;

public sealed class MapEditSpatialIndexTests
{
    [Fact]
    public void CandidatesMatchAFullScanAfterTheDistanceTest()
    {
        var random = new Random(721);
        var placements = Enumerable.Range(0, 12000).Select(i => Placement(i,
            new Vector3(random.Next(-4096, 4096), random.Next(-4096, 4096), random.Next(-128, 128)),
            deleted: i % 7 == 0)).ToArray();
        var index = new MapEditSpatialIndex();
        index.Rebuild(placements);
        var camera = new Vector3(-128, 128, 0);
        foreach (float distance in new[] { 50f, 128f, 400f, 6000f })
        {
            bool IsInRange(MapEditPlacement p) => !p.Deleted && Vector3.Distance(camera, p.Position) <= distance;
            var full = placements.Where(IsInRange).Select(p => p.Key).Order();
            var indexed = index.Candidates(camera, distance).Where(IsInRange).Select(p => p.Key).Order();
            Assert.Equal(full, indexed);
        }
        Assert.InRange(index.Candidates(camera, 50f).Count(), 1, 100);
    }

    [Fact]
    public void RebuildTracksMovesDeletionsAndCellsAtTheExactCutoff()
    {
        var local = Placement(0, new Vector3(-128, 0, 0));
        var boundary = Placement(1, new Vector3(128, 0, 0));
        var distant = Placement(2, new Vector3(float.MaxValue, 0, 0));
        var index = new MapEditSpatialIndex();
        index.Rebuild([local, boundary, distant]);
        Assert.Equal(new[] { local.Key, boundary.Key }, index.Candidates(Vector3.Zero, 128).Select(p => p.Key).Order());
        Assert.Equal(distant, Assert.Single(index.Candidates(distant.Position, 128)));

        var moved = boundary with { Position = new Vector3(1024, 0, 0) };
        index.Rebuild([local with { Deleted = true }, moved]);
        Assert.Empty(index.Candidates(Vector3.Zero, 128));
        Assert.Equal(moved, Assert.Single(index.Candidates(moved.Position, 128)));
        index.Rebuild([]);
        Assert.Empty(index.Candidates(moved.Position, 128));
    }

    private static MapEditPlacement Placement(int index, Vector3 position, bool deleted = false) =>
        new($"new:{index:x32}", "levels.rpf@104c4e9010", null, position, Quaternion.Identity, Vector3.One, deleted);

    [Fact]
    public void ProjectLoadPriorityIgnoresCellOrderAndBreaksDistanceTiesByPlacementKey()
    {
        var a = Placement(0, new Vector3(-131, 0, 0));
        var b = Placement(1, new Vector3(131, 0, 0));
        var c = Placement(2, new Vector3(10, 0, 0));
        var camera = new Vector3(0, 5, 0);
        var requests = new[] { b, a, c }.Select(p => (p, Vector3.Distance(camera, p.Position))).ToArray();
        Array.Sort(requests, GTA6Map.CompareProjectLoadPriority);
        Assert.Equal(new[] { c.Key, a.Key, b.Key }, requests.Select(item => item.p.Key));
    }
}
