using System;
using System.IO;
using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6.Integration.Map;

/// <summary>
/// Feature 06: dumps de mapa do SixNG (placements, batches, lodlinks, interiors, sectorgrid).
/// Sem a pasta "map" dos dumps, nao faz nada (Dump fica null). O streaming em si fica em
/// GTA6Map.StreamingUpdate.
/// </summary>
public sealed class MapIntegration : IGta6Integration
{
    public string Name => "Map";

    /// <summary>Pasta dos dumps (a que contem "map"); padrao: variavel SIXNG_DUMPS.</summary>
    public string DumpsDir { get; set; } = Environment.GetEnvironmentVariable("SIXNG_DUMPS");

    public static MapDump Dump { get; private set; }

    public void Register(Rpf9FileManager manager)
    {
        if (string.IsNullOrEmpty(DumpsDir)) return;
        var dir = Path.Combine(DumpsDir, "map");
        if (Directory.Exists(dir)) Dump = new MapDump(dir);
    }
}
