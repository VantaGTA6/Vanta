using System;
using System.Collections.Generic;
using System.Linq;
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
	private ToolStripButton sceneScenery;
	private readonly List<Entity> sceneryEntities = new();
	private bool showScenery = true;
	private IReadOnlyList<IndoorSpace> sceneRooms;

	private ToolStripButton CreateSceneCameraButton()
	{
		sceneCamera = new ToolStripButton("Game camera") { Name = "PreviewSceneCamera", Visible = false, CheckOnClick = true, Checked = true,
			ToolTipText = "See the scene through its own cameras (off: turn round the first actor with the mouse)" };
		sceneCamera.CheckedChanged += (_, _) => useSceneCamera = sceneCamera.Checked;
		return sceneCamera;
	}

	private ToolStripButton CreateSceneryButton()
	{
		sceneScenery = new ToolStripButton("Scenery") { Name = "PreviewScenery", Visible = false, CheckOnClick = true, Checked = true,
			ToolTipText = "Show the part of the map where the scene happens" };
		sceneScenery.CheckedChanged += (_, _) =>
		{
			bool show = sceneScenery.Checked;
			Editor.Invoke(() =>
			{
				showScenery = show;
				foreach (var e in sceneryEntities) e.Enabled = show;
				Scene.Rooms = show ? sceneRooms : null;
			});
		};
		return sceneScenery;
	}

	private ToolStripButton sceneSubtitles;
	private Label subtitle;
	private IReadOnlyList<CutsceneSubtitle> subtitles = Array.Empty<CutsceneSubtitle>();

	private ToolStripButton CreateSubtitlesButton()
	{
		sceneSubtitles = new ToolStripButton("Subtitles") { Name = "PreviewSubtitles", Visible = false, CheckOnClick = true, Checked = true,
			ToolTipText = "Show what the characters say" };
		sceneSubtitles.CheckedChanged += (_, _) => ShowSubtitles();
		return sceneSubtitles;
	}

	/// <summary>The lines of the scene that is playing, under the picture. UI thread.</summary>
	public void SetSubtitles(long scene, IReadOnlyList<CutsceneSubtitle> lines)
	{
		if (IsDisposed || scene != previewGeneration) return;
		subtitles = lines;
		sceneSubtitles.Visible = lines.Count > 0;
		ShowSubtitles();
		FitTimeline();
	}

	private void ShowSubtitles()
	{
		bool show = subtitles.Count > 0 && sceneSubtitles.Checked;
		if (subtitle == null)
		{
			if (!show) return;
			subtitle = new Label { Name = "PreviewSubtitle", Dock = DockStyle.Bottom, Height = 52, TextAlign = System.Drawing.ContentAlignment.MiddleCenter,
				BackColor = System.Drawing.Color.Black, ForeColor = System.Drawing.Color.White, Font = new System.Drawing.Font(Font.FontFamily, 11f), UseMnemonic = false, AutoEllipsis = true };
			Controls.Add(subtitle);
			// docked from the back: the playback controls stay at the very bottom, the line above them
			subtitle.SendToBack();
			embeddedPlayback?.SendToBack();
		}
		subtitle.Visible = show;
		if (previewAnimator is { } a) ShowSubtitle((float)System.Threading.Volatile.Read(ref a.CurrentTime));
	}

	private void ShowSubtitle(float time)
	{
		if (subtitle is not { Visible: true }) return;
		string text = SubtitleAt(subtitles, time, Vanta.Forms.Themes.Lang.Current == Vanta.Forms.Themes.Lang.Portuguese);
		if (subtitle.Text != text) subtitle.Text = text;
	}

	/// <summary>What is on screen at <paramref name="time"/>: the line said, or both when two overlap.</summary>
	public static string SubtitleAt(IEnumerable<CutsceneSubtitle> lines, float time, bool portuguese) =>
		string.Join("\n", lines.Where(l => l.Start <= time && time < l.End).TakeLast(2).Select(l => SubtitleText(l, portuguese)));

	public static string SubtitleText(CutsceneSubtitle line, bool portuguese)
	{
		string text = (portuguese ? line.Portuguese ?? line.English : line.English ?? line.Portuguese) ?? "";
		return string.IsNullOrEmpty(line.Speaker) ? text : $"{SpeechText.Name(line.Speaker)}: {text}";
	}

	private ToolStripButton sceneSound;
	private SyncedSound sound;
	private volatile bool shown;

	private ToolStripButton CreateSoundButton()
	{
		sceneSound = new ToolStripButton("Sound") { Name = "PreviewSound", Visible = false, CheckOnClick = true, Checked = true,
			ToolTipText = "Play the voices, effects and music of the scene" };
		sceneSound.CheckedChanged += (_, _) => { if (sound != null) sound.Muted = !sceneSound.Checked; };
		// a control is not told when the section it is in goes away, so the clock of the playback looks
		animationClock.Tick += (_, _) => shown = Visible;
		return sceneSound;
	}

	/// <summary>The sound of the scene that is playing; null for none. UI thread.</summary>
	public void SetSound(long scene, AudioSamples samples)
	{
		if (IsDisposed || scene != previewGeneration) return;
		sound?.Dispose();
		sound = null;
		shown = Visible;
		if (samples is { Frames: > 0 })
			sound = new SyncedSound(samples, () => scene == previewGeneration && shown && previewAnimator is SceneAnimator a
				? new(System.Threading.Volatile.Read(ref a.CurrentTime), a.Playing, a.Speed) : default) { Muted = !sceneSound.Checked };
		sceneSound.Visible = sound != null;
		FitTimeline();
	}

	private void EndSound()
	{
		sound?.Dispose();
		sound = null;
	}

	/// <summary>The timeline takes the room the other playback controls leave, so that none of them goes to the overflow menu.</summary>
	private void FitTimeline()
	{
		if (embeddedPlayback == null) return;
		int others = embeddedPlayback.Items.Cast<ToolStripItem>().Where(i => i.Available && i != animationTimelineHost).Sum(i => i.GetPreferredSize(System.Drawing.Size.Empty).Width + i.Margin.Horizontal);
		int width = Math.Clamp(embeddedPlayback.DisplayRectangle.Width - others - animationTimelineHost.Margin.Horizontal - 12, 60, 600);
		if (animationTimelineHost.Width != width) animationTimelineHost.Width = width;
	}

	/// <summary>Which scene is playing: scenery that arrives for an earlier one is left out.</summary>
	public long SceneToken => previewGeneration;

	/// <summary>Adds map objects around the scene that is playing. Safe on any thread.</summary>
	public void AddScenery(long scene, IReadOnlyList<Entity> entities)
	{
		// few at a time: each new model is prepared for drawing when it first shows
		foreach (var group in entities.Chunk(32))
			Editor.Invoke(() =>
			{
				if (IsDisposed || scene != previewGeneration || sceneTimeline == null) return;
				foreach (var e in group)
				{
					e.Enabled = showScenery;
					Level.Add(e);
					sceneryEntities.Add(e);
				}
			});
	}

	/// <summary>The rooms the scene goes through: inside them the sky gives no light. Safe on any thread.</summary>
	public void SetRooms(long scene, IReadOnlyList<IndoorSpace> rooms) => Editor.Invoke(() =>
	{
		if (IsDisposed || scene != previewGeneration || sceneTimeline == null) return;
		sceneRooms = rooms;
		Scene.Rooms = showScenery ? rooms : null;
	});

	/// <summary>Editor thread: leave the scene's camera.</summary>
	private void EndScene()
	{
		Scene.Rooms = sceneRooms = null;
		sceneryEntities.Clear();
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
		SetSubtitles(generation, Array.Empty<CutsceneSubtitle>());
		SetSound(generation, null);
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
			sceneryEntities.Clear();
			Scene.Rooms = sceneRooms = null;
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
			scene.ShowsFace = place =>
			{
				var camera = Scene.Camera;
				// the viewer's own camera is the one of the last frame; a scene's cut counts at once
				var pose = (timeline.Shots.Count == 0 ? null : ScenePose(scene, timeline))
					?? new CutsceneCameraPose(camera.Position, CutsceneCameraPose.Looking(camera.ViewDirection), camera.CurrentFieldOfView);
				return pose.ShowsFace(place, camera.AspectRatio);
			};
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
