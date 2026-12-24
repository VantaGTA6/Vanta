using System;
using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.Editor;

/// <summary>Where an object rests when it is dropped on what is below it.</summary>
public static class EditorGround
{
	/// <summary>Distance from the centre of the box to its lowest point against <paramref name="up"/>.</summary>
	public static float HalfHeight(BoundingBox box, Vector3 up) =>
		Vector3.Dot((box.Maximum - box.Minimum) * 0.5f, Vector3.Abs(up));

	/// <summary>
	/// The rays that look for the ground, straight down from a height above the bottom of the object, so that a sunken object
	/// comes up again. One at the centre and four half way to the sides: an object at an edge stays on it. The highest hit counts.
	/// </summary>
	public static Ray[] DownRays(BoundingBox box, Vector3 up, float height)
	{
		Vector3 top = (box.Minimum + box.Maximum) * 0.5f + up * (height - HalfHeight(box, up));
		Vector3 a = Vector3.Normalize(Vector3.Cross(up, MathF.Abs(up.X) < 0.9f ? Vector3.UnitX : Vector3.UnitY));
		Vector3 b = Vector3.Cross(up, a);
		a *= HalfHeight(box, a) * 0.5f;
		b *= HalfHeight(box, b) * 0.5f;
		Vector3[] starts = [top, top + a, top - a, top + b, top - b];
		return Array.ConvertAll(starts, start => new Ray { Position = start, Direction = -up });
	}

	/// <summary>
	/// Heights to look from, in order: just above the bottom (a tall object can go through the floor above), then the top
	/// (an object buried deeper than that).
	/// </summary>
	public static float[] StartHeights(BoundingBox box, Vector3 up)
	{
		float full = 2f * HalfHeight(box, up);
		return full > SinkDepth ? [SinkDepth, full] : [full];
	}

	/// <summary>How deep an object may be in the ground, in metres, and still come up instead of falling to the next surface.</summary>
	public const float SinkDepth = 1f;
}
