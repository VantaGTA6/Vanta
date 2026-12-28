using System;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Vanta.Games.GTA6.Integration.Index;
using Vanta.Games.GTA6.Integration.Ped;

namespace Vanta.Games.GTA6.Integration.Face;

/// <summary>What moves one person's face: how its controls are laid out, the formulas and the shapes of the head.</summary>
public sealed record FaceRig(FaceLayout Layout, FaceFormulas Formulas, FaceShapes Shapes, long ShapesOffset, float LidGap)
{
    public Vector3[] Evaluate(ReadOnlySpan<float> inputs) => Shapes.Evaluate(Formulas.Evaluate(inputs));
}

/// <summary>
/// The facial rigs of <c>packs.rpf</c>, found by their form with the archive index. A person's wardrobe names a face card,
/// the card names the control layout; the shapes are the ones of that layout that close the eyelids of the person's own head
/// (nothing readable in the files names them). See docs/formats/faces.md.
/// </summary>
public sealed class FaceLibrary
{
    const int ShapeRecord = 12160, FormulaRecord = 160, BufferHeader = 176, HeadOutputs = 15462;
    /// <summary>The controls that close the left and the right eye at -1.</summary>
    static readonly uint[] EyelidControls = { 0xa2db6d0a, 0x3caa0e93 };
    /// <summary>
    /// How far apart (metres) the closed eyelids may stay: shapes of another person usually leave more than the first. A head
    /// with a card has shapes of its own among those of its layout, so the best of them may miss by a little more.
    /// </summary>
    const float MaxLidGap = 0.0009f, MaxLidGapWithCard = 0.0016f;

    readonly string _archive;
    readonly Dictionary<uint, uint> _cards = new(); // face card -> control layout
    readonly Dictionary<uint, FaceLayout> _layouts = new();
    readonly List<FaceFormulas> _formulas = new();
    readonly List<(IndexEntry Record, IndexEntry Buffer, int Inputs)> _shapes = new();
    readonly ConcurrentDictionary<string, FaceRig> _rigs = new();

    public int Cards => _cards.Count;
    public int Heads => _shapes.Count;

    public static FaceLibrary Open(string packsArchive, string packsIndex) => new(packsArchive, ArchiveIndex.Load(packsIndex).Entries);

    static uint U(byte[] b, int word) => 4 * word + 4 <= b.Length ? BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(4 * word)) : 0;

    public FaceLibrary(string packsArchive, IReadOnlyList<IndexEntry> entries)
    {
        _archive = packsArchive;
        using var pack = new PackEntries(packsArchive);
        foreach (var e in entries.Where(e => e.Kind == EntryKind.Pso && e.USize is > 700 and < 900))
        {
            var b = pack.Read(e);
            if (b.Length > 0x60 && U(b, 0x30 / 4) != 0) _cards.TryAdd(U(b, 0x30 / 4), U(b, 0x20 / 4));
        }
        var plain = entries.Where(e => e.Kind == EntryKind.RageObj && string.IsNullOrEmpty(e.Name) && e.Streams.Count > 0).OrderBy(e => e.Off).ToList();
        var wanted = _cards.Values.ToHashSet();
        foreach (var e in plain.Where(e => e.USize is >= 700 and <= 4000))
        {
            if (wanted.Count == 0) break;
            uint id = FaceLayout.ReadId(pack.Head(e, 0x14));
            if (!wanted.Contains(id)) continue;
            try { _layouts[id] = FaceLayout.Parse(pack.Read(e)); wanted.Remove(id); }
            catch (Exception ex) when (ex is InvalidDataException or ArgumentException or IndexOutOfRangeException) { }
        }
        var buffers = new Dictionary<(uint, uint), List<IndexEntry>>();
        foreach (var e in plain.Where(e => e.Streams.Count == 2 && e.Streams[0][2] == BufferHeader))
        {
            var b = pack.Head(e, 64);
            if (!buffers.TryGetValue((U(b, 8), U(b, 9)), out var list)) buffers[(U(b, 8), U(b, 9))] = list = new();
            list.Add(e);
        }
        foreach (var e in plain.Where(e => e.USize is ShapeRecord or FormulaRecord))
        {
            var b = pack.Read(e);
            if (U(b, 6) != 0x50000060 || !buffers.TryGetValue((U(b, 18), U(b, 19)), out var data)) continue;
            int inputs = (int)U(b, 14) / 2, outputs = (int)U(b, 16) / 2;
            if (e.USize == ShapeRecord) { if (outputs == HeadOutputs) _shapes.Add((e, data[0], inputs)); continue; }
            foreach (var d in data) // several buffers can share an id: only the right one reads through
                try { _formulas.Add(FaceFormulas.Parse(pack.Read(d).AsSpan(BufferHeader), (int)((U(b, 24 + 4) & ~3u) / 8), inputs, outputs)); break; }
                catch (Exception ex) when (ex is InvalidDataException or ArgumentException or IndexOutOfRangeException or InvalidOperationException) { }
        }
    }

    /// <summary>The face card a wardrobe names, if any.</summary>
    public uint? CardOf(byte[] wardrobe)
    {
        foreach (uint x in MemoryMarshal.Cast<byte, uint>(wardrobe.AsSpan(0, wardrobe.Length & ~3)))
            if (x != 0 && _cards.ContainsKey(x)) return x;
        return null;
    }

    FaceShapes LoadShapes(PackEntries pack, (IndexEntry Record, IndexEntry Buffer, int Inputs) s)
    {
        var r = pack.Read(s.Record);
        var code = MemoryMarshal.Cast<byte, uint>(r.AsSpan(96, (int)U(r, 4))).ToArray();
        return new FaceShapes(code, pack.Read(s.Buffer)[BufferHeader..], s.Inputs, HeadOutputs);
    }

    /// <summary>
    /// The rig of a head. <paramref name="wardrobe"/> (<c>packs.rpf@offset</c>) is the resource its outfits come from;
    /// null when no shapes of the game fit the head.
    /// </summary>
    public FaceRig RigOf(string wardrobe, FaceVertices vertices, IReadOnlyList<Vector3> rest)
    {
        string key = wardrobe + "/" + rest.Take(64).Aggregate(17, (h, p) => HashCode.Combine(h, p.X, p.Y, p.Z));
        if (_rigs.TryGetValue(key, out var known)) return known;
        uint? card = null;
        int at = wardrobe?.LastIndexOf('@') ?? -1;
        if (at > 0 && long.TryParse(wardrobe[(at + 1)..], System.Globalization.NumberStyles.HexNumber, null, out long offset))
            card = CardOf(PedResource.Load(_archive, offset).Sys);
        var layouts = _layouts.Values.Where(l => card is not { } c || l.Id == _cards[c])
            .Select(l => (Layout: l, Formulas: _formulas.Where(f => f.InputCount == l.InputCount).ToList())).ToList();
        var best = (Gap: float.PositiveInfinity, Rig: (FaceRig)null);
        var gate = new object();
        using var pack = new PackEntries(_archive);
        Parallel.ForEach(_shapes, new ParallelOptions { MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount / 2, 1, 8) }, s =>
        {
            var (layout, formulas) = layouts.Select(l => (l.Layout, l.Formulas.FirstOrDefault(f => f.OutputCount == s.Inputs))).FirstOrDefault(l => l.Item2 != null);
            if (layout == null) return;
            var inputs = new float[layout.InputCount];
            foreach (uint c in EyelidControls)
                if (layout.Inputs.TryGetValue((c, FaceLayout.ControlKind), out var i)) inputs[i[0]] = -1f;
            FaceShapes shapes;
            try { shapes = LoadShapes(pack, s); }
            catch (Exception ex) when (ex is InvalidDataException or ArgumentException or IndexOutOfRangeException or KeyNotFoundException) { return; }
            float gap = vertices.LidGap(rest, shapes.Evaluate(formulas.Evaluate(inputs)));
            lock (gate) if (gap < best.Gap) best = (gap, new FaceRig(layout, formulas, shapes, s.Record.Off, gap));
        });
        var rig = best.Gap <= (card == null ? MaxLidGap : MaxLidGapWithCard) ? best.Rig : null;
        _rigs[key] = rig;
        return rig;
    }
}
