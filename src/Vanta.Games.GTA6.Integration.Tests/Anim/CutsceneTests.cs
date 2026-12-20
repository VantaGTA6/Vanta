using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using Vanta.Games.GTA6.Integration.Anim;
using Xunit;
using Xunit.Abstractions;

namespace Vanta.Games.GTA6.Integration.Tests.Anim;

/// <summary>Cutscene catalog, section join, actor kinds and the camera glTF (synthetic), plus one scene from the game when available.</summary>
[Trait("Category", "Anim")]
public class CutsceneTests
{
    readonly ITestOutputHelper _out;
    public CutsceneTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void Catalog_ReadsDictsWithSections()
    {
        string path = Path.Combine(Path.GetTempPath(), $"vanta_cutscenes_{Guid.NewGuid():N}.cutscenes.json");
        File.WriteAllText(path, """
        {"version":4,"archive":"pack/story000/story000.rpf","dicts":[
          {"name":"cin@scene_a","id":"pack/story000/story000.rpf@15eb3010","clips":["lucia","rs_camera_1"],"sections":2,
           "section_ids":["pack/story000/story000.rpf@16086010","pack/story000/story000.rpf@160879a0"]},
          {"name":"broken","id":"no-offset"}],"files":[]}
        """);
        try
        {
            var list = Cutscenes.LoadCatalog(path);
            var e = Assert.Single(list);
            Assert.Equal("cin@scene_a", e.Name);
            Assert.Equal("pack/story000/story000.rpf", e.Archive);
            Assert.Equal(0x15eb3010L, e.Offset);
            Assert.Equal(new[] { 0x16086010L, 0x160879a0L }, e.Sections);
            Assert.Equal(new[] { "lucia", "rs_camera_1" }, e.Clips);
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData("cinematic_q8@female@0@60_1", CutsceneActorKind.Woman, null, false)]
    [InlineData("face_q8@biped@0@60_0", CutsceneActorKind.Man, null, true)]
    [InlineData("pack:/cinematic_q8@jet-jet_base_spec_preset0@0@60_0.anim", CutsceneActorKind.Vehicle, "jet", false)]
    [InlineData("cinematic_q8@player@0@30_0", CutsceneActorKind.Camera, null, false)]
    [InlineData("cinematic_q8@prop_am_till_04a@0@30_0", CutsceneActorKind.Prop, "prop_am_till_04a", false)]
    [InlineData("loose_name", CutsceneActorKind.Unknown, null, false)]
    public void Actor_FromAnimationName(string animation, CutsceneActorKind kind, string model, bool face)
    {
        var a = Cutscenes.Actor(animation);
        Assert.Equal(kind, a.Kind);
        Assert.Equal(model, a.Model);
        Assert.Equal(face, a.Face);
    }

    [Theory]
    [InlineData("prop_am_cs_icecream_scoop_02a^2", "prop_am_cs_icecream_scoop_02a")]
    [InlineData("lucia_face", "lucia")]
    [InlineData("nate", "nate")]
    public void ClipModel_DropsInstanceAndFaceSuffix(string clip, string model) => Assert.Equal(model, Cutscenes.ClipModel(clip));

    static (ClipDictionary, Clip) CameraClip()
    {
        var a = new Animation { Hash = 1, Name = "cinematic_q8@player@0@30_0", Frames = 3, Duration = 2f };
        a.Tracks.Add(new AnimTrack { Bone = 0, Kind = Cutscenes.CameraTranslation, Value = TrackValueType.Vector3,
            Frames = { new[] { 0f, 0f, 1f, 0f }, new[] { 1f, 0f, 1f, 0f }, new[] { 2f, 0f, 1f, 0f } } });
        a.Tracks.Add(new AnimTrack { Bone = 0, Kind = Cutscenes.CameraFieldOfView, Value = TrackValueType.Float,
            Frames = { new[] { 40f, 0, 0, 0 }, new[] { 45f, 0, 0, 0 }, new[] { 50f, 0, 0, 0 } } });
        var d = new ClipDictionary { Name = "cin@test" };
        d.Animations.Add(a);
        var c = new Clip { Hash = 2, Kind = 1, Name = "pack:/rs_camera_1.clip", Duration = 2f };
        c.Bindings.Add(new Binding { Animation = 0, Start = 0, End = 2f, Rate = 1f });
        d.Clips.Add(c);
        return (d, c);
    }

    [Fact]
    public void Camera_SamplesAndWritesAnAnimatedGltfCamera()
    {
        var (d, c) = CameraClip();
        Assert.Equal(CutsceneActorKind.Camera, Cutscenes.Actor(d, c).Kind);
        var keys = Cutscenes.SampleCamera(d, c, 2f);
        Assert.Equal(5, keys.Count);
        Assert.Equal(new Vector3(1, 0, 1), keys[2].Position);
        Assert.Equal(45f, keys[2].FieldOfView, 3);
        Assert.Equal(Quaternion.Identity, keys[0].Rotation);

        using var doc = JsonDocument.Parse(Cutscenes.CameraGltf("cin@test/rs_camera_1", keys));
        var root = doc.RootElement;
        Assert.Equal("2.0", root.GetProperty("asset").GetProperty("version").GetString());
        Assert.Equal(40f * MathF.PI / 180f, root.GetProperty("cameras")[0].GetProperty("perspective").GetProperty("yfov").GetSingle(), 4);
        Assert.Equal(5, root.GetProperty("accessors")[1].GetProperty("count").GetInt32());
        var t = root.GetProperty("nodes")[0].GetProperty("translation");
        Assert.Equal(1f, t[1].GetSingle()); // RAGE z -> glTF y
        string uri = root.GetProperty("buffers")[0].GetProperty("uri").GetString();
        var bin = Convert.FromBase64String(uri[(uri.IndexOf(',') + 1)..]);
        Assert.Equal(root.GetProperty("buffers")[0].GetProperty("byteLength").GetInt32(), bin.Length);
        Assert.Equal(5 * (4 + 12 + 16), bin.Length);
    }

    [Fact]
    public void Camera_NoTranslationGivesNoKeys()
    {
        var (d, c) = CameraClip();
        d.Animations[0].Tracks.RemoveAt(0);
        Assert.Empty(Cutscenes.SampleCamera(d, c));
    }

    // ---- game files: one story cutscene with its sections joined ----

    [SkippableFact]
    public void Game_SceneJoinsSectionsAndHasActorsAndCamera()
    {
        TestEnv.RequireGame();
        string catalog = TestEnv.Setting("SIXNG_CUTSCENES");
        Skip.If(catalog.Length == 0 || !File.Exists(catalog), "No cutscene catalog (set SIXNG_CUTSCENES).");
        var list = Cutscenes.LoadCatalog(catalog);
        Assert.True(list.Count > 100);
        var e = list.FirstOrDefault(x => x.Name == "cin@air_beach_ext_p1_t05") ?? list.First(x => x.Sections.Count > 0 && x.Clips.Any(c => c.StartsWith("rs_camera")));
        string archive = Path.Combine(TestEnv.GameDir, e.Archive.Replace('/', Path.DirectorySeparatorChar));
        Skip.IfNot(File.Exists(archive), "story pack not present");
        var d = Cutscenes.LoadScene(archive, e, out int joined, out int missing);
        _out.WriteLine($"{e.Name}: {d.Clips.Count} clips, {e.Sections.Count} sections, {joined} windows joined, {missing} unreadable, {d.Clips.Sum(c => c.Pending.Count)} pending");
        Assert.Equal(0, missing);
        Assert.True(joined > 0);
        Assert.Equal(e.Clips.Count, d.Clips.Count);
        var kinds = d.Clips.Select(c => (c.ShortName, Cutscenes.Actor(d, c))).ToList();
        foreach (var (n, a) in kinds) _out.WriteLine($"  {n}: {a.Kind} {a.Model} face={a.Face}");
        Assert.Contains(kinds, k => k.Item2.Kind == CutsceneActorKind.Camera);
        Assert.Contains(kinds, k => k.Item2.Kind is CutsceneActorKind.Man or CutsceneActorKind.Woman);
        var cam = d.Clips.First(c => Cutscenes.Actor(d, c).Kind == CutsceneActorKind.Camera);
        var keys = Cutscenes.SampleCamera(d, cam);
        Assert.NotEmpty(keys);
        _out.WriteLine($"  camera {cam.ShortName}: {keys.Count} keys, first {keys[0].Position} fov {keys[0].FieldOfView}");
        Assert.All(keys, k => Assert.True(float.IsFinite(k.Position.X) && k.Position.Length() < 20000f));

        // a prop actor plays on its own model (door of the beach scene: levels.rpf, found by name in the map archetypes)
        if (e.Name == "cin@air_beach_ext_p1_t05")
        {
            var rpf = new RPF9.Rpf9File(Path.Combine(TestEnv.GameDir, "levels.rpf"), "levels.rpf") { IsConsoleTiled = true };
            var (d1, d2) = rpf.LoadResourceSegments(0x1007cf1010L);
            var door = Gta6DrawableDecoder.DecodeDrawable(d1, d2, "prop_am_door_dn_20_01a_l");
            Skip.If(door?.Skeleton == null, "door model has no skeleton in this build");
            var piece = Gta6DrawableDecoder.BuildPiece(door);
            var skin = NativeSkinPreview.Apply(door, piece);
            var clip = d.Clips.Single(c => c.ShortName == "prop_am_door_dn_20_01a_l");
            var m = NativeClipPlayback.Match(d, clip, door.Skeleton);
            _out.WriteLine($"  door: {m.MatchedBones}/{m.ClipBones} bones, skinned {skin.SkinnedMeshes} rigid {skin.RigidMeshes} static {skin.StaticMeshes}");
            Assert.True(m.MatchedBones > 0);
            Assert.NotNull(NativeClipPlayback.CreatePreview(d, clip, piece, door.Skeleton).CreateAnimator(new Vanta.Core.Engine.Entity(piece)));
        }
    }

    [SkippableFact]
    public void Game_ProviderListsReadsAndExportsCamera()
    {
        TestEnv.RequireGame();
        string catalog = TestEnv.Setting("SIXNG_CUTSCENES");
        Skip.If(catalog.Length == 0 || !File.Exists(catalog), "No cutscene catalog (set SIXNG_CUTSCENES).");
        var manager = new RPF9.Rpf9FileManager(new GTA6Game()) { Folder = TestEnv.GameDir };
        manager.InitArchives(new[] { Path.Combine(TestEnv.GameDir, "levels.rpf") });
        Vanta.Core.Engine.ICutsceneProvider provider = manager;
        provider.CutsceneCatalogPath = catalog;
        Assert.Contains("cutscene dictionaries", provider.CutsceneCatalogStatus);
        var scene = provider.ListCutscenes().First(c => c.Name == "cin@air_beach_ext_p1_t05");
        var details = provider.ReadCutscene(scene.Name);
        Assert.Equal(scene.Clips, details.Actors.Count);
        Assert.All(details.Actors, a => Assert.True(a.Complete, a.Clip));
        var lucia = details.Actors.Single(a => a.Clip == "lucia");
        Assert.Equal("Woman", lucia.Kind);
        Assert.True(lucia.Bones > 50);
        var door = details.Actors.Single(a => a.Clip == "prop_am_door_dn_20_01a_l");
        Assert.Equal("Prop", door.Kind);
        Assert.Equal("prop_am_door_dn_20_01a_l", door.Model);
        var cam = details.Actors.First(a => a.Kind == "Camera");
        string dir = Path.Combine(Path.GetTempPath(), "vanta_cutscene_" + Guid.NewGuid().ToString("N"));
        try
        {
            string r = provider.ExportCutsceneCamera(scene.Name, cam.Index, dir);
            _out.WriteLine(r);
            string file = r.Split('\n')[0];
            Assert.True(File.Exists(file));
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            Assert.Equal("perspective", doc.RootElement.GetProperty("cameras")[0].GetProperty("type").GetString());
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }
}
