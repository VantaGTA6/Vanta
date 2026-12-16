using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Anim;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.RPF9;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Anim;

public class LocalPreviewIntegrationTests
{
    private const string Prop = """
        {"Version":1,"Name":"qa-articulated-triangle",
         "Bones":[{"Name":"base","Parent":-1,"Offset":[0,0,0]},
                  {"Name":"arm","Parent":0,"Offset":[0,0,1]}],
         "Meshes":[{"Name":"triangle","Bone":1,"Positions":[[0,0,1],[1,0,1],[0,1,1]],
                   "Normals":[[0,0,1],[0,0,1],[0,0,1]],"Uv":[[0,0],[1,0],[0,1]],
                   "Indices":[0,1,2],"Width":1,"Height":1,"Pixels":[4294967295]}]}
        """;

    private static Rpf9FileManager.PreviewClipDocument ClipFor(string name, string trackBone = "arm") => new()
    {
        Version = 1, Model = name,
        Dictionary = new ClipDictionary
        {
            Clips = { new Clip { Name = "qa-slide", Kind = 1, Duration = 2,
                Bindings = { new Binding { Animation = 0, End = 2, Rate = 1 } } } },
            Animations = { new Vanta.Games.GTA6.Integration.Anim.Animation { Frames = 2, Duration = 2, Tracks =
            {
                new AnimTrack { Bone = NameHash.Joaat(trackBone), Kind = TrackKind.Translation,
                    Value = TrackValueType.Vector3, Frames = { new float[] {0,0,1,0}, new float[] {0,0,3,0} } }
            } } }
        }
    };

    [Fact]
    public void ExplicitPropClip_PlayPauseRestartAndIndependentEntities()
    {
        using var directory = new TempDirectory();
        var path = Path.Combine(directory.Path, "triangle.vanta-prop.json");
        var clipPath = Path.Combine(directory.Path, "slide.vanta-clip.json");
        File.WriteAllText(path, Prop);
        var (pack, manager) = ((ILocalPropPreviewProvider)new GTA6Game()).ReadLocalProp(path);
        var piece = pack.Piece;
        File.WriteAllText(clipPath, JsonSerializer.Serialize(ClipFor(piece.Name), new JsonSerializerOptions { IncludeFields = true }));
        var info = ((IPreviewClipSetProvider)manager).ReadPreviewClipInfo(piece, clipPath);
        Assert.Equal(2f, info.Duration);
        var a = new Entity(piece);
        var b = new Entity(piece);
        var animator = info.CreateAnimator(a);
        var independent = info.CreateAnimator(b);
        Assert.NotSame(a.Skeleton, b.Skeleton);
        Assert.False(animator.Playing);
        Assert.Equal(1f, a.Skeleton.Bones[1].AnimTransform.M43, 4);
        animator.Playing = true;
        animator.Update(1);
        Assert.Equal(2f, a.Skeleton.Bones[1].AnimTransform.M43, 4);
        Assert.Equal(1f, b.Skeleton.Bones[1].AnimTransform.M43, 4);
        animator.Playing = false;
        animator.Update(1);
        Assert.Equal(2f, a.Skeleton.Bones[1].AnimTransform.M43, 4);
        animator.CurrentTime = 0;
        animator.Update(0);
        Assert.Equal(1f, a.Skeleton.Bones[1].AnimTransform.M43, 4);
        animator.Playing = true;
        animator.Update(2.5f);
        Assert.Equal(1.5f, a.Skeleton.Bones[1].AnimTransform.M43, 4);
        Assert.Equal(0, independent.CurrentTime);
    }

    [Theory]
    [InlineData("other-model", "arm")]
    [InlineData(null, "unknown-bone")]
    public void ExplicitPropClip_RejectsIncompatibleModelOrTrack(string otherModel, string trackBone)
    {
        using var directory = new TempDirectory();
        var path = Path.Combine(directory.Path, "triangle.vanta-prop.json");
        var clipPath = Path.Combine(directory.Path, "slide.vanta-clip.json");
        File.WriteAllText(path, Prop);
        var (pack, manager) = ((ILocalPropPreviewProvider)new GTA6Game()).ReadLocalProp(path);
        File.WriteAllText(clipPath, JsonSerializer.Serialize(ClipFor(otherModel ?? pack.Piece.Name, trackBone),
            new JsonSerializerOptions { IncludeFields = true }));
        Assert.Throws<InvalidDataException>(() => ((IPreviewClipSetProvider)manager).ReadPreviewClipInfo(pack.Piece, clipPath));
    }

    private const string Wardrobe = """
            {"Version":3,"Name":"qa-actor",
             "Parts":[{"Bone":"base","Parent":-1,"Offset":[0,0,0],"Center":[0,0,0],"Size":[1,1,1],"Color":4294967295},
                      {"Bone":"arm","Parent":0,"Offset":[0,0,1],"Center":[0,0,0],"Size":[1,1,1],"Color":4294967295}],
             "Skin":{"Bones":["base","arm"],"Positions":[[0,0,0],[1,0,0],[0,0,1]],
                     "Normals":[[0,1,0],[0,1,0],[0,1,0]],"ChildWeights":[0,0.5,1],"Indices":[0,1,2],"Color":4294967295},
             "Sleeves":[{"Name":"blue","Surface":{"Bones":["base","arm"],"Positions":[[0,-0.1,0],[1,-0.1,0],[0,-0.1,1]],
                     "Normals":[[0,1,0],[0,1,0],[0,1,0]],"ChildWeights":[0,0.5,1],"Indices":[0,1,2],"Color":4278190335}},
                        {"Name":"red","Surface":{"Bones":["base","arm"],"Positions":[[0,-0.2,0],[1,-0.2,0],[0,-0.2,1]],
                     "Normals":[[0,1,0],[0,1,0],[0,1,0]],"ChildWeights":[0,0.5,1],"Indices":[0,1,2],"Color":4294901760}}]}
            """;

    [Fact]
    public void LocalWardrobe_UsesIndependentPacksAndWeightedSurface()
    {
        using var directory = new TempDirectory();
        var path = Path.Combine(directory.Path, "actor.vanta-ped.json");
        File.WriteAllText(path, Wardrobe);
        var (pack, _, variants) = ((ILocalPedWardrobeProvider)new GTA6Game()).ReadLocalPedWardrobe(path);
        Assert.Equal(new[] {"blue", "red"}, variants.Select(v => v.Name));
        var body = Assert.Single(pack.Piece.AllModels.SelectMany(m => m.Meshes));
        Assert.True(body.IsSkin);
        foreach (var variant in variants)
        {
            Assert.NotSame(pack.Piece, variant.Pack.Piece);
            var meshes = variant.Pack.Piece.AllModels.SelectMany(m => m.Meshes).ToArray();
            Assert.Equal(2, meshes.Length);
            Assert.All(meshes, m => Assert.True(m.IsSkin));
        }
        Assert.NotSame(variants[0].Pack.Piece.Skeleton, variants[1].Pack.Piece.Skeleton);
        Assert.Single(pack.Piece.AllModels.SelectMany(m => m.Meshes));
    }

    [Fact]
    public void LocalEmitter_SeededPlaybackIsRepeatableAndMarkersExpire()
    {
        using var directory = new TempDirectory();
        var path = Path.Combine(directory.Path, "burst.vanta-particle.json");
        File.WriteAllText(path, """
            {"Version":1,"Name":"qa-burst","Count":3,"Rate":4,"Lifetime":1,
             "Radius":0.03,"Speed":1,"Spread":0.4,"Gravity":-0.2,"Seed":42,"Color":4294967295}
            """);
        var (pack, _, factory) = ((ILocalParticlePreviewProvider)new GTA6Game()).ReadLocalParticle(path);
        var first = new Entity(pack.Piece);
        var second = new Entity(pack.Piece);
        var a = factory(first);
        var b = factory(second);
        Assert.Equal(4, first.Skeleton.Bones.Length);
        Assert.Equal(0, first.Skeleton.Bones[1].AnimTransform.M11);
        a.Playing = b.Playing = true;
        a.Update(0.5f); b.Update(0.5f);
        Assert.True(first.Skeleton.Bones[1].AnimTransform.M43 > 0);
        Assert.Equal(first.Skeleton.Bones[1].AnimTransform, second.Skeleton.Bones[1].AnimTransform);
        Assert.Equal(0, first.Skeleton.Bones[3].AnimTransform.M11);
        a.Update(2);
        Assert.False(a.Playing);
        Assert.All(first.Skeleton.Bones.Skip(1), bone => Assert.Equal(0, bone.AnimTransform.M11));
        a.CurrentTime = 0; a.Update(0); a.Playing = true; a.Update(0.5f);
        Assert.Equal(first.Skeleton.Bones[1].AnimTransform, second.Skeleton.Bones[1].AnimTransform);
    }
    [Fact]
    public void LocalCloth_ToggleAndReplayPreservePins()
    {
        using var directory = new TempDirectory();
        var path = Path.Combine(directory.Path, "actor.vanta-ped.json");
        var clipPath = Path.Combine(directory.Path, "slide.vanta-clip.json");
        var json = Wardrobe.Replace("\"Version\":3", "\"Version\":4,\"Cloth\":{\"Anchor\":\"arm\",\"TopCenter\":[0,0,1],\"Width\":0.2,\"Length\":0.4,\"Color\":4294967295}");
        File.WriteAllText(path, json);
        var (pack, manager) = ((ILocalPedPreviewProvider)new GTA6Game()).ReadLocalPed(path);
        var clip = ClipFor(pack.Piece.Name);
        clip.Dictionary.Animations[0].Tracks[0].Frames[1] = new float[] { 2, 0, 1, 0 };
        File.WriteAllText(clipPath, JsonSerializer.Serialize(clip, new JsonSerializerOptions { IncludeFields = true }));
        var entity = new Entity(pack.Piece);
        var animator = ((IPreviewClipProvider)manager).ReadPreviewClip(pack.Piece, clipPath)(entity);
        var cloth = Assert.IsAssignableFrom<ILocalClothAnimator>(animator);
        Assert.True(cloth.HasLocalCloth);
        Assert.False(cloth.ClothEnabled);
        var bones = entity.Skeleton.Bones;
        var pin = bones.Single(b => b.Name == "__local_cloth_1");
        var free = bones.Single(b => b.Name == "__local_cloth_14");
        animator.CurrentTime = 0.5;
        animator.Update(0);
        var expectedPin = pin.AnimTransform;
        var rigid = free.AnimTransform;
        cloth.SetLocalClothEnabled(true);
        Assert.True(cloth.ClothEnabled);
        Assert.Equal(expectedPin, pin.AnimTransform);
        Assert.True(Vector3.Distance(rigid.Translation, free.AnimTransform.Translation) > 0.001f);
        var simulated = free.AnimTransform;
        animator.CurrentTime = 0; animator.Update(0);
        animator.CurrentTime = 0.5; animator.Update(0);
        Assert.Equal(simulated, free.AnimTransform);
        cloth.SetLocalClothEnabled(false);
        Assert.Equal(rigid, free.AnimTransform);
    }
    [Fact]
    public void LocalClip_NormalizesQuaternionKeysBeforeInterpolation()
    {
        using var directory = new TempDirectory();
        var path = Path.Combine(directory.Path, "triangle.vanta-prop.json");
        var clipPath = Path.Combine(directory.Path, "rotate.vanta-clip.json");
        File.WriteAllText(path, Prop);
        var (pack, manager) = ((ILocalPropPreviewProvider)new GTA6Game()).ReadLocalProp(path);
        var clip = ClipFor(pack.Piece.Name);
        var track = clip.Dictionary.Animations[0].Tracks[0];
        track.Kind=TrackKind.Rotation;
        track.Value=TrackValueType.Quaternion;
        track.Frames[0]=new float[] { 0,0,0,1 };
        track.Frames[1]=new float[] { 0,0,float.MaxValue,float.MaxValue };
        File.WriteAllText(clipPath,JsonSerializer.Serialize(clip,new JsonSerializerOptions{IncludeFields=true}));
        var entity=new Entity(pack.Piece);
        var animator=((IPreviewClipProvider)manager).ReadPreviewClip(pack.Piece,clipPath)(entity);
        animator.CurrentTime=1;
        animator.Update(0);
        float diagonal=MathF.Sqrt(.5f);
        var transformed=Vector3.TransformNormal(Vector3.UnitX,entity.Skeleton.Bones[1].AnimTransform);
        Assert.Equal(diagonal,transformed.X,4);
        Assert.Equal(diagonal,transformed.Y,4);
        Assert.Equal(0,transformed.Z,4);
    }

    [Fact]
    public void LocalClip_RejectsPathologicalTranslationInsteadOfPublishingNonFinitePose()
    {
        using var directory = new TempDirectory();
        var path = Path.Combine(directory.Path, "triangle.vanta-prop.json");
        var clipPath = Path.Combine(directory.Path, "translate.vanta-clip.json");
        File.WriteAllText(path, Prop);
        var (pack, manager)=((ILocalPropPreviewProvider)new GTA6Game()).ReadLocalProp(path);
        var clip=ClipFor(pack.Piece.Name);
        var track=clip.Dictionary.Animations[0].Tracks[0];
        track.Frames[0]=new float[] {-float.MaxValue,0,0,0};
        track.Frames[1]=new float[] {float.MaxValue,0,0,0};
        File.WriteAllText(clipPath,JsonSerializer.Serialize(clip,new JsonSerializerOptions{IncludeFields=true}));
        Assert.Throws<InvalidDataException>(()=>((IPreviewClipProvider)manager).ReadPreviewClip(pack.Piece,clipPath));
    }

    [Fact]
    public void LocalClip_IgnoresInvalidElapsedAndRecoversInvalidSeek()
    {
        using var directory = new TempDirectory();
        var path = Path.Combine(directory.Path, "triangle.vanta-prop.json");
        var clipPath = Path.Combine(directory.Path, "slide.vanta-clip.json");
        File.WriteAllText(path, Prop);
        var (pack, manager)=((ILocalPropPreviewProvider)new GTA6Game()).ReadLocalProp(path);
        File.WriteAllText(clipPath,JsonSerializer.Serialize(ClipFor(pack.Piece.Name),new JsonSerializerOptions{IncludeFields=true}));
        var entity=new Entity(pack.Piece);
        var animator=((IPreviewClipProvider)manager).ReadPreviewClip(pack.Piece,clipPath)(entity);
        animator.Playing=true;
        animator.Update(1);
        Assert.Equal(1,animator.CurrentTime);
        animator.Update(float.NaN);
        Assert.Equal(1,animator.CurrentTime);
        animator.Update(float.PositiveInfinity);
        Assert.Equal(1,animator.CurrentTime);
        animator.CurrentTime=double.NaN;
        animator.Update(0);
        Assert.Equal(0,animator.CurrentTime);
        Assert.Equal(1f,entity.Skeleton.Bones[1].AnimTransform.M43,4);
    }
    [Fact]
    public void LocalEmitter_InvalidElapsedAndSeekDoNotPoisonPlayback()
    {
        using var directory=new TempDirectory();
        var path=Path.Combine(directory.Path,"burst.vanta-particle.json");
        File.WriteAllText(path,"""
            {"Version":1,"Name":"qa-clock","Count":3,"Rate":4,"Lifetime":1,
             "Radius":0.05,"Speed":1,"Spread":0.4,"Gravity":-0.2,"Seed":42,"Color":4294967295}
            """);
        var (pack,_,factory)=((ILocalParticlePreviewProvider)new GTA6Game()).ReadLocalParticle(path);
        var entity=new Entity(pack.Piece);
        var animator=factory(entity);
        animator.Playing=true;
        animator.Update(.5f);
        var before=entity.Skeleton.Bones[1].AnimTransform;
        animator.Update(float.NaN);
        animator.Update(float.PositiveInfinity);
        Assert.Equal(.5,animator.CurrentTime);
        Assert.Equal(before,entity.Skeleton.Bones[1].AnimTransform);
        animator.CurrentTime=double.PositiveInfinity;
        animator.Update(0);
        Assert.Equal(0,animator.CurrentTime);
        Assert.Equal(0,entity.Skeleton.Bones[1].AnimTransform.M11);
    }

    [Fact]
    public void LocalEmitter_ConservativeBoundsContainSlowDescendingParticles()
    {
        using var directory=new TempDirectory();
        var path=Path.Combine(directory.Path,"descending.vanta-particle.json");
        File.WriteAllText(path,"""
            {"Version":1,"Name":"qa-descent","Count":64,"Rate":60,"Lifetime":3,
             "Radius":0.15,"Speed":3,"Spread":2,"Gravity":-3,"Seed":42,"Color":4294967295}
            """);
        var (pack,_,factory)=((ILocalParticlePreviewProvider)new GTA6Game()).ReadLocalParticle(path);
        var entity=new Entity(pack.Piece);
        var animator=factory(entity);
        var bounds=pack.Piece.BoundingBox;
        for(int frame=0;frame<244;frame++)
        {
            animator.CurrentTime=frame/60.0;
            animator.Update(0);
            foreach(var bone in entity.Skeleton.Bones.Skip(1))
            {
                var transform=bone.AnimTransform;
                if(transform.M11<=0)continue;
                var position=transform.Translation;
                float radius=.15f*transform.M11;
                Assert.InRange(position.X-radius,bounds.Minimum.X,bounds.Maximum.X);
                Assert.InRange(position.X+radius,bounds.Minimum.X,bounds.Maximum.X);
                Assert.InRange(position.Y-radius,bounds.Minimum.Y,bounds.Maximum.Y);
                Assert.InRange(position.Y+radius,bounds.Minimum.Y,bounds.Maximum.Y);
                Assert.InRange(position.Z-radius,bounds.Minimum.Z,bounds.Maximum.Z);
                Assert.InRange(position.Z+radius,bounds.Minimum.Z,bounds.Maximum.Z);
            }
        }
    }
    [Theory]
    [InlineData("missing-parent")]
    [InlineData("missing-bone")]
    [InlineData("repeated-index")]
    [InlineData("coincident-vertices")]
    [InlineData("collinear-vertices")]
    public void AuthoredProp_RejectsImplicitBindingAndDegenerateTriangles(string invalid)
    {
        using var directory = new TempDirectory();
        var path = Path.Combine(directory.Path, "triangle.vanta-prop.json");
        var doc = JsonNode.Parse(Prop);
        var mesh = doc["Meshes"][0];
        switch (invalid)
        {
            case "missing-parent": doc["Bones"][1].AsObject().Remove("Parent"); break;
            case "missing-bone": mesh.AsObject().Remove("Bone"); break;
            case "repeated-index": mesh["Indices"] = JsonNode.Parse("[0,1,1]"); break;
            case "coincident-vertices": mesh["Positions"][2] = JsonNode.Parse("[1,0,1]"); break;
            case "collinear-vertices": mesh["Positions"][2] = JsonNode.Parse("[2,0,1]"); break;
        }
        File.WriteAllText(path,doc.ToJsonString());
        Assert.Throws<InvalidDataException>(() => ((ILocalPropPreviewProvider)new GTA6Game()).ReadLocalProp(path));
    }

    [Theory]
    [InlineData("missing-parent")]
    [InlineData("repeated-body-index")]
    [InlineData("coincident-body-vertices")]
    [InlineData("collinear-sleeve-vertices")]
    public void AuthoredWardrobe_RejectsImplicitParentAndDegenerateSurfaces(string invalid)
    {
        using var directory = new TempDirectory();
        var path = Path.Combine(directory.Path, "actor.vanta-ped.json");
        var doc = JsonNode.Parse(Wardrobe);
        switch (invalid)
        {
            case "missing-parent": doc["Parts"][1].AsObject().Remove("Parent"); break;
            case "repeated-body-index": doc["Skin"]["Indices"] = JsonNode.Parse("[0,1,0]"); break;
            case "coincident-body-vertices": doc["Skin"]["Positions"][2] = JsonNode.Parse("[1,0,0]"); break;
            case "collinear-sleeve-vertices": doc["Sleeves"][1]["Surface"]["Positions"][2] = JsonNode.Parse("[2,-0.2,0]"); break;
        }
        File.WriteAllText(path,doc.ToJsonString());
        Assert.Throws<InvalidDataException>(() => ((ILocalPedWardrobeProvider)new GTA6Game()).ReadLocalPedWardrobe(path));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void AuthoredProp_ExplicitRootOrUnboundMeshKeepsRequestedBinding(int bone)
    {
        using var directory = new TempDirectory();
        var path = Path.Combine(directory.Path, "triangle.vanta-prop.json");
        var doc = JsonNode.Parse(Prop);
        doc["Meshes"][0]["Bone"] = bone;
        File.WriteAllText(path,doc.ToJsonString());
        var (pack,_) = ((ILocalPropPreviewProvider)new GTA6Game()).ReadLocalProp(path);
        var mesh = Assert.Single(pack.Piece.AllModels.SelectMany(m => m.Meshes));
        Assert.Equal(bone,mesh.BoneIndex);
        if(bone==-1)Assert.Null(mesh.Rig);
    }
    [Fact]
    public void AuthoredProp_TinyNonzeroFaceIsNotRejectedByAbsoluteAreaThreshold()
    {
        using var directory = new TempDirectory();
        var path = Path.Combine(directory.Path, "tiny.vanta-prop.json");
        var doc = JsonNode.Parse(Prop);
        doc["Meshes"][0]["Positions"] = JsonNode.Parse("[[0,0,0],[1e-20,0,0],[0,1e-20,0]]");
        File.WriteAllText(path,doc.ToJsonString());
        var (pack,_) = ((ILocalPropPreviewProvider)new GTA6Game()).ReadLocalProp(path);
        var mesh = Assert.Single(pack.Piece.AllModels.SelectMany(m=>m.Meshes));
        Assert.Equal(new ushort[]{0,1,2},mesh.Indices);
        Assert.Equal(3,mesh.VertexCount);
    }
    private sealed class TempDirectory : IDisposable
    {
        public string Path { get; } = Directory.CreateTempSubdirectory("vanta-preview-test-").FullName;
        public void Dispose()
        {
            var actual = System.IO.Path.GetFullPath(Path);
            var root = System.IO.Path.GetFullPath(System.IO.Path.GetTempPath()).TrimEnd(System.IO.Path.DirectorySeparatorChar)
                + System.IO.Path.DirectorySeparatorChar;
            if (actual.StartsWith(root, StringComparison.OrdinalIgnoreCase) &&
                System.IO.Path.GetFileName(actual).StartsWith("vanta-preview-test-", StringComparison.Ordinal))
                Directory.Delete(actual, true);
        }
    }
}
