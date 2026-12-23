using System;
using System.IO;
using Vanta.Games.GTA6.Integration.Index;
using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6.Integration.Map;

/// <summary>
/// Map data for the World Editor (placements, batches, LOD links, interiors, sector grid): the "map" folder Vanta
/// builds in its index folder (see <see cref="Build.MapDataStep"/>), else one imported from an optional dumps folder.
/// Without either, nothing happens (Dump stays null). Streaming itself is in GTA6Map.StreamingUpdate.
/// </summary>
public sealed class MapIntegration : IGta6Integration
{
    public string Name => "Map";

    /// <summary>Optional dumps folder (the one that contains "map"), imported only when Vanta's own is missing.</summary>
    public string DumpsDir { get; set; } = Environment.GetEnvironmentVariable("SIXNG_DUMPS");

    public static MapDump Dump { get; private set; }

    /// <summary>The map folder to read: Vanta's index folder first, then the dumps folder; null if neither has one.</summary>
    public static string FindMapDir(string dumpsDir)
    {
        foreach (var root in new[] { IndexStore.Folder, dumpsDir })
        {
            if (string.IsNullOrEmpty(root)) continue;
            var dir = Path.Combine(root, "map");
            if (File.Exists(Path.Combine(dir, "placements", "levels", "index.jsonl"))) return dir;
        }
        return null;
    }

    public void Register(Rpf9FileManager manager)
    {
        Dump = null;
        try
        {
            if (FindMapDir(DumpsDir) is { } dir) Dump = new MapDump(dir);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Dump = null;
        }
    }
}
