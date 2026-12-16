using System;
using System.Linq;
using System.Numerics;
using Vanta.Core.Engine;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Water;

public class WaterRenderLifecycleTests
{
    private static WaterPatch Quad(float x, float y, float height = 0) => new()
    {
        Shape = WaterPatchShape.Quad,
        Min = new Vector2(x, y),
        Max = new Vector2(x + 32, y + 40),
        Height = height
    };

    private static void Replace(Vanta.Core.Engine.Water water, params WaterPatch[] patches)
    {
        water.Patches = patches;
        water.PatchesChanged = true;
        water.StreamUpdate(new Vector3(600, 800, 10));
    }

    [Fact]
    public void EmptyOrZeroAreaPatchBoundsDoNotCreateHorizon()
    {
        var water = new Vanta.Core.Engine.Water();
        Replace(water, []);
        Assert.Null(water.LodEntity);
        Assert.Null(water.OceanEntity);
        Assert.False(water.PatchesChanged);
        Assert.False(water.PatchesMinMaxChanged);
        Replace(water, []);
        Assert.Null(water.OceanMesh);

        var degenerate = Quad(100, 200);
        degenerate.Max.X = degenerate.Min.X;
        Replace(water, degenerate);
        Assert.Null(water.OceanEntity);
        Assert.Null(water.OceanMesh);
    }

    [Fact]
    public void RemovalAndRestorationPreserveRegisteredEntitiesAndCurrentGeometry()
    {
        var water = new Vanta.Core.Engine.Water();
        Replace(water, Quad(100, 200, 1));
        var lod = water.LodEntity;
        var ocean = water.OceanEntity;
        Assert.NotNull(lod.Piece);
        Assert.NotNull(ocean.Piece);
        var lodPiece = lod.Piece;
        var horizonPiece = ocean.Piece;
        Assert.Equal(4, water.LodMesh.VertexCount);
        Assert.Equal(6, water.LodMesh.Indices.Length);
        Assert.All(water.LodMesh.GetVertices(), v => Assert.Equal(1f, v.Position.Z));

        int oceanVersion = water.OceanMesh.EditorVersion;
        Replace(water, []);
        Assert.Same(lod, water.LodEntity);
        Assert.Same(ocean, water.OceanEntity);
        Assert.Null(lod.Piece);
        Assert.Null(ocean.Piece);
        Assert.Equal(Vector2.Zero, water.PatchesMin);
        Assert.Equal(Vector2.Zero, water.PatchesMax);
        Assert.Equal(oceanVersion, water.OceanMesh.EditorVersion); // no empty GPU geometry rebuild

        Replace(water, Quad(500, -300, 7));
        Assert.Same(lod, water.LodEntity);
        Assert.Same(ocean, water.OceanEntity);
        Assert.Same(lodPiece, lod.Piece);
        Assert.Same(horizonPiece, ocean.Piece);
        Assert.Equal(new Vector2(500, -300), water.PatchesMin);
        Assert.Equal(new Vector2(532, -260), water.PatchesMax);
        Assert.All(water.LodMesh.GetVertices(), v =>
        {
            Assert.Equal(7f, v.Position.Z);
            Assert.InRange(v.Position.X, 500f, 532f);
            Assert.InRange(v.Position.Y, -300f, -260f);
        });
        Assert.Contains(water.OceanMesh.GetVertices(), v =>
            MathF.Abs(v.Position.X - 500f) < .01f && MathF.Abs(v.Position.Y + 300f) < .01f
            && v.Position.Z == water.SeaLevelZ);
        Assert.NotEmpty(water.OceanMesh.Indices);
        Assert.True(water.OceanMesh.EditorVersion > oceanVersion);

        Replace(water, []);
        Replace(water, Quad(500, -300, 4)); // identical footprint after another removal
        Assert.Same(lodPiece, lod.Piece);
        Assert.Same(horizonPiece, ocean.Piece);
        Assert.All(water.LodMesh.GetVertices(), v => Assert.Equal(4f, v.Position.Z));

        int nowVersion = water.OceanMesh.EditorVersion;
        Replace(water, Quad(500, -300, 2)); // only patch height changes, not the footprint
        Assert.Equal(nowVersion, water.OceanMesh.EditorVersion);
        Assert.All(water.LodMesh.GetVertices(), v => Assert.Equal(2f, v.Position.Z));
    }
}
