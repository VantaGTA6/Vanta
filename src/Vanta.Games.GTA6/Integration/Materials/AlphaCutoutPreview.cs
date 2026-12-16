using System;
using System.Collections.Generic;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;

namespace Vanta.Games.GTA6.Integration.Materials;

/// <summary>
/// A8 diffuse masks in the authored prop_batch_dirt_cutout alpha-clip pass.
/// The native pass samples slot 0 alpha before clipping. The ETPF extractor
/// already expands A8 to neutral-white RGBA, preserving alpha and mip data.
/// This opt-in preview restores the coverage, NOT the original RGB composition.
/// </summary>
public static class AlphaCutoutPreview
{
    public static readonly uint Effect = JenkHash.GenHash("prop_batch_dirt_cutout");
    public const uint PrimaryParameter = 0xC8E8C282u;

    public static bool IsEligible(string model, uint effect, bool cutout, ShaderRecord record,
        IReadOnlyDictionary<int, ulong> samplers, ulong hash, EtpfTextureInfo info)
    {
        if (!cutout || effect != Effect || record?.EffectHash != Effect || model == null
            || !model.StartsWith("prop_am_", StringComparison.OrdinalIgnoreCase)
            || hash == 0 || info == null || info.Hash64 != hash || info.DxgiFormat != 65
            || info.Slices != 1 || info.ResourceKind != 2 || info.Width <= 0 || info.Height <= 0
            || info.Width > 4096 || info.Height > 4096 || record.ParamHashes == null || samplers == null)
            return false;
        int slot = Array.IndexOf(record.ParamHashes, PrimaryParameter);
        return slot >= 0 && samplers.TryGetValue(slot, out var authored) && authored == hash;
    }

    public static Texture ValidateExpanded(Texture texture, EtpfTextureInfo info)
    {
        if (info == null || texture is not { Format: TextureFormat.A8B8G8R8, IsCube: false, Depth: 1,
            AutoGenMips: false, SourceView: null, MipLevels: >0 and <=15, Data.Length: >0 }
            || texture.Width != info.Width || texture.Height != info.Height || texture.Stride != texture.Width*4
            || texture.MipLevels > 1+System.Numerics.BitOperations.Log2((uint)Math.Max(texture.Width,texture.Height)))
            return null;
        long expected=0;
        for(int mip=0;mip<texture.MipLevels;mip++)
            expected += 4L*Math.Max(1,texture.Width>>mip)*Math.Max(1,texture.Height>>mip);
        if (texture.Data.LongLength != expected || expected > 96L*1024*1024)
            return null;
        // ETPF A8 -> white RGBA is already the documented decoder behavior.
        // Refuse an unexpected payload rather than treating arbitrary RGB as coverage.
        for(int i=0;i<texture.Data.Length;i+=4)
            if(texture.Data[i]!=255 || texture.Data[i+1]!=255 || texture.Data[i+2]!=255) return null;
        return texture;
    }
}
