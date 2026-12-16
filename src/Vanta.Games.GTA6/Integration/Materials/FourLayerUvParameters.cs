using System;
using System.Numerics;

namespace Vanta.Games.GTA6.Integration.Materials;

/// <summary>UV transforms evidenced by the local SixNG material.rs four_layer_uv.
/// This recovers coordinates only, not height blend, tint, PXM or lookup weights.</summary>
public readonly record struct FourLayerUvParameters(Vector4 First, Vector4 Second, Vector4 Selectors, bool FixedUv1)
{
    public static FourLayerUvParameters? Read(ReadOnlySpan<byte> data, ShaderRecord record)
    {
        if (record == null || record.EffectHash is not (0x4a579bbfu or 0xb21f1ba5u or 0x360e396bu or 0x0ad54cb9u))
            return null;
        var v = TwoLayerBlendParameters.ReadConstants(data, record);
        if (v == null || !v.TryGetValue(0x4344d2cc, out var a) || a.Length != 4 ||
            !v.TryGetValue(0x9ecaaa1e, out var b) || b.Length != 4 ||
            !v.TryGetValue(0x724bed95, out var c) || c.Length != 4)
            return null;
        return new(new(a[0],a[1],a[2],a[3]), new(b[0],b[1],b[2],b[3]),
            new(c[0],c[1],c[2],c[3]), record.EffectHash == 0xb21f1ba5u);
    }

    public bool UsesFirst(int layer) => Selectors[layer] == 1f;

    public bool SupportsAllLayers()
    {
        for (int i=0;i<4;i++)
        {
            if (Selectors[i] is not (1f or 2f) || (FixedUv1 && !UsesFirst(i))) return false;
            var t=UsesFirst(i)?First:Second;
            if (Math.Abs(t.X)<1e-6f || Math.Abs(t.Y)<1e-6f) return false;
        }
        return true;
    }

    public Vector2[] TryLayerZero(Vector2[] uv0, Vector2[] uv1, int count)
    {
        if (Selectors.X is not (1f or 2f) || (FixedUv1 && !UsesFirst(0))) return null;
        bool first = UsesFirst(0);
        var src = first ? uv0 : uv1;
        if (src?.Length != count || count == 0) return null;
        var t = first ? First : Second;
        if (Math.Abs(t.X) < 1e-6f || Math.Abs(t.Y) < 1e-6f) return null;
        var result = new Vector2[count];
        for (int i=0; i<count; i++)
        {
            result[i] = src[i]*new Vector2(t.X,t.Y)+new Vector2(t.Z,t.W);
            if (!float.IsFinite(result[i].X) || !float.IsFinite(result[i].Y)) return null;
        }
        return result;
    }

    public Vector2 Transform(int layer, Vector2 uv0, Vector2 uv1)
    {
        bool first=UsesFirst(layer);
        Vector4 t=first?First:Second;
        Vector2 uv=first?uv0:uv1;
        return uv*new Vector2(t.X,t.Y)+new Vector2(t.Z,t.W);
    }
}
