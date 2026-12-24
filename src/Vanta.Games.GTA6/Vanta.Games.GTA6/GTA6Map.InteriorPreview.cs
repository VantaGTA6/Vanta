using System;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using System.Threading;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Map;

namespace Vanta.Games.GTA6;

public partial class GTA6Map : IInteriorPreviewSession
{
    private sealed record InteriorPreviewState(string[] SetHashes, int[] Indices);
    private ImmutableDictionary<int, InteriorPreviewState> _interiorPreviews =
        ImmutableDictionary<int, InteriorPreviewState>.Empty;

    public InteriorPreview[] FindInteriorPreviews(Vector3 position)
    {
        var interiors = _interiors;
        if (_dump == null || interiors == null)
            return [];

        var previews = Volatile.Read(ref _interiorPreviews);
        return interiors.Select((instance, id) => (instance, id, distance: Vector3.Distance(position, instance.Position)))
            .Where(x => x.distance <= InteriorStreamingDistance(x.instance) && x.instance.EntitySetIndices is { Length: > 0 })
            .OrderBy(x => x.distance)
            .Select(x =>
            {
                var file = _dump.ReadMapFileIfAvailable(x.instance.InteriorFile);
                var groups = InteriorEntityPreview.GetGroups(x.instance, file);
                var selected = previews.GetValueOrDefault(x.id)?.SetHashes.ToArray();
                string single = selected?.Length switch { 0 => string.Empty, 1 => selected[0], _ => null };
                return new InteriorPreview(x.id, InteriorName(x.instance), x.distance, single, groups)
                    { SelectedSets = selected, AuthoredSets = x.instance.AuthoredEntitySets?.ToArray(), Location = x.instance.InteriorFile };
            })
            .Where(x => x.EntitySets.Length != 0)
            .Take(12)
            .ToArray();
    }

    FileManager IInteriorPreviewSession.InteriorFileManager => FileManager;

    public void SetInteriorPreview(int id, string setHash) =>
        SetInteriorPreviewGroups(id, setHash == null ? null : setHash.Length == 0 ? [] : [setHash]);

    public void SetInteriorPreviewGroups(int id, string[] setHashes)
    {
        var interiors = _interiors;
        if (_dump == null || interiors == null || (uint)id >= (uint)interiors.Count)
            throw new ArgumentException("O interior selecionado não está disponível.");

        if (setHashes == null)
        {
            ImmutableInterlocked.TryRemove(ref _interiorPreviews, id, out _);
        }
        else
        {
            var instance = interiors[id];
            var file = setHashes.Length > 0
                ? _dump.ReadMapFileIfAvailable(instance.InteriorFile)
                    ?? throw new ArgumentException("Os dados do interior selecionado não estão disponíveis.")
                : null;
            var (hashes, indices) = InteriorEntityPreview.SelectGroups(instance, file, setHashes);
            var state = new InteriorPreviewState(hashes, indices);
            ImmutableInterlocked.AddOrUpdate(ref _interiorPreviews, id, state, (_, _) => state);
        }
        StreamUpdateRequest = true;
    }

    private static float InteriorStreamingDistance(InteriorInstance instance)
    {
        float diameter = Vector3.Distance(instance.BoundsMin, instance.BoundsMax);
        return 85f + (float.IsFinite(diameter) && diameter > 1f ? Math.Clamp(diameter * 0.5f, 10f, 250f) : 40f);
    }

    /// <summary>The name the map gives, the known name of its archetype, or the archetype hash.</summary>
    internal static string InteriorName(InteriorInstance instance) =>
        !string.IsNullOrEmpty(instance.Name) ? instance.Name
            : Vanta.Games.GTA6.Integration.Ped.Meta7a.LookupName(instance.Archetype) ?? $"Interior {instance.Archetype:x8}";

    private static Quaternion NormalizeInteriorRotation(Quaternion rotation)
    {
        float length = rotation.LengthSquared();
        return float.IsFinite(length) && length > 1e-6f ? Quaternion.Normalize(rotation) : Quaternion.Identity;
    }

    internal static MapEntity CreateInteriorWorldPlacement(MapEntity source, Vector3 worldPosition, Quaternion instanceRotation) =>
        new()
        {
            Name = source.Name,
            ModelId = source.ModelId,
            Position = worldPosition,
            RotationWorld = Quaternion.Normalize(instanceRotation * NormalizeInteriorRotation(source.RotationWorld)),
            ScaleXY = source.ScaleXY,
            ScaleZ = source.ScaleZ,
            TintPaletteRow = source.TintPaletteRow,
            Render = true,
        };

    private object[] InspectInteriorPlacements(string filter, Vector3 camera)
    {
        if (string.IsNullOrWhiteSpace(filter))
            return [];
        return _entityPool
            .Where(x => x.Key.StartsWith("mlo:", StringComparison.Ordinal)
                && (x.Key.Contains(filter, StringComparison.OrdinalIgnoreCase)
                    || x.Value.Name?.Contains(filter, StringComparison.OrdinalIgnoreCase) == true)
                && StreamEntities.CurrentSet.Contains(x.Value))
            .OrderBy(x => Vector3.DistanceSquared(camera, x.Value.Position))
            .Take(500)
            .Select(x => (object)new { Key = x.Key, x.Value.Name, Position = VantaDiagnostics.Coordinates(x.Value.Position) })
            .ToArray();
    }
}
