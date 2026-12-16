using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Numerics;

namespace Vanta.Games.GTA6.Integration.Materials;

/// <summary>Verified static standard_2lyr constants. Layout evidence: local SixNG drawable.rs
/// and material.rs TWO_LAYER_BLEND; see NOTICE and audit report. No guessed defaults.</summary>
public readonly record struct TwoLayerBlendParameters(float Softness, float Intensity, float Offset,
    Vector4 MaskWeights, bool InvertMask, bool MaskUv1, bool LayerAlpha)
{
    internal static Dictionary<uint, float[]> ReadConstants(ReadOnlySpan<byte> data, ShaderRecord record)
    {
        if (record == null) return null;
        int Ptr(ulong p, int size) => p >= 0x50000000UL && p - 0x50000000UL < (ulong)size
            ? (int)(p - 0x50000000UL) : -1;
        int s = record.Offset;
        if (s < 0 || s > data.Length - 40) return null;
        int table = Ptr(BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(s + 32)), data.Length);
        int block = Ptr(BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(s + 8)), data.Length);
        int tex = Ptr(BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(s + 16)), data.Length);
        if (table < 0 || block < 0 || table > data.Length - 8) return null;
        int start = data[table + 1], end = data[table + 4];
        if (end < start || table + 8 + 8 * end > data.Length) return null;
        var descriptors = new Dictionary<uint, uint>();
        var ids = new SortedSet<byte>();
        for (int i = start; i < end; i++)
        {
            int at = table + 8 + i * 8;
            uint hash = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(at));
            uint desc = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(at + 4));
            if (hash == 0 && desc == 0) break;
            descriptors[hash] = desc;
            ids.Add((byte)desc);
        }
        if (ids.Count == 0 || block > data.Length - ids.Count * 8) return null;
        var bases = new Dictionary<byte, int>();
        int j = 0;
        foreach (byte id in ids)
        {
            int b = Ptr(BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(block + j++ * 8)), data.Length);
            if (b < block + ids.Count * 8) return null;
            bases[id] = b;
        }
        var values = new Dictionary<uint, float[]>();
        foreach (var kv in descriptors)
        {
            uint d = kv.Value;
            int n = (int)(d >> 22), off = (int)((d >> 8) & 0x3fff);
            int b = bases[(byte)d], stop = data.Length;
            foreach (int other in bases.Values) if (other > b) stop = Math.Min(stop, other);
            foreach (int other in new[] { tex, table, s }) if (other > b) stop = Math.Min(stop, other);
            if (n < 1 || n > 4 || off > stop - b - n * 4) continue;
            var a = new float[n];
            for (int i = 0; i < n; i++) a[i] = BinaryPrimitives.ReadSingleLittleEndian(data.Slice(b + off + i * 4));
            if (Array.TrueForAll(a, float.IsFinite)) values[kv.Key] = a;
        }
        return values;
    }

    public static TwoLayerBlendParameters? Read(ReadOnlySpan<byte> data, ShaderRecord record)
    {
        if (record?.EffectHash != 0x77D8AB27u) return null; // PXM prepass is not implemented.
        var values = ReadConstants(data, record);
        if (values == null) return null;
        bool One(uint h, out float v)
        {
            v = 0;
            if (!values.TryGetValue(h, out var a) || a.Length != 1) return false;
            v = a[0]; return true;
        }
        if (!One(0xcbc6c5b3, out float soft) || !One(0xba3b95db, out float intensity) ||
            !One(0x29265d05, out float offset) || !One(0xf208e5ee, out float invert) ||
            !One(0xf50070cc, out float uv) || !One(0xd969fac9, out float instance) ||
            !One(0xd6de9e14, out float alpha) || !values.TryGetValue(0x59eb15c5, out var weights) ||
            weights.Length != 4 || instance != 0 || (uv != 1 && uv != 2)) return null;
        return new(soft, intensity, offset, new Vector4(weights[0], weights[1], weights[2], weights[3]),
            invert != 0, uv == 2, alpha != 0);
    }

    public float Weight(float color1Red, Vector4 mask, float layerAlpha = 1)
    {
        float h = Vector4.Dot(mask, MaskWeights);
        if (InvertMask) h = 1 - h;
        float t = Math.Clamp(color1Red * (1 + h), 0, 1);
        float k = 1 / Math.Max(0.001f, Softness * Softness);
        return Math.Clamp(t / Math.Max(0.01f, t + k * (1 - t)) * Math.Min(Intensity, 3) + Offset, 0, 1)
            * (LayerAlpha ? layerAlpha : 1);
    }
}
