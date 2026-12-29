using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Anim;
using Vanta.Games.GTA6.Integration.Index;
using Vanta.Games.GTA6.Integration.Map;
using Vanta.Games.GTA6.Integration.Names;

namespace Vanta.Games.GTA6.RPF9;

/// <summary>The map around a cutscene: found by the place in the scene's file, drawn in the scene's own space.</summary>
public partial class Rpf9FileManager
{
    readonly object sceneryLock = new();
    Dictionary<uint, Matrix4x4> cutscenePlaces;
    SceneScenery scenery;
    MapDump sceneryDump;

    /// <summary>Where the scenes happen: the list in the index folder, or read from the story pack once and kept there.</summary>
    Dictionary<uint, Matrix4x4> CutscenePlaceList(CancellationToken cancel)
    {
        if (cutscenePlaces != null) return cutscenePlaces;
        string file = CutscenePlaces.FileName();
        if (IndexStore.Find(file) is { } known)
            try { return cutscenePlaces = CutscenePlaces.Load(known); }
            catch (Exception ex) when (ex is IOException or InvalidDataException or System.Text.Json.JsonException or InvalidOperationException) { }
        if (IndexStore.Find(IndexStore.Stem(CutsceneCatalog.StoryArchive) + ".json") is not { } index)
            throw new InvalidDataException("The story pack is not in the index yet: open the setup and click Build index.");
        var places = CutscenePlaces.Scan(ResolveGameArchive(CutsceneCatalog.StoryArchive), ArchiveIndex.Load(index), null, cancel);
        try { CutscenePlaces.Save(Path.Combine(IndexStore.Folder, file), places); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return cutscenePlaces = places;
    }

    readonly object linesLock = new();
    Dictionary<uint, List<CutsceneLines.Piece>> cutsceneLines;

    /// <summary>The pieces of the scenes and what is said in them: the list in the index folder, or read from the story pack once and kept there.</summary>
    Dictionary<uint, List<CutsceneLines.Piece>> CutsceneLineList()
    {
        lock (linesLock)
        {
            if (cutsceneLines != null) return cutsceneLines;
            string file = CutsceneLines.FileName();
            if (IndexStore.Find(file) is { } known)
                try { return cutsceneLines = CutsceneLines.Load(known); }
                catch (Exception ex) when (ex is IOException or InvalidDataException or System.Text.Json.JsonException or FormatException) { }
            if (IndexStore.Find(IndexStore.Stem(CutsceneCatalog.StoryArchive) + ".json") is not { } index)
                throw new InvalidDataException("The story pack is not in the index yet: open the setup and click Build index.");
            var lines = CutsceneLines.Scan(ResolveGameArchive(CutsceneCatalog.StoryArchive), ArchiveIndex.Load(index));
            try { CutsceneLines.Save(Path.Combine(IndexStore.Folder, file), lines); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            return cutsceneLines = lines;
        }
    }

    public IReadOnlyList<CutsceneSubtitle> ReadCutsceneLines(string scene)
    {
        var lines = CutsceneLines.Find(CutsceneLineList(), scene);
        if (lines.Count == 0) return Array.Empty<CutsceneSubtitle>();
        var names = new Dictionary<uint, string>();
        foreach (var clip in LoadCutscene(scene).Dict.Clips)
        {
            string who = Cutscenes.ClipModel(clip.ShortName);
            names.TryAdd(NameHash.Joaat(who), who.StartsWith("cts_", StringComparison.Ordinal) ? who[4..] : who);
        }
        return lines.Select(l => new CutsceneSubtitle(l.Start, l.End, names.GetValueOrDefault(l.Speaker), l.English, l.Portuguese)).ToList();
    }

    public void PrepareCutsceneScenery()
    {
        lock (sceneryLock)
            try
            {
                if (MapIntegration.Dump is not { } dump) return;
                ReadSceneryLists(dump);
                CutscenePlaceList(CancellationToken.None);
            }
            // the scenery itself says what is wrong
            catch (Exception ex) when (ex is not OutOfMemoryException) { }
    }

    void ReadSceneryLists(MapDump dump)
    {
        if (ReferenceEquals(dump, sceneryDump)) return;
        dump.UnseenIn = UnseenIn;
        scenery = new SceneScenery(dump);
        sceneryDump = dump;
    }

    public string LoadCutsceneScenery(string scene, Action<IReadOnlyList<Entity>, int, int> loaded, CancellationToken cancel)
    {
        lock (sceneryLock)
        {
            if (CutscenePlaces.Find(CutscenePlaceList(cancel), scene) is not { } place)
                return "The game files do not say where this scene happens: no scenery.";
            if (MapIntegration.Dump is not { } dump)
                return "The map is not in the index yet: open the setup and click Build index.";
            ReadSceneryLists(dump);

            var (d, _) = LoadCutscene(scene);
            Matrix4x4.Invert(place, out var toScene);
            var turn = Quaternion.CreateFromRotationMatrix(toScene);
            var poses = Cutscenes.Timeline(d, 2f).Shots.SelectMany(s => s.Poses).ToList();
            var views = poses.Select(p => new SceneScenery.View(Vector3.Transform(p.Position, place),
                Vector3.TransformNormal(Vector3.Transform(Vector3.UnitY, p.Rotation), place), MathF.Tan(p.FieldOfView * 0.5f))).Distinct().ToList();
            var parts = scenery.Around(SeenFrom(d, poses).Select(p => Vector3.Transform(p, place)).ToList(), views);
            cancel.ThrowIfCancellationRequested();

            // a door or a chair the scene moves is also on the map: only the moving one stays
            var moved = d.Clips.Select(c => (Actor: Cutscenes.Actor(d, c), Clip: c)).Where(x => x.Actor.Kind == CutsceneActorKind.Prop)
                .Select(x => (Name: Cutscenes.ClipModel(x.Clip.ShortName), Place: Cutscenes.Placement(d, x.Clip)))
                .Where(x => x.Place != null).Select(x => (x.Name, Position: Vector3.Transform(x.Place(0f).Position, place))).ToList();
            parts.RemoveAll(p => moved.Any(m => m.Name.Equals(p.Name, StringComparison.OrdinalIgnoreCase) && Vector3.Distance(m.Position, p.Position) < 1f));

            // many models come from one file of the game: those files stay at hand while the scenery loads
            var cache = new GTA6MapFileCache(this) { DictionaryBytes = SceneryBytes / 4 };
            var textures = new SceneryTextures((hash, size) => TryLoadTextureByHash(hash,
                TexturesByHash.TryGetValue(hash, out var file) && SceneryTextures.MayReduce(hash, file.TextureInfo?.DxgiFormat ?? 0) ? size : int.MaxValue));
            var reduced = new Dictionary<(string, ushort, ushort, int), Texture>();
            int done = 0, missing = 0, models = 0;
            long budget = SceneryBytes, used = 0;
            var counted = new HashSet<object>(ReferenceEqualityComparer.Instance);
            // what is near and large in the picture first, a few at a time, so that the scene fills while it plays
            var toRead = parts.GroupBy(p => p.ModelId, StringComparer.OrdinalIgnoreCase).Select(g => (Parts: g.ToList(), Size: TextureSize(g.Max(p => p.Shown))));
            Piece read((List<SceneScenery.Part> Parts, int Size) m)
            {
                try { return cache.ReadPiece(m.Parts[0].ModelId, m.Parts[0].Name, textures.For(m.Size)); }
                catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or IndexOutOfRangeException) { return null; }
            }
            foreach (var ready in OrderedReading.Run(toRead, read, GTA6MapFileCache.ReadersInParallel.MaxDegreeOfParallelism, cancel).Chunk(24))
            {
                cancel.ThrowIfCancellationRequested();
                var group = ready.Select(r => r.Item.Parts).ToArray();
                var pieces = ready.Select(r => r.Result).ToArray();
                cache.BeginFrame();
                textures.Trim();
                for (int i = 0; i < group.Length; i++) ReduceTextures(pieces[i], ready[i].Item.Size, reduced);
                var entities = new List<Entity>();
                for (int i = 0; i < group.Length; i++)
                    foreach (var p in group[i])
                    {
                        done++;
                        if (pieces[i] == null) { missing++; continue; }
                        var e = new Entity(pieces[i], Vector3.Transform(p.Position, toScene), Quaternion.Normalize(turn * p.Rotation), p.Scale)
                        { Name = p.Name, EditorLocked = true, DisablePhysics = true };
                        if (p.ModelId == Gta6DrawableDecoder.GroundDecalTintModelId) e.ColourTintValue = Gta6DrawableDecoder.GroundDecalTintCoordinate(p.TintRow);
                        entities.Add(e);
                    }
                models += pieces.Count(p => p != null);
                loaded(entities, done, parts.Count);
                used += pieces.Sum(p => DataBytes(p, counted));
                if (used > budget) break;
            }
            var at = place.Translation;
            string note = FormattableString.Invariant($"Scenery: {done - missing} objects of {models} models around {at.X:0}, {at.Y:0}, {at.Z:0}.");
            return done == parts.Count ? note : note + FormattableString.Invariant($"\r\nLeft out to save memory: {parts.Count - done} smaller objects.");
        }
    }

    /// <summary>What the scenery's models may take in memory: an eighth of the computer's, at most 2 GB.</summary>
    static long SceneryBytes => Math.Clamp(GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 8, 512L << 20, 2048L << 20);

    static int TextureSize(float shown)
    {
        int size = 64;
        while (size < 4096 && size < shown * 1080f) size *= 2;
        return size;
    }

    /// <summary>Keeps of each texture about the pixels the model takes in a 1080-line picture.</summary>
    static void ReduceTextures(Piece piece, int size, Dictionary<(string, ushort, ushort, int), Texture> reduced)
    {
        foreach (var mesh in piece?.AllModels?.Where(m => m?.Meshes != null).SelectMany(m => m.Meshes) ?? [])
            for (int i = 0; i < (mesh?.Textures?.Length ?? 0); i++)
            {
                if (mesh.Textures[i] is not { } t || string.IsNullOrEmpty(t.Name)) continue;
                // one read again after the cache let it go is the same texture
                var key = (t.Name, t.Width, t.Height, Math.Min(size, Math.Max(t.Width, t.Height)));
                if (!reduced.TryGetValue(key, out var small)) reduced[key] = small = TextureReduction.Reduce(t, size);
                mesh.Textures[i] = small;
            }
    }

    /// <summary>The geometry and textures of a model that no earlier one had.</summary>
    static long DataBytes(Piece piece, HashSet<object> counted)
    {
        long n = 0;
        foreach (var mesh in piece?.AllModels?.Where(m => m?.Meshes != null).SelectMany(m => m.Meshes) ?? [])
        {
            if (mesh == null || !counted.Add(mesh)) continue;
            n += (mesh.VertexData?.LongLength ?? 0) + 2 * (mesh.Indices?.LongLength ?? 0);
            foreach (var t in mesh.Textures ?? [])
                if (t?.Data != null && counted.Add(t.Data)) n += t.Data.LongLength;
        }
        return n;
    }

    /// <summary>The points the scene is seen from, in its own space, at most one in each 8 m: its cameras, else its actors.</summary>
    static List<Vector3> SeenFrom(ClipDictionary d, List<CutsceneCameraPose> poses)
    {
        var points = poses.Select(p => p.Position).ToList();
        if (points.Count == 0)
            points = d.Clips.Select(c => Cutscenes.Placement(d, c)).Where(p => p != null).Select(p => p(0f).Position).ToList();
        return points.Where(p => float.IsFinite(p.LengthSquared())).DistinctBy(p => (MathF.Floor(p.X / 8f), MathF.Floor(p.Y / 8f), MathF.Floor(p.Z / 8f))).ToList();
    }
}
