using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration;
using Vanta.Games.GTA6.Integration.Anim;
using Vanta.Games.GTA6.Integration.Face;
using Vanta.Games.GTA6.Integration.Index;

namespace Vanta.Games.GTA6.RPF9;

/// <summary>
/// Story cutscenes for the Explorer's Cutscene Viewer: the cutscene catalog, scenes loaded with their section
/// dictionaries joined, actor clips played on an explicit target, camera clips exported as glTF cameras.
/// </summary>
public partial class Rpf9FileManager : ICutsceneProvider
{
    readonly object cutsceneLock = new();
    string cutsceneCatalogPath;
    bool cutsceneCatalogSearched;
    List<CutsceneEntry> cutscenes;
    string cutsceneStatus;
    (string Name, ClipDictionary Dict, string Note) lastScene;
    Dictionary<string, Rpf9FileEntry> modelEntries;

    public string CutsceneCatalogStatus { get { EnsureCutscenes(); return cutsceneStatus; } }

    public string CutsceneCatalogPath
    {
        get { EnsureCutscenes(); return cutsceneCatalogPath; }
        set
        {
            lock (cutsceneLock)
            {
                cutsceneCatalogPath = value;
                cutsceneCatalogSearched = true;
                cutscenes = null;
                lastScene = default;
            }
            EnsureCutscenes();
        }
    }

    void EnsureCutscenes()
    {
        lock (cutsceneLock)
        {
            if (cutscenes != null) return;
            if (!cutsceneCatalogSearched)
            {
                cutsceneCatalogSearched = true;
                string dumps = Integrations.DumpsDir;
                cutsceneCatalogPath = Cutscenes.FindCatalogFile(IndexStore.SearchDirs(dumps).Append(dumps).ToArray());
            }
            if (string.IsNullOrEmpty(cutsceneCatalogPath) || !File.Exists(cutsceneCatalogPath))
            {
                cutscenes = new();
                cutsceneStatus = "No cutscene catalog yet: open the setup (start Vanta with --setup) and click Build index, or use Open catalog...";
                return;
            }
            try
            {
                cutscenes = Cutscenes.LoadCatalog(cutsceneCatalogPath);
                cutsceneStatus = $"{cutscenes.Count} cutscene dictionaries from {Path.GetFileName(cutsceneCatalogPath)}";
            }
            catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException or InvalidDataException or UnauthorizedAccessException)
            {
                cutscenes = new();
                cutsceneStatus = "Cannot read the cutscene catalog: " + ex.Message;
            }
        }
    }

    public IReadOnlyList<CutsceneSummary> ListCutscenes()
    {
        EnsureCutscenes();
        return cutscenes.Select(c => new CutsceneSummary(c.Name, c.Clips.Count, c.Sections.Count)).ToList();
    }

    /// <summary>Absolute path of an archive named relative to the game folder (pack/story000/story000.rpf).</summary>
    string ResolveGameArchive(string relative)
    {
        string rel = relative.Replace('/', Path.DirectorySeparatorChar);
        var loaded = (AllArchives ?? new List<GameArchive>()).OfType<Rpf9File>()
            .FirstOrDefault(a => a.FilePath?.EndsWith(Path.DirectorySeparatorChar + rel, StringComparison.OrdinalIgnoreCase) == true);
        if (loaded != null) return loaded.FilePath;
        var roots = new List<string>();
        if (!string.IsNullOrEmpty(Integrations.GameDir)) roots.Add(Integrations.GameDir);
        roots.AddRange((AllArchives ?? new List<GameArchive>()).OfType<Rpf9File>()
            .Where(a => !string.IsNullOrEmpty(a.FilePath)).Select(a => Path.GetDirectoryName(a.FilePath)));
        foreach (var r in roots.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            string p = Path.Combine(r, rel);
            if (File.Exists(p)) return p;
        }
        throw new FileNotFoundException($"{relative} was not found in the game folder.");
    }

    (ClipDictionary Dict, string Note) LoadCutscene(string name)
    {
        EnsureCutscenes();
        lock (cutsceneLock)
            if (lastScene.Name == name) return (lastScene.Dict, lastScene.Note);
        var e = cutscenes.FirstOrDefault(c => c.Name == name) ?? throw new ArgumentException($"Unknown cutscene {name}.");
        string archive = ResolveGameArchive(e.Archive);
        var d = Cutscenes.LoadScene(archive, e, out int joined, out int missing);
        int pending = d.Clips.Sum(c => c.Pending.Count);
        string note = $"{e.Sections.Count} sections, {joined} windows joined"
            + (missing > 0 ? $", {missing} sections unreadable" : "")
            + (pending > 0 ? $", {pending} windows still missing" : "");
        lock (cutsceneLock) lastScene = (name, d, note);
        return (d, note);
    }

    public CutsceneDetails ReadCutscene(string name)
    {
        var (d, note) = LoadCutscene(name);
        var actors = new List<CutsceneActorSummary>();
        for (int i = 0; i < d.Clips.Count; i++)
        {
            var c = d.Clips[i];
            var a = Cutscenes.Actor(d, c);
            var s = NativeClipPlayback.Summarize(d, i);
            string model = a.Model ?? (a.Kind == CutsceneActorKind.Camera ? null : Cutscenes.ClipModel(c.ShortName));
            actors.Add(new CutsceneActorSummary(i, c.ShortName, a.Kind.ToString(), model, a.Face, c.Duration, s.Bones, s.Complete));
        }
        return new CutsceneDetails(d.Name, cutsceneCatalogPath, actors, note);
    }

    public NativeClipPreview CreateCutscenePreview(string scene, int actor, PiecePack targetPack, Piece target)
    {
        var (d, _) = LoadCutscene(scene);
        var clip = NativeClipPlayback.ClipAt(d, actor);
        // a person's body and face are two clips of the same name; the face alone moves no bone
        var face = Cutscenes.FaceOf(d, clip);
        if (ReferenceEquals(face, clip)) clip = Cutscenes.BodyOf(d, clip) ?? clip;
        if (face == null) return CreateNativePreview(d, clip, targetPack, target);
        var (ownPack, own) = OwnFace(targetPack, target);
        return WithFace(CreateNativePreview(d, clip, ownPack, own), d, face, targetPack);
    }

    public CutsceneTimeline ReadCutsceneTimeline(string scene)
    {
        var (d, _) = LoadCutscene(scene);
        return Cutscenes.Timeline(d);
    }

    public CutscenePlacement GetCutscenePlacement(string scene, int actor)
    {
        var (d, _) = LoadCutscene(scene);
        return Cutscenes.Placement(d, NativeClipPlayback.ClipAt(d, actor));
    }

    public string ExportCutsceneGlb(string scene, int actor, PiecePack targetPack, Piece target, string folder)
    {
        var (d, _) = LoadCutscene(scene);
        var clip = NativeClipPlayback.ClipAt(d, actor);
        return ExportAnimatedGlb(d, Cutscenes.BodyOf(d, clip) ?? clip, targetPack, target, folder);
    }

    public string ExportCutsceneCamera(string scene, int actor, string folder)
    {
        var (d, _) = LoadCutscene(scene);
        var clip = NativeClipPlayback.ClipAt(d, actor);
        var keys = Cutscenes.SampleCamera(d, clip, 30f);
        if (keys.Count == 0) throw new InvalidDataException($"{clip.ShortName} has no camera translation track.");
        string Safe(string s) => string.Concat((s ?? "x").Select(ch => Path.GetInvalidFileNameChars().Contains(ch) || ch == '@' ? '_' : ch));
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, $"{Safe(scene)}__{Safe(clip.ShortName)}.gltf");
        File.WriteAllText(path, Cutscenes.CameraGltf($"{scene}/{clip.ShortName}", keys), new UTF8Encoding(false));
        var fov = keys.Where(k => k.FieldOfView > 0).Select(k => k.FieldOfView).DefaultIfEmpty(0).ToArray();
        return $"{path}\n{keys.Count} keys at 30 fps, {clip.Duration:0.###} s; FOV {fov.Min():0.#}-{fov.Max():0.#} degrees";
    }

    public GameArchiveFileInfo FindModelEntry(string modelName)
    {
        if (string.IsNullOrWhiteSpace(modelName)) return null;
        lock (cutsceneLock)
        {
            if (modelEntries == null)
            {
                modelEntries = new Dictionary<string, Rpf9FileEntry>(StringComparer.OrdinalIgnoreCase);
                foreach (var e in (AllArchives ?? new List<GameArchive>()).Where(a => a?.AllEntries != null).SelectMany(a => a.AllEntries).OfType<Rpf9FileEntry>())
                {
                    string ext = Path.GetExtension(e.Name ?? "");
                    if (ext is not (".ydr" or ".yft" or ".ydd")) continue;
                    modelEntries.TryAdd(Path.GetFileNameWithoutExtension(e.Name), e);
                }
            }
            return modelEntries.TryGetValue(modelName.Trim(), out var hit) ? hit : null;
        }
    }
}
