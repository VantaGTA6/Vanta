using System;
using System.IO;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6.Integration.Names;

/// <summary>
/// Feature 02: carrega names.json do SixNG e o cache local de nomes aprendidos dos arquivos do proprio usuario
/// (<see cref="LocalNameCache"/>), mesclados. Sem nenhum dos dois, Dictionary fica null.
/// </summary>
public sealed class NamesIntegration : IGta6Integration
{
    public string Name => "Names";

    /// <summary>Pasta dos dumps; padrao: variavel SIXNG_DUMPS.</summary>
    public string DumpsDir { get; set; } = Environment.GetEnvironmentVariable("SIXNG_DUMPS");

    /// <summary>Arquivo do cache local; null = <see cref="LocalNameCache.DefaultPath"/>.</summary>
    public string CachePath { get; set; }

    public static NameDictionary Dictionary { get; private set; }

    /// <summary>Nomes aprendidos dos arquivos do usuario (sempre carregado; vazio se o cache nao existe).</summary>
    public static LocalNameCache LocalCache { get; private set; }

    public void Register(Rpf9FileManager manager)
    {
        LocalCache = LocalNameCache.Load(CachePath);
        if (!string.IsNullOrEmpty(DumpsDir))
        {
            var path = Path.Combine(DumpsDir, "names.json");
            if (File.Exists(path)) Dictionary = NameDictionary.Load(path);
        }
        if (LocalCache.Count > 0)
        {
            Dictionary ??= NameDictionary.Empty();
            Dictionary.Merge(LocalCache);
            // the Explorer's Hash Lookup and JenkHash.ToString resolve through JenkIndex
            foreach (var (_, name, _) in LocalCache.Entries()) JenkIndex.Ensure(name, "GTA6");
        }
    }
}
