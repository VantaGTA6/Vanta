using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Vanta.Games.GTA6.Integration.Face;

/// <summary>
/// The formulas that turn the animated controls of a face into the strengths of its shapes (corrective shapes included).
/// Stored as a small program of parallel streams that advance phase by phase. See docs/formats/faces.md.
/// </summary>
public sealed class FaceFormulas
{
    enum Op : byte { Output = 2, Add = 3, Subtract = 4, Multiply = 5, Divide = 6, Negate = 8, Min = 9, Max = 10, Sine = 11 }

    readonly record struct Step(Op Op, int Target, int Count, ushort[] Args);

    readonly List<Step[]> _phases;
    readonly float[] _constants;
    readonly int _registers;

    public int InputCount { get; }
    public int OutputCount { get; }

    FaceFormulas(int inputs, int outputs, float[] constants, List<Step[]> phases)
    {
        InputCount = inputs;
        OutputCount = outputs;
        _constants = constants;
        _phases = phases;
        int top = FirstConstant + constants.Length;
        var written = new bool[outputs];
        foreach (var s in phases.SelectMany(p => p))
        {
            if (s.Op == Op.Output) for (int i = 0; i < s.Count; i++) { written[s.Args[2 * i]] = true; top = Math.Max(top, s.Args[2 * i + 1] + 1); }
            else top = Math.Max(top, Math.Max(s.Target + 4 * s.Count, s.Args.Max() + 1));
        }
        if (written.Contains(false)) throw new InvalidDataException("Face formulas: an output is never written.");
        _registers = top;
    }

    int FirstConstant => (InputCount + 3) / 4 * 4;

    /// <summary>Reads the program of <paramref name="data"/>: half-float constants up to <paramref name="programAt"/>, then the streams.</summary>
    public static FaceFormulas Parse(ReadOnlySpan<byte> data, int programAt, int inputs, int outputs)
    {
        var program = data[programAt..].ToArray();
        ushort U16(int o) => BinaryPrimitives.ReadUInt16LittleEndian(program.AsSpan(o));
        if (U16(0) != inputs) throw new InvalidDataException("Face formulas: other inputs than stated.");
        int nc = U16(2), streams = U16(4);
        var constants = new float[nc];
        for (int i = 0; i < nc; i++) constants[i] = (float)BinaryPrimitives.ReadHalfLittleEndian(data[(2 * i)..]);
        var phases = new SortedDictionary<int, List<Step>>();
        for (int s = 0; s < streams; s++)
        {
            int p = U16(16 + 2 * s) * 2, total = U16(p), phase = 0;
            p += 2;
            while (phase < total)
            {
                phase++;
                int has = U16(p);
                p += 2;
                if (has == 0) continue;
                if (has != 1) throw new InvalidDataException("Face formulas: unknown phase mark.");
                p = p + 3 & ~3;
                while (program[p] == 0 && U16(p) == 0 && U16(p + 2) == 0) p += 4; // padding before the step
                var op = (Op)program[p];
                int target = U16(p + 1), count = U16(p + 3);
                if (!Enum.IsDefined(op)) throw new InvalidDataException($"Face formulas: unknown operation {program[p]}.");
                var args = new ushort[count * (op is Op.Negate or Op.Sine ? 1 : 2)];
                for (int i = 0; i < args.Length; i++) args[i] = U16(p + 5 + 2 * i);
                if (op == Op.Output) for (int i = 0; i < count; i++) if (args[2 * i] >= outputs) throw new InvalidDataException("Face formulas: output out of range.");
                p = p + 5 + 2 * args.Length + 1 & ~1;
                if (!phases.TryGetValue(phase, out var list)) phases[phase] = list = new();
                list.Add(new Step(op, target, count, args));
            }
        }
        return new FaceFormulas(inputs, outputs, constants, phases.Values.Select(x => x.ToArray()).ToList());
    }

    /// <summary>Shape strengths (0..1) of a set of control values.</summary>
    public float[] Evaluate(ReadOnlySpan<float> inputs)
    {
        var r = new float[_registers];
        inputs[..InputCount].CopyTo(r);
        _constants.CopyTo(r, FirstConstant);
        var result = new float[OutputCount];
        var fresh = new float[256];
        foreach (var phase in _phases)
        {
            // every stream reads what the phases before wrote
            int total = 0;
            foreach (var s in phase) if (s.Op != Op.Output) total += s.Count;
            if (fresh.Length < total) fresh = new float[total];
            int k = 0;
            foreach (var s in phase)
            {
                var a = s.Args;
                for (int i = 0; i < s.Count; i++)
                    switch (s.Op)
                    {
                        case Op.Output: result[a[2 * i]] = Math.Clamp(r[a[2 * i + 1]], 0f, 1f); break;
                        case Op.Add: fresh[k++] = r[a[2 * i]] + r[a[2 * i + 1]]; break;
                        case Op.Subtract: fresh[k++] = r[a[2 * i]] - r[a[2 * i + 1]]; break;
                        case Op.Multiply: fresh[k++] = r[a[2 * i]] * r[a[2 * i + 1]]; break;
                        case Op.Divide: { float d = r[a[2 * i + 1]]; fresh[k++] = d == 0f ? 0f : r[a[2 * i]] / d; break; }
                        case Op.Min: fresh[k++] = Math.Min(r[a[2 * i]], r[a[2 * i + 1]]); break;
                        case Op.Max: fresh[k++] = Math.Max(r[a[2 * i]], r[a[2 * i + 1]]); break;
                        case Op.Negate: fresh[k++] = -r[a[i]]; break;
                        case Op.Sine: fresh[k++] = MathF.Sin(r[a[i]]); break;
                    }
            }
            k = 0;
            foreach (var s in phase)
                if (s.Op != Op.Output) for (int i = 0; i < s.Count; i++) r[s.Target + 4 * i] = fresh[k++];
        }
        return result;
    }
}
