using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Vanta.Games.GTA6.Integration.Toc;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6.Integration.Map;

/// <summary>
/// Streaming de entidades por celula do sectorgrid (60 m). Chamado por GTA6Map.StreamingUpdate com a posicao da camera:
/// carrega os arquivos de mapa do mundo que cruzam as celulas ao redor e descarta os que saem.
/// </summary>
public sealed class MapStreamer
{
    private readonly record struct LodFileRange(int MaxTier, float Lod, float Slod1);

    MapDump _dump;
    SectorGrid _grid;
    List<MapFileInfo> _world;
    List<(MapFileInfo Info, LodFileRange Range)> _farLodFiles;
    List<MapFileInfo> _globalSlodFiles;
    readonly Dictionary<string, MapFile> _loaded = new();
    readonly Dictionary<MapEntity, (string MapId, int Index)> _lodParentOverrides = new();
    readonly HashSet<string> _previewExcludedMaps = new(StringComparer.OrdinalIgnoreCase);
    int _loadedRadius = -1;
    float _loadedFarDist = -1f;

    /// <summary>Celulas alem da celula da camera para o anel proximo (HD + LOD; 0 = so a celula dela).</summary>
    public int RadiusCells { get; set; }

    /// <summary>Distancia (m) do anel distante de arquivos LOD/SLOD (0 = desativado, carrega apenas RadiusCells).</summary>
    public float FarLodDistance { get; set; }

    public (int X, int Y)? Cell { get; private set; }
    public IReadOnlyCollection<MapFile> Files => _loaded.Values;
    internal bool IsPreviewExcluded(string mapId) => _previewExcludedMaps.Contains(mapId);

    public MapStreamer(MapDump dump)
    {
        long started = System.Diagnostics.Stopwatch.GetTimestamp();
        try { Init(dump); }
        finally { VantaBench.RecordPhase("map.streamer_init", System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds); }
    }

    private void Init(MapDump dump)
    {
        _dump = dump;
        _grid = dump.ReadSectorGrid();
        _world = dump.ReadIndex().Where(i => i.Space is MapSpace.World or MapSpace.WorldInterior).ToList();

        // Classifica TODOS os arquivos LOD / SLOD1..4 de forma exata (sem depender de bbox de pivo ou contagem <= 80,
        // que excluia ~40-50% dos blocos de downtown e SLODs de 1-2 entidades), usando sidecar cache `far_lod_ranges.tsv`.
        var metaById = LoadOrBuildLodMetaCache(dump, _world);
        PreferIntactJasonHouse(dump, _world);

        var parentIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var fi in _world)
            if (!string.IsNullOrEmpty(fi.ParentId)) parentIds.Add(fi.ParentId);

        _farLodFiles = new List<(MapFileInfo, LodFileRange)>();
        _globalSlodFiles = new List<MapFileInfo>();
        foreach (var fi in _world)
        {
            if (metaById.TryGetValue(fi.Id, out var meta))
            {
                if (meta.MaxTier >= 3)
                    _globalSlodFiles.Add(fi);
                else if (meta.MaxTier >= 1)
                    _farLodFiles.Add((fi, meta));
                continue;
            }

            // Fallback se o cache/scan nao encontrou arquivo fisico (ex.: testes sinteticos)
            if (parentIds.Contains(fi.Id))
                _farLodFiles.Add((fi, new LodFileRange(1, 600f, 0f)));
        }
    }

    private void PreferIntactJasonHouse(MapDump dump, List<MapFileInfo> world)
    {
        // Each story state has its own HD, LOD and SLOD1 maps, including its props.
        // Keep the intact state in the static preview once both complete chains are identified.
        (string Id, uint NameHash)[] intact =
        [
            ("levels.rpf@716465010", 0xfbe97f1f),
            ("levels.rpf@716473010", 0x24da5007),
            ("levels.rpf@716477010", 0x1ddf7fac)
        ];
        (string Id, uint NameHash)[] burned =
        [
            ("levels.rpf@716479010", 0xc12312ff),
            ("levels.rpf@716486010", 0xfd307df3),
            ("levels.rpf@71648b010", 0x809ef4a8)
        ];

        bool HasChain((string Id, uint NameHash)[] chain)
        {
            for (int i = 0; i < chain.Length; i++)
            {
                var (id, hash) = chain[i];
                string parentId = i + 1 < chain.Length ? chain[i + 1].Id : null;
                uint parentHash = i + 1 < chain.Length ? chain[i + 1].NameHash : 0;
                var entry = world.Find(file => string.Equals(file.Id, id, StringComparison.OrdinalIgnoreCase));
                if (entry == null || entry.NameHash != hash || entry.ParentHash != parentHash ||
                    !string.Equals(entry.ParentId, parentId, StringComparison.OrdinalIgnoreCase) ||
                    !File.Exists(dump.PlacementPath(id)))
                    return false;
            }
            return true;
        }

        if (HasChain(intact) && HasChain(burned))
        {
            var burnedIds = new HashSet<string>(burned.Select(state => state.Id), StringComparer.OrdinalIgnoreCase);
            // The fire state's broken glass and floor debris are in a batch-only map,
            // identified by the 4c0acb96 and 65876a4d CMapData fields it shares with the burned HD map.
            burnedIds.Add("levels.rpf@716481010");
            if (!world.Any(file => burnedIds.Contains(file.ParentId) && !burnedIds.Contains(file.Id)))
            {
                _previewExcludedMaps.UnionWith(burnedIds);
                world.RemoveAll(file => burnedIds.Contains(file.Id));
            }
        }
    }

    private readonly record struct LodCacheEntry(long Length, long LastWriteTicks, LodFileRange Range);

    private static Dictionary<string, LodFileRange> LoadOrBuildLodMetaCache(MapDump dump, List<MapFileInfo> world)
    {
        var result = new Dictionary<string, LodFileRange>(StringComparer.OrdinalIgnoreCase);
        string indexPath = dump.IndexPath;
        if (string.IsNullOrEmpty(indexPath) || !File.Exists(indexPath))
            return result;

        var idxInfo = new FileInfo(indexPath);
        string expectedHeader = string.Create(CultureInfo.InvariantCulture, $"#v3\t{idxInfo.Length}\t{idxInfo.LastWriteTimeUtc.Ticks}");
        string cachePath = Path.Combine(Path.GetDirectoryName(indexPath) ?? "", "far_lod_ranges.tsv");
        var cached = new Dictionary<string, LodCacheEntry>(StringComparer.OrdinalIgnoreCase);
        bool matchingHeader = false;

        if (File.Exists(cachePath))
        {
            try
            {
                using var sr = new StreamReader(cachePath, Encoding.UTF8);
                matchingHeader = sr.ReadLine() == expectedHeader;
                if (matchingHeader)
                {
                    string line;
                    while ((line = sr.ReadLine()) != null)
                    {
                        var fields = line.Split('\t');
                        if (fields.Length == 6 && !string.IsNullOrEmpty(fields[0])
                            && long.TryParse(fields[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out long length) && length >= 0
                            && long.TryParse(fields[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out long ticks) && ticks >= 0
                            && int.TryParse(fields[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int tier) && tier is >= 0 and <= 5
                            && float.TryParse(fields[4], NumberStyles.Float, CultureInfo.InvariantCulture, out float lod) && float.IsFinite(lod) && lod >= 0f
                            && float.TryParse(fields[5], NumberStyles.Float, CultureInfo.InvariantCulture, out float slod1) && float.IsFinite(slod1) && slod1 >= 0f)
                            cached[fields[0]] = new LodCacheEntry(length, ticks, new LodFileRange(tier, lod, slod1));
                    }
                }
            }
            catch { cached.Clear(); matchingHeader = false; }
        }

        // Validate the individual placements as well as the index. The index does not change
        // when a placement is repaired or edited in place; unchanged files need only a stat.
        var bag = new ConcurrentBag<(string Id, LodCacheEntry Entry)>();
        Parallel.ForEach(world, fi =>
        {
            if (fi.Entities <= 0 || string.IsNullOrEmpty(fi.Id))
                return;
            try
            {
                string path = dump.PlacementPath(fi.Id);
                var info = new FileInfo(path);
                if (!info.Exists)
                    return;

                long length = info.Length;
                long ticks = info.LastWriteTimeUtc.Ticks;
                if (cached.TryGetValue(fi.Id, out var cachedEntry)
                    && cachedEntry.Length == length && cachedEntry.LastWriteTicks == ticks)
                {
                    bag.Add((fi.Id, cachedEntry));
                    return;
                }

                byte[] utf8 = JsonTocProvider.ReadUtf8(path);
                var range = ScanFileLodMeta(utf8);
                info.Refresh();
                if (!info.Exists || info.Length != length || info.LastWriteTimeUtc.Ticks != ticks)
                    return;

                // Persist HD as well: an absent row must represent an unknown or failed scan,
                // not a valid HD-only placement that would erroneously use the parent fallback.
                if (float.IsFinite(range.Lod) && float.IsFinite(range.Slod1))
                    bag.Add((fi.Id, new LodCacheEntry(length, ticks, range)));
            }
            catch { }
        });

        bool unchanged = matchingHeader && cached.Count == bag.Count;
        var lines = new List<string>(bag.Count + 1) { expectedHeader };
        foreach (var item in bag.OrderBy(i => i.Id, StringComparer.OrdinalIgnoreCase))
        {
            result[item.Id] = item.Entry.Range;
            if (!cached.TryGetValue(item.Id, out var previous) || previous != item.Entry)
                unchanged = false;
            lines.Add(string.Create(CultureInfo.InvariantCulture,
                $"{item.Id}\t{item.Entry.Length}\t{item.Entry.LastWriteTicks}\t{item.Entry.Range.MaxTier}\t{item.Entry.Range.Lod:R}\t{item.Entry.Range.Slod1:R}"));
        }

        if (unchanged)
            return result;

        string temporaryPath = cachePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllLines(temporaryPath, lines, Encoding.UTF8);
            File.Move(temporaryPath, cachePath, overwrite: true);
        }
        catch { }
        finally
        {
            try { File.Delete(temporaryPath); }
            catch { }
        }

        return result;
    }

    private static LodFileRange ScanFileLodMeta(byte[] utf8)
    {
        float maxLod = 0f, maxSlod1 = 0f;
        var reader = new Utf8JsonReader(utf8);
        while (reader.Read())
        {
            // Read the placement's own LOD record. Nested records can describe unrelated parents.
            if (reader.TokenType != JsonTokenType.PropertyName || reader.CurrentDepth != 3 || !reader.ValueTextEquals("lod"u8)
                || !reader.Read() || reader.TokenType != JsonTokenType.StartObject)
                continue;

            int tier = 0;
            float effectiveDistance = 0f;
            while (reader.Read() && reader.CurrentDepth > 3)
            {
                if (reader.TokenType != JsonTokenType.PropertyName || reader.CurrentDepth != 4)
                    continue;
                if (reader.ValueTextEquals("level"u8))
                {
                    if (reader.Read() && reader.TokenType == JsonTokenType.String)
                        tier = GetLodTier(reader.GetString());
                }
                else if (reader.ValueTextEquals("effective_lod_dist"u8))
                {
                    if (reader.Read() && reader.TokenType == JsonTokenType.Number)
                        reader.TryGetSingle(out effectiveDistance);
                }
            }

            if (tier >= 3)
                return new LodFileRange(tier, 0f, 0f);
            float baseDistance = effectiveDistance > 0f ? effectiveDistance : 250f;
            if (tier == 1)
                maxLod = MathF.Max(maxLod, baseDistance);
            if (tier == 2)
                maxSlod1 = MathF.Max(maxSlod1, baseDistance);
        }
        return new LodFileRange(maxSlod1 > 0f ? 2 : maxLod > 0f ? 1 : 0, maxLod, maxSlod1);
    }

    internal static int GetLodTier(string level)
    {
        if (string.IsNullOrEmpty(level)) return 0;
        if (level.Equals("LOD", StringComparison.OrdinalIgnoreCase)) return 1;
        if (level.Equals("SLOD1", StringComparison.OrdinalIgnoreCase)) return 2;
        if (level.Equals("SLOD2", StringComparison.OrdinalIgnoreCase)) return 3;
        if (level.Equals("SLOD3", StringComparison.OrdinalIgnoreCase)) return 4;
        if (level.Equals("SLOD4", StringComparison.OrdinalIgnoreCase)) return 5;
        if (level.Contains("SLOD", StringComparison.OrdinalIgnoreCase)) return 2;
        if (level.Contains("LOD", StringComparison.OrdinalIgnoreCase)) return 1;
        return 0;
    }

    internal static float GetRenderDistance(int tier, float baseDistance, float maxDrawDistance) => tier switch
    {
        0 => MathF.Min(baseDistance, maxDrawDistance),
        1 => MathF.Min(baseDistance * 1.35f, MathF.Max(maxDrawDistance, 2500f)),
        2 => MathF.Min(baseDistance * 1.20f, MathF.Max(maxDrawDistance, 2500f)),
        3 => Math.Clamp(baseDistance, 1800f, 4500f),
        4 => Math.Clamp(baseDistance, 4500f, 10000f),
        _ => Math.Clamp(baseDistance, 10000f, 22000f),
    };

    internal static int GetLoadPriority(int tier, float distance, float baseDistance, bool terrain = false)
    {
        // The sea is cut out where there is land, so until a ground tile arrives the sky shows through the hole.
        // The few coarse tiles go in the first group (after what is closer) and cover it at once.
        if (terrain && tier >= 4)
            return 0;
        if (tier == 0 && distance <= 175f && baseDistance >= 80f)
            return 0;
        if (tier <= 1 && distance <= 85f)
            return 1;
        if (tier > 0 || baseDistance >= 250f || (distance < 220f && baseDistance >= 80f))
            return 2;
        return 3;
    }

    /// <summary>Atualiza o conjunto carregado para <paramref name="position"/>. Devolve true se o conjunto mudou.</summary>
    public bool Update(Vector3 position)
    {
        var cell = _grid.CellOf(position.X, position.Y);
        int radiusCells = RadiusCells;
        float farLodDistance = FarLodDistance;
        if (Cell == cell && _loadedRadius == radiusCells && _loadedFarDist == farLodDistance)
            return false;

        var (a0, b0, _, _) = _grid.WorldBox(cell.X - radiusCells, cell.Y - radiusCells);
        var (_, _, a1, b1) = _grid.WorldBox(cell.X + radiusCells, cell.Y + radiusCells);
        var want = new List<MapFileInfo>();
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var fi in _world)
        {
            if (fi.Intersects(a0, b0, a1, b1) && ids.Add(fi.Id))
                want.Add(fi);
        }

        if (farLodDistance > 0f)
        {
            // The chosen files are cached until the camera leaves the cell. Cover that whole cell.
            var (minX, minY, maxX, maxY) = _grid.WorldBox(cell.X, cell.Y);
            float maxFar = MathF.Max(farLodDistance, 2500f);
            foreach (var (fi, range) in _farLodFiles)
            {
                float rawRadius = MathF.Min(maxFar, MathF.Max(400f, MathF.Max(range.Lod, range.Slod1))) + 180f;
                float renderRadius = MathF.Max(GetRenderDistance(1, range.Lod, farLodDistance),
                    GetRenderDistance(2, range.Slod1, farLodDistance));
                float queryR = MathF.Max(rawRadius, renderRadius);
                float dx = MathF.Max(0f, MathF.Max(fi.BoundsMin.X - maxX, minX - fi.BoundsMax.X));
                float dy = MathF.Max(0f, MathF.Max(fi.BoundsMin.Y - maxY, minY - fi.BoundsMax.Y));
                if (dx * dx + dy * dy <= queryR * queryR && ids.Add(fi.Id))
                    want.Add(fi);
            }

            // Always keep SLOD2/SLOD3/SLOD4 skyline files loaded so distant horizon never clips into a square
            foreach (var fi in _globalSlodFiles)
            {
                if (ids.Add(fi.Id))
                    want.Add(fi);
            }
        }

        // Stage all new I/O before changing the last successfully loaded cell or its files.
        // If a placement is missing, locked or malformed, the caller receives the error,
        // and a subsequent update of the same target cell can safely retry.
        var additions = new List<(string Id, MapFile File)>();
        long readStart = VantaBench.Stamp();
        foreach (var fi in want)
            if (!_loaded.ContainsKey(fi.Id))
                additions.Add((fi.Id, _dump.ReadMapFile(fi.Id)));
        VantaBench.AddTime("map.cell_files_read", readStart);
        VantaBench.Count("map.files_read", additions.Count);

        foreach (var id in _loaded.Keys.Where(k => !ids.Contains(k)).ToList())
            _loaded.Remove(id);
        foreach (var (id, file) in additions)
            _loaded.Add(id, file);
        RebuildLodParentOverrides();
        Cell = cell;
        _loadedRadius = radiusCells;
        _loadedFarDist = farLodDistance;
        return true;
    }

    public (string MapId, int Index)? GetLodParentKey(MapEntity entity)
    {
        var parent = entity.Lod?.Parent;
        // The dump crosses the intact and damaged Pegassi chains at the SLOD levels.
        // These links use the corresponding intact parent at each distance.
        if (string.Equals(parent?.ParentMap, "levels.rpf@20b51f010", StringComparison.OrdinalIgnoreCase))
        {
            int intactIndex = entity.Name switch
            {
                "bk_04_building_02d_slod" => 2,
                "bk_04_building_02d_slod2" => 1,
                "bk_04_building_02d_slod3" => 0,
                _ => -1
            };
            if (intactIndex >= 0)
                return ("levels.rpf@20b535010", intactIndex);
        }

        if (_lodParentOverrides.TryGetValue(entity, out var resolved))
            return resolved;

        return parent != null && !string.IsNullOrEmpty(parent.ParentMap) && parent.ParentIndex >= 0
            ? (parent.ParentMap, parent.ParentIndex)
            : null;
    }

    /// <summary>What the simplified model of a placement stands for.</summary>
    internal static DistantModel GetDistantModel(EntityLod lod) => GetLodTier(lod?.Level) switch
    {
        0 => DistantModel.None,
        1 => lod.NumChildren <= 1 ? DistantModel.OneObject : DistantModel.ManyObjects,
        _ => lod.NumChildren == 1 ? DistantModel.OneObject : DistantModel.ManyObjects,
    };

    /// <summary>
    /// The detailed placement a simplified one stands for, or null when there is none or more than one. Its file is read
    /// from disk when the camera is too far for it to be loaded.
    /// </summary>
    public (MapFile File, int Index)? FindDetail(MapFile file, int index)
    {
        // Practically every detailed placement shares the pivot of its simplified one.
        const float reach = 5f;
        for (int level = 0; level < 6; level++)
        {
            var pivot = file.Entities[index].Position;
            (MapFile File, int Index)? child = null;
            foreach (var info in _world)
            {
                if (pivot.X < info.BoundsMin.X - reach || pivot.Y < info.BoundsMin.Y - reach
                    || pivot.X > info.BoundsMax.X + reach || pivot.Y > info.BoundsMax.Y + reach
                    || IsPreviewExcluded(info.Id))
                    continue;
                var candidates = _loaded.TryGetValue(info.Id, out var loaded) ? loaded : _dump.ReadMapFileIfAvailable(info.Id);
                for (int i = 0; i < (candidates?.Entities.Count ?? 0); i++)
                {
                    var entity = candidates.Entities[i];
                    if (entity is not { Render: true } || string.IsNullOrEmpty(entity.ModelId)
                        || GetLodParentKey(entity) is not { } parent || parent.Index != index
                        || !string.Equals(parent.MapId, file.Id, StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (child.HasValue)
                        return null;
                    child = (candidates, i);
                }
            }
            if (child is not { } found || GetLodTier(found.File.Entities[found.Index].Lod?.Level) == 0)
                return child;
            (file, index) = found;
        }
        return null;
    }

    private void RebuildLodParentOverrides()
    {
        // The placement dump sometimes resolves a valid parent index in the wrong map.
        // A unique nearby, same-name LOD with one child gives us a direct replacement.
        var candidates = new Dictionary<string, List<(MapFile File, int Index)>>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in Files)
        {
            for (int index = 0; index < file.Entities.Count; index++)
            {
                var entity = file.Entities[index];
                if (entity == null || !entity.Render || string.IsNullOrEmpty(entity.ModelId)
                    || entity.Lod is not { Level: "LOD", NumChildren: 1 }
                    || entity.Name?.EndsWith("_lod", StringComparison.OrdinalIgnoreCase) != true)
                    continue;

                if (!candidates.TryGetValue(entity.Name, out var placements))
                    candidates.Add(entity.Name, placements = new());
                placements.Add((file, index));
            }
        }

        _lodParentOverrides.Clear();
        foreach (var file in Files)
        {
            foreach (var entity in file.Entities)
            {
                if (entity == null || !entity.Render || string.IsNullOrEmpty(entity.ModelId)
                    || string.IsNullOrEmpty(entity.Name) || entity.Lod?.Level != "HD")
                    continue;

                var current = entity.Lod.Parent;
                string lodName = entity.Name + "_lod";
                if (current is { Confidence: "high" } or { Distance: <= 32f }
                    || string.Equals(current?.Name, lodName, StringComparison.OrdinalIgnoreCase)
                    || !candidates.TryGetValue(lodName, out var placements))
                    continue;

                (string MapId, int Index)? match = null;
                foreach (var (parentFile, parentIndex) in placements)
                {
                    var offset = parentFile.Entities[parentIndex].Position - entity.Position;
                    if (!(offset.LengthSquared() <= 32f * 32f))
                        continue;
                    if (match.HasValue)
                    {
                        match = null;
                        break;
                    }
                    match = (parentFile.Id, parentIndex);
                }
                if (match.HasValue)
                    _lodParentOverrides.Add(entity, match.Value);
            }
        }
    }

    /// <summary>Entidades carregadas cuja posicao cai dentro da celula atual (a celula da camera, sem o anel de RadiusCells).</summary>
    public IEnumerable<MapEntity> EntitiesInCell() =>
        Cell is not { } c ? Enumerable.Empty<MapEntity>()
            : _loaded.Values.SelectMany(f => f.Entities).Where(e => _grid.CellOf(e.Position.X, e.Position.Y) == c);

    /// <summary>"levels.rpf@1ecb29010" ou "levels.rpf@204cf3010#bk_04_highrise_lod" -> offset do recurso.</summary>
    public static long ModelOffset(string modelId)
    {
        int at = modelId?.IndexOf('@') ?? -1;
        if (at < 0)
            throw new FormatException($"ModelId invalido: '{modelId}'");
        int hash = modelId.IndexOf('#', at + 1);
        ReadOnlySpan<char> hex = hash > at ? modelId.AsSpan(at + 1, hash - at - 1) : modelId.AsSpan(at + 1);
        if (!long.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var off))
            throw new FormatException($"ModelId invalido: '{modelId}'");
        return off;
    }

    /// <summary>Decodifica o drawable de uma entidade pelo ModelId (suporta membros #member de dicionarios .#dd).</summary>
    public static Gta6DecodedDrawable LoadDrawable(Rpf9File levels, MapEntity e)
    {
        var (d1, d2) = levels.LoadResourceSegments(ModelOffset(e.ModelId));
        int hash = e.ModelId?.IndexOf('#') ?? -1;
        string member = hash >= 0 && hash + 1 < e.ModelId.Length ? e.ModelId.Substring(hash + 1) : null;
        return Gta6DrawableDecoder.DecodeDrawable(d1, d2, e.Name, member);
    }
}
