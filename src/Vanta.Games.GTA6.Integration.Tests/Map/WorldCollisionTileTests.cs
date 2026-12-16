using System;
using System.IO;
using System.Numerics;
using System.Threading;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Physics;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Map;

public sealed class WorldCollisionTileTests
{
    private static readonly Vector3 Minimum = new(-2f, -3f, 5f);
    private static readonly Vector3 Maximum = new(4f, 6f, 5f);

    [Fact]
    public void ValidateCollisionVertices_AllowsVerticesOnTheBoundsOfAFlatTile()
    {
        GTA6Map.ValidateCollisionVertices(VertexBytes(Minimum, Maximum, new(2f, -1f, 5f)), Minimum, Maximum);
    }

    [Theory]
    [InlineData(-2.001f, 0f, 5f)]
    [InlineData(4.001f, 0f, 5f)]
    [InlineData(0f, -3.001f, 5f)]
    [InlineData(0f, 6.001f, 5f)]
    [InlineData(0f, 0f, 4.999f)]
    [InlineData(0f, 0f, 5.001f)]
    public void ValidateCollisionVertices_RejectsVerticesOutsideTheIndexedBounds(float x, float y, float z)
    {
        var positions = VertexBytes(Minimum, Maximum, new(x, y, z));
        var error = Assert.Throws<InvalidDataException>(() => GTA6Map.ValidateCollisionVertices(positions, Minimum, Maximum));

        Assert.Contains("outside tile bounds", error.Message);
    }

    [Fact]
    public void CollisionLoadBudgetChoosesNearestBoundsAndBreaksDistanceTiesByPath()
    {
        var position = Vector3.Zero;
        var tiles = new GTA6Map.WorldCollisionTile[]
        {
            new("a-distant", new(8f, 0f, 0f), new(10f, 1f, 1f)),
            new("b-tied", new(2f, 0f, 0f), new(3f, 1f, 1f)),
            new("z-around-camera", new(-1f, -1f, -1f), new(100f, 1f, 1f)),
            new("a-tied", new(-3f, -1f, -1f), new(-2f, 0f, 0f)),
        };
        var requests = new (GTA6Map.WorldCollisionTile Tile, float DistanceSquared)[tiles.Length];
        for (int i = 0; i < tiles.Length; i++)
            requests[i] = (tiles[i], tiles[i].DistanceSquaredTo(position));

        Array.Sort(requests, GTA6Map.CompareCollisionTilePriority);

        Assert.Equal(2, GTA6Map.WorldCollisionLoadBudget);
        Assert.Equal("z-around-camera", requests[0].Tile.Path);
        Assert.Equal("a-tied", requests[1].Tile.Path);
        Assert.Equal("b-tied", requests[2].Tile.Path);
        Assert.Equal("a-distant", requests[3].Tile.Path);
    }

    [Fact]
    public void DegenerateFacesAreRemovedWithoutChangingTinyOrVerticalSurfaceWinding()
    {
        var points = VertexBytes(Vector3.Zero, Vector3.UnitX, new Vector3(2, 0, 0), Vector3.Zero,
            Vector3.UnitZ, new Vector3(0, 0.000001f, 0));
        ushort[] indices = [0, 0, 1, 0, 1, 2, 0, 3, 4, 0, 4, 1, 0, 1, 5];
        Assert.Equal(new ushort[] { 0, 4, 1, 0, 1, 5 }, GTA6Map.RemoveDegenerateCollisionTriangles(points, indices));
    }

    [Fact]
    public void RegionalTileSkipsEmptyMeshesAndRetainsOriginalFloorContact()
    {
        string path = Path.GetTempFileName();
        var positions = new[] { new Vector3(-4, -4, 0), new Vector3(4, -4, 0), new Vector3(4, 4, 0), new Vector3(-4, 4, 0) };
        var level = new Level("synthetic regional collision floor");
        try
        {
            WriteTile(path, positions, [0, 0, 1], [0, 1, 1, 0, 1, 2, 0, 2, 3]);
            var tile = new GTA6Map.WorldCollisionTile(path, new(-4, -4, 0), new(4, 4, 0));
            var floor = Assert.Single(GTA6Map.LoadCollisionTile(tile, level));
            Assert.Equal(new ushort[] { 0, 1, 2, 0, 2, 3 }, floor.Piece.Collider.PartMesh.Indices);

            level.InitPhysicsSim();
            level.PhysicsSim.Add(floor);

            // Mesh construction is asynchronous in production. Simulating the drop in a
            // tight CPU loop before the floor joins the broadphase tests task scheduling
            // instead of collision contact; wait for a real hit before releasing the ball.
            var readinessRay = new Ray(new Vector3(2, 2, 2), -Vector3.UnitZ);
            Assert.True(SpinWait.SpinUntil(() =>
            {
                level.PhysicsSim.Update(1f / 60f);
                return level.PhysicsSim.RayCast(in readinessRay, 4f).Hit;
            }, TimeSpan.FromSeconds(5)), "World collision mesh did not become queryable.");
            var ballCollider = new Collider(ColliderType.Sphere) { PartSize = new Vector3(.25f), Mass = 1f };
            ballCollider.ComputeBodyInertia();
            var ball = new Entity(new Piece { Collider = ballCollider }, new Vector3(.2f, .1f, 2f)) { PhysicsType = PhysicsObjectType.Dynamic };
            level.PhysicsSim.Add(ball);
            for (int i = 0; i < 180; i++)
                level.PhysicsSim.Update(1f / 60f);
            Assert.InRange(ball.Position.Z, .245f, .255f);
            Assert.InRange(ball.Velocity.Length(), 0f, .02f);
            var ray = new Ray(new Vector3(2, 2, 2), -Vector3.UnitZ);
            var hit = level.PhysicsSim.RayCast(in ray, 4f);
            Assert.True(hit.Hit);
            Assert.InRange(hit.HitPosition.Z, -.0001f, .0001f);
        }
        finally
        {
            level.DisposePhysicsSim();
            File.Delete(path);
        }
    }

    [Fact]
    public void PhysicsPreviewReadinessBlocksUntilNearbyTileIsActuallyInPhysicsAndAfterEviction()
    {
        string path = Path.GetTempFileName();
        var positions = new[] { new Vector3(-4, -4, 0), new Vector3(4, -4, 0), new Vector3(4, 4, 0), new Vector3(-4, 4, 0) };
        var level = new Level("synthetic physics preview readiness");
        try
        {
            WriteTile(path, positions, [0, 1, 2, 0, 2, 3]);
            var tile = new GTA6Map.WorldCollisionTile(path, new(-4, -4, 0), new(4, 4, 0));
            var floor = Assert.Single(GTA6Map.LoadCollisionTile(tile, level));
            var selection = new Vector3(.2f, .1f, 2f);
            var pending = new GTA6Map.WorldCollisionReadiness(tile.Minimum, tile.Maximum, null);
            var loaded = new GTA6Map.WorldCollisionReadiness(tile.Minimum, tile.Maximum, [floor]);

            Assert.False(GTA6Map.IsWorldCollisionReady([pending], selection, 200f));
            Assert.False(GTA6Map.IsWorldCollisionReady([loaded], selection, 200f));
            level.InitPhysicsSim();
            level.PhysicsSim.Add(floor);
            // A submitted command does not yet mean that the delayed mesh can collide.
            Assert.False(GTA6Map.IsWorldCollisionReady([loaded], selection, 200f));

            var ray = new Ray(selection, -Vector3.UnitZ);
            Assert.True(SpinWait.SpinUntil(() =>
            {
                level.PhysicsSim.Update(0f);
                return level.PhysicsSim.RayCast(in ray, 4f).Hit;
            }, TimeSpan.FromSeconds(5)));
            Assert.True(GTA6Map.IsWorldCollisionReady([loaded], selection, 200f));

            // Content streaming publishes the eviction before the physics queue is consumed.
            Assert.False(GTA6Map.IsWorldCollisionReady([pending], selection, 200f));
            level.PhysicsSim.Remove(floor);
            level.PhysicsSim.Update(0f);
            Assert.False(level.PhysicsSim.RayCast(in ray, 4f).Hit);
            Assert.False(GTA6Map.IsWorldCollisionReady([loaded], selection, 200f));
        }
        finally
        {
            level.DisposePhysicsSim();
            File.Delete(path);
        }
    }

    [Fact]
    public void PhysicsPreviewReadinessChecksOverlappingTilesAndKeepsUncoveredAreasUsable()
    {
        var pending = new GTA6Map.WorldCollisionReadiness(new(-4, -4, -1), new(4, 4, 1), null);
        var ready = new GTA6Map.WorldCollisionReadiness(new(-4, -4, -1), new(4, 4, 1), [new Entity { PhysicsHandle = 0 }]);
        var incomplete = ready with { Entities = [new Entity { PhysicsHandle = 0 }, new Entity()] };
        Assert.True(GTA6Map.IsWorldCollisionReady([], Vector3.Zero, 200f));
        Assert.True(GTA6Map.IsWorldCollisionReady([pending], new Vector3(100, 0, 2), 200f));
        Assert.True(GTA6Map.IsWorldCollisionReady([pending], new Vector3(0, 0, 500), 200f));
        Assert.False(GTA6Map.IsWorldCollisionReady([ready, pending], Vector3.Zero, 200f));
        Assert.False(GTA6Map.IsWorldCollisionReady([incomplete], Vector3.Zero, 200f));
        Assert.False(GTA6Map.IsWorldCollisionReady([pending], new Vector3(5, 0, 2), 200f));
        Assert.True(GTA6Map.IsWorldCollisionReady([ready], Vector3.Zero, 200f));
    }

    private sealed class CollisionFixtureMap() : GTA6Map(new GTA6Game())
    {
        public void StreamCollisionAt(Vector3 position)
        {
            StreamPosition = position;
            StreamPhysics.BeginIteration();
            StreamingPhysicsUpdate();
            StreamPhysics.EndIteration();
        }
    }

    [Fact]
    public void CollisionStreamingPublishesPendingLoadedEvictedAndReenteredCoverage()
    {
        string directory = Directory.CreateTempSubdirectory("vanta-authored-collision-").FullName;
        var map = new CollisionFixtureMap();
        try
        {
            string path = Path.Combine(directory, "floor.vanta-collision");
            var positions = new[] { new Vector3(-4, -4, 0), new Vector3(4, -4, 0), new Vector3(4, 4, 0), new Vector3(-4, 4, 0) };
            WriteTile(path, positions, [0, 1, 2, 0, 2, 3]);
            var selection = new Vector3(.2f, .1f, 2f);
            var shape = new Collider(ColliderType.Sphere) { PartSize = new(.25f) };
            var ray = new Ray(selection, -Vector3.UnitZ);

            map.LoadWorldCollisionIndex(directory);
            Assert.False(map.IsWorldCollisionReady(selection, shape));
            map.StreamCollisionAt(Vector3.Zero);
            Assert.False(map.IsWorldCollisionReady(selection, shape));
            AssertReadyAfterPhysicsUpdate();

            map.StreamCollisionAt(new Vector3(1000, 0, 0));
            Assert.False(map.IsWorldCollisionReady(selection, shape));
            map.PhysicsSim.Update(0f);
            Assert.False(map.PhysicsSim.RayCast(in ray, 4f).Hit);

            map.StreamCollisionAt(Vector3.Zero);
            Assert.False(map.IsWorldCollisionReady(selection, shape));
            AssertReadyAfterPhysicsUpdate();

            void AssertReadyAfterPhysicsUpdate()
            {
                Assert.True(SpinWait.SpinUntil(() =>
                {
                    map.PhysicsSim.Update(0f);
                    return map.IsWorldCollisionReady(selection, shape);
                }, TimeSpan.FromSeconds(5)), "World collision mesh was not registered.");
                Assert.True(map.PhysicsSim.RayCast(in ray, 4f).Hit);
            }
        }
        finally
        {
            map.DisposePhysicsSim();
            File.Delete(Path.Combine(directory, "floor.vanta-collision"));
            Directory.Delete(directory);
        }
    }

    [Fact]
    public void RegionalTileRejectsAllDegenerateFaces()
    {
        string path = Path.GetTempFileName();
        try
        {
            var positions = new[] { new Vector3(-4, -4, 0), new Vector3(0, 0, 0), new Vector3(4, 4, 0) };
            WriteTile(path, positions, [0, 1, 2]);
            var tile = new GTA6Map.WorldCollisionTile(path, new(-4, -4, 0), new(4, 4, 0));
            var error = Assert.Throws<InvalidDataException>(() => GTA6Map.LoadCollisionTile(tile, new Level("empty collision test")));
            Assert.Contains("no non-degenerate triangles", error.Message);
        }
        finally { File.Delete(path); }
    }

    private static void WriteTile(string path, Vector3[] positions, params ushort[][] meshes)
    {
        using var writer = new BinaryWriter(File.Create(path));
        writer.Write(0x31434e56u);
        writer.Write(VertexBytes(new(-4, -4, 0), new(4, 4, 0)));
        writer.Write(meshes.Length);
        foreach (var indices in meshes)
        {
            writer.Write(positions.Length);
            writer.Write(indices.Length);
            writer.Write(VertexBytes(positions));
            foreach (ushort index in indices)
                writer.Write(index);
        }
    }

    private static byte[] VertexBytes(params Vector3[] vertices)
    {
        var positions = new byte[vertices.Length * 3 * sizeof(float)];
        for (int i = 0; i < vertices.Length; i++)
        {
            int offset = i * 3 * sizeof(float);
            BitConverter.TryWriteBytes(positions.AsSpan(offset), vertices[i].X);
            BitConverter.TryWriteBytes(positions.AsSpan(offset + sizeof(float)), vertices[i].Y);
            BitConverter.TryWriteBytes(positions.AsSpan(offset + 2 * sizeof(float)), vertices[i].Z);
        }
        return positions;
    }
}
