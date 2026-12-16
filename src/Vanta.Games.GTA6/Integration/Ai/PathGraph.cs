#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Vanta.Games.GTA6.Integration.Ped;

namespace Vanta.Games.GTA6.Integration.Ai;

// Port de SixNG (GPL-3.0): crates/sixng-core/src/paths.rs (nodes, link_records, links, junctions, nomes de flags).
// Ver Integration\Ai\NOTICE.md. Equivalente aos nodes*.ynd do GTA V: grafo de ruas em dois recursos meta 0x7a de levels.rpf.
// Layouts dos registros: comentario de modulo de paths.rs (no (60 B) 0c69a100, ligacao (20 B) 0f2da4c2, juncao 0xeba8aebb).
// shortcut: campos sem significado conhecido ficam so em Raw; subir se o SixNG decodificar mais campos.

public sealed class PathNode
{
    /// <summary>Mundo RAGE, Z para cima, metros.</summary>
    public Vector3 Position;
    /// <summary>{area, indice} a que as ligacoes se referem (+0x14).</summary>
    public (ushort Area, ushort Index) Address;
    /// <summary>Limite de velocidade em m/s (half float em +0x24).</summary>
    public float Speed;
    /// <summary>Hash da rua (+0x20); 0 = nenhuma.</summary>
    public uint Street;
    /// <summary>Flags de no (+0x0C, 51 bits, enum 0b354003).</summary>
    public ulong Flags;
    /// <summary>Chave espacial {area, indice} em +0x18; juncoes referenciam nos por ela.</summary>
    public (ushort Area, ushort Index) Key;
    public byte Kind, RoadClass, NumLinks, Density;
    /// <summary>u8 x6 em +0x2A.</summary>
    public byte[] Raw = Array.Empty<byte>();
    /// <summary>Indice da primeira ligacao do no (+0x38).</summary>
    public uint FirstLink;

    public IEnumerable<string> FlagNames => PathGraph.NodeFlagNames(Flags);
}

public sealed class PathLink
{
    public int From, To;
    /// <summary>Comprimento em metros (u16 em +0x04).</summary>
    public ushort Length;
    public byte LanesTo, LanesFrom;
    public uint Flags;
    public IEnumerable<string> FlagNames => PathGraph.LinkFlagNames(Flags);
    /// <summary>Os 20 bytes do registro, para os campos nao decodificados.</summary>
    public byte[] Raw = Array.Empty<byte>();
}

public sealed class JunctionPath
{
    /// <summary>Indice do no para onde o caminho de curva leva.</summary>
    public int? To;
    public Vector3 Start, End;
    public float Length;
    public byte Lane;
}

public sealed class JunctionEntrance
{
    public int? Node;
    public byte Lane;
    public bool Stop, Yield;
    public List<JunctionPath> Paths = new();
}

public sealed class JunctionPhase
{
    public float Duration;
    /// <summary>(hash u64 em +0, boxId em +8) de cada luz da fase.</summary>
    public List<(ulong Hash, byte BoxId)> Lights = new();
}

public sealed class Junction
{
    public int? Node;
    public List<JunctionEntrance> Entrances = new();
    /// <summary>Fases do semaforo; vazio = juncao sem sinal.</summary>
    public List<JunctionPhase> Phases = new();
    public int U38;
}

public static class PathGraph
{
    public const uint NodeStruct = 0x0c69_a100;
    public const uint LinkStruct = 0x0f2d_a4c2;
    public const uint JunctionStruct = 0xeba8_aebb;

    /// <summary>Nomes das flags de no (PNF_*, sem o prefixo); null = hash nao recuperado.</summary>
    public static readonly string?[] NodeFlags =
    {
        "NoGps", "SlipJunction", "SplitJunction", "WaterNode", "Junction", "InTunnel", "GpsOnly", "SlipLane",
        null, "LowBridge", "River", null, "NoThroughGps", "RiverCrossing", "Bridge", null,
        null, "HighwaySlipRoad", "IsInInterior", "TrainStation", null, "BarrierAhead", "HighwayExitRoad", "HasBikeLane",
        "IsRaceTrack", "AvoidGps", "NoBigVehicles", "SmallWorkVehicles", "GiveWay", "Stop", "Yield", null,
        "Crossing", null, null, null, null, null, "AirportTaxi", "AirportRunway",
        null, "Elevated", "RoadCrossing", null, null, null, null, null,
        null, null, "UndergroundCarPark",
    };

    /// <summary>Nomes das flags de ligacao (enum c2804a82, 11 bits); os entre colchetes sao inferidos pela geometria.</summary>
    public static readonly string[] LinkFlags =
    {
        "GpsCanGoBothWays", "bit1", "ShortCut", "LeadsToDeadEnd", "LeadsFromDeadEnd",
        "[unpaved/track]", "[no ambient traffic?]", "bit7", "bit8", "bit9", "[two-way road]",
    };

    public static IEnumerable<string> LinkFlagNames(uint f) =>
        Enumerable.Range(0, 11).Where(b => (f >> b & 1) == 1).Select(b => LinkFlags[b]);

    public static IEnumerable<string> NodeFlagNames(ulong f) =>
        Enumerable.Range(0, 51).Where(b => (f >> b & 1) == 1).Select(b => NodeFlags[b] ?? $"bit{b}");

    /// <summary>Half float IEEE 754 (inf para expoente 31, como o f16 do SixNG).</summary>
    public static float Half(ushort h)
    {
        float s = (h & 0x8000) != 0 ? -1f : 1f;
        int e = (h >> 10) & 0x1F;
        float m = h & 0x3FF;
        return s * e switch
        {
            0 => m / 1024f * MathF.Pow(2f, -14),
            31 => float.PositiveInfinity,
            _ => (1f + m / 1024f) * MathF.Pow(2f, e - 15),
        };
    }

    public static List<PathNode> Nodes(PedResource r)
    {
        var res = new List<PathNode>();
        var m = Meta7a.Parse(r);
        if (m is null) return res;
        foreach (var o in m.Objects(NodeStruct))
        {
            res.Add(new PathNode
            {
                Position = new Vector3(r.F32(o), r.F32(o + 4), r.F32(o + 8)),
                Address = (r.U16(o + 0x14), r.U16(o + 0x16)),
                Speed = Half(r.U16(o + 0x24)),
                Street = r.U32(o + 0x20),
                Flags = r.U64(o + 0x0C),
                Key = (r.U16(o + 0x18), r.U16(o + 0x1A)),
                Kind = r.Sys[o + 0x2A],
                RoadClass = r.Sys[o + 0x2B],
                NumLinks = r.Sys[o + 0x2C],
                Density = r.Sys[o + 0x2D],
                Raw = r.Sys[(o + 0x2A)..(o + 0x30)],
                FirstLink = r.U32(o + 0x38),
            });
        }
        return res;
    }

    /// <summary>Registros brutos de ligacao (20 bytes cada).</summary>
    public static List<byte[]> LinkRecords(PedResource r)
    {
        var m = Meta7a.Parse(r);
        if (m is null) return new();
        return m.Objects(LinkStruct).Select(o => r.Sys[o..(o + 20)]).ToList();
    }

    /// <summary>Resolve as ligacoes: o no i dono de records[FirstLink(i) .. FirstLink(i+1)]. <paramref name="unresolved"/>: destinos sem no.</summary>
    public static List<PathLink> Links(IReadOnlyList<PathNode> nodes, IReadOnlyList<byte[]> recs, out int unresolved)
    {
        var by = new Dictionary<(ushort, ushort), int>();
        for (int i = 0; i < nodes.Count; i++) by[nodes[i].Address] = i; // ultimo vence, como o collect de HashMap do SixNG
        var res = new List<PathLink>(recs.Count);
        unresolved = 0;
        for (int i = 0; i < nodes.Count; i++)
        {
            int s = (int)nodes[i].FirstLink;
            int e = i + 1 < nodes.Count ? (int)nodes[i + 1].FirstLink : recs.Count;
            e = Math.Min(e, recs.Count);
            if (s > e) continue; // faixa invertida: o get(s..e) do Rust devolve None
            for (int k = s; k < e; k++)
            {
                var rec = recs[k];
                var a = (BitConverter.ToUInt16(rec, 0), BitConverter.ToUInt16(rec, 2));
                if (!by.TryGetValue(a, out int to)) { unresolved++; continue; }
                res.Add(new PathLink
                {
                    From = i, To = to, Length = BitConverter.ToUInt16(rec, 4), LanesTo = rec[6], LanesFrom = rec[7],
                    Flags = BitConverter.ToUInt32(rec, 12), Raw = rec,
                });
            }
        }
        return res;
    }

    /// <summary>Ponteiro meta: referencia de pool (bloco, offset) ou, se nao for, ponteiro de sistema.</summary>
    static int? Ptr(Meta7a m, PedResource r, ulong v)
    {
        int bi = (int)(v & 0xFFF);
        long off = (long)(v >> 20);
        if (bi >= 1 && bi <= m.Blocks.Count)
        {
            var (_, size, o) = m.Blocks[bi - 1];
            if (off < size && o != -1) return o + (int)off;
        }
        return r.SysOff(v);
    }

    /// <summary>Array t5c: {u32 contagem, u32 capacidade, u64 ref de pool}.</summary>
    static (int P, int N) Arr5C(Meta7a m, PedResource r, int o)
    {
        int n = (int)r.U32(o);
        return Ptr(m, r, r.U64(o + 8)) is int p && n > 0 ? (p, n) : (0, 0);
    }

    /// <summary>
    /// Juncoes (eba8aebb, 88 B): +0x00 chave do no, +0x08 entradas (abc0cc55, 80 B: +0x08 caminhos de curva badd6def 176 B,
    /// +0x18 no, +0x46 faixa, +0x47 bIsStop, +0x48 bIsYield), +0x28 fases (aef55528, 24 B: +0 fDuration, +0x08 luzes c47cb7b3 16 B).
    /// </summary>
    public static List<Junction> Junctions(PedResource r, IReadOnlyList<PathNode> nodes)
    {
        var res = new List<Junction>();
        var m = Meta7a.Parse(r);
        if (m is null) return res;
        var by = new Dictionary<(ushort, ushort), int>();
        for (int i = 0; i < nodes.Count; i++) by[nodes[i].Key] = i;
        int? Key(int o) => by.TryGetValue((r.U16(o), r.U16(o + 2)), out int i) ? i : null;
        Vector3 V3(int o) => new(r.F32(o), r.F32(o + 4), r.F32(o + 8));

        foreach (var o in m.Objects(JunctionStruct))
        {
            var j = new Junction { Node = Key(o), U38 = (int)r.U32(o + 0x38) };
            var (p, n) = Arr5C(m, r, o + 8);
            for (int k = 0; k < n; k++)
            {
                int e = p + 80 * k;
                var ent = new JunctionEntrance { Node = Key(e + 0x18), Lane = r.Sys[e + 0x46], Stop = r.Sys[e + 0x47] != 0, Yield = r.Sys[e + 0x48] != 0 };
                var (pp, pn) = Arr5C(m, r, e + 8);
                for (int t = 0; t < pn; t++)
                {
                    int q = pp + 176 * t;
                    ent.Paths.Add(new JunctionPath { To = Key(q + 0x78), Start = V3(q + 0x90), End = V3(q + 0x9C), Length = r.F32(q + 0x8C), Lane = r.Sys[q + 0xA8] });
                }
                j.Entrances.Add(ent);
            }
            var (q0, nq) = Arr5C(m, r, o + 0x28);
            for (int t = 0; t < nq; t++)
            {
                int ph = q0 + 24 * t;
                var phase = new JunctionPhase { Duration = r.F32(ph) };
                var (cp, cn) = Arr5C(m, r, ph + 8);
                for (int i = 0; i < cn; i++) phase.Lights.Add((r.U64(cp + 16 * i), r.Sys[cp + 16 * i + 8]));
                j.Phases.Add(phase);
            }
            res.Add(j);
        }
        return res;
    }
}
