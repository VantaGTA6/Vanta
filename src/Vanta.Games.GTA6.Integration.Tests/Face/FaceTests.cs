using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Anim;
using Vanta.Games.GTA6.Integration.Face;
using Vanta.Games.GTA6.Integration.Index;
using Vanta.Games.GTA6.Integration.Ped;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests;

public class FaceTests
{
    const uint Ptr = 0x50000000;

    static byte[] Bytes(Action<BinaryWriter> write)
    {
        using var s = new MemoryStream();
        using var w = new BinaryWriter(s);
        write(w);
        w.Flush();
        return s.ToArray();
    }

    [Fact]
    public void Layout_GivesOneInputPerControl_AndTwoPerPair()
    {
        var b = Bytes(w =>
        {
            w.Write(new byte[0x10]); w.Write(0xabcd0123u); w.Write(0u);
            foreach (uint x in new[] { 2u, 2u, Ptr | 0x198, 0u, 3u, 3u, Ptr | 0x1a8, 0u, 2u, 2u, Ptr | 0x1b0 }) w.Write(x);
            w.Write(new byte[0x198 - (int)w.BaseStream.Position]);
            w.Write(11u); w.Write(FaceLayout.ControlKind); w.Write(22u); w.Write(FaceLayout.ControlKind);
            w.Write((ushort)5); w.Write((ushort)6); w.Write((ushort)0); w.Write((ushort)0);
            w.Write((byte)2); w.Write((byte)1);
        });
        var l = FaceLayout.Parse(b);
        Assert.Equal(0xabcd0123u, l.Id);
        Assert.Equal(7, l.InputCount);
        Assert.Equal(new[] { 5, 6 }, l.Inputs[(11, FaceLayout.ControlKind)]);
        Assert.Equal(new[] { 0 }, l.Inputs[(22, FaceLayout.ControlKind)]);
    }

    /// <summary>Two inputs, the constant 0.5 (register 4); two streams: r8 = in0 * 0.5, r12 = in1 + 0.5, given one phase later.</summary>
    static byte[] Program() => Bytes(w =>
    {
        void Align() { while ((w.BaseStream.Position - 4) % 4 != 0) w.Write((byte)0); }
        void Step(byte op, ushort target, params ushort[] args)
        {
            w.Write((ushort)1);
            Align();
            w.Write(0); // padding met in real programs
            w.Write(op); w.Write(target); w.Write((ushort)(args.Length / 2));
            foreach (var a in args) w.Write(a);
            if (w.BaseStream.Position % 2 != 0) w.Write((byte)0);
        }
        w.Write((Half)0.5f); w.Write((ushort)0);
        foreach (ushort x in new ushort[] { 2, 1, 2, 0, 0, 0, 0, 0 }) w.Write(x);
        long at = w.BaseStream.Position;
        w.Write(0u);
        ushort first = (ushort)((w.BaseStream.Position - 4) / 2);
        w.Write((ushort)2); Step(5, 8, 0, 4); Step(2, 0, 0, 8, 1, 12);
        ushort second = (ushort)((w.BaseStream.Position - 4) / 2);
        w.Write((ushort)1); Step(3, 12, 1, 4);
        w.BaseStream.Position = at;
        w.Write(first); w.Write(second);
        w.BaseStream.Position = w.BaseStream.Length;
        w.Write(new byte[8]);
    });

    [Fact]
    public void Formulas_AdvancePhaseByPhase_AndStayBetweenZeroAndOne()
    {
        var f = FaceFormulas.Parse(Program(), 4, 2, 2);
        Assert.Equal(new[] { 0.4f, 0.7f }, f.Evaluate(new[] { 0.8f, 0.2f }).Select(x => MathF.Round(x, 4)));
        Assert.Equal(new[] { 0f, 1f }, f.Evaluate(new[] { -1f, 3f }));
        Assert.Throws<InvalidDataException>(() => FaceFormulas.Parse(Program(), 4, 3, 2));
    }

    [Fact]
    public void Shapes_ApplyTheirBlocksInBothOrders()
    {
        // inputs are taken in the order 1, 0; outputs 0..2 from one matrix (by input), 3..5 the same added twice from another (by output)
        var data = Bytes(w =>
        {
            foreach (uint x in new uint[] { 1, 0 }) w.Write(x);
            foreach (uint x in new uint[] { 2, 1, 0, 3, 4, 5 }) w.Write(x);
            foreach (float x in new[] { 1f, 2f, 3f, 10f, 20f, 30f }) w.Write((Half)x); // [input, output]
            foreach (float x in new[] { 1f, 10f, 2f, 20f, 3f, 30f }) w.Write((Half)x); // [output, input]
        });
        var code = new List<uint> { 11, 0, 0, 0, 0, 0, 0, 0, 3, 0 };
        void Matrix(uint op, uint target, uint bit, int size) { int n = code.Count; code.AddRange(new[] { op, target, 101u, bit, 1u, 2u, 3u, 2u }); while (code.Count < n + size) code.Add(0); }
        code.AddRange(new uint[] { 572, 100, 0, 0, 1, 0, 2 });
        var slice = new uint[40];
        (slice[0], slice[1], slice[2], slice[20]) = (566, 101, 100, 2);
        code.AddRange(slice);
        Matrix(814, 102, 32 * 8, 24);
        Matrix(815, 103, 44 * 8, 36);
        code.AddRange(new uint[] { 323, 3, 102, 0, 0, 3, 323, 3, 103, 3, 0, 3, 324, 3, 103, 3, 0, 3 });
        code.AddRange(new uint[] { 572, 5, 0, 8 * 8, 1, 0, 6, 0xff00 });
        var p = new FaceShapes(code.ToArray(), data, 2, 6).Evaluate(new[] { 1f, 0.5f }); // taken as 0.5, 1
        Assert.Equal(new[] { new Vector3(31.5f, 21f, 10.5f), new Vector3(21f, 42f, 63f) }, p);
        code[^8] = 599;
        Assert.Throws<InvalidDataException>(() => new FaceShapes(code.ToArray(), data, 2, 6));
    }

    [Fact]
    public void Points_GoByTextureCoordinate_WhateverTheVertexOrder()
    {
        var uv = new[] { new Vector2(0.5f, 0.5f), new Vector2(0.1f, 0.9f), new Vector2(0.1f, 0.2f), new Vector2(0.5f, 0.5f) };
        var (rank, count, signature) = FacePoints.Ranks(uv);
        Assert.Equal(new[] { 2, 1, 0, 2 }, rank);
        var points = new FacePoints(signature, new ushort[] { 1, 0, 2 }, new[] { (0, 2) });
        var v = points.Match(uv);
        Assert.Equal(new[] { 1, -1, 0, 1 }, v.Point);
        Assert.Equal(new[] { 1, 0, -1, 1 }, points.Match(uv.Reverse().ToArray()).Point);
        Assert.Null(points.Match(uv.Select(x => x * 0.5f).ToArray()));
        Assert.Equal(3, count);
        // 10 mm apart, each lid moves 4 mm: 2 mm left; lids that do not move fit nobody
        var rest = new[] { new Vector3(0, 0, 0), default, new Vector3(0, 0, 0.010f), new Vector3(0, 0, 0) };
        Assert.Equal(0.002f, v.LidGap(rest, new[] { new Vector3(0, 0, -0.004f), new Vector3(0, 0, 0.004f) }), 5);
        Assert.Equal(float.PositiveInfinity, v.LidGap(rest, new Vector3[2]));
    }

    [Fact]
    public void Jaw_TakesTheChinAlong_AndEyesTurnToTheirControl()
    {
        Vector3 hinge = new(0, 0, 0.67f), chin = new(0, -0.1f, 0.59f), moved = new(0.002f, -0.085f, 0.57f);
        var m = FacePose.JawFrom(hinge, chin, moved);
        Assert.True((Vector3.Transform(chin, m) - moved).Length() < 1e-5f);
        Assert.True(MathF.Abs(m.GetDeterminant() - 1f) < 1e-4f);
        Assert.True((Vector3.Transform(chin, FacePose.JawFrom(hinge, chin, chin)) - chin).Length() < 1e-6f);
        var ahead = -Vector3.UnitY;
        Assert.True(Vector3.Transform(ahead, FacePose.Gaze(1f, 0f)).X > 0.4f);
        Assert.True(Vector3.Transform(ahead, FacePose.Gaze(0f, 1f)).Z > 0.4f);
        Assert.Equal(ahead, Vector3.Transform(ahead, FacePose.Gaze(0f, 0f)));
    }

    [Fact]
    public void BodyAndFaceClips_FindEachOther()
    {
        var d = new ClipDictionary();
        d.Clips.AddRange(new[] { "x/nate", "x/nate_face", "x/crate" }.Select(n => new Clip { Name = n }));
        Assert.Same(d.Clips[1], Cutscenes.FaceOf(d, d.Clips[0]));
        Assert.Same(d.Clips[1], Cutscenes.FaceOf(d, d.Clips[1]));
        Assert.Same(d.Clips[0], Cutscenes.BodyOf(d, d.Clips[1]));
        Assert.Null(Cutscenes.FaceOf(d, d.Clips[2]));
        Assert.Null(Cutscenes.BodyOf(d, d.Clips[0]));
    }

    /// <summary>The animation of an animal's face can carry the name of its body's: it is still one animal.</summary>
    [Fact]
    public void AnAnimalsFace_IsNotASecondAnimal()
    {
        var d = new ClipDictionary();
        d.Animations.Add(new Vanta.Games.GTA6.Integration.Anim.Animation { Name = "pack:/cinematic_q8@crm_dog_boxer_m_00@0@60_1.anim" });
        foreach (var name in new[] { "x/crm_dog_boxer_m_00", "x/crm_dog_boxer_m_00_face", "x/crm_cat_m_00_face" })
        {
            var c = new Clip { Name = name };
            c.Bindings.Add(new Binding());
            d.Clips.Add(c);
        }
        Assert.Equal(new[] { false, true, false }, d.Clips.Select(c => Cutscenes.Actor(d, c).Face));
        Assert.All(d.Clips, c => Assert.Equal(CutsceneActorKind.Creature, Cutscenes.Actor(d, c).Kind));
    }

    /// <summary>An animal is put together on its own bones, not on those of a person.</summary>
    [SkippableFact]
    public void ARealAnimal_StandsOnItsOwnBones()
    {
        TestEnv.RequireGame();
        var index = IndexStore.FindDir(TestEnv.DumpsDir, "packs.json");
        Skip.If(index == null, "archive index not built");
        var loader = NativePedLoader.TryCreate(TestEnv.GameDir, index, TestEnv.OpenArchive("packs.rpf"), out var why);
        Skip.If(loader == null, why);
        var look = loader!.LoadLook("crm_dog_malinoisbelgian_m_00");
        var r = loader.Assemble(look.Model, look.Fit, loader.Components(look.Outfits[0], 0, false));
        Assert.StartsWith("crm_dog_malinoisbelgian_m_00", r.MasterSkeleton);
        Assert.InRange(r.MasterBones, 100, 300);
        Assert.NotEmpty(r.Drawable.Geometries);
    }

    /// <summary>On a real head: its own shapes are found, the closed eyelids meet, the mouth opens between the lips, and it all goes back.</summary>
    [SkippableFact]
    public void ARealHead_ClosesItsEyes_AndOpensItsMouth()
    {
        TestEnv.RequireGame();
        var index = IndexStore.FindDir(TestEnv.DumpsDir, "packs.json");
        Skip.If(index == null, "archive index not built");
        var loader = NativePedLoader.TryCreate(TestEnv.GameDir, index, TestEnv.OpenArchive("packs.rpf"), out var why);
        Skip.If(loader == null, why);
        var look = loader!.LoadLook("cs_nate");
        var parts = loader.Components(look.Outfits[0], 0, false).Where(c => c.Part.Slot is "head" or "eyes" or "teeth").ToList();
        var model = NativePedPreview.Build(loader.Assemble(look.Model, look.Fit, parts), null, null).Pack.Piece;
        Piece piece = FaceMesh.Own(model), other = FaceMesh.Own(model); // two people of a scene who wear one model
        var face = FaceMesh.Find(piece, FacePoints.Default);
        Assert.NotNull(face);
        var library = FaceLibrary.Open(Path.Combine(TestEnv.GameDir, "packs.rpf"), Path.Combine(index!, "packs.json"));
        var rig = library.RigOf(look.Resource, face.Vertices, face.RestPositions);
        Assert.NotNull(rig);
        Assert.InRange(rig.LidGap, 0f, 0.0005f);

        var meshes = piece.AllModels.SelectMany(m => m.Meshes).Distinct().ToList();
        var before = meshes.Select(m => m.VertexData.ToArray()).ToList();
        var x = new float[rig.Layout.InputCount];
        Assert.True(rig.Evaluate(x).All(p => p.Length() < 1e-5f));
        x[rig.Layout.Inputs[(0xffa72c3e, FaceLayout.ControlKind)][1]] = -0.6f; // face_jaw
        var open = rig.Evaluate(x);
        var chinDrop = open.Min(p => p.Z);
        Assert.InRange(chinDrop, -0.03f, -0.01f);
        // lips that touch in the rest pose part: some vertices of one place go down, others stay
        var together = face.RestPositions.Select((p, i) => (p, i)).GroupBy(t => t.p).Where(g => g.Count() > 1);
        Assert.Contains(together, g => g.Max(t => Z(t.i)) - g.Min(t => Z(t.i)) > 0.01f);
        float Z(int v) => face.Vertices.Point[v] < 0 ? 0f : open[face.Vertices.Point[v]].Z;

        face.Apply(open, FacePose.Gaze(0.5f, 0f), FacePose.Gaze(0.5f, 0f));
        Assert.All(meshes, m => Assert.True(m.UpdateThisFrame, m.Name));
        Assert.All(meshes.Zip(before), t => Assert.False(t.First.VertexData.AsSpan().SequenceEqual(t.Second), t.First.Name));
        foreach (var untouched in new[] { model, other })
            Assert.All(untouched.AllModels.SelectMany(m => m.Meshes).Distinct().Zip(before), t => Assert.True(t.First.VertexData.AsSpan().SequenceEqual(t.Second), t.First.Name));
        face.Apply(null, Quaternion.Identity, Quaternion.Identity);
        foreach (var (m, was) in meshes.Zip(before))
            for (int v = 0; v < m.VertexCount; v++)
                for (int c = 0; c < 3; c++)
                    Assert.Equal(BitConverter.ToSingle(was, v * m.VertexStride + 4 * c), BitConverter.ToSingle(m.VertexData, v * m.VertexStride + 4 * c), 5);
    }
}
