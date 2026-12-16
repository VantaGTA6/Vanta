using System;
using System.IO;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6.Integration.Materials;

/// <summary>Feature 03: carrega os bindings reais dos effects. Sem o arquivo, Db fica null e o resolver antigo segue valendo.</summary>
public sealed class MaterialsIntegration : IGta6Integration
{
    public string Name => "Materials";

    public string DumpsDir { get; set; } = Environment.GetEnvironmentVariable("SIXNG_DUMPS");

    public static EffectBindingsDb Db { get; private set; }

    public void Register(Rpf9FileManager manager)
    {
        if (string.IsNullOrEmpty(DumpsDir)) return;
        var path = Path.Combine(DumpsDir, "shader_effects.json");
        if (File.Exists(path)) Db = EffectBindingsDb.Load(path, NamesIntegration.Dictionary);
    }

    /// <summary>
    /// Slots por papel, como chaves de ShaderSamplers: <paramref name="effectHash"/> = u32 em +0 do registro de shader,
    /// <paramref name="recordParamHashes"/> = hashes de parametro do registro (ShaderRecordReader). Todos -1 se o effect for desconhecido.
    /// </summary>
    public static MaterialRoles.Slots ResolveSlots(uint effectHash, System.Collections.Generic.IReadOnlyList<uint> recordParamHashes) =>
        MaterialRoles.Resolve(Db?.Find(effectHash), recordParamHashes);
}
