using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Vanta.Core.Editor;
using Vanta.Core.Numerics;

namespace Vanta.Core.Engine;

/// <summary>Optional map session: more of the selected objects, in a row or one by one, and back to how the base map has them.</summary>
public interface IMapArrangeSession
{
	/// <summary>What is selected, or null when it cannot be edited (editor thread, as all of these).</summary>
	MapSelectionShape DescribeSelection(EditorScene editor);

	/// <summary>Starts ghost placement of the first selected object, turned and scaled like it.</summary>
	bool PlaceMore(EditorScene editor);

	/// <summary>Creates the copies as one undo step and selects them. Returns how many objects were created.</summary>
	int Repeat(EditorScene editor, MapRepeat repeat);

	/// <summary>Puts the selected objects of the base map back where the game has them. Returns how many had changes.</summary>
	int RevertSelection(EditorScene editor);

	/// <summary>
	/// Adds to the selection what is near it: every object of the same models, or every object that fits whole in that distance.
	/// Only what the map shows in detail now. Returns how many objects are selected.
	/// </summary>
	int SelectNear(EditorScene editor, float radius, bool sameModel);
}

/// <summary>
/// Size is measured along the axes of the first object, over the whole selection. SideAxis is the one nearest to the right of
/// the screen, SideBack whether it points to the left.
/// </summary>
public sealed record MapSelectionShape(string Name, int Count, Vector3 Size, Quaternion Axes, int SideAxis, bool SideBack);

/// <summary>Axis is 0, 1 or 2 (X, Y, Z of the first object); a negative step goes the other way; every copy turns a bit more.</summary>
public sealed record MapRepeat(int Copies, int Axis, float Step, float TurnDegrees);

/// <summary>Where copies of objects go. Pure math, no editor state.</summary>
public static class MapArrange
{
	public const int MaxCopies = 200;
	public const int MaxObjects = 2000;

	/// <summary>How far a set of turned and scaled boxes reaches along each axis of <paramref name="axes"/>.</summary>
	public static Vector3 Size(IEnumerable<(BoundingBox Box, Transform Transform)> objects, Quaternion axes)
	{
		var min = new Vector3(float.MaxValue);
		var max = new Vector3(float.MinValue);
		var inverse = Quaternion.Inverse(axes);
		foreach (var (box, transform) in objects)
			foreach (var corner in EditorArea.Corners(box, transform))
			{
				var point = Vector3.Transform(corner, inverse);
				min = Vector3.Min(min, point);
				max = Vector3.Max(max, point);
			}
		return min.X <= max.X ? max - min : Vector3.Zero;
	}

	/// <summary>The axis of the object nearest to the right of the screen, and whether it points to the left. Never one that goes up or down.</summary>
	public static (int Axis, bool Back) Side(Quaternion axes, Vector3 viewRight)
	{
		(int Axis, bool Back) best = (0, false);
		float score = float.MinValue;
		for (int axis = 0; axis < 3; axis++)
		{
			var side = Vector3.Transform(Axis(axis), axes);
			float dot = Vector3.Dot(side, viewRight);
			if (MathF.Abs(side.Z) > 0.72f || MathF.Abs(dot) <= score)
				continue;
			best = (axis, dot < 0f);
			score = MathF.Abs(dot);
		}
		return best;
	}

	/// <summary>From the original to a copy next to it: as far as the object is long there, so that the two touch and do not overlap.</summary>
	public static Vector3 Beside(MapSelectionShape shape) =>
		Vector3.Transform(Axis(shape.SideAxis), shape.Axes) * MathF.Max(shape.Size[shape.SideAxis], 0.1f) * (shape.SideBack ? -1f : 1f);

	private static Vector3 Axis(int axis) => axis switch { 0 => Vector3.UnitX, 1 => Vector3.UnitY, _ => Vector3.UnitZ };

	/// <summary>The copies of one object of the selection. They turn about <paramref name="pivot"/> moved along with each copy.</summary>
	public static IEnumerable<Transform> Row(Transform original, Vector3 pivot, Quaternion axes, MapRepeat repeat)
	{
		var direction = Vector3.Transform(Axis(repeat.Axis), axes);
		for (int i = 1; i <= Math.Clamp(repeat.Copies, 0, MaxCopies); i++)
		{
			var turn = EditorSnapping.FromYaw(i * repeat.TurnDegrees * (MathF.PI / 180f));
			yield return new Transform(pivot + direction * (repeat.Step * i) + Vector3.Transform(original.Position - pivot, turn),
				Quaternion.Normalize(turn * original.Orientation), original.Scale);
		}
	}
}
