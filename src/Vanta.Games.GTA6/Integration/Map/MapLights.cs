using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;

namespace Vanta.Games.GTA6.Integration.Map;

// Format read: `<dumps>/lights/<archive>/world.jsonl`, written by `sixng lights` (SixNG, GPL-3.0,
// crates/sixng-cli/src/main.rs `Cmd::Lights`; decoding in crates/sixng-core/src/lights.rs).
// Only the JSON is read; nothing here decodes game files.
//
// PROVISIONAL. SixNG's own notes: position, colour and direction are working; intensity, range,
// type, cone angles and time flags come from GTA V CLightAttr names and are "partial". The unit
// of intensity and whether the cone angles are half-angles are not verified here, so the viewer
// exposes an intensity multiplier. The time mask is a hex string in the export ("ffffff" = always on,
// "e0007f" = on 19:00-06:59).

/// <summary>One placed light from SixNG's world.jsonl (world space, Z up, metres).</summary>
public sealed class MapLight
{
    public Vector3 Position, Direction, Tangent, Extents;
    public Vector3 Colour; // linear 0..1 from the RRGGBB hex (sRGB is not assumed)
    public int Type; // 1 point, 2 spot, 4 capsule (SixNG)
    public float Intensity, Range, FalloffExponent, ConeInnerDeg, ConeOuterDeg;
    public uint TimeFlags; // per-hour on mask (24 bits); 0 = no mask
    public bool NightOnly;

    /// <summary>True when the light is on at <paramref name="hour"/> (0..23); lights without a mask are always on.</summary>
    public bool IsOnAt(int hour)
    {
        uint mask = TimeFlags & 0xFFFFFFu;
        return mask == 0 || (mask & (1u << Math.Clamp(hour, 0, 23))) != 0;
    }
}

/// <summary>World lights indexed in square cells for streaming.</summary>
public sealed class MapLightGrid
{
    public const float CellSize = 60f;

    readonly Dictionary<(int, int), List<MapLight>> _cells = new();

    public int Count { get; private set; }

    /// <summary>Lines skipped because they are not in world space (group-local interior lights) or are malformed.</summary>
    public int Skipped { get; private set; }

    public static string FindFile(string dumpsRoot, string archive = "levels")
    {
        if (string.IsNullOrEmpty(dumpsRoot)) return null;
        foreach (var root in new[] { dumpsRoot, Path.GetDirectoryName(dumpsRoot) })
        {
            if (string.IsNullOrEmpty(root)) continue;
            string path = Path.Combine(root, "lights", archive, "world.jsonl");
            if (File.Exists(path)) return path;
        }
        return null;
    }

    /// <summary>Reads world.jsonl, using the binary copy in <see cref="MapLightCache"/> when the JSON has not changed.
    /// The JSON is large (hundreds of thousands of lights, gigabytes), so its lines are parsed in parallel.</summary>
    public static MapLightGrid Load(string path)
    {
        string cachePath = null;
        try { cachePath = MapLightCache.PathFor(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { }
        if (cachePath != null && MapLightCache.TryRead(cachePath) is { } cached)
            return cached;
        var grid = ParseJsonl(path);
        if (cachePath != null)
            MapLightCache.TrySave(cachePath, grid);
        return grid;
    }

    static MapLightGrid ParseJsonl(string path)
    {
        var lights = new System.Collections.Concurrent.ConcurrentBag<List<MapLight>>();
        int skipped = 0;
        var options = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) };
        System.Threading.Tasks.Parallel.ForEach(File.ReadLines(path), options,
            () => new List<MapLight>(),
            (line, _, local) =>
            {
                if (string.IsNullOrWhiteSpace(line)) return local;
                MapLight light;
                try { light = Parse(line); }
                catch (Exception ex) when (ex is JsonException or FormatException or InvalidOperationException or KeyNotFoundException) { light = null; }
                if (light == null) System.Threading.Interlocked.Increment(ref skipped);
                else local.Add(light);
                return local;
            },
            local => lights.Add(local));
        var grid = new MapLightGrid { Skipped = skipped };
        // Keep a stable order (by position) so caches and queries do not depend on thread timing.
        var all = new List<MapLight>();
        foreach (var part in lights) all.AddRange(part);
        all.Sort((a, b) => a.Position.X != b.Position.X ? a.Position.X.CompareTo(b.Position.X)
            : a.Position.Y != b.Position.Y ? a.Position.Y.CompareTo(b.Position.Y) : a.Position.Z.CompareTo(b.Position.Z));
        foreach (var light in all) grid.Add(light);
        return grid;
    }

    /// <summary>Every light, cell by cell.</summary>
    public IEnumerable<MapLight> All()
    {
        foreach (var list in _cells.Values)
            foreach (var light in list)
                yield return light;
    }

    internal void SetSkipped(int skipped) => Skipped = skipped;

    public void Add(MapLight light)
    {
        var key = CellOf(light.Position);
        if (!_cells.TryGetValue(key, out var list)) _cells[key] = list = new List<MapLight>();
        list.Add(light);
        Count++;
    }

    static (int, int) CellOf(Vector3 p) => ((int)MathF.Floor(p.X / CellSize), (int)MathF.Floor(p.Y / CellSize));

    /// <summary>Lights within <paramref name="radius"/> of <paramref name="centre"/>.</summary>
    public void Query(Vector3 centre, float radius, List<MapLight> result)
    {
        var (cx0, cy0) = CellOf(centre - new Vector3(radius));
        var (cx1, cy1) = CellOf(centre + new Vector3(radius));
        float r2 = radius * radius;
        for (int x = cx0; x <= cx1; x++)
        for (int y = cy0; y <= cy1; y++)
        {
            if (!_cells.TryGetValue((x, y), out var list)) continue;
            foreach (var l in list)
                if (Vector3.DistanceSquared(l.Position, centre) <= r2)
                    result.Add(l);
        }
    }

    /// <summary>Parses one world.jsonl line; null for lights that are not in world space.</summary>
    public static MapLight Parse(string line)
    {
        using var doc = JsonDocument.Parse(line);
        var e = doc.RootElement;
        if (e.TryGetProperty("space", out var space) && space.GetString() != "world") return null;
        var light = new MapLight
        {
            Position = Vec3(e, "p") ?? throw new FormatException("no position"),
            Direction = Vec3(e, "dir") ?? -Vector3.UnitZ,
            Tangent = Vec3(e, "tangent") ?? Vector3.UnitX,
            Extents = Vec3(e, "extents") ?? Vector3.Zero,
            Colour = Hex(e, "colour"),
            Type = Int(e, "type"),
            Intensity = Float(e, "intensity"),
            Range = Float(e, "range"),
            FalloffExponent = Float(e, "falloff_exponent"),
            TimeFlags = TimeMask(e, "time_flags"),
            NightOnly = e.TryGetProperty("night_only", out var n) && n.ValueKind == JsonValueKind.True,
        };
        if (e.TryGetProperty("cone", out var cone) && cone.ValueKind == JsonValueKind.Array && cone.GetArrayLength() >= 2)
        {
            light.ConeInnerDeg = (float)cone[0].GetDouble();
            light.ConeOuterDeg = (float)cone[1].GetDouble();
        }
        if (!float.IsFinite(light.Position.X + light.Position.Y + light.Position.Z)) return null;
        return light;
    }

    static Vector3? Vec3(JsonElement e, string name)
    {
        if (!e.TryGetProperty(name, out var v) || v.ValueKind != JsonValueKind.Array || v.GetArrayLength() < 3) return null;
        return new Vector3((float)v[0].GetDouble(), (float)v[1].GetDouble(), (float)v[2].GetDouble());
    }

    static float Float(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? (float)v.GetDouble() : 0f;

    static int Int(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int i) ? i : 0;

    /// <summary>The 24-bit hour mask: SixNG writes it as a hex string ("ffffff"); a number is accepted too.</summary>
    static uint TimeMask(JsonElement e, string name)
    {
        if (!e.TryGetProperty(name, out var v)) return 0;
        if (v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out long n)) return (uint)Math.Clamp(n, 0, 0xFFFFFF);
        if (v.ValueKind == JsonValueKind.String && uint.TryParse(v.GetString().AsSpan().TrimStart('#'), NumberStyles.HexNumber,
                CultureInfo.InvariantCulture, out uint mask))
            return mask & 0xFFFFFFu;
        return 0;
    }

    static Vector3 Hex(JsonElement e, string name)
    {
        if (!e.TryGetProperty(name, out var v) || v.ValueKind != JsonValueKind.String) return Vector3.One;
        string s = v.GetString().TrimStart('#');
        if (s.Length < 6 || !uint.TryParse(s.AsSpan(0, 6), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint rgb)) return Vector3.One;
        return new Vector3((rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF) / 255f;
    }
}
