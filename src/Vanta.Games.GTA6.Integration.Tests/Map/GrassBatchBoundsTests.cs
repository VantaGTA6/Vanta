using System;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Games.GTA6.Integration.Map;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Map;

public class GrassBatchBoundsTests
{
    [Fact]
    public void BoundsRetainMixedSignCornerAcrossRotationAndFrustum()
    {
        var source = new MapBatch
        {
            Name = "synthetic_vegetation",
            BoundsMin = new Vector3(100, 200, 10),
            BoundsMax = new Vector3(120, 240, 12),
            ScaleRange = new Vector3(1, 2, 0)
        };
        var modelMin = new Vector3(-4, -1, -1);
        var modelMax = new Vector3(1, 5, 1);
        var piece = new Piece { BoundingBox = new BoundingBox(modelMin, modelMax) };
        var instances = new[]
        {
            new GrassInstance { Position = source.BoundsMin, Normal = Vector3.UnitZ, Colour = [255,255,255], Scale = 255 },
            new GrassInstance { Position = source.BoundsMax, Normal = Vector3.UnitZ, Colour = [255,255,255], Scale = 255 }
        };
        var entity = GTA6Map.CreateGrassEntity(source, piece, instances);

        // The corner (-4,5,1) is farther from the pivot than either vector
        // used by the old renderer. Rotate its horizontal projection to +X.
        var corner = new Vector3(modelMin.X, modelMax.Y, modelMax.Z);
        float angle = -MathF.Atan2(corner.Y, corner.X);
        var rotated = Vector3.Transform(corner * 2f, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, angle));
        var worldPoint = source.BoundsMax + rotated;
        var oldPadding = MathF.Max(modelMin.Length(), modelMax.Length()) * source.ScaleRange.Y;
        var oldBounds = new BoundingBox(source.BoundsMin - new Vector3(oldPadding), source.BoundsMax + new Vector3(oldPadding));
        Assert.True(worldPoint.X > oldBounds.Maximum.X);
        Assert.InRange(worldPoint.X, entity.BoundingBox.Minimum.X, entity.BoundingBox.Maximum.X);

        float clip = (oldBounds.Maximum.X + worldPoint.X) * 0.5f;
        var view = new SceneViewProjection(new SceneView());
        // One explicit frustum plane: the old box lies outside; our potential
        // instance vertex and the new box are on the visible side.
        view.Frustum.Planes[0] = new Plane(Vector3.UnitX, -clip);
        Assert.True(Plane.DotCoordinate(view.Frustum.Planes[0], worldPoint) > 0f);
        Assert.False(view.Frustum.ContainsAABB(ref oldBounds));
        Assert.True(view.IsEntityVisible(entity));

        // Padding affects only geometry culling, not authored distance or
        // source-bound quantization used to unpack vegetation instances.
        Assert.Equal(source.BoundsMin, entity.Batch.Box.Minimum);
        Assert.Equal(source.BoundsMax, entity.Batch.Box.Maximum);
        Assert.Equal(2, entity.Batch.InstanceCount);
        Assert.Equal(16 * 2, entity.Batch.Data.Length);
    }
}
