#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Vanta.Games.GTA6.Integration.Ped;

namespace Vanta.Games.GTA6.Integration.Physics;

internal sealed class ClothGridPreview
{
    internal ClothSet Source { get; }
    internal int[] Pins { get; }
    internal int[] Constraints { get; }
    internal ClothQuad[] Surface { get; }
    internal const int FreeEdgeCentre = 115;

    private ClothGridPreview(ClothSet source, int[] pins, int[] constraints, ClothQuad[] surface)
    {
        Source = source;
        Pins = pins;
        Constraints = constraints;
        Surface = surface;
    }

    internal static ClothGridPreview Load(string archive)
    {
        var resource = PedResource.Load(archive, 0x113c7e010L, sysOnly: true);
        var cloth = ClothDecoder.Parse(resource, out var error);
        if (cloth is not { Soft: false, Sets.Count: > 0 })
            throw new InvalidDataException(error ?? "The verified cloth grid was not found.");
        var source = cloth.Sets[0];
        var positions = source.Particles.Select(p => new Vector3(p[0], p[1], p[2])).ToArray();
        if (positions.Length != 121 || source.Edges.Count != 632)
            throw new InvalidDataException("The cloth grid differs from the verified resource.");

        // The original pin flags are unverified. Anchor the edge of this preview explicitly.
        var pins = Enumerable.Range(0, 11).ToArray();
        if (pins.Any(i => positions[i].Y != -.5f) || positions[FreeEdgeCentre].Y != .5f)
            throw new InvalidDataException("The expected cloth boundaries were not found.");
        var constraints = Enumerable.Range(0, source.Edges.Count).Where(i =>
        {
            var edge = source.Edges[i];
            return edge.A != edge.B && edge.Rest is > 0f and < .15f &&
                MathF.Abs(Vector3.Distance(positions[edge.A], positions[edge.B]) - edge.Rest) < 1e-6f;
        }).ToArray();
        if (constraints.Length != 420)
            throw new InvalidDataException("The cloth grid has unexpected structural constraints.");
        if (ClothSurfaceTopology.Read(resource, 0, positions.Length) is not { Length: 100 } surface)
            throw new InvalidDataException("The cloth grid has unexpected surface topology.");
        return new ClothGridPreview(source, pins, constraints, surface);
    }

    internal ClothPreviewSimulation CreateSimulation(Vector3 gravity) => new(Source, Pins, Constraints, gravity);
}
