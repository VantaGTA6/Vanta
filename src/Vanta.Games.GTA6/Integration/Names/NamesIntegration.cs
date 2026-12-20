using System;
using System.IO;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.Integration.Index;
using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6.Integration.Names;

/// <summary>
/// Feature 02: loads the hash-name dictionary that Vanta's index builds from the game files (<see cref="NamesStep"/>,
/// <c>names.json</c> in the index folder) and merges the local cache of names learned from the user's own files
/// (<see cref="LocalNameCache"/>). An imported names.json (dumps folder) is only a fallback. With neither, Dictionary is null.
/// </summary>
public sealed class NamesIntegration : IGta6Integration
{
    public string Name => "Names";

    /// <summary>Optional imported dumps folder (fallback source of names.json); default: SIXNG_DUMPS variable.</summary>
    public string DumpsDir { get; set; } = Environment.GetEnvironmentVariable("SIXNG_DUMPS");

    /// <summary>Arquivo do cache local; null = <see cref="LocalNameCache.DefaultPath"/>.</summary>
    public string CachePath { get; set; }

    public static NameDictionary Dictionary { get; private set; }

    /// <summary>Path of the names.json that was loaded (null when none).</summary>
    public static string LoadedFrom { get; private set; }

    /// <summary>Nomes aprendidos dos arquivos do usuario (sempre carregado; vazio se o cache nao existe).</summary>
    public static LocalNameCache LocalCache { get; private set; }

    /// <summary>names.json to load: Vanta's index folder first, then imported index folders, then the dumps folder.</summary>
    public static string FindNames(string dumpsDir)
    {
        var path = IndexStore.Find(NamesStep.FileName, dumpsDir);
        if (path != null) return path;
        if (string.IsNullOrEmpty(dumpsDir)) return null;
        var dumped = Path.Combine(dumpsDir, NamesStep.FileName);
        return File.Exists(dumped) ? dumped : null;
    }

    public void Register(Rpf9FileManager manager)
    {
        Dictionary = null;
        LoadedFrom = null;
        LocalCache = LocalNameCache.Load(CachePath);
        string path = null;
        try
        {
            path = FindNames(DumpsDir);
            if (path != null)
            {
                Dictionary = NameDictionary.Load(path);
                LoadedFrom = path;
            }
        }
        catch (Exception ex)
        {
            // A damaged names.json must not stop the other features; names then come from the local cache only.
            Dictionary = null;
            Vanta.Core.Engine.Console.Write("Names", $"Name dictionary not loaded ({path}): {ex.Message}");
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
