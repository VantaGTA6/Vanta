using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;

namespace Vanta.Games.GTA6.Integration.Map.Build;

/// <summary>A resolved LOD parent of one entity.</summary>
public sealed class LodParentRec
{
    public string Kind;          // "entity" or "batch"
    public string Map;
    public int ParentIndex = -1; // entity parent
    public int Batch = -1, Instance = -1;
    public uint Archetype;
    public float? Distance;
    public string Method, Confidence;
    public int Alternatives;
    public bool? LevelOk, Inside;
}

/// <summary>
/// LOD parents of map entities. A child names its parent only by index:
/// <list type="bullet">
/// <item>parentInstance &gt;= 0: instance parentInstance of a prop batch in another file, where parentIndex counts the
/// file's entities and then its prop batches. The file is not named, so it is found by position: the instance sits on
/// the child (within 0.5 m), preferring the child's region, then the nearest, then archive order. Batches whose
/// instances do not decode fall back to the batch model name.</item>
/// <item>parentInstance = -1, parentIndex &gt;= 0: entity parentIndex of one file, chosen once per child file: the file
/// its parent hash names when there is one, else a file of the same region, else any file around the children. A
/// candidate counts the children whose parent is one LOD level up with children of its own, ranked by how many
/// children lie inside the parent's bounding sphere, then by child counts that do not exceed numChildren, then by
/// how many matched, then by the nearest following file in the archive.</item>
/// </list>
/// </summary>
public static class LodLinks
{
    const float Cell = 256f;

    static (int, int) CellOf(Vector3 p) => ((int)MathF.Floor(p.X / Cell), (int)MathF.Floor(p.Y / Cell));

    /// <summary>One LOD level up (HD, LOD, SLOD1, SLOD2, SLOD3, then SLOD4 which is stored as 6).</summary>
    static long? Up(long level) => level switch { 0 => 1, 1 => 2, 2 => 3, 3 => 4, 4 => 6, _ => null };

    /// <summary>Parents per file index (in <paramref name="files"/>), by entity index.</summary>
    public static Dictionary<int, LodParentRec>[] Resolve(IReadOnlyList<MapFileRec> files, Dictionary<uint, ArchLod> arch,
        Dictionary<uint, (string Name, string Id)> names, CancellationToken cancel)
    {
        var byName = new Dictionary<uint, List<int>>();
        var byRegion = new Dictionary<ulong, List<int>>();
        for (int i = 0; i < files.Count; i++)
        {
            var f = files[i];
            if (f.NameHash != 0) Add(byName, f.NameHash, i);
            if (f.Entities.Length > 0) Add(byRegion, f.Region, i);
        }
        var batchCells = new Dictionary<((int, int), long), List<(int F, int J)>>();
        var badBatches = new Dictionary<(long, string), List<(int F, int J)>>();
        var entCells = new Dictionary<(int, int), List<int>>();
        for (int fi = 0; fi < files.Count; fi++)
        {
            var f = files[fi];
            for (int j = 0; j < f.Props.Count; j++)
            {
                long slot = f.Entities.Length + j;
                var inst = f.Props[j].Positions;
                foreach (var c in inst.Select(CellOf).Distinct())
                    Add(batchCells, (c, slot), (fi, j));
                if (inst.Any(BadPos) && BaseName(names, f.Props[j].Archetype) is { } n)
                    Add(badBatches, (slot, n), (fi, j));
            }
            foreach (var c in f.Entities.Select(e => CellOf(e.Position)).Distinct())
                Add(entCells, c, fi);
        }

        bool Inside(in EntityRec p, in EntityRec c)
        {
            float r = 0, cen = 0;
            if (arch.TryGetValue(p.Archetype, out var a))
            {
                r = a.BsRadius;
                cen = a.BsCentre.Length();
            }
            return Vector3.Distance(p.Position, c.Position) <= (r + cen) * MathF.Max(p.MaxScale, 1f) + 2f;
        }

        var result = new Dictionary<int, LodParentRec>[files.Count];
        Parallel.For(0, files.Count, new ParallelOptions { CancellationToken = cancel }, fi =>
        {
            var f = files[fi];
            var outp = new Dictionary<int, LodParentRec>();
            // ---- batch parents
            for (int i = 0; i < f.Entities.Length; i++)
            {
                var e = f.Entities[i];
                if (e.Slot < 0 || e.Pi < 0) continue;
                var hits = new List<(float D, int F, int J)>();
                if (batchCells.TryGetValue((CellOf(e.Position), e.Pi), out var v))
                {
                    foreach (var (bf, j) in v)
                    {
                        if (bf == fi) continue;
                        var inst = files[bf].Props[j].Positions;
                        if (e.Slot < inst.Length)
                        {
                            float d = Vector3.Distance(inst[e.Slot], e.Position);
                            if (d < 0.5f) hits.Add((d, bf, j));
                        }
                    }
                }
                hits.Sort((x, y) =>
                {
                    int c = (files[x.F].Region != f.Region).CompareTo(files[y.F].Region != f.Region);
                    if (c == 0) c = x.D.CompareTo(y.D);
                    if (c == 0) c = files[x.F].Off.CompareTo(files[y.F].Off);
                    return c;
                });
                if (hits.Count > 0)
                {
                    var (d, bf, j) = hits[0];
                    outp[i] = new LodParentRec
                    {
                        Kind = "batch", Map = files[bf].Id, Batch = j, Instance = (int)e.Slot, Archetype = files[bf].Props[j].Archetype,
                        Distance = d, Method = "batch_position", Confidence = hits.Count > 1 ? "medium" : "high", Alternatives = hits.Count - 1,
                    };
                    continue;
                }
                // Name fallback for batches whose instances do not decode.
                if (!names.TryGetValue(e.Archetype, out var nm) || !badBatches.TryGetValue((e.Pi, nm.Name.ToLowerInvariant()), out var bad)) continue;
                var cands = bad.Where(x => x.F != fi && e.Slot < files[x.F].Props[x.J].Count).ToList();
                cands.Sort((x, y) =>
                {
                    int c = (files[x.F].Region != f.Region).CompareTo(files[y.F].Region != f.Region);
                    if (c == 0) c = Math.Abs(files[x.F].Off - f.Off).CompareTo(Math.Abs(files[y.F].Off - f.Off));
                    return c;
                });
                if (cands.Count == 0) continue;
                var (cf, cj) = cands[0];
                int same = cands.Count(x => files[x.F].Region == f.Region);
                outp[i] = new LodParentRec
                {
                    Kind = "batch", Map = files[cf].Id, Batch = cj, Instance = (int)e.Slot, Archetype = files[cf].Props[cj].Archetype,
                    Distance = null, Method = "batch_index_name", Confidence = same == 1 ? "medium" : "low", Alternatives = cands.Count - 1,
                };
            }

            // ---- entity parents
            var kids = new List<int>();
            for (int i = 0; i < f.Entities.Length; i++)
                if (f.Entities[i].Slot < 0 && f.Entities[i].Pi >= 0) kids.Add(i);
            if (kids.Count > 0)
            {
                (int Ins, int Over, int Lvl)? Score(int pf)
                {
                    var pe = files[pf].Entities;
                    int ins = 0, lvl = 0;
                    var cnt = new Dictionary<long, long>();
                    foreach (int k in kids)
                    {
                        var e = f.Entities[k];
                        if (e.Pi >= pe.Length) return null;
                        ref readonly var p = ref pe[e.Pi];
                        if (p.Lvl != Up(e.Lvl) || p.Nc <= 0) continue;
                        lvl++;
                        cnt[e.Pi] = cnt.GetValueOrDefault(e.Pi) + 1;
                        if (Inside(p, e)) ins++;
                    }
                    if (lvl == 0) return null;
                    int over = cnt.Count(kv => kv.Value > pe[kv.Key].Nc);
                    return (ins, over, lvl);
                }
                ulong Order(int p) => files[p].Off > f.Off ? (ulong)(files[p].Off - f.Off) : ulong.MaxValue / 2 + (ulong)(f.Off - files[p].Off);
                List<(int P, (int Ins, int Over, int Lvl) S)> Rank(IEnumerable<int> cands)
                {
                    var list = new List<(int, (int, int, int))>();
                    foreach (int p in cands)
                        if (p != fi && Score(p) is { } s) list.Add((p, s));
                    list.Sort((x, y) =>
                    {
                        int c = y.Item2.Item1.CompareTo(x.Item2.Item1);
                        if (c == 0) c = x.Item2.Item2.CompareTo(y.Item2.Item2);
                        if (c == 0) c = y.Item2.Item3.CompareTo(x.Item2.Item3);
                        if (c == 0) c = Order(x.Item1).CompareTo(Order(y.Item1));
                        return c;
                    });
                    return list;
                }
                string method = "parent_hash";
                var ranked = f.ParentHash != 0 && byName.TryGetValue(f.ParentHash, out var pl) ? Rank(pl) : new();
                if (ranked.Count == 0)
                {
                    method = "region";
                    ranked = byRegion.TryGetValue(f.Region, out var rl) ? Rank(rl) : new();
                }
                if (ranked.Count == 0)
                {
                    method = "spatial";
                    var c = new SortedSet<int>();
                    foreach (int k in kids)
                        if (entCells.TryGetValue(CellOf(f.Entities[k].Position), out var cl)) c.UnionWith(cl);
                    ranked = Rank(c);
                }
                if (ranked.Count > 0)
                {
                    var (pf, s) = ranked[0];
                    bool tie = ranked.Count > 1 && ranked[1].S == s;
                    bool allIn = s.Ins == kids.Count;
                    string conf = method == "parent_hash" || (allIn && !tie) ? "high" : allIn || s.Ins * 2 >= kids.Count ? "medium" : "low";
                    var pe = files[pf].Entities;
                    foreach (int k in kids)
                    {
                        var e = f.Entities[k];
                        if (e.Pi >= pe.Length) continue;
                        var p = pe[e.Pi];
                        outp[k] = new LodParentRec
                        {
                            Kind = "entity", Map = files[pf].Id, ParentIndex = (int)e.Pi, Archetype = p.Archetype,
                            LevelOk = p.Lvl == Up(e.Lvl), Inside = Inside(p, e), Distance = Vector3.Distance(p.Position, e.Position),
                            Method = method, Confidence = conf, Alternatives = ranked.Count - 1,
                        };
                    }
                }
            }
            result[fi] = outp;
        });
        return result;
    }

    static bool BadPos(Vector3 p)
    {
        static bool Bad(float v) => !float.IsFinite(v) || MathF.Abs(v) > 20000f || (v != 0f && MathF.Abs(v) < 1e-6f);
        return Bad(p.X) || Bad(p.Y) || Bad(p.Z);
    }

    /// <summary>Lower-case model name without a batch suffix.</summary>
    static string BaseName(Dictionary<uint, (string Name, string Id)> names, uint h)
    {
        if (!names.TryGetValue(h, out var n)) return null;
        string s = n.Name.ToLowerInvariant();
        foreach (var suf in new[] { "_batchlod", "_batch_lod", "_batch_slod", "_batchslod", "_batch" })
            if (s.EndsWith(suf, StringComparison.Ordinal)) return s[..^suf.Length];
        return s;
    }

    static void Add<TK, TV>(Dictionary<TK, List<TV>> d, TK k, TV v)
    {
        if (!d.TryGetValue(k, out var l)) d[k] = l = new List<TV>();
        l.Add(v);
    }
}
