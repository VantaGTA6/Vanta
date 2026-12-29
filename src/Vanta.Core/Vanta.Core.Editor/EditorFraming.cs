using System;
using System.Numerics;

namespace Vanta.Core.Editor;

/// <summary>Where the camera goes to show an object: a little above it, looking down, far enough to see all of it.</summary>
public static class EditorFraming
{
	/// <summary>How far the camera looks down, in radians.</summary>
	public const float DownAngle = 0.5f;

	public const float MinDistance = 2.5f, MaxDistance = 600f;

	/// <summary>Distance that fits a sphere in the vertical field of view, with some room around it.</summary>
	public static float Distance(float radius, float fieldOfView)
	{
		if (!float.IsFinite(radius) || radius < 0f)
			radius = 0f;
		float half = Math.Clamp(float.IsFinite(fieldOfView) ? fieldOfView : 1f, 0.1f, 2.8f) * 0.5f;
		return Math.Clamp(radius * 1.25f / MathF.Sin(half), MinDistance, MaxDistance);
	}

	/// <summary>The heading of a camera that looks along a direction, in the space of <see cref="Back"/>.</summary>
	public static float Heading(Vector3 forward) => MathF.Atan2(-forward.X, forward.Z);

	/// <summary>Direction from the object to the camera for a camera rotation, as <see cref="Engine.Camera"/> reads it.</summary>
	public static Vector3 Back(float heading, float down) =>
		new(MathF.Sin(heading) * MathF.Cos(down), MathF.Sin(down), -MathF.Cos(heading) * MathF.Cos(down));
}
