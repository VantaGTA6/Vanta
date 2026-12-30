using System;
using System.Linq;
using System.Numerics;
using Vanta.Core.Editor;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests;

public sealed class MapArrangeTests
{
    private static readonly BoundingBox Fence = new(new Vector3(0f, -0.1f, 0f), new Vector3(4f, 0.1f, 2f));
    private static readonly Quaternion Quarter = EditorSnapping.FromYaw(MathF.PI / 2f);

    private static void Near(Vector3 expected, Vector3 actual) => Assert.True(Vector3.Distance(expected, actual) < 1e-3f, $"{expected} != {actual}");

    [Fact]
    public void Size_IsMeasuredAlongTheObjectWhateverWayItIsTurned()
    {
        var turned = new Transform(new Vector3(100f, -50f, 7f), Quarter, new Vector3(2f, 1f, 1f));
        Near(new Vector3(8f, 0.2f, 2f), MapArrange.Size([(Fence, turned)], Quarter));
        Near(new Vector3(0.2f, 8f, 2f), MapArrange.Size([(Fence, turned)], Quaternion.Identity));
        Near(Vector3.Zero, MapArrange.Size([], Quarter));
    }

    [Fact]
    public void Size_CoversTheWholeSelection()
    {
        var one = new Transform(Vector3.Zero, Quaternion.Identity, Vector3.One);
        var other = new Transform(new Vector3(6f, 0f, 0f), Quaternion.Identity, Vector3.One);
        Near(new Vector3(10f, 0.2f, 2f), MapArrange.Size([(Fence, one), (Fence, other)], Quaternion.Identity));
    }

    private static Vector3 Beside(Vector3 size, Quaternion axes, Vector3 right)
    {
        var (axis, back) = MapArrange.Side(axes, right);
        return MapArrange.Beside(new MapSelectionShape("a", 1, size, axes, axis, back));
    }

    [Fact]
    public void Beside_GoesToTheRightOfTheScreenByTheSizeThere()
    {
        var size = new Vector3(4f, 0.2f, 2f);
        Near(new Vector3(4f, 0f, 0f), Beside(size, Quaternion.Identity, Vector3.UnitX));
        Near(new Vector3(-4f, 0f, 0f), Beside(size, Quaternion.Identity, -Vector3.UnitX));
        Near(new Vector3(0f, 0.2f, 0f), Beside(size, Quaternion.Identity, Vector3.UnitY));
        Near(new Vector3(0f, 4f, 0f), Beside(size, Quarter, Vector3.UnitY));
    }

    [Fact]
    public void Beside_StaysLevelForAnObjectLyingDownAndNeverPutsTheCopyInPlace()
    {
        var lying = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2f); // its Z lies along the world X, its X is upright
        var offset = Beside(new Vector3(4f, 0.2f, 2f), lying, Vector3.UnitX);
        Near(new Vector3(2f, 0f, 0f), offset);
        Assert.True(Beside(Vector3.Zero, Quaternion.Identity, Vector3.UnitX).Length() > 0.05f);
    }

    [Fact]
    public void Row_FollowsTheAxisOfTheObject()
    {
        var first = new Transform(new Vector3(10f, 20f, 5f), Quarter, new Vector3(1f, 1f, 2f));
        var row = MapArrange.Row(first, first.Position, Quarter, new MapRepeat(3, 0, 4f, 0f)).ToArray();
        Assert.Equal(3, row.Length);
        Near(new Vector3(10f, 24f, 5f), row[0].Position);
        Near(new Vector3(10f, 32f, 5f), row[2].Position);
        Assert.All(row, copy => Assert.Equal(first.Scale, copy.Scale));
        Near(new Vector3(10f, 16f, 5f), MapArrange.Row(first, first.Position, Quarter, new MapRepeat(1, 0, -4f, 0f)).Single().Position);
        Near(new Vector3(10f, 20f, 8f), MapArrange.Row(first, first.Position, Quarter, new MapRepeat(1, 2, 3f, 0f)).Single().Position);
    }

    [Fact]
    public void Row_TurnsTheSelectionAsAWhole()
    {
        var pivot = new Vector3(10f, 0f, 0f);
        var other = new Transform(new Vector3(11f, 0f, 0f), Quaternion.Identity, Vector3.One);
        var copy = MapArrange.Row(other, pivot, Quaternion.Identity, new MapRepeat(1, 1, 5f, 90f)).Single();
        Near(new Vector3(10f, 6f, 0f), copy.Position);
        Assert.Equal(MathF.PI / 2f, EditorSnapping.Yaw(copy.Orientation), 3);
    }

    [Fact]
    public void Row_NeverGoesOverTheLimit() =>
        Assert.Equal(MapArrange.MaxCopies, MapArrange.Row(default, Vector3.Zero, Quaternion.Identity, new MapRepeat(100000, 0, 1f, 0f)).Count());
}
