using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Numerics;
using System.Text;

namespace Vanta.Games.GTA6.Integration.Ped;

// Port of SixNG (GPL-3.0) drawable.rs `scan_skeletons` / `find_skeletons` (read at commit cee1b17a): a ped component
// has no skeleton pointer of its own; its helper bones (garment rig GM_*, accessory bones) are bone arrays found by
// scanning the system page in 16-byte steps. See Integration\Ped\NOTICE.md.
//
// Bone record, 0x50 bytes (verified in SixNG code; Vanta's Gta6SkeletonDecoder reads the same record):
//   +0x00 rotation xyzw  +0x10 translation xyz  +0x1C joaat(name)  +0x20 scale xyz
//   +0x2C u32 parent_hash (joaat of the shared ped bone a helper root hangs from; kept only on roots)
//   +0x30 u64 name pointer  +0x46 u16 parent index (0xFFFF = root)  +0x48 u16 own index  +0x4A u16 name tag
// Skeleton header: an 8-aligned u64 = 0x50000000 | arrayStart; header+0x08 -> inverse bind matrices (n x 64 bytes,
// stored in row-vector form, read here as Matrix4x4 M11..M44 in file order like Gta6SkeletonDecoder);
// header+0x18 -> u16 parent table, which must agree with the records.

/// <summary>One bone of a part's own bone arrays.</summary>
public sealed record PedOwnBone(string Name, int ParentIndex, uint ParentHash, Matrix4x4 StoredBindInv);

public static class PedOwnBones
{
    const ulong VBase = 0x50000000UL;

    static bool NameChar(byte c) => c is >= (byte)'a' and <= (byte)'z' or >= (byte)'A' and <= (byte)'Z' or >= (byte)'0' and <= (byte)'9'
        or (byte)'_' or (byte)'-' or (byte)'.' or (byte)' ' or (byte)'#' or (byte)'+';

    static string? Name(ReadOnlySpan<byte> d1, int q)
    {
        if (q + 0x38 > d1.Length) return null;
        ulong p = BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(q + 0x30));
        if (p >> 28 != 5) return null;
        int o = (int)(p & 0x0FFFFFFF);
        if (o >= d1.Length) return null;
        int e = o;
        while (e < d1.Length && d1[e] != 0 && e - o < 96) e++;
        if (e == o || e - o >= 96 || e >= d1.Length) return null;
        for (int i = o; i < e; i++) if (!NameChar(d1[i])) return null;
        return Encoding.ASCII.GetString(d1.Slice(o, e - o));
    }

    /// <summary>Every bone array of the system page in page order, concatenated (parent indices offset). Arrays without
    /// a complete inverse-bind table, or whose parent table disagrees with the records, are skipped.</summary>
    public static List<PedOwnBone> Scan(ReadOnlySpan<byte> d1, List<string>? warnings = null)
    {
        var all = new List<PedOwnBone>();
        for (int q = 0; q + 0x50 <= d1.Length; q += 16)
        {
            if (BinaryPrimitives.ReadUInt16LittleEndian(d1.Slice(q + 0x48)) != 0 || BinaryPrimitives.ReadUInt16LittleEndian(d1.Slice(q + 0x46)) != 0xFFFF || Name(d1, q) is null)
                continue;
            int n = 0;
            while (q + (n + 1) * 0x50 <= d1.Length && BinaryPrimitives.ReadUInt16LittleEndian(d1.Slice(q + n * 0x50 + 0x48)) == n && Name(d1, q + n * 0x50) is not null) n++;
            if (n < 2) continue;
            var arr = ReadArray(d1, q, n, warnings);
            if (arr is not null)
            {
                int baseIndex = all.Count;
                foreach (var b in arr) all.Add(b with { ParentIndex = b.ParentIndex < 0 ? -1 : b.ParentIndex + baseIndex });
            }
            q += n * 0x50 - 16;
        }
        return all;
    }

    static int Ptr(ReadOnlySpan<byte> d1, int at) { ulong p = BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(at)); return p >> 28 == 5 ? (int)(p & 0x0FFFFFFF) : -1; }

    static List<PedOwnBone>? ReadArray(ReadOnlySpan<byte> d1, int start, int n, List<string>? warnings)
    {
        // the header that points at this array
        ulong want = VBase | (uint)start;
        int hdr = -1;
        for (int h = 0; h + 0x20 <= d1.Length; h += 8)
            if (BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(h)) == want) { hdr = h; break; }
        if (hdr < 0) { warnings?.Add($"bone array at 0x{start:x}: no header, skipped"); return null; }
        int inv = Ptr(d1, hdr + 0x08), par = Ptr(d1, hdr + 0x18);
        if (inv < 0 || inv + n * 64 > d1.Length) { warnings?.Add($"bone array at 0x{start:x}: no inverse binds, skipped"); return null; }
        var o = new List<PedOwnBone>(n);
        for (int i = 0; i < n; i++)
        {
            int q = start + i * 0x50;
            ushort pi = BinaryPrimitives.ReadUInt16LittleEndian(d1.Slice(q + 0x46));
            int parent = pi == 0xFFFF ? -1 : pi;
            if (par >= 0 && par + n * 2 <= d1.Length)
            {
                short t = BinaryPrimitives.ReadInt16LittleEndian(d1.Slice(par + i * 2));
                if (t != parent) { warnings?.Add($"bone array at 0x{start:x}: parent table disagrees, skipped"); return null; }
            }
            uint ph = parent < 0 ? BinaryPrimitives.ReadUInt32LittleEndian(d1.Slice(q + 0x2C)) : 0;
            var f = new float[16];
            for (int k = 0; k < 16; k++) f[k] = BinaryPrimitives.ReadSingleLittleEndian(d1.Slice(inv + i * 64 + k * 4));
            var m = new Matrix4x4(f[0], f[1], f[2], 0, f[4], f[5], f[6], 0, f[8], f[9], f[10], 0, f[12], f[13], f[14], 1);
            o.Add(new PedOwnBone(Name(d1, q)!, parent, ph, m));
        }
        return o;
    }
}
