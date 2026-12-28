using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Vanta.Core.Engine;

namespace Vanta.Games.GTA6.Integration.Anim;

/// <summary>A cutscene's base clip dictionary (<c>cin@scene</c>) and its section dictionaries, by resource offset.</summary>
public sealed record CutsceneEntry(string Name, string Archive, long Offset, IReadOnlyList<long> Sections, IReadOnlyList<string> Clips);

public enum CutsceneActorKind { Unknown, Camera, Man, Woman, Creature, Vehicle, Prop }

/// <summary>What one clip of a cutscene animates. <paramref name="Model"/> is the prop / vehicle / creature model, when named.</summary>
public sealed record CutsceneActor(CutsceneActorKind Kind, string Model, bool Face);

/// <summary>One camera sample: position and orientation in RAGE world space (Z up; the camera looks along its +Y), FOV in degrees (0 when not animated).</summary>
public readonly record struct CutsceneCameraKey(float Time, Vector3 Position, Quaternion Rotation, float FieldOfView);

/// <summary>
/// Story cutscenes. The catalog of the story pack (<c>pack__story000__story000.cutscenes.json</c>, see <see cref="CutsceneCatalog"/>:
/// base dictionaries with their section ids); a scene plays after its section dictionaries are joined to the base one
/// (<see cref="ClipDictionary.Join"/>). Actor kinds are read from the animation names
/// (<c>&lt;set&gt;_q&lt;bits&gt;@&lt;actor&gt;@&lt;n&gt;@&lt;fps&gt;_&lt;k&gt;</c>).
/// </summary>
public static class Cutscenes
{
    public const uint CameraTranslation = 0x6ddef121, CameraRotation = 0xd9ad1a74, CameraFieldOfView = 0x4a5a04f4;

    /// <summary>The catalog file: SIXNG_CUTSCENES, else the first <c>*.cutscenes.json</c> in the index or dumps folders.</summary>
    public static string FindCatalogFile(params string[] folders)
    {
        if (Environment.GetEnvironmentVariable("SIXNG_CUTSCENES") is { Length: > 0 } env && File.Exists(env)) return env;
        foreach (var f in folders.Where(f => !string.IsNullOrEmpty(f) && Directory.Exists(f)))
        {
            foreach (var dir in new[] { f, Path.Combine(f, "index"), Path.Combine(f, "cutscenes") }.Where(Directory.Exists))
            {
                var hit = Directory.EnumerateFiles(dir, "*.cutscenes.json").OrderBy(x => x, StringComparer.OrdinalIgnoreCase).FirstOrDefault();
                if (hit != null) return hit;
            }
        }
        return null;
    }

    /// <summary>Reads a cutscene catalog (dicts: name, id <c>archive@hexoffset</c>, clips, section_ids).</summary>
    public static List<CutsceneEntry> LoadCatalog(string path)
    {
        using var doc = JsonDocument.Parse(Toc.JsonTocProvider.ReadUtf8(path));
        var list = new List<CutsceneEntry>();
        if (!doc.RootElement.TryGetProperty("dicts", out var dicts) || dicts.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException("Not a cutscene catalog (no \"dicts\").");
        foreach (var d in dicts.EnumerateArray())
        {
            string name = d.TryGetProperty("name", out var n) ? n.GetString() : null;
            if (string.IsNullOrEmpty(name) || !d.TryGetProperty("id", out var id) || !TryParseId(id.GetString(), out var archive, out long offset)) continue;
            var sections = new List<long>();
            if (d.TryGetProperty("section_ids", out var s) && s.ValueKind == JsonValueKind.Array)
                foreach (var x in s.EnumerateArray())
                    if (TryParseId(x.GetString(), out var sa, out long so) && sa == archive) sections.Add(so);
            var clips = d.TryGetProperty("clips", out var c) && c.ValueKind == JsonValueKind.Array
                ? c.EnumerateArray().Select(x => x.GetString() ?? "").ToList() : new List<string>();
            list.Add(new CutsceneEntry(name, archive, offset, sections, clips));
        }
        return list;
    }

    /// <summary><c>pack/story000/story000.rpf@15eb3010</c> -&gt; (archive path relative to the game folder, resource offset).</summary>
    public static bool TryParseId(string id, out string archive, out long offset)
    {
        archive = null; offset = 0;
        int at = id?.LastIndexOf('@') ?? -1;
        if (at <= 0) return false;
        archive = id[..at].Replace('\\', '/');
        return long.TryParse(id[(at + 1)..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out offset);
    }

    /// <summary>Base dictionary with every section joined in (sections read in parallel; unreadable ones are reported).</summary>
    public static ClipDictionary LoadScene(string archivePath, CutsceneEntry e, out int joined, out int missingSections)
    {
        var d = ClipDictionaryLoader.Load(archivePath, e.Offset);
        var sections = new ClipDictionary[e.Sections.Count];
        int missing = 0;
        Parallel.For(0, sections.Length, i =>
        {
            try { sections[i] = ClipDictionaryLoader.Load(archivePath, e.Sections[i]); }
            catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or IndexOutOfRangeException)
            { System.Threading.Interlocked.Increment(ref missing); }
        });
        joined = d.Join(sections.Where(s => s != null));
        missingSections = missing;
        return d;
    }

    /// <summary>The model named by a cutscene clip: <c>prop_x^2</c> -&gt; <c>prop_x</c>, <c>lucia_face</c> -&gt; <c>lucia</c>.</summary>
    public static string ClipModel(string clipName)
    {
        string n = clipName ?? "";
        int caret = n.IndexOf('^');
        if (caret >= 0) n = n[..caret];
        return n.EndsWith("_face", StringComparison.OrdinalIgnoreCase) ? n[..^5] : n;
    }

    const string FaceSuffix = "_face";

    /// <summary>The clip with the facial expressions of <paramref name="clip"/>'s person: itself when it is one, null when there is none.</summary>
    public static Clip FaceOf(ClipDictionary d, Clip clip)
    {
        string name = clip.ShortName;
        if (name.EndsWith(FaceSuffix, StringComparison.OrdinalIgnoreCase)) return clip;
        return d.Clips.FirstOrDefault(c => c.ShortName.Equals(name + FaceSuffix, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The body clip that goes with a face clip, or null.</summary>
    public static Clip BodyOf(ClipDictionary d, Clip face) => !face.ShortName.EndsWith(FaceSuffix, StringComparison.OrdinalIgnoreCase) ? null
        : d.Clips.FirstOrDefault(c => c.ShortName.Equals(face.ShortName[..^FaceSuffix.Length], StringComparison.OrdinalIgnoreCase));

    /// <summary>What a clip animates: camera from its tracks or name, otherwise from its first animation's name.</summary>
    public static CutsceneActor Actor(ClipDictionary d, Clip c)
    {
        bool cameraName = c.ShortName.StartsWith("rs_camera", StringComparison.OrdinalIgnoreCase);
        var animation = c.Bindings.Select(b => d.Animations[b.Animation]).FirstOrDefault();
        if (animation == null)
            return new CutsceneActor(cameraName ? CutsceneActorKind.Camera : CutsceneActorKind.Unknown, null, false);
        if (cameraName || animation.Tracks.Any(t => t.Kind == CameraFieldOfView || t.Kind == CameraTranslation && t.Bone == 0))
            return new CutsceneActor(CutsceneActorKind.Camera, null, false);
        var actor = Actor(animation.Name);
        // the face of some animals is named after the animation of the body: without this it would be a second animal
        return !actor.Face && BodyOf(d, c) != null ? actor with { Face = true } : actor;
    }

    /// <summary>What a cutscene animation animates, from its name.</summary>
    public static CutsceneActor Actor(string animationName)
    {
        string n = animationName ?? "";
        int slash = n.LastIndexOfAny(new[] { '/', ':' });
        if (slash >= 0) n = n[(slash + 1)..];
        if (n.EndsWith(".anim", StringComparison.OrdinalIgnoreCase)) n = n[..^5];
        string[] f = n.ToLowerInvariant().Split('@');
        if (f.Length < 2) return new CutsceneActor(CutsceneActorKind.Unknown, null, false);
        bool face = f[0].StartsWith("face", StringComparison.Ordinal);
        string actor = f[1];
        if (actor == "player") return new CutsceneActor(CutsceneActorKind.Camera, null, false);
        if (actor is "biped" or "male" || actor.StartsWith("male_", StringComparison.Ordinal)) return new CutsceneActor(CutsceneActorKind.Man, null, face);
        if (actor is "female" || actor.StartsWith("female_", StringComparison.Ordinal)) return new CutsceneActor(CutsceneActorKind.Woman, null, face);
        if (Ped.PedLook.IsAnimal(actor)) return new CutsceneActor(CutsceneActorKind.Creature, actor, face);
        int dash = actor.IndexOf('-');
        if (dash > 0) return new CutsceneActor(CutsceneActorKind.Vehicle, actor[..dash], face);
        return new CutsceneActor(CutsceneActorKind.Prop, actor, face);
    }

    /// <summary>Camera tracks of a clip on the clip's timeline (all windows, sections included).</summary>
    public static List<ClipTrack> CameraTracks(ClipDictionary d, Clip c)
    {
        var res = new List<ClipTrack>();
        foreach (var bd in c.Bindings.OrderBy(b => b.Offset))
        {
            var a = d.Animations[bd.Animation];
            if (a.Frames < 1) continue;
            float dt = a.Frames > 1 ? a.Duration / (a.Frames - 1) : 0f;
            float rate = MathF.Abs(bd.Rate) > 1e-6f ? bd.Rate : 1f;
            float eps = 1e-3f * MathF.Max(dt, 1e-3f);
            foreach (var tr in a.Tracks.Where(t => t.Kind is CameraTranslation or CameraRotation or CameraFieldOfView && t.Frames.Count >= a.Frames))
            {
                var t = res.FirstOrDefault(x => x.Kind == tr.Kind);
                if (t == null) { t = new ClipTrack { Bone = tr.Bone, Kind = tr.Kind }; res.Add(t); }
                for (int f = 0; f < a.Frames; f++)
                {
                    float at = f * dt;
                    if (at + eps < bd.Start || at - eps > bd.End) continue;
                    float ct = Math.Clamp(bd.Offset + (at - bd.Start) / rate, 0f, MathF.Max(c.Duration, 0f));
                    if (t.Times.Count == 0 || ct > t.Times[^1]) { t.Times.Add(ct); t.Values.Add(tr.Frames[f]); }
                }
            }
        }
        return res;
    }

    /// <summary>Camera samples at <paramref name="fps"/> (and at the exact end); empty when the clip has no camera translation.</summary>
    public static List<CutsceneCameraKey> SampleCamera(ClipDictionary d, Clip c, float fps = 30f)
    {
        var tracks = CameraTracks(d, c);
        var pos = tracks.FirstOrDefault(t => t.Kind == CameraTranslation);
        if (pos == null) return new();
        var rot = tracks.FirstOrDefault(t => t.Kind == CameraRotation);
        var fov = tracks.FirstOrDefault(t => t.Kind == CameraFieldOfView);
        var keys = new List<CutsceneCameraKey>();
        foreach (float t in ClipPlaybackClock.SampleTimes(c.Duration, fps))
        {
            var p = ClipSampling.Sample(pos, t, false);
            var q = rot != null ? ClipSampling.Sample(rot, t, true) : new[] { 0f, 0f, 0f, 1f };
            var qq = Quaternion.Normalize(new Quaternion(q[0], q[1], q[2], q[3]));
            float f = fov != null ? ClipSampling.Sample(fov, t, false)[0] : 0f;
            keys.Add(new CutsceneCameraKey(t, new Vector3(p[0], p[1], p[2]), qq, f));
        }
        return keys;
    }

    /// <summary>
    /// The scene's length and its cameras in playing order. A camera clip has no start time of its own: every camera is one
    /// cut, and the other actors' clips are divided at the cuts (and at the ends of the pooled animations). So the order is
    /// the one that puts every cut on such a division; where several do, the one whose cameras play the same stretch of
    /// their animation as the actors do.
    /// </summary>
    public static CutsceneTimeline Timeline(ClipDictionary d, float fps = 30f)
    {
        var cameras = d.Clips.Where(c => c.Duration > 0f && Actor(d, c).Kind == CutsceneActorKind.Camera).ToList();
        var others = d.Clips.Except(cameras).ToList();
        float duration = others.Count > 0 ? others.Max(c => c.Duration) : cameras.Sum(c => c.Duration);
        var order = cameras.Count == 1 ? cameras : CameraOrder(cameras, others, duration);
        var shots = new List<CutsceneShot>();
        float start = 0f;
        foreach (var c in order)
        {
            var keys = SampleCamera(d, c, fps);
            if (keys.Count > 0)
                shots.Add(new CutsceneShot(c.ShortName, start, c.Duration, fps, keys.Select(k => new CutsceneCameraPose(k.Position, k.Rotation,
                    (k.FieldOfView is > 1f and < 179f ? k.FieldOfView : 50f) * MathF.PI / 180f)).ToList()));
            start += c.Duration;
        }
        return new CutsceneTimeline(duration, shots, cameras.Count == 0 ? "no camera"
            : shots.Count == 0 ? $"the order of its {cameras.Count} cameras is not known" : $"{shots.Count} camera cuts");
    }

    static IEnumerable<(float Start, float End, float Offset)> Windows(Clip c) =>
        c.Bindings.Select(b => (b.Start, b.End, b.Offset)).Concat(c.Pending.Select(p => (p.Start, p.End, p.Offset)));

    /// <summary>The cameras in playing order (see <see cref="Timeline"/>); empty when no order fits.</summary>
    internal static List<Clip> CameraOrder(IReadOnlyList<Clip> cameras, IReadOnlyList<Clip> others, float duration)
    {
        const float Near = 0.025f; // a frame and a half at 60 fps: stored times are rounded to frames
        if (cameras.Count is 0 or > 62) return new();
        var windows = others.SelectMany(Windows).Distinct().ToList();
        var divisions = windows.Select(w => w.Offset).Append(duration).Distinct().ToList();
        var first = cameras.Select(c => Windows(c).OrderBy(w => w.Offset).FirstOrDefault()).ToList();
        List<int> best = null;
        int bestScore = -1, steps = 0;
        var path = new List<int>();
        void Try(float at, ulong used, int score)
        {
            if (steps++ > 100000) return;
            if (path.Count == cameras.Count)
            {
                if (MathF.Abs(at - duration) < Near * 2 && score > bestScore) { bestScore = score; best = path.ToList(); }
                return;
            }
            bool Same(int i) => windows.Any(w => MathF.Abs(w.Offset - at) < Near && MathF.Abs(w.Start - first[i].Start) < Near && MathF.Abs(w.End - first[i].End) < Near);
            var next = Enumerable.Range(0, cameras.Count).Where(i => (used >> i & 1) == 0)
                .Select(i => (Index: i, Same: Same(i), Division: divisions.Where(o => MathF.Abs(o - at - cameras[i].Duration) < Near).DefaultIfEmpty(float.NaN).First()))
                .Where(x => !float.IsNaN(x.Division)).OrderByDescending(x => x.Same).ToList();
            foreach (var x in next)
            {
                path.Add(x.Index);
                Try(x.Division, used | 1ul << x.Index, score + (x.Same ? 1 : 0));
                path.RemoveAt(path.Count - 1);
                if (bestScore == cameras.Count) return;
            }
        }
        Try(0f, 0, 0);
        return best?.Select(i => cameras[i]).ToList() ?? new();
    }

    /// <summary>Where a clip puts its model in the scene over time (its mover tracks, absolute); null without them.</summary>
    public static CutscenePlacement Placement(ClipDictionary d, Clip c)
    {
        var mover = ClipSampling.GetClipMover(d, c);
        var pos = mover.FirstOrDefault(t => t.Kind == TrackKind.MoverTranslation);
        var rot = mover.FirstOrDefault(t => t.Kind == TrackKind.MoverRotation);
        if (pos == null && rot == null) return null;
        return time =>
        {
            float t = Math.Clamp(time, 0f, Math.Max(c.Duration, 0f));
            var p = pos != null ? ClipSampling.Sample(pos, t, false) : new float[3];
            var q = rot != null ? ClipSampling.Sample(rot, t, true) : new[] { 0f, 0f, 0f, 1f };
            var r = new Quaternion(q[0], q[1], q[2], q[3]);
            return (new Vector3(p[0], p[1], p[2]), r.LengthSquared() > 1e-9f ? Quaternion.Normalize(r) : Quaternion.Identity);
        };
    }

    /// <summary>
    /// A camera path as a self-contained glTF (one camera node, translation + rotation animation, Y up). RAGE cameras
    /// look along +Y with +Z up; the same basis change as the model export, (x, y, z) -&gt; (x, z, -y), turns that into
    /// glTF's -Z forward, +Y up. The first FOV sample sets yfov; every FOV sample is kept in the node's extras.
    /// </summary>
    public static string CameraGltf(string name, IReadOnlyList<CutsceneCameraKey> keys)
    {
        if (keys.Count == 0) throw new ArgumentException("No camera samples.");
        var bin = new MemoryStream();
        var w = new BinaryWriter(bin);
        foreach (var k in keys) w.Write(k.Time);
        int posOff = (int)bin.Length;
        foreach (var k in keys) { w.Write(k.Position.X); w.Write(k.Position.Z); w.Write(-k.Position.Y); }
        int rotOff = (int)bin.Length;
        foreach (var k in keys) { w.Write(k.Rotation.X); w.Write(k.Rotation.Z); w.Write(-k.Rotation.Y); w.Write(k.Rotation.W); }
        int n = keys.Count;
        float fov0 = keys.Select(k => k.FieldOfView).FirstOrDefault(f => f > 1f && f < 179f);
        var root = new JsonObject
        {
            ["asset"] = new JsonObject { ["version"] = "2.0", ["generator"] = "Vanta cutscene camera" },
            ["scene"] = 0,
            ["scenes"] = new JsonArray(new JsonObject { ["nodes"] = new JsonArray(0) }),
            ["nodes"] = new JsonArray(new JsonObject
            {
                ["name"] = name, ["camera"] = 0,
                ["translation"] = new JsonArray(keys[0].Position.X, keys[0].Position.Z, -keys[0].Position.Y),
                ["rotation"] = new JsonArray(keys[0].Rotation.X, keys[0].Rotation.Z, -keys[0].Rotation.Y, keys[0].Rotation.W),
                ["extras"] = new JsonObject { ["fovDegrees"] = new JsonArray(keys.Select(k => (JsonNode)k.FieldOfView).ToArray()) },
            }),
            ["cameras"] = new JsonArray(new JsonObject
            {
                ["type"] = "perspective",
                ["perspective"] = new JsonObject { ["yfov"] = (fov0 > 0 ? fov0 : 50f) * MathF.PI / 180f, ["znear"] = 0.05f, ["aspectRatio"] = 16f / 9f },
            }),
            ["buffers"] = new JsonArray(new JsonObject { ["byteLength"] = bin.Length, ["uri"] = "data:application/octet-stream;base64," + Convert.ToBase64String(bin.ToArray()) }),
            ["bufferViews"] = new JsonArray(
                new JsonObject { ["buffer"] = 0, ["byteOffset"] = 0, ["byteLength"] = n * 4 },
                new JsonObject { ["buffer"] = 0, ["byteOffset"] = posOff, ["byteLength"] = n * 12 },
                new JsonObject { ["buffer"] = 0, ["byteOffset"] = rotOff, ["byteLength"] = n * 16 }),
            ["accessors"] = new JsonArray(
                new JsonObject { ["bufferView"] = 0, ["componentType"] = 5126, ["count"] = n, ["type"] = "SCALAR", ["min"] = new JsonArray(keys[0].Time), ["max"] = new JsonArray(keys[^1].Time) },
                new JsonObject { ["bufferView"] = 1, ["componentType"] = 5126, ["count"] = n, ["type"] = "VEC3" },
                new JsonObject { ["bufferView"] = 2, ["componentType"] = 5126, ["count"] = n, ["type"] = "VEC4" }),
            ["animations"] = new JsonArray(new JsonObject
            {
                ["name"] = name,
                ["samplers"] = new JsonArray(
                    new JsonObject { ["input"] = 0, ["output"] = 1, ["interpolation"] = "LINEAR" },
                    new JsonObject { ["input"] = 0, ["output"] = 2, ["interpolation"] = "LINEAR" }),
                ["channels"] = new JsonArray(
                    new JsonObject { ["sampler"] = 0, ["target"] = new JsonObject { ["node"] = 0, ["path"] = "translation" } },
                    new JsonObject { ["sampler"] = 1, ["target"] = new JsonObject { ["node"] = 0, ["path"] = "rotation" } }),
            }),
        };
        return root.ToJsonString(new JsonSerializerOptions { WriteIndented = false });
    }
}
