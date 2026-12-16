using System;
using System.Collections.Generic;

namespace Vanta.Games.GTA6.Integration.Materials;

/// <summary>Material texture references, not a reconstruction of the original shader math.</summary>
public static class LayeredMaterialBindings
{
    public readonly record struct Layer(ulong Albedo, ulong Normal, ulong MaterialA, ulong MaterialB);

    public sealed record Inputs(IReadOnlyList<Layer> Layers, ulong BlendMask, ulong GrassMask, ulong Lookup, ulong MacroTint = 0);

    /// <summary>
    /// Resolve the three evidenced effect families by parameter hash, never by effect register index.
    /// Zero means no bound resource; a nonzero hash does not imply the texture exists on disk.
    /// </summary>
    public static Inputs Resolve(EffectBindings effect, IReadOnlyList<uint> parameterHashes,
        IReadOnlyDictionary<int, ulong> samplers)
    {
        if (effect == null || parameterHashes == null || samplers == null)
            return null;

        ulong ByHash(uint hash)
        {
            for (int i = 0; i < parameterHashes.Count; i++)
                if (parameterHashes[i] == hash && samplers.TryGetValue(i, out ulong value))
                    return value;
            return 0;
        }

        if (effect.Name is "standard_2lyr" or "standard_2lyr_pxm")
        {
            return new Inputs(Array.AsReadOnly(new[]
            {
                new Layer(ByHash(0x346394eau), ByHash(0x84c69350u), ByHash(0x2bb2ede8u), ByHash(0x3c4af3d4u)),
                new Layer(ByHash(0x7d4f12e2u), ByHash(0x58b6e707u), ByHash(0x4d56d7feu), ByHash(0xfa0446c7u))
            }), ByHash(0x38ebcdb3u), 0, 0);
        }
        if (effect.Name is "standard_uber_4lyr_pxm_hbb" or "standard_uber_4lyr_pxm_hbb_fixuv1" or "standard_uber_4lyr_spx_dm_hbb" or "standard_uber_4lyr_dpm_dm_hbb_uv3")
        {
            // Data maps paired by local SixNG material.rs SLOTS (14,15,4 etc.)
            // MaterialA is packed data, not the legacy renderer's ParamsMap.
            return new Inputs(Array.AsReadOnly(new[]
            {
                new Layer(ByHash(0xce7b968eu), ByHash(0x27dbd2beu), ByHash(0x3022de38u), 0),
                new Layer(ByHash(0xd883aa9eu), ByHash(0x7e1f7f44u), ByHash(0x42110214u), 0),
                new Layer(ByHash(0x32b9df09u), ByHash(0x4c759bf1u), ByHash(0x0cd6179fu), 0),
                new Layer(ByHash(0x3d10f3b7u), ByHash(0xde84c011u), ByHash(0x3ea37b39u), 0)
            }), 0, ByHash(0x07bc8533u), ByHash(0xc075f9b6u), ByHash(0x3fb7964fu));
        }
        return null;
    }
}
