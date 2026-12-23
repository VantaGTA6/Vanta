using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Vanta.Games.GTA6.Integration.Index;
using Vanta.Games.GTA6.Integration.Names;

namespace Vanta.Games.GTA6.Integration.Map.Build;

/// <summary>
/// Builds the World Editor's map data from levels.rpf into the index folder, in the layout <see cref="MapDump"/> and
/// <see cref="MapLightGrid"/> read: <c>map/placements/levels/</c> (index.jsonl, one &lt;offset&gt;.json per map file,
/// batches.jsonl with batch_props.bin / batch_grass.bin / batch_grass_aux.bin, interiors.jsonl),
/// <c>map/archetype_lod.jsonl</c>, <c>map/sector_grid/sector_grid.json</c> and <c>lights/levels/world.jsonl</c>.
/// One pass reads every map meta resource once (in parallel); the tables are then derived in memory.
/// </summary>
public sealed class MapDataStep : IIndexStep
{
    public const string ArchiveId = "levels.rpf";
    const string Stem = "levels";

    public string Name => "map data";
    public string Output => Path.Combine("map", "placements", Stem, "index.jsonl");
    public IReadOnlyList<string> Archives { get; } = new[] { ArchiveId };

    /// <summary>Statistics of the last build (for tests and logs).</summary>
    public static string LastSummary { get; private set; }

    public void Build(IndexContext ctx)
    {
        var ix = ctx.Index(ArchiveId) ?? throw new InvalidDataException("levels.rpf has no index yet.");
        Build(ix, ctx.ArchivePath(ArchiveId), ctx.Folder, ctx.Report, ctx.Cancel);
    }

    /// <summary>Builds from an archive index into <paramref name="folder"/> (map\ and lights\ are replaced).</summary>
    public static void Build(ArchiveIndex ix, string archivePath, string folder, Action<string, long, long> report, CancellationToken cancel)
    {
        var sw = Stopwatch.StartNew();
        var times = new List<string>();
        void Lap(string what) { times.Add($"{what} {sw.Elapsed.TotalSeconds:F1}s"); }

        EnsureSpace(folder, new FileInfo(archivePath).Length / 10);
        var names = ModelNames(ix);
        string tmp = Path.Combine(folder, "map.new");
        if (Directory.Exists(tmp)) Directory.Delete(tmp, recursive: true);
        string placementsDir = Path.Combine(tmp, "placements", Stem);
        Directory.CreateDirectory(placementsDir);
        List<MapFileRec> files;
        using (var instances = new InstanceWriter(placementsDir))
            files = ScanAll(ix, archivePath, instances, report, cancel);
        Lap("scan");

        report?.Invoke("map: prop and grass batches", 0, 1);
        var (pb, gb) = WriteBatches(files, names, placementsDir);
        Lap("batches");
        report?.Invoke("map: archetype LOD table", 0, 1);
        var arch = ArchetypeTable(files, names, Path.Combine(tmp, "archetype_lod.jsonl"));
        report?.Invoke("map: LOD parents", 0, 1);
        var parents = LodLinks.Resolve(files, arch, names, cancel);
        Lap("lod");
        report?.Invoke("map: placements", 0, 1);
        int placed = WritePlacements(files, parents, arch, names, placementsDir, cancel);
        Lap("placements");
        var byId = files.OrderBy(f => f.Id, StringComparer.Ordinal).ToList();
        int interiors = WriteInteriors(byId, placementsDir);
        Lap("interiors");
        report?.Invoke("map: sector grid", 0, 1);
        string grid = SectorGridBuild.Write(ix, archivePath, Path.Combine(tmp, "sector_grid", "sector_grid.json"), cancel);
        Lap("grid");
        report?.Invoke("map: lights", 0, 1);
        string lightsDir = Path.Combine(folder, "lights", Stem);
        Directory.CreateDirectory(lightsDir);
        string lightsTmp = Path.Combine(lightsDir, "world.jsonl.tmp");
        long lights = WriteLights(byId, lightsTmp);
        File.Move(lightsTmp, Path.Combine(lightsDir, "world.jsonl"), overwrite: true);
        Lap("lights");

        // Swap the finished folder in; the index (the step's output) ends up newest.
        string dest = Path.Combine(folder, "map");
        if (Directory.Exists(dest))
        {
            string old = Path.Combine(folder, "map.old");
            if (Directory.Exists(old)) Directory.Delete(old, recursive: true);
            Directory.Move(dest, old);
            Directory.Move(tmp, dest);
            try { Directory.Delete(old, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        else Directory.Move(tmp, dest);
        File.SetLastWriteTimeUtc(Path.Combine(dest, "placements", Stem, "index.jsonl"), DateTime.UtcNow);

        LastSummary = $"{files.Count:N0} meta files, {placed:N0} placement files, {arch.Count:N0} archetypes, {pb:N0} prop + {gb:N0} grass batches, " +
            $"{interiors:N0} interior instances, {lights:N0} lights, grid {grid}; {string.Join(", ", times)}";
    }

    // ---------------- names ----------------

    /// <summary>joaat(model name) to (name, entry id) for the drawables, fragments and drawable dictionaries of the archive.</summary>
    public static Dictionary<uint, (string Name, string Id)> ModelNames(ArchiveIndex ix)
    {
        var m = new Dictionary<uint, (string, string)>();
        foreach (var e in ix.Entries)
        {
            string id = null;
            if (e.Members != null)
            {
                id = EntryId(ix, e);
                // Members first: a dictionary is often named after its first member.
                foreach (var n in e.Members)
                    m.TryAdd(NameHash.Joaat(n), (n, id + "#" + n));
            }
            if (e.Name != null && e.RType is "dr" or "ft" or "dd")
                m.TryAdd(NameHash.Joaat(e.Name), (e.Name, id ?? EntryId(ix, e)));
        }
        return m;
    }

    /// <summary>
    /// The map data takes about a tenth of the archive. The previous build is kept until the new one is complete, unless
    /// the drive cannot hold both; without room even then, fails before the long scan with what is needed.
    /// </summary>
    static void EnsureSpace(string folder, long need)
    {
        Directory.CreateDirectory(folder);
        // Left by a build that was stopped.
        string partial = Path.Combine(folder, "map.new"), old = Path.Combine(folder, "map");
        if (Directory.Exists(partial)) Directory.Delete(partial, recursive: true);
        var drive = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(folder))!);
        if (drive.AvailableFreeSpace >= need) return;
        if (Directory.Exists(old)) Directory.Delete(old, recursive: true);
        if (drive.AvailableFreeSpace < need)
            throw new IOException($"the map data needs about {need / 1e9:F0} GB free on {drive.Name} ({drive.AvailableFreeSpace / 1e9:F0} GB free now). " +
                "Free some space, or set the VANTA_GTA6_INDEX environment variable to a folder on another drive.");
    }

    static string EntryId(ArchiveIndex ix, IndexEntry e) => ArchiveId + "@" + e.Off.ToString("x");

    // ---------------- scan ----------------

    static List<MapFileRec> ScanAll(ArchiveIndex ix, string archivePath, InstanceWriter instances, Action<string, long, long> report, CancellationToken cancel)
    {
        var metas = ix.Entries.Where(e => e.Kind == EntryKind.Resource && e.Sub == "7a").OrderBy(e => e.Off).ToList();
        var bag = new ConcurrentBag<MapFileRec>();
        long done = 0, total = metas.Count;
        var chunks = new List<(int, int)>();
        for (int i = 0; i < metas.Count; i += 64) chunks.Add((i, Math.Min(metas.Count, i + 64)));
        Parallel.ForEach(chunks, new ParallelOptions { CancellationToken = cancel, MaxDegreeOfParallelism = Environment.ProcessorCount }, ch =>
        {
            using var f = new FileStream(archivePath, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16, FileOptions.RandomAccess);
            for (int i = ch.Item1; i < ch.Item2; i++)
            {
                MapFileRec r = null;
                try
                {
                    r = MapScan.Read(f, metas[i], ArchiveId);
                }
                catch (Exception ex) when (ex is InvalidDataException or IOException or IndexOutOfRangeException or ArgumentException or OverflowException)
                {
                    // A damaged or misgrouped entry is left out.
                }
                if (r != null)
                {
                    instances.Write(r); // outside the catch: a full disk must stop the step
                    bag.Add(r);
                }
                long d = Interlocked.Increment(ref done);
                if (d % 1000 == 0) report?.Invoke("map: reading map files", d, total);
            }
        });
        report?.Invoke("map: reading map files", total, total);
        return bag.OrderBy(r => r.Off).ToList();
    }

    // ---------------- archetypes ----------------

    /// <summary>
    /// One record per archetype hash: the most common lodDist among its definitions (ties: the larger), represented by
    /// the first definition with that value. Writes archetype_lod.jsonl sorted by hash.
    /// </summary>
    static Dictionary<uint, ArchLod> ArchetypeTable(List<MapFileRec> files, Dictionary<uint, (string Name, string Id)> names, string path)
    {
        var all = new Dictionary<uint, List<ArchLod>>();
        foreach (var f in files)
            foreach (var a in f.Archetypes)
            {
                if (!all.TryGetValue(a.Hash, out var l)) all[a.Hash] = l = new List<ArchLod>();
                l.Add(a);
            }
        var res = new Dictionary<uint, ArchLod>(all.Count);
        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20);
        using var w = new Utf8JsonWriter(fs);
        foreach (var h in all.Keys.OrderBy(k => k))
        {
            var v = all[h];
            var count = new SortedDictionary<uint, (int N, int First)>();
            for (int i = 0; i < v.Count; i++)
            {
                uint bits = BitConverter.SingleToUInt32Bits(v[i].LodDist);
                count[bits] = count.TryGetValue(bits, out var c) ? (c.N + 1, c.First) : (1, i);
            }
            int bestN = -1, bestFirst = 0;
            float bestVal = 0;
            foreach (var (bits, c) in count)
            {
                float val = BitConverter.UInt32BitsToSingle(bits);
                if (c.N > bestN || (c.N == bestN && val.CompareTo(bestVal) > 0))
                    (bestN, bestFirst, bestVal) = (c.N, c.First, val);
            }
            var a = v[bestFirst];
            res[h] = a;
            names.TryGetValue(h, out var nm);
            w.WriteStartObject();
            w.WriteString("archetype", h.ToString("x8"));
            Str(w, "name", nm.Name);
            Str(w, "model_id", nm.Id);
            Num(w, "lod_dist", a.LodDist);
            Num(w, "hd_texture_dist", a.HdTextureDist);
            Num(w, "bs_radius", a.BsRadius);
            Vec(w, "bs_centre", a.BsCentre);
            w.WriteNumber("definitions", v.Count);
            w.WriteNumber("flags", a.Flags);
            w.WriteStartArray("tuning_keys");
            w.WriteStringValue(a.Key0.ToString("x16"));
            w.WriteStringValue(a.Key1.ToString("x16"));
            w.WriteStringValue(a.Key2.ToString("x16"));
            w.WriteEndArray();
            if (count.Count > 1)
            {
                w.WriteStartArray("lod_dist_values");
                foreach (var k in count.Keys.Select(BitConverter.UInt32BitsToSingle).OrderBy(x => x)) NumValue(w, k);
                w.WriteEndArray();
            }
            w.WriteEndObject();
            w.Flush();
            fs.WriteByte((byte)'\n');
            w.Reset();
        }
        return res;
    }

    // ---------------- placements ----------------

    sealed record Summary(string Id, long Off, uint NameHash, uint ParentHash, int Entities, int Resolved, Vector3 Lo, Vector3 Hi, string Space);

    static string RenderHint(string name, bool hasModel)
    {
        if (!hasModel) return "placeholder";
        string n = name.ToLowerInvariant();
        if (n.Contains("vfx") && (n.Contains("proxy") || n.Contains("dummy"))) return "vfx_proxy";
        if (n.EndsWith("_lit_proxy")) return "light_proxy";
        if (n.EndsWith("_pxy") || n.EndsWith("shell_proxy") || (n.StartsWith("int_") && n.Contains("_proxy"))) return "interior_proxy";
        if (n.EndsWith("_shadow")) return "shadow_proxy";
        return null;
    }

    static string LevelName(long? level) => level switch
    {
        0 => "HD", 1 => "LOD", 2 => "SLOD1", 3 => "SLOD2", 4 => "SLOD3", 5 => "ORPHAN_HD", 6 => "SLOD4", _ => "unknown",
    };

    /// <summary>Interior membership of entities: interior name, first room listing it, entity set.</summary>
    static Dictionary<int, (uint Interior, uint? Room, uint? Set)> Membership(MapFileRec f)
    {
        var d = new Dictionary<int, (uint, uint?, uint?)>();
        foreach (var x in f.Mlos)
        {
            foreach (int i in x.Entities) d.TryAdd(i, (x.Name, null, null));
            foreach (var (rn, es) in x.Rooms)
                foreach (int i in es)
                {
                    var v = d.TryGetValue(i, out var cur) ? cur : (x.Name, null, null);
                    if (v.Item2 == null) v.Item2 = rn;
                    d[i] = v;
                }
            foreach (var (sn, es) in x.Sets)
                foreach (int i in es)
                {
                    var v = d.TryGetValue(i, out var cur) ? cur : (x.Name, null, null);
                    v.Item3 = sn;
                    d[i] = v;
                }
        }
        return d;
    }

    static int WritePlacements(List<MapFileRec> files, Dictionary<int, LodParentRec>[] parents, Dictionary<uint, ArchLod> arch,
        Dictionary<uint, (string Name, string Id)> names, string dir, CancellationToken cancel)
    {
        var sums = new ConcurrentBag<Summary>();
        Parallel.For(0, files.Count, new ParallelOptions { CancellationToken = cancel }, fi =>
        {
            var f = files[fi];
            if (f.Entities.Length == 0) return;
            var member = Membership(f);
            var ps = parents[fi];
            string space = f.Space;
            int resolved = 0;
            var lo = new Vector3(float.MaxValue);
            var hi = new Vector3(float.MinValue);
            using (var fs = new FileStream(Path.Combine(dir, f.Off.ToString("x") + ".json"), FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16))
            using (var w = new Utf8JsonWriter(fs))
            {
                w.WriteStartObject();
                w.WriteString("id", f.Id);
                w.WriteString("space", space);
                w.WriteString("name_hash", f.NameHash.ToString("x8"));
                w.WriteString("parent_hash", f.ParentHash.ToString("x8"));
                w.WriteStartArray("entities");
                for (int i = 0; i < f.Entities.Length; i++)
                {
                    var e = f.Entities[i];
                    lo = Vector3.Min(lo, e.Position);
                    hi = Vector3.Max(hi, e.Position);
                    bool hit = names.TryGetValue(e.Archetype, out var nm);
                    if (hit) resolved++;
                    w.WriteStartObject();
                    w.WriteNumber("archetype", e.Archetype);
                    if (hit)
                    {
                        w.WriteString("name", nm.Name);
                        w.WriteString("model_id", nm.Id);
                    }
                    Vec(w, "position", e.Position);
                    var q = e.Rotation;
                    Quat(w, "rotation", q);
                    Quat(w, "rotation_world", new Quaternion(-q.X, -q.Y, -q.Z, q.W));
                    Num(w, "scale_xy", e.ScaleXY);
                    Num(w, "scale_z", e.ScaleZ);
                    w.WriteNumber("flags", e.Flags);
                    w.WriteString("guid", e.Guid.ToString("x16"));
                    if (e.TintRow != 0) w.WriteNumber("tint_row", e.TintRow);
                    if (RenderHint(nm.Name ?? "", hit) is { } reason)
                    {
                        w.WriteBoolean("render", false);
                        w.WriteString("render_reason", reason);
                    }
                    w.WriteStartObject("lod");
                    w.WriteString("level", LevelName(e.Level));
                    long? inst = e.ParentInstance is >= 0 ? e.ParentInstance : null;
                    long? pidx = e.ParentInstance == -1 && e.ParentIndex is >= 0 ? e.ParentIndex : null;
                    NullableInt(w, "parent_index", pidx);
                    NullableInt(w, "parent_instance", inst);
                    w.WriteString("parent_link", inst != null ? "batch_instance" : "parent_file");
                    NullableInt(w, "num_children", e.NumChildren);
                    NullableNum(w, "lod_dist", e.LodDist);
                    NullableNum(w, "child_lod_dist", e.ChildLodDist);
                    NullableInt(w, "priority", e.Priority);
                    if (arch.TryGetValue(e.Archetype, out var al))
                    {
                        double own = e.LodDist ?? -1;
                        Num(w, "archetype_lod_dist", al.LodDist);
                        Num(w, "hd_texture_dist", al.HdTextureDist);
                        Num(w, "effective_lod_dist", own > 0 ? (float)own : al.LodDist);
                    }
                    if (ps != null && ps.TryGetValue(i, out var p)) WriteParent(w, p, names);
                    w.WriteEndObject();
                    if (member.TryGetValue(i, out var mi))
                    {
                        w.WriteStartObject("interior");
                        w.WriteString("interior", mi.Interior.ToString("x8"));
                        if (mi.Room is { } room) w.WriteString("room", room.ToString("x8")); else w.WriteNull("room");
                        if (mi.Set is { } set) w.WriteString("entity_set", set.ToString("x8")); else w.WriteNull("entity_set");
                        w.WriteEndObject();
                    }
                    w.WriteEndObject();
                    if (w.BytesPending > 1 << 16) w.Flush();
                }
                w.WriteEndArray();
                w.WriteEndObject();
            }
            sums.Add(new Summary(f.Id, f.Off, f.NameHash, f.ParentHash, f.Entities.Length, resolved, lo, hi, space));
        });

        var list = sums.OrderBy(s => s.Id, StringComparer.Ordinal).ToList();
        var byName = new Dictionary<uint, string>();
        foreach (var s in list)
            if (s.NameHash != 0) byName[s.NameHash] = s.Id;
        using (var fs = new FileStream(Path.Combine(dir, "index.jsonl"), FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
        using (var w = new Utf8JsonWriter(fs))
        {
            foreach (var s in list)
            {
                w.WriteStartObject();
                w.WriteString("id", s.Id);
                w.WriteString("file", $"placements/{Stem}/{s.Off:x}.json");
                w.WriteString("name_hash", s.NameHash.ToString("x8"));
                w.WriteString("parent_hash", s.ParentHash.ToString("x8"));
                if (s.ParentHash != 0 && byName.TryGetValue(s.ParentHash, out var pid)) w.WriteString("parent_id", pid); else w.WriteNull("parent_id");
                w.WriteNumber("entities", s.Entities);
                w.WriteNumber("resolved", s.Resolved);
                w.WriteStartArray("bbox");
                VecValue(w, s.Lo);
                VecValue(w, s.Hi);
                w.WriteEndArray();
                w.WriteString("space", s.Space);
                w.WriteEndObject();
                w.Flush();
                fs.WriteByte((byte)'\n');
                w.Reset();
            }
        }
        return list.Count;
    }

    static void WriteParent(Utf8JsonWriter w, LodParentRec p, Dictionary<uint, (string Name, string Id)> names)
    {
        w.WriteStartObject("parent");
        w.WriteString("kind", p.Kind);
        w.WriteString("map", p.Map);
        if (p.Kind == "batch")
        {
            w.WriteNumber("batch", p.Batch);
            w.WriteNumber("instance", p.Instance);
        }
        else w.WriteNumber("parent_index", p.ParentIndex);
        w.WriteString("archetype", p.Archetype.ToString("x8"));
        names.TryGetValue(p.Archetype, out var nm);
        Str(w, "name", nm.Name);
        Str(w, "model_id", nm.Id);
        if (p.Distance is { } d) Num(w, "distance", d); else w.WriteNull("distance");
        if (p.LevelOk is { } lok) w.WriteBoolean("level_ok", lok);
        if (p.Inside is { } ins) w.WriteBoolean("inside", ins);
        w.WriteString("method", p.Method);
        w.WriteString("confidence", p.Confidence);
        w.WriteNumber("alternatives", p.Alternatives);
        w.WriteEndObject();
    }

    // ---------------- batches ----------------

    /// <summary>
    /// Writes the instances of each map file as it is read and releases them: the whole world has several GB. The order
    /// in the files is the order of reading; batches.jsonl says where each batch starts.
    /// </summary>
    sealed class InstanceWriter : IDisposable
    {
        readonly FileStream _props, _grass, _aux;
        long _firstProp, _firstGrass;

        public InstanceWriter(string dir)
        {
            FileStream Open(string name) => new(Path.Combine(dir, name), FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20);
            _props = Open("batch_props.bin");
            _grass = Open("batch_grass.bin");
            _aux = Open("batch_grass_aux.bin");
        }

        public void Write(MapFileRec f)
        {
            if (f.Props.Count == 0 && f.Grass.Count == 0) return;
            lock (_props)
            {
                foreach (var b in f.Props)
                {
                    b.First = _firstProp;
                    _props.Write(b.Data);
                    b.Data = null;
                    _firstProp += b.Count;
                }
                foreach (var b in f.Grass)
                {
                    b.First = _firstGrass;
                    _grass.Write(b.Data);
                    _aux.Write(b.Aux);
                    b.Data = b.Aux = null;
                    _firstGrass += b.Count;
                }
            }
        }

        public void Dispose()
        {
            _props.Dispose();
            _grass.Dispose();
            _aux.Dispose();
        }
    }

    static (int Props, int Grass) WriteBatches(List<MapFileRec> files, Dictionary<uint, (string Name, string Id)> names, string dir)
    {
        int np = 0, ng = 0;
        using var meta = new FileStream(Path.Combine(dir, "batches.jsonl"), FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20);
        using var w = new Utf8JsonWriter(meta);
        void Head(string kind, MapFileRec f, uint archetype, Vector3 min, Vector3 max)
        {
            names.TryGetValue(archetype, out var nm);
            w.WriteStartObject();
            w.WriteString("kind", kind);
            w.WriteString("map", f.Id);
            w.WriteString("archetype", archetype.ToString("x8"));
            Str(w, "name", nm.Name);
            Str(w, "model_id", nm.Id);
            w.WriteStartArray("bbox");
            VecValue(w, min);
            VecValue(w, max);
            w.WriteEndArray();
        }
        void End()
        {
            w.WriteEndObject();
            w.Flush();
            meta.WriteByte((byte)'\n');
            w.Reset();
        }
        foreach (var f in files)
        {
            foreach (var b in f.Props)
            {
                Head("prop", f, b.Archetype, b.Min, b.Max);
                Num(w, "lod_distance", b.LodDistance);
                w.WriteNumber("first", b.First);
                w.WriteNumber("count", b.Count);
                End();
                np++;
            }
            foreach (var b in f.Grass)
            {
                Head("grass", f, b.Archetype, b.Min, b.Max);
                Vec(w, "scale_range", b.ScaleRange);
                Num(w, "lod_distance", b.LodDistance);
                w.WriteNumber("first", b.First);
                w.WriteNumber("count", b.Count);
                w.WriteBoolean("has_grass_aux", true);
                End();
                ng++;
            }
        }
        return (np, ng);
    }

    // ---------------- interiors ----------------

    static int WriteInteriors(List<MapFileRec> byId, string dir)
    {
        var byName = new Dictionary<uint, (MapFileRec File, MloRec Mlo)>();
        foreach (var f in byId)
            foreach (var m in f.Mlos)
                byName.TryAdd(m.Name, (f, m));
        int n = 0;
        using var fs = new FileStream(Path.Combine(dir, "interiors.jsonl"), FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20);
        using var w = new Utf8JsonWriter(fs);
        foreach (var f in byId)
        {
            for (int i = 0; i < f.Instances.Count; i++)
            {
                var inst = f.Instances[i];
                w.WriteStartObject();
                w.WriteString("archetype", inst.Archetype.ToString("x8"));
                w.WriteString("map", f.Id);
                w.WriteNumber("instance", i);
                Vec(w, "position", inst.Position);
                Quat(w, "rotation_world", inst.Rotation);
                if (inst.AuthoredSets != null)
                {
                    w.WriteStartArray("authored_entity_sets");
                    foreach (uint h in inst.AuthoredSets) w.WriteNumberValue(h);
                    w.WriteEndArray();
                }
                if (byName.TryGetValue(inst.Archetype, out var hit))
                {
                    w.WriteString("interior_file", hit.File.Id);
                    Ints(w, "entities", hit.Mlo.Entities);
                    Ints(w, "entity_set_entities", hit.Mlo.SetEntities);
                    w.WriteStartArray("bbox");
                    VecValue(w, hit.Mlo.Min);
                    VecValue(w, hit.Mlo.Max);
                    w.WriteEndArray();
                }
                w.WriteEndObject();
                w.Flush();
                fs.WriteByte((byte)'\n');
                w.Reset();
                n++;
            }
        }
        return n;
    }

    // ---------------- lights ----------------

    /// <summary>
    /// Every placed light in world space: the light sets of archetypes (first definition of each) on exterior
    /// entities, the sets attached to exterior entities themselves, and both again for the entities of each interior
    /// through the interior instance's transform. Lights of group-local files are not placed and are left out.
    /// </summary>
    static long WriteLights(List<MapFileRec> byId, string path)
    {
        var byArch = new Dictionary<uint, LightSetRec>();
        var byMlo = new Dictionary<uint, (MapFileRec File, MloRec Mlo)>();
        foreach (var f in byId)
        {
            foreach (var m in f.Mlos) byMlo.TryAdd(m.Name, (f, m));
            foreach (var s in f.LightSets)
                if (s.OwnedByArchetype) byArch.TryAdd(s.Archetype, s);
        }
        long placed = 0;
        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20);
        using var w = new Utf8JsonWriter(fs);
        void Emit(string map, int ei, in EntityRec en, LightSetRec s, MloInstanceRec inst)
        {
            var qe = new Quaternion(-en.Rotation.X, -en.Rotation.Y, -en.Rotation.Z, en.Rotation.W);
            var q = inst == null ? qe : inst.Rotation * qe;
            foreach (var l in s.Lights)
            {
                var local = new Vector3(l.Position.X * en.ScaleXY, l.Position.Y * en.ScaleXY, l.Position.Z * en.ScaleZ);
                var p = en.Position + Vector3.Transform(local, qe);
                if (inst != null) p = inst.Position + Vector3.Transform(p, inst.Rotation);
                w.WriteStartObject();
                Vec(w, "p", p);
                Vec(w, "dir", Vector3.Transform(l.Direction, q));
                Vec(w, "tangent", Vector3.Transform(l.Tangent, q));
                Vec(w, "extents", l.Extents);
                w.WriteString("colour", l.Colour.ToString("x6"));
                w.WriteNumber("type", l.Type);
                Num(w, "intensity", l.Intensity);
                Num(w, "range", l.Range);
                Num(w, "falloff_exponent", l.FalloffExponent);
                w.WriteStartArray("cone");
                NumValue(w, l.ConeInner);
                NumValue(w, l.ConeOuter);
                w.WriteEndArray();
                w.WriteNumber("time_flags", l.TimeFlags);
                w.WriteBoolean("night_only", l.TimeFlags != 0 && (l.TimeFlags & 0x0FFF80) == 0);
                w.WriteString("archetype", en.Archetype.ToString("x8"));
                w.WriteString("map", map);
                w.WriteNumber("entity", ei);
                w.WriteString("space", "world");
                w.WriteEndObject();
                w.Flush();
                fs.WriteByte((byte)'\n');
                w.Reset();
                placed++;
            }
        }
        foreach (var f in byId)
        {
            if (!f.IsGroup)
            {
                for (int ei = 0; ei < f.Entities.Length; ei++)
                    if (!f.Interior.Contains(ei) && byArch.TryGetValue(f.Entities[ei].Archetype, out var s))
                        Emit(f.Id, ei, f.Entities[ei], s, null);
                foreach (var s in f.LightSets)
                    if (!s.OwnedByArchetype && s.EntityIndex >= 0 && s.EntityIndex < f.Entities.Length && !f.Interior.Contains(s.EntityIndex))
                        Emit(f.Id, s.EntityIndex, f.Entities[s.EntityIndex], s, null);
            }
            foreach (var inst in f.Instances)
            {
                if (!byMlo.TryGetValue(inst.Archetype, out var hit)) continue;
                foreach (int ei in hit.Mlo.Entities.Concat(hit.Mlo.SetEntities))
                {
                    if (ei >= hit.File.Entities.Length) continue;
                    var en = hit.File.Entities[ei];
                    if (byArch.TryGetValue(en.Archetype, out var s)) Emit(hit.File.Id, ei, en, s, inst);
                    foreach (var es in hit.File.LightSets)
                        if (!es.OwnedByArchetype && es.EntityIndex == ei) Emit(hit.File.Id, ei, en, es, inst);
                }
            }
        }
        return placed;
    }

    // ---------------- JSON helpers ----------------

    /// <summary>A float, or null when it is not finite (JSON has no NaN).</summary>
    internal static void NumValue(Utf8JsonWriter w, float v)
    {
        if (float.IsFinite(v)) w.WriteNumberValue(v); else w.WriteNullValue();
    }

    internal static void Num(Utf8JsonWriter w, string name, float v)
    {
        w.WritePropertyName(name);
        NumValue(w, v);
    }

    static void NullableNum(Utf8JsonWriter w, string name, double? v)
    {
        if (v is { } x && double.IsFinite(x)) w.WriteNumber(name, x); else w.WriteNull(name);
    }

    static void NullableInt(Utf8JsonWriter w, string name, long? v)
    {
        if (v is { } x) w.WriteNumber(name, x); else w.WriteNull(name);
    }

    static void Str(Utf8JsonWriter w, string name, string v)
    {
        if (v != null) w.WriteString(name, v); else w.WriteNull(name);
    }

    internal static void VecValue(Utf8JsonWriter w, Vector3 v)
    {
        w.WriteStartArray();
        NumValue(w, v.X);
        NumValue(w, v.Y);
        NumValue(w, v.Z);
        w.WriteEndArray();
    }

    internal static void Vec(Utf8JsonWriter w, string name, Vector3 v)
    {
        w.WritePropertyName(name);
        VecValue(w, v);
    }

    static void Quat(Utf8JsonWriter w, string name, Quaternion q)
    {
        w.WriteStartArray(name);
        NumValue(w, q.X);
        NumValue(w, q.Y);
        NumValue(w, q.Z);
        NumValue(w, q.W);
        w.WriteEndArray();
    }

    static void Ints(Utf8JsonWriter w, string name, List<int> v)
    {
        w.WriteStartArray(name);
        foreach (int i in v) w.WriteNumberValue(i);
        w.WriteEndArray();
    }
}
