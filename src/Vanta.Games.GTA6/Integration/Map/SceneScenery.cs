using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6.Integration.Map;

/// <summary>
/// The part of the map seen from a few points, picked once: what the World Editor streams around its camera, for a
/// cutscene that stays in one place. Everything is in world space.
/// </summary>
public sealed class SceneScenery
{
    /// <summary>One model to place. <paramref name="Distance"/> is measured to the nearest point.</summary>
    public sealed record Part(string ModelId, string Name, Vector3 Position, Quaternion Rotation, Vector3 Scale, float Distance, uint TintRow)
    {
        /// <summary>How large it is seen at most: half its size over the half height of the picture there.</summary>
        public float Shown { get; internal set; }
    }

    /// <summary>Where a camera of the scene is at one moment; <paramref name="Tangent"/> is of half its vertical field of view.</summary>
    public readonly record struct View(Vector3 Position, Vector3 Forward, float Tangent);

    const float FarthestLod = 1500f, FarthestProp = 180f;
    /// <summary>Everything this near is kept, seen or not: one may look round with the mouse.</summary>
    const float AlwaysNear = 20f;
    /// <summary>From the middle of the picture to its corner, for a wide picture and some room around it.</summary>
    const float PictureCorner = 2.4f;
    /// <summary>Smallest object shown, as part of the picture's height.</summary>
    const float SmallestShown = 0.01f;
    /// <summary>Near objects at least this large in the picture come before the skyline.</summary>
    const float WellSeen = 0.04f;

    readonly MapDump _dump;
    readonly MapStreamer _streamer;
    readonly List<MapBatch> _batches;
    readonly List<InteriorInstance> _interiors;
    readonly Dictionary<string, (Vector3 Centre, float Radius)> _spheres = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The buildings one can enter.</summary>
    public IReadOnlyList<InteriorInstance> Buildings => _interiors;

    public SceneScenery(MapDump dump)
    {
        _dump = dump;
        _streamer = new MapStreamer(dump) { FarLodDistance = FarthestLod };
        List<MapBatch> batches = null;
        List<InteriorInstance> interiors = null;
        Dictionary<uint, ArchetypeLod> archetypes = null;
        Parallel.Invoke(() => batches = dump.ReadBatches(requireData: true).Where(b => b.Kind == "prop" && b.Count > 0 && !string.IsNullOrEmpty(b.ModelId)
            && !GTA6Map.IsBatchProxy(b.Name) && !_streamer.IsPreviewExcluded(b.Map)).ToList(),
            () => interiors = File.Exists(dump.InteriorsPath)
            ? dump.ReadInteriors().Where(i => i.EntityIndices is { Length: > 0 } && !string.IsNullOrEmpty(i.InteriorFile) && !_streamer.IsPreviewExcluded(i.Map)).ToList()
            : new(),
            () => archetypes = dump.ReadArchetypeLods());
        _batches = batches;
        _interiors = interiors;
        foreach (var a in archetypes.Values)
            if (!string.IsNullOrEmpty(a.ModelId) && a.BsRadius > 0f) _spheres.TryAdd(a.ModelId, (a.BsCentre, a.BsRadius));
    }

    /// <summary>
    /// The placements around <paramref name="points"/>, first what is near and well seen, then the largest in the picture; a distant model gives way to its details. With
    /// <paramref name="views"/>, what is not near stays only when one of them shows it.
    /// </summary>
    public List<Part> Around(IReadOnlyList<Vector3> points, IReadOnlyList<View> views = null)
    {
        if (points.Count == 0) return new();
        Vector3 min = points.Aggregate(Vector3.Min), max = points.Aggregate(Vector3.Max), centre = (min + max) * 0.5f;
        _streamer.RadiusCells = Math.Clamp((int)MathF.Ceiling((Vector3.Distance(min, max) * 0.5f + FarthestProp) / 60f), 3, 6);
        _streamer.Update(centre);
        float near(Vector3 p) => points.Min(x => Vector3.Distance(x, p));

        var parts = new List<Part>();
        AddWorld(parts, near);
        AddInteriors(parts, points, near);
        AddBatches(parts, min, max, near);
        foreach (var p in parts)
        {
            var (middle, radius) = _spheres.TryGetValue(p.ModelId, out var s) ? s : (Vector3.Zero, 5f);
            radius *= MathF.Max(p.Scale.X, p.Scale.Z);
            var at = p.Position + Vector3.Transform(middle * p.Scale, p.Rotation);
            if (views is { Count: > 0 }) foreach (var v in views) p.Shown = MathF.Max(p.Shown, Shows(v, at, radius));
            else p.Shown = radius / MathF.Max(near(at), 1f);
        }
        parts.RemoveAll(p => p.Shown < SmallestShown && p.Distance > AlwaysNear);
        return parts.Distinct().OrderByDescending(p => p.Distance <= AlwaysNear && p.Shown >= WellSeen).ThenByDescending(p => p.Shown).ToList();
    }

    /// <summary>How large a sphere is in the picture (1: from its middle to its top edge), 0 when out of it.</summary>
    internal static float Shows(in View view, Vector3 centre, float radius)
    {
        var to = centre - view.Position;
        float distance = to.Length();
        if (distance <= radius) return 10f;
        float angle = MathF.Acos(Math.Clamp(Vector3.Dot(to / distance, view.Forward), -1f, 1f));
        return angle > MathF.Atan(view.Tangent * PictureCorner) + MathF.Asin(radius / distance) ? 0f : MathF.Min(radius / (distance * view.Tangent), 10f);
    }

    static bool Usable(MapEntity e) => e is { Render: true } && !string.IsNullOrEmpty(e.ModelId) && Finite(e.Position)
        && (string.IsNullOrEmpty(e.Name) || !GTA6Map.IsInvisibleProxyModel(e.Name));

    static bool Finite(Vector3 p) => float.IsFinite(p.X) && float.IsFinite(p.Y) && float.IsFinite(p.Z);

    static Quaternion Turn(Quaternion q) => float.IsFinite(q.LengthSquared()) && q.LengthSquared() > 1e-6f ? Quaternion.Normalize(q) : Quaternion.Identity;

    static Part Place(MapEntity e, float distance)
    {
        float xy = e.ScaleXY > 1e-4f ? e.ScaleXY : 1f, z = e.ScaleZ > 1e-4f ? e.ScaleZ : 1f;
        return new Part(e.ModelId, string.IsNullOrEmpty(e.Name) ? e.ModelId : e.Name, e.Position, Turn(e.RotationWorld), new Vector3(xy, xy, z), distance, e.TintPaletteRow);
    }

    void AddWorld(List<Part> parts, Func<Vector3, float> near)
    {
        var tiers = Enumerable.Range(0, 6).Select(_ => new List<(string Map, int Index, MapEntity Entity)>()).ToArray();
        foreach (var file in _streamer.Files)
            for (int i = 0; i < file.Entities.Count; i++)
                if (Usable(file.Entities[i])) tiers[MapStreamer.GetLodTier(file.Entities[i].Lod?.Level)].Add((file.Id, i, file.Entities[i]));
        // details first: what is covered by them, at any level, is not drawn again
        var covered = new HashSet<(string, int)>();
        for (int tier = 0; tier < tiers.Length; tier++)
            foreach (var (map, index, e) in tiers[tier])
            {
                bool hidden = covered.Contains((map, index));
                float distance = near(e.Position), reach = e.Lod is { EffectiveLodDist: > 0f } lod ? lod.EffectiveLodDist : 250f;
                if (!hidden)
                {
                    if (distance > MapStreamer.GetRenderDistance(tier, reach, FarthestLod)) continue;
                    // a distant model whose details are a batch or are not linked to it
                    if (tier > 0 && e.Lod is { ChildLodDist: > 0f } && distance < e.Lod.ChildLodDist * 0.8f) hidden = true;
                    else parts.Add(Place(e, distance));
                }
                if (_streamer.GetLodParentKey(e) is { } parent) covered.Add((parent.MapId, parent.Index));
            }
    }

    void AddInteriors(List<Part> parts, IReadOnlyList<Vector3> points, Func<Vector3, float> near)
    {
        foreach (var interior in _interiors)
        {
            float size = Vector3.Distance(interior.BoundsMin, interior.BoundsMax);
            float reach = 40f + (float.IsFinite(size) && size > 1f ? Math.Clamp(size * 0.5f, 10f, 250f) : 40f);
            if (near(interior.Position) > reach || _dump.ReadInteriorFile(interior.InteriorFile) is not { } file) continue;
            var turn = Turn(interior.RotationWorld);
            foreach (int i in interior.EntityIndices.Where(i => (uint)i < (uint)file.Entities.Count && string.IsNullOrEmpty(file.Entities[i]?.EntitySetHash))
                .Concat(InteriorEntityPreview.SelectAuthoredGroups(interior, file)))
            {
                if ((uint)i >= (uint)file.Entities.Count || !Usable(file.Entities[i])) continue;
                var e = file.Entities[i];
                var position = interior.Position + Vector3.Transform(e.Position, turn);
                float distance = near(position);
                if (Finite(position) && distance <= InteriorEntityPreview.GetStreamingLodDistance(e) + 20f)
                    parts.Add(Place(GTA6Map.CreateInteriorWorldPlacement(e, position, turn), distance));
            }
        }
    }

    void AddBatches(List<Part> parts, Vector3 min, Vector3 max, Func<Vector3, float> near)
    {
        foreach (var b in _batches)
        {
            float reach = MathF.Min(b.LodDistance > 0f ? b.LodDistance : FarthestProp, FarthestProp);
            if (max.X < b.BoundsMin.X - reach || min.X > b.BoundsMax.X + reach || max.Y < b.BoundsMin.Y - reach || min.Y > b.BoundsMax.Y + reach) continue;
            PropInstance[] props;
            try { props = _dump.ReadProps(b); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { continue; }
            foreach (var p in props)
            {
                float distance = Finite(p.Position) ? near(p.Position) : float.MaxValue;
                if (distance > reach) continue;
                static float Size(float s) => float.IsFinite(s) && s is > 0.01f and < 10f ? s : 1f;
                parts.Add(new Part(b.ModelId, b.Name ?? b.ModelId, p.Position, Turn(p.Rotation), new Vector3(Size(p.Scale.X), Size(p.Scale.Y), Size(p.Scale.Z)), distance, 0));
            }
        }
    }
}
