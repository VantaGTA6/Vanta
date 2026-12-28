using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Vanta.Games.GTA6.Integration.Face;

/// <summary>
/// The order in which the face formulas take the animated controls: each control (its hash and track kind) fills one input,
/// or two when it is a pair. See docs/formats/faces.md.
/// </summary>
public sealed class FaceLayout
{
    /// <summary>Track kind of the face controls in a clip.</summary>
    public const uint ControlKind = 0x364d3bdb;

    public uint Id { get; private init; }
    public int InputCount { get; private init; }
    /// <summary>(control hash, track kind) -> inputs it fills, in component order.</summary>
    public IReadOnlyDictionary<(uint Control, uint Kind), int[]> Inputs { get; private init; }

    public static uint ReadId(ReadOnlySpan<byte> b) => b.Length < 0x14 ? 0 : BinaryPrimitives.ReadUInt32LittleEndian(b[0x10..]);

    public static FaceLayout Parse(byte[] b)
    {
        uint U(int o) => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(o));
        int At(int o) => U(o) >> 28 == 5 ? (int)(U(o) & 0xfffffff) : throw new InvalidDataException("Face layout: bad pointer.");
        var inputs = new Dictionary<(uint, uint), int[]>();
        int count = 0;
        for (int o = 0x18; o < 0x18 + 3 * 0x80 && o + 0x2c <= b.Length; o += 0x80)
        {
            uint n = U(o);
            if (n == 0 || n > 4000 || U(o + 8) >> 28 != 5) continue;
            int list = At(o + 8), index = At(o + 0x18), types = At(o + 0x28), indices = (int)U(o + 0x10);
            for (int i = 0, k = 0; i < n; i++)
            {
                int size = b[types + i] == 2 ? 2 : 1;
                if (k + size > indices) throw new InvalidDataException("Face layout: more controls than inputs.");
                var at = new int[size];
                for (int c = 0; c < size; c++) at[c] = BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(index + 2 * (k + c)));
                k += size;
                count = Math.Max(count, at.Max() + 1);
                inputs[(U(list + 8 * i), U(list + 8 * i + 4))] = at;
            }
        }
        if (inputs.Count == 0) throw new InvalidDataException("Face layout: no controls.");
        return new FaceLayout { Id = ReadId(b), InputCount = count, Inputs = inputs };
    }
}
