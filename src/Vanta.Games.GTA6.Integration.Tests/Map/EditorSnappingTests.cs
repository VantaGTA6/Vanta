using System;
using System.Numerics;
using Vanta.Core.Editor;
using Vanta.Core.Numerics;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Map;

public sealed class EditorSnappingTests
{
    [Theory]
    [InlineData(0.24f, 0.5f, 0f)]
    [InlineData(0.26f, 0.5f, 0.5f)]
    [InlineData(-0.26f, 0.5f, -0.5f)]
    [InlineData(-0.24f, 0.5f, 0f)]
    [InlineData(0.25f, 0.5f, 0.5f)]
    [InlineData(-0.25f, 0.5f, -0.5f)]
    [InlineData(1234.4f, 1f, 1234f)]
    [InlineData(7.3f, 0f, 7.3f)]
    [InlineData(7.3f, -1f, 7.3f)]
    public void Snap_RoundsToNearestStepSymmetrically(float value, float step, float expected)
    {
        Assert.Equal(expected, EditorSnapping.Snap(value, step), 4);
    }

    [Fact]
    public void Snap_IgnoresNonFiniteInputAndClampsTinySteps()
    {
        Assert.Equal(3f, EditorSnapping.Snap(3f, float.NaN));
        Assert.True(float.IsNaN(EditorSnapping.Snap(float.NaN, 1f)));
        Assert.Equal(0.12f, EditorSnapping.Snap(0.123f, 1e-9f), 4); // clamped to MinGridStep
    }

    [Fact]
    public void SnapAngle_RoundsNegativeAnglesToTheNearestStep()
    {
        float step = 15f * MathF.PI / 180f;
        Assert.Equal(-step, EditorSnapping.SnapAngle(-10f * MathF.PI / 180f, 15f), 5);
        Assert.Equal(step, EditorSnapping.SnapAngle(10f * MathF.PI / 180f, 15f), 5);
        Assert.Equal(0f, EditorSnapping.SnapAngle(-5f * MathF.PI / 180f, 15f), 5);
        Assert.Equal(0.3f, EditorSnapping.SnapAngle(0.3f, 0f));
    }

    [Fact]
    public void SnapPosition_OnlySnapsMaskedAxes()
    {
        var snapped = EditorSnapping.SnapPosition(new Vector3(1.3f, -2.6f, 7.77f), 0.5f, x: true, y: true, z: false);
        Assert.Equal(new Vector3(1.5f, -2.5f, 7.77f), snapped);
    }

    [Fact]
    public void SnapMove_WorldSpaceSnapsTheResultingPositionOnDraggedAxes()
    {
        var start = new Vector3(10.2f, 5.1f, 3.3f);
        var result = EditorSnapping.SnapMove(start, new Vector3(0.7f, 0f, 0f), Quaternion.Identity, objectSpace: false, 1f, true, false, false);
        Assert.Equal(11f, result.X, 4);
        Assert.Equal(5.1f, result.Y, 4); // untouched axis keeps its off-grid value
        Assert.Equal(3.3f, result.Z, 4);
    }

    [Fact]
    public void SnapMove_ObjectSpaceSnapsTheDisplacementAlongTheObjectAxes()
    {
        var rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2f); // local X -> world Y
        var start = new Vector3(0.3f, 0.3f, 0f);
        var result = EditorSnapping.SnapMove(start, new Vector3(1.4f, 0f, 0f), rotation, objectSpace: true, 1f, true, false, false);
        Assert.Equal(0.3f, result.X, 4);
        Assert.Equal(1.3f, result.Y, 4);
    }

    [Fact]
    public void SnapMove_WithoutStepIsThePlainMove()
    {
        var result = EditorSnapping.SnapMove(Vector3.One, new Vector3(0.33f, 0f, 0f), Quaternion.Identity, false, 0f, true, false, false);
        Assert.Equal(new Vector3(1.33f, 1f, 1f), result);
    }

    [Fact]
    public void YawRoundTrips()
    {
        foreach (float yaw in new[] { 0f, 0.5f, -1.2f, 3f })
            Assert.Equal(yaw, EditorSnapping.Yaw(EditorSnapping.FromYaw(yaw)), 4);
    }

    [Fact]
    public void Ghost_SitsOnTheHitWithGridSnappedXYAndSurfaceZ()
    {
        var ray = new Ray(new Vector3(0f, 0f, 10f), new Vector3(0f, 1f, -1f));
        var transform = EditorGhostPlacementTool.ComputeGhostTransform(ray, hit: true, hitDistance: MathF.Sqrt(2f) * 5.2f,
            gridStep: 1f, angleStepDegrees: 90f, yaw: 1.4f);
        Assert.NotNull(transform);
        Assert.Equal(0f, transform.Value.Position.X, 4);
        Assert.Equal(5f, transform.Value.Position.Y, 4);
        Assert.Equal(4.8f, transform.Value.Position.Z, 3);
        Assert.Equal(MathF.PI / 2f, EditorSnapping.Yaw(transform.Value.Orientation), 4);
    }

    [Fact]
    public void Ghost_FallsBackAlongTheRayWithoutAHit()
    {
        var ray = new Ray(Vector3.Zero, Vector3.UnitX * 3f);
        var transform = EditorGhostPlacementTool.ComputeGhostTransform(ray, hit: false, float.MaxValue, 0f, 0f, 0f);
        Assert.Equal(new Vector3(EditorGhostPlacementTool.FallbackDistance, 0f, 0f), transform.Value.Position);
        Assert.Null(EditorGhostPlacementTool.ComputeGhostTransform(new Ray(Vector3.Zero, Vector3.Zero), true, 1f, 0f, 0f, 0f));
    }
}
