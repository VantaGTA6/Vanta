using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using Vanta.Core.Engine;
using Animation = Vanta.Games.GTA6.Integration.Anim.Animation;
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
    [InlineData("cinematic_q8@crm_dog_boxer_m_00@0@60_0", CutsceneActorKind.Creature, "crm_dog_boxer_m_00", false)]
    [InlineData("cinematic_q8@crb_crow_american_m_00@0@60_0", CutsceneActorKind.Creature, "crb_crow_american_m_00", false)]
    [InlineData("cinematic_q8@crane_hook@0@60_0", CutsceneActorKind.Prop, "crane_hook", false)]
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

    static Clip Cut(string name, params (float Start, float End, float Offset)[] windows)
    {
        var c = new Clip { Name = $"pack:/{name}.clip" };
        foreach (var (start, end, offset) in windows)
        {
            c.Bindings.Add(new Binding { Start = start, End = end, Rate = 1f, Offset = offset });
            c.Duration = Math.Max(c.Duration, offset + end - start);
        }
        return c;
    }

    [Fact]
    public void CameraOrder_FollowsTheDivisionsOfTheActors()
    {
        // cin@air_truck_ext_p13_t00: listed as 10, 17, 8 and played as 8, 10, 17
        var actor = Cut("lucia", (4.85f, 5.72f, 0f), (5.73f, 7.40f, 0.87f), (0f, 4.83f, 2.54f));
        var cameras = new[] { Cut("rs_camera_10", (5.73f, 7.40f, 0f)), Cut("rs_camera_17", (0f, 4.83f, 0f)), Cut("rs_camera_8", (4.85f, 5.72f, 0f)) };
        Assert.Equal(new[] { "rs_camera_8", "rs_camera_10", "rs_camera_17" },
            Cutscenes.CameraOrder(cameras, new[] { actor }, actor.Duration).Select(c => c.ShortName));
    }

    [Fact]
    public void CameraOrder_EqualLengthsAreToldApartByTheStretchTheyPlay()
    {
        var actor = Cut("jason", (2f, 4f, 0f), (0f, 2f, 2f));
        var cameras = new[] { Cut("rs_camera_1", (0f, 2f, 0f)), Cut("rs_camera_2", (2f, 4f, 0f)) };
        Assert.Equal(new[] { "rs_camera_2", "rs_camera_1" }, Cutscenes.CameraOrder(cameras, new[] { actor }, 4f).Select(c => c.ShortName));
        Assert.Empty(Cutscenes.CameraOrder(cameras, new[] { Cut("jason", (0f, 9f, 0f)) }, 9f));
    }

    [Fact]
    public void Timeline_ShotsBlendInsideACutAndNotAcrossIt()
    {
        CutsceneCameraPose P(float x) => new(new Vector3(x, 0, 0), Quaternion.Identity, 0.6f);
        var t = new CutsceneTimeline(2f, new[] { new CutsceneShot("a", 0f, 1f, 1f, new[] { P(0), P(10) }), new CutsceneShot("b", 1f, 1f, 1f, new[] { P(100), P(110) }) }, "");
        Assert.Equal(5f, t.ShotAt(0.5f).At(0.5f).Position.X, 3);
        Assert.Equal(100f, t.ShotAt(1f).At(1f).Position.X, 3);
        Assert.Equal(110f, t.ShotAt(9f).At(9f).Position.X, 3);
    }

    [Fact]
    public void SceneAnimator_MovesEveryActorOnOneClockAtItsOwnSize()
    {
        var car = new Entity(); var lucia = new Entity();
        var scene = new SceneAnimator(2f) { Loop = false, Playing = true };
        scene.Add(car, null, time => (new Vector3(time * 10, 0, 0), Quaternion.Identity));
        scene.Add(lucia, null, time => (new Vector3(time * 10 / 0.942f, 0, 0), Quaternion.Identity), 0.942f);
        scene.Update(1f);
        Assert.Equal(10f, car.Position.X, 3);
        Assert.Equal(10f, lucia.Position.X, 3);
        scene.Update(5f);
        Assert.False(scene.Playing);
        Assert.Equal(20f, lucia.Position.X, 3);
        Assert.Equal(0.942f, Vanta.Games.GTA6.RPF9.Gta6NativePedSession.UsualScale(new[] { 0f, 0.25f, 0.942f, 0.942f, 0f, 0f }));
    }

    sealed class FaceAnimatorStub : Animator, IFaceAnimator
    {
        public bool FaceByScene { get; set; }
        public Vector3? FacePlace => new Vector3(0, 0, 1.6f);
        public int Faces;
        public void UpdateFace() => Faces++;
    }

    [Fact]
    public void SceneAnimator_WorksOutOnlyTheFacesThatShow_AlsoWhilePaused()
    {
        var near = new FaceAnimatorStub(); var behind = new FaceAnimatorStub();
        var scene = new SceneAnimator(2f);
        scene.Add(new Entity(), near, _ => (new Vector3(0, 3, 0), Quaternion.Identity));
        scene.Add(new Entity(), behind, _ => (new Vector3(0, -3, 0), Quaternion.Identity));
        Assert.True(near.FaceByScene);
        var forward = Vector3.UnitY;
        scene.ShowsFace = p => new CutsceneCameraPose(new Vector3(0, 0, 1.6f), CutsceneCameraPose.Looking(forward), 0.8f).ShowsFace(p, 1.7f);
        scene.Update(0f);
        Assert.Equal((1, 0), (near.Faces, behind.Faces));
        forward = -Vector3.UnitY;
        scene.Update(0f);
        Assert.Equal((1, 1), (near.Faces, behind.Faces));
    }

    [Fact]
    public void ShowsFace_NeedsItInTheFrame_AndLargeEnough()
    {
        var up = Vector3.Normalize(new Vector3(0.3f, -0.5f, 0.4f));
        Assert.True((Vector3.Transform(Vector3.UnitY, CutsceneCameraPose.Looking(up)) - up).Length() < 1e-5f);
        var wide = new CutsceneCameraPose(default, Quaternion.Identity, 0.8f);
        Assert.True(wide.ShowsFace(new Vector3(0, 10, 0), 1.7f));
        Assert.False(wide.ShowsFace(new Vector3(0, 40, 0), 1.7f));
        Assert.True((wide with { FieldOfView = 0.1f }).ShowsFace(new Vector3(0, 40, 0), 1.7f)); // a long lens brings it near
        Assert.True(wide.ShowsFace(new Vector3(6, 10, 0), 1.7f));
        Assert.False(wide.ShowsFace(new Vector3(0, 10, 6), 1.7f));
    }

    [Fact]
    public void Camera_NoTranslationGivesNoKeys()
    {
        var (d, c) = CameraClip();
        d.Animations[0].Tracks.RemoveAt(0);
        Assert.Empty(Cutscenes.SampleCamera(d, c));
    }

    [Theory]
    [InlineData("cin@air_beach_ext_p1_t05_x1-3", "air_beach_ext_p1_t05_x1", 3)]
    [InlineData("cin@air_beach_ext_p1_t05", "air_beach_ext_p1_t05", null)]
    [InlineData("cine@cine@crowd_a-12", "cine@crowd_a", 12)]
    [InlineData("cin@scene-", "scene-", null)]
    public void DictName_SplitsSceneAndSection(string name, string scene, int? section)
    {
        var p = CutsceneCatalog.ParseDictName(name);
        Assert.NotNull(p);
        Assert.Equal(scene, p!.Value.Scene);
        Assert.Equal(section, p.Value.Section);
    }

    [Theory]
    [InlineData("cin@")]
    [InlineData("amb@walk")]
    [InlineData(null)]
    public void DictName_RejectsOtherNames(string name) => Assert.Null(CutsceneCatalog.ParseDictName(name));

    static string _builtCatalog;

    /// <summary>The catalog built from the archive index of the story pack (built once per run into a temp file).</summary>
    internal static string BuiltCatalog()
    {
        TestEnv.RequireGame();
        if (_builtCatalog != null && File.Exists(_builtCatalog)) return _builtCatalog;
        string archive = Path.Combine(TestEnv.GameDir, "pack", "story000", "story000.rpf");
        Skip.IfNot(File.Exists(archive), "story pack not present");
        var ix = Vanta.Games.GTA6.Integration.Index.ArchiveIndexes.Get(CutsceneCatalog.StoryArchive, archive);
        Skip.If(ix == null, "No archive index of pack/story000/story000.rpf");
        var dicts = CutsceneCatalog.Scan(archive, ix);
        string path = Path.Combine(Path.GetTempPath(), $"vanta_{Guid.NewGuid():N}_{CutsceneCatalog.FileName()}");
        CutsceneCatalog.Save(path, CutsceneCatalog.StoryArchive, dicts);
        return _builtCatalog = path;
    }

    /// <summary>The catalog built from the archive index has the reference catalog's dictionaries, clips and sections.</summary>
    [SkippableFact]
    public void Game_CatalogFromIndex_MatchesReference()
    {
        string reference = TestEnv.Setting("SIXNG_CUTSCENES");
        Skip.If(reference.Length == 0 || !File.Exists(reference), "No reference cutscene catalog (set SIXNG_CUTSCENES).");
        var sw = System.Diagnostics.Stopwatch.StartNew();
        string built = BuiltCatalog();
        _out.WriteLine($"built in {sw.Elapsed.TotalSeconds:F0} s: {built}");
        using var a = JsonDocument.Parse(File.ReadAllBytes(reference));
        using var b = JsonDocument.Parse(File.ReadAllBytes(built));
        var want = a.RootElement.GetProperty("dicts").EnumerateArray().ToList();
        var got = b.RootElement.GetProperty("dicts").EnumerateArray().ToList();
        _out.WriteLine($"reference {want.Count} dictionaries, built {got.Count}");
        Assert.Equal(want.Count, got.Count);
        string[] Arr(JsonElement e, string p) => e.TryGetProperty(p, out var v) ? v.EnumerateArray().Select(x => x.GetString()).ToArray() : Array.Empty<string>();
        int diffs = 0;
        for (int i = 0; i < want.Count; i++)
        {
            var w = want[i]; var g = got[i];
            foreach (var p in new[] { "name", "id" })
                if (w.GetProperty(p).GetString() != g.GetProperty(p).GetString() && diffs++ < 10) _out.WriteLine($"{i} {p}: {w.GetProperty(p)} != {g.GetProperty(p)}");
            foreach (var p in new[] { "clips", "section_ids", "streamed", "unjoined" })
                if (!Arr(w, p).SequenceEqual(Arr(g, p)) && diffs++ < 10) _out.WriteLine($"{w.GetProperty("name")} {p} differ");
            foreach (var p in new[] { "adopted_sections", "windows_streamed", "windows_missing" })
                if (w.GetProperty(p).GetInt32() != g.GetProperty(p).GetInt32() && diffs++ < 10) _out.WriteLine($"{w.GetProperty("name")} {p}: {w.GetProperty(p)} != {g.GetProperty(p)}");
        }
        Assert.Equal(0, diffs);
        Assert.Equal(want.Count, Cutscenes.LoadCatalog(built).Count);
    }

    // ---- game files: one story cutscene with its sections joined ----

    /// <summary>The Explorer's Cutscenes section: filled from Vanta's own index, scenes open.</summary>
    [SkippableFact]
    public void Game_SectionListsScenesOfVantasIndex()
    {
        TestEnv.RequireGame();
        string own = Path.Combine(Vanta.Games.GTA6.Integration.Index.IndexStore.Folder, CutsceneCatalog.FileName());
        Skip.IfNot(File.Exists(own), "cutscene catalog not built");
        var manager = new Vanta.Games.GTA6.RPF9.Rpf9FileManager(new GTA6Game()) { Folder = TestEnv.GameDir };
        manager.InitArchives(new[] { Path.Combine(TestEnv.GameDir, "pack", "story000", "story000.rpf") });
        manager.CutsceneCatalogPath = own;
        var list = manager.ListCutscenes();
        _out.WriteLine(manager.CutsceneCatalogStatus);
        Assert.True(list.Count > 1000);
        Assert.NotEmpty(manager.ReadCutscene("cin@air_beach_ext_p1_t05").Actors);
    }

    [SkippableFact]
    public void Game_SceneJoinsSectionsAndHasActorsAndCamera()
    {
        TestEnv.RequireGame();
        string catalog = BuiltCatalog();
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
        string catalog = BuiltCatalog();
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
