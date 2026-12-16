#nullable enable
using System.Linq;
using System.Numerics;
using Vanta.Games.GTA6.Integration.Physics;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Physics;

public class CurtainMeshPreviewTests
{
    [SkippableTheory]
    [InlineData(0, 107974)]
    [InlineData(1, 78257)]
    [InlineData(2, 79457)]
    public void AuthoredBindingsPreserveTheRestPoseAndDeformAllLods(int curtain, int expectedVertices)
    {
        TestEnv.RequireGame();
        var asset = CurtainMeshPreview.Curtains[curtain];
        var drawable = CurtainMeshPreview.LoadDrawable(TestEnv.GameDir, asset);
        Assert.NotNull(drawable);
        Assert.Equal(new[] { 0, 1, 2 }, drawable.Geometries.Select(g => g.LodIndex).Distinct().Order());
        var rest = drawable.Geometries.Select(g => g.Positions.ToArray()).ToArray();
        var indices = drawable.Geometries.Select(g => g.Indices.ToArray()).ToArray();
        var normals = drawable.Geometries.Select(g => g.Normals.ToArray()).ToArray();
        Assert.Equal((expectedVertices, 0f), Gta6DrawableDecoder.DeformCurtain(drawable, CurtainMeshPreview.Simulate(TestEnv.GameDir, asset, 0)));
        for (int i = 0; i < rest.Length; i++)
        {
            Assert.Equal(rest[i], drawable.Geometries[i].Positions);
            Assert.Equal(normals[i], drawable.Geometries[i].Normals);
        }

        var deltas = CurtainMeshPreview.Simulate(TestEnv.GameDir, asset, 90);
        Assert.All(deltas, p => Assert.Contains(p, v => v == Vector3.Zero));
        var (vertices, displacement) = Gta6DrawableDecoder.DeformCurtain(drawable, deltas);
        Assert.Equal(expectedVertices, vertices);
        Assert.InRange(displacement, .02f, 2f);
        for (int i = 0; i < rest.Length; i++)
        {
            var mesh = drawable.Geometries[i];
            Assert.Equal(indices[i], mesh.Indices);
            Assert.All(mesh.Normals, n => Assert.InRange(n.Length(), .999f, 1.001f));
            Assert.Contains(mesh.Positions.Zip(rest[i]), pair => Vector3.Distance(pair.First, pair.Second) > .02f);
        }
    }
}
