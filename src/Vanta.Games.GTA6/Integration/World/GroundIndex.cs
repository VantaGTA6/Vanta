#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Ai;
using Vanta.Games.GTA6.Integration.Index;
using Vanta.Games.GTA6.Integration.Ped;

namespace Vanta.Games.GTA6.Integration.World;

/// <summary>
/// Where the collision meshes and navigation tiles are. They have no names in the archives, so every unnamed resource
/// is looked at once; the result is kept beside the archive index as <see cref="FileName"/>.
/// </summary>
public sealed partial class GroundIndex
{
    public const string FileName = "ground_meshes.json";

    /// <summary>Archives that hold them.</summary>
    public static readonly string[] Archives = { "levels.rpf", "navmeshes.rpf" };

    /// <summary>What is in a prop's or interior's own space lies around the origin; what is on the map does not.</summary>
    const float Local = 400;

    public readonly List<(GroundItem Item, long[][] Streams)> Items = new();

    /// <summary>Names of collision surfaces, from the material lists of common.rpf.</summary>
    public readonly SortedDictionary<uint, string> SurfaceNames = new();

    readonly Dictionary<(string, long), long[][]> _streams = new();
    string _gameDir = "";

    /// <summary>The index in <paramref name="folder"/>, made first when it is missing or older than the archive indices.</summary>
    public static GroundIndex? Open(string gameDir, string folder, Action<string, long, long>? progress = null, CancellationToken cancel = default)
    {
        string path = Path.Combine(folder, FileName);
        var sources = Archives.Select(a => IndexStore.IndexPath(a, folder)).Where(File.Exists).ToList();
        if (sources.Count == 0) return null;
        GroundIndex? ix = null;
        if (File.Exists(path) && sources.All(s => File.GetLastWriteTimeUtc(s) <= File.GetLastWriteTimeUtc(path)))
            try { ix = Load(path); } catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException) { }
        if (ix is null)
        {
            ix = Build(gameDir, folder, progress, cancel);
            try { ix.Save(path); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        ix._gameDir = gameDir;
        foreach (var (i, s) in ix.Items) ix._streams[(i.Archive, i.Offset)] = s;
        return ix;
    }

    public static GroundIndex Build(string gameDir, string folder, Action<string, long, long>? progress = null, CancellationToken cancel = default)
    {
        var ix = new GroundIndex();
        var found = new ConcurrentBag<(GroundItem, long[][])>();
        foreach (string archive in Archives.Where(a => File.Exists(IndexStore.IndexPath(a, folder)) && File.Exists(Path.Combine(gameDir, a))))
        {
            progress?.Invoke(archive, 0, 1);
            var entries = ArchiveIndex.Load(IndexStore.IndexPath(archive, folder)).Entries
                .Where(e => e.Kind == EntryKind.RageObj && string.IsNullOrEmpty(e.RType) && e.USize >= 0x140 && e.Streams.Count > 0).ToList();
            using var pe = new PackEntries(Path.Combine(gameDir, archive));
            long done = 0;
            Parallel.ForEach(entries, new ParallelOptions { CancellationToken = cancel, MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) }, e =>
            {
                long n = Interlocked.Increment(ref done);
                if (n % 512 == 0) progress?.Invoke(archive, n, entries.Count);
                var head = new PedResource { Sys = pe.Head(e, 0x140) };
                if (Kind(head) is not { } kind) return;
                Vector3 min, max;
                if (kind == GroundKind.Collision) (min, max) = GroundMesh.Box(head);
                else if (NavigationBox(pe, e, head) is { } box) (min, max) = box;
                else return;
                // tiles of the map are 128 m squares; the others belong to interiors and vehicles
                bool square = kind == GroundKind.Navigation && MathF.Abs(max.X - min.X - 128) < 0.5f && MathF.Abs(max.Y - min.Y - 128) < 0.5f;
                bool map = square || MathF.Max(min.Length(), max.Length()) >= Local;
                found.Add((new GroundItem(kind, archive, e.Off, min, max, e.USize) { OnMap = map }, e.Streams.ToArray()));
            });
        }
        ix.Items.AddRange(found.OrderBy(f => f.Item1.Archive, StringComparer.Ordinal).ThenBy(f => f.Item1.Offset));
        foreach (var (id, name) in Names(gameDir, folder)) ix.SurfaceNames[id] = name;
        return ix;
    }

    static GroundKind? Kind(PedResource head) =>
        GroundMesh.IsCollisionHead(head) ? GroundKind.Collision
        : head.Sys.Length >= 0x140 && head.U32(0x14) == NavMeshTile.Version && head.U64(0x70) >> 28 == 5 && head.U64(0x98) >> 28 == 5 ? GroundKind.Navigation
        : null;

    /// <summary>The box of a navigation tile, read without the rest of it when it lies in the first stream.</summary>
    static (Vector3, Vector3)? NavigationBox(PackEntries pe, IndexEntry e, PedResource head)
    {
        ulong at = head.U64(0xA0);
        if (at >> 28 != 5) return null;
        int o = (int)(at & 0x0FFFFFFF);
        var r = o + 32 <= e.Streams[0][2] ? new PedResource { Sys = pe.Head(e, o + 32) } : pe.LoadSys(e);
        if (o + 32 > r.Sys.Length) return null;
        Vector3 min = new(r.F32(o), r.F32(o + 4), r.F32(o + 8)), max = new(r.F32(o + 16), r.F32(o + 20), r.F32(o + 24));
        return min.X < max.X && min.Y < max.Y && min.Z <= max.Z && min.Length() < 1e5f && max.Length() < 1e5f ? (min, max) : null;
    }

    static GroundMesh? Read(PackEntries pe, IndexEntry e, GroundKind kind)
    {
        var r = pe.LoadSys(e);
        if (kind == GroundKind.Navigation) return NavMeshTile.Decode(r) is { } t ? GroundMesh.Walkable(t) : null;
        int missing = GroundMesh.Extent(r) - r.Sys.Length;
        if (missing > 0 && missing <= 16 << 20) r.Sys = r.Sys.Concat(pe.After(e, missing)).ToArray();
        return GroundMesh.Collision(r);
    }

    /// <summary>The triangles of one item.</summary>
    public GroundMesh? Read(GroundItem item)
    {
        if (!_streams.TryGetValue((item.Archive, item.Offset), out var streams)) return null;
        using var pe = new PackEntries(Path.Combine(_gameDir, item.Archive));
        return Read(pe, new IndexEntry { Off = item.Offset, Streams = streams.ToList() }, item.Kind);
    }

    // ---- surface names --------------------------------------------------------------------------------

    /// <summary>The surface id of a physics material: 18 + the ELF hash of its name modulo 32749.</summary>
    public static ushort SurfaceId(string name)
    {
        uint h = 0;
        foreach (char c in name)
        {
            h = (h << 4) + c;
            uint g = h & 0xF000_0000;
            if (g != 0) h ^= g >> 24;
            h &= ~g;
        }
        return (ushort)(18 + h % 32749);
    }

    public string SurfaceName(uint id)
    {
        if ((id & GroundMesh.Navigation) == 0) return SurfaceNames.TryGetValue(id, out var n) ? n : $"surface {id:x4}";
        uint flags = id & ~GroundMesh.Navigation;
        return (flags & NavMeshTile.Road) != 0 ? $"road ({flags:x8})" : $"walkable ({flags:x8})";
    }

    /// <summary>
    /// Ground materials whose list entry lies in a block that is not read; their names follow the pattern of the other
    /// lists and give ids the collision really uses.
    /// </summary>
    const string Terrain = "CORAL DIRT_COMPACT DIRT_LOOSE GRASS_DEAD GRASS_LONG GRASS_LUSH GRASS_SHORT GRAVEL_LARGE GRAVEL_MEDIUM GRAVEL_SMALL "
        + "GRAVEL_TRAP LEAVES LEAVES_DEAD MIXED_DIRT_GRASS MIXED_GRAVEL_DIRT MIXED_GRAVEL_GRASS MIXED_SAND_DIRT MIXED_SAND_GRASS MIXED_SAND_GRAVEL "
        + "MUD_HARD MUD_SOFT PINE_NEEDLES ROCK_BRITTLE SAND_COMPACT SAND_LOOSE SAND_SHELL SAND_WET SEAWEED SOIL TWIGS WOODCHIPS";

    static IEnumerable<(uint Id, string Name)> Names(string gameDir, string folder)
    {
        var names = new Dictionary<uint, string>();
        string index = IndexStore.IndexPath("common.rpf", folder), archive = Path.Combine(gameDir, "common.rpf");
        if (File.Exists(index) && File.Exists(archive))
        {
            using var pe = new PackEntries(archive);
            foreach (var e in ArchiveIndex.Load(index).Entries.Where(e => e.Kind is EntryKind.Xml or EntryKind.Text && e.Streams.Count > 0))
                foreach (string text in new[] { Encoding.UTF8.GetString(pe.Read(e)), Encoding.UTF8.GetString(Prefix(pe.After(e, 0x10000))) })
                    foreach (string n in MaterialNames(text)) names.TryAdd(SurfaceId(n), n);
        }
        foreach (string t in Terrain.Split(' ')) names.TryAdd(SurfaceId("TERRAIN_" + t), "TERRAIN_" + t);
        return names.Select(n => (n.Key, n.Value));
    }

    /// <summary>Material names in one XML text: the entries with a friction, and the lists of physics materials.</summary>
    public static IEnumerable<string> MaterialNames(string text)
    {
        var found = Enumerable.Empty<string>();
        if (text.Contains("<friction", StringComparison.Ordinal)) found = NameTag().Matches(text).Select(m => m.Groups[1].Value);
        if (text.Contains("<PhysicsMaterials>", StringComparison.Ordinal))
            found = found.Concat(ListTag().Matches(text).SelectMany(m => ItemTag().Matches(m.Groups[1].Value)).Select(m => m.Groups[1].Value));
        return found;
    }

    [GeneratedRegex(@"<name>\s*([A-Z0-9_]+)\s*</name>")] private static partial Regex NameTag();
    [GeneratedRegex(@"<PhysicsMaterials>(.*?)</PhysicsMaterials>", RegexOptions.Singleline)] private static partial Regex ListTag();
    [GeneratedRegex(@"<Item>\s*([A-Z0-9_]+)\s*</Item>")] private static partial Regex ItemTag();

    /// <summary>What inflates of a stream that breaks off, or nothing when there is no stream.</summary>
    static byte[] Prefix(byte[] raw)
    {
        if (raw.Length < 2 || raw[0] != 0x78 || (raw[0] << 8 | raw[1]) % 31 != 0) return Array.Empty<byte>();
        var o = new MemoryStream();
        try
        {
            using var z = new ZLibStream(new MemoryStream(raw), CompressionMode.Decompress);
            var step = new byte[64];
            for (int k; o.Length < 0x10000 && (k = z.Read(step)) > 0;) o.Write(step, 0, k);
        }
        catch (InvalidDataException) { }
        return o.ToArray();
    }

    // ---- file -----------------------------------------------------------------------------------------

    void Save(string path) => PedTables.WriteAtomic(path, fs =>
    {
        using var w = new Utf8JsonWriter(fs);
        w.WriteStartObject();
        w.WriteStartObject("surfaces");
        foreach (var (id, name) in SurfaceNames) w.WriteString(id.ToString("x"), name);
        w.WriteEndObject();
        w.WriteStartArray("items");
        foreach (var (i, streams) in Items)
        {
            w.WriteStartArray();
            w.WriteNumberValue((int)i.Kind);
            w.WriteStringValue(i.Archive);
            w.WriteNumberValue(i.Offset);
            foreach (float f in new[] { i.Min.X, i.Min.Y, i.Min.Z, i.Max.X, i.Max.Y, i.Max.Z }) w.WriteNumberValue(f);
            w.WriteNumberValue(i.Size);
            w.WriteBooleanValue(i.OnMap);
            foreach (long v in streams.SelectMany(s => s)) w.WriteNumberValue(v);
            w.WriteEndArray();
        }
        w.WriteEndArray();
        w.WriteEndObject();
    });

    static GroundIndex Load(string path)
    {
        var ix = new GroundIndex();
        using var doc = JsonDocument.Parse(File.ReadAllBytes(path));
        foreach (var p in doc.RootElement.GetProperty("surfaces").EnumerateObject()) ix.SurfaceNames[Convert.ToUInt32(p.Name, 16)] = p.Value.GetString()!;
        foreach (var e in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            var v = e.EnumerateArray().ToArray();
            float F(int k) => v[k].GetSingle();
            var item = new GroundItem((GroundKind)v[0].GetInt32(), string.Intern(v[1].GetString()!), v[2].GetInt64(), new(F(3), F(4), F(5)), new(F(6), F(7), F(8)), v[9].GetInt64()) { OnMap = v[10].GetBoolean() };
            ix.Items.Add((item, v.Skip(11).Select(x => x.GetInt64()).Chunk(3).ToArray()));
        }
        return ix;
    }
}
