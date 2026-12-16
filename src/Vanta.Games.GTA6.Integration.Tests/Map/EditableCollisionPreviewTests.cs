using System;
using System.IO;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Physics;
using Vanta.Games.GTA6.Integration.Map;
using Vanta.Games.GTA6.RPF9;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Map;

public sealed class EditableCollisionPreviewTests
{
    [SkippableTheory]
    [InlineData(1f)]
    [InlineData(1.5f)]
    public void EcolaCapsulePreservesAuthoredAxesAndContact(float scale)
    {
        TestEnv.RequireGame();
        const string name = "prop_am_soda_ecola_bottle_01c";
        const string id = GTA6Map.EcolaBottlePreviewModelId;
        var manager = new Rpf9FileManager(new GTA6Game()) { Folder = TestEnv.GameDir };
        Assert.Null(new GTA6MapFileCache(manager).GetOrLoadPiece(id, name, loadTextures: false).Collider);
        var cache = new GTA6MapFileCache(manager, decodeEditableCollision: false, decodeDynamicPreview: true);
        var source = cache.GetOrLoadPiece(id, name, loadTextures: false).Collider;
        var original = Assert.Single(source.CompoundParts);
        var capsule = GTA6Map.CreateDynamicPreviewCollider(source, scale);
        Assert.Equal(ColliderType.Capsule, capsule.ColliderType);
        Assert.InRange(original.PartSize.X, .03631f, .03633f);
        Assert.InRange(original.PartSize.Y, .09999f, .10001f);
        Assert.Equal(original.PartSize * scale, capsule.PartSize);
        Assert.Equal(original.Position * scale, capsule.Position);
        Assert.Equal(original.Orientation, capsule.Orientation);
        Assert.InRange(Vector3.Distance(Vector3.Transform(Vector3.UnitY, original.Orientation), Vector3.UnitZ), 0f, .001f);

        var level = new Level("dynamic capsule collision integration test");
        level.InitPhysicsSim();
        try
        {
            var sim = level.PhysicsSim;
            sim.Add(new Entity(new Piece { Collider = new Collider(ColliderType.Box) { PartSize = new Vector3(4f, 4f, 1f) } },
                new Vector3(0f, 0f, -.5f)) { PhysicsType = PhysicsObjectType.Static });
            var orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI * .5f);
            var bottle = new Entity(new Piece { Collider = capsule }, new Vector3(0f, 0f, 1.4f), orientation)
                { PhysicsType = PhysicsObjectType.Dynamic };
            var reference = new PhysicsObjectRef(bottle, capsule);
            reference.SyncToPhysics(out var initial);
            Assert.InRange(Vector3.Distance(initial.Position - bottle.Position,
                Vector3.Transform(capsule.Position, orientation)), 0f, .0001f);
            Assert.InRange(Vector3.Distance(Vector3.Transform(Vector3.UnitY, initial.Orientation), Vector3.UnitX), 0f, .001f);
            sim.Add(bottle);
            for (int i = 0; i < 180; i++)
                sim.Update(1f / 60f);
            reference.SyncToPhysics(out var settled);
            float radius = capsule.PartSize.X;
            Assert.InRange(settled.Position.Z, radius - .003f, radius + .003f);
            Assert.InRange(bottle.Velocity.Length(), 0f, .01f);
            var rayStart = settled.Position + Vector3.UnitZ;
            var centerRay = new Ray(rayStart, -Vector3.UnitZ);
            var alongAxis = new Ray(rayStart + new Vector3(capsule.PartSize.Y * .45f, 0f, 0f), -Vector3.UnitZ);
            var acrossAxis = new Ray(rayStart + new Vector3(0f, capsule.PartSize.Y * .45f, 0f), -Vector3.UnitZ);
            var centerHit = sim.RayCast(in centerRay, 2f);
            Assert.Same(bottle, centerHit.HitEntity);
            Assert.InRange(centerHit.HitPosition.Z, 2f * radius - .004f, 2f * radius + .004f);
            Assert.Same(bottle, sim.RayCast(in alongAxis, 2f).HitEntity);
            Assert.Null(sim.RayCast(in acrossAxis, 2f).HitEntity);
            Assert.Null(sim.RayCast(in centerRay, 2f, ignoreDynamic: true).HitEntity);
            sim.Remove(bottle);
            sim.Update(1f / 60f);
            var removed = sim.RayCast(in centerRay, 2f);
            Assert.True(removed.Hit);
            Assert.Null(removed.HitEntity);
        }
        finally
        {
            level.DisposePhysicsSim();
        }
    }

    [SkippableTheory]
    [InlineData(1f, 1f, 1f)]
    [InlineData(1.5f, 1.5f, 1.5f)]
    [InlineData(1.25f, 1.65f, .75f)]
    public void MedicalBoxPreservesRotatedBoundsAndContactWhenScaled(float x, float y, float z)
    {
        TestEnv.RequireGame();
        const string name = "prop_am_box_cardboard_medical_06a";
        var manager = new Rpf9FileManager(new GTA6Game()) { Folder = TestEnv.GameDir };
        var normalCache = new GTA6MapFileCache(manager, decodeEditableCollision: true);
        Assert.Null(normalCache.GetOrLoadPiece(GTA6Map.MedicalBoxPreviewModelId, name, loadTextures: false).Collider);
        var cache = new GTA6MapFileCache(manager, decodeEditableCollision: false, decodeDynamicPreview: true);
        var source = cache.GetOrLoadPiece(GTA6Map.MedicalBoxPreviewModelId, name, loadTextures: false).Collider;
        var original = Assert.Single(source.CompoundParts);
        var scale = new Vector3(x, y, z);
        var box = GTA6Map.CreateDynamicPreviewCollider(source, scale);
        Assert.Equal(ColliderType.Box, box.ColliderType);
        Assert.InRange(Vector3.Distance(original.PartSize, new Vector3(.2734511f, .4405431f, .252f)), 0f, .000001f);
        Assert.Equal(original.PartSize * scale, box.PartSize);
        Assert.Equal(original.Position * scale, box.Position);
        Assert.Equal(original.Mass * x * y * z, box.Mass);
        Assert.Null(GTA6Map.CreateDynamicPreviewCollider(source, 0f));
        Assert.Null(GTA6Map.CreateDynamicPreviewCollider(source, float.Epsilon));
        Assert.Null(GTA6Map.CreateDynamicPreviewCollider(source, float.MaxValue));
        var level = new Level("dynamic medical box collision integration test");
        level.InitPhysicsSim();
        try
        {
            var sim = level.PhysicsSim;
            var floor = new Entity(new Piece { Collider = new Collider(ColliderType.Box) { PartSize = new Vector3(4f, 4f, 1f) } },
                new Vector3(0f, 0f, -.5f)) { PhysicsType = PhysicsObjectType.Static };
            var orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI * .5f);
            var entity = new Entity(new Piece { Collider = box }, new Vector3(0f, 0f, 1.4f), orientation)
                { PhysicsType = PhysicsObjectType.Dynamic };
            var reference = new PhysicsObjectRef(entity, box);
            reference.SyncToPhysics(out var initial);
            Assert.InRange(initial.Position.X, -.013563f * y - .0001f, -.013563f * y + .0001f);
            Assert.InRange(initial.Position.Y, .010152f * x - .0001f, .010152f * x + .0001f);
            sim.Add(floor);
            sim.Add(entity);
            for (int i = 0; i < 180; i++)
                sim.Update(1f / 60f);
            reference.SyncToPhysics(out var settled);
            Assert.InRange(settled.Position.Z, box.PartSize.Z * .5f - .004f, box.PartSize.Z * .5f + .004f);
            Assert.InRange(entity.Velocity.Length(), 0f, .01f);

            // With a quarter turn about Z the longer authored Y side spans world X.
            float betweenSides = (box.PartSize.X + box.PartSize.Y) * .25f;
            var longSide = new Ray(settled.Position + new Vector3(betweenSides, 0f, 2f), -Vector3.UnitZ);
            var shortSide = new Ray(settled.Position + new Vector3(0f, betweenSides, 2f), -Vector3.UnitZ);
            var hit = sim.RayCast(in longSide, 3f);
            Assert.Same(entity, hit.HitEntity);
            Assert.InRange(hit.HitPosition.Z, box.PartSize.Z - .006f, box.PartSize.Z + .006f);
            Assert.Null(sim.RayCast(in shortSide, 3f).HitEntity);
            Assert.Null(sim.RayCast(in longSide, 3f, ignoreDynamic: true).HitEntity);
            sim.Remove(entity);
            sim.Update(1f / 60f);
            var removed = sim.RayCast(in longSide, 3f);
            Assert.True(removed.Hit);
            Assert.Null(removed.HitEntity);
        }
        finally
        {
            level.DisposePhysicsSim();
        }
    }

    [SkippableFact]
    public void SnackBagPreservesShearedBoundsAndDynamicHits()
    {
        TestEnv.RequireGame();
        const string name = "prop_am_snack_chips_flamingos_01a_open";
        var manager = new Rpf9FileManager(new GTA6Game()) { Folder = TestEnv.GameDir };
        var cache = new GTA6MapFileCache(manager, decodeEditableCollision: false, decodeDynamicPreview: true);
        var source = cache.GetOrLoadPiece(GTA6Map.SnackBagPreviewModelId, name, loadTextures: false).Collider;
        var original = Assert.Single(source.CompoundParts);
        var scale = new Vector3(1.7f, .85f, .75f);
        var hull = GTA6Map.CreateDynamicPreviewCollider(source, scale);
        Assert.Equal(ColliderType.ConvexHull, hull.ColliderType);
        Assert.Equal(8, hull.PartMesh.VertexCount);
        Assert.Equal(original.Position * scale, hull.Position);
        Assert.Equal(original.Mass * scale.X * scale.Y * scale.Z, hull.Mass);
        var tensor = hull.BodyInertia.InverseInertiaTensor;
        Assert.True(MathF.Abs(tensor.YX) + MathF.Abs(tensor.ZX) + MathF.Abs(tensor.ZY) > .01f);

        var level = new Level("dynamic sheared snack bag");
        level.InitPhysicsSim();
        try
        {
            var sim = level.PhysicsSim;
            sim.GravityVec = Vector3.Zero;
            var entity = new Entity(new Piece { Collider = hull }, new Vector3(0f, 0f, 1f))
                { PhysicsType = PhysicsObjectType.Dynamic };
            sim.Add(entity);
            sim.Update(1f / 60f);
            new PhysicsObjectRef(entity, hull).SyncToPhysics(out var state);
            var inverse = Quaternion.Inverse(original.Orientation);
            foreach (var axis in new[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ })
            {
                // Intersect the original local box after reversing the authored rotation and scaling.
                var localDirection = Vector3.Abs(Vector3.Transform(axis / scale, inverse));
                var half = original.PartSize / (2f * localDirection);
                float expected = MathF.Min(half.X, MathF.Min(half.Y, half.Z));
                var direction = Vector3.Transform(axis, entity.Orientation);
                var ray = new Ray(state.Position + 2f * direction, -direction);
                var hit = sim.RayCast(in ray, 3f);
                Assert.Same(entity, hit.HitEntity);
                Assert.InRange(Vector3.Dot(hit.HitPosition - state.Position, direction), expected - .001f, expected + .001f);
            }
            sim.Remove(entity);
            sim.Update(1f / 60f);
            var removed = new Ray(state.Position + 2f * Vector3.UnitZ, -Vector3.UnitZ);
            Assert.Null(sim.RayCast(in removed, 3f).HitEntity);
        }
        finally
        {
            level.DisposePhysicsSim();
        }
    }

    [SkippableTheory]
    [InlineData(GTA6Map.DynamicPreviewModelId, "prop_am_bowling_ball_01a", .10886435f, false)]
    [InlineData(GTA6Map.BeachBallPreviewModelId, "prop_am_beachball_01b", .2485f, true)]
    public void SpherePreservesAuthoredPivotAndLeavesNoHitAfterRemoval(string modelId, string name,
        float radius, bool offsetPivot)
    {
        TestEnv.RequireGame();
        var manager = new Rpf9FileManager(new GTA6Game()) { Folder = TestEnv.GameDir };
        var standard = new GTA6MapFileCache(manager, decodeEditableCollision: true)
            .GetOrLoadPiece(modelId, name, loadTextures: false);
        Assert.NotNull(standard);
        Assert.Null(standard.Collider);
        var piece = new GTA6MapFileCache(manager, decodeEditableCollision: false, decodeDynamicPreview: true)
            .GetOrLoadPiece(modelId, name, loadTextures: false);
        Assert.NotNull(piece);
        var collider = GTA6Map.CreateDynamicPreviewCollider(piece.Collider);
        Assert.NotNull(collider);
        Assert.Null(collider.PartChildren);
        Assert.Null(collider.CompoundParts);
        Assert.Equal(ColliderType.Sphere, collider.ColliderType);
        Assert.InRange(collider.PartSize.X, radius - .001f, radius + .001f);
        Assert.Equal(piece.Collider.CompoundParts[0].Position, collider.Position);
        Assert.Equal(offsetPivot, collider.Position.Length() > .1f);

        var level = new Level("dynamic sphere collision integration test");
        level.InitPhysicsSim();
        try
        {
            var sim = level.PhysicsSim;
            var floor = new Entity(new Piece { Collider = new Collider(ColliderType.Box) { PartSize = new Vector3(4f, 4f, 1f) } },
                new Vector3(0f, 0f, -.5f)) { PhysicsType = PhysicsObjectType.Static };
            var orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI * .5f);
            var ball = new Entity(new Piece { Collider = collider }, new Vector3(0f, 0f, 2f), orientation)
                { PhysicsType = PhysicsObjectType.Dynamic };
            sim.Add(floor);
            sim.Add(ball);
            for (int i = 0; i < 180; i++)
                sim.Update(1f / 60f);
            var center = ball.Position + Vector3.Transform(collider.Position, ball.Orientation);
            Assert.InRange(center.Z, radius - .004f, radius + .004f);
            Assert.InRange(ball.Velocity.Length(), 0f, .01f);

            var ray = new Ray(new Vector3(center.X, center.Y, 4f), -Vector3.UnitZ);
            var inclusive = sim.RayCast(in ray, 5f);
            Assert.Same(ball, inclusive.HitEntity);
            Assert.InRange(inclusive.HitPosition.Z, 2 * radius - .004f, 2 * radius + .004f);
            var staticOnly = sim.RayCast(in ray, 5f, ignoreDynamic: true);
            Assert.True(staticOnly.Hit);
            Assert.InRange(staticOnly.HitPosition.Z, -.001f, .001f);

            sim.Remove(ball);
            sim.Update(1f / 60f);
            var removed = sim.RayCast(in ray, 5f);
            Assert.True(removed.Hit);
            Assert.Null(removed.HitEntity);
            Assert.InRange(removed.HitPosition.Z, -.001f, .001f);
        }
        finally
        {
            level.DisposePhysicsSim();
        }
    }

    [SkippableTheory]
    [InlineData(GTA6Map.EditableCollisionPreview.VerifiedModelId, 0xfe720c010L, "prop_am_door_sliding_modshop_01a_l", 1f)]
    [InlineData(GTA6Map.EditableCollisionPreview.MirroredModelId, 0xfe7228010L, "prop_am_door_sliding_modshop_01a_r", -1f)]
    public void VerifiedDoorCollisionFollowsSnapshotsAndLeavesNoStaleCollider(string id, long offset, string name, float side)
    {
        TestEnv.RequireGame();
        var archive = new Rpf9File(Path.Combine(TestEnv.GameDir, "levels.rpf"), "levels.rpf") { IsConsoleTiled = true };
        var (system, _) = archive.LoadResourceSegments(offset);
        var bounds = Gta6BoundsDecoder.DecodeBounds(system);
        Assert.NotNull(bounds);
        Assert.Equal(13, bounds.Children.Count);
        Assert.All(bounds.Children, child => Assert.Equal(Gta6BoundType.Box, child.Type));
        var manager = new Rpf9FileManager(new GTA6Game()) { Folder = TestEnv.GameDir };
        var standard = new GTA6MapFileCache(manager).GetOrLoadPiece(id, name, loadTextures: false);
        Assert.NotNull(standard);
        Assert.Null(standard.Collider);
        var piece = new GTA6MapFileCache(manager, decodeEditableCollision: true)
            .GetOrLoadPiece(id, name, loadTextures: false);
        Assert.NotNull(piece);
        var collider = piece.Collider;
        Assert.NotNull(collider);
        var level = new Level("editable collision integration test");
        level.InitPhysicsSim();

        try
        {
            var sim = level.PhysicsSim;
            var preview = new GTA6Map.EditableCollisionPreview();
            Vector3 start = new(50f, 100f, 20f);
            var original = new MapEditPlacement("new:00000000000000000000000000000001", id,
                "door", start, Quaternion.Identity, Vector3.One, false);
            Assert.Null(preview.GetProxy(level, original with { Key = "levels.rpf@abc0#1" }, collider));
            Assert.Null(preview.GetProxy(level, original with { ModelId = "levels.rpf@104c4e9010" }, collider));

            var first = preview.GetProxy(level, original, collider);
            Assert.NotNull(first);
            Assert.Same(first, preview.GetProxy(level, original, collider));
            sim.Add(first);
            sim.Update(1f / 60f);
            var firstRay = new Ray(start + 7f * Vector3.UnitZ, -Vector3.UnitZ);
            var hit = sim.RayCast(in firstRay, 8f, ignoreDynamic: true);
            Assert.True(hit.Hit);
            Assert.InRange(hit.HitPosition.Z - start.Z, bounds.BoxMin.Z, bounds.BoxMax.Z + .01f);

            var localSample = new Vector3(side, 0f, 7f);
            var sampleRay = new Ray(start + localSample, -Vector3.UnitZ);
            var unitSample = sim.RayCast(in sampleRay, 8f, ignoreDynamic: true);
            Assert.True(unitSample.Hit);
            foreach (var scale in new[] { new Vector3(2f), new Vector3(2f, 0.5f, 1.5f), new Vector3(-2f, 0.5f, 1.5f) })
            {
                var scaled = preview.GetProxy(level, original with { Scale = scale }, collider);
                Assert.NotNull(scaled);
                Assert.NotSame(first, scaled);
                sim.Remove(first);
                sim.Add(scaled);
                sim.Update(1f / 60f);
                var scaledRay = new Ray(start + localSample * scale, -Vector3.UnitZ);
                var scaledHit = sim.RayCast(in scaledRay, 8f * scale.Z, ignoreDynamic: true);
                Assert.True(scaledHit.Hit, $"Missing collision at scale {scale}");
                Assert.InRange(scaledHit.HitPosition.Z,
                    start.Z + (unitSample.HitPosition.Z - start.Z) * scale.Z - .001f,
                    start.Z + (unitSample.HitPosition.Z - start.Z) * scale.Z + .001f);
                sim.Remove(scaled);
                sim.Add(first);
                sim.Update(1f / 60f);
            }

            var moved = original with
            {
                Position = start + 18f * Vector3.UnitX,
                Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2f),
            };
            var revised = preview.GetProxy(level, moved, collider);
            Assert.NotNull(revised);
            Assert.NotSame(first, revised);
            sim.Remove(first);
            sim.Add(revised);
            sim.Update(1f / 60f);
            var movedRay = new Ray(moved.Position + 7f * Vector3.UnitZ, -Vector3.UnitZ);
            Assert.False(sim.RayCast(in firstRay, 8f, ignoreDynamic: true).Hit);
            Assert.True(sim.RayCast(in movedRay, 8f, ignoreDynamic: true).Hit);

            Assert.Null(preview.GetProxy(level, moved with { Scale = new Vector3(0f, 1f, 1f) }, collider));
            sim.Remove(revised);
            sim.Update(1f / 60f);
            Assert.False(sim.RayCast(in movedRay, 8f, ignoreDynamic: true).Hit);
            Assert.Null(preview.GetProxy(level, moved with { Deleted = true }, collider));

            var reopened = new GTA6Map.EditableCollisionPreview().GetProxy(level, moved, collider);
            Assert.NotSame(revised, reopened);
            sim.Add(reopened);
            sim.Update(1f / 60f);
            Assert.True(sim.RayCast(in movedRay, 8f, ignoreDynamic: true).Hit);
        }
        finally
        {
            level.DisposePhysicsSim();
        }
    }
}
