using System;
using System.Collections.Generic;
using System.Numerics;

namespace Vanta.Games.GTA6.Integration.Materials;

/// <summary>Authored scalar constants, not inferred texture channel meanings.
/// Names/offsets from local effect reflection; only bumpiness has a traced normal-scale use.
/// Missing or nonfinite values remain null, never silently replaced with an authored default.</summary>
public readonly record struct StandardDirtParameters(float? Bumpiness, float? Fresnel,
    float? Translucency, float? HardAlphaBlend, float? PuddleHeightBias,
    float? PuddleMaskScale, float? Unknown381999F3, float? Unknown98C98378, float? Unknown73511514 = null, Vector4? SecondaryUv = null)
{
    public static StandardDirtParameters? Read(ReadOnlySpan<byte> data, ShaderRecord record)
    {
        if (record == null || !MaterialRoles.HasDirtBindings(record.EffectHash)) return null;
        var values = TwoLayerBlendParameters.ReadConstants(data, record);
        return values == null ? null : FromConstants(values);
    }

    public static StandardDirtParameters FromConstants(IReadOnlyDictionary<uint,float[]> values)
    {
        float? One(uint h) => values != null && values.TryGetValue(h, out var a)
            && a is { Length: 1 } && float.IsFinite(a[0]) ? a[0] : null;
        // Fresnel may be stored under the parameter alias, rather than the member name.
        return new(One(0xF6712B81), One(0xB5FE3ACB) ?? One(0x27B9B2FA),
            One(0x8B8582AC), One(0xE9437406), One(0xD87B4F49),
            One(0xFB382D27), One(0x381999F3), One(0x98C98378), One(0x73511514), ReadSecondaryUv(values));
    }

    // Standard dirt PS offsets 32/40; batch PS offsets 68/80 (same member hashes).
    private static Vector4? ReadSecondaryUv(IReadOnlyDictionary<uint,float[]> values)
    {
        if (values == null || !values.TryGetValue(0xDC50E20Bu,out var scale)
            || !values.TryGetValue(0x90F20D1Du,out var offset)
            || scale is not {Length:2} || offset is not {Length:2}
            || !Array.TrueForAll(scale,float.IsFinite) || !Array.TrueForAll(offset,float.IsFinite))
            return null;
        return new Vector4(scale[0],scale[1],offset[0],offset[1]);
    }

    public Vector4? PreviewSecondaryUv => SecondaryUv is Vector4 v
        && MathF.Abs(v.X)<=128 && MathF.Abs(v.Y)<=128 && MathF.Abs(v.Z)<=128 && MathF.Abs(v.W)<=128
        ? v : null;

    public static Vector2 TransformSecondaryUv(Vector2 uv, Vector4 t) =>
        t == new Vector4(1,1,0,0) ? uv : new(uv.X*t.X+t.Z, 1f-(1f-uv.Y)*t.Y+t.W);

    // Restrict the initial preview to plausible nonnegative authored scales.
    // Do not clamp unknown/extreme values or infer roughness/metal from these constants.
    // Native tint weight 1-(1-A)*c232, optionally remapped by c236.
    public bool PreviewSecondaryTintMask => Unknown381999F3 == 1f && Unknown73511514 == 0f;

    public float? PreviewBumpScale => Bumpiness is >= 0 and <= 4 ? Bumpiness : null;
}
