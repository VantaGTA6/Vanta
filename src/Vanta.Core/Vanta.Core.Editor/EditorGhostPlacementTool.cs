using System;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;

namespace Vanta.Core.Editor;

/// <summary>
/// Ghost placement: a preview entity follows the surface under the cursor until it is placed.
/// Left click places a copy and keeps the ghost (to place more), Q/E rotate it, Shift bypasses snapping,
/// right click or choosing another tool ends the placement.
/// </summary>
public sealed class EditorGhostPlacementTool : EditorRayTool
{
	/// <summary>Fallback distance along the cursor ray when nothing is under the cursor.</summary>
	public const float FallbackDistance = 12f;

	private Entity _ghost;
	private Func<Transform, bool> _place;
	private Quaternion _rotation = Quaternion.Identity;
	private Vector3 _scale = Vector3.One;
	private float _yaw;
	private float _rotateHold;
	private bool _rotating;

	/// <summary>The click that places an object also selects it: with handles, moving the mouse before letting go would drag it away.</summary>
	public override bool UsesGizmo => false;

	/// <summary>Placements made since the tool was equipped.</summary>
	public int PlacedCount { get; private set; }

	/// <summary>Current ghost transform, or null when no ghost is active.</summary>
	public Transform? GhostTransform { get; private set; }

	public EditorGhostPlacementTool(EditorScene editor)
		: base(editor, "GhostPlace", "Place", "Place an object where the cursor points")
	{
		InputHints = new (string, string)[3]
		{
			("Fire", "Place"),
			("Fire2", "Finish"),
			("ToolSnapBypass", "Hold to bypass snapping"),
		};
	}

	/// <summary>Starts placing. ghost is an entity that is only rendered as a preview; place creates the real object. The rotation is where Q and E start from.</summary>
	public void Begin(Entity ghost, Func<Transform, bool> place, Quaternion? rotation = null, Vector3? scale = null)
	{
		_ghost = ghost ?? throw new ArgumentNullException(nameof(ghost));
		// Otherwise the cursor would find the ghost itself, and it would come closer at every frame.
		_ghost.DisableMouseSelect = true;
		_place = place ?? throw new ArgumentNullException(nameof(place));
		_rotation = rotation ?? Quaternion.Identity;
		_scale = scale ?? Vector3.One;
		_yaw = 0f;
		PlacedCount = 0;
		GhostTransform = null;
		if (Editor.CurrentPlayer is { } player && player.CurrentTool != this)
			player.EquipTool(this);
	}

	public override void Unequip()
	{
		base.Unequip();
		_ghost = null;
		_place = null;
		GhostTransform = null;
	}

	public override void EditorUpdate(InputManager input, float elapsed)
	{
		if (_ghost == null || _place == null)
			return;
		UpdateHoveredItem(input, allowSelectNext: false);
		// The ghost never becomes a selection target.
		HoveredItem = default;

		bool bypass = input.IsButtonPressed("ToolSnapBypass");
		float angleStep = Editor.Gizmo.SnapAngleDegrees;
		float rotate = (input.IsButtonPressed("ToolRotateRight") ? 1f : 0f) - (input.IsButtonPressed("ToolRotateLeft") ? 1f : 0f);
		if (rotate == 0f)
		{
			_rotating = false;
		}
		else if (angleStep > 0f && !bypass)
		{
			// Whole steps: one on press, then one every 0.15 s after a short delay while held.
			_rotateHold -= elapsed;
			if (!_rotating || _rotateHold <= 0f)
			{
				_yaw += rotate * angleStep * (MathF.PI / 180f);
				_rotateHold = _rotating ? 0.15f : 0.4f;
				_rotating = true;
			}
		}
		else
		{
			_yaw += rotate * elapsed * MathF.PI * 0.5f;
		}

		bool hit = RayIntersection.CurrentHitEntity != null;
		float distance = hit ? RayIntersection.CurrentHitDist : float.MaxValue;
		if (Editor.CurrentPlayer?.Level?.Water?.SurfaceDistance(RayIntersection.Ray) is { } water && water < distance)
		{
			hit = true;
			distance = water;
		}
		var transform = ComputeGhostTransform(RayIntersection.Ray, hit, distance, bypass ? 0f : Editor.Gizmo.SnapMoveStep, bypass ? 0f : angleStep, _yaw);
		if (transform is not { } value)
		{
			GhostTransform = null;
			return;
		}
		value = new Transform(value.Position, value.Orientation * _rotation, _scale);
		GhostTransform = value;
		_ghost.SetTransform(value.Position, value.Orientation, value.Scale);
		Editor.RenderPreviewEntity(_ghost);

		if (input.GetState("Fire").ButtonJustPressed && !input.MouseControlDisabled)
		{
			if (_place(value))
				PlacedCount++;
		}
		else if (input.GetState("Fire2").ButtonJustReleased)
		{
			// On release: the select tool takes a release as a click, and would drop the object just placed.
			Editor.CurrentPlayer?.EquipTool(Editor.SelectTool);
		}
	}

	/// <summary>
	/// Where the ghost sits for a cursor ray: on the hit surface, or <see cref="FallbackDistance"/> along the ray.
	/// X/Y snap to the grid; Z stays on the surface. The heading snaps to the angle step.
	/// </summary>
	public static Transform? ComputeGhostTransform(Ray ray, bool hit, float hitDistance, float gridStep, float angleStepDegrees, float yaw)
	{
		if (!float.IsFinite(ray.Position.LengthSquared()) || !(ray.Direction.LengthSquared() > 0f))
			return null;
		float distance = hit && float.IsFinite(hitDistance) && hitDistance >= 0f ? hitDistance : FallbackDistance;
		var position = ray.Position + Vector3.Normalize(ray.Direction) * distance;
		position = EditorSnapping.SnapPosition(position, gridStep, x: true, y: true, z: false);
		var rotation = EditorSnapping.FromYaw(EditorSnapping.SnapAngle(yaw, angleStepDegrees));
		return new Transform(position, rotation, Vector3.One);
	}
}
