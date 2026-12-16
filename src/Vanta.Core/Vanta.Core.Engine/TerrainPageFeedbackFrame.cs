using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Vanta.Core.Engine;

public readonly record struct TerrainPageFeedbackSample(int X,int Y,int PixelCount,int FinestMip);

/// <summary>Pose and viewport at capture time, not at delayed readback time.</summary>
public readonly record struct TerrainPageFeedbackCamera(Vector3 Position,Matrix4x4 View,Matrix4x4 Projection,int Width,int Height)
{
    public static TerrainPageFeedbackCamera Capture(Camera camera)
    {
        ArgumentNullException.ThrowIfNull(camera);
        return new(camera.Position,camera.ViewMatrix,camera.ProjMatrix,camera.Width,camera.Height);
    }
}

/// <summary>Immutable demand observed by one authored GPU capture.</summary>
public sealed class TerrainPageFeedbackFrame
{
    public long FrameId { get; }
    public int Columns { get; }
    public int Rows { get; }
    public int PageSize { get; }
    public IReadOnlyList<TerrainPageFeedbackSample> Pages { get; }

    internal TerrainPageFeedbackFrame(long frameId,int columns,int rows,int pageSize,
        IEnumerable<TerrainPageFeedbackSample> pages)
    {
        FrameId=frameId;Columns=columns;Rows=rows;PageSize=pageSize;
        Pages=Array.AsReadOnly(pages.ToArray());
    }
}
