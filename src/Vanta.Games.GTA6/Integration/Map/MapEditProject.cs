using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;

namespace Vanta.Games.GTA6.Integration.Map;

public sealed record MapEditPlacement(
    string Key, string ModelId, string Name, Vector3 Position, Quaternion Rotation, Vector3 Scale, bool Deleted);

public sealed record MapEditProjectSnapshot(MapEditPlacement[] Placements, string[] TerrainPreviewPaths);

/// <summary>Reads and writes local placement overrides and explicit authored terrain references independently from the source map.</summary>
public static class MapEditProject
{
    private const int PlacementVersion = 1;
    private const int TerrainVersion = 2;
    internal const int MaxTerrainPreviews = 64;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public static MapEditPlacement[] Load(string path)
    {
        var snapshot = LoadComplete(path);
        if (snapshot.TerrainPreviewPaths.Length != 0)
            throw new InvalidDataException("This project contains authored terrain; use LoadComplete to preserve its references.");
        return snapshot.Placements;
    }

    public static MapEditProjectSnapshot LoadComplete(string path)
    {
        path = Path.GetFullPath(path);
        // Allow Windows to reopen the destination while atomically replacing the project.
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        ProjectDocument document;
        try
        {
            document = JsonSerializer.Deserialize<ProjectDocument>(file, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Invalid map edit project JSON: {ex.Message}", ex);
        }

        if (document?.Placements == null)
            throw new InvalidDataException("The map edit project must contain a placements array.");
        if (document.Version != PlacementVersion && document.Version != TerrainVersion)
            throw new InvalidDataException($"Map edit project version {document.Version} is unsupported.");
        if (document.Version == PlacementVersion && document.TerrainPreviews != null ||
            document.Version == TerrainVersion && document.TerrainPreviews is not { Length: > 0 })
            throw new InvalidDataException($"Map edit project version {document.Version} has invalid terrainPreview references.");
        var terrainPaths = ValidateTerrainPaths(path, document.TerrainPreviews ?? []);

        var placements = new MapEditPlacement[document.Placements.Length];
        for (int i = 0; i < placements.Length; i++)
        {
            var item = document.Placements[i];
            if (item?.Position?.Length != 3 || item.Rotation?.Length != 4 || item.Scale?.Length != 3)
                throw new InvalidDataException($"Placement {i + 1} must have a 3-component position, a 4-component rotation and a 3-component scale.");
            placements[i] = new MapEditPlacement(item.Key, item.ModelId, item.Name,
                new Vector3(item.Position[0], item.Position[1], item.Position[2]),
                new Quaternion(item.Rotation[0], item.Rotation[1], item.Rotation[2], item.Rotation[3]),
                new Vector3(item.Scale[0], item.Scale[1], item.Scale[2]), item.Deleted);
        }
        Validate(placements);
        return new MapEditProjectSnapshot(placements, terrainPaths);
    }

    public static void Save(string path, IEnumerable<MapEditPlacement> placements) => Save(path, placements, []);

    public static void Save(string path, IEnumerable<MapEditPlacement> placements, IEnumerable<string> terrainPreviewPaths)
    {
        ArgumentNullException.ThrowIfNull(placements);
        var snapshot = placements.ToArray();
        Validate(snapshot);
        string target = Path.GetFullPath(path);
        ArgumentNullException.ThrowIfNull(terrainPreviewPaths);
        var terrainReferences = ValidateTerrainPaths(target, terrainPreviewPaths.Take(MaxTerrainPreviews + 1).ToArray())
            .Select(reference => Path.GetRelativePath(Path.GetDirectoryName(target)!, reference).Replace('\\', '/')).ToArray();
        string temporary = Path.Combine(Path.GetDirectoryName(target)!, $".vanta-map-{Guid.NewGuid():N}.tmp");
        bool temporaryCreated = false;
        try
        {
            using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                temporaryCreated = true;
                WriteProject(file, snapshot, terrainReferences);
                file.Flush(flushToDisk: true);
            }
            // The previous version is kept as <project>.bak (one generation) before it is replaced.
            WriteBackup(target);
            if (OperatingSystem.IsWindows())
            {
                try { File.Move(temporary, target); }
                catch (IOException) when (File.Exists(target))
                {
                    // MoveFileEx cannot overwrite a file held by a reader on Windows.
                    // ReplaceFile preserves that reader's existing snapshot.
                    File.Replace(temporary, target, destinationBackupFileName: null);
                }
            }
            else
            {
                File.Move(temporary, target, overwrite: true);
            }
            temporaryCreated = false;
        }
        finally
        {
            if (temporaryCreated)
            {
                try { File.Delete(temporary); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }

    /// <summary>
    /// Copies the current project to its .bak. Best effort: a backup that cannot be written (for example a .bak held
    /// open without delete sharing) never blocks the save itself.
    /// </summary>
    private static void WriteBackup(string target)
    {
        if (!File.Exists(target))
            return;
        string backup = BackupPath(target);
        string temporary = Path.Combine(Path.GetDirectoryName(target)!, $".vanta-map-{Guid.NewGuid():N}.bak.tmp");
        try
        {
            File.Copy(target, temporary, overwrite: false);
            try { File.Move(temporary, backup, overwrite: true); }
            catch (IOException) when (OperatingSystem.IsWindows() && File.Exists(backup))
            {
                File.Replace(temporary, backup, destinationBackupFileName: null);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
        finally
        {
            try { File.Delete(temporary); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    /// <summary>Where <see cref="Save(string, IEnumerable{MapEditPlacement}, IEnumerable{string})"/> keeps the previous version.</summary>
    public static string BackupPath(string projectPath) => Path.GetFullPath(projectPath) + ".bak";

    private static void WriteProject(Stream file, MapEditPlacement[] placements, string[] terrainReferences)
    {
        using var json = new Utf8JsonWriter(file, new JsonWriterOptions { Indented = true });
        json.WriteStartObject();
        json.WriteNumber("version", terrainReferences.Length == 0 ? PlacementVersion : TerrainVersion);
        json.WriteStartArray("placements");
        foreach (var placement in placements)
        {
            json.WriteStartObject();
            json.WriteString("key", placement.Key);
            json.WriteString("modelId", placement.ModelId);
            json.WriteString("name", placement.Name);
            WriteVector(json, "position", placement.Position);
            json.WriteStartArray("rotation");
            json.WriteNumberValue(placement.Rotation.X);
            json.WriteNumberValue(placement.Rotation.Y);
            json.WriteNumberValue(placement.Rotation.Z);
            json.WriteNumberValue(placement.Rotation.W);
            json.WriteEndArray();
            WriteVector(json, "scale", placement.Scale);
            json.WriteBoolean("deleted", placement.Deleted);
            json.WriteEndObject();
            if (json.BytesPending >= 64 * 1024)
                json.Flush();
        }
        json.WriteEndArray();
        if (terrainReferences.Length != 0)
        {
            json.WriteStartArray("terrainPreviews");
            foreach (string reference in terrainReferences)
                json.WriteStringValue(reference);
            json.WriteEndArray();
        }
        json.WriteEndObject();
        json.Flush();
    }

    internal static string ResolveTerrainPath(string path, string baseDirectory)
    {
        if (string.IsNullOrWhiteSpace(path) || path.Length > 1024 ||
            path.Any(char.IsControl) || path.IndexOfAny(['*', '?', '"', '<', '>', '|']) >= 0 ||
            path.StartsWith(@"\\", StringComparison.Ordinal) || path.StartsWith("//", StringComparison.Ordinal) ||
            (path.Contains(':') && !(OperatingSystem.IsWindows() && path.Length >= 3 &&
                char.IsAsciiLetter(path[0]) && path[1] == ':' && path.LastIndexOf(':') == 1 &&
                (path[2] == '\\' || path[2] == '/'))) ||
            (Path.IsPathRooted(path) && !Path.IsPathFullyQualified(path)))
            throw new InvalidDataException("Terrain preview reference must be a local document path.");
        string full;
        try { full = Path.GetFullPath(path, baseDirectory); }
        catch (ArgumentException ex) { throw new InvalidDataException("Invalid terrain preview reference path.", ex); }
        if (full.StartsWith(@"\\", StringComparison.Ordinal) || full.StartsWith("//", StringComparison.Ordinal) ||
            !full.EndsWith(".vanta-terrain.json", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Terrain preview reference must identify a local .vanta-terrain.json document.");
        return full;
    }

    private static string[] ValidateTerrainPaths(string projectPath, string[] references)
    {
        if (references.Length > MaxTerrainPreviews)
            throw new InvalidDataException($"A project may reference at most {MaxTerrainPreviews} authored terrain previews.");
        var resolved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string directory = Path.GetDirectoryName(projectPath)!;
        var paths = new string[references.Length];
        for (int i = 0; i < paths.Length; i++)
        {
            paths[i] = ResolveTerrainPath(references[i], directory);
            if (!resolved.Add(paths[i]))
                throw new InvalidDataException($"Duplicate terrain preview reference '{references[i]}'.");
        }
        return paths;
    }

    private static void WriteVector(Utf8JsonWriter json, string property, Vector3 value)
    {
        json.WriteStartArray(property);
        json.WriteNumberValue(value.X);
        json.WriteNumberValue(value.Y);
        json.WriteNumberValue(value.Z);
        json.WriteEndArray();
    }

    private static void Validate(MapEditPlacement[] placements)
    {
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < placements.Length; i++)
        {
            var item = placements[i];
            if (item == null || !IsValidKey(item.Key))
                throw new InvalidDataException($"Placement {i + 1} has an invalid key. Expected archive@hex#index or new:guid in N format.");
            if (!keys.Add(CanonicalKey(item.Key)))
                throw new InvalidDataException($"Duplicate placement key '{item.Key}'.");
            if (!IsValidModelId(item.ModelId, allowMember: true))
                throw new InvalidDataException($"Placement '{item.Key}' has an invalid model ID. Expected archive@hex with an optional #member.");
            if (!IsFinite(item.Position) || !IsFinite(item.Scale))
                throw new InvalidDataException($"Placement '{item.Key}' must have finite position and scale components.");
            float rotationLength = item.Rotation.LengthSquared();
            if (!(rotationLength > 0f && float.IsFinite(rotationLength)))
                throw new InvalidDataException($"Placement '{item.Key}' must have a finite, nonzero rotation quaternion.");
        }
    }

    internal static string CanonicalKey(string key)
    {
        // Source indices are numbers; a different decimal spelling is not another entity.
        // Keep the original key in the JSON for existing documents with a single alias.
        if (key.StartsWith("new:", StringComparison.Ordinal))
            return key;
        int separator = key.IndexOf('#');
        int index = int.Parse(key.AsSpan(separator + 1), NumberStyles.None, CultureInfo.InvariantCulture);
        return key[..(separator + 1)] + index.ToString(CultureInfo.InvariantCulture);
    }

    internal static bool IsValidKey(string key)
    {
        if (string.IsNullOrEmpty(key))
            return false;
        if (key.StartsWith("new:", StringComparison.Ordinal))
            return key.Length == 36 && Guid.TryParseExact(key.AsSpan(4), "N", out _);

        int separator = key.IndexOf('#');
        if (separator <= 0 || !IsValidModelId(key[..separator], allowMember: false))
            return false;
        var index = key.AsSpan(separator + 1);
        foreach (char digit in index)
            if (!char.IsAsciiDigit(digit))
                return false;
        return int.TryParse(index, NumberStyles.None, CultureInfo.InvariantCulture, out _);
    }

    internal static bool IsValidModelId(string id, bool allowMember = true)
    {
        if (!GTA6MapFileCache.TryParseModelId(id, out string archive, out _, out string member))
            return false;

        int archiveEnd = archive.Length + 1;
        int separator = id.IndexOf('#', archiveEnd);
        if (separator >= 0 && (!allowMember || string.IsNullOrWhiteSpace(member) || member.Contains('#') || member.Any(char.IsControl)))
            return false;
        var hex = id.AsSpan(archiveEnd, (separator >= 0 ? separator : id.Length) - archiveEnd);
        foreach (char digit in hex)
            if (!char.IsAsciiHexDigit(digit))
                return false;

        if (!archive.EndsWith(".rpf", StringComparison.OrdinalIgnoreCase))
            return false;
        foreach (string part in archive.Split('/', '\\'))
        {
            if (string.IsNullOrEmpty(part) || part is "." or ".." || part.EndsWith(' ') || part.EndsWith('.')
                || part.IndexOfAny([':', '*', '?', '"', '<', '>', '|', '#']) >= 0 || part.Any(char.IsControl))
                return false;
        }
        return true;
    }

    private static bool IsFinite(Vector3 value) =>
        float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);

    private sealed class ProjectDocument
    {
        public required int Version { get; init; }
        public required PlacementDocument[] Placements { get; init; }
        public string[] TerrainPreviews { get; init; }
    }

    private sealed class PlacementDocument
    {
        public required string Key { get; init; }
        public required string ModelId { get; init; }
        public string Name { get; init; }
        public required float[] Position { get; init; }
        public required float[] Rotation { get; init; }
        public required float[] Scale { get; init; }
        public bool Deleted { get; init; }
    }
}
