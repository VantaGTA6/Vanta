using System;
using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.Editor;

/// <summary>What is inside a rectangle of the screen or a sphere of the world. Pure math, no editor state.</summary>
public static class EditorArea
{
	/// <summary>The corners of a box after scaling, turning and moving it.</summary>
	public static Vector3[] Corners(BoundingBox box, Transform transform)
	{
		var corners = new Vector3[8];
		for (int i = 0; i < corners.Length; i++)
			corners[i] = transform.Position + Vector3.Transform(new Vector3((i & 1) == 0 ? box.Minimum.X : box.Maximum.X,
				(i & 2) == 0 ? box.Minimum.Y : box.Maximum.Y, (i & 4) == 0 ? box.Minimum.Z : box.Maximum.Z) * transform.Scale, transform.Orientation);
		return corners;
	}

	/// <summary>Two corners of a rectangle in pixels, as the lowest and highest point in the space of the projection (-1 to 1, up is positive).</summary>
	public static (Vector2 Min, Vector2 Max) ToView(Vector2 a, Vector2 b, float width, float height)
	{
		Vector2 min = Vector2.Min(a, b), max = Vector2.Max(a, b);
		return (new Vector2(min.X / width * 2f - 1f, 1f - max.Y / height * 2f), new Vector2(max.X / width * 2f - 1f, 1f - min.Y / height * 2f));
	}

	/// <summary>
	/// Whether all the points are in front of the camera and inside the rectangle. The whole object has to be in: the ground and the
	/// buildings behind what is being selected are always partly out.
	/// </summary>
	public static bool Contains(Vector2 min, Vector2 max, IEnumerable<Vector3> points, Vector3 camera, Matrix4x4 viewProjection)
	{
		foreach (var point in points)
		{
			var clip = Vector4.Transform(new Vector4(point - camera, 1f), viewProjection);
			if (!(clip.W > 1e-4f))
				return false;
			float x = clip.X / clip.W, y = clip.Y / clip.W;
			if (!(x >= min.X && x <= max.X && y >= min.Y && y <= max.Y))
				return false;
		}
		return true;
	}

	/// <summary>Whether all the points are within a distance of one of the centres.</summary>
	public static bool Within(IReadOnlyList<Vector3> points, IReadOnlyList<Vector3> centres, float radius)
	{
		foreach (var centre in centres)
		{
			bool inside = true;
			for (int i = 0; i < points.Count && inside; i++)
				inside = Vector3.DistanceSquared(points[i], centre) <= radius * radius;
			if (inside)
				return true;
		}
		return false;
	}
}
