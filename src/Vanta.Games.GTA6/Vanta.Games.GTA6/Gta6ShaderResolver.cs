using System;
using System.Collections.Generic;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Materials;
using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6;

public readonly record struct Gta6PbrHashes(ulong AlbedoHash, ulong NormalHash, ulong AttrsHash);

public static class Gta6ShaderResolver
{
    public const uint EffectPedCloth = 0x00000401u;
    public const uint EffectWorldProp = 0x00000701u;
    public const uint EffectPedHead = 0x00000901u;
    public const uint EffectDemonHead = 0x00000C01u;

    /// <summary>
    /// Papeis pelos bindings reais do effect (shader_effects.json). Os indices vem da posicao do parametro no registro do drawable
    /// (chave de ShaderSamplers), nao do registrador do dump. Papel que o effect nao declara fica 0 (sem textura), p.ex. albedo
    /// ausente em ped_standard_muv. Devolve null (use a heuristica antiga) quando nao ha registro ou o effect e desconhecido.
    /// </summary>
    public static Gta6PbrHashes? ClassifyByEffect(ShaderRecord rec, IReadOnlyDictionary<int, ulong> samplers)
    {
        if (rec == null || samplers == null)
            return null;
        ulong H(int i) => i >= 0 && samplers.TryGetValue(i, out var h) ? h : 0;
        // These slots are part of the original effect contract, even without a bindings dump.
        if (StandardDirtBindings.Resolve(rec, samplers) is { } dirt)
            return new Gta6PbrHashes(dirt.Primary, dirt.Normal, dirt.Specular);

        if (MaterialsIntegration.Db?.Find(rec.EffectHash) is not { } fx)
            return null;
        var s = MaterialRoles.Resolve(fx, rec.ParamHashes);
        return new Gta6PbrHashes(H(s.Albedo), H(s.Normal), H(s.Specular));
    }

    public static Gta6PbrHashes ClassifySlots(
        uint effectId,
        IReadOnlyDictionary<int, ulong> samplers,
        IReadOnlyDictionary<ulong, Rpf9FileEntry> texturesByHash)
    {
        if (samplers == null || samplers.Count == 0 || texturesByHash == null || texturesByHash.Count == 0)
            return default;

        var resolved = new SortedDictionary<int, (ulong Hash, EtpfTextureInfo Info, string Kind)>();
        foreach (var kv in samplers)
        {
            if (texturesByHash.TryGetValue(kv.Value, out var entry) && entry.TextureInfo != null)
            {
                var ti = entry.TextureInfo;
                var fmt = Gta6TextureDecoder.LookupFormat(ti.FormatCode, 0, ti.Width, ti.Height);
                resolved[kv.Key] = (kv.Value, ti, fmt.Kind);
            }
        }
        if (resolved.Count == 0)
            return default;

        ulong albedo = 0, normal = 0, attrs = 0;
        var used = new HashSet<int>();

        // 1) Normal map: BC5 wins unconditionally
        foreach (var kv in resolved)
        {
            if (kv.Value.Kind == "BC5" && kv.Value.Info.Width >= 16 && kv.Value.Info.Height >= 16)
            {
                normal = kv.Value.Hash;
                used.Add(kv.Key);
                break;
            }
        }

        // 2) Albedo preference order by shader preset
        int[] albedoPref = (effectId == EffectPedHead || effectId == EffectDemonHead)
            ? new[] { 1, 0, 5, 6 }
            : new[] { 0, 1, 3, 5 };

        foreach (int k in albedoPref)
        {
            if (resolved.TryGetValue(k, out var item) && !used.Contains(k)
                && item.Info.Width >= 16 && item.Info.Height >= 16
                && (item.Kind == "BC1" || item.Kind == "BC3" || item.Kind == "BC7"))
            {
                albedo = item.Hash;
                used.Add(k);
                break;
            }
        }
        if (albedo == 0)
        {
            foreach (var kv in resolved)
            {
                if (!used.Contains(kv.Key) && (kv.Value.Kind == "BC1" || kv.Value.Kind == "BC3" || kv.Value.Kind == "BC7"))
                {
                    albedo = kv.Value.Hash;
                    used.Add(kv.Key);
                    break;
                }
            }
        }

        // 3) Attrs / roughness / mask
        foreach (var kv in resolved)
        {
            if (!used.Contains(kv.Key) && kv.Value.Kind == "BC4" && kv.Value.Info.Width >= 16)
            {
                attrs = kv.Value.Hash;
                used.Add(kv.Key);
                break;
            }
        }
        if (attrs == 0)
        {
            int[] attrsPref = (effectId == EffectPedCloth) ? new[] { 3, 2, 5, 6 } : new[] { 5, 6, 3, 4 };
            foreach (int k in attrsPref)
            {
                if (resolved.TryGetValue(k, out var item) && !used.Contains(k) && item.Info.Width >= 16)
                {
                    attrs = item.Hash;
                    used.Add(k);
                    break;
                }
            }
        }

        return new Gta6PbrHashes(albedo, normal, attrs);
    }
}
