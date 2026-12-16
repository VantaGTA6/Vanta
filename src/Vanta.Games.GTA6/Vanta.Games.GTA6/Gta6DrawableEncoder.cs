using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;

namespace Vanta.Games.GTA6;

/// <summary>
/// Encodes a Gta6DecodedDrawable into authentic RAGE 9 World Drawable virtual (d1) and physical (d2)
/// resource segments: 24/24/16 quantized positions with optimal MinorAxis, slot[2] oct_u10_10 + Duff ONB
/// tangent encoding, int16/float32 UVs, RGBA8 vertex colors, and 64-vertex / 126-prim meshlet packs.
/// </summary>
public static class Gta6DrawableEncoder
{
    private const ulong VirtBase = 0x50000000UL;
    private const ulong PhysBase = 0x60000000UL;

    private static void Align(MemoryStream ms, int alignment)
    {
        long rem = ms.Length % alignment;
        if (rem != 0)
        {
            int pad = alignment - (int)rem;
            for (int i = 0; i < pad; i++) ms.WriteByte(0);
        }
    }

    private static uint EncodeOct10DuffTbn(Vector3 n, Vector4? tangent)
    {
        float len = n.Length();
        n = len > 1e-6f ? n / len : Vector3.UnitZ;

        // Octahedral projection
        float l1 = MathF.Abs(n.X) + MathF.Abs(n.Y) + MathF.Abs(n.Z);
        float ox = n.X / l1;
        float oy = n.Y / l1;
        if (n.Z < 0.0f)
        {
            float nx = (1.0f - MathF.Abs(oy)) * (ox >= 0.0f ? 1.0f : -1.0f);
            float ny = (1.0f - MathF.Abs(ox)) * (oy >= 0.0f ? 1.0f : -1.0f);
            ox = nx;
            oy = ny;
        }
        uint qx = (uint)Math.Clamp((int)MathF.Round((ox + 1.0f) * 511.5f), 0, 1023);
        uint qy = (uint)Math.Clamp((int)MathF.Round((oy + 1.0f) * 511.5f), 0, 1023);

        // Reconstruct quantized normal so Duff ONB matches decoder exactly
        float rox = qx / 511.5f - 1.0f;
        float roy = qy / 511.5f - 1.0f;
        float rnz = 1.0f - MathF.Abs(rox) - MathF.Abs(roy);
        float rt = MathF.Max(-rnz, 0.0f);
        var nq = Vector3.Normalize(new Vector3(
            rox + (rox >= 0.0f ? -rt : rt),
            roy + (roy >= 0.0f ? -rt : rt),
            rnz));

        uint qa = 0;
        uint signBit = 1u;
        if (tangent.HasValue)
        {
            var t4 = tangent.Value;
            var tv = new Vector3(t4.X, t4.Y, t4.Z);
            tv -= Vector3.Dot(tv, nq) * nq;
            float tlen = tv.Length();
            if (tlen > 1e-6f)
            {
                tv /= tlen;
                float s = nq.Z >= 0.0f ? 1.0f : -1.0f;
                float a = -1.0f / (s + nq.Z);
                float b = nq.X * nq.Y * a;
                var b1 = new Vector3(1.0f + s * nq.X * nq.X * a, s * b, -s * nq.X);
                var b2 = new Vector3(b, s + nq.Y * nq.Y * a, -nq.Y);
                float c = Vector3.Dot(tv, b1);
                float sn = -Vector3.Dot(tv, b2);
                float ang = MathF.Atan2(sn, c);
                if (ang < 0.0f) ang += MathF.PI * 2.0f;
                qa = (uint)Math.Clamp((int)MathF.Round(ang * (1023.0f / (MathF.PI * 2.0f))), 0, 1023);
            }
            signBit = t4.W >= 0.0f ? 1u : 0u;
        }

        return qx | (qy << 10) | (qa << 20) | (signBit << 30) | (1u << 31);
    }

    public static byte[] EncodeQuantizedVertexBlock(Gta6DecodedGeometry g)
    {
        int vc = g.Positions.Length;
        if (vc < 3 || vc > 65535)
            throw new ArgumentOutOfRangeException(nameof(g), $"Vertex count {vc} must be in [3..65535].");

        // Compute AABB and pick optimal MinorAxis (shortest axis -> 16-bit iz)
        Vector3 bmin = new(float.PositiveInfinity), bmax = new(float.NegativeInfinity);
        for (int i = 0; i < vc; i++)
        {
            bmin = Vector3.Min(bmin, g.Positions[i]);
            bmax = Vector3.Max(bmax, g.Positions[i]);
        }
        Vector3 size = bmax - bmin;
        uint minorAxis = (size.X <= size.Y && size.X <= size.Z) ? 0u
                       : (size.Y <= size.Z) ? 1u
                       : 2u;

        // Map (X, Y, Z) -> (p0 [24b], p1 [24b], p2 [16b]) matching decoder MapMinorAxis
        static (float P0, float P1, float P2) Unmap(Vector3 v, uint ax) => ax switch
        {
            0u => (v.Z, v.Y, v.X),
            1u => (v.Z, v.X, v.Y),
            _ => (v.X, v.Y, v.Z),
        };

        var (ox, oy, oz) = Unmap(bmin, minorAxis);
        var (mx0, mx1, mx2) = Unmap(bmax, minorAxis);
        float sx = MathF.Max((mx0 - ox) / 16777215.0f, 1e-9f);
        float sy = MathF.Max((mx1 - oy) / 16777215.0f, 1e-9f);
        float sz = MathF.Max((mx2 - oz) / 65535.0f, 1e-9f);

        using var ms = new MemoryStream();
        byte[] header = new byte[0x80];
        ms.Write(header, 0, header.Length);

        var slotDescs = new uint[16];

        // slot[0]: 8B quantized positions at 0x80
        slotDescs[0] = ((0x80u / 4u) << 9) | 0x042u;
        byte[] posBytes = new byte[vc * 8];
        for (int i = 0; i < vc; i++)
        {
            var (p0, p1, p2) = Unmap(g.Positions[i], minorAxis);
            uint ix = (uint)Math.Clamp((long)MathF.Round((p0 - ox) / sx), 0, 16777215);
            uint iy = (uint)Math.Clamp((long)MathF.Round((p1 - oy) / sy), 0, 16777215);
            uint iz = (uint)Math.Clamp((long)MathF.Round((p2 - oz) / sz), 0, 65535);
            uint u0 = (iy & 0xFFu) | ((ix & 0xFFFFFFu) << 8);
            uint u1 = ((iy >> 8) & 0xFFFFu) | ((iz & 0xFFFFu) << 16);
            BinaryPrimitives.WriteUInt32LittleEndian(posBytes.AsSpan(i * 8, 4), u0);
            BinaryPrimitives.WriteUInt32LittleEndian(posBytes.AsSpan(i * 8 + 4, 4), u1);
        }
        ms.Write(posBytes, 0, posBytes.Length);
        Align(ms, 4);

        // slot[1]: optional RGBA8 colors
        if (g.Colors0 != null && g.Colors0.Length == vc)
        {
            uint off = (uint)ms.Length;
            slotDescs[1] = ((off / 4u) << 9) | 0x026u;
            byte[] cBytes = new byte[vc * 4];
            for (int i = 0; i < vc; i++)
                BinaryPrimitives.WriteUInt32LittleEndian(cBytes.AsSpan(i * 4, 4), g.Colors0[i]);
            ms.Write(cBytes, 0, cBytes.Length);
            Align(ms, 4);
        }

        // slot[2]: 4B oct_u10_10 normal + Duff tangent
        {
            uint off = (uint)ms.Length;
            slotDescs[2] = ((off / 4u) << 9) | 0x021u;
            byte[] nBytes = new byte[vc * 4];
            for (int i = 0; i < vc; i++)
            {
                Vector3 n = (g.Normals != null && i < g.Normals.Length) ? g.Normals[i] : Vector3.UnitZ;
                Vector4? t = (g.Tangents != null && i < g.Tangents.Length) ? g.Tangents[i] : null;
                BinaryPrimitives.WriteUInt32LittleEndian(nBytes.AsSpan(i * 4, 4), EncodeOct10DuffTbn(n, t));
            }
            ms.Write(nBytes, 0, nBytes.Length);
            Align(ms, 4);
        }

        // slot[3]: UV0 (int16/8192 if fits in [-3.99, 3.99], else float32x2)
        if (g.Uv0 != null && g.Uv0.Length == vc)
        {
            bool fitsI16 = true;
            for (int i = 0; i < vc; i++)
            {
                if (MathF.Abs(g.Uv0[i].X) > 3.99f || MathF.Abs(g.Uv0[i].Y) > 3.99f)
                {
                    fitsI16 = false;
                    break;
                }
            }
            uint off = (uint)ms.Length;
            if (fitsI16)
            {
                slotDescs[3] = ((off / 4u) << 9) | 0x028u;
                byte[] uvBytes = new byte[vc * 4];
                for (int i = 0; i < vc; i++)
                {
                    short iu = (short)Math.Clamp((int)MathF.Round(g.Uv0[i].X * 8192.0f), short.MinValue, short.MaxValue);
                    short iv = (short)Math.Clamp((int)MathF.Round(g.Uv0[i].Y * 8192.0f), short.MinValue, short.MaxValue);
                    BinaryPrimitives.WriteInt16LittleEndian(uvBytes.AsSpan(i * 4, 2), iu);
                    BinaryPrimitives.WriteInt16LittleEndian(uvBytes.AsSpan(i * 4 + 2, 2), iv);
                }
                ms.Write(uvBytes, 0, uvBytes.Length);
            }
            else
            {
                slotDescs[3] = ((off / 4u) << 9) | 0x042u;
                byte[] uvBytes = new byte[vc * 8];
                for (int i = 0; i < vc; i++)
                {
                    BinaryPrimitives.WriteSingleLittleEndian(uvBytes.AsSpan(i * 8, 4), g.Uv0[i].X);
                    BinaryPrimitives.WriteSingleLittleEndian(uvBytes.AsSpan(i * 8 + 4, 4), g.Uv0[i].Y);
                }
                ms.Write(uvBytes, 0, uvBytes.Length);
            }
            Align(ms, 4);
        }

        // Optional skinning slot[6] (weights0) + slot[8] (joints0)
        if (g.HasSkinning && g.Weights0 != null && g.Weights0.Length == vc * 4 && g.Joints0 != null && g.Joints0.Length == vc * 4)
        {
            uint wOff = (uint)ms.Length;
            slotDescs[6] = ((wOff / 4u) << 9) | 0x026u;
            ms.Write(g.Weights0, 0, g.Weights0.Length);
            Align(ms, 4);

            uint jOff = (uint)ms.Length;
            slotDescs[8] = ((jOff / 4u) << 9) | 0x025u;
            byte[] jBytes = new byte[vc * 4];
            for (int i = 0; i < vc * 4; i++) jBytes[i] = (byte)Math.Min(g.Joints0[i], (ushort)255);
            ms.Write(jBytes, 0, jBytes.Length);
            Align(ms, 4);
        }

        Align(ms, 16);
        byte[] result = ms.ToArray();

        // Patch 0x80 header
        for (int i = 0; i < 16; i++)
            BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(i * 4, 4), slotDescs[i]);
        BinaryPrimitives.WriteSingleLittleEndian(result.AsSpan(0x60, 4), ox);
        BinaryPrimitives.WriteSingleLittleEndian(result.AsSpan(0x64, 4), oy);
        BinaryPrimitives.WriteSingleLittleEndian(result.AsSpan(0x68, 4), oz);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(0x6C, 4), minorAxis);
        BinaryPrimitives.WriteSingleLittleEndian(result.AsSpan(0x70, 4), sx);
        BinaryPrimitives.WriteSingleLittleEndian(result.AsSpan(0x74, 4), sy);
        BinaryPrimitives.WriteSingleLittleEndian(result.AsSpan(0x78, 4), sz);
        BinaryPrimitives.WriteSingleLittleEndian(result.AsSpan(0x7C, 4), 4.0f);

        return result;
    }

    public static byte[] EncodeMeshlets(ushort[] indices)
    {
        if (indices == null || indices.Length < 3)
            throw new ArgumentException("Indices must have at least 1 triangle.", nameof(indices));

        const int MaxVerts = 64;
        const int MaxPrims = 126;

        int triCount = indices.Length / 3;
        var entries = new List<(int VOff, int POff, int VCount, int PCount)>();
        var prims = new List<uint>(triCount);
        var remap = new List<ushort>(triCount * 2);

        var curMap = new Dictionary<ushort, int>(MaxVerts);
        var curRemap = new List<ushort>(MaxVerts);
        var curPrims = new List<(int A, int B, int C)>(MaxPrims);

        void Flush()
        {
            if (curPrims.Count == 0) return;
            int mi = entries.Count;
            int vOff = remap.Count;
            int pOff = prims.Count;
            entries.Add((vOff, pOff, curRemap.Count, curPrims.Count));
            remap.AddRange(curRemap);
            foreach (var (a, b, c) in curPrims)
                prims.Add((uint)(a | (b << 7) | (c << 14) | (mi << 21)));
            curMap.Clear();
            curRemap.Clear();
            curPrims.Clear();
        }

        for (int ti = 0; ti < triCount; ti++)
        {
            ushort a = indices[ti * 3];
            ushort b = indices[ti * 3 + 1];
            ushort c = indices[ti * 3 + 2];

            int added = (curMap.ContainsKey(a) ? 0 : 1)
                      + (b != a && !curMap.ContainsKey(b) ? 1 : 0)
                      + (c != a && c != b && !curMap.ContainsKey(c) ? 1 : 0);

            if (curPrims.Count >= MaxPrims || curRemap.Count + added > MaxVerts)
                Flush();

            int AddVert(ushort v)
            {
                if (!curMap.TryGetValue(v, out int loc))
                {
                    loc = curRemap.Count;
                    curMap[v] = loc;
                    curRemap.Add(v);
                }
                return loc;
            }

            curPrims.Add((AddVert(a), AddVert(b), AddVert(c)));
        }
        Flush();

        int mc = entries.Count;
        int tp = prims.Count;
        int tr = remap.Count;
        int totalLen = 12 + mc * 16 + tp * 4 + tr * 2;
        int alignedLen = (totalLen + 15) & ~15;
        byte[] buf = new byte[alignedLen];

        BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(0, 4), 0x80000000u | (uint)mc);
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(4, 4), tp);
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(8, 4), tr);

        int eOff = 12;
        for (int mi = 0; mi < mc; mi++)
        {
            var e = entries[mi];
            uint packed = ((uint)(e.VOff & 0xFFFF)) | (((uint)(e.POff & 0xFFFF)) << 16);
            BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(eOff + mi * 16 + 4, 4), packed);
            BinaryPrimitives.WriteUInt16LittleEndian(buf.AsSpan(eOff + mi * 16 + 8, 2), (ushort)e.VCount);
            BinaryPrimitives.WriteUInt16LittleEndian(buf.AsSpan(eOff + mi * 16 + 10, 2), (ushort)e.PCount);
        }

        int pOffBase = eOff + mc * 16;
        for (int pi = 0; pi < tp; pi++)
            BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(pOffBase + pi * 4, 4), prims[pi]);

        int rOffBase = pOffBase + tp * 4;
        for (int ri = 0; ri < tr; ri++)
            BinaryPrimitives.WriteUInt16LittleEndian(buf.AsSpan(rOffBase + ri * 2, 2), remap[ri]);

        return buf;
    }

    /// <summary>
    /// Encode a Gta6DecodedDrawable into authentic RAGE 9 World Drawable (d1_virtual, d2_physical) segments.
    /// </summary>
    public static (byte[] VirtualData, byte[] PhysicalData) EncodeWorldDrawable(Gta6DecodedDrawable drawable)
    {
        if (drawable == null || drawable.Geometries.Count == 0)
            throw new ArgumentException("Drawable has no geometries.", nameof(drawable));

        using var d1 = new MemoryStream();
        using var d2 = new MemoryStream();

        int AllocD1(int size)
        {
            Align(d1, 16);
            int off = (int)d1.Length;
            d1.Write(new byte[size], 0, size);
            return off;
        }

        // 1) Reserve Drawable header (0x90 bytes)
        int drwOff = AllocD1(0x90);

        // 2) Build ShaderGroup
        int maxShader = drawable.Geometries.Max(g => g.ShaderIndex);
        int shaderCount = Math.Max(maxShader + 1, drawable.ShaderSamplers.Count > 0 ? drawable.ShaderSamplers.Keys.Max() + 1 : 1);
        int sgOff = AllocD1(0x20);
        int shArrOff = AllocD1(shaderCount * 8);
        var shOffs = new int[shaderCount];
        for (int si = 0; si < shaderCount; si++)
        {
            shOffs[si] = AllocD1(0x40);
            int effOff = AllocD1(0x10);
            uint effId = drawable.ShaderEffects.TryGetValue(si, out var e) ? e : Gta6ShaderResolver.EffectWorldProp;
            byte bucket = drawable.Geometries.FirstOrDefault(g => g.ShaderIndex == si)?.RenderBucket ?? (byte)1;

            int p10Off = -1;
            if (drawable.ShaderSamplers.TryGetValue(si, out var sams) && sams.Count > 0)
            {
                int slotMax = Math.Min(16, sams.Keys.Max() + 1);
                p10Off = AllocD1(slotMax * 8);
                foreach (var kv in sams)
                {
                    if (kv.Key < 0 || kv.Key >= slotMax) continue;
                    int pqOff = AllocD1(0x50);
                    int tpOff = AllocD1(0x20);
                    d1.Position = tpOff + 0x08;
                    d1.Write(BitConverter.GetBytes(kv.Value));
                    d1.Position = pqOff + 0x30;
                    d1.Write(BitConverter.GetBytes(VirtBase + (ulong)tpOff));
                    d1.Position = p10Off + kv.Key * 8;
                    d1.Write(BitConverter.GetBytes(VirtBase + (ulong)pqOff));
                }
            }

            d1.Position = effOff;
            d1.Write(BitConverter.GetBytes(effId));
            d1.Position = shOffs[si] + 0x10;
            d1.Write(BitConverter.GetBytes(p10Off >= 0 ? VirtBase + (ulong)p10Off : 0UL));
            d1.Position = shOffs[si] + 0x20;
            d1.Write(BitConverter.GetBytes(VirtBase + (ulong)effOff));
            d1.Position = shOffs[si] + 0x3B;
            d1.WriteByte(bucket);

            d1.Position = shArrOff + si * 8;
            d1.Write(BitConverter.GetBytes(VirtBase + (ulong)shOffs[si]));
            d1.Position = d1.Length;
        }
        d1.Position = sgOff + 0x10;
        d1.Write(BitConverter.GetBytes(VirtBase + (ulong)shArrOff));
        d1.Write(BitConverter.GetBytes((ushort)shaderCount));
        d1.Write(BitConverter.GetBytes((ushort)shaderCount));
        d1.Position = d1.Length;

        // 3) Build LodGroup (4 x 16B slots)
        int lgOff = AllocD1(64);
        for (int lod = 0; lod < 4; lod++)
        {
            var lodGeoms = drawable.Geometries.Where(g => g.LodIndex == lod).ToList();
            if (lodGeoms.Count == 0) continue;

            int mArrOff = AllocD1(8);
            int mpOff = AllocD1(0x30);
            int gaOff = AllocD1(lodGeoms.Count * 8);
            int shMapOff = AllocD1(lodGeoms.Count * 2);

            for (int gi = 0; gi < lodGeoms.Count; gi++)
            {
                var g = lodGeoms[gi];
                // Encode physical QB + MO
                Align(d2, 16);
                int qbOff = (int)d2.Length;
                byte[] qbBytes = EncodeQuantizedVertexBlock(g);
                d2.Write(qbBytes, 0, qbBytes.Length);

                Align(d2, 16);
                int moOff = (int)d2.Length;
                byte[] moBytes = EncodeMeshlets(g.Indices);
                d2.Write(moBytes, 0, moBytes.Length);

                int gpOff = AllocD1(0x50);
                int vbOff = AllocD1(0x20);
                int p40Off = AllocD1(0x10);
                int mhOff = AllocD1(0x20);

                d1.Position = vbOff + 0x18;
                d1.Write(BitConverter.GetBytes(PhysBase + (ulong)qbOff));

                d1.Position = mhOff + 0x18;
                d1.Write(BitConverter.GetBytes(PhysBase + (ulong)moOff));

                d1.Position = p40Off;
                d1.Write(BitConverter.GetBytes(VirtBase + (ulong)mhOff));

                d1.Position = gpOff + 0x08;
                d1.Write(BitConverter.GetBytes(VirtBase + (ulong)vbOff));
                d1.Position = gpOff + 0x40;
                d1.Write(BitConverter.GetBytes(VirtBase + (ulong)p40Off));

                d1.Position = gaOff + gi * 8;
                d1.Write(BitConverter.GetBytes(VirtBase + (ulong)gpOff));

                d1.Position = shMapOff + gi * 2;
                d1.Write(BitConverter.GetBytes((ushort)g.ShaderIndex));
                d1.Position = d1.Length;
            }

            // Patch Model
            d1.Position = mpOff + 0x08;
            d1.Write(BitConverter.GetBytes(VirtBase + (ulong)gaOff));
            d1.Write(BitConverter.GetBytes((ushort)lodGeoms.Count));
            d1.Write(BitConverter.GetBytes((ushort)lodGeoms.Count));
            d1.Position = mpOff + 0x20;
            d1.Write(BitConverter.GetBytes(VirtBase + (ulong)shMapOff));

            d1.Position = mArrOff;
            d1.Write(BitConverter.GetBytes(VirtBase + (ulong)mpOff));

            // Patch LodGroup slot
            d1.Position = lgOff + lod * 16;
            d1.Write(BitConverter.GetBytes(VirtBase + (ulong)mArrOff));
            d1.Write(BitConverter.GetBytes((ushort)1));
            d1.Write(BitConverter.GetBytes((ushort)1));
            d1.Position = d1.Length;
        }

        // 4) Patch Drawable header (+0x10 ShaderGroup, +0x50 LodGroup, +0x70 LodDists)
        d1.Position = drwOff + 0x10;
        d1.Write(BitConverter.GetBytes(VirtBase + (ulong)sgOff));
        d1.Position = drwOff + 0x50;
        d1.Write(BitConverter.GetBytes(VirtBase + (ulong)lgOff));
        d1.Position = drwOff + 0x70;
        for (int l = 0; l < 4; l++)
        {
            float dist = (drawable.LodDists != null && l < drawable.LodDists.Length) ? drawable.LodDists[l] : 9998f;
            d1.Write(BitConverter.GetBytes(dist));
        }

        Align(d1, 16);
        Align(d2, 16);
        return (d1.ToArray(), d2.ToArray());
    }
}
