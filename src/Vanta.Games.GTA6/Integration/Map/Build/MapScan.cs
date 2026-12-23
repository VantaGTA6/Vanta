using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Vanta.Games.GTA6.Integration.Index;
using Vanta.Games.GTA6.Integration.Ped;

namespace Vanta.Games.GTA6.Integration.Map.Build;

/// <summary>One placed entity as stored (positions in the file's own space).</summary>
public struct EntityRec
{
    public uint Archetype;
    public Vector3 Position;
    /// <summary>Quaternion as stored: the inverse of the entity rotation.</summary>
    public Quaternion Rotation;
    public float ScaleXY, ScaleZ;
    public uint Flags;
    public ulong Guid;
    public uint TintRow;
    /// <summary>lodLevel, parentIndex, parentInstance, numChildren, priorityLevel; null when absent.</summary>
    public long? Level, ParentIndex, ParentInstance, NumChildren, Priority;
    /// <summary>lodDist and childLodDist; null when absent.</summary>
    public double? LodDist, ChildLodDist;

    public long Lvl => Level ?? -1;
    public long Pi => ParentIndex ?? -1;
    public long Slot => ParentInstance ?? -1;
    public long Nc => NumChildren ?? -1;
    public float MaxScale => MathF.Max(MathF.Abs(ScaleXY), MathF.Abs(ScaleZ));
}

/// <summary>LOD data of one archetype definition.</summary>
public struct ArchLod
{
    public uint Hash;
    public float LodDist, HdTextureDist, BsRadius;
    public Vector3 BsCentre;
    public uint Flags;
    public ulong Key0, Key1, Key2;
}

public sealed class PropBatchRec
{
    public uint Archetype;
    public Vector3 Min, Max;
    public float LodDistance;
    /// <summary>44 bytes per instance: position, world rotation (x, y, z, w), scale per axis, tint RGBA.</summary>
    public byte[] Data;
    /// <summary>First instance in batch_props.bin (set when Data is written).</summary>
    public long First;
    public Vector3[] Positions;
    public int Count => Positions.Length;
}

public sealed class GrassBatchRec
{
    public uint Archetype;
    public Vector3 Min, Max, ScaleRange;
    public float LodDistance;
    /// <summary>20 bytes per instance (see <see cref="MapDump.ReadGrass"/>) and 3 source bytes per instance.</summary>
    public byte[] Data, Aux;
    /// <summary>First instance in batch_grass.bin (set when Data is written).</summary>
    public long First;
    public int Count;
}

public sealed class MloRec
{
    public uint Name;
    public List<int> Entities = new(), SetEntities = new();
    public Vector3 Min, Max;
    public List<(uint Name, List<int> Entities)> Rooms = new(), Sets = new();
}

public sealed class MloInstanceRec
{
    public uint Archetype;
    public Vector3 Position;
    /// <summary>Stored as the rotation itself (not inverted, unlike entities).</summary>
    public Quaternion Rotation;
    public uint[] AuthoredSets;
}

public sealed class LightRec
{
    public Vector3 Position, Direction, Tangent, Extents;
    public uint Colour;
    public int Type;
    public float Intensity, Range, FalloffExponent, ConeInner, ConeOuter;
    public uint TimeFlags;
}

public sealed class LightSetRec
{
    public bool OwnedByArchetype;
    public uint Archetype;
    public int EntityIndex = -1;
    public List<LightRec> Lights;
}

/// <summary>What the map build keeps of one meta resource.</summary>
public sealed class MapFileRec
{
    public string Id;
    public long Off;
    public bool HasMapData, IsGroup;
    public uint NameHash, ParentHash;
    public ulong Region;
    public EntityRec[] Entities = Array.Empty<EntityRec>();
    public List<ArchLod> Archetypes = new();
    public List<PropBatchRec> Props = new();
    public List<GrassBatchRec> Grass = new();
    /// <summary>True when the file declares batches (the LOD slot numbering counts them even when they fail to decode).</summary>
    public bool HasBatches;
    public List<MloRec> Mlos = new();
    public List<MloInstanceRec> Instances = new();
    public List<LightSetRec> LightSets = new();
    /// <summary>Union of the interiors' entity indices (entities in interior space).</summary>
    public HashSet<int> Interior = new();

    public string Space => (Mlos.Count > 0, HasMapData, IsGroup) switch
    {
        (true, true, _) => "world+interior",
        (true, false, _) => "interior",
        (false, _, true) => "group",
        _ => "world",
    };
}

/// <summary>Decodes one map meta resource into a <see cref="MapFileRec"/>.</summary>
public static class MapScan
{
    public static MapFileRec Read(FileStream f, IndexEntry e, string archiveId)
    {
        var sys = ResourceNames.ReadSys(f, e, out int used);
        if (sys == null || !MapMeta.IsMeta(sys)) return null;
        var m = Meta7a.Parse(new PedResource { Sys = sys });
        if (m == null) return null;
        var rec = new MapFileRec { Id = archiveId + "@" + e.Off.ToString("x"), Off = e.Off };
        var r = m.Resource;

        var roots = m.Objects(MapMeta.MapData);
        rec.HasMapData = roots.Count > 0;
        if (rec.HasMapData)
        {
            int o = roots[0];
            rec.NameHash = r.U32(o + 8);
            rec.ParentHash = r.U32(o + 0x68);
            long? region = MapMeta.Int(m, MapMeta.FindMember(m, MapMeta.MapData, 0x6c0f9c8c), o);
            rec.Region = region is >= 0 ? (ulong)region.Value : 0;
        }
        rec.IsGroup = m.Objects(MapMeta.EntityGroup).Count > 0;

        var entOffs = m.Objects(MapMeta.Entity);
        rec.Entities = ReadEntities(m, entOffs);
        foreach (int o in m.Objects(MapMeta.Archetype))
        {
            rec.Archetypes.Add(new ArchLod
            {
                Hash = r.U32(o + 0x74),
                LodDist = r.F32(o + 0x38),
                HdTextureDist = r.F32(o + 0x70),
                BsRadius = r.F32(o + 0x64),
                BsCentre = new Vector3(r.F32(o + 0x58), r.F32(o + 0x5C), r.F32(o + 0x60)),
                Flags = r.U32(o + 0x68),
                Key0 = r.U64(o + 0x08),
                Key1 = r.U64(o + 0x10),
                Key2 = r.U64(o + 0x28),
            });
        }
        ReadMlos(m, entOffs, rec);
        ReadInstances(m, rec);
        ReadLights(m, entOffs, rec);

        rec.HasBatches = m.Objects(MapMeta.PropBatch).Count > 0 || m.Objects(MapMeta.GrassBatch).Count > 0;
        if (rec.HasBatches)
        {
            var gfx = MapMeta.ReadGfx(f, e, sys, used);
            var mg = Meta7a.Parse(new PedResource { Sys = sys, Gfx = gfx });
            if (mg != null)
            {
                rec.Props = PropBatches(mg);
                rec.Grass = GrassBatches(mg);
            }
        }

        if (rec.Entities.Length == 0 && !rec.HasMapData && rec.Archetypes.Count == 0 && !rec.HasBatches && rec.Mlos.Count == 0
            && rec.Instances.Count == 0 && rec.LightSets.Count == 0)
            return null;
        foreach (var x in rec.Mlos)
        {
            rec.Interior.UnionWith(x.Entities);
            rec.Interior.UnionWith(x.SetEntities);
        }
        return rec;
    }

    // Entity fields located by member hash: lodLevel, parentIndex, parentInstance, numChildren, lodDist,
    // childLodDist, priorityLevel and the tint palette row.
    const uint FLevel = 0x6c8f1715, FParentIndex = 0xd89231bd, FParentInstance = 0xe74c3c23, FNumChildren = 0xa687ac89,
        FLodDist = 0xbf74dfa7, FChildLodDist = 0xca974bcd, FPriority = 0x2691f019, FTintRow = 0x3c852527;

    static EntityRec[] ReadEntities(Meta7a m, List<int> offs)
    {
        if (offs.Count == 0) return Array.Empty<EntityRec>();
        var r = m.Resource;
        var mLevel = MapMeta.FindMember(m, MapMeta.Entity, FLevel);
        var mPi = MapMeta.FindMember(m, MapMeta.Entity, FParentIndex);
        var mSlot = MapMeta.FindMember(m, MapMeta.Entity, FParentInstance);
        var mNc = MapMeta.FindMember(m, MapMeta.Entity, FNumChildren);
        var mLod = MapMeta.FindMember(m, MapMeta.Entity, FLodDist);
        var mChild = MapMeta.FindMember(m, MapMeta.Entity, FChildLodDist);
        var mPrio = MapMeta.FindMember(m, MapMeta.Entity, FPriority);
        var mTint = MapMeta.FindMember(m, MapMeta.Entity, FTintRow);
        var res = new EntityRec[offs.Count];
        for (int i = 0; i < offs.Count; i++)
        {
            int o = offs[i];
            long? tint = MapMeta.Int(m, mTint, o);
            res[i] = new EntityRec
            {
                Archetype = r.U32(o + 0x44),
                Position = new Vector3(r.F32(o + 0x38), r.F32(o + 0x3C), r.F32(o + 0x40)),
                Rotation = new Quaternion(r.F32(o + 0x10), r.F32(o + 0x14), r.F32(o + 0x18), r.F32(o + 0x1C)),
                ScaleXY = r.F32(o + 0x54),
                ScaleZ = r.F32(o + 0x58),
                Flags = r.U32(o + 0x48),
                Guid = r.U64(o + 0x20),
                TintRow = tint is > 0 and <= uint.MaxValue ? (uint)tint.Value : 0,
                Level = MapMeta.Int(m, mLevel, o),
                ParentIndex = MapMeta.Int(m, mPi, o),
                ParentInstance = MapMeta.Int(m, mSlot, o),
                NumChildren = MapMeta.Int(m, mNc, o),
                Priority = MapMeta.Int(m, mPrio, o),
                LodDist = MapMeta.Num(m, mLod, o),
                ChildLodDist = MapMeta.Num(m, mChild, o),
            };
        }
        return res;
    }

    static Vector3 V3(PedResource r, int o) => new(r.F32(o), r.F32(o + 4), r.F32(o + 8));

    /// <summary>Entity indices of a pointer array (u64 pointer to u64 entity pointers, u16 count) at <paramref name="at"/>.</summary>
    static List<int> EntityPtrs(Meta7a m, int at, Dictionary<int, int> ents)
    {
        var r = m.Resource;
        var res = new List<int>();
        int n = Math.Min((int)r.U16(at + 8), 100_000);
        if (m.Ptr(r.U64(at)) is not { } bp) return res;
        for (int i = 0; i < n; i++)
            if (m.Ptr(r.U64(bp.Item2 + 8 * i)) is { } eo && ents.TryGetValue(eo.Item2, out int idx))
                res.Add(idx);
        return res;
    }

    // Interior archetype: +0x40 / +0x4C bbox, +0x74 name, +0xC0 entity pointers, +0xF0 entity sets (each with its
    // name at +0 and entity pointers at +0x18), rooms (cd20d7a8: name e6e17f14, attached objects 8e05312c indexing
    // the interior's entity list).
    static void ReadMlos(Meta7a m, List<int> entOffs, MapFileRec rec)
    {
        var mlos = m.Objects(MapMeta.MloArchetype);
        if (mlos.Count == 0) return;
        var r = m.Resource;
        var ents = new Dictionary<int, int>(entOffs.Count);
        for (int i = 0; i < entOffs.Count; i++) ents[entOffs[i]] = i;
        int setSize = m.Structs.TryGetValue(MapMeta.EntitySet, out var ss) ? (int)ss.Size : 0;
        foreach (int o in mlos)
        {
            var x = new MloRec
            {
                Name = r.U32(o + 0x74),
                Min = V3(r, o + 0x40),
                Max = V3(r, o + 0x4C),
                Entities = EntityPtrs(m, o + 0xC0, ents),
            };
            if (setSize > 0 && m.Ptr(r.U64(o + 0xF0)) is { } sb)
            {
                int count = Math.Min((int)r.U16(o + 0xF8), 1000);
                for (int k = 0; k < count; k++)
                {
                    int so = sb.Item2 + k * setSize;
                    var es = EntityPtrs(m, so + 0x18, ents);
                    x.SetEntities.AddRange(es);
                    x.Sets.Add((r.U32(so), es));
                }
            }
            foreach (var (h, ro) in MapMeta.StructArray(m, MapMeta.MloArchetype, 0xcd20d7a8, o))
            {
                long? name = MapMeta.Int(m, MapMeta.FindMember(m, h, 0xe6e17f14), ro);
                var att = new List<int>();
                foreach (long i in MapMeta.IntArray(m, h, 0x8e05312c, ro))
                    if (i < x.Entities.Count) att.Add(x.Entities[(int)i]);
                x.Rooms.Add((name is >= 0 ? (uint)name.Value : 0, att));
            }
            rec.Mlos.Add(x);
        }
    }

    static void ReadInstances(Meta7a m, MapFileRec rec)
    {
        var r = m.Resource;
        foreach (int o in m.Objects(MapMeta.MloInstance))
        {
            rec.Instances.Add(new MloInstanceRec
            {
                Archetype = r.U32(o + 0x44),
                Position = V3(r, o + 0x38),
                Rotation = new Quaternion(r.F32(o + 0x10), r.F32(o + 0x14), r.F32(o + 0x18), r.F32(o + 0x1C)),
                AuthoredSets = AuthoredSets(m, o),
            });
        }
    }

    /// <summary>
    /// Entity sets authored for an interior instance (member 53df8649, an array of u32 hashes). Empty when there are
    /// none; null when the descriptor is not the expected one or does not resolve.
    /// </summary>
    static uint[] AuthoredSets(Meta7a m, int o)
    {
        if (!m.Structs.TryGetValue(MapMeta.MloInstance, out var def)) return null;
        var field = MapMeta.FindMember(m, MapMeta.MloInstance, 0x53df8649);
        if (field == null || field.Ty != 0x52 || field.Reference >= def.Members.Length || def.Members[field.Reference].Ty != 0x4a
            || field.Off + 12 > def.Size)
            return null;
        var r = m.Resource;
        int at = o + (int)field.Off;
        if (at + 12 > r.Sys.Length) return null;
        ulong ptr = r.U64(at);
        int count = r.U16(at + 8), capacity = r.U16(at + 10);
        if (ptr == 0 && count == 0) return Array.Empty<uint>();
        if (count > capacity) return null;
        int index = (int)(ptr & 0xFFF) - 1;
        long inner = (long)(ptr >> 20);
        if (index < 0 || index >= m.Blocks.Count) return null;
        var (kind, size, start) = m.Blocks[index];
        if (kind != 0x4a || start < 0 || inner + 4L * count > size) return null;
        long s = start + inner;
        if (s + 4L * count > r.Sys.Length) return null;
        var res = new uint[count];
        for (int i = 0; i < count; i++) res[i] = r.U32((int)s + 4 * i);
        return res;
    }

    // ---------------- batches ----------------

    static Quaternion MatToQuat(float[,] mm)
    {
        float t = mm[0, 0] + mm[1, 1] + mm[2, 2];
        float x, y, z, w;
        if (t > 0)
        {
            float s = MathF.Sqrt(t + 1) * 2;
            (x, y, z, w) = ((mm[2, 1] - mm[1, 2]) / s, (mm[0, 2] - mm[2, 0]) / s, (mm[1, 0] - mm[0, 1]) / s, 0.25f * s);
        }
        else if (mm[0, 0] > mm[1, 1] && mm[0, 0] > mm[2, 2])
        {
            float s = MathF.Sqrt(1 + mm[0, 0] - mm[1, 1] - mm[2, 2]) * 2;
            (x, y, z, w) = (0.25f * s, (mm[0, 1] + mm[1, 0]) / s, (mm[0, 2] + mm[2, 0]) / s, (mm[2, 1] - mm[1, 2]) / s);
        }
        else if (mm[1, 1] > mm[2, 2])
        {
            float s = MathF.Sqrt(1 + mm[1, 1] - mm[0, 0] - mm[2, 2]) * 2;
            (x, y, z, w) = ((mm[0, 1] + mm[1, 0]) / s, 0.25f * s, (mm[1, 2] + mm[2, 1]) / s, (mm[0, 2] - mm[2, 0]) / s);
        }
        else
        {
            float s = MathF.Sqrt(1 + mm[2, 2] - mm[0, 0] - mm[1, 1]) * 2;
            (x, y, z, w) = ((mm[0, 2] + mm[2, 0]) / s, (mm[1, 2] + mm[2, 1]) / s, 0.25f * s, (mm[1, 0] - mm[0, 1]) / s);
        }
        float l = MathF.Max(MathF.Sqrt(x * x + y * y + z * z + w * w), 1e-9f);
        return new Quaternion(x / l, y / l, z / l, w / l);
    }

    // Prop batch: +0x44 archetype, +0x60 LOD distance, +0x90 instance array, +0xA0 / +0xB0 bbox. Instance (64 B):
    // three rows of a 3x4 matrix (rotation and scale in xyz, world translation in w), +0x34 tint RGBA.
    static List<PropBatchRec> PropBatches(Meta7a m)
    {
        var r = m.Resource;
        var res = new List<PropBatchRec>();
        var mm = new float[3, 3];
        Span<byte> buf = stackalloc byte[44];
        foreach (int o in m.Objects(MapMeta.PropBatch))
        {
            var b = new PropBatchRec { Archetype = r.U32(o + 0x44), Min = V3(r, o + 0xA0), Max = V3(r, o + 0xB0), LodDistance = r.F32(o + 0x60) };
            var pos = new List<Vector3>();
            var data = new MemoryStream();
            if (m.Ptr(r.U64(o + 0x90)) is { } ap)
            {
                int n = r.U16(o + 0x98);
                for (int k = 0; k < n; k++)
                {
                    int q = ap.Item2 + 64 * k;
                    if (q + 64 > r.Sys.Length) break;
                    var s = new float[3];
                    for (int c = 0; c < 3; c++)
                    {
                        float a0 = r.F32(q + 4 * c), a1 = r.F32(q + 16 + 4 * c), a2 = r.F32(q + 32 + 4 * c);
                        s[c] = MathF.Sqrt(a0 * a0 + a1 * a1 + a2 * a2);
                        float d = MathF.Max(s[c], 1e-9f);
                        mm[0, c] = a0 / d;
                        mm[1, c] = a1 / d;
                        mm[2, c] = a2 / d;
                    }
                    var p = new Vector3(r.F32(q + 12), r.F32(q + 28), r.F32(q + 44));
                    var rot = MatToQuat(mm);
                    pos.Add(p);
                    float[] vals = { p.X, p.Y, p.Z, rot.X, rot.Y, rot.Z, rot.W, s[0], s[1], s[2] };
                    for (int i = 0; i < 10; i++) BitConverter.TryWriteBytes(buf.Slice(4 * i), vals[i]);
                    BitConverter.TryWriteBytes(buf.Slice(40), r.U32(q + 0x34));
                    data.Write(buf);
                }
            }
            b.Positions = pos.ToArray();
            b.Data = data.ToArray();
            res.Add(b);
        }
        return res;
    }

    // Grass batch: +0x44 archetype, +0x80 / +0x90 bbox, +0xA0 scale range, +0xB8 LOD distance, +0x178 instance array.
    // Instance (16 B): u16 x3 position quantised in the bbox, u8 normal x / y, u8 x3 colour, u8 scale, u8 ambient
    // occlusion, then u8 and u16 of unknown use (kept in the aux file).
    static List<GrassBatchRec> GrassBatches(Meta7a m)
    {
        var r = m.Resource;
        var res = new List<GrassBatchRec>();
        Span<byte> buf = stackalloc byte[20];
        foreach (int o in m.Objects(MapMeta.GrassBatch))
        {
            var lo = V3(r, o + 0x80);
            var hi = V3(r, o + 0x90);
            var b = new GrassBatchRec { Archetype = r.U32(o + 0x44), Min = lo, Max = hi, ScaleRange = V3(r, o + 0xA0), LodDistance = r.F32(o + 0xB8) };
            var data = new MemoryStream();
            var aux = new MemoryStream();
            int count = 0;
            if (m.Ptr(r.U64(o + 0x178)) is { } ap)
            {
                int n = r.U16(o + 0x180);
                for (int k = 0; k < n; k++)
                {
                    int q = ap.Item2 + 16 * k;
                    if (q + 16 > r.Sys.Length) break;
                    var bs = r.Sys.AsSpan(q, 16);
                    BitConverter.TryWriteBytes(buf, Deq(bs, 0, lo.X, hi.X));
                    BitConverter.TryWriteBytes(buf.Slice(4), Deq(bs, 1, lo.Y, hi.Y));
                    BitConverter.TryWriteBytes(buf.Slice(8), Deq(bs, 2, lo.Z, hi.Z));
                    // Normal x / y: the stored bytes map to -1..1 and back to the same byte.
                    buf[12] = bs[6];
                    buf[13] = bs[7];
                    buf[14] = bs[8];
                    buf[15] = bs[9];
                    buf[16] = bs[10];
                    buf[17] = bs[11];
                    buf[18] = bs[12];
                    buf[19] = 0;
                    data.Write(buf);
                    aux.WriteByte(bs[13]);
                    aux.WriteByte(bs[14]);
                    aux.WriteByte(bs[15]);
                    count++;
                }
            }
            b.Data = data.ToArray();
            b.Aux = aux.ToArray();
            b.Count = count;
            res.Add(b);
        }
        return res;
    }

    static float Deq(ReadOnlySpan<byte> b, int i, float lo, float hi) => lo + (hi - lo) * BitConverter.ToUInt16(b.Slice(2 * i, 2)) / 65535f;

    // ---------------- lights ----------------

    // Light extension (80 B): +0x08 name, +0x10 offset, +0x20 and +0x30 arrays of light records. Light record
    // (672 B): +0x120 local position, +0x144 24-bit hour mask, +0x1A0 direction, +0x1AC tangent, +0x288 RGB colour;
    // type, intensity, range (falloff), falloff exponent, cone angles and capsule extents by member hash.
    const uint LType = 0x1cbbbe30, LIntensity = 0xefcd993d, LFalloff = 0xcc6806e8, LFalloffExp = 0x2bb342ba,
        LConeInner = 0x455c3938, LConeOuter = 0xf8d9e344, LExtents = 0x2d3f79c0;

    static void ReadLights(Meta7a m, List<int> entOffs, MapFileRec rec)
    {
        if (!m.Structs.ContainsKey(MapMeta.LightExtension)) return;
        var r = m.Resource;
        foreach (int o in m.Objects(MapMeta.Archetype))
            foreach (var lights in ExtSets(m, o + 0x90))
                rec.LightSets.Add(new LightSetRec { OwnedByArchetype = true, Archetype = r.U32(o + 0x74), Lights = lights });
        for (int i = 0; i < entOffs.Count; i++)
            foreach (var lights in ExtSets(m, entOffs[i] + 0x28))
                rec.LightSets.Add(new LightSetRec { OwnedByArchetype = false, Archetype = r.U32(entOffs[i] + 0x44), EntityIndex = i, Lights = lights });
    }

    static IEnumerable<List<LightRec>> ExtSets(Meta7a m, int at)
    {
        var r = m.Resource;
        int n = Math.Min((int)r.U16(at + 8), 256);
        if (n == 0 || m.Ptr(r.U64(at)) is not { } bp) yield break;
        for (int i = 0; i < n; i++)
        {
            if (m.Ptr(r.U64(bp.Item2 + 8 * i)) is not { } ep || ep.Item1 != MapMeta.LightExtension) continue;
            var lights = new List<LightRec>();
            foreach (int arr in new[] { 0x20, 0x30 })
            {
                int eo = ep.Item2;
                int count = r.U16(eo + arr + 8);
                if (m.Ptr(r.U64(eo + arr)) is not { } lp || lp.Item1 != MapMeta.Light || count == 0 || count > 10_000) continue;
                for (int k = 0; k < count; k++)
                {
                    int o = lp.Item2 + k * 672;
                    if (o + 672 > r.Sys.Length) break;
                    lights.Add(LightAt(m, o));
                }
            }
            if (lights.Count > 0) yield return lights;
        }
    }

    static float N(Meta7a m, uint h, int o) => (float)(MapMeta.AnyNum(m, MapMeta.FindMember(m, MapMeta.Light, h), o) ?? 0);

    static LightRec LightAt(Meta7a m, int o)
    {
        var r = m.Resource;
        var ext = Vector3.Zero;
        var em = MapMeta.FindMember(m, MapMeta.Light, LExtents);
        if (em != null && m.Structs.TryGetValue(MapMeta.Light, out var sd))
        {
            int p = o + (int)em.Off;
            bool three = em.Ty is 0x32 or 0x33
                || (em.Ty == 0x50 && em.Extra == 3 && em.Reference < sd.Members.Length && sd.Members[em.Reference].Ty == 0x21);
            if (three) ext = V3(r, p);
        }
        uint rgb = (uint)(r.Sys[o + 0x288] << 16 | r.Sys[o + 0x289] << 8 | r.Sys[o + 0x28A]);
        return new LightRec
        {
            Position = V3(r, o + 0x120),
            Direction = V3(r, o + 0x1A0),
            Tangent = V3(r, o + 0x1AC),
            Extents = ext,
            Colour = rgb,
            Type = (int)N(m, LType, o),
            Intensity = N(m, LIntensity, o),
            Range = N(m, LFalloff, o),
            FalloffExponent = N(m, LFalloffExp, o),
            ConeInner = N(m, LConeInner, o),
            ConeOuter = N(m, LConeOuter, o),
            TimeFlags = r.U32(o + 0x144) & 0xFFFFFF,
        };
    }
}
