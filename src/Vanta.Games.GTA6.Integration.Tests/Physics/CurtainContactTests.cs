#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Vanta.Games.GTA6.Integration.Map;
using Vanta.Games.GTA6.Integration.Ped;
using Vanta.Games.GTA6.Integration.Physics;
using Xunit;
using Xunit.Abstractions;

namespace Vanta.Games.GTA6.Integration.Tests.Physics;

public class CurtainContactTests(ITestOutputHelper output)
{
    [Fact]
    public void CylinderProjectsOntoItsSideAndCapsOutsideOfItsCorner()
    {
        var localToCloth = Matrix4x4.CreateRotationX(MathF.PI / 2) * Matrix4x4.CreateTranslation(4, 2, 1);
        Assert.True(Matrix4x4.Invert(localToCloth, out var inverse));
        var collider = new CurtainCollider(new(-1, -2, -1), new(1, 2, 1), true, localToCloth, inverse);
        Vector3 corner = Vector3.Transform(new Vector3(.9f, 0, .9f), localToCloth);
        Assert.False(collider.Project(ref corner));
        Vector3 side = Vector3.Transform(new Vector3(.75f, 1, 0), localToCloth);
        Assert.True(collider.Project(ref side));
        Assert.InRange(Vector3.Distance(side, Vector3.Transform(new Vector3(1, 1, 0), localToCloth)), 0, 1e-5f);
        Vector3 cap = Vector3.Transform(new Vector3(0, 1.9f, 0), localToCloth);
        Assert.True(collider.Project(ref cap));
        Assert.InRange(Vector3.Distance(cap, Vector3.Transform(new Vector3(0, 2, 0), localToCloth)), 0, 1e-5f);
    }

    [SkippableFact]
    public void BowlingAlleyThinBoundsKeepTheirAuthoredFaces()
    {
        TestEnv.RequireGame();
        var (sys, _) = TestEnv.OpenArchive("levels.rpf").LoadResourceSegments(0x1035928010);
        var original = Gta6BoundsDecoder.DecodeBounds(sys);
        var complete = Gta6BoundsDecoder.DecodeBounds(sys, includeClothBounds: true);
        Assert.Equal(33, original.Children.Count);
        Assert.Equal(4, complete.Children.Count(c => c.Type == Gta6BoundType.CylinderPrimitive));
        var convex = complete.Children.Where(c => c.Type == Gta6BoundType.ConvexEightCorners).ToArray();
        Assert.Equal(new[] { 0x55b0, 0x56b0, 0x57b0, 0x58b0 }, convex.Select(c => c.Offset));
        foreach (var bound in convex)
        {
            Assert.Equal(6, bound.ConvexPlanes.Length);
            Assert.All(bound.ConvexPlanes, plane => Assert.InRange(plane.Normal.Length(), .99999f, 1.00001f));
            var collider = new CurtainCollider(bound.BoxMin, bound.BoxMax, false, Matrix4x4.Identity,
                Matrix4x4.Identity, bound.ConvexPlanes, bound.Margin);
            var center = bound.BoxCenter;
            Assert.True(collider.Project(ref center));
            Assert.InRange(bound.ConvexPlanes.Max(p => Plane.DotCoordinate(p, center) - bound.Margin), -1e-6f, 1e-6f);
        }

        var wedge = convex[0];
        var side = wedge.ConvexPlanes.First(plane => plane.Normal.X > .99f);
        var sample = new Vector3(wedge.BoxMax.X - wedge.Margin - .00003f, -.001f, 0f);
        Assert.True(Plane.DotCoordinate(side, sample) > 0f);
        var exact = new CurtainCollider(wedge.BoxMin, wedge.BoxMax, false, Matrix4x4.Identity,
            Matrix4x4.Identity, wedge.ConvexPlanes);
        var rough = exact with { Planes = null };
        Assert.False(exact.Project(ref sample));
        Assert.True(rough.Project(ref sample));
    }

    [SkippableFact]
    public void BowlingAlleyPropsModifyOnlyTheMovingCurtainPose()
    {
        TestEnv.RequireGame();
        TestEnv.RequireDumps();
        var dump = new MapDump(Path.Combine(TestEnv.DumpsDir, "map"));
        Skip.IfNot(File.Exists(dump.PlacementPath(CurtainContact.InteriorId)), "Bowling alley placement dump required.");
        var interior = dump.ReadMapFile(CurtainContact.InteriorId);
        var curtain = CurtainMeshPreview.Curtains[0];
        var colliders = CurtainContact.Load(TestEnv.GameDir, interior, curtain.ModelId);
        var withoutThinBounds = CurtainContact.Load(TestEnv.GameDir, interior, curtain.ModelId, includeConvex: false);
        Assert.Equal(123, withoutThinBounds.Length);
        int thinBounds = colliders.Count(c => c.Planes != null);
        Assert.True(thinBounds > 0);
        Assert.Equal(withoutThinBounds.Length + thinBounds, colliders.Length);
        output.WriteLine($"Bowling alley: {thinBounds} thin bounds among {colliders.Length} volumes.");
        Assert.Contains(colliders, c => c.Cylinder);
        Assert.Contains(colliders, c => !c.Cylinder);
        var rest = CurtainMeshPreview.Simulate(TestEnv.GameDir, curtain, 0, colliders, out int restContacts);
        Assert.Equal(0, restContacts);
        Assert.All(rest.SelectMany(d => d), delta => Assert.Equal(Vector3.Zero, delta));

        var free = CurtainMeshPreview.Simulate(TestEnv.GameDir, curtain, 90);
        var contact = CurtainMeshPreview.Simulate(TestEnv.GameDir, curtain, 90, colliders, out int contacts);
        Assert.True(contacts > 0);
        Assert.Contains(contact.SelectMany(d => d).Zip(free.SelectMany(d => d)),
            p => Vector3.Distance(p.First, p.Second) > .02f);
        Assert.All(contact.SelectMany(d => d), delta => Assert.InRange(delta.Length(), 0, 2));
        var packs = TestEnv.OpenArchive("packs.rpf");
        int penetrationsWithoutContact = 0, penetrationsWithContact = 0;
        for (int panel = 0; panel < curtain.GridOffsets.Length; panel++)
        {
            var (sys, gfx) = packs.LoadResourceSegments(curtain.GridOffsets[panel]);
            var grid = ClothDecoder.Parse(new PedResource { Sys = sys, Gfx = gfx }, out _)!.Sets[0];
            for (int i = 0; i < grid.Particles.Count; i++)
            {
                var p = grid.Particles[i];
                var restPosition = new Vector3(p[0], p[1], p[2]);
                if (Penetrates(restPosition + free[panel][i]))
                    penetrationsWithoutContact++;
                if (Penetrates(restPosition + contact[panel][i]))
                    penetrationsWithContact++;
            }
        }
        output.WriteLine($"{colliders.Length} volumes, {contacts} projections, penetrating particles {penetrationsWithoutContact} → {penetrationsWithContact}.");
        Assert.True(penetrationsWithoutContact > 0);
        Assert.Equal(0, penetrationsWithContact);

        var drawable = CurtainMeshPreview.LoadDrawable(TestEnv.GameDir, curtain);
        Assert.NotNull(drawable);
        var meshes = drawable.Geometries.Where(g => g.LodIndex == 0).ToArray();
        var pairs = meshes.SelectMany(g => g.Positions.Zip(g.CurtainBindings)).ToArray();
        int freeVertices = pairs.Count(p => Penetrates(p.First + p.Second.Displacement(free[p.Second.Panel])));
        int contactVertices = pairs.Count(p => Penetrates(p.First + p.Second.Displacement(contact[p.Second.Panel])));
        output.WriteLine($"HD mesh vertices inside the comparison volumes: {freeVertices} → {contactVertices} of {pairs.Length}.");
        Assert.True(contactVertices < freeVertices);

        var restPositions = drawable.Geometries.Select(g => g.Positions.ToArray()).ToArray();
        var normals = drawable.Geometries.Select(g => g.Normals.ToArray()).ToArray();
        Assert.Equal((107974, 0f, 0), Gta6DrawableDecoder.DeformCurtain(drawable, rest, colliders));
        for (int i = 0; i < restPositions.Length; i++)
        {
            Assert.Equal(restPositions[i], drawable.Geometries[i].Positions);
            Assert.Equal(normals[i], drawable.Geometries[i].Normals);
        }

        var baseContact = CurtainMeshPreview.Simulate(TestEnv.GameDir, curtain, 90, withoutThinBounds, out int baseProjections);
        float change = contact.SelectMany(d => d).Zip(baseContact.SelectMany(d => d))
            .Max(pair => Vector3.Distance(pair.First, pair.Second));
        output.WriteLine($"Thin-volume comparison: {baseProjections} → {contacts} projections; maximum shift {change:F6} m.");
        Assert.True(float.IsFinite(change));

        var weightedRest = CurtainMeshPreview.Simulate(TestEnv.GameDir, curtain, 0, colliders, out int weightedRestContacts,
            useAuthoredMass: true);
        Assert.Equal(0, weightedRestContacts);
        Assert.All(weightedRest.SelectMany(d => d), delta => Assert.Equal(Vector3.Zero, delta));
        var weighted = CurtainMeshPreview.Simulate(TestEnv.GameDir, curtain, 90, colliders, out int weightedContacts,
            useAuthoredMass: true);
        float weightedShift = weighted.SelectMany(d => d).Zip(contact.SelectMany(d => d))
            .Max(pair => Vector3.Distance(pair.First, pair.Second));
        output.WriteLine($"Authored masses: {contacts} → {weightedContacts} particle projections; maximum shift {weightedShift:F6} m.");
        Assert.InRange(weightedShift, .001f, 1f);
        Assert.True(weightedContacts > 0);

        var (_, _, corrected) = Gta6DrawableDecoder.DeformCurtain(drawable, contact, colliders);
        int finalVertices = meshes.Sum(g => g.Positions.Count(Penetrates));
        float greatestCorrection = 0f;
        int restVertices = pairs.Count(p => Penetrates(p.First));
        int beforeFaces = 0, afterFaces = 0, faceSamples = 0;
        foreach (var mesh in meshes)
        {
            var index = drawable.Geometries.IndexOf(mesh);
            var centers = restPositions[index].Zip(mesh.CurtainBindings)
                .Select(p => p.First + p.Second.Displacement(contact[p.Second.Panel])).ToArray();
            for (int v = 0; v < centers.Length; v++)
                greatestCorrection = MathF.Max(greatestCorrection, Vector3.Distance(mesh.Positions[v], centers[v]));
            for (int i = 0; i < mesh.Indices.Length; i += 3)
            {
                int a = mesh.Indices[i], b = mesh.Indices[i + 1], c = mesh.Indices[i + 2];
                if (Penetrates((centers[a] + centers[b] + centers[c]) / 3f))
                    beforeFaces++;
                if (Penetrates((mesh.Positions[a] + mesh.Positions[b] + mesh.Positions[c]) / 3f))
                    afterFaces++;
                faceSamples++;
            }
        }
        output.WriteLine($"HD: rest penetrations {restVertices}; vertex projections {contactVertices} → {finalVertices}; " +
            $"face centroid samples {beforeFaces} → {afterFaces} of {faceSamples}; max correction {greatestCorrection:F5} m. " +
            $"Surface corrections across LODs: {corrected}.");
        Assert.True(corrected > 0);
        Assert.True(finalVertices < contactVertices / 2);
        Assert.True(afterFaces < beforeFaces);

        var weightedDrawable = CurtainMeshPreview.LoadDrawable(TestEnv.GameDir, curtain);
        Assert.NotNull(weightedDrawable);
        var (_, _, weightedCorrections) = Gta6DrawableDecoder.DeformCurtain(weightedDrawable, weighted, colliders);
        int weightedVertices = 0, weightedFaces = 0;
        foreach (var mesh in weightedDrawable.Geometries.Where(g => g.LodIndex == 0))
        {
            weightedVertices += mesh.Positions.Count(Penetrates);
            for (int i = 0; i < mesh.Indices.Length; i += 3)
            {
                var center = (mesh.Positions[mesh.Indices[i]] + mesh.Positions[mesh.Indices[i+1]] +
                    mesh.Positions[mesh.Indices[i+2]]) / 3f;
                if (Penetrates(center))
                    weightedFaces++;
            }
        }
        output.WriteLine($"Weighted HD residuals: {weightedVertices} vertices and {weightedFaces} face centroids; " +
            $"{weightedCorrections} surface corrections across LODs.");
        Assert.InRange(weightedVertices, 0, contactVertices / 2);
        Assert.InRange(weightedFaces, 0, beforeFaces - 1);

        bool Penetrates(Vector3 position)
        {
            foreach (var collider in colliders)
            {
                var projected = position;
                if (collider.Project(ref projected) && Vector3.DistanceSquared(projected, position) > .005f * .005f)
                    return true;
            }
            return false;
        }
    }
}
