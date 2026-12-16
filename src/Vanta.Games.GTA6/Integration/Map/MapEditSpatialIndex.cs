using System;
using System.Collections.Generic;
using System.Numerics;

namespace Vanta.Games.GTA6.Integration.Map;

internal sealed class MapEditSpatialIndex
{
    private const double CellSize = 128;
    private readonly Dictionary<(int X, int Y), List<MapEditPlacement>> _cells = new();

    internal void Rebuild(IEnumerable<MapEditPlacement> placements)
    {
        _cells.Clear();
        foreach (var placement in placements)
        {
            if (placement.Deleted)
                continue;
            var key = (CellOf(placement.Position.X), CellOf(placement.Position.Y));
            if (!_cells.TryGetValue(key, out var cell))
                _cells.Add(key, cell = new());
            cell.Add(placement);
        }
    }

    // Include whole cells touching the XY search box. The caller retains the exact 3D test.
    internal IEnumerable<MapEditPlacement> Candidates(Vector3 camera, float drawDistance)
    {
        double radius = MathF.BitIncrement(drawDistance);
        int left = CellOf(camera.X - radius), right = CellOf(camera.X + radius);
        int bottom = CellOf(camera.Y - radius), top = CellOf(camera.Y + radius);
        double area = ((double)right - left + 1) * ((double)top - bottom + 1);
        if (area > _cells.Count)
        {
            foreach (var (key, cell) in _cells)
                if (key.X >= left && key.X <= right && key.Y >= bottom && key.Y <= top)
                    foreach (var placement in cell)
                        yield return placement;
            yield break;
        }
        for (long y = bottom; y <= top; y++)
            for (long x = left; x <= right; x++)
                if (_cells.TryGetValue(((int)x, (int)y), out var cell))
                    foreach (var placement in cell)
                        yield return placement;
    }

    private static int CellOf(double coordinate) =>
        (int)Math.Clamp(Math.Floor(coordinate / CellSize), int.MinValue, int.MaxValue);
}
