using System;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Vanta.Games.GTA6.Integration.Index;
using Vanta.Games.GTA6.Integration.Ped;

namespace Vanta.Games.GTA6.Integration.Map.Build;

/// <summary>
/// World sector grids: PSO files of levels.rpf whose root (d56f1e2c) holds an array of 32-byte records (9c834886):
/// i32 x, i32 y (cell = floor(world / cell size)), u32 always 0, u32 bundle key, u32 index inside the bundle, 4 bytes
/// of padding, u64 map group id (0 in the cell lists). levels.rpf has eight such files at three cell sizes, which are
/// not stored: measured as 1024 m (files 1-2), 512 m (3-6) and 60 m (7-8, the world grid). The world grid (the file
/// with the most records) is written to sector_grid.json.
/// </summary>
public static class SectorGridBuild
{
    public const uint Record = 0x9c834886;
    const int RecordSize = 32;
    static readonly float[] LevelsCellM = { 1024, 1024, 512, 512, 512, 512, 60, 60 };
    /// <summary>Expected record schema: member hash, offset, type.</summary>
    static readonly (uint Hash, uint Off, byte Ty)[] Schema =
    {
        (0x9303a5e5, 0, 20), (0x80950108, 4, 20), (0x53149a19, 8, 21), (0x8fab3f0b, 12, 21), (0x56f5c799, 16, 21), (0xf24b342d, 24, 79),
    };

    public readonly record struct Sector(int X, int Y, uint Zero, uint Group, uint Index, ulong Hash64);

    static byte[] ReadAll(FileStream f, IndexEntry e)
    {
        var parts = e.Streams.Select(s => ResourceNames.ReadStream(f, s)).ToList();
        if (parts.Count == 1) return parts[0];
        var b = new byte[parts.Sum(p => p.Length)];
        int at = 0;
        foreach (var p in parts)
        {
            Buffer.BlockCopy(p, 0, b, at, p.Length);
            at += p.Length;
        }
        return b;
    }

    /// <summary>The sector records of a PSO file, or null when it is not a sector grid.</summary>
    public static List<Sector> Decode(byte[] d)
    {
        var needle = BitConverter.GetBytes(Record);
        if (d.AsSpan(0, Math.Min(d.Length, 4096 + 3)).IndexOf(needle) < 0) return null;
        var m = Meta7a.ParsePso(d);
        if (m == null || !m.Structs.TryGetValue(Record, out var sd) || sd.Size != RecordSize) return null;
        foreach (var (h, off, ty) in Schema)
        {
            var x = sd.Members.FirstOrDefault(k => k.Hash == h);
            if (x == null || x.Off != off || x.Ty != ty) return null;
        }
        var sys = m.Resource.Sys;
        var res = new List<Sector>();
        foreach (var (h, len, o) in m.Blocks)
        {
            if (h != Record) continue;
            if (o < 0 || len % RecordSize != 0 || o + len > sys.Length) return null;
            for (int r = o; r < o + len; r += RecordSize)
            {
                var s = sys.AsSpan(r);
                res.Add(new Sector(BinaryPrimitives.ReadInt32LittleEndian(s), BinaryPrimitives.ReadInt32LittleEndian(s[4..]),
                    BinaryPrimitives.ReadUInt32LittleEndian(s[8..]), BinaryPrimitives.ReadUInt32LittleEndian(s[12..]),
                    BinaryPrimitives.ReadUInt32LittleEndian(s[16..]), BinaryPrimitives.ReadUInt64LittleEndian(s[24..])));
            }
        }
        return res.Count > 0 ? res : null;
    }

    /// <summary>Finds the grids and writes the world grid to <paramref name="path"/>; returns a short description.</summary>
    public static string Write(ArchiveIndex ix, string archivePath, string path, CancellationToken cancel)
    {
        var psos = ix.Entries.Where(e => e.Kind == EntryKind.Pso && e.USize >= RecordSize).OrderBy(e => e.Off).ToList();
        var found = new ConcurrentDictionary<int, List<Sector>>();
        Parallel.For(0, psos.Count, new ParallelOptions { CancellationToken = cancel }, () => new FileStream(archivePath, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16, FileOptions.RandomAccess),
            (i, _, f) =>
            {
                try
                {
                    if (Decode(ReadAll(f, psos[i])) is { } g) found[i] = g;
                }
                catch (Exception ex) when (ex is InvalidDataException or IOException or ArgumentException or IndexOutOfRangeException) { }
                return f;
            }, f => f.Dispose());
        var grids = found.OrderBy(kv => kv.Key).Select(kv => (Id: MapDataStep.ArchiveId + "@" + psos[kv.Key].Off.ToString("x"), Sectors: kv.Value)).ToList();
        if (grids.Count == 0) return "none";
        int pick = 0;
        for (int i = 1; i < grids.Count; i++)
            if (grids[i].Sectors.Count > grids[pick].Sectors.Count) pick = i;
        float cellM = grids.Count == LevelsCellM.Length ? LevelsCellM[pick] : 60f;
        var (id, sec) = grids[pick];

        int minX = sec.Min(s => s.X), minY = sec.Min(s => s.Y), maxX = sec.Max(s => s.X), maxY = sec.Max(s => s.Y);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20);
        using var w = new Utf8JsonWriter(fs);
        w.WriteStartObject();
        w.WriteString("entry", id);
        w.WriteString("kind", sec.Any(s => s.Hash64 != 0) ? "map_groups" : "cells");
        w.WriteNumber("cell_m", cellM);
        w.WriteNumber("records", sec.Count);
        w.WriteNumber("cells", sec.Select(s => (s.X, s.Y)).Distinct().Count());
        w.WriteNumber("bundles", sec.Select(s => s.Group).Distinct().Count());
        w.WriteNumber("map_groups", sec.Where(s => s.Hash64 != 0).Select(s => s.Hash64).Distinct().Count());
        w.WriteStartObject("cell_range");
        w.WriteNumber("min_x", minX);
        w.WriteNumber("min_y", minY);
        w.WriteNumber("max_x", maxX);
        w.WriteNumber("max_y", maxY);
        w.WriteEndObject();
        w.WriteStartObject("world_bounds_m");
        w.WriteStartArray("min");
        w.WriteNumberValue(minX * cellM);
        w.WriteNumberValue(minY * cellM);
        w.WriteEndArray();
        w.WriteStartArray("max");
        w.WriteNumberValue((maxX + 1) * cellM);
        w.WriteNumberValue((maxY + 1) * cellM);
        w.WriteEndArray();
        w.WriteEndObject();
        w.WriteNumber("nonzero_zero_field", sec.Count(s => s.Zero != 0));
        w.WriteNumber("nonzero_hash64", sec.Count(s => s.Hash64 != 0));
        w.WriteString("cell_rule", "cell = floor(world / cell_m); cell (x, y) covers x*cell_m .. (x+1)*cell_m; cell_m is measured, not stored");
        w.WriteStartArray("sectors");
        foreach (var s in sec)
        {
            w.WriteStartObject();
            w.WriteNumber("x", s.X);
            w.WriteNumber("y", s.Y);
            w.WriteNumber("zero", s.Zero);
            w.WriteNumber("group", s.Group);
            w.WriteNumber("index", s.Index);
            w.WriteNumber("hash64", s.Hash64);
            w.WriteEndObject();
        }
        w.WriteEndArray();
        w.WriteEndObject();
        return $"{id} ({sec.Count} records, {grids.Count} grids)";
    }
}
