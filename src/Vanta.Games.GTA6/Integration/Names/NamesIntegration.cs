using System;
using System.IO;
using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6.Integration.Names;

/// <summary>Feature 02: carrega names.json do SixNG. Sem o arquivo, nao faz nada (Dictionary fica null).</summary>
public sealed class NamesIntegration : IGta6Integration
{
    public string Name => "Names";

    /// <summary>Pasta dos dumps; padrao: variavel SIXNG_DUMPS.</summary>
    public string DumpsDir { get; set; } = Environment.GetEnvironmentVariable("SIXNG_DUMPS");

    public static NameDictionary Dictionary { get; private set; }

    public void Register(Rpf9FileManager manager)
    {
        if (string.IsNullOrEmpty(DumpsDir)) return;
        var path = Path.Combine(DumpsDir, "names.json");
        if (File.Exists(path)) Dictionary = NameDictionary.Load(path);
    }
}
