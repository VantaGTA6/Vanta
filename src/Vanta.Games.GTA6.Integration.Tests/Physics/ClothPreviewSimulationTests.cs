#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Vanta.Games.GTA6.Integration.Physics;
using Xunit;
using Xunit.Abstractions;

namespace Vanta.Games.GTA6.Integration.Tests.Physics;

[Trait("Category", "Physics")]
public class ClothPreviewSimulationTests(ITestOutputHelper output)
{
    [SkippableFact]
    public void AuthoredGrid_PreservesPinsAndRestLengthsDeterministically()
    {
        TestEnv.RequireGame();
        string archive = Path.Combine(TestEnv.GameDir, "packs.rpf");
        Skip.IfNot(File.Exists(archive), "packs.rpf ausente");
        var grid = ClothGridPreview.Load(archive);
        var set = grid.Source;
        var original = set.Particles.Select(p => new Vector3(p[0], p[1], p[2])).ToArray();
        Assert.Equal(121, original.Length);
        Assert.Equal(632, set.Edges.Count);
        Assert.Equal(100, grid.Surface.Length);
        Assert.Equal(121, grid.Surface.SelectMany(q => new[] { q.A, q.B, q.C, q.D }).Distinct().Count());
        float surfaceArea = grid.Surface.Sum(q =>
            (Vector3.Cross(original[q.B] - original[q.A], original[q.C] - original[q.A]).Z +
             Vector3.Cross(original[q.C] - original[q.A], original[q.D] - original[q.A]).Z) * .5f);
        Assert.InRange(surfaceArea, .99999f, 1.00001f);

        // Test anchors use the observed boundary at y = -0.5, independent of the particle's w field.
        var pins = grid.Pins;
        Assert.All(pins, i => Assert.Equal(-0.5f, original[i].Y));
        const int freeEdgeCentre = 115;
        Assert.Equal(0.5f, original[freeEdgeCentre].Y);
        // This planar grid fixture selects only the verified horizontal, vertical and diagonal edges.
        var constraints = grid.Constraints;
        Assert.Equal(420, constraints.Length);

        Vector3[] Run(Vector3 gravity)
        {
            var simulation = grid.CreateSimulation(gravity);
            Assert.Equal(original, simulation.Positions.ToArray());
            Assert.Equal(1f / 120f, ClothPreviewSimulation.TimeStep);
            for (int step = 0; step < 240; step++)
                simulation.Step();
            return simulation.Positions.ToArray();
        }

        var gravity = new Vector3(0f, 0f, -9.81f);
        var positions = Run(gravity);
        Assert.Equal(positions, Run(gravity));
        Assert.All(positions, p => Assert.True(float.IsFinite(p.X) && float.IsFinite(p.Y) && float.IsFinite(p.Z)));
        Assert.All(pins, index => Assert.Equal(original[index], positions[index]));
        Assert.True(positions[freeEdgeCentre].Z < -0.1f);
        float maxRelativeError = constraints.Select(index =>
        {
            var edge = set.Edges[index];
            return MathF.Abs(Vector3.Distance(positions[edge.A], positions[edge.B]) - edge.Rest) / edge.Rest;
        }).Max();
        output.WriteLine($"Free edge Z: {positions[freeEdgeCentre].Z:F6} m; max relative edge error: {maxRelativeError:P4}.");
        Assert.InRange(maxRelativeError, 0f, 0.02f);

        var still = Run(Vector3.Zero);
        for (int i = 0; i < still.Length; i++)
            Assert.InRange(Vector3.Distance(original[i], still[i]), 0f, 1e-5f);
    }
}
