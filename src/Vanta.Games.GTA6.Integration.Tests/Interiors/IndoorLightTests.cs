using System;
using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Interiors;
using Vanta.Games.GTA6.RPF9;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Interiors;

public class IndoorLightTests
{
    static readonly Quaternion QuarterTurn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2);

    [Fact]
    public void A_room_holds_the_points_inside_its_turned_box()
    {
        var room = new IndoorSpace(new Vector3(100, 50, 3), QuarterTurn, new Vector3(0, 0, 0), new Vector3(10, 2, 3));
        Assert.True(room.Contains(new Vector3(99, 58, 4)));
        Assert.False(room.Contains(new Vector3(108, 51, 4)));
        Assert.False(room.Contains(new Vector3(99, 58, 7)));
    }

    [Fact]
    public void A_room_seen_from_a_scene_holds_the_same_points()
    {
        var room = new IndoorSpace(new Vector3(100, 50, 3), QuarterTurn, new Vector3(0, 0, 0), new Vector3(10, 2, 3));
        var place = Matrix4x4.CreateFromYawPitchRoll(0, 0, 0.7f) * Matrix4x4.CreateTranslation(90, 40, 2);
        Matrix4x4.Invert(place, out var toScene);
        var inScene = room.In(toScene, Quaternion.CreateFromRotationMatrix(toScene));
        foreach (var p in new[] { new Vector3(99, 58, 4), new Vector3(108, 51, 4), new Vector3(99.9f, 50.1f, 3.1f) })
            Assert.Equal(room.Contains(p), inScene.Contains(Vector3.Transform(p, toScene)));
    }

    [Fact]
    public void The_room_that_stands_for_the_outside_is_not_indoors()
    {
        var interior = new MloArchetype();
        interior.Rooms.Add(new MloRoom { Index = 0, BoundsMin = new Vector3(-50), BoundsMax = new Vector3(50) });
        interior.Rooms.Add(new MloRoom { Index = 1, BoundsMin = new Vector3(-1), BoundsMax = new Vector3(1) });
        IReadOnlyList<IndoorSpace> rooms = Rpf9FileManager.Rooms(interior, Vector3.Zero, Quaternion.Identity);
        Assert.Single(rooms);
        Assert.True(IndoorSpace.AnyContains(rooms, Vector3.Zero));
        Assert.False(IndoorSpace.AnyContains(rooms, new Vector3(5, 0, 0)));
        Assert.False(IndoorSpace.AnyContains(null, Vector3.Zero));
    }

    [Theory]
    [InlineData(0, 0, false)]
    [InlineData(18, 0, false)]  // small things left out of reflections
    [InlineData(64, 0, true)]   // a room's simple copy
    [InlineData(127, 32, true)] // the blank shell of a shop
    [InlineData(0, 16, true)]   // only for bounced light
    [InlineData(0, 64, false)]
    public void Copies_made_for_light_and_reflections_are_not_seen(int leftOutOf, int onlyIn, bool unseen) =>
        Assert.Equal(unseen, new MloEntity { LeftOutOf = (ushort)leftOutOf, OnlyIn = (ushort)onlyIn }.Unseen);

    [Fact]
    public void The_light_of_a_room_compiles() => Assert.NotNull(Vanta.Core.Shaders.VantaIndoorLightShader.Bytecode);
}
