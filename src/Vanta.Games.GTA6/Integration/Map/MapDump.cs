using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using Vanta.Games.GTA6.Integration.Toc;

namespace Vanta.Games.GTA6.Integration.Map;

/// <summary>
/// Reader of the map data folder ("map", built by Vanta in its index folder or imported): placements/&lt;archive&gt;/index.jsonl and
/// &lt;offset&gt;.json, batches.jsonl, interiors.jsonl, lod_parents.jsonl, archetype_lod.jsonl e sector_grid/sector_grid.json.
/// Only reads JSON and binary tables; the game's 0x7a resources are decoded by Build.MapDataStep. Missing tables read as empty.
/// Tudo em RAGE Z-up, destro, metros. Aceita UTF-8 e UTF-16 LE (dumps redirecionados no PowerShell).
/// </summary>
public sealed class MapDump
{
    public string Root { get; }
    public string Archive { get; }

    public MapDump(string mapDir, string archive = "levels")
    {
        Root = mapDir;
        Archive = archive;
    }

    string PlacementsDir => Path.Combine(Root, "placements", Archive);
    public string IndexPath => Path.Combine(PlacementsDir, "index.jsonl");
    public string BatchesPath => Path.Combine(PlacementsDir, "batches.jsonl");
    public string BatchRegionsPath => Path.Combine(PlacementsDir, "batches-regions");
    public string InteriorsPath => Path.Combine(PlacementsDir, "interiors.jsonl");
    public string LodParentsPath => Path.Combine(Root, "lod_parents.jsonl");
    public string ArchetypeLodPath => Path.Combine(Root, "archetype_lod.jsonl");
    public string SectorGridPath => Path.Combine(Root, "sector_grid", "sector_grid.json");

    // ---------------- helpers ----------------

    static IEnumerable<JsonDocument> Lines(string path)
    {
        if (!File.Exists(path)) yield break;
        using var sr = new StreamReader(path, detectEncodingFromByteOrderMarks: true);
        string line;
        while ((line = sr.ReadLine()) != null)
        {
            if (line.Length == 0) continue;
            using var doc = JsonDocument.Parse(line);
            yield return doc;
        }
    }

    internal static float F(JsonElement e, string name, float d = 0) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetSingle() : d;

    internal static int I(JsonElement e, string name, int d = 0) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : d;

    internal static string S(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    /// <summary>Hash em hex de 8 digitos ("ba85401b") ou numero; 0 se ausente.</summary>
    static uint H(JsonElement e, string name)
    {
        if (!e.TryGetProperty(name, out var v)) return 0;
        if (v.ValueKind == JsonValueKind.Number) return v.GetUInt32();
        if (v.ValueKind == JsonValueKind.String &&
            uint.TryParse(v.GetString(), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var h)) return h;
        return 0;
    }

    static Vector3 V3(JsonElement a) =>
        a.ValueKind == JsonValueKind.Array && a.GetArrayLength() >= 3
            ? new Vector3(a[0].GetSingle(), a[1].GetSingle(), a[2].GetSingle()) : default;

    static Quaternion Q(JsonElement a) =>
        a.ValueKind == JsonValueKind.Array && a.GetArrayLength() >= 4
            ? new Quaternion(a[0].GetSingle(), a[1].GetSingle(), a[2].GetSingle(), a[3].GetSingle()) : Quaternion.Identity;

    static Vector3 V3(JsonElement e, string name) => e.TryGetProperty(name, out var v) ? V3(v) : default;
    static Quaternion Q(JsonElement e, string name) => e.TryGetProperty(name, out var v) ? Q(v) : Quaternion.Identity;

    static MapSpace Space(string s) => s switch
    {
        "world" => MapSpace.World,
        "interior" => MapSpace.Interior,
        "group" => MapSpace.Group,
        "world+interior" => MapSpace.WorldInterior,
        _ => MapSpace.Unknown,
    };

    // ---------------- placements ----------------

    /// <summary>index.jsonl: um registro por arquivo de mapa (id, contagem, caixa, espaco).</summary>
    public List<MapFileInfo> ReadIndex()
    {
        var list = new List<MapFileInfo>();
        foreach (var d in Lines(IndexPath))
        {
            var e = d.RootElement;
            var info = new MapFileInfo
            {
                Id = S(e, "id"),
                File = S(e, "file"),
                ParentId = S(e, "parent_id"),
                NameHash = H(e, "name_hash"),
                ParentHash = H(e, "parent_hash"),
                Entities = I(e, "entities"),
                Resolved = I(e, "resolved"),
                Space = Space(S(e, "space")),
            };
            if (e.TryGetProperty("bbox", out var bb) && bb.GetArrayLength() == 2)
            {
                info.BoundsMin = V3(bb[0]);
                info.BoundsMax = V3(bb[1]);
            }
            list.Add(info);
        }
        return list;
    }

    /// <summary>Caminho absoluto do JSON de um arquivo de mapa ("levels.rpf@20b19c010" -> ".../20b19c010.json").</summary>
    public string PlacementPath(string id)
    {
        int at = id.IndexOf('@');
        return Path.Combine(PlacementsDir, (at >= 0 ? id[(at + 1)..] : id) + ".json");
    }

    /// <summary>Le um placements/&lt;archive&gt;/&lt;offset&gt;.json. "entities" vem na ordem do arquivo (os indices de LOD apontam para ela).</summary>
    public MapFile ReadMapFile(string id)
    {
        string path = PlacementPath(id);
        using var doc = JsonDocument.Parse(JsonTocProvider.ReadUtf8(path));
        var r = doc.RootElement;
        string actualId = S(r, "id") ?? id;
        if (!string.Equals(actualId, id, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Map placement file '{id}' contains a different map ID: '{actualId}'.");
        var mf = new MapFile
        {
            Id = actualId,
            Space = Space(S(r, "space")),
            NameHash = H(r, "name_hash"),
            ParentHash = H(r, "parent_hash"),
        };
        if (r.TryGetProperty("entities", out var ents))
            foreach (var e in ents.EnumerateArray()) mf.Entities.Add(ReadEntity(e));
        return mf;
    }

    /// <summary>Which objects of an interior file the game's camera never shows, by their place in the file.</summary>
    public Func<string, IEnumerable<int>> UnseenIn;

    /// <summary>The objects of an interior, with those the camera never shows marked as not to be drawn.</summary>
    internal MapFile ReadInteriorFile(string id)
    {
        if (ReadMapFileIfAvailable(id) is not { } file) return null;
        foreach (int i in UnseenIn?.Invoke(id) ?? [])
            if ((uint)i < (uint)file.Entities.Count && file.Entities[i] is { } e) e.Render = false;
        return file;
    }

    internal MapFile ReadMapFileIfAvailable(string id)
    {
        if (string.IsNullOrEmpty(id) || !File.Exists(PlacementPath(id)))
            return null;
        try
        {
            return ReadMapFile(id);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException
            or InvalidOperationException or FormatException or InvalidDataException)
        {
            return null;
        }
    }

    private static uint ReadTintPaletteRow(JsonElement placement)
    {
        if (placement.TryGetProperty("tint_row", out var row) && row.ValueKind == JsonValueKind.Number &&
            row.TryGetUInt32(out uint exported))
            return exported;
        if (placement.TryGetProperty("fields", out var fields) && fields.ValueKind == JsonValueKind.Object &&
            fields.TryGetProperty("3c852527", out row) && row.ValueKind == JsonValueKind.Number &&
            row.TryGetUInt32(out uint raw))
            return raw;
        return 0;
    }

    static MapEntity ReadEntity(JsonElement e)
    {
        var m = new MapEntity
        {
            Archetype = H(e, "archetype"),
            Name = S(e, "name"),
            ModelId = S(e, "model_id"),
            Position = V3(e, "position"),
            Rotation = Q(e, "rotation"),
            RotationWorld = Q(e, "rotation_world"),
            ScaleXY = F(e, "scale_xy", 1),
            ScaleZ = F(e, "scale_z", 1),
            Flags = H(e, "flags"),
            TintPaletteRow = ReadTintPaletteRow(e),
            Guid = S(e, "guid"),
            RenderReason = S(e, "render_reason"),
        };
        if (e.TryGetProperty("render", out var rd) && rd.ValueKind == JsonValueKind.False) m.Render = false;
        if (e.TryGetProperty("lod", out var l) && l.ValueKind == JsonValueKind.Object)
        {
            m.Lod = new EntityLod
            {
                Level = S(l, "level"),
                LodDist = F(l, "lod_dist", -1),
                EffectiveLodDist = F(l, "effective_lod_dist"),
                ArchetypeLodDist = F(l, "archetype_lod_dist"),
                ChildLodDist = F(l, "child_lod_dist"),
                HdTextureDist = F(l, "hd_texture_dist"),
                NumChildren = I(l, "num_children"),
                ParentLink = S(l, "parent_link"),
                Priority = I(l, "priority"),
                ParentIndex = l.TryGetProperty("parent_index", out var pi) && pi.ValueKind == JsonValueKind.Number ? pi.GetInt32() : null,
                ParentInstance = l.TryGetProperty("parent_instance", out var pn) && pn.ValueKind == JsonValueKind.Number ? pn.GetInt32() : null,
            };
            if (l.TryGetProperty("parent", out var par) && par.ValueKind == JsonValueKind.Object) m.Lod.Parent = ReadParent(par, null);
        }
        if (e.TryGetProperty("interior", out var it) && it.ValueKind == JsonValueKind.Object)
        {
            m.InteriorHash = S(it, "interior");
            m.RoomHash = S(it, "room");
            m.EntitySetHash = S(it, "entity_set");
        }
        return m;
    }

    // ---------------- batches ----------------

    /// <summary>Reads the base batch index and optional regional bundles with local binary offsets.</summary>
    public IEnumerable<MapBatch> ReadBatches(bool requireData = false)
    {
        foreach (var b in ReadBatchDirectory(PlacementsDir, requireData))
            yield return b;
        if (!Directory.Exists(BatchRegionsPath))
            yield break;
        var regions = Directory.GetDirectories(BatchRegionsPath);
        Array.Sort(regions, StringComparer.OrdinalIgnoreCase);
        foreach (var region in regions)
        foreach (var b in ReadBatchDirectory(region, requireData))
            yield return b;
    }

    private static IEnumerable<MapBatch> ReadBatchDirectory(string directory, bool requireData)
    {
        var path = Path.Combine(directory, "batches.jsonl");
        if (!File.Exists(path))
            yield break;
        bool hasProps = File.Exists(Path.Combine(directory, "batch_props.bin"));
        bool hasGrass = File.Exists(Path.Combine(directory, "batch_grass.bin"));
        // some hundred thousand lines: the order stays
        foreach (var batch in File.ReadLines(path).AsParallel().AsOrdered().Select(Read))
            if (batch != null) yield return batch;

        MapBatch Read(string line)
        {
            if (line.Length == 0) return null;
            using var d = JsonDocument.Parse(line);
            var e = d.RootElement;
            var kind = S(e, "kind") ?? S(e, "type");
            if (requireData && (kind switch { "prop" => !hasProps, "grass" => !hasGrass, _ => true }))
                return null;
            var b = new MapBatch
            {
                SourceDirectory = directory,
                Kind = kind,
                Map = S(e, "map") ?? S(e, "file"),
                Archetype = H(e, "archetype"),
                Name = S(e, "name"),
                ModelId = S(e, "model_id"),
                LodDistance = F(e, "lod_distance"),
                First = e.TryGetProperty("first", out var fv) ? fv.GetInt64() : 0,
                Count = I(e, "count"),
                ScaleRange = V3(e, "scale_range"),
                HasGrassAux = e.TryGetProperty("has_grass_aux", out var grassAux) && grassAux.ValueKind == JsonValueKind.True,
            };
            if (e.TryGetProperty("bbox", out var bb) && bb.ValueKind == JsonValueKind.Array && bb.GetArrayLength() == 2)
            {
                b.BoundsMin = V3(bb[0]);
                b.BoundsMax = V3(bb[1]);
            }
            return b;
        }
    }

    public string PropsBinPath => Path.Combine(PlacementsDir, "batch_props.bin");
    public string GrassBinPath => Path.Combine(PlacementsDir, "batch_grass.bin");

    static float Fl(ReadOnlySpan<byte> s, int k) => BitConverter.ToSingle(s.Slice(k * 4, 4));

    /// <summary>Instancias de um batch "prop": 44 B cada (pos f32x3, quat xyzw f32x4, escala f32x3, tint RGBA u8x4).</summary>
    public PropInstance[] ReadProps(MapBatch b)
    {
        const int Size = 44;
        var res = new PropInstance[b.Count];
        var path = Path.Combine(b.SourceDirectory ?? PlacementsDir, "batch_props.bin");
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        fs.Seek(b.First * Size, SeekOrigin.Begin);
        var buf = new byte[Size * b.Count];
        fs.ReadExactly(buf);
        for (int i = 0; i < res.Length; i++)
        {
            var s = buf.AsSpan(i * Size, Size);
            res[i] = new PropInstance
            {
                Position = new Vector3(Fl(s, 0), Fl(s, 1), Fl(s, 2)),
                Rotation = new Quaternion(Fl(s, 3), Fl(s, 4), Fl(s, 5), Fl(s, 6)),
                Scale = new Vector3(Fl(s, 7), Fl(s, 8), Fl(s, 9)),
                Tint = s.Slice(40, 4).ToArray(),
            };
        }
        return res;
    }

    /// <summary>Instancias de um batch "grass": 20 B cada (pos f32x3, normal x/y u8, cor u8x3, escala u8, AO u8, 1 pad).</summary>
    public GrassInstance[] ReadGrass(MapBatch b)
    {
        const int Size = 20;
        const int AuxSize = 3;
        var res = new GrassInstance[b.Count];
        string directory = b.SourceDirectory ?? PlacementsDir;
        byte[] sourceData = null;
        if (b.HasGrassAux)
        {
            try
            {
                using var aux = File.OpenRead(Path.Combine(directory, "batch_grass_aux.bin"));
                aux.Seek(b.First * AuxSize, SeekOrigin.Begin);
                var data = new byte[AuxSize * b.Count];
                aux.ReadExactly(data);
                sourceData = data;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Older or partially copied bundles can still render their base records.
            }
        }
        var path = Path.Combine(directory, "batch_grass.bin");
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        fs.Seek(b.First * Size, SeekOrigin.Begin);
        var buf = new byte[Size * b.Count];
        fs.ReadExactly(buf);
        for (int i = 0; i < res.Length; i++)
        {
            var s = buf.AsSpan(i * Size, Size);
            float nx = s[12] / 255f * 2 - 1, ny = s[13] / 255f * 2 - 1;
            res[i] = new GrassInstance
            {
                Position = new Vector3(BitConverter.ToSingle(s[..4]), BitConverter.ToSingle(s.Slice(4, 4)), BitConverter.ToSingle(s.Slice(8, 4))),
                Normal = new Vector3(nx, ny, MathF.Sqrt(MathF.Max(0, 1 - nx * nx - ny * ny))),
                Colour = s.Slice(14, 3).ToArray(),
                Scale = s[17],
                Ao = s[18],
                SourceData = sourceData == null ? null : (sourceData[i * AuxSize],
                    System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(sourceData.AsSpan(i * AuxSize + 1, 2))),
            };
        }
        return res;
    }

    // ---------------- interiors ----------------

    /// <summary>interiors.jsonl: instancias de interior (MLO) com transform de mundo.</summary>
    public List<InteriorInstance> ReadInteriors()
    {
        var list = new List<InteriorInstance>();
        foreach (var d in Lines(InteriorsPath))
        {
            var e = d.RootElement;
            int[] entityIndices = Array.Empty<int>();
            if (e.TryGetProperty("entities", out var en) && en.ValueKind == JsonValueKind.Array)
            {
                int count = en.GetArrayLength();
                if (count > 0)
                {
                    entityIndices = new int[count];
                    int k = 0;
                    foreach (var item in en.EnumerateArray())
                        entityIndices[k++] = item.ValueKind == JsonValueKind.Number ? item.GetInt32() : -1;
                }
            }
            var it = new InteriorInstance
            {
                Archetype = H(e, "archetype"),
                Name = S(e, "name"),
                InteriorFile = S(e, "interior_file"),
                Map = S(e, "map"),
                Instance = I(e, "instance"),
                Position = V3(e, "position"),
                RotationWorld = Q(e, "rotation_world"),
                EntityCount = entityIndices.Length,
                EntityIndices = entityIndices,
                EntitySetIndices = ReadEntitySetIndices(e),
                AuthoredEntitySets = ReadAuthoredEntitySets(e),
            };
            if (e.TryGetProperty("bbox", out var bb) && bb.ValueKind == JsonValueKind.Array && bb.GetArrayLength() == 2)
            {
                it.BoundsMin = V3(bb[0]);
                it.BoundsMax = V3(bb[1]);
            }
            list.Add(it);
        }
        return list;
    }

    private static string[] ReadAuthoredEntitySets(JsonElement e)
    {
        if (!e.TryGetProperty("authored_entity_sets", out var values) || values.ValueKind != JsonValueKind.Array)
            return null;
        var hashes = new string[values.GetArrayLength()];
        int index = 0;
        foreach (var value in values.EnumerateArray())
        {
            if (value.ValueKind != JsonValueKind.Number || !value.TryGetUInt32(out uint hash))
                return null;
            hashes[index++] = hash.ToString("x8", CultureInfo.InvariantCulture);
        }
        return hashes;
    }

    private static int[] ReadEntitySetIndices(JsonElement e)
    {
        if (!e.TryGetProperty("entity_set_entities", out var a) || a.ValueKind != JsonValueKind.Array)
            return Array.Empty<int>();
        var indices = new List<int>();
        foreach (var item in a.EnumerateArray())
            if (item.ValueKind == JsonValueKind.Number && item.TryGetInt32(out int i) && i >= 0)
                indices.Add(i);
        return indices.ToArray();
    }

    // ---------------- lod links ----------------

    /// <summary>archetype_lod.jsonl: distancia de LOD e esfera de cada arquetipo.</summary>
    public Dictionary<uint, ArchetypeLod> ReadArchetypeLods()
    {
        var map = new Dictionary<uint, ArchetypeLod>();
        foreach (var d in Lines(ArchetypeLodPath))
        {
            var e = d.RootElement;
            var a = new ArchetypeLod
            {
                Archetype = H(e, "archetype"),
                Name = S(e, "name"),
                ModelId = S(e, "model_id"),
                LodDist = F(e, "lod_dist"),
                HdTextureDist = F(e, "hd_texture_dist"),
                BsRadius = F(e, "bs_radius"),
                BsCentre = V3(e, "bs_centre"),
                Flags = H(e, "flags"),
            };
            map[a.Archetype] = a;
        }
        return map;
    }

    /// <summary>lod_parents.jsonl: pai de LOD de cada entidade (filho = arquivo + indice em entities[]).</summary>
    public IEnumerable<LodParent> ReadLodParents()
    {
        foreach (var d in Lines(LodParentsPath))
        {
            var e = d.RootElement;
            string child = S(e, "map");
            if (!e.TryGetProperty("parents", out var ps)) continue;
            foreach (var p in ps.EnumerateArray()) yield return ReadParent(p, child);
        }
    }

    static LodParent ReadParent(JsonElement p, string childMap) => new()
    {
        ChildMap = childMap,
        ChildIndex = I(p, "index", -1),
        Kind = S(p, "kind"),
        ParentMap = S(p, "map"),
        ParentIndex = I(p, "parent_index", -1),
        Batch = I(p, "batch", -1),
        Instance = I(p, "instance", -1),
        Name = S(p, "name"),
        ModelId = S(p, "model_id"),
        Confidence = S(p, "confidence"),
        Method = S(p, "method"),
        Distance = F(p, "distance"),
    };

    // ---------------- sector grid ----------------

    public SectorGrid ReadSectorGrid() => SectorGrid.Load(SectorGridPath);
}

/// <summary>
/// Grade de setores do mundo (PSO 9c834886 de levels.rpf, via sector_grid.json): celula = floor(mundo / CellM).
/// O tamanho da celula nao esta gravado no jogo; foi medido (60 m para a grade do mundo).
/// </summary>
public sealed class SectorGrid
{
    public float CellM;
    public int MinX, MinY, MaxX, MaxY;     // faixa de celulas
    public int CellCount;
    public int BundleCount;
    public string Entry;                   // "levels.rpf@24000"
    public string Kind;                    // "cells"
    public List<SectorCell> Cells = new();

    public (int X, int Y) CellOf(float worldX, float worldY) =>
        ((int)MathF.Floor(worldX / CellM), (int)MathF.Floor(worldY / CellM));

    public (float MinX, float MinY, float MaxX, float MaxY) WorldBox(int x, int y) =>
        (x * CellM, y * CellM, (x + 1) * CellM, (y + 1) * CellM);

    HashSet<(int, int)> _set;

    public bool Contains(int x, int y) => (_set ??= BuildSet()).Contains((x, y));

    HashSet<(int, int)> BuildSet()
    {
        var s = new HashSet<(int, int)>(Cells.Count);
        foreach (var c in Cells) s.Add((c.X, c.Y));
        return s;
    }

    public static SectorGrid Load(string path)
    {
        using var doc = JsonDocument.Parse(JsonTocProvider.ReadUtf8(path));
        var r = doc.RootElement;
        var g = new SectorGrid
        {
            CellM = MapDump.F(r, "cell_m"),
            CellCount = MapDump.I(r, "cells"),
            BundleCount = MapDump.I(r, "bundles"),
            Entry = MapDump.S(r, "entry"),
            Kind = MapDump.S(r, "kind"),
        };
        if (r.TryGetProperty("cell_range", out var cr))
        {
            g.MinX = MapDump.I(cr, "min_x"); g.MinY = MapDump.I(cr, "min_y");
            g.MaxX = MapDump.I(cr, "max_x"); g.MaxY = MapDump.I(cr, "max_y");
        }
        if (r.TryGetProperty("sectors", out var secs))
            foreach (var s in secs.EnumerateArray())
                g.Cells.Add(new SectorCell(MapDump.I(s, "x"), MapDump.I(s, "y"), (uint)(s.TryGetProperty("group", out var gv) ? gv.GetInt64() : 0), MapDump.I(s, "index")));
        return g;
    }
}
