using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Vanta.Core.Engine;

/// <summary>Where a cutscene camera is, in the scene's space: it looks along +Y with +Z up; vertical field of view in radians.</summary>
public readonly record struct CutsceneCameraPose(Vector3 Position, Quaternion Rotation, float FieldOfView);

/// <summary>One camera cut of a scene, with its poses at a fixed rate.</summary>
public sealed record CutsceneShot(string Camera, float Start, float Duration, float Rate, IReadOnlyList<CutsceneCameraPose> Poses)
{
	/// <summary>Pose at scene time <paramref name="time"/>.</summary>
	public CutsceneCameraPose At(float time)
	{
		float f = Math.Clamp((time - Start) * Rate, 0f, Poses.Count - 1);
		int i = (int)f;
		if (i + 1 >= Poses.Count) return Poses[^1];
		CutsceneCameraPose a = Poses[i], b = Poses[i + 1];
		f -= i;
		return new CutsceneCameraPose(Vector3.Lerp(a.Position, b.Position, f), Quaternion.Slerp(a.Rotation, b.Rotation, f),
			a.FieldOfView + (b.FieldOfView - a.FieldOfView) * f);
	}
}

/// <summary>A whole scene's timeline: its length and its camera cuts in order (none when their order is not known).</summary>
public sealed record CutsceneTimeline(float Duration, IReadOnlyList<CutsceneShot> Shots, string Note)
{
	public CutsceneShot ShotAt(float time) => Shots.LastOrDefault(s => s.Start <= time + 1e-4f) ?? Shots.FirstOrDefault();
}

/// <summary>Place of an actor in the scene at a time.</summary>
public delegate (Vector3 Position, Quaternion Rotation) CutscenePlacement(float time);

/// <summary>
/// An actor ready to play: its model, its clip (null: it only moves as a whole) and its place in the scene.
/// A person's clip, its path included, is stored for the shared skeleton: <paramref name="Scale"/> brings both to the character's size.
/// </summary>
public sealed record CutscenePlayer(string Name, PiecePack Pack, Piece Piece, Func<Entity, Animator> CreateAnimator, CutscenePlacement Placement, float Scale = 1f);

/// <summary>Plays several actors on one clock.</summary>
public sealed class SceneAnimator : Animator, IAnimationPlaybackControl
{
	private readonly List<(Entity Entity, Animator Animator, CutscenePlacement Placement, float Scale)> actors = new();
	private double last = double.NaN;

	public SceneAnimator(float duration) { Duration = duration; Playing = false; }

	public float Duration { get; }
	public float Speed { get; set; } = 1f;
	public bool Loop { get; set; } = true;

	public void Add(Entity entity, Animator animator, CutscenePlacement placement, float scale = 1f)
	{
		if (animator != null) animator.Playing = false;
		actors.Add((entity, animator, placement, scale));
	}

	public override void Update(float elapsed)
	{
		ElapsedTime = elapsed;
		if (Playing && Duration > 0f && float.IsFinite(elapsed))
		{
			double t = CurrentTime + Math.Max(0f, elapsed) * Speed;
			if (Loop) { t %= Duration; if (t < 0) t += Duration; }
			else if (t >= Duration || t < 0) { t = Math.Clamp(t, 0, Duration); Playing = false; }
			CurrentTime = t;
		}
		if (last == CurrentTime) return;
		last = CurrentTime;
		foreach (var (entity, animator, placement, scale) in actors)
		{
			if (animator != null) { animator.CurrentTime = CurrentTime; animator.Update(0f); }
			if (placement != null)
			{
				var (position, rotation) = placement((float)CurrentTime);
				entity.Position = position * scale;
				entity.Orientation = rotation;
			}
			entity.UpdateBounds();
		}
		Posed?.Invoke(elapsed);
	}
}
