using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Vanta.Core.Engine;

namespace Vanta.Games.GTA6.Integration.Map;

/// <summary>Explicit, non-persistent preview of optional interior groups.
/// Available and authored groups are independent of live mission state.</summary>
public static class InteriorEntityPreview
{
    private static bool MatchesInteriorFile(InteriorInstance instance, MapFile file) =>
        instance != null && file != null && !string.IsNullOrEmpty(instance.InteriorFile) &&
        string.Equals(file.Id, instance.InteriorFile, StringComparison.OrdinalIgnoreCase);

    public static bool IsJasonHouse(InteriorInstance instance, MapFile file) =>
        MatchesInteriorFile(instance, file) &&
        string.Equals(instance.Map, "levels.rpf@7164cf010", StringComparison.OrdinalIgnoreCase) &&
        string.Equals(instance.InteriorFile, "levels.rpf@14c545010", StringComparison.OrdinalIgnoreCase) &&
        instance.Archetype == 0x0c720b50u;

    private static IEnumerable<(int Index, MapEntity Entity)> OptionalEntities(InteriorInstance instance, MapFile file)
    {
        if (!MatchesInteriorFile(instance, file))
            yield break;
        foreach (int index in (instance.EntitySetIndices ?? []).Distinct())
        {
            if ((uint)index < (uint)file.Entities.Count && file.Entities[index] is { Render: true } entity
                && !string.IsNullOrEmpty(entity.ModelId) && !string.IsNullOrEmpty(entity.EntitySetHash))
                yield return (index, entity);
        }
    }

    public static InteriorEntitySet[] GetGroups(InteriorInstance instance, MapFile file) =>
        OptionalEntities(instance, file).GroupBy(x => x.Entity.EntitySetHash, StringComparer.OrdinalIgnoreCase)
            .OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
            .Select(g => new InteriorEntitySet(g.Key, g.Count(), g.First().Entity.Name ?? g.First().Entity.ModelId))
            .ToArray();

    public static int[] SelectGroup(InteriorInstance instance, MapFile file, string groupHash) =>
        OptionalEntities(instance, file).Where(x => string.Equals(x.Entity.EntitySetHash, groupHash, StringComparison.OrdinalIgnoreCase))
            .Select(x => x.Index).ToArray();

    internal static (string[] Hashes, int[] Indices) SelectGroups(InteriorInstance instance, MapFile file, string[] groupHashes)
    {
        if (groupHashes.Length == 0)
            return ([], []);
        var requested = new HashSet<string>(groupHashes, StringComparer.OrdinalIgnoreCase);
        if (requested.Contains(null) || requested.Contains(string.Empty))
            throw new ArgumentException("Selecione grupos opcionais válidos.");
        if (file != null && IsJasonHouse(instance, file) && requested.Contains("4f0fab8b")
            && (requested.Contains("06884c7b") || requested.Contains("d70191c4")))
            throw new ArgumentException("O terrário intacto e suas partes destruídas ocupam o mesmo espaço.");

        var selected = CollectGroups(instance, file, requested);
        if (!requested.SetEquals(selected.Hashes))
            throw new ArgumentException("Um dos grupos selecionados não pertence a este interior.");
        return selected;
    }

    internal static int[] SelectAuthoredGroups(InteriorInstance instance, MapFile file) =>
        instance?.AuthoredEntitySets is { Length: > 0 } groups
            ? CollectGroups(instance, file, new HashSet<string>(groups, StringComparer.OrdinalIgnoreCase)).Indices
            : [];

    private static (string[] Hashes, int[] Indices) CollectGroups(InteriorInstance instance, MapFile file, HashSet<string> requested)
    {
        var hashes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var indices = new List<int>();
        var placements = new Dictionary<(string ModelId, string Name, Vector3 Position, Quaternion Rotation,
            float ScaleXY, float ScaleZ, float Distance, uint TintRow), string>();
        foreach (var (index, entity) in OptionalEntities(instance, file))
        {
            if (!requested.Contains(entity.EntitySetHash))
                continue;
            hashes.Add(entity.EntitySetHash);
            if (requested.Count > 1)
            {
                var placement = (entity.ModelId, entity.Name, entity.Position, entity.RotationWorld, entity.ScaleXY,
                    entity.ScaleZ, GetStreamingLodDistance(entity), entity.TintPaletteRow);
                if (!placements.TryAdd(placement, entity.EntitySetHash) &&
                    !StringComparer.OrdinalIgnoreCase.Equals(placements[placement], entity.EntitySetHash))
                    continue;
            }
            indices.Add(index);
        }
        return (hashes.OrderBy(hash => hash, StringComparer.OrdinalIgnoreCase).ToArray(), indices.ToArray());
    }

    internal static float GetStreamingLodDistance(MapEntity entity) =>
        entity.Lod?.EffectiveLodDist > 0f ? MathF.Min(entity.Lod.EffectiveLodDist, 120f) : 80f;

    public static int[] Select(InteriorInstance instance, MapFile file, bool previewJasonTerrarium)
    {
        if (!MatchesInteriorFile(instance, file))
            return [];

        var indices = new List<int>();
        var seen = new HashSet<int>();
        void Add(int i, string expectedSet)
        {
            if ((uint)i >= (uint)file.Entities.Count) return;
            var e = file.Entities[i];
            if (e == null || !e.Render || string.IsNullOrEmpty(e.ModelId)) return;
            if (expectedSet == null ? !string.IsNullOrEmpty(e.EntitySetHash) :
                !string.Equals(expectedSet, e.EntitySetHash, StringComparison.OrdinalIgnoreCase)) return;
            if (seen.Add(i)) indices.Add(i);
        }
        foreach (int i in instance.EntityIndices ?? Array.Empty<int>()) Add(i, null);
        // Scope to the observed house placement, not every use of an archetype.
        // The destruction pieces share its position: never activate them alongside it.
        if (previewJasonTerrarium && IsJasonHouse(instance, file))
        {
            foreach (int i in instance.EntitySetIndices ?? Array.Empty<int>())
            {
                if ((uint)i >= (uint)file.Entities.Count) continue;
                var e = file.Entities[i];
                if (e?.Name == "prop_am_tank_reptile_01b" && e.ModelId == "levels.rpf@10107e5010")
                    Add(i, "4f0fab8b");
            }
        }
        return indices.ToArray();
    }
}
