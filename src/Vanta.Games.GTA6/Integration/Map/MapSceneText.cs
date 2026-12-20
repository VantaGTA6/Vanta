using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;

namespace Vanta.Games.GTA6.Integration.Map;

public sealed record MapSceneTextObject(string ModelId, string Name, Vector3 Position, Quaternion Rotation, Vector3 Scale);

/// <summary>A parsed scene text. Object positions are relative to the anchor (absolute when Anchor is null).</summary>
public sealed record MapSceneTextDocument(Vector3? Anchor, IReadOnlyList<MapSceneTextObject> Objects, int SkippedLines);

/// <summary>
/// Shareable plain-text form of a group of placements, for the clipboard and for chat.
/// <code>
/// vanta-scene 1
/// @ ax ay az
/// o modelId px py pz qx qy qz qw sx sy sz [name]
/// </code>
/// One object per line, positions relative to the "@" anchor (the first object's world position when copied).
/// Model IDs and names are percent-encoded where they contain '%', whitespace or control characters.
/// Reading is line-tolerant: text before the header, blank lines, "#" comments, code fences and CR/LF variants are
/// ignored; unknown or malformed lines after the header are skipped and counted. Size is capped.
/// </summary>
public static class MapSceneText
{
    public const string Header = "vanta-scene";
    public const int Version = 1;
    public const int MaxTextLength = 256 * 1024;
    public const int MaxLineLength = 1024;
    public const int MaxObjects = 1000;
    public const int MaxNameLength = 128;
    /// <summary>Largest accepted coordinate magnitude (metres); far beyond the playable map.</summary>
    public const float MaxCoordinate = 1_000_000f;

    public static string Write(IReadOnlyList<MapEditPlacement> placements)
    {
        ArgumentNullException.ThrowIfNull(placements);
        if (placements.Count == 0)
            throw new ArgumentException("Nothing to copy.", nameof(placements));
        if (placements.Count > MaxObjects)
            throw new InvalidDataException($"A scene text holds at most {MaxObjects} objects.");
        var anchor = placements[0].Position;
        var text = new StringBuilder();
        text.Append(Header).Append(' ').Append(Version.ToString(CultureInfo.InvariantCulture)).Append('\n');
        text.Append("@ ").Append(F(anchor.X)).Append(' ').Append(F(anchor.Y)).Append(' ').Append(F(anchor.Z)).Append('\n');
        foreach (var placement in placements)
        {
            var p = placement.Position - anchor;
            var q = placement.Rotation;
            var s = placement.Scale;
            text.Append("o ").Append(Escape(placement.ModelId));
            foreach (float value in (ReadOnlySpan<float>)[p.X, p.Y, p.Z, q.X, q.Y, q.Z, q.W, s.X, s.Y, s.Z])
                text.Append(' ').Append(F(value));
            string name = CleanName(placement.Name);
            if (!string.IsNullOrEmpty(name) && !string.Equals(name, placement.ModelId, StringComparison.Ordinal))
                text.Append(' ').Append(Escape(name));
            text.Append('\n');
        }
        if (text.Length > MaxTextLength)
            throw new InvalidDataException($"The scene text exceeds {MaxTextLength / 1024} KiB.");
        return text.ToString();
    }

    public static MapSceneTextDocument Parse(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new InvalidDataException("The clipboard has no scene text.");
        if (text.Length > MaxTextLength)
            throw new InvalidDataException($"Scene text is limited to {MaxTextLength / 1024} KiB.");

        var objects = new List<MapSceneTextObject>();
        Vector3? anchor = null;
        bool headerFound = false;
        int skipped = 0;
        foreach (string rawLine in text.Split('\n'))
        {
            string line = rawLine.Trim();
            if (!headerFound)
            {
                // Accept text around the block, e.g. a chat message with the scene in the middle.
                if (TryReadHeader(line, out int version))
                {
                    if (version > Version)
                        throw new InvalidDataException($"Scene text version {version} is newer than this Vanta supports ({Version}).");
                    headerFound = true;
                }
                continue;
            }
            if (line.Length == 0 || line[0] == '#' || line.StartsWith("```", StringComparison.Ordinal))
                continue;
            if (line.Length > MaxLineLength)
            {
                skipped++;
                continue;
            }
            var tokens = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            switch (tokens[0])
            {
                case "@" when anchor == null && tokens.Length >= 4 && TryVector(tokens, 1, out var a):
                    anchor = a;
                    break;
                case "o" when tokens.Length >= 12 && TryObject(tokens, out var item):
                    if (objects.Count == MaxObjects)
                        throw new InvalidDataException($"Scene text is limited to {MaxObjects} objects.");
                    objects.Add(item);
                    break;
                default:
                    skipped++;
                    break;
            }
        }
        if (!headerFound)
            throw new InvalidDataException($"The text is not a Vanta scene (no \"{Header} {Version}\" line).");
        if (objects.Count == 0)
            throw new InvalidDataException("The scene text has no valid objects.");
        return new MapSceneTextDocument(anchor, objects, skipped);
    }

    private static bool TryReadHeader(string line, out int version)
    {
        version = 0;
        var tokens = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
        return tokens.Length >= 2 && tokens[0] == Header
            && int.TryParse(tokens[1], NumberStyles.None, CultureInfo.InvariantCulture, out version) && version >= 1;
    }

    private static bool TryObject(string[] tokens, out MapSceneTextObject item)
    {
        item = null;
        string model = Unescape(tokens[1]);
        if (model == null || !MapEditProject.IsValidModelId(model))
            return false;
        Span<float> v = stackalloc float[10];
        for (int i = 0; i < v.Length; i++)
            if (!TryFloat(tokens[2 + i], out v[i]))
                return false;
        var position = new Vector3(v[0], v[1], v[2]);
        var rotation = new Quaternion(v[3], v[4], v[5], v[6]);
        var scale = new Vector3(v[7], v[8], v[9]);
        float rotationLength = rotation.LengthSquared();
        if (!(rotationLength > 1e-12f) || !float.IsFinite(rotationLength) || !InRange(position)
            || !InRange(scale) || scale.X == 0f || scale.Y == 0f || scale.Z == 0f)
            return false;
        string name = tokens.Length > 12 ? CleanName(Unescape(string.Join(' ', tokens.Skip(12)))) : null;
        item = new MapSceneTextObject(model, string.IsNullOrEmpty(name) ? null : name, position, Quaternion.Normalize(rotation), scale);
        return true;
    }

    private static bool TryVector(string[] tokens, int start, out Vector3 value)
    {
        value = default;
        if (!TryFloat(tokens[start], out float x) || !TryFloat(tokens[start + 1], out float y) || !TryFloat(tokens[start + 2], out float z))
            return false;
        value = new Vector3(x, y, z);
        return InRange(value);
    }

    private static bool TryFloat(string token, out float value) =>
        float.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && float.IsFinite(value);

    private static bool InRange(Vector3 v) =>
        MathF.Abs(v.X) <= MaxCoordinate && MathF.Abs(v.Y) <= MaxCoordinate && MathF.Abs(v.Z) <= MaxCoordinate;

    private static string F(float value) => value.ToString("R", CultureInfo.InvariantCulture);

    private static string CleanName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return null;
        name = new string(name.Where(c => !char.IsControl(c)).ToArray()).Trim();
        return name.Length > MaxNameLength ? name[..MaxNameLength] : name;
    }

    internal static string Escape(string value)
    {
        var text = new StringBuilder(value.Length);
        foreach (char c in value)
        {
            if ((char.IsWhiteSpace(c) || char.IsControl(c)) && c > '\u00FF')
                text.Append('_');
            else if (c == '%' || char.IsWhiteSpace(c) || char.IsControl(c))
                text.Append('%').Append(((int)c).ToString("X2", CultureInfo.InvariantCulture));
            else
                text.Append(c);
        }
        return text.ToString();
    }

    /// <summary>Decodes %XX escapes (two hex digits, code points below 256). Returns null for a malformed escape.</summary>
    internal static string Unescape(string value)
    {
        if (!value.Contains('%'))
            return value;
        var text = new StringBuilder(value.Length);
        for (int i = 0; i < value.Length; i++)
        {
            if (value[i] != '%')
            {
                text.Append(value[i]);
                continue;
            }
            if (i + 2 >= value.Length || !int.TryParse(value.AsSpan(i + 1, 2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int code))
                return null;
            text.Append((char)code);
            i += 2;
        }
        return text.ToString();
    }
}
