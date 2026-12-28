using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Vanta.Games.GTA6.Integration.Face;

/// <summary>
/// The shapes of one head: how far each point of the face moves (metres, x y z per point) for a set of shape strengths.
/// Stored as a matrix split in blocks, with its own order of inputs and of points. See docs/formats/faces.md.
/// </summary>
public sealed class FaceShapes
{
    enum Kind { Gather, Slice, Multiply, Join, Write, Add }

    readonly record struct Step(Kind Kind, int Target, int Source, int Other, int From, int To, int Count, int[] Order, float[] Weights);

    readonly List<Step> _steps = new();
    readonly int[] _order;
    readonly int _region;

    public int InputCount { get; }
    public int PointCount { get; }

    /// <param name="code">The steps, as stored in the shape's record.</param>
    /// <param name="data">The numbers they refer to.</param>
    /// <param name="inputs">Shape strengths taken.</param>
    /// <param name="outputs">Numbers given (three per point).</param>
    public FaceShapes(uint[] code, byte[] data, int inputs, int outputs)
    {
        InputCount = inputs;
        PointCount = outputs / 3;
        _region = (outputs + 7) / 8 * 8;
        InvalidDataException Bad(string why) => new("Face shapes: " + why);
        int[] Order(uint bit, int n)
        {
            var o = MemoryMarshal.Cast<byte, uint>(data.AsSpan((int)((bit & ~3u) / 8), 4 * n)).ToArray();
            return Array.ConvertAll(o, x => (int)x);
        }
        // values of the blocks in work, by their number, and how long each is
        var length = new Dictionary<uint, int>();
        var slot = new Dictionary<uint, int>();
        int Read(uint id) => slot.TryGetValue(id, out int s) ? s : throw Bad("a block is used before it is made.");
        int New(uint id, int n) { length[id] = n; if (!slot.TryGetValue(id, out int s)) slot[id] = s = slot.Count; return s; }
        if (code.Length < 12 || (code[0] & 255) != 11 || (code[8] & 255) != 3) throw Bad("unknown beginning.");
        int i = 10;
        while (i < code.Length && code[i] != 0xff00)
        {
            uint op = code[i] & 255;
            switch (op)
            {
                case 60: // put in order
                {
                    uint target = code[i + 1];
                    int n = (int)code[i + 6];
                    var order = Order(code[i + 3], n);
                    if (target == 5) { _order = order; i = code.Length; break; }
                    if (order.Any(x => x >= inputs)) throw Bad("an input is out of range.");
                    _steps.Add(new Step(Kind.Gather, New(target, n), -1, 0, 0, 0, n, order, null));
                    i += 4;
                    while (i < code.Length && code[i] != 0x236) i++;
                    break;
                }
                case 54: // a stretch of a block (3 = the result so far)
                {
                    uint source = code[i + 2];
                    int from = (int)code[i + 15], n = (int)code[i + 20];
                    int s = source == 3 ? -2 : Read(source);
                    if (from + n > (source == 3 ? _region : length[source])) throw Bad("a stretch is out of range.");
                    _steps.Add(new Step(Kind.Slice, New(code[i + 1], n), s, 0, from, 0, n, null, null));
                    i += 40;
                    break;
                }
                case 46 or 47: // times a matrix, stored by input (46) or by output (47)
                {
                    int ni = (int)code[i + 5], no = (int)code[i + 6], at = (int)((code[i + 3] & ~3u) / 8);
                    if (length[code[i + 2]] != ni) throw Bad("a matrix does not fit its block.");
                    var h = MemoryMarshal.Cast<byte, Half>(data.AsSpan(at, 2 * ni * no));
                    var w = new float[ni * no];
                    if (op == 46) for (int k = 0; k < w.Length; k++) w[k] = (float)h[k];
                    else for (int o = 0; o < no; o++) for (int k = 0; k < ni; k++) w[k * no + o] = (float)h[o * ni + k];
                    int s = Read(code[i + 2]);
                    _steps.Add(new Step(Kind.Multiply, New(code[i + 1], no), s, 0, 0, 0, no, null, w));
                    i += op == 46 ? 24 : 36;
                    while (i < code.Length && code[i] < 256) i++;
                    break;
                }
                case 53: // two blocks, one after the other
                {
                    int a = Read(code[i + 6]), b = Read(code[i + 7]), la = length[code[i + 6]], lb = length[code[i + 7]];
                    if (la != code[i + 10] || lb != code[i + 11]) throw Bad("joined blocks have other sizes.");
                    _steps.Add(new Step(Kind.Join, New(code[i + 1], la + lb), a, b, la, 0, lb, null, null));
                    i += 12;
                    break;
                }
                case 67 or 68: // set (67) or add to (68) a stretch of the result
                {
                    int to = (int)code[i + 3], from = (int)code[i + 4], n = (int)code[i + 5];
                    if (code[i + 1] != 3 || to + n > _region || from + n > length[code[i + 2]]) throw Bad("a result is out of range.");
                    _steps.Add(new Step(op == 67 ? Kind.Write : Kind.Add, -2, Read(code[i + 2]), 0, from, to, n, null, null));
                    i += 6;
                    break;
                }
                default: throw Bad($"unknown step {op}.");
            }
        }
        if (_order == null || _order.Length != outputs || _order.Any(x => x >= _region)) throw Bad("no order of points.");
        _slots = slot.Count;
    }

    readonly int _slots;

    /// <summary>Offset of every point for these shape strengths.</summary>
    public Vector3[] Evaluate(ReadOnlySpan<float> strengths)
    {
        var blocks = new float[_slots][];
        var region = new float[_region];
        foreach (var s in _steps)
        {
            if (s.Kind is Kind.Write or Kind.Add)
            {
                var from = blocks[s.Source].AsSpan(s.From, s.Count);
                var to = region.AsSpan(s.To, s.Count);
                if (s.Kind == Kind.Write) from.CopyTo(to); else AddTimes(to, from, 1f);
                continue;
            }
            float[] target;
            switch (s.Kind)
            {
                case Kind.Gather:
                    target = new float[s.Count];
                    for (int i = 0; i < s.Count; i++) target[i] = strengths[s.Order[i]];
                    break;
                case Kind.Slice:
                    target = (s.Source == -2 ? region : blocks[s.Source]).AsSpan(s.From, s.Count).ToArray();
                    break;
                case Kind.Join:
                    target = new float[s.From + s.Count];
                    blocks[s.Source].CopyTo(target, 0);
                    blocks[s.Other].CopyTo(target, s.From);
                    break;
                default:
                    target = new float[s.Count];
                    var x = blocks[s.Source];
                    for (int i = 0; i < x.Length; i++)
                        if (x[i] != 0f) AddTimes(target, s.Weights.AsSpan(i * s.Count, s.Count), x[i]);
                    break;
            }
            blocks[s.Target] = target;
        }
        var points = new Vector3[PointCount];
        for (int i = 0; i < points.Length; i++) points[i] = new Vector3(region[_order[3 * i]], region[_order[3 * i + 1]], region[_order[3 * i + 2]]);
        return points;
    }

    static void AddTimes(Span<float> to, ReadOnlySpan<float> from, float times)
    {
        int n = Vector<float>.Count, i = 0;
        var t = new Vector<float>(times);
        for (; i + n <= to.Length; i += n)
            (new Vector<float>(to[i..]) + new Vector<float>(from[i..]) * t).CopyTo(to[i..]);
        for (; i < to.Length; i++) to[i] += from[i] * times;
    }
}
