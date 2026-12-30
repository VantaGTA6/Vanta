using System;
using System.Numerics;
using Vanta.Core.Editor;
using Vanta.Core.Numerics;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Map;

public class EditorAreaTests
{
    private static readonly BoundingBox Cube = new(new Vector3(-0.5f), new Vector3(0.5f));
    private static readonly Vector3 Camera = new(1000f, -500f, 20f);

    // Looks along -Z with 90 degrees both ways: at 10 m, the view reaches 10 m to each side.
    private static readonly Matrix4x4 View = Matrix4x4.CreatePerspectiveFieldOfView(MathF.PI / 2f, 1f, 0.1f, 1000f);

    private static Vector3[] At(float x, float y, float z) =>
        EditorArea.Corners(Cube, new Transform(Camera + new Vector3(x, y, z), Quaternion.Identity, Vector3.One));

    private static bool Selects(Vector2 from, Vector2 to, Vector3[] points)
    {
        var (min, max) = EditorArea.ToView(from, to, 1000f, 1000f);
        return EditorArea.Contains(min, max, points, Camera, View);
    }

    [Fact]
    public void The_rectangle_can_be_drawn_from_any_corner()
    {
        var expected = (new Vector2(-1f, 0f), new Vector2(0f, 1f));
        Assert.Equal(expected, EditorArea.ToView(new Vector2(0f, 0f), new Vector2(500f, 500f), 1000f, 1000f));
        Assert.Equal(expected, EditorArea.ToView(new Vector2(500f, 0f), new Vector2(0f, 500f), 1000f, 1000f));
    }

    [Fact]
    public void Only_objects_whole_inside_are_selected()
    {
        Vector2 middle = new(400f, 400f), end = new(600f, 600f);
        Assert.True(Selects(middle, end, At(0f, 0f, -10f)));
        Assert.False(Selects(middle, end, At(2f, 0f, -10f)));
        Assert.False(Selects(middle, end, At(8f, 0f, -10f)));
        Assert.False(Selects(new Vector2(490f, 490f), new Vector2(510f, 510f), At(0f, 0f, -10f)));
    }

    [Fact]
    public void Up_on_the_screen_is_up_in_the_world()
    {
        Vector2 left = new(0f, 0f), half = new(1000f, 500f);
        Assert.True(Selects(left, half, At(0f, 5f, -10f)));
        Assert.False(Selects(left, half, At(0f, -5f, -10f)));
    }

    [Fact]
    public void Nothing_behind_the_camera_or_around_it_is_selected()
    {
        Assert.False(Selects(Vector2.Zero, new Vector2(1000f), At(0f, 0f, 10f)));
        Assert.False(Selects(Vector2.Zero, new Vector2(1000f), At(0f, 0f, 0f)));
    }

    [Fact]
    public void Corners_follow_scale_and_rotation()
    {
        var transform = new Transform(new Vector3(10f, 0f, 0f), EditorSnapping.FromYaw(MathF.PI / 2f), new Vector3(4f, 1f, 1f));
        float width = 0f, depth = 0f;
        foreach (var corner in EditorArea.Corners(Cube, transform))
        {
            width = MathF.Max(width, MathF.Abs(corner.X - 10f));
            depth = MathF.Max(depth, MathF.Abs(corner.Y));
        }
        Assert.Equal(0.5f, width, 3);
        Assert.Equal(2f, depth, 3);
    }

    [Fact]
    public void Near_means_whole_within_the_distance_of_one_centre()
    {
        Vector3[] centres = [Vector3.Zero, new(100f, 0f, 0f)];
        Assert.True(EditorArea.Within([new(3f, 0f, 0f)], centres, 5f));
        Assert.True(EditorArea.Within([new(103f, 0f, 0f), new(98f, 0f, 0f)], centres, 5f));
        Assert.False(EditorArea.Within([new(3f, 0f, 0f), new(60f, 0f, 0f)], centres, 5f));
        Assert.False(EditorArea.Within([new(3f, 0f, 0f), new(98f, 0f, 0f)], centres, 5f));
        Assert.True(EditorArea.Within([new(5000f, 0f, 0f)], centres, float.PositiveInfinity));
    }
}
