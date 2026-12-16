#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Vanta.Games.GTA6.Integration.Ped;
using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6.Integration.Physics;

internal readonly record struct CurtainBinding(int Panel, uint First, uint Second, uint Third)
{
    internal static bool TryRead(uint first, uint second, uint third, uint panel, out CurtainBinding binding)
    {
        binding = default;
        if ((panel >> 20) is < 0xb21 or > 0xb24 || (panel & 0xfffffu) != 0 ||
            ((first | second | third) & 0xfffu) != 0 ||
            Weight(first) + Weight(second) + Weight(third) != 255 ||
            (first >> 20) == 0 || (second >> 20) == 0 || (third >> 20) == 0)
            return false;
        binding = new((int)((panel >> 20) - 0xb21), first, second, third);
        return true;
    }

    private static int Weight(uint influence) => (int)((influence >> 12) & 255);
    private static int Index(uint influence) => (int)(influence >> 20) - 1;

    internal Vector3 Displacement(Vector3[] deltas)
    {
        int a = Index(First), b = Index(Second), c = Index(Third);
        if ((uint)a >= deltas.Length || (uint)b >= deltas.Length || (uint)c >= deltas.Length)
            throw new InvalidDataException("Curtain vertex references a particle outside its simulation grid.");
        return (deltas[a] * Weight(First) + deltas[b] * Weight(Second) + deltas[c] * Weight(Third)) / 255f;
    }
}

internal static class CurtainMeshPreview
{
    internal sealed record Asset(string Name, string ModelId, long DrawableOffset, uint Archetype, long[] GridOffsets);

    internal static readonly Asset[] Curtains =
    {
        new("alley_curtain_2_01_cloth", "levels.rpf@1a3445010", 0x1a3445010, 0x1da11437,
            new long[] { 0x113ca2010, 0x113ca5010, 0x113ca8010, 0x113cab010 }),
        new("alley_curtain_2_02_cloth", "levels.rpf@1a367c010", 0x1a367c010, 0x955c8402,
            new long[] { 0x113cae010, 0x113cb1010, 0x113cb3010 }),
        new("alley_curtain_2_03_cloth", "levels.rpf@1a3808010", 0x1a3808010, 0x65a72f59,
            new long[] { 0x113cb6010, 0x113cb7010, 0x113cb9010 })
    };

    internal static Gta6DecodedDrawable LoadDrawable(string folder, Asset asset)
    {
        var levels = OpenArchive(folder, "levels.rpf");
        var (sys, gfx) = levels.LoadResourceSegments(asset.DrawableOffset);
        return Gta6DrawableDecoder.DecodeDrawable(sys, gfx, asset.Name);
    }

    internal static Vector3[][] Simulate(string folder, Asset asset, int steps)
        => Simulate(folder, asset, steps, Array.Empty<CurtainCollider>(), out _);

    internal static Vector3[][] Simulate(string folder, Asset asset, int steps, CurtainCollider[] colliders, out int contacts,
        bool useAuthoredMass = false)
    {
        contacts = 0;
        var packs = OpenArchive(folder, "packs.rpf");
        var result = new Vector3[asset.GridOffsets.Length][];
        for (int panel = 0; panel < asset.GridOffsets.Length; panel++)
        {
            var (sys, gfx) = packs.LoadResourceSegments(asset.GridOffsets[panel]);
            var resource = new PedResource { Sys = sys, Gfx = gfx };
            var cloth = ClothDecoder.Parse(resource, out var error);
            if (cloth == null)
                throw new InvalidDataException($"Cannot decode curtain simulation grid {panel}: {error}");
            var source = cloth.Sets[0];
            VerifyArchetype(resource, source.Particles.Count, asset.Archetype);
            var rest = source.Particles.Select(p => new Vector3(p[0], p[1], p[2])).ToArray();
            // Preview anchors select the top edge. The game attachment rules are not decoded yet.
            float top = rest.Max(p => p.Z);
            var pins = Enumerable.Range(0, rest.Length).Where(i => top - rest[i].Z <= 0.02f).ToArray();
            var constraints = Enumerable.Range(0, source.Edges.Count).Where(i =>
            {
                var edge = source.Edges[i];
                return edge.A != edge.B && edge.Rest > 0f &&
                    MathF.Abs(Vector3.Distance(rest[edge.A], rest[edge.B]) - edge.Rest) <= .001f + .001f * edge.Rest;
            }).ToArray();
            if (pins.Length < 2 || constraints.Length == 0)
                throw new InvalidDataException("The curtain grid does not contain the expected edge or constraints.");
            // A fixed acceleration normal to the grid makes the binding visible in the diagnostic.
            var simulation = new ClothPreviewSimulation(source, pins, constraints, new Vector3(4f, 0f, -9.81f), colliders, useAuthoredMass);
            for (int step = 0; step < steps; step++)
                simulation.Step();
            contacts += simulation.Contacts;
            var deltas = new Vector3[rest.Length];
            for (int i = 0; i < rest.Length; i++)
                deltas[i] = simulation.Positions[i] - rest[i];
            result[panel] = deltas;
        }
        return result;
    }

    private static Rpf9File OpenArchive(string folder, string name)
    {
        var rpf = new Rpf9File(Path.Combine(folder, name), name) { IsConsoleTiled = true };
        rpf.ReadStructure();
        return rpf;
    }

    private static void VerifyArchetype(PedResource resource, int count, uint archetype)
    {
        const int header = 0x1b0, stride = 40;
        if (resource.Sys.Length < header + 16 ||
            resource.SysOff(resource.U64(header)) is not int start ||
            resource.U32(header + 8) != count || resource.U32(header + 12) != count ||
            start + count * stride > resource.Sys.Length)
            throw new InvalidDataException("The curtain grid has an invalid archetype table.");
        for (int i = 0; i < count; i++)
            if (resource.U32(start + i * stride) != archetype)
                throw new InvalidDataException("The curtain grid belongs to another archetype.");
    }
}
