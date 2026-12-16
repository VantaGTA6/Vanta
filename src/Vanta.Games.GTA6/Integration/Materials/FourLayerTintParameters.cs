using System;
using System.Numerics;
using Vanta.Core.Engine;

namespace Vanta.Games.GTA6.Integration.Materials;

/// <summary>The common vertex and macro tint path described in the local SixNG material analysis.</summary>
public readonly record struct FourLayerTintParameters(Vector4 TextureMode, Vector4 TextureIntensity,
    Vector4 BlendAmount, Vector4 VertexMode, Vector4 VertexIntensity, Vector4 MaskScale, bool MaskedAmount)
{
    public static FourLayerTintParameters? Read(ReadOnlySpan<byte> data, ShaderRecord record)
    {
        if (record?.EffectHash is not (0x0ad54cb9u or 0x360e396bu or 0x4a579bbfu or 0xb21f1ba5u))
            return null;

        var values = TwoLayerBlendParameters.ReadConstants(data, record);
        if (values == null)
            return null;

        Vector4? Four(uint hash) => values.TryGetValue(hash, out var v) && v.Length == 4
            ? new Vector4(v[0], v[1], v[2], v[3]) : null;
        float? One(uint hash) => values.TryGetValue(hash, out var v) && v.Length == 1 ? v[0] : null;

        float? masked = One(0xabe2c64du);
        // Keep the alternate vertex colour formula and the unresolved switch out of this preview.
        if (One(0x3fb2b8f7u) != 1f || One(0x834fb13bu) != 0f || One(0x7a090c2au) != 0f || masked is not (0f or 1f)
            || Four(0x8e3fb0aau) is not { } textureMode || Four(0xdb26e4deu) is not { } textureIntensity
            || Four(0x1caef69au) is not { } amount || Four(0xb1c84936u) is not { } vertexMode
            || Four(0x81bc5bcau) is not { } vertexIntensity || Four(0x896d1e47u) is not { } maskScale)
            return null;

        for (int i = 0; i < 4; i++)
            if (textureMode[i] is not (0f or 1f) || vertexMode[i] is not (0f or 1f)
                || amount[i] is < 0f or > 1f || textureIntensity[i] < 0f || vertexIntensity[i] < 0f || maskScale[i] < 0f)
                return null;

        return new(textureMode, textureIntensity, amount, vertexMode, vertexIntensity, maskScale, masked == 1f);
    }

    public Texture[] TryCreateGpuResources(LayeredMaterialBindings.Inputs bindings, Func<ulong, Texture> resolve, string name)
    {
        if (bindings?.MacroTint is not > 0 || resolve == null)
            return null;
        var macro = resolve(bindings.MacroTint);
        if (macro is not { IsCube: false, Depth: 1, Width: > 0, Height: > 0 }
            || macro.Format is not (TextureFormat.BC1 or TextureFormat.BC3 or TextureFormat.BC7
                or TextureFormat.A8R8G8B8 or TextureFormat.A8B8G8R8))
            return null;

        var data = FourLayerHeightBlend.TryResolvePackedMaps(bindings, resolve);
        if (data == null)
            return null;

        Vector4[] vectors = [
            TextureMode, TextureIntensity, BlendAmount, VertexMode, VertexIntensity, MaskScale,
            new(MaskedAmount ? 1f : 0f, 0f, 0f, 0f)
        ];
        var bytes = new byte[vectors.Length * 16];
        for (int row = 0; row < vectors.Length; row++)
            for (int layer = 0; layer < 4; layer++)
                BitConverter.TryWriteBytes(bytes.AsSpan(row * 16 + layer * 4, 4), vectors[row][layer]);
        var constants = Texture.Create(name + "_tint_constants", (ushort)vectors.Length, 1, TextureFormat.R32G32B32A32F,
            bytes, false, TextureSamplerPreset.PointClamp);
        return [.. data, macro, constants];
    }
}
