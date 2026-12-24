using System;
using System.Collections.Generic;
using System.Numerics;
using System.Windows.Forms;
using Vanta.Core.Engine;

namespace Vanta.Forms.Explorer;

/// <summary>A whole cutscene in the preview: every actor on one timeline, seen through the game's cameras or freely.</summary>
public partial class PreviewForm
{
	private const float GameAspect = 16f / 9f;
	private ToolStripButton sceneCamera;
	private CutsceneTimeline sceneTimeline;
	private volatile bool useSceneCamera = true;

	private ToolStripButton CreateSceneCameraButton()
	{
		sceneCamera = new ToolStripButton("Game camera") { Name = "PreviewSceneCamera", Visible = false, CheckOnClick = true, Checked = true,
			ToolTipText = "See the scene through its own cameras (off: turn round the first actor with the mouse)" };
		sceneCamera.CheckedChanged += (_, _) => useSceneCamera = sceneCamera.Checked;
		return sceneCamera;
	}

	/// <summary>Editor thread: leave the scene's camera.</summary>
	private void EndScene()
	{
		sceneTimeline = null;
		Scene.Camera.Override = null;
	}

	/// <summary>Play every actor of a scene together. <paramref name="failed"/> gets the actors that could not be posed.</summary>
	public void PlayScene(string name, CutsceneTimeline timeline, IReadOnlyList<CutscenePlayer> actors, FileManager manager, Action<string> failed)
	{
		ArgumentNullException.ThrowIfNull(timeline);
		if (actors == null || actors.Count == 0) throw new ArgumentException("The scene has no actor to show.");
		ClearLocalWardrobe();
		localPedPack = null;
		ClearPreviewClipSet();
		currentPreviewFactory = null;
		animationClips = new[] { new PreviewClipInfo(name, timeline.Duration, null) };
		activeClipDuration = timeline.Duration;
		animationTime.Text = $"0.00 / {activeClipDuration:0.00} s";
		FileManager = manager;
		PiecePack = actors[0].Pack;
		FileEntry = null;
		long generation = ++previewGeneration;
		SetAnimationControls(false);
		Editor.Invoke(() =>
		{
			if (generation != previewGeneration) return;
			loadedDictionary = null;
			isolatedMember = null;
			previewAnimator = null;
			boneOverlay = null;
			Editor.Select(default, add: false, addUndoStage: false);
			Level.Clear();
			Level.Name = name;
			var scene = new SceneAnimator(timeline.Duration) { Speed = playbackSpeed, Loop = playbackLoop };
			Entity lead = null;
			foreach (var actor in actors)
			{
				var entity = new Entity(actor.Piece) { Scale = new Vector3(actor.Piece.MetersPerUnit * actor.Scale) };
				Animator animator = null;
				if (actor.CreateAnimator != null)
					try { animator = actor.CreateAnimator(entity); }
					catch (ArgumentException ex) { failed?.Invoke($"{actor.Name}: {ex.Message}"); }
				scene.Add(entity, animator, actor.Placement, actor.Scale);
				lead ??= entity;
				// the level updates the scene once, through its first actor
				if (ReferenceEquals(lead, entity)) entity.Animator = scene;
				else entity.Animator = animator;
				entity.UpdateBounds();
				Level.Add(entity);
			}
			previewAnimator = scene;
			sceneTimeline = timeline;
			void Follow(float elapsed) => Scene.Camera.FollowEntity.Position = lead.Position + new Vector3(0f, 0f, 1f);
			scene.Posed = Follow;
			scene.Update(0f);
			scene.Playing = true;
			Scene.Camera.TargetDistance = Scene.Camera.CurrentDistance = 5f;
			Scene.Camera.Override = timeline.Shots.Count == 0 ? null : () => ScenePose(scene, timeline);
			Scene.Player.FirstPersonMode = false;
			Editor.EnableSelectionEntityOutline = false;
			Editor.EnableEntityDefaultGizmo = false;
			Editor.SetSelectionMode("Entity");
			Editor.ClearUndoHistory();
			HierarchyUI?.SetTabsVisibility(entity: true, piece: true, lod: false);
			HierarchyUI?.EntityPage?.Refresh();
			BeginInvoke(() => { if (!IsDisposed && generation == previewGeneration) SetAnimationControls(true); });
		});
	}

	private CutsceneCameraPose? ScenePose(SceneAnimator scene, CutsceneTimeline timeline)
	{
		if (!useSceneCamera) return null;
		float time = (float)scene.CurrentTime;
		var pose = timeline.ShotAt(time).At(time);
		// The game frames for a wide screen; in a narrower view keep the width it shows.
		float aspect = Scene.Camera.AspectRatio;
		return aspect >= GameAspect ? pose
			: pose with { FieldOfView = 2f * MathF.Atan(MathF.Tan(pose.FieldOfView * 0.5f) * GameAspect / Math.Max(aspect, 0.1f)) };
	}
}
