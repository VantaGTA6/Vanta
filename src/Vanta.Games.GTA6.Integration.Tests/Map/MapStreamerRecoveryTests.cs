using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using Vanta.Games.GTA6.Integration.Map;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Map;

// These tests use small, authored placement fixtures and require no game installation.
public sealed class MapStreamerRecoveryTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("vanta-stream-recovery-").FullName;
    private readonly MapDump _dump;

    public MapStreamerRecoveryTests()
    {
        _dump = new MapDump(_root, "fixture");
        Directory.CreateDirectory(Path.GetDirectoryName(_dump.IndexPath)!);
        Directory.CreateDirectory(Path.GetDirectoryName(_dump.SectorGridPath)!);
        File.WriteAllText(_dump.SectorGridPath, """{"cell_m":60}""");
    }

    [Fact]
    public void FailedCellTransitionPreservesPreviousSnapshotAndRetriesAfterRepair()
    {
        const string first = "fixture.rpf@1";
        const string second = "fixture.rpf@2";
        const string third = "fixture.rpf@3";
        WriteIndex((first, 10, 10), (second, 70, 10), (third, 75, 15));
        WritePlacement(first, "start");
        WritePlacement(second, "next", x: 70, y: 10);
        File.WriteAllText(_dump.PlacementPath(third), "{");

        var streamer = new MapStreamer(_dump) { RadiusCells = 0 };
        Assert.True(streamer.Update(new Vector3(15, 15, 0)));
        var previous = Assert.Single(streamer.Files);
        Assert.Equal(first, previous.Id);

        Vector3 nextPosition = new(80, 20, 0);
        Assert.ThrowsAny<JsonException>(() => streamer.Update(nextPosition));
        Assert.Equal((0, 0), streamer.Cell);
        Assert.Same(previous, Assert.Single(streamer.Files));
        Assert.Same(previous.Entities[0], Assert.Single(streamer.EntitiesInCell()));

        WritePlacement(third, "repaired", x: 75, y: 15);
        Assert.True(streamer.Update(nextPosition));
        Assert.Equal((1, 0), streamer.Cell);
        Assert.Equal(new[] { second, third }, streamer.Files.Select(f => f.Id).Order().ToArray());
        Assert.Equal(new[] { "next", "repaired" }, streamer.EntitiesInCell().Select(e => e.Name).Order());
        Assert.False(streamer.Update(nextPosition));
    }

    [Fact]
    public void FailedInitialLoadRemainsRetryableWithoutCameraMovement()
    {
        const string id = "fixture.rpf@4";
        WriteIndex((id, 10, 10));
        var streamer = new MapStreamer(_dump);
        var position = new Vector3(15, 15, 0);

        Assert.ThrowsAny<IOException>(() => streamer.Update(position));
        Assert.Null(streamer.Cell);
        Assert.Empty(streamer.Files);

        WritePlacement(id, "new");
        Assert.True(streamer.Update(position));
        Assert.Equal(id, Assert.Single(streamer.Files).Id);
        Assert.False(streamer.Update(position));
    }

    [Fact]
    public void SmallPositiveFarDistanceEnablesAndDisablesFarLodFilesWithoutMovement()
    {
        const string id = "fixture.rpf@5";
        WriteIndex((id, 110, 10));
        WritePlacement(id, "distant", "SLOD2", x: 110, y: 10);

        var streamer = new MapStreamer(_dump) { RadiusCells = 0 };
        var position = new Vector3(15, 15, 0);
        Assert.True(streamer.Update(position));
        Assert.Empty(streamer.Files);

        streamer.FarLodDistance = 0.5f;
        Assert.True(streamer.Update(position));
        Assert.Equal(id, Assert.Single(streamer.Files).Id);

        streamer.FarLodDistance = 0f;
        Assert.True(streamer.Update(position));
        Assert.Empty(streamer.Files);
    }

    [Fact]
    public void ReopeningRefreshesLodTiersAfterPlacementChangesWithoutIndexChange()
    {
        const string id = "fixture.rpf@6";
        WriteIndex((id, 10000, 10));
        var indexStamp = File.GetLastWriteTimeUtc(_dump.IndexPath);
        WritePlacement(id, "authored", "HD", x: 10000);
        AssertDistantLoad(id, expected: false);

        WritePlacement(id, "authored", "SLOD2", x: 10000);
        Assert.Equal(indexStamp, File.GetLastWriteTimeUtc(_dump.IndexPath));
        AssertDistantLoad(id, expected: true);

        WritePlacement(id, "authored", "HD", x: 10000);
        Assert.Equal(indexStamp, File.GetLastWriteTimeUtc(_dump.IndexPath));
        AssertDistantLoad(id, expected: false);
    }

    [Fact]
    public void ReopeningRefreshesLodTiersAfterSameLengthPlacementEdit()
    {
        const string id = "fixture.rpf@10";
        WriteIndex((id, 10000, 10));
        WritePlacement(id, "authored", "SLOD1", x: 10000);
        var placement = _dump.PlacementPath(id);
        var original = new FileInfo(placement);
        long length = original.Length;
        var stamp = original.LastWriteTimeUtc;
        AssertDistantLoad(id, expected: false);

        WritePlacement(id, "authored", "SLOD2", x: 10000);
        File.SetLastWriteTimeUtc(placement, stamp.AddSeconds(2));
        Assert.Equal(length, new FileInfo(placement).Length);
        AssertDistantLoad(id, expected: true);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReopeningDiscoversRepairedPlacementWithoutIndexChange(bool malformed)
    {
        const string id = "fixture.rpf@7";
        WriteIndex((id, 10000, 10));
        var indexStamp = File.GetLastWriteTimeUtc(_dump.IndexPath);
        if (malformed)
            File.WriteAllText(_dump.PlacementPath(id), "{");

        AssertDistantLoad(id, expected: false);
        WritePlacement(id, "repaired", "SLOD2", x: 10000);
        Assert.Equal(indexStamp, File.GetLastWriteTimeUtc(_dump.IndexPath));
        AssertDistantLoad(id, expected: true);
    }

    [Fact]
    public void DistantHdParentUsesItsKnownTierInsteadOfUnknownPlacementFallback()
    {
        const string parent = "fixture.rpf@8";
        const string child = "fixture.rpf@9";
        WriteIndex((parent, 110, 10), (child, 10000, 10));
        var rows = File.ReadAllLines(_dump.IndexPath);
        using var json = JsonDocument.Parse(rows[1]);
        rows[1] = JsonSerializer.Serialize(new
        {
            id = child, entities = 1, space = "world", parent_id = parent,
            bbox = json.RootElement.GetProperty("bbox"),
        });
        File.WriteAllLines(_dump.IndexPath, rows);
        WritePlacement(parent, "parent", "HD", x: 110);
        WritePlacement(child, "child", "HD", x: 10000);

        AssertDistantLoad(parent, expected: false);
        AssertDistantLoad(parent, expected: false);
    }

    private void AssertDistantLoad(string id, bool expected)
    {
        var streamer = new MapStreamer(_dump) { RadiusCells = 0, FarLodDistance = 0.5f };
        Assert.True(streamer.Update(new Vector3(15, 15, 0)));
        if (expected)
            Assert.Equal(id, Assert.Single(streamer.Files).Id);
        else
            Assert.Empty(streamer.Files);
    }

    private void WriteIndex(params (string Id, int X, int Y)[] files)
    {
        File.WriteAllLines(_dump.IndexPath, files.Select(f => JsonSerializer.Serialize(new
        {
            id = f.Id,
            entities = 1,
            space = "world",
            bbox = new[] { new[] { f.X, f.Y, 0 }, new[] { f.X + 1, f.Y + 1, 1 } },
        })));
    }

    private void WritePlacement(string id, string name, string level = "HD", int x = 10, int y = 10)
    {
        File.WriteAllText(_dump.PlacementPath(id), JsonSerializer.Serialize(new
        {
            id,
            space = "world",
            entities = new[]
            {
                new
                {
                    name,
                    model_id = "fixture.rpf@100",
                    position = new[] { x, y, 0 },
                    lod = new { level, effective_lod_dist = 250 },
                },
            },
        }));
    }

    public void Dispose()
    {
        // _root is created uniquely by this test and never points to project data.
        Directory.Delete(_root, recursive: true);
    }
}
