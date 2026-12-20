using System;
using System.Numerics;

namespace Vanta.Core.Editor;

/// <summary>Grid and angle snapping used by the gizmo and the placement tool. Pure math, no editor state.</summary>
public static class EditorSnapping
{
	/// <summary>Smallest accepted grid step (metres) and largest, to keep a bad setting from freezing a drag.</summary>
	public const float MinGridStep = 0.01f;
	public const float MaxGridStep = 1000f;

	/// <summary>Rounds a value to the nearest multiple of step. step &lt;= 0 or non-finite disables snapping.</summary>
	public static float Snap(float value, float step)
	{
		if (!(step > 0f) || !float.IsFinite(step) || !float.IsFinite(value))
			return value;
		step = Math.Clamp(step, MinGridStep, MaxGridStep);
		// Round half away from zero so +x and -x snap symmetrically.
		return MathF.Round(value / step, MidpointRounding.AwayFromZero) * step;
	}

	/// <summary>Snaps an absolute world position to the grid on the axes the mask selects (x, y, z).</summary>
	public static Vector3 SnapPosition(Vector3 position, float step, bool x = true, bool y = true, bool z = true) =>
		new(x ? Snap(position.X, step) : position.X,
			y ? Snap(position.Y, step) : position.Y,
			z ? Snap(position.Z, step) : position.Z);

	/// <summary>Snaps an angle in radians to the nearest multiple of stepDegrees. stepDegrees &lt;= 0 disables snapping.</summary>
	public static float SnapAngle(float radians, float stepDegrees)
	{
		if (!(stepDegrees > 0f) || !float.IsFinite(stepDegrees) || !float.IsFinite(radians))
			return radians;
		float step = Math.Clamp(stepDegrees, 0.01f, 360f) * (MathF.PI / 180f);
		return MathF.Round(radians / step, MidpointRounding.AwayFromZero) * step;
	}

	/// <summary>Heading (rotation about +Z, RAGE Z-up) of a quaternion, in radians.</summary>
	public static float Yaw(Quaternion rotation)
	{
		var forward = Vector3.Transform(Vector3.UnitY, rotation);
		return MathF.Atan2(-forward.X, forward.Y);
	}

	/// <summary>A rotation about +Z by the given heading in radians.</summary>
	public static Quaternion FromYaw(float radians) => Quaternion.CreateFromAxisAngle(Vector3.UnitZ, radians);

	/// <summary>
	/// Snaps a gizmo move: in world space the resulting absolute position is snapped on the dragged axes;
	/// in object space the local displacement is snapped instead, so the object moves in whole steps along its own axes.
	/// </summary>
	public static Vector3 SnapMove(Vector3 start, Vector3 localDelta, Quaternion orientation, bool objectSpace, float step,
		bool x, bool y, bool z)
	{
		if (!(step > 0f))
			return start + (objectSpace ? Vector3.Transform(localDelta, orientation) : localDelta);
		if (objectSpace)
		{
			var snapped = new Vector3(x ? Snap(localDelta.X, step) : localDelta.X,
				y ? Snap(localDelta.Y, step) : localDelta.Y, z ? Snap(localDelta.Z, step) : localDelta.Z);
			return start + Vector3.Transform(snapped, orientation);
		}
		return SnapPosition(start + localDelta, step, x, y, z);
	}
}
