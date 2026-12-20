using System;
using System.IO;
using Vanta.Games.GTA6.Integration.Index;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6.Integration.Materials;

/// <summary>
/// Feature 03: carrega os bindings reais dos effects de <c>shader_effects.json</c> (<see cref="ShaderEffectsStep"/>),
/// achado por <see cref="IndexStore.Find"/>: a pasta de indice do Vanta primeiro, depois a pasta de dumps importada.
/// Sem o arquivo (ou com um arquivo invalido) Db nao muda (null no inicio) e o resolver antigo segue valendo.
/// </summary>
public sealed class MaterialsIntegration : IGta6Integration
{
    public string Name => "Materials";

    public string DumpsDir { get; set; } = Environment.GetEnvironmentVariable("SIXNG_DUMPS");

    public static EffectBindingsDb Db { get; private set; }

    /// <summary>Why the last Register did not load a table (no file, or the error reading it); null when it loaded.</summary>
    public static string LoadError { get; private set; }

    /// <summary>Explicit file to load instead of searching the index folders (tests, tools).</summary>
    public string FilePath { get; set; }

    public void Register(Rpf9FileManager manager)
    {
        string path = FilePath ?? IndexStore.Find(ShaderEffectsStep.FileName, DumpsDir);
        // the dumps folder itself holds the file in the older layout
        if (path == null && !string.IsNullOrEmpty(DumpsDir) && File.Exists(Path.Combine(DumpsDir, ShaderEffectsStep.FileName)))
            path = Path.Combine(DumpsDir, ShaderEffectsStep.FileName);
        if (path == null || !File.Exists(path))
        {
            LoadError = ShaderEffectsStep.FileName + " not found";
            return;
        }
        try
        {
            Db = EffectBindingsDb.Load(path, NamesIntegration.Dictionary);
            LoadError = null;
        }
        catch (Exception ex)
        {
            // a damaged table must not stop the other integrations; the old resolver stays in use
            LoadError = $"{Path.GetFileName(path)}: {ex.GetType().Name}: {ex.Message}";
        }
    }

    /// <summary>
    /// Slots por papel, como chaves de ShaderSamplers: <paramref name="effectHash"/> = u32 em +0 do registro de shader,
    /// <paramref name="recordParamHashes"/> = hashes de parametro do registro (ShaderRecordReader). Todos -1 se o effect for desconhecido.
    /// </summary>
    public static MaterialRoles.Slots ResolveSlots(uint effectHash, System.Collections.Generic.IReadOnlyList<uint> recordParamHashes) =>
        MaterialRoles.Resolve(Db?.Find(effectHash), recordParamHashes);
}
