using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Vanta.Core.Numerics;

namespace Vanta.Games.GTA6.Integration.Map;

/// <summary>One object of a Blender scene file. Key is null for an object added in Blender.</summary>
public sealed record MapBlenderSceneEntry(string Key, string ModelId, string Name, Vector3 Position, Quaternion Rotation, Vector3 Scale);

/// <summary>A validated Blender scene file. Scope lists the keys that were exported (a missing one was deleted in Blender).</summary>
public sealed record MapBlenderSceneDocument(Vector3 Origin, IReadOnlyList<string> Scope, IReadOnlyList<MapBlenderSceneEntry> Entries,
    IReadOnlyList<string> Warnings);

public enum MapSceneChangeKind { Moved, Added, Deleted }

/// <summary>Before is null for an addition; After is null for a deletion.</summary>
public sealed record MapSceneChange(MapSceneChangeKind Kind, MapEditPlacement Before, MapEditPlacement After);

public sealed record MapSceneDiff(IReadOnlyList<MapSceneChange> Changes, int Unchanged, IReadOnlyList<string> Warnings)
{
    public int Count(MapSceneChangeKind kind) => Changes.Count(change => change.Kind == kind);
}

/// <summary>
/// The Vanta ⇄ Blender scene exchange file (*.vanta-blender.json), read and written by the Blender add-on
/// "Importar GTA6 do Vanta". World coordinates (RAGE: Z-up, right-handed, metres) and rotations as x, y, z, w;
/// the add-on places objects relative to "origin" and adds it back on export.
/// </summary>
public static class MapBlenderScene
{
    public const string Format = "vanta-blender-scene";
    public const int Version = 1;
    public const int MaxPlacements = 20000;
    public const long MaxFileBytes = 32L * 1024 * 1024;
    public const string Extension = ".vanta-blender.json";

    /// <summary>Changes smaller than these are float noise from the Blender round-trip, not edits.</summary>
    public const float PositionTolerance = 1e-3f;
    public const float RotationTolerance = 1e-6f;
    public const float ScaleTolerance = 1e-4f;

    public static void Write(string path, string project, Vector3 origin, IReadOnlyCollection<MapEditPlacement> placements)
    {
        ArgumentNullException.ThrowIfNull(placements);
        if (placements.Count > MaxPlacements)
            throw new InvalidDataException($"A Blender scene holds at most {MaxPlacements} placements; export a smaller area.");
        if (placements.Any(p => p.Deleted))
            throw new ArgumentException("Deleted placements are not exported.", nameof(placements));
        string target = Path.GetFullPath(path);
        string temporary = target + ".tmp";
        using (var file = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
        using (var json = new Utf8JsonWriter(file, new JsonWriterOptions { Indented = true }))
        {
            json.WriteStartObject();
            json.WriteString("format", Format);
            json.WriteNumber("version", Version);
            json.WriteString("generator", "Vanta");
            if (project != null)
                json.WriteString("project", Path.GetFileName(project));
            json.WriteString("units", "meters");
            json.WriteString("upAxis", "Z");
            WriteFloats(json, "origin", origin.X, origin.Y, origin.Z);
            json.WriteStartArray("scope");
            foreach (var placement in placements)
                json.WriteStringValue(placement.Key);
            json.WriteEndArray();
            json.WriteStartArray("placements");
            foreach (var placement in placements)
            {
                json.WriteStartObject();
                json.WriteString("key", placement.Key);
                json.WriteString("modelId", placement.ModelId);
                json.WriteString("name", placement.Name ?? placement.ModelId);
                WriteFloats(json, "position", placement.Position.X, placement.Position.Y, placement.Position.Z);
                WriteFloats(json, "rotation", placement.Rotation.X, placement.Rotation.Y, placement.Rotation.Z, placement.Rotation.W);
                WriteFloats(json, "scale", placement.Scale.X, placement.Scale.Y, placement.Scale.Z);
                json.WriteEndObject();
            }
            json.WriteEndArray();
            json.WriteEndObject();
        }
        File.Move(temporary, target, overwrite: true);
    }

    /// <summary>
    /// Adds "models" (model id => .glb path relative to the scene file) to a written scene. The Blender add-on shows those
    /// models in place of the cubes; reading the scene back ignores them.
    /// </summary>
    public static void WriteModels(string path, IReadOnlyDictionary<string, string> models)
    {
        string target = Path.GetFullPath(path);
        var root = JsonNode.Parse(File.ReadAllText(target)) as JsonObject
            ?? throw new InvalidDataException("Not a Vanta Blender scene.");
        var list = new JsonObject();
        foreach (var (id, file) in models.OrderBy(m => m.Key, StringComparer.OrdinalIgnoreCase))
            list[id] = file;
        root["models"] = list;
        string temporary = target + ".tmp";
        File.WriteAllText(temporary, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temporary, target, overwrite: true);
    }

    /// <summary>Whether the box of the model, placed on the map, comes within <paramref name="radius"/> of a point.</summary>
    public static bool Touches(MapEditPlacement placement, BoundingBox box, Vector3 point, float radius)
    {
        // The box in map units but still unrotated, and the point turned into its axes.
        Vector3 a = box.Minimum * placement.Scale, b = box.Maximum * placement.Scale;
        var local = Vector3.Transform(point - placement.Position, Quaternion.Conjugate(placement.Rotation));
        return Vector3.DistanceSquared(local, Vector3.Clamp(local, Vector3.Min(a, b), Vector3.Max(a, b))) <= radius * radius;
    }

    /// <summary>Whole-metre centre of the placements, used as the Blender origin.</summary>
    public static Vector3 SuggestOrigin(IEnumerable<MapEditPlacement> placements)
    {
        var list = placements.ToList();
        if (list.Count == 0)
            return Vector3.Zero;
        var sum = list.Aggregate(Vector3.Zero, (total, p) => total + p.Position) / list.Count;
        return new Vector3(MathF.Round(sum.X), MathF.Round(sum.Y), MathF.Round(sum.Z));
    }

    public static MapBlenderSceneDocument Read(string path)
    {
        var info = new FileInfo(path);
        if (!info.Exists)
            throw new FileNotFoundException("Blender scene file not found.", path);
        if (info.Length > MaxFileBytes)
            throw new InvalidDataException($"The Blender scene file exceeds {MaxFileBytes / (1024 * 1024)} MiB.");
        using var stream = info.OpenRead();
        return Read(stream);
    }

    public static MapBlenderSceneDocument Read(Stream stream)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(stream, new JsonDocumentOptions { MaxDepth = 16 });
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Invalid Blender scene JSON: {ex.Message}", ex);
        }
        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("format", out var format)
                || format.ValueKind != JsonValueKind.String || format.GetString() != Format)
                throw new InvalidDataException($"Not a Vanta Blender scene (format must be \"{Format}\").");
            if (!root.TryGetProperty("version", out var version) || !version.TryGetInt32(out int v) || v < 1)
                throw new InvalidDataException("The Blender scene has no valid version.");
            if (v > Version)
                throw new InvalidDataException($"Blender scene version {v} is newer than this Vanta supports ({Version}).");

            var warnings = new List<string>();
            var origin = root.TryGetProperty("origin", out var originElement) && TryVector3(originElement, out var o) ? o : Vector3.Zero;

            if (!root.TryGetProperty("scope", out var scopeElement) || scopeElement.ValueKind != JsonValueKind.Array)
                throw new InvalidDataException("The Blender scene must contain the exported \"scope\" key list.");
            if (scopeElement.GetArrayLength() > MaxPlacements)
                throw new InvalidDataException($"The scope lists more than {MaxPlacements} keys.");
            var scope = new List<string>();
            var scopeSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in scopeElement.EnumerateArray())
            {
                string key = item.ValueKind == JsonValueKind.String ? item.GetString() : null;
                if (key == null || !MapEditProject.IsValidKey(key))
                    throw new InvalidDataException($"The scope contains an invalid key: {item.GetRawText()}.");
                if (scopeSet.Add(MapEditProject.CanonicalKey(key)))
                    scope.Add(key);
            }

            if (!root.TryGetProperty("placements", out var placementsElement) || placementsElement.ValueKind != JsonValueKind.Array)
                throw new InvalidDataException("The Blender scene must contain a placements array.");
            if (placementsElement.GetArrayLength() > MaxPlacements)
                throw new InvalidDataException($"The Blender scene holds more than {MaxPlacements} placements.");
            var entries = new List<MapBlenderSceneEntry>();
            int index = 0;
            foreach (var item in placementsElement.EnumerateArray())
            {
                index++;
                if (TryEntry(item, out var entry, out string problem))
                {
                    if (entry.Key != null && !MapEditProject.IsValidKey(entry.Key))
                    {
                        warnings.Add($"Objeto {index} ({entry.Name}): chave inválida, tratado como novo.");
                        entry = entry with { Key = null };
                    }
                    entries.Add(entry);
                }
                else
                {
                    warnings.Add($"Objeto {index} ignorado: {problem}");
                }
            }
            return new MapBlenderSceneDocument(origin, scope, entries, warnings);
        }
    }

    /// <summary>
    /// Compares the Blender result with the project. current(key) returns the placement as the project has it now
    /// (base map or edit), or null when it no longer exists. newKey creates keys for additions.
    /// </summary>
    public static MapSceneDiff Compute(MapBlenderSceneDocument document, Func<string, MapEditPlacement> current, Func<string> newKey)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(newKey);
        var warnings = new List<string>(document.Warnings);
        var changes = new List<MapSceneChange>();
        int unchanged = 0;
        var scope = new HashSet<string>(document.Scope.Select(MapEditProject.CanonicalKey), StringComparer.OrdinalIgnoreCase);
        var additions = new List<MapBlenderSceneEntry>();
        var byKey = new Dictionary<string, List<MapBlenderSceneEntry>>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in document.Entries)
        {
            if (entry.Key == null)
            {
                additions.Add(entry);
                continue;
            }
            string key = MapEditProject.CanonicalKey(entry.Key);
            if (!scope.Contains(key))
            {
                warnings.Add($"{entry.Name}: a chave {entry.Key} não foi exportada nesta cena; entra como objeto novo.");
                additions.Add(entry);
                continue;
            }
            if (!byKey.TryGetValue(key, out var list))
                byKey.Add(key, list = new());
            list.Add(entry);
        }

        foreach (string scopeKey in document.Scope)
        {
            string key = MapEditProject.CanonicalKey(scopeKey);
            var before = current(scopeKey);
            byKey.TryGetValue(key, out var entries);
            if (before == null)
            {
                if (entries != null)
                {
                    warnings.Add($"{scopeKey} não existe mais no projeto (excluído ou mapa diferente); a versão do Blender entra como objeto novo.");
                    additions.AddRange(entries);
                }
                continue;
            }
            if (entries == null)
            {
                changes.Add(new MapSceneChange(MapSceneChangeKind.Deleted, before, null));
                continue;
            }
            // A duplicate made in Blender keeps the custom properties: the copy closest to the project keeps the key.
            var keeper = entries.OrderBy(entry => Distance(before, entry)).First();
            foreach (var copy in entries.Where(entry => !ReferenceEquals(entry, keeper)))
                additions.Add(copy with { Key = null });
            if (!string.Equals(keeper.ModelId, before.ModelId, StringComparison.OrdinalIgnoreCase))
            {
                warnings.Add($"{before.Name}: o modelo mudou no Blender; o original é excluído e o novo modelo entra como objeto novo.");
                changes.Add(new MapSceneChange(MapSceneChangeKind.Deleted, before, null));
                additions.Add(keeper with { Key = null });
                continue;
            }
            if (SameTransform(before, keeper))
            {
                unchanged++;
                continue;
            }
            changes.Add(new MapSceneChange(MapSceneChangeKind.Moved, before,
                before with { Position = keeper.Position, Rotation = keeper.Rotation, Scale = keeper.Scale, Deleted = false }));
        }

        foreach (var entry in additions)
            changes.Add(new MapSceneChange(MapSceneChangeKind.Added, null,
                new MapEditPlacement(newKey(), entry.ModelId, entry.Name, entry.Position, entry.Rotation, entry.Scale, false)));
        return new MapSceneDiff(changes, unchanged, warnings);
    }

    /// <summary>One human-readable line per change, for the preview dialog.</summary>
    public static IEnumerable<string> Describe(MapSceneDiff diff)
    {
        foreach (var change in diff.Changes)
        {
            switch (change.Kind)
            {
                case MapSceneChangeKind.Moved:
                    float moved = Vector3.Distance(change.Before.Position, change.After.Position);
                    yield return string.Create(CultureInfo.InvariantCulture,
                        $"Movido     {change.Before.Name ?? change.Before.ModelId}  ({change.Before.Key})  {moved:0.###} m");
                    break;
                case MapSceneChangeKind.Added:
                    var p = change.After.Position;
                    yield return string.Create(CultureInfo.InvariantCulture,
                        $"Adicionado {change.After.Name ?? change.After.ModelId}  {change.After.ModelId}  em {p.X:0.##}, {p.Y:0.##}, {p.Z:0.##}");
                    break;
                case MapSceneChangeKind.Deleted:
                    yield return $"Excluído   {change.Before.Name ?? change.Before.ModelId}  ({change.Before.Key})";
                    break;
            }
        }
    }

    internal static bool SameTransform(MapEditPlacement before, MapBlenderSceneEntry after) =>
        Vector3.Distance(before.Position, after.Position) <= PositionTolerance
        && 1f - MathF.Abs(Quaternion.Dot(Quaternion.Normalize(before.Rotation), Quaternion.Normalize(after.Rotation))) <= RotationTolerance
        && Vector3.Distance(before.Scale, after.Scale) <= ScaleTolerance;

    private static float Distance(MapEditPlacement before, MapBlenderSceneEntry entry) =>
        Vector3.Distance(before.Position, entry.Position)
        + (1f - MathF.Abs(Quaternion.Dot(Quaternion.Normalize(before.Rotation), Quaternion.Normalize(entry.Rotation))))
        + Vector3.Distance(before.Scale, entry.Scale);

    private static bool TryEntry(JsonElement item, out MapBlenderSceneEntry entry, out string problem)
    {
        entry = null;
        problem = null;
        if (item.ValueKind != JsonValueKind.Object)
        {
            problem = "não é um objeto JSON.";
            return false;
        }
        string key = item.TryGetProperty("key", out var k) && k.ValueKind == JsonValueKind.String && k.GetString() is { Length: > 0 } s ? s : null;
        string model = item.TryGetProperty("modelId", out var m) && m.ValueKind == JsonValueKind.String ? m.GetString() : null;
        string name = item.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null;
        if (name != null)
        {
            name = new string(name.Where(c => !char.IsControl(c)).ToArray()).Trim();
            if (name.Length > 128)
                name = name[..128];
        }
        if (model == null || !MapEditProject.IsValidModelId(model))
        {
            problem = $"modelId ausente ou inválido ({name ?? "sem nome"}).";
            return false;
        }
        if (!item.TryGetProperty("position", out var pe) || !TryVector3(pe, out var position)
            || !item.TryGetProperty("rotation", out var re) || !TryQuaternion(re, out var rotation)
            || !item.TryGetProperty("scale", out var se) || !TryVector3(se, out var scale))
        {
            problem = $"posição, rotação ou escala inválida ({name ?? model}).";
            return false;
        }
        if (scale.X == 0f || scale.Y == 0f || scale.Z == 0f)
        {
            problem = $"escala zero ({name ?? model}).";
            return false;
        }
        entry = new MapBlenderSceneEntry(key, model, string.IsNullOrEmpty(name) ? null : name, position, rotation, scale);
        return true;
    }

    private static bool TryVector3(JsonElement element, out Vector3 value)
    {
        value = default;
        if (!TryFloats(element, 3, out var f))
            return false;
        value = new Vector3(f[0], f[1], f[2]);
        return true;
    }

    private static bool TryQuaternion(JsonElement element, out Quaternion value)
    {
        value = default;
        if (!TryFloats(element, 4, out var f))
            return false;
        value = new Quaternion(f[0], f[1], f[2], f[3]);
        float length = value.LengthSquared();
        if (!(length > 1e-12f) || !float.IsFinite(length))
            return false;
        value = Quaternion.Normalize(value);
        return true;
    }

    private static bool TryFloats(JsonElement element, int count, out float[] values)
    {
        values = null;
        if (element.ValueKind != JsonValueKind.Array || element.GetArrayLength() != count)
            return false;
        values = new float[count];
        int i = 0;
        foreach (var item in element.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Number || !item.TryGetDouble(out double d))
                return false;
            float f = (float)d;
            if (!float.IsFinite(f) || MathF.Abs(f) > MapSceneText.MaxCoordinate)
                return false;
            values[i++] = f;
        }
        return true;
    }

    private static void WriteFloats(Utf8JsonWriter json, string name, params float[] values)
    {
        json.WriteStartArray(name);
        foreach (float value in values)
            json.WriteNumberValue(value);
        json.WriteEndArray();
    }
}
