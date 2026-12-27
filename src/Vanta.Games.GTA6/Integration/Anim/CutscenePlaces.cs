using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Vanta.Games.GTA6.Integration.Index;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.Integration.Ped;

namespace Vanta.Games.GTA6.Integration.Anim;

/// <summary>
/// Where each story cutscene happens. The clips move everything around a point of the scene's own; the scene file (a
/// meta resource with the scene's state) keeps the matrix that puts that point on the map: three rows of rotation and
/// one of position, 16 bytes each, in the transform at +0x10 of the root object.
/// </summary>
public static class CutscenePlaces
{
    const uint State = 0xdd71c9b4, Root = 0x1ebddb5b, RootTransform = 0xa176f880;
    const int MatrixInTransform = 0x10;

    public static string FileName(string archiveId = CutsceneCatalog.StoryArchive) => IndexStore.Stem(archiveId) + ".scene_places.json";

    /// <summary>The scenes (joaat of the name) a scene file describes and its place; null when it is not one or gives no place.</summary>
    public static (uint[] Scenes, Matrix4x4 Place)? Read(Meta7a m)
    {
        if (m == null || !m.Structs.TryGetValue(State, out var state) || !m.Structs.TryGetValue(Root, out var root)) return null;
        var name = state.Members.FirstOrDefault(x => x.Hash == NameHash.Joaat("name"));
        var transform = root.Members.FirstOrDefault(x => x.Hash == RootTransform);
        var roots = m.Objects(Root);
        if (name == null || transform == null || roots.Count != 1) return null;
        int at = roots[0] + (int)transform.Off + MatrixInTransform;
        float F(int row, int column) => m.Resource.F32(at + 16 * row + 4 * column);
        var place = new Matrix4x4(F(0, 0), F(0, 1), F(0, 2), 0, F(1, 0), F(1, 1), F(1, 2), 0, F(2, 0), F(2, 1), F(2, 2), 0, F(3, 0), F(3, 1), F(3, 2), 1);
        if (!IsPlace(place)) return null;
        var scenes = m.Objects(State).Select(o => m.Resource.U32(o + (int)name.Off)).Where(h => h != 0).Distinct().ToArray();
        return scenes.Length == 0 ? null : (scenes, place);
    }

    /// <summary>A rotation without scale, away from the map's zero point (where scenes without a place are left).</summary>
    internal static bool IsPlace(in Matrix4x4 m) =>
        MathF.Abs(m.GetDeterminant() - 1f) < 0.01f && m.Translation.Length() is > 1f and < 50000f;

    /// <summary>Reads the scene files of the story pack (a few seconds). A file for one scene wins over one that lists several.</summary>
    public static Dictionary<uint, Matrix4x4> Scan(string archivePath, ArchiveIndex index, Action<long, long> progress = null, CancellationToken cancel = default)
    {
        using var entries = new PackEntries(archivePath);
        var todo = index.Entries.Where(e => e.Kind == EntryKind.Resource && e.Sub == "7a" && e.Streams.Count > 0).ToList();
        var found = new ConcurrentBag<(long Offset, uint[] Scenes, Matrix4x4 Place)>();
        long done = 0;
        Parallel.ForEach(todo, new ParallelOptions { CancellationToken = cancel, MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount * 2 / 3, 1, 8) }, e =>
        {
            try
            {
                if (Read(Meta7a.Parse(entries.LoadMeta(e))) is { } hit) found.Add((e.Off, hit.Scenes, hit.Place));
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or IndexOutOfRangeException) { }
            long n = Interlocked.Increment(ref done);
            if (n % 2000 == 0) progress?.Invoke(n, todo.Count);
        });
        var places = new Dictionary<uint, Matrix4x4>();
        foreach (var (_, scenes, place) in found.OrderBy(f => f.Scenes.Length).ThenBy(f => f.Offset))
            foreach (uint scene in scenes) places.TryAdd(scene, place);
        return places;
    }

    public static void Save(string path, IReadOnlyDictionary<uint, Matrix4x4> places)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string tmp = path + ".tmp";
        using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16))
        using (var w = new Utf8JsonWriter(fs))
        {
            w.WriteStartObject();
            w.WriteNumber("version", 1);
            w.WriteStartObject("scenes");
            foreach (var (scene, m) in places.OrderBy(p => p.Key))
            {
                w.WriteStartArray(scene.ToString("x8"));
                for (int row = 0; row < 4; row++)
                    for (int column = 0; column < 3; column++) w.WriteNumberValue(m[row, column]);
                w.WriteEndArray();
            }
            w.WriteEndObject();
            w.WriteEndObject();
        }
        File.Move(tmp, path, overwrite: true);
    }

    public static Dictionary<uint, Matrix4x4> Load(string path)
    {
        using var doc = JsonDocument.Parse(Toc.JsonTocProvider.ReadUtf8(path));
        if (!doc.RootElement.TryGetProperty("scenes", out var scenes) || scenes.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("Not a list of scene places (no \"scenes\").");
        var places = new Dictionary<uint, Matrix4x4>();
        foreach (var s in scenes.EnumerateObject())
        {
            var v = s.Value.EnumerateArray().Select(x => x.GetSingle()).ToArray();
            if (v.Length == 12 && uint.TryParse(s.Name, System.Globalization.NumberStyles.HexNumber, null, out uint scene))
                places[scene] = new Matrix4x4(v[0], v[1], v[2], 0, v[3], v[4], v[5], 0, v[6], v[7], v[8], 0, v[9], v[10], v[11], 1);
        }
        return places;
    }

    /// <summary>The place of a scene dictionary (<c>cin@scene</c>); a variant <c>scene_x2</c> without one happens where its scene does.</summary>
    public static Matrix4x4? Find(IReadOnlyDictionary<uint, Matrix4x4> places, string dictionary)
    {
        if (CutsceneCatalog.ParseDictName(dictionary)?.Scene is not { } scene) return null;
        if (places.TryGetValue(NameHash.Joaat(scene), out var m)) return m;
        int x = scene.LastIndexOf("_x", StringComparison.Ordinal);
        return x > 0 && x + 2 < scene.Length && scene[(x + 2)..].All(char.IsAsciiDigit) && places.TryGetValue(NameHash.Joaat(scene[..x]), out m) ? m : null;
    }
}
