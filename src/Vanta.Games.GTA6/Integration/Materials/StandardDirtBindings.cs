using System;
using System.Collections.Generic;
using Vanta.Core.Engine;

namespace Vanta.Games.GTA6.Integration.Materials;

/// <summary>Declared standard_dirt inputs, not a decoded channel or blending formula.</summary>
public readonly record struct StandardDirtBindings(ulong Primary, ulong Secondary, ulong Palette,
    ulong Normal, ulong Specular, ulong SecondarySpecular)
{
    public static StandardDirtBindings? Resolve(ShaderRecord record, IReadOnlyDictionary<int,ulong> samplers)
    {
        if (record == null || !MaterialRoles.HasDirtBindings(record.EffectHash) || record.ParamHashes == null || samplers == null)
            return null;
        ulong H(uint hash) {
            int index = Array.IndexOf(record.ParamHashes, hash);
            return index >= 0 && samplers.TryGetValue(index,out var value) ? value : 0;
        }
        return new(H(0xC8E8C282),H(0x0DF47048),H(0x2C8D7182),
            H(0x1E77BF4C),H(0xC6F46E79),H(0x739E3D0D));
    }

    public static bool IsColor2D(Texture t) =>
        t is { Depth:1, IsCube:false, Width:>0, Height:>0, MipLevels:>0, Data.Length:>0 }
        && t.Format is TextureFormat.BC1 or TextureFormat.BC1SRGB
            or TextureFormat.BC2 or TextureFormat.BC2SRGB or TextureFormat.BC3 or TextureFormat.BC3SRGB
            or TextureFormat.BC7 or TextureFormat.BC7SRGB or TextureFormat.A8R8G8B8
            or TextureFormat.A8B8G8R8 or TextureFormat.A8R8G8B8SRGB or TextureFormat.A8B8G8R8SRGB;
}
