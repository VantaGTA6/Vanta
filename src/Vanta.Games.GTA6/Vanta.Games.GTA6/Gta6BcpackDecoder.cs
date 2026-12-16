using System;
using System.Buffers.Binary;
using System.IO;
using System.Reflection;

namespace Vanta.Games.GTA6;

/// <summary>
/// Xbox Series DirectStorage BCPack software decompressor (BC1, BC3, BC4, BC5, BC6H, BC7).
/// Ported from Marvisak/VIctory `crates/victory-formats/src/bcpack.rs` (GPL-3.0-or-later).
/// Loads static rANS model, rank, BC7 control, and dictionary tables from embedded `bcpack-tables.bin`.
/// Resolved BC7 history states are cross-checked against the local SixNG decoder.
/// </summary>
public static class Gta6BcpackDecoder
{
    private const int Models = 128;
    private const int Buckets = 9;
    private const int History = 256;
    private const int Dictionary = 255;
    private const uint Low = 1u << 24;
    private const int RoundBytes = 8;

    public const int TablesSize =
        Models * Buckets * 2
        + 256 + 64 + 256 + 64 + 64
        + 512 * 2
        + Dictionary * (6 + 16 + 8 + 32 + 2 + 16 + 4 + 32 + 25 + 33 + 50 + 66);

    internal struct PlainEntry
    {
        public byte[] Ep; // 8
        public byte[] Ix; // 32
    }

    internal struct Bc6Ep
    {
        public ushort[] E; // 12 (4x3)
    }

    internal struct Bc6Ix
    {
        public byte Mode;
        public short[] Ix; // 16
    }

    internal struct Bc7Ep
    {
        public ushort Ctrl;
        public ushort[] Rows; // 24 (3x8)
    }

    internal struct Bc7Ix
    {
        public byte Bits0;
        public byte Bits1;
        public short[] Ix0; // 16
        public short[] Ix1; // 16
    }

    public sealed class Tables
    {
        internal readonly uint[][] Freq = new uint[Models][];
        internal readonly uint[][] Start = new uint[Models][];
        internal readonly byte[][] Bucket = new byte[Models][];
        internal readonly ulong[][] Recip = new ulong[Models][];

        internal readonly byte[] Rank1 = new byte[256];
        internal readonly byte[] Rank3A = new byte[64];
        internal readonly byte[] Rank3C = new byte[256];
        internal readonly byte[] Rank4 = new byte[64];
        internal readonly byte[] Rank5 = new byte[64];
        internal readonly ushort[] Ctrl7 = new ushort[512];

        internal readonly PlainEntry[] Bc1 = new PlainEntry[Dictionary];
        internal readonly PlainEntry[] Bc3 = new PlainEntry[Dictionary];
        internal readonly PlainEntry[] Bc4 = new PlainEntry[Dictionary];
        internal readonly PlainEntry[] Bc5 = new PlainEntry[Dictionary];
        internal readonly (Bc6Ep Ep, Bc6Ix Ix)[] Bc6 = new (Bc6Ep, Bc6Ix)[Dictionary];
        internal readonly (Bc7Ep Ep, Bc7Ix Ix)[] Bc7 = new (Bc7Ep, Bc7Ix)[Dictionary];

        public Tables(byte[] bytes)
        {
            if (bytes.Length != TablesSize)
                throw new InvalidDataException($"BCPack table size mismatch: {bytes.Length} != {TablesSize}");

            int off = 0;
            byte ReadU8() => bytes[off++];
            ushort ReadU16() { ushort v = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(off, 2)); off += 2; return v; }

            for (int m = 0; m < Models; m++)
            {
                var fm = new uint[Buckets];
                var sm = new uint[Buckets + 1];
                var bm = new byte[256];
                var rm = new ulong[Buckets];
                for (int b = 0; b < Buckets; b++) fm[b] = ReadU16();
                int used = m / 16 + 2;
                uint at = 0;
                for (int b = 0; b < used; b++)
                {
                    if (fm[b] == 0) throw new InvalidDataException($"BCPack model {m} bucket {b} is empty");
                    sm[b] = at;
                    rm[b] = ((1UL << 32) + fm[b] - 1UL) / fm[b];
                    at += fm[b] << (b > 0 ? b - 1 : 0);
                }
                if (at != 65536u) throw new InvalidDataException($"BCPack model {m} does not tile 65536");
                for (int b = used; b <= Buckets; b++) sm[b] = 65536u;
                for (int w = 0; w < 256; w++)
                {
                    uint first = (uint)w << 8;
                    byte c = 0;
                    for (int b = 1; b <= Buckets; b++)
                    {
                        if (sm[b] <= first) c++;
                        else break;
                    }
                    bm[w] = c;
                }
                Freq[m] = fm;
                Start[m] = sm;
                Bucket[m] = bm;
                Recip[m] = rm;
            }

            bytes.AsSpan(off, 256).CopyTo(Rank1); off += 256;
            bytes.AsSpan(off, 64).CopyTo(Rank3A); off += 64;
            bytes.AsSpan(off, 256).CopyTo(Rank3C); off += 256;
            bytes.AsSpan(off, 64).CopyTo(Rank4); off += 64;
            bytes.AsSpan(off, 64).CopyTo(Rank5); off += 64;
            for (int i = 0; i < 512; i++) Ctrl7[i] = ReadU16();

            PlainEntry[] ReadPlain(int epN, int ixN)
            {
                var arr = new PlainEntry[Dictionary];
                for (int i = 0; i < Dictionary; i++)
                {
                    var ep = new byte[8];
                    var ix = new byte[32];
                    bytes.AsSpan(off, epN).CopyTo(ep); off += epN;
                    bytes.AsSpan(off, ixN).CopyTo(ix); off += ixN;
                    arr[i] = new PlainEntry { Ep = ep, Ix = ix };
                }
                return arr;
            }

            Bc1 = ReadPlain(6, 16);
            Bc3 = ReadPlain(8, 32);
            Bc4 = ReadPlain(2, 16);
            Bc5 = ReadPlain(4, 32);

            for (int i = 0; i < Dictionary; i++)
            {
                _ = ReadU8(); // endpoint mode byte unused
                var e = new ushort[12];
                for (int k = 0; k < 12; k++) e[k] = ReadU16();
                byte imode = ReadU8();
                var ix = new short[16];
                for (int k = 0; k < 16; k++) ix[k] = (short)ReadU16();
                Bc6[i] = (new Bc6Ep { E = e }, new Bc6Ix { Mode = imode, Ix = ix });
            }

            for (int i = 0; i < Dictionary; i++)
            {
                ushort ctrl = ReadU16();
                var rows = new ushort[24];
                for (int k = 0; k < 24; k++) rows[k] = ReadU16();
                byte b0 = ReadU8(), b1 = ReadU8();
                // The first index follows the widths immediately.
                var ix0 = new short[16];
                var ix1 = new short[16];
                for (int k = 0; k < 16; k++) ix0[k] = (short)ReadU16();
                for (int k = 0; k < 16; k++) ix1[k] = (short)ReadU16();
                Bc7[i] = (new Bc7Ep { Ctrl = ctrl, Rows = rows }, new Bc7Ix { Bits0 = b0, Bits1 = b1, Ix0 = ix0, Ix1 = ix1 });
            }
        }
    }

    private static readonly Lazy<Tables> BuiltinTablesLazy = new Lazy<Tables>(() =>
    {
        var asm = Assembly.GetExecutingAssembly();
        string resName = null;
        foreach (string n in asm.GetManifestResourceNames())
        {
            if (n.EndsWith("bcpack-tables.bin", StringComparison.OrdinalIgnoreCase))
            {
                resName = n;
                break;
            }
        }
        if (resName == null)
            throw new FileNotFoundException("Embedded resource bcpack-tables.bin not found in Vanta.Games.GTA6.");
        using var s = asm.GetManifestResourceStream(resName);
        byte[] buf = new byte[TablesSize];
        s.ReadExactly(buf, 0, buf.Length);
        return new Tables(buf);
    });

    public static Tables BuiltinTables => BuiltinTablesLazy.Value;

    public static bool CanDecode(int bcMode) => bcMode is 1 or 3 or 4 or 5 or 6 or 7;

    private struct Lane
    {
        public byte Width;
        public byte Phase;
        public bool Long;
        public bool Reset;
        public byte Model;
        public bool Need;
        public int Latch; // -1 = none
        public int Out;   // -1 = none
        public bool Stalled;
        public uint X;
        public uint Left;
    }

    private static bool DecodeLanes(Tables t, ReadOnlySpan<byte> widths, int per, int blocks, ReadOnlySpan<byte> src, byte[] records)
    {
        int nlanes = widths.Length;
        int stride = nlanes * per;
        int totalPos = blocks * per;
        Span<Lane> lanes = stackalloc Lane[nlanes];
        for (int j = 0; j < nlanes; j++)
        {
            lanes[j].Width = widths[j];
            lanes[j].Need = true;
            lanes[j].Latch = -1;
            lanes[j].Out = -1;
        }

        uint full = (1u << nlanes) - 1u;
        int pos = 0, at = 0, srcPos = 0, idle = 0;
        uint done = 0;

        while (pos < totalPos)
        {
            int taken = 0;
            bool moved = false;
            for (int j = 0; j < nlanes; j++)
            {
                uint bit = 1u << j;
                int before = taken;
                ref var lane = ref lanes[j];

                if (!lane.Stalled)
                {
                    if (lane.Phase != 3)
                    {
                        if (lane.Latch >= 0)
                        {
                            byte b = (byte)lane.Latch;
                            lane.Latch = -1;
                            lane.Need = true;
                            if (lane.Phase == 0)
                            {
                                int group = lane.Width - (b >> 6);
                                lane.Model = (byte)(group * 16 + (b & 15));
                                lane.Reset = (b & 0x10) != 0;
                                lane.Long = (b & 0x20) != 0;
                                lane.Left = 0;
                                lane.Phase = 1;
                            }
                            else if (lane.Phase == 1)
                            {
                                if (lane.Long)
                                {
                                    lane.Left = b;
                                    lane.Phase = 2;
                                }
                                else
                                {
                                    lane.Left = (uint)b + 1u;
                                    lane.Phase = 3;
                                }
                            }
                            else
                            {
                                lane.Left = (((uint)b << 8) | lane.Left) + 257u;
                                lane.Phase = 3;
                            }
                        }
                    }
                    else
                    {
                        uint x = lane.X;
                        if (x < Low && lane.Latch >= 0)
                        {
                            byte b = (byte)lane.Latch;
                            lane.Latch = -1;
                            lane.Left = unchecked(lane.Left - 1u);
                            x = (x << 8) | b;
                        }
                        lane.Need = lane.Left != 0 && lane.Latch < 0;
                        if (x > Low)
                        {
                            int m = lane.Model;
                            uint[] fm = t.Freq[m];
                            uint[] sm = t.Start[m];
                            uint slot = x & 0xFFFFu;
                            int bk = t.Bucket[m][slot >> 8];
                            while (sm[bk + 1] <= slot) bk++;
                            uint sym, f, rem;
                            if (bk == 0)
                            {
                                sym = 0;
                                f = fm[0] - 1u;
                                rem = unchecked(slot - 1u);
                            }
                            else
                            {
                                uint offset = slot - sm[bk];
                                uint q = (uint)((offset * t.Recip[m][bk]) >> 32);
                                sym = (1u << (bk - 1)) + q;
                                f = fm[bk];
                                rem = offset - q * f;
                            }
                            lane.X = unchecked((x >> 16) * f + rem);
                            lane.Out = (byte)sym;
                        }
                        else if (lane.Left != 0)
                        {
                            lane.X = x;
                        }
                        else
                        {
                            lane.Phase = 0;
                            lane.Need = lane.Latch < 0;
                            if (lane.Reset) lane.X = 0;
                        }
                    }
                }

                bool waiting = lane.Out >= 0 && (done & bit) != 0;
                if (lane.Need && !waiting && taken < RoundBytes)
                {
                    if (srcPos < src.Length)
                    {
                        lane.Latch = src[srcPos++];
                        taken++;
                    }
                }
                lane.Stalled = (lane.Need && before >= RoundBytes) || waiting;
                if (!lane.Stalled && lane.Out >= 0)
                {
                    records[at + j * per] = (byte)lane.Out;
                    lane.Out = -1;
                    done |= bit;
                    moved = true;
                }
            }

            if (done == full)
            {
                pos++;
                at += (pos % per == 0) ? (stride - per + 1) : 1;
                done = 0;
                moved = true;
            }
            idle = (taken > 0 || moved) ? 0 : (idle + 1);
            if (idle > 3) return false;
        }
        return true;
    }

    private static byte Interleave4(byte a, byte b)
    {
        int sa = (a & 1) | ((a & 2) << 1) | ((a & 4) << 2) | ((a & 8) << 3);
        int sb = (b & 1) | ((b & 2) << 1) | ((b & 4) << 2) | ((b & 8) << 3);
        return (byte)(sa | (sb << 1));
    }

    private static (int EpRef, int IxRef) References(byte[] s, int ro, bool paired)
    {
        byte d, ix;
        if (paired)
        {
            d = Interleave4(s[ro], s[ro + 1]);
            ix = Interleave4(s[ro + 2], s[ro + 3]);
        }
        else
        {
            d = s[ro];
            ix = s[ro + 1];
        }
        byte delta = (byte)((d >> 1) ^ unchecked((byte)-(d & 1)));
        return (unchecked((byte)(ix + delta)), ix);
    }

    private static byte Zz(byte v, int bits)
    {
        byte mask = (byte)((1 << bits) - 1);
        return (byte)(((v >> 1) ^ ((v & 1) != 0 ? mask : 0)) & mask);
    }

    private static (short A, short B) Nibbles(byte b, bool oddFirst)
    {
        int ev = (b & 1) | ((b >> 1) & 2) | ((b >> 2) & 4) | ((b >> 3) & 8);
        int od = ((b >> 1) & 1) | ((b >> 2) & 2) | ((b >> 3) & 4) | ((b >> 4) & 8);
        short zev = (short)((ev >> 1) ^ -(ev & 1));
        short zod = (short)((od >> 1) ^ -(od & 1));
        return oddFirst ? (zod, zev) : (zev, zod);
    }

    private static short AddIndex(short cur, byte bits, short refv, byte refBits)
    {
        if (bits == 0) return 0;
        ushort upCur = (ushort)((ushort)cur << (16 - bits));
        ushort upRef = (refBits == 0 || refBits > 16) ? (ushort)0 : (ushort)((ushort)refv << (16 - refBits));
        short sum = unchecked((short)(upCur + upRef));
        return (short)(sum >> (16 - bits));
    }

    private static readonly uint[] Bc1Code = { 0, 2, 3, 1 };
    private static readonly ulong[] Bc4Code = { 0, 2, 3, 4, 5, 6, 7, 1 };

    private static readonly byte[] Anchor2 =
    {
        15,15,15,15,15,15,15,15,15,15,15,15,15,15,15,15,15, 2, 8, 2, 2, 8, 8,15, 2, 8, 2, 2, 8, 8, 2, 2,
        15,15, 6, 8, 2, 8,15,15, 2, 8, 2, 2, 2,15,15, 6, 6, 2, 6, 8,15,15, 2, 2,15,15,15,15,15, 2, 2,15,
    };
    private static readonly byte[] Anchor3A =
    {
         3, 3,15,15, 8, 3,15,15, 8, 8, 6, 6, 6, 5, 3, 3, 3, 3, 8,15, 3, 3, 6,10, 5, 8, 8, 6, 8, 5,15,15,
         8,15, 3, 5, 6,10, 8,15,15, 3,15, 5,15,15,15,15, 3,15, 5, 5, 5, 8, 5,10, 5,10, 8,13,15,12, 3, 3,
    };
    private static readonly byte[] Anchor3B =
    {
        15, 8, 8, 3,15,15, 3, 8,15,15,15,15,15,15,15, 8,15, 8,15, 3,15, 8,15, 8, 3,15, 6,10,15,15,10, 8,
        15, 3,15,10,10, 8, 9,10, 6,15, 8,15, 3, 6, 6, 8,15, 3,15,15,15,15,15,15,15,15,15,15, 3,15,15, 8,
    };
    private static readonly byte[][] Bc7Bits =
    {
        new byte[] {4,4,4,0}, new byte[] {6,6,6,0}, new byte[] {5,5,5,0}, new byte[] {7,7,7,0},
        new byte[] {5,5,5,6}, new byte[] {7,7,7,8}, new byte[] {7,7,7,7}, new byte[] {5,5,5,5},
    };
    private static readonly byte[][] Bc7Index =
    {
        new byte[] {3,0}, new byte[] {3,0}, new byte[] {2,0}, new byte[] {2,0},
        new byte[] {3,2}, new byte[] {2,2}, new byte[] {4,0}, new byte[] {2,0},
    };
    private static readonly bool[] Bc7Pbits = { true, true, false, true, false, false, true, true };

    private static readonly byte[][] Bc6Bits =
    {
        new byte[] {0,0,0,0}, new byte[] {10,5,5,5}, new byte[] {7,6,6,6}, new byte[] {11,5,4,4},
        new byte[] {11,4,5,4}, new byte[] {11,4,4,5}, new byte[] {9,5,5,5}, new byte[] {8,6,5,5},
        new byte[] {8,5,6,5}, new byte[] {8,5,5,6}, new byte[] {6,6,6,6}, new byte[] {10,10,10,10},
        new byte[] {11,9,9,9}, new byte[] {12,8,8,8}, new byte[] {16,4,4,4},
    };
    private static readonly (ulong Code, int Width)[] Bc6Code =
    {
        (0,0),(0,2),(1,2),(2,5),(6,5),(10,5),(14,5),(18,5),(22,5),(26,5),(30,5),(3,5),(7,5),(11,5),(15,5),
    };
    private readonly record struct Run(byte Ch, byte Ep, byte First, byte Len);
    private static Run R(byte ch, byte ep, byte first, byte len) => new(ch, ep, first, len);
    private static readonly Run DRun = new(3, 0, 0, 5);
    private static readonly Run[][] Bc6Layout =
    {
        Array.Empty<Run>(),
        new[] { R(1,2,4,1),R(2,2,4,1),R(2,3,4,1),R(0,0,0,10),R(1,0,0,10),R(2,0,0,10),R(0,1,0,5),R(1,3,4,1),R(1,2,0,4),R(1,1,0,5),R(2,3,0,1),R(1,3,0,4),R(2,1,0,5),R(2,3,1,1),R(2,2,0,4),R(0,2,0,5),R(2,3,2,1),R(0,3,0,5),R(2,3,3,1),DRun },
        new[] { R(1,2,5,1),R(1,3,4,1),R(1,3,5,1),R(0,0,0,7),R(2,3,0,1),R(2,3,1,1),R(2,2,4,1),R(1,0,0,7),R(2,2,5,1),R(2,3,2,1),R(1,2,4,1),R(2,0,0,7),R(2,3,3,1),R(2,3,5,1),R(2,3,4,1),R(0,1,0,6),R(1,2,0,4),R(1,1,0,6),R(1,3,0,4),R(2,1,0,6),R(2,2,0,4),R(0,2,0,6),R(0,3,0,6),DRun },
        new[] { R(0,0,0,10),R(1,0,0,10),R(2,0,0,10),R(0,1,0,5),R(0,0,10,1),R(1,2,0,4),R(1,1,0,4),R(1,0,10,1),R(2,3,0,1),R(1,3,0,4),R(2,1,0,4),R(2,0,10,1),R(2,3,1,1),R(2,2,0,4),R(0,2,0,5),R(2,3,2,1),R(0,3,0,5),R(2,3,3,1),DRun },
        new[] { R(0,0,0,10),R(1,0,0,10),R(2,0,0,10),R(0,1,0,4),R(0,0,10,1),R(1,3,4,1),R(1,2,0,4),R(1,1,0,5),R(1,0,10,1),R(1,3,0,4),R(2,1,0,4),R(2,0,10,1),R(2,3,1,1),R(2,2,0,4),R(0,2,0,4),R(2,3,0,1),R(2,3,2,1),R(0,3,0,4),R(1,2,4,1),R(2,3,3,1),DRun },
        new[] { R(0,0,0,10),R(1,0,0,10),R(2,0,0,10),R(0,1,0,4),R(0,0,10,1),R(2,2,4,1),R(1,2,0,4),R(1,1,0,4),R(1,0,10,1),R(2,3,0,1),R(1,3,0,4),R(2,1,0,5),R(2,0,10,1),R(2,2,0,4),R(0,2,0,4),R(2,3,1,1),R(2,3,2,1),R(0,3,0,4),R(2,3,4,1),R(2,3,3,1),DRun },
        new[] { R(0,0,0,9),R(2,2,4,1),R(1,0,0,9),R(1,2,4,1),R(2,0,0,9),R(2,3,4,1),R(0,1,0,5),R(1,3,4,1),R(1,2,0,4),R(1,1,0,5),R(2,3,0,1),R(1,3,0,4),R(2,1,0,5),R(2,3,1,1),R(2,2,0,4),R(0,2,0,5),R(2,3,2,1),R(0,3,0,5),R(2,3,3,1),DRun },
        new[] { R(0,0,0,8),R(1,3,4,1),R(2,2,4,1),R(1,0,0,8),R(2,3,2,1),R(1,2,4,1),R(2,0,0,8),R(2,3,3,1),R(2,3,4,1),R(0,1,0,6),R(1,2,0,4),R(1,1,0,5),R(2,3,0,1),R(1,3,0,4),R(2,1,0,5),R(2,3,1,1),R(2,2,0,4),R(0,2,0,6),R(0,3,0,6),DRun },
        new[] { R(0,0,0,8),R(2,3,0,1),R(2,2,4,1),R(1,0,0,8),R(1,2,5,1),R(1,2,4,1),R(2,0,0,8),R(1,3,5,1),R(2,3,4,1),R(0,1,0,5),R(1,3,4,1),R(1,2,0,4),R(1,1,0,6),R(1,3,0,4),R(2,1,0,5),R(2,3,1,1),R(2,2,0,4),R(0,2,0,5),R(2,3,2,1),R(0,3,0,5),R(2,3,3,1),DRun },
        new[] { R(0,0,0,8),R(2,3,1,1),R(2,2,4,1),R(1,0,0,8),R(2,2,5,1),R(1,2,4,1),R(2,0,0,8),R(2,3,5,1),R(2,3,4,1),R(0,1,0,5),R(1,3,4,1),R(1,2,0,4),R(1,1,0,5),R(2,3,0,1),R(1,3,0,4),R(2,1,0,6),R(2,2,0,4),R(0,2,0,5),R(2,3,2,1),R(0,3,0,5),R(2,3,3,1),DRun },
        new[] { R(0,0,0,6),R(1,3,4,1),R(2,3,0,1),R(2,3,1,1),R(2,2,4,1),R(1,0,0,6),R(1,2,5,1),R(2,2,5,1),R(2,3,2,1),R(1,2,4,1),R(2,0,0,6),R(1,3,5,1),R(2,3,3,1),R(2,3,5,1),R(2,3,4,1),R(0,1,0,6),R(1,2,0,4),R(1,1,0,6),R(1,3,0,4),R(2,1,0,6),R(2,2,0,4),R(0,2,0,6),R(0,3,0,6),DRun },
        new[] { R(0,0,0,10),R(1,0,0,10),R(2,0,0,10),R(0,1,0,10),R(1,1,0,10),R(2,1,0,10) },
        new[] { R(0,0,0,10),R(1,0,0,10),R(2,0,0,10),R(0,1,0,9),R(0,0,10,1),R(1,1,0,9),R(1,0,10,1),R(2,1,0,9),R(2,0,10,1) },
        new[] { R(0,0,0,10),R(1,0,0,10),R(2,0,0,10),R(0,1,0,8),R(0,0,10,2),R(1,1,0,8),R(1,0,10,2),R(2,1,0,8),R(2,0,10,2) },
        new[] { R(0,0,0,10),R(1,0,0,10),R(2,0,0,10),R(0,1,0,4),R(0,0,10,6),R(1,1,0,4),R(1,0,10,6),R(2,1,0,4),R(2,0,10,6) },
    };

    private struct BitWriter128
    {
        public ulong Lo;
        public ulong Hi;
        public int At;

        public void Put(ulong value, int n)
        {
            if (n > 0 && At < 128)
            {
                ulong mask = n >= 64 ? ulong.MaxValue : ((1UL << n) - 1UL);
                ulong v = value & mask;
                if (At < 64)
                {
                    Lo |= v << At;
                    if (At + n > 64) Hi |= v >> (64 - At);
                }
                else
                {
                    Hi |= v << (At - 64);
                }
            }
            At += n;
        }

        public void WriteTo(Span<byte> dst)
        {
            BinaryPrimitives.WriteUInt64LittleEndian(dst.Slice(0, 8), Lo);
            BinaryPrimitives.WriteUInt64LittleEndian(dst.Slice(8, 8), Hi);
        }
    }

    private static void DecodePlain(int bc, byte[] rec, int stride, int blocks, Tables t, byte[] dst)
    {
        bool paired = bc is 3 or 5;
        PlainEntry[] dict = bc switch { 1 => t.Bc1, 3 => t.Bc3, 4 => t.Bc4, _ => t.Bc5 };
        var zero = new PlainEntry { Ep = new byte[8], Ix = new byte[32] };
        var hist = new PlainEntry[History];
        for (int i = 0; i < History; i++) hist[i] = new PlainEntry { Ep = new byte[8], Ix = new byte[32] };

        for (int i = 0; i < blocks; i++)
        {
            int ro = i * stride;
            var (epRef, ixRef) = References(rec, ro, paired);
            byte[] rEp = epRef == 0 ? zero.Ep : (epRef <= i ? hist[(i - epRef) & 0xFF].Ep : dict[epRef - i - 1].Ep);
            byte[] rIx = ixRef == 0 ? zero.Ix : (ixRef <= i ? hist[(i - ixRef) & 0xFF].Ix : dict[ixRef - i - 1].Ix);
            byte[] ep = hist[i & 0xFF].Ep;
            byte[] ix = hist[i & 0xFF].Ix;

            if (bc == 1)
            {
                ep[0] = (byte)((Zz(rec[ro + 2], 5) + rEp[0]) & 31);
                ep[1] = (byte)((Zz(rec[ro + 3], 6) + rEp[1]) & 63);
                ep[2] = (byte)((Zz(rec[ro + 4], 5) + rEp[2]) & 31);
                ep[3] = (byte)((Zz(rec[ro + 5], 5) + rEp[3]) & 31);
                ep[4] = (byte)((Zz(rec[ro + 6], 6) + rEp[4]) & 63);
                ep[5] = (byte)((Zz(rec[ro + 7], 5) + rEp[5]) & 31);
                for (int q = 0; q < 4; q++)
                {
                    byte v = t.Rank1[rec[ro + 8 + q]];
                    int b = (q >> 1) * 8 + (q & 1) * 2;
                    ix[b] = (byte)(((v & 3) + rIx[b]) & 3);
                    ix[b + 1] = (byte)((((v >> 2) & 3) + rIx[b + 1]) & 3);
                    ix[b + 4] = (byte)((((v >> 4) & 3) + rIx[b + 4]) & 3);
                    ix[b + 5] = (byte)((((v >> 6) & 3) + rIx[b + 5]) & 3);
                }
                ushort c0 = (ushort)((ep[0] << 11) | (ep[1] << 5) | ep[2]);
                ushort c1 = (ushort)((ep[3] << 11) | (ep[4] << 5) | ep[5]);
                uint bits = 0;
                for (int p = 0; p < 16; p++) bits |= Bc1Code[ix[p] & 3] << (2 * p);
                BinaryPrimitives.WriteUInt16LittleEndian(dst.AsSpan(i * 8, 2), c0);
                BinaryPrimitives.WriteUInt16LittleEndian(dst.AsSpan(i * 8 + 2, 2), c1);
                BinaryPrimitives.WriteUInt32LittleEndian(dst.AsSpan(i * 8 + 4, 4), bits);
            }
            else if (bc == 4)
            {
                ep[0] = (byte)(Zz(rec[ro + 2], 8) + rEp[0]);
                ep[1] = (byte)(Zz(rec[ro + 3], 8) + rEp[1]);
                for (int k = 0; k < 8; k++)
                {
                    byte v = t.Rank4[rec[ro + 4 + k] & 63];
                    ix[2 * k] = (byte)(((v & 7) + rIx[2 * k]) & 7);
                    ix[2 * k + 1] = (byte)((((v >> 4) & 7) + rIx[2 * k + 1]) & 7);
                }
                ulong val = (ulong)(ep[0] ^ 0x80) | ((ulong)(ep[1] ^ 0x80) << 8);
                for (int p = 0; p < 16; p++) val |= Bc4Code[ix[p] & 7] << (16 + 3 * p);
                BinaryPrimitives.WriteUInt64LittleEndian(dst.AsSpan(i * 8, 8), val);
            }
            else if (bc == 5)
            {
                for (int k = 0; k < 4; k++) ep[k] = (byte)(Zz(rec[ro + 4 + k], 8) + rEp[k]);
                for (int k = 0; k < 16; k++)
                {
                    byte v = t.Rank5[rec[ro + 8 + k] & 63];
                    ix[2 * k] = (byte)(((v & 7) + rIx[2 * k]) & 7);
                    ix[2 * k + 1] = (byte)((((v >> 4) & 7) + rIx[2 * k + 1]) & 7);
                }
                ulong v0 = (ulong)(ep[0] ^ 0x80) | ((ulong)(ep[1] ^ 0x80) << 8);
                ulong v1 = (ulong)(ep[2] ^ 0x80) | ((ulong)(ep[3] ^ 0x80) << 8);
                for (int p = 0; p < 16; p++)
                {
                    v0 |= Bc4Code[ix[p] & 7] << (16 + 3 * p);
                    v1 |= Bc4Code[ix[16 + p] & 7] << (16 + 3 * p);
                }
                BinaryPrimitives.WriteUInt64LittleEndian(dst.AsSpan(i * 16, 8), v0);
                BinaryPrimitives.WriteUInt64LittleEndian(dst.AsSpan(i * 16 + 8, 8), v1);
            }
            else // bc == 3
            {
                ep[0] = (byte)((Zz(rec[ro + 14], 5) + rEp[0]) & 31);
                ep[1] = (byte)((Zz(rec[ro + 16], 6) + rEp[1]) & 63);
                ep[2] = (byte)((Zz(rec[ro + 18], 5) + rEp[2]) & 31);
                ep[3] = (byte)((Zz(rec[ro + 15], 5) + rEp[3]) & 31);
                ep[4] = (byte)((Zz(rec[ro + 17], 6) + rEp[4]) & 63);
                ep[5] = (byte)((Zz(rec[ro + 19], 5) + rEp[5]) & 31);
                ep[6] = (byte)(Zz(rec[ro + 4], 8) + rEp[6]);
                ep[7] = (byte)(Zz(rec[ro + 5], 8) + rEp[7]);
                for (int k = 0; k < 8; k++)
                {
                    byte v = t.Rank3A[rec[ro + 6 + k] & 63];
                    ix[2 * k] = (byte)(((v & 7) + rIx[2 * k]) & 7);
                    ix[2 * k + 1] = (byte)((((v >> 4) & 7) + rIx[2 * k + 1]) & 7);
                }
                for (int q = 0; q < 4; q++)
                {
                    byte v = t.Rank3C[rec[ro + 20 + q]];
                    int b = 16 + (q >> 1) * 8 + (q & 1) * 2;
                    ix[b] = (byte)(((v & 3) + rIx[b]) & 3);
                    ix[b + 1] = (byte)((((v >> 2) & 3) + rIx[b + 1]) & 3);
                    ix[b + 4] = (byte)((((v >> 4) & 3) + rIx[b + 4]) & 3);
                    ix[b + 5] = (byte)((((v >> 6) & 3) + rIx[b + 5]) & 3);
                }
                ulong va = (ulong)(ep[6] ^ 0x80) | ((ulong)(ep[7] ^ 0x80) << 8);
                for (int p = 0; p < 16; p++) va |= Bc4Code[ix[p] & 7] << (16 + 3 * p);
                ushort c0 = (ushort)((ep[0] << 11) | (ep[1] << 5) | ep[2]);
                ushort c1 = (ushort)((ep[3] << 11) | (ep[4] << 5) | ep[5]);
                uint cbits = 0;
                for (int p = 0; p < 16; p++) cbits |= Bc1Code[ix[16 + p] & 3] << (2 * p);
                BinaryPrimitives.WriteUInt64LittleEndian(dst.AsSpan(i * 16, 8), va);
                BinaryPrimitives.WriteUInt16LittleEndian(dst.AsSpan(i * 16 + 8, 2), c0);
                BinaryPrimitives.WriteUInt16LittleEndian(dst.AsSpan(i * 16 + 10, 2), c1);
                BinaryPrimitives.WriteUInt32LittleEndian(dst.AsSpan(i * 16 + 12, 4), cbits);
            }
        }
    }

    private static bool DecodeBc7(byte[] rec, int blocks, Tables t, byte[] dst)
    {
        var zeroEp = new Bc7Ep { Ctrl = 0, Rows = new ushort[24] };
        var zeroIx = new Bc7Ix { Bits0 = 0, Bits1 = 0, Ix0 = new short[16], Ix1 = new short[16] };
        var histEp = new Bc7Ep[History];
        var histIx = new Bc7Ix[History];
        for (int i = 0; i < History; i++)
        {
            histEp[i] = new Bc7Ep { Rows = new ushort[24] };
            histIx[i] = new Bc7Ix { Ix0 = new short[16], Ix1 = new short[16] };
        }

        Span<byte> prec = stackalloc byte[4];
        Span<byte> stored = stackalloc byte[24];
        Span<int> order = stackalloc int[4];
        ReadOnlySpan<int> off0 = stackalloc int[] { 22, 24, 26, 28 };
        ReadOnlySpan<int> off1 = stackalloc int[] { 12, 14, 16, 20 };

        for (int i = 0; i < blocks; i++)
        {
            int ro = i * 32;
            var (epRef, ixRef) = References(rec, ro, true);
            ushort ctrl = t.Ctrl7[((rec[ro + 31] & 15) << 5) | (rec[ro + 30] & 31)];
            if (ctrl == 0) return false;

            int mode = ctrl & 7;
            int subsets = (ctrl & 0xFF) >> 6;
            int rot = (mode == 4 || mode == 5) ? ((ctrl >> 3) & 3) : 0;
            Bc7Bits[mode].CopyTo(prec);
            if (rot != 0) (prec[3], prec[rot - 1]) = (prec[rot - 1], prec[3]);
            else if (Bc7Pbits[mode]) prec[0]++;

            bool three = subsets == 3;
            stored[0] = rec[ro + 4]; stored[1] = rec[ro + 5]; stored[2] = rec[ro + 6]; stored[3] = rec[ro + 7];
            stored[4] = rec[ro + 8]; stored[5] = rec[ro + 9]; stored[6] = three ? (byte)0 : rec[ro + 10]; stored[7] = three ? (byte)0 : rec[ro + 11];
            stored[8] = rec[ro + 12]; stored[9] = rec[ro + 13]; stored[10] = rec[ro + 14]; stored[11] = rec[ro + 15];
            stored[12] = rec[ro + 16]; stored[13] = rec[ro + 17]; stored[14] = three ? (byte)0 : rec[ro + 18]; stored[15] = three ? (byte)0 : rec[ro + 19];
            stored[16] = rec[ro + 20]; stored[17] = rec[ro + 21]; stored[18] = three ? rec[ro + 10] : (byte)0; stored[19] = three ? rec[ro + 11] : (byte)0;
            stored[20] = three ? rec[ro + 18] : (byte)0; stored[21] = three ? rec[ro + 19] : (byte)0; stored[22] = 0; stored[23] = 0;

            var rEp = epRef == 0 ? zeroEp : (epRef <= i ? histEp[(i - epRef) & 0xFF] : t.Bc7[epRef - i - 1].Ep);
            ref var ep = ref histEp[i & 0xFF];
            ep.Ctrl = ctrl;
            Array.Clear(ep.Rows, 0, 24);

            int common = Math.Min(subsets, (rEp.Ctrl & 0xFF) >> 6);
            int columns = prec[3] > 0 ? 8 : 6;
            for (int c = 0; c < columns; c++)
            {
                byte p = prec[c >> 1];
                if (p == 0) continue;
                int sh = 16 - p;
                ushort mask = (ushort)(0xFFFFu << sh);
                for (int row = 0; row < subsets; row++)
                {
                    byte v = stored[row * 8 + c];
                    ushort res = (ushort)(((uint)(v >> 1) ^ ((v & 1) != 0 ? 0xFFFFu : 0u)) << sh);
                    ushort baseV = (ushort)(rEp.Rows[(row < common ? row : 0) * 8 + c] & mask);
                    ep.Rows[row * 8 + c] = unchecked((ushort)(baseV + res));
                }
            }

            var rx = ixRef == 0 ? zeroIx : (ixRef <= i ? histIx[(i - ixRef) & 0xFF] : t.Bc7[ixRef - i - 1].Ix);
            ref var ix = ref histIx[i & 0xFF];
            ix.Bits0 = Bc7Index[mode][0];
            ix.Bits1 = Bc7Index[mode][1];
            Array.Clear(ix.Ix0, 0, 16);
            Array.Clear(ix.Ix1, 0, 16);

            for (int set = 0; set < 2; set++)
            {
                byte bCur = set == 0 ? ix.Bits0 : ix.Bits1;
                if (bCur == 0) continue;
                byte bRef = set == 0 ? rx.Bits0 : rx.Bits1;
                short[] rArr = set == 0 ? rx.Ix0 : rx.Ix1;
                short[] dArr = set == 0 ? ix.Ix0 : ix.Ix1;
                var offs = set == 0 ? off0 : off1;
                for (int k = 0; k < 4; k++)
                {
                    int o = offs[k];
                    bool oddFirst = k < 3;
                    var (v0, v1) = Nibbles(rec[ro + o], oddFirst);
                    var (v2, v3) = Nibbles(rec[ro + o + 1], oddFirst);
                    int pb = 4 * k;
                    dArr[pb] = AddIndex(v0, bCur, rArr[pb], bRef);
                    dArr[pb + 1] = AddIndex(v1, bCur, rArr[pb + 1], bRef);
                    dArr[pb + 2] = AddIndex(v2, bCur, rArr[pb + 2], bRef);
                    dArr[pb + 3] = AddIndex(v3, bCur, rArr[pb + 3], bRef);
                }
            }

            // Pack 128-bit BC7 block
            int part = (ctrl >> 8) & 63;
            var w = new BitWriter128();
            w.Put(1UL << mode, mode + 1);
            switch (mode)
            {
                case 0: w.Put((ulong)part, 4); break;
                case 1 or 2 or 3 or 7: w.Put((ulong)part, 6); break;
                case 4: w.Put((ulong)rot, 2); w.Put((ulong)((ctrl >> 5) & 1), 1); break;
                case 5: w.Put((ulong)rot, 2); break;
            }

            int ends = 2 * subsets;
            order[0] = 0; order[1] = 1; order[2] = 2; order[3] = 3;
            if (rot != 0) (order[3], order[rot - 1]) = (order[rot - 1], order[3]);
            bool hasPb = Bc7Pbits[mode];
            for (int oi = 0; oi < 4; oi++)
            {
                int ch = order[oi];
                byte p = prec[ch];
                if (p == 0) continue;
                int drop = (ch == 0 && hasPb) ? 1 : 0;
                int sh = 16 - p + drop;
                for (int e = 0; e < ends; e++)
                    w.Put((ulong)(ep.Rows[(e >> 1) * 8 + 2 * ch + (e & 1)] >> sh), p - drop);
            }
            if (mode == 1)
            {
                int sh0 = 16 - prec[0];
                for (int row = 0; row < subsets; row++) w.Put((ulong)((ep.Rows[row * 8] >> sh0) & 1), 1);
            }
            else if (hasPb)
            {
                int sh0 = 16 - prec[0];
                for (int e = 0; e < ends; e++) w.Put((ulong)((ep.Rows[(e >> 1) * 8 + (e & 1)] >> sh0) & 1), 1);
            }

            int a1 = subsets >= 2 ? (subsets == 2 ? Anchor2[part] : Anchor3A[part]) : -1;
            int a2 = subsets == 3 ? Anchor3B[part] : -1;

            void WriteIdxSet(byte bCur, short[] arr)
            {
                for (int p = 0; p < 16; p++)
                {
                    int n = bCur - ((p == 0 || p == a1 || p == a2) ? 1 : 0);
                    w.Put((ushort)arr[p], n);
                }
            }
            if (mode == 4) { WriteIdxSet(ix.Bits1, ix.Ix1); WriteIdxSet(ix.Bits0, ix.Ix0); }
            else if (mode == 5) { WriteIdxSet(ix.Bits0, ix.Ix0); WriteIdxSet(ix.Bits1, ix.Ix1); }
            else WriteIdxSet(ix.Bits0, ix.Ix0);

            w.WriteTo(dst.AsSpan(i * 16, 16));
        }
        return true;
    }

    private static bool DecodeBc6(byte[] rec, int blocks, Tables t, byte[] dst)
    {
        var zeroEp = new Bc6Ep { E = new ushort[12] };
        var zeroIx = new Bc6Ix { Mode = 11, Ix = new short[16] };
        var histEp = new Bc6Ep[History];
        var histIx = new Bc6Ix[History];
        for (int i = 0; i < History; i++)
        {
            histEp[i] = new Bc6Ep { E = new ushort[12] };
            histIx[i] = new Bc6Ix { Ix = new short[16] };
        }

        static ushort Z16(ushort v) => (ushort)((v >> 1) ^ ((v & 1) != 0 ? 0xFFFFu : 0u));
        static ushort Wide(byte a, byte b)
        {
            int acc = 0;
            for (int k = 0; k < 8; k++)
                acc |= (((a >> k) & 1) << (2 * k)) | (((b >> k) & 1) << (2 * k + 1));
            return (ushort)acc;
        }
        static byte IBits(byte m) => m is >= 1 and <= 10 ? (byte)3 : (m is >= 11 and <= 14 ? (byte)4 : (byte)0);

        Span<int> sh = stackalloc int[4];
        Span<ushort> e0 = stackalloc ushort[3];
        Span<ushort> e1 = stackalloc ushort[3];
        Span<ushort> e2 = stackalloc ushort[3];
        Span<ushort> e3 = stackalloc ushort[3];

        for (int i = 0; i < blocks; i++)
        {
            int ro = i * 32;
            var (epRef, ixRef) = References(rec, ro, true);
            byte mode = unchecked((byte)(rec[ro + 30] + 1));
            if (mode < 1 || mode > 14) return false;
            bool two = mode < 11;
            for (int k = 0; k < 4; k++) sh[k] = 16 - Bc6Bits[mode][k];

            e0[0] = Z16(Wide(rec[ro + 4], rec[ro + 5]));
            e0[1] = Z16(Wide(rec[ro + 6], rec[ro + 7]));
            e0[2] = Z16(Wide(rec[ro + 8], rec[ro + 9]));
            e1[0] = Z16(Wide(rec[ro + 10], rec[ro + 11]));
            e1[1] = Z16(Wide(rec[ro + 12], rec[ro + 13]));
            e1[2] = Z16(Wide(rec[ro + 14], rec[ro + 15]));
            if (two)
            {
                e2[0] = Z16(rec[ro + 16]); e2[1] = Z16(rec[ro + 18]); e2[2] = Z16(rec[ro + 20]);
                e3[0] = Z16(rec[ro + 17]); e3[1] = Z16(rec[ro + 19]); e3[2] = Z16(rec[ro + 21]);
            }

            var rEp = epRef == 0 ? zeroEp : (epRef <= i ? histEp[(i - epRef) & 0xFF] : t.Bc6[epRef - i - 1].Ep);
            ref var ep = ref histEp[i & 0xFF];
            ushort m0 = (ushort)(0xFFFFu << sh[0]);
            for (int c = 0; c < 3; c++)
                ep.E[c] = (ushort)(unchecked((ushort)(rEp.E[c] + (e0[c] << sh[0]))) & m0);

            int lim = two ? 3 : 1;
            for (int k = 0; k < lim; k++)
            {
                var srcE = k == 0 ? e1 : (k == 1 ? e2 : e3);
                for (int c = 0; c < 3; c++)
                {
                    ushort mc = (ushort)(0xFFFFu << sh[1 + c]);
                    ep.E[(k + 1) * 3 + c] = (ushort)(unchecked((ushort)(rEp.E[(k + 1) * 3 + c] + (srcE[c] << sh[1 + c]))) & mc);
                }
            }
            if (!two)
            {
                for (int c = 0; c < 3; c++)
                {
                    ep.E[6 + c] = (ushort)((ep.E[c] >> sh[0]) << sh[1]);
                    ep.E[9 + c] = ep.E[3 + c];
                }
            }

            var rx = ixRef == 0 ? zeroIx : (ixRef <= i ? histIx[(i - ixRef) & 0xFF] : t.Bc6[ixRef - i - 1].Ix);
            ref var ix = ref histIx[i & 0xFF];
            ix.Mode = mode;
            byte bCur = IBits(mode);
            byte bRef = IBits(rx.Mode);
            for (int k = 0; k < 8; k++)
            {
                var (v0, v1) = Nibbles(rec[ro + 22 + k], k < 6);
                ix.Ix[2 * k] = AddIndex(v0, bCur, rx.Ix[2 * k], bRef);
                ix.Ix[2 * k + 1] = AddIndex(v1, bCur, rx.Ix[2 * k + 1], bRef);
            }

            var w = new BitWriter128();
            var (code, cn) = Bc6Code[mode];
            w.Put(code, cn);
            byte part = (byte)(rec[ro + 31] & 31);
            foreach (var run in Bc6Layout[mode])
            {
                if (run.Ch == 3) w.Put(part, 5);
                else
                {
                    int sv = run.Ep == 0 ? sh[0] : sh[1 + run.Ch];
                    ulong fv = (uint)((ep.E[run.Ep * 3 + run.Ch] ^ 0x8000) >> sv);
                    w.Put(fv >> run.First, run.Len);
                }
            }
            int anchor = two ? Anchor2[part] : 0;
            ushort bias = (ushort)(1 << (bCur - 1));
            for (int p = 0; p < 16; p++)
            {
                int n = bCur - ((p == 0 || p == anchor) ? 1 : 0);
                w.Put(unchecked((ushort)((ushort)ix.Ix[p] + bias)), n);
            }
            w.WriteTo(dst.AsSpan(i * 16, 16));
        }
        return true;
    }

    private static readonly byte[] W1 = { 7, 7, 4, 5, 4, 4, 5, 4, 7, 7, 7, 7 };
    private static readonly byte[] W3 = { 3, 3, 7, 5, 5, 5, 5, 4, 5, 4, 7, 7 };
    private static readonly byte[] W4 = { 7, 7, 7, 7, 5, 5, 5, 5, 5, 5, 5, 5 };
    private static readonly byte[] W5 = { 3, 3, 7, 7, 5, 5, 5, 5, 5, 5, 5, 5 };
    private static readonly byte[] W6 = { 3, 3, 7, 7, 7, 4, 4, 4, 5, 5, 5, 7, 7, 7, 7, 4 };
    private static readonly byte[] W7 = { 3, 3, 7, 7, 7, 7, 7, 6, 6, 4, 5, 7, 7, 7, 7, 4 };

    /// <summary>
    /// Decompress a BCPack stream (`bcMode` in {1, 3, 4, 5, 6, 7}) into `dstLen` raw tiled BCn bytes.
    /// Returns null on unsupported mode or corrupt stream.
    /// </summary>
    public static byte[] Decode(int bcMode, ReadOnlySpan<byte> src, int dstLen, Tables tables = null)
    {
        if (!CanDecode(bcMode)) return null;
        int blockSz = (bcMode is 1 or 4) ? 8 : 16;
        if (dstLen <= 0 || dstLen % blockSz != 0) return null;

        byte[] widths = bcMode switch { 1 => W1, 3 => W3, 4 => W4, 5 => W5, 6 => W6, _ => W7 };
        int per = (bcMode is 1 or 4) ? 1 : 2;
        int blocks = dstLen / blockSz;
        var t = tables ?? BuiltinTables;

        byte[] records = new byte[blocks * widths.Length * per];
        if (!DecodeLanes(t, widths, per, blocks, src, records))
            return null;

        byte[] dst = new byte[dstLen];
        if (bcMode is 1 or 3 or 4 or 5)
        {
            DecodePlain(bcMode, records, widths.Length * per, blocks, t, dst);
            return dst;
        }
        if (bcMode == 6)
            return DecodeBc6(records, blocks, t, dst) ? dst : null;
        return DecodeBc7(records, blocks, t, dst) ? dst : null;
    }
}
