using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Numerics;
using System.Text;
using Vanta.Core.Engine;

namespace Vanta.Games.GTA6;

public sealed class Gta6DecodedBone
{
    public int Index { get; init; }
    public string Name { get; init; } = "";
    public uint Hash32 { get; init; }
    public ushort Tag16 { get; init; }
    public int ParentIndex { get; init; } = -1;
    public Quaternion Rotation { get; init; } = Quaternion.Identity;
    public Vector3 Position { get; init; }
    public Vector3 Scale { get; init; } = Vector3.One;
    public Matrix4x4 BindPoseInv { get; init; } = Matrix4x4.Identity;
}

public sealed class Gta6DecodedSkeleton
{
    public string Name { get; init; } = "";
    public List<Gta6DecodedBone> Bones { get; } = new List<Gta6DecodedBone>();
    public Dictionary<uint, int> HashToIndex { get; } = new Dictionary<uint, int>();

    public Skeleton ToEngineSkeleton()
    {
        var skel = new Skeleton { Name = Name };
        var arr = new Bone[Bones.Count];
        for (int i = 0; i < Bones.Count; i++)
        {
            var src = Bones[i];
            arr[i] = new Bone
            {
                Index = i,
                Name = src.Name,
                Position = src.Position,
                Rotation = src.Rotation,
                Scale = src.Scale,
                BindTransformInv = src.BindPoseInv,
            };
        }
        for (int i = 0; i < Bones.Count; i++)
        {
            int pi = Bones[i].ParentIndex;
            if (pi >= 0 && pi < arr.Length)
                arr[i].Parent = arr[pi];
        }
        skel.Bones = arr;
        skel.BuildBonesDictionary();
        skel.ResetBoneTransforms();
        return skel;
    }
}

public static class Gta6SkeletonDecoder
{
    private const ulong VirtBase = 0x50000000UL;

    private static int TryVPtr(ReadOnlySpan<byte> d1, ulong q)
    {
        if (q >= VirtBase && q < VirtBase + (ulong)d1.Length)
            return (int)(q - VirtBase);
        return -1;
    }

    private static string ReadCStr(ReadOnlySpan<byte> d1, int off, string fallback)
    {
        if (off < 0 || off >= d1.Length)
            return fallback;
        int max = Math.Min(d1.Length, off + 128);
        int end = off;
        while (end < max && d1[end] != 0) end++;
        if (end <= off)
            return fallback;
        return Encoding.ASCII.GetString(d1.Slice(off, end - off));
    }

    private static Matrix4x4 ReadMatrix4x4(ReadOnlySpan<byte> d1, int off)
    {
        return new Matrix4x4(
            BinaryPrimitives.ReadSingleLittleEndian(d1.Slice(off + 0, 4)),
            BinaryPrimitives.ReadSingleLittleEndian(d1.Slice(off + 4, 4)),
            BinaryPrimitives.ReadSingleLittleEndian(d1.Slice(off + 8, 4)),
            0f,
            BinaryPrimitives.ReadSingleLittleEndian(d1.Slice(off + 16, 4)),
            BinaryPrimitives.ReadSingleLittleEndian(d1.Slice(off + 20, 4)),
            BinaryPrimitives.ReadSingleLittleEndian(d1.Slice(off + 24, 4)),
            0f,
            BinaryPrimitives.ReadSingleLittleEndian(d1.Slice(off + 32, 4)),
            BinaryPrimitives.ReadSingleLittleEndian(d1.Slice(off + 36, 4)),
            BinaryPrimitives.ReadSingleLittleEndian(d1.Slice(off + 40, 4)),
            0f,
            BinaryPrimitives.ReadSingleLittleEndian(d1.Slice(off + 48, 4)),
            BinaryPrimitives.ReadSingleLittleEndian(d1.Slice(off + 52, 4)),
            BinaryPrimitives.ReadSingleLittleEndian(d1.Slice(off + 56, 4)),
            1f
        );
    }

    private static Gta6DecodedSkeleton TryParseAt(ReadOnlySpan<byte> d1, int skelOff, string name)
    {
        if (skelOff < 0 || skelOff + 0x70 > d1.Length)
            return null;

        int boneData = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(skelOff + 0x28, 8)));
        int invMats = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(skelOff + 0x30, 8)));
        int parentIx = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(skelOff + 0x40, 8)));
        int bonesCnt = BinaryPrimitives.ReadUInt16LittleEndian(d1.Slice(skelOff + 0x6C, 2));

        if (boneData < 0 || invMats < 0 || parentIx < 0 || bonesCnt < 1 || bonesCnt > 2048)
            return null;
        if (boneData + bonesCnt * 0x50 > d1.Length || invMats + bonesCnt * 64 > d1.Length || parentIx + bonesCnt * 2 > d1.Length)
            return null;
        if (BinaryPrimitives.ReadInt16LittleEndian(d1.Slice(parentIx, 2)) != -1)
            return null;

        var skel = new Gta6DecodedSkeleton { Name = name };
        for (int i = 0; i < bonesCnt; i++)
        {
            int bo = boneData + i * 0x50;
            var rot = new Quaternion(
                BinaryPrimitives.ReadSingleLittleEndian(d1.Slice(bo + 0, 4)),
                BinaryPrimitives.ReadSingleLittleEndian(d1.Slice(bo + 4, 4)),
                BinaryPrimitives.ReadSingleLittleEndian(d1.Slice(bo + 8, 4)),
                BinaryPrimitives.ReadSingleLittleEndian(d1.Slice(bo + 12, 4))
            );
            var pos = new Vector3(
                BinaryPrimitives.ReadSingleLittleEndian(d1.Slice(bo + 16, 4)),
                BinaryPrimitives.ReadSingleLittleEndian(d1.Slice(bo + 20, 4)),
                BinaryPrimitives.ReadSingleLittleEndian(d1.Slice(bo + 24, 4))
            );
            uint h32 = BinaryPrimitives.ReadUInt32LittleEndian(d1.Slice(bo + 0x1C, 4));
            var scl = new Vector3(
                BinaryPrimitives.ReadSingleLittleEndian(d1.Slice(bo + 32, 4)),
                BinaryPrimitives.ReadSingleLittleEndian(d1.Slice(bo + 36, 4)),
                BinaryPrimitives.ReadSingleLittleEndian(d1.Slice(bo + 40, 4))
            );
            int np = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(bo + 0x30, 8)));
            string bname = ReadCStr(d1, np, $"bone_{i}");
            ushort tag16 = BinaryPrimitives.ReadUInt16LittleEndian(d1.Slice(bo + 0x4A, 2));
            short parent = BinaryPrimitives.ReadInt16LittleEndian(d1.Slice(parentIx + i * 2, 2));
            var inv = ReadMatrix4x4(d1, invMats + i * 64);

            skel.Bones.Add(new Gta6DecodedBone
            {
                Index = i,
                Name = bname,
                Hash32 = h32,
                Tag16 = tag16,
                ParentIndex = parent,
                Rotation = rot,
                Position = pos,
                Scale = scl,
                BindPoseInv = inv,
            });
            skel.HashToIndex[h32] = i;
        }
        return skel;
    }

    public static Gta6DecodedSkeleton DecodeSkeleton(ReadOnlySpan<byte> d1, string name = "gta6_skeleton")
    {
        if (d1.Length < 0x20)
            return null;
        int p18 = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(0x18, 8)));
        if (p18 < 0)
            return null;

        // 1) Direct Drawable -> Skeleton at d1+0x18
        var direct = TryParseAt(d1, p18, name);
        if (direct != null)
            return direct;

        // 2) Fragment (#ft) -> Drawable at d1+0x18 -> Skeleton at drw+0x18
        if (p18 + 0x20 <= d1.Length)
        {
            int skOff = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(p18 + 0x18, 8)));
            if (skOff >= 0)
            {
                if (d1.Length >= 0xB0)
                {
                    int fnOff = TryVPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(0xA8, 8)));
                    name = ReadCStr(d1, fnOff, name);
                }
                return TryParseAt(d1, skOff, name);
            }
        }
        return null;
    }
}
