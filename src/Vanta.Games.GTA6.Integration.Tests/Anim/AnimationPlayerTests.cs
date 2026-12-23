using System;
using System.Buffers.Binary;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Anim;
using Vanta.Games.GTA6.Integration.Names;
using Xunit;
using Animation = Vanta.Games.GTA6.Integration.Anim.Animation;

namespace Vanta.Games.GTA6.Integration.Tests.Anim;

/// <summary>Animation player, bone overlay, preview skinning and animated GLB on synthetic data (no game files).</summary>
[Trait("Category", "Anim")]
public class AnimationPlayerTests
{
    static readonly float Half = MathF.Sqrt(0.5f);

    /// <summary>root at the origin, child one unit up (+Y) under it; rest = bind.</summary>
    static Gta6DecodedSkeleton TwoBones()
    {
        var s = new Gta6DecodedSkeleton { Name = "test_skel" };
        s.Bones.Add(new Gta6DecodedBone { Index = 0, Name = "root", Hash32 = NameHash.Joaat("root"), ParentIndex = -1 });
        s.Bones.Add(new Gta6DecodedBone
        {
            Index = 1, Name = "child", Hash32 = NameHash.Joaat("child"), ParentIndex = 0,
            Position = new Vector3(0, 1, 0), BindPoseInv = Matrix4x4.CreateTranslation(0, -1, 0),
        });
        foreach (var b in s.Bones) s.HashToIndex[b.Hash32] = b.Index;
        return s;
    }

    /// <summary>One clip, 1 s, two frames: the child turns 90 degrees about Z; an extra track on a bone the skeleton lacks.</summary>
    static (ClipDictionary Dict, Clip Clip) TurnClip()
    {
        var rot = new AnimTrack { Bone = NameHash.Joaat("child"), Kind = TrackKind.Rotation, Value = TrackValueType.Quaternion };
        rot.Frames.Add(new[] { 0f, 0f, 0f, 1f });
        rot.Frames.Add(new[] { 0f, 0f, Half, Half });
        var missing = new AnimTrack { Bone = NameHash.Joaat("not_in_skeleton"), Kind = TrackKind.Rotation, Value = TrackValueType.Quaternion };
        missing.Frames.Add(new[] { 0f, 0f, 0f, 1f });
        missing.Frames.Add(new[] { 0f, 0f, 0f, 1f });
        var a = new Animation { Hash = 1, Name = "a", Frames = 2, Duration = 1f, Tracks = { rot, missing } };
        var c = new Clip { Hash = NameHash.Joaat("turn"), Kind = 1, Name = "pack:/turn.clip", Duration = 1f,
            Bindings = { new Binding { Animation = 0, Start = 0, End = 1, Rate = 1 } } };
        return (new ClipDictionary { Name = "test_dict", Clips = { c }, Animations = { a } }, c);
    }

    // ---- playback clock ----

    [Theory]
    [InlineData(0.9, 0.2, 1f, true, 0.1, true)]    // wraps
    [InlineData(0.9, 0.2, 1f, false, 1.0, false)]  // stops at the end
    [InlineData(0.1, 0.2, -1f, false, 0.0, false)] // backwards stops at 0
    [InlineData(0.1, 0.2, -1f, true, 0.9, true)]   // backwards wraps
    [InlineData(0.2, 0.1, 2f, true, 0.4, true)]    // speed
    [InlineData(0.5, 0.3, 1f, true, 0.5, false)]   // paused: time does not move
    public void Clock_AdvancesWithSpeedAndLoop(double time, double elapsed, float speed, bool loop, double expected, bool playing)
    {
        bool startPlaying = !(time == 0.5 && elapsed == 0.3);
        var (t, p) = ClipPlaybackClock.Advance(time, elapsed, speed, loop, 1f, startPlaying);
        Assert.Equal(expected, t, 5);
        Assert.Equal(playing, p);
    }

    [Fact]
    public void Clock_SampleTimesEndExactlyAtDuration()
    {
        Assert.Equal(31, ClipPlaybackClock.SampleTimes(1f, 30f).Length);
        var t = ClipPlaybackClock.SampleTimes(1.01f, 30f);
        Assert.Equal(32, t.Length);
        Assert.Equal(1.01f, t[^1]);
        Assert.True(t.Zip(t.Skip(1)).All(x => x.Second > x.First));
    }

    // ---- sampler on a skeleton ----

    [Fact]
    public void Player_PosesChildAndKeepsUnanimatedBonesAtRest()
    {
        var skel = TwoBones();
        var (d, c) = TurnClip();
        var p = NativeClipPlayback.CreatePlayer(d, c, skel);
        Assert.Equal(2, p.ClipBones);
        Assert.Equal(1, p.MatchedBones);

        var rest = p.Evaluate(0);
        Assert.True(Matrix4x4.Identity.Equals(Round(rest.Skin[1])), "skin matrix is identity at the bind pose");

        var mid = p.Evaluate(0.5f);
        // child's local +Y (towards a child tip) turns 45 degrees about Z: the tip of a unit spike goes to (-s, 1 + s)
        var tip = Vector3.Transform(new Vector3(0, 1, 0), mid.World[1]);
        Assert.Equal(-Half, tip.X, 4);
        Assert.Equal(1 + Half, tip.Y, 4);
        Assert.Equal(Matrix4x4.Identity, Round(mid.World[0])); // root has no track

        var end = p.Evaluate(5f); // clamped to the end
        var tipEnd = Vector3.Transform(new Vector3(0, 1, 0), end.World[1]);
        Assert.Equal(-1f, tipEnd.X, 4);
        Assert.Equal(1f, tipEnd.Y, 4);
    }

    [Fact]
    public void Match_ReportsBonesTheSkeletonLacks()
    {
        var (d, c) = TurnClip();
        var m = NativeClipPlayback.Match(d, c, TwoBones());
        Assert.Equal(2, m.ClipBones);
        Assert.Equal(1, m.MatchedBones);
        Assert.Equal(2, m.SkeletonBones);
        Assert.Contains("not in this skeleton", m.Note);

        var none = new Gta6DecodedSkeleton { Name = "other" };
        none.Bones.Add(new Gta6DecodedBone { Index = 0, Name = "x", Hash32 = 5, ParentIndex = -1 });
        none.HashToIndex[5] = 0;
        Assert.Throws<InvalidDataException>(() => NativeClipPlayback.CreatePlayer(d, c, none));
    }

    [Fact]
    public void Summary_CountsBonesTracksAndCompleteness()
    {
        var (d, c) = TurnClip();
        var s = NativeClipPlayback.Summarize(d, 0);
        Assert.Equal("turn", s.Name);
        Assert.Equal(2, s.Bones);
        Assert.Equal(2, s.Tracks);
        Assert.True(s.Complete);
        c.Pending.Add(new PendingWindow { Animation = 9, Start = 0, End = 1, Rate = 1 });
        Assert.False(NativeClipPlayback.Summarize(d, 0).Complete);
    }

    [Fact]
    public void Preview_OnEnginePiece_UsesBoneNamesAndHonoursSpeedLoop()
    {
        var drawable = SkinnedTriangleDrawable();
        var piece = Gta6DrawableDecoder.BuildPiece(drawable);
        NativeSkinPreview.Apply(drawable, piece);
        var (d, c) = TurnClip();
        var skel = NativeClipPlayback.SkeletonFromPiece(piece);
        Assert.Equal(NameHash.Joaat("child"), skel.Bones[1].Hash32);
        var info = NativeClipPlayback.CreatePreview(d, c, piece);
        Assert.Equal("turn", info.Name);
        var entity = new Entity(piece);
        var anim = (ClipPlayerAnimator)info.CreateAnimator(entity);
        anim.Loop = false;
        anim.Speed = 2f;
        anim.Playing = true;
        anim.Update(0.4f);
        Assert.Equal(0.8, anim.CurrentTime, 5);
        anim.Update(0.4f);
        Assert.Equal(1.0, anim.CurrentTime, 5);
        Assert.False(anim.Playing);
        var tip = Vector3.Transform(new Vector3(0, 1, 0), entity.Skeleton.Bones[1].AnimTransform);
        Assert.Equal(-1f, tip.X, 4);
    }

    // ---- bone overlay ----

    [Fact]
    public void Overlay_SpikePointsAtChildAndFacesOutwards()
    {
        var markers = BoneOverlay.Markers(TwoBones());
        Assert.Equal(2, markers.Count);
        var (pos, nrm, idx) = markers[0];
        Assert.Equal(24, pos.Length);
        Assert.Contains(pos, v => Vector3.Distance(v, new Vector3(0, 1, 0)) < 1e-6f); // tip at the child
        var centre = new Vector3(0, 0.2f, 0);
        for (int t = 0; t < idx.Length; t += 3)
        {
            var c = (pos[idx[t]] + pos[idx[t + 1]] + pos[idx[t + 2]]) / 3f;
            Assert.True(Vector3.Dot(nrm[idx[t]], c - centre) > 0, "face normal points outwards");
            var geo = Vector3.Cross(pos[idx[t + 1]] - pos[idx[t]], pos[idx[t + 2]] - pos[idx[t]]);
            Assert.True(Vector3.Dot(geo, nrm[idx[t]]) > 0, "winding agrees with the normal");
        }
    }

    [Fact]
    public void Overlay_PieceBindsEachMarkerToItsBone()
    {
        var piece = BoneOverlay.Build(TwoBones());
        Assert.NotNull(piece);
        var meshes = piece.AllModels.SelectMany(m => m.Meshes).ToList();
        Assert.Equal(2, meshes.Count);
        Assert.All(meshes, m => Assert.Equal(int.Parse(m.Name[4..]), m.BoneIndex));
    }

    // ---- skinned preview of a native drawable ----

    static Gta6DecodedDrawable SkinnedTriangleDrawable(bool eight = false)
    {
        var d = new Gta6DecodedDrawable { Name = "test_drawable", Skeleton = TwoBones() };
        d.Geometries.Add(new Gta6DecodedGeometry
        {
            Name = "skinned", LodIndex = 0, GeomIndex = 0, ShaderIndex = 0, RenderBucket = 1,
            Positions = new[] { new Vector3(0, 0, 0), new Vector3(1, 1, 0), new Vector3(0, 1, 1) },
            Normals = new[] { Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ },
            Uv0 = new Vector2[3], Colors0 = new[] { 0xffffffffu, 0xffffffffu, 0xffffffffu },
            Indices = new ushort[] { 0, 1, 2 }, HasSkinning = true,
            Joints0 = new ushort[] { 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0 },
            Weights0 = eight ? new byte[] { 255, 0, 0, 0, 255, 0, 0, 0, 100, 80, 0, 0 } : new byte[] { 255, 0, 0, 0, 255, 0, 0, 0, 128, 127, 0, 0 },
            Joints1 = eight ? new ushort[12] : null, Weights1 = eight ? new byte[] { 0, 0, 0, 0, 0, 0, 0, 0, 75, 0, 0, 0 } : null,
        });
        return d;
    }

    [Fact]
    public void SkinPreview_RewritesWeightedMeshToProvenLayout()
    {
        var d = SkinnedTriangleDrawable();
        var piece = Gta6DrawableDecoder.BuildPiece(d);
        Assert.NotNull(piece);
        var r = NativeSkinPreview.Apply(d, piece);
        Assert.True(r.SkinnedMeshes == 1, string.Join("; ", r.Notes));
        var mesh = piece.AllModels.SelectMany(m => m.Meshes).Single();
        Assert.True(mesh.IsSkin);
        Assert.Equal("PWWIINCTX", mesh.VertexLayout.SemanticsString);
        Assert.Equal(96, mesh.VertexStride);
        Assert.Equal(new[] { 0, 1 }, mesh.Rig.BoneIndexes);
        // vertex 2: weights 128/255 and 127/255, normalised, palette slots 0 and 1
        int o = 2 * 96;
        float w0 = BitConverter.ToSingle(mesh.VertexData, o + 16), w1 = BitConverter.ToSingle(mesh.VertexData, o + 20);
        Assert.Equal(1f, w0 + w1, 5);
        Assert.Equal(128f / 255f, w0, 4);
        Assert.Equal(0, mesh.VertexData[o + 48]);
        Assert.Equal(1, mesh.VertexData[o + 49]);
        Assert.Equal(new Vector3(0, 1, 1), new Vector3(BitConverter.ToSingle(mesh.VertexData, o), BitConverter.ToSingle(mesh.VertexData, o + 4), BitConverter.ToSingle(mesh.VertexData, o + 8)));
        // the player accepts the rebuilt piece with its own decoded skeleton
        var (dict, clip) = TurnClip();
        var info = NativeClipPlayback.CreatePreview(dict, clip, piece, d.Skeleton);
        Assert.NotNull(info.CreateAnimator(new Entity(piece)));
    }

    [Fact]
    public void SkinPreview_CountsAllEightInfluences()
    {
        Assert.Equal(Vanta.Core.Utilities.JenkHash.GenHash("MeshSkinMode"), NativeSkinPreview.MeshSkinMode);
        // vertex 2: 100 + 80 in the first set, 75 in the second
        var d = SkinnedTriangleDrawable(eight: true);
        var piece = Gta6DrawableDecoder.BuildPiece(d);
        Assert.Equal(1, NativeSkinPreview.Apply(d, piece).SkinnedMeshes);
        var mesh = piece.AllModels.SelectMany(m => m.Meshes).Single();
        Assert.Equal(75f / 255f, BitConverter.ToSingle(mesh.VertexData, 2 * 96 + 32), 4);
        // without this the shader adds up only the first four and the vertex shrinks towards the origin
        Assert.Equal(2u, mesh.ShaderInputs.GetUInt32(NativeSkinPreview.MeshSkinMode));
    }

    [Fact]
    public void SkinPreview_UnweightedMeshIsExplicitlyStatic()
    {
        var d = SkinnedTriangleDrawable();
        var g = d.Geometries[0];
        d.Geometries[0] = new Gta6DecodedGeometry
        {
            Name = "rigid", LodIndex = 0, GeomIndex = 0, ShaderIndex = 0, RenderBucket = 1,
            Positions = g.Positions, Normals = g.Normals, Uv0 = g.Uv0, Colors0 = g.Colors0, Indices = g.Indices,
        };
        var piece = Gta6DrawableDecoder.BuildPiece(d);
        var r = NativeSkinPreview.Apply(d, piece);
        Assert.Equal(0, r.SkinnedMeshes);
        Assert.Equal(1, r.StaticMeshes);
        var mesh = piece.AllModels.SelectMany(m => m.Meshes).Single();
        Assert.False(mesh.IsSkin);
        Assert.Equal(MeshRigMode.MeshRig, mesh.RigMode);
        Assert.Null(mesh.Rig);
    }

    // ---- animated GLB ----

    static JsonElement ReadGlbJson(string path, out byte[] bin)
    {
        var b = File.ReadAllBytes(path);
        Assert.Equal(0x46546C67u, BinaryPrimitives.ReadUInt32LittleEndian(b));
        int jl = BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(12));
        var json = JsonDocument.Parse(Encoding.UTF8.GetString(b, 20, jl)).RootElement.Clone();
        int bl = BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(20 + jl));
        bin = b.AsSpan(28 + jl, bl).ToArray();
        return json;
    }

    static float[] ReadFloats(JsonElement doc, byte[] bin, int accessor)
    {
        var acc = doc.GetProperty("accessors")[accessor];
        var bv = doc.GetProperty("bufferViews")[acc.GetProperty("bufferView").GetInt32()];
        int off = bv.TryGetProperty("byteOffset", out var o) ? o.GetInt32() : 0;
        int comps = acc.GetProperty("type").GetString() switch { "SCALAR" => 1, "VEC3" => 3, "VEC4" => 4, _ => 16 };
        int n = acc.GetProperty("count").GetInt32() * comps;
        return Enumerable.Range(0, n).Select(i => BinaryPrimitives.ReadSingleLittleEndian(bin.AsSpan(off + i * 4))).ToArray();
    }

    [Fact]
    public void Glb_WritesLinearRotationChannelOnlyForTheAnimatedJoint()
    {
        var d = SkinnedTriangleDrawable();
        var (dict, clip) = TurnClip();
        var anim = NativeClipPlayback.Sample(dict, clip, d.Skeleton, 30f);
        Assert.Equal(31, anim.Times.Length);
        string dir = Path.Combine(Path.GetTempPath(), "vanta-anim-glb-" + Guid.NewGuid().ToString("N"));
        try
        {
            string glb = Path.Combine(dir, "t.glb");
            var stats = Gta6GltfConverter.ExportGlb(d, glb, new Gta6GltfConverter.GlbExportOptions { Animation = anim });
            Assert.Equal(1, stats.AnimationChannels);
            var doc = ReadGlbJson(glb, out var bin);
            var nodes = doc.GetProperty("nodes");
            Assert.False(nodes[1].TryGetProperty("matrix", out _));
            Assert.True(nodes[1].TryGetProperty("rotation", out _));
            var a = doc.GetProperty("animations")[0];
            Assert.Equal("turn", a.GetProperty("name").GetString());
            var ch = a.GetProperty("channels")[0];
            Assert.Equal(1, ch.GetProperty("target").GetProperty("node").GetInt32());
            Assert.Equal("rotation", ch.GetProperty("target").GetProperty("path").GetString());
            var sm = a.GetProperty("samplers")[ch.GetProperty("sampler").GetInt32()];
            Assert.Equal("LINEAR", sm.GetProperty("interpolation").GetString());
            var times = ReadFloats(doc, bin, sm.GetProperty("input").GetInt32());
            Assert.Equal(31, times.Length);
            Assert.Equal(1f, times[^1], 5);
            var inAcc = doc.GetProperty("accessors")[sm.GetProperty("input").GetInt32()];
            Assert.Equal(1f, inAcc.GetProperty("max")[0].GetSingle(), 5);
            var q = ReadFloats(doc, bin, sm.GetProperty("output").GetInt32());
            // last key: 90 degrees about RAGE Z (up) = about glTF Y (up): (0, s, 0, s) up to sign
            var last = new Quaternion(q[^4], q[^3], q[^2], q[^1]);
            Assert.Equal(1f, MathF.Abs(Quaternion.Dot(last, new Quaternion(0, Half, 0, Half))), 4);
            // keys stay in one hemisphere
            for (int k = 1; k < q.Length / 4; k++)
                Assert.True(q[k * 4] * q[k * 4 - 4] + q[k * 4 + 1] * q[k * 4 - 3] + q[k * 4 + 2] * q[k * 4 - 2] + q[k * 4 + 3] * q[k * 4 - 1] >= 0);
            Assert.Equal(1, doc.GetProperty("skins").GetArrayLength());
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public void Glb_WithoutAnimationKeepsMatrixJoints()
    {
        var d = SkinnedTriangleDrawable();
        string dir = Path.Combine(Path.GetTempPath(), "vanta-anim-glb-" + Guid.NewGuid().ToString("N"));
        try
        {
            string glb = Path.Combine(dir, "t.glb");
            var stats = Gta6GltfConverter.ExportGlb(d, glb, new Gta6GltfConverter.GlbExportOptions());
            Assert.Equal(0, stats.AnimationChannels);
            var doc = ReadGlbJson(glb, out _);
            Assert.True(doc.GetProperty("nodes")[1].TryGetProperty("matrix", out _));
            Assert.False(doc.TryGetProperty("animations", out _));
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public void Glb_RigidModelKeepsSkeletonWhenAnimated()
    {
        var d = SkinnedTriangleDrawable();
        var g = d.Geometries[0];
        d.Geometries[0] = new Gta6DecodedGeometry
        {
            Name = "rigid", LodIndex = 0, GeomIndex = 0, ShaderIndex = 0, RenderBucket = 1,
            Positions = g.Positions, Normals = g.Normals, Uv0 = g.Uv0, Colors0 = g.Colors0, Indices = g.Indices,
        };
        var (dict, clip) = TurnClip();
        string dir = Path.Combine(Path.GetTempPath(), "vanta-anim-glb-" + Guid.NewGuid().ToString("N"));
        try
        {
            string glb = Path.Combine(dir, "t.glb");
            var stats = Gta6GltfConverter.ExportGlb(d, glb, new Gta6GltfConverter.GlbExportOptions { Animation = NativeClipPlayback.Sample(dict, clip, d.Skeleton) });
            Assert.Equal(2, stats.Joints);
            Assert.Equal(1, stats.AnimationChannels);
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    static Matrix4x4 Round(Matrix4x4 m)
    {
        static float R(float v) => MathF.Abs(v) < 1e-5f ? 0f : MathF.Round(v, 5);
        return new Matrix4x4(R(m.M11), R(m.M12), R(m.M13), R(m.M14), R(m.M21), R(m.M22), R(m.M23), R(m.M24),
            R(m.M31), R(m.M32), R(m.M33), R(m.M34), R(m.M41), R(m.M42), R(m.M43), R(m.M44));
    }
}
