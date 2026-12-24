using System;
using System.Numerics;
using Vanta.Core.Editor;
using Vanta.Core.Engine;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Map;

public class EditorFramingTests
{
    [Fact]
    public void The_whole_object_fits_in_the_view()
    {
        foreach (float radius in new[] { 1f, 5f, 40f })
            foreach (float fov in new[] { 0.5f, 1f, 1.5f })
            {
                float distance = EditorFraming.Distance(radius, fov);
                Assert.True(MathF.Asin(radius / distance) < fov / 2f, $"{radius} m, {fov}");
            }
    }

    [Fact]
    public void The_distance_stays_usable()
    {
        Assert.Equal(EditorFraming.MinDistance, EditorFraming.Distance(0f, 1f));
        Assert.Equal(EditorFraming.MinDistance, EditorFraming.Distance(float.NaN, float.NaN));
        Assert.Equal(EditorFraming.MaxDistance, EditorFraming.Distance(1e9f, 1f));
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(1.2f)]
    [InlineData(-2.5f)]
    public void The_camera_looks_at_the_object_from_there(float heading)
    {
        var camera = new Camera();
        camera.TargetRotation = camera.CurrentRotation = new Vector3(heading, EditorFraming.DownAngle, 0f);
        camera.Update(0f);
        Assert.Equal(1f, Vector3.Dot(-EditorFraming.Back(heading, EditorFraming.DownAngle), camera.ViewDirection), 4);
    }
}
