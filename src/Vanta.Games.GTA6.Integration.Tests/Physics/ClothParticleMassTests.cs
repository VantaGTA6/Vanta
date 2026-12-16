#nullable enable
using System;
using System.Numerics;
using Xunit;
using Vanta.Games.GTA6.Integration.Physics;

namespace Vanta.Games.GTA6.Integration.Tests.Physics;

public class ClothParticleMassTests
{
    [Theory]
    [InlineData(false, 1f, false, .5f, 1.5f)]
    [InlineData(true, 3f, false, .25f, 1.25f)]
    [InlineData(true, 0f, false, 1f, 2f)]
    [InlineData(true, 3f, true, 0f, 1f)]
    public void DistanceProjectionDistributesByInverseMass(bool authored, float inverseMassB, bool pinA,
        float expectedA, float expectedB)
    {
        var cloth = new ClothSet();
        cloth.Particles.Add(new[] { 0f, 0f, 0f, 1f });
        cloth.Particles.Add(new[] { 2f, 0f, 0f, inverseMassB });
        cloth.Edges.Add(new ClothEdge { A = 0, B = 1, Rest = 1f });
        var simulation = new ClothPreviewSimulation(cloth, pinA ? new[] { 0 } : Array.Empty<int>(),
            new[] { 0 }, Vector3.Zero, useAuthoredMass: authored);
        simulation.Step();
        Assert.Equal(new Vector3(expectedA, 0f, 0f), simulation.Positions[0]);
        Assert.Equal(new Vector3(expectedB, 0f, 0f), simulation.Positions[1]);
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(-1f)]
    public void WeightedModeRejectsInvalidInverseMass(float inverseMass)
    {
        var cloth = new ClothSet();
        cloth.Particles.Add(new[] { 0f, 0f, 0f, inverseMass });
        Assert.Throws<ArgumentException>(() => new ClothPreviewSimulation(cloth, Array.Empty<int>(), Array.Empty<int>(),
            Vector3.Zero, useAuthoredMass: true));
    }
}
