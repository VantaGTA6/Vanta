using Vanta.Forms.Themes;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Numerics;
using System.Windows.Forms;
using Vanta.Core.Editor;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;

namespace Vanta.Forms.Explorer;

public partial class PreviewForm : SceneForm
{
	public ExploreForm ExploreForm;

	public bool PreviewMode;

	protected override bool UsePreviewCommandScope => true;

	public Scene Scene;

	public Level Level;

	public HierarchyUI HierarchyUI;

	public GameArchiveFileInfo FileEntry;

	public FileManager FileManager;

	public PiecePack PiecePack;

	private IContainer components;
	private ToolStripComboBox dictionaryPicker;
	private bool syncingDictionaryPicker;
	private PiecePack loadedDictionary;
	private Entity isolatedMember;
	private bool applyingDictionarySelection;
	private long previewGeneration;
	private ToolStripButton animationPlay, animationPause, animationRestart, animationAssociate;
	private Animator previewAnimator;
	private PiecePack localPedPack;
	private PiecePack barePedPack;
	private LocalPedClothingVariant[] clothingVariants = Array.Empty<LocalPedClothingVariant>();
	private ToolStripComboBox clothingPicker;
	private bool syncingClothing;
	private Func<Entity, Animator> currentPreviewFactory;
	private ToolStripButton clothToggle;
	private bool localClothEnabled;
	private ToolStripButton animationOpenSet;
	private ToolStripComboBox animationClipPicker;
	private ToolStripControlHost animationTimelineHost;
	private ToolStripLabel animationTime;
	private TrackBar animationTimeline;
	private System.Windows.Forms.Timer animationClock;
	private PreviewClipInfo[] animationClips = Array.Empty<PreviewClipInfo>();
	private bool syncingClips;
	private float activeClipDuration;
	private ToolStripComboBox animationSpeed;
	private ToolStripButton animationLoop, animationBones;
	private float playbackSpeed = 1f;
	private bool playbackLoop = true, showBones;
	private Entity boneOverlay;
	private static readonly float[] SpeedSteps = { 0.1f, 0.25f, 0.5f, 1f, 1.5f, 2f, 4f };

	private void InitializeAnimationControls()
	{
		var strip = MainToolbar.GetToolStrip();
		clothingPicker = new ToolStripComboBox("LocalPedSleeveSlot") {
			DropDownStyle = ComboBoxStyle.DropDownList, AutoSize = false, Width = 130,
			Visible = false, ToolTipText = "Right sleeve slot (one variant or none)"
		};
		clothingPicker.SelectedIndexChanged += (_, _) => {
			if (!syncingClothing && clothingPicker.SelectedIndex >= 0) SelectLocalClothing(clothingPicker.SelectedIndex);
		};
		strip.Items.Add(clothingPicker);
		clothToggle=new ToolStripButton("Cloth OFF"){Name="LocalPedClothToggle",Visible=false,
			ToolTipText="Toggle the local authored cloth simulation"};
		clothToggle.Click+=(_,_)=>{
			localClothEnabled=!localClothEnabled;
			clothToggle.Text=localClothEnabled?"Cloth ON":"Cloth OFF";
			QueueAnimationCommand(a=>{if(a is ILocalClothAnimator cloth)cloth.SetLocalClothEnabled(localClothEnabled);});
		};
		strip.Items.Add(clothToggle);
		animationAssociate = new ToolStripButton("Associate clip...") { Name = "PreviewAnimationAssociate", Visible = false, ToolTipText = "Choose an owned or licensed local .vanta-clip.json" };
		animationAssociate.Click += (_, _) => ChoosePreviewClip();
		animationPlay = new ToolStripButton("Play") { Name = "PreviewAnimationPlay", Visible = false };
		animationPause = new ToolStripButton("Pause") { Name = "PreviewAnimationPause", Visible = false };
		animationRestart = new ToolStripButton("Restart") { Name = "PreviewAnimationRestart", Visible = false };
		animationPlay.Click += (_, _) => QueueAnimationCommand(a => a.Playing = true);
		animationPause.Click += (_, _) => QueueAnimationCommand(a => a.Playing = false);
		animationRestart.Click += (_, _) => QueueAnimationCommand(a => { a.Playing = false; a.CurrentTime = 0; a.Update(0); });
		animationOpenSet = new ToolStripButton("Animation Viewer...") { Name = "PreviewAnimationOpenSet", Visible = false,
			ToolTipText = "Open a set of owned or licensed local clips" };
		animationOpenSet.Click += (_, _) => ChoosePreviewClipSet();
		animationClipPicker = new ToolStripComboBox("PreviewAnimationClipPicker") { DropDownStyle = ComboBoxStyle.DropDownList,
			AutoSize = false, Width = 200, Visible = false };
		animationClipPicker.SelectedIndexChanged += (_, _) => { if (!syncingClips && animationClipPicker.SelectedIndex >= 0) SelectPreviewClip(animationClipPicker.SelectedIndex); };
		animationTimeline = new TrackBar { Name = "PreviewAnimationTimeline", Minimum = 0, Maximum = 1000,
			TickStyle = TickStyle.None, AutoSize = false, Width = 240, Height = 23, SmallChange = 10, LargeChange = 100 };
		animationTimeline.Scroll += (_, _) => SeekPreviewTimeline();
		animationTimelineHost = new ToolStripControlHost(animationTimeline) { Name = "PreviewAnimationTimelineHost",
			AutoSize = false, Width = 245, Height = 25, Visible = false };
		animationTime = new ToolStripLabel { Name = "PreviewAnimationTime", Visible = false };
		animationClock = new System.Windows.Forms.Timer { Interval = 100 };
		animationClock.Tick += (_, _) => RefreshPreviewTimeline();
		animationSpeed = new ToolStripComboBox("PreviewAnimationSpeed") { DropDownStyle = ComboBoxStyle.DropDownList,
			AutoSize = false, Width = 60, Visible = false, ToolTipText = "Playback speed" };
		animationSpeed.Items.AddRange(SpeedSteps.Select(x => (object)$"{x:0.##}x").ToArray());
		animationSpeed.SelectedIndex = Array.IndexOf(SpeedSteps, 1f);
		animationSpeed.SelectedIndexChanged += (_, _) =>
		{
			if (animationSpeed.SelectedIndex < 0) return;
			playbackSpeed = SpeedSteps[animationSpeed.SelectedIndex];
			QueueAnimationCommand(a => { if (a is IAnimationPlaybackControl c) c.Speed = playbackSpeed; });
		};
		animationLoop = new ToolStripButton("Loop") { Name = "PreviewAnimationLoop", Visible = false, CheckOnClick = true, Checked = true,
			ToolTipText = "Repeat the clip (off: stop at the end)" };
		animationLoop.CheckedChanged += (_, _) =>
		{
			playbackLoop = animationLoop.Checked;
			QueueAnimationCommand(a => { if (a is IAnimationPlaybackControl c) c.Loop = playbackLoop; });
		};
		animationBones = new ToolStripButton("Bones") { Name = "PreviewAnimationBones", Visible = false, CheckOnClick = true,
			ToolTipText = "Show the skeleton's bones, posed by the clip" };
		animationBones.CheckedChanged += (_, _) => { showBones = animationBones.Checked; long g = previewGeneration; Editor.Invoke(() => { if (g == previewGeneration) SyncBoneOverlay(); }); };
		InitializePropAnimation(strip);
		strip.Items.AddRange(new ToolStripItem[] { animationAssociate, animationOpenSet, animationClipPicker,
			animationPlay, animationPause, animationRestart, animationTimelineHost, animationTime,
			animationSpeed, animationLoop, animationBones, CreateSceneCameraButton(), CreateSceneryButton(), CreateSubtitlesButton(), CreateSoundButton() });
	}

	/// <summary>Editor thread: add or remove the bone overlay of the current animator.</summary>
	private void SyncBoneOverlay()
	{
		if (boneOverlay != null && (!showBones || previewAnimator is not IBoneOverlayAnimator))
		{
			Level.Remove(boneOverlay);
			(previewAnimator as IBoneOverlayAnimator)?.ReleaseBoneOverlay();
			boneOverlay = null;
		}
		if (showBones && boneOverlay == null && previewAnimator is IBoneOverlayAnimator overlay)
		{
			boneOverlay = overlay.CreateBoneOverlay();
			if (boneOverlay != null) { boneOverlay.UpdateBounds(); Level.Add(boneOverlay); }
		}
	}

	/// <summary>
	/// Play a native clip prepared by the game plugin (Animation Viewer). Shows <see cref="NativeClipPreview.Pack"/>
	/// with the clip on the timeline; play/pause/restart, scrub, speed, loop and bones apply to it.
	/// </summary>
	public void PlayNativeClip(NativeClipPreview preview, FileManager manager)
	{
		ArgumentNullException.ThrowIfNull(preview);
		if (preview.Pack?.Pieces?.Count != 1 || preview.Clip == null)
			throw new ArgumentException("A native clip plays on a single model.");
		ClearLocalWardrobe();
		localPedPack = null;
		ClearPreviewClipSet();
		animationClips = new[] { preview.Clip };
		syncingClips = true;
		try
		{
			animationClipPicker.Items.Add($"{preview.Clip.Name} ({preview.Clip.Duration:0.00} s)");
			animationClipPicker.SelectedIndex = 0;
		}
		finally { syncingClips = false; }
		PiecePack = preview.Pack;
		FileManager = manager;
		SelectPreviewClip(0);
	}

	private bool CanAssociateClip => PreviewMode && FileManager is IPreviewClipProvider &&
		PiecePack?.Pieces?.Count == 1 && PiecePack.Pieces.Values.First()?.Skeleton?.Bones is { Length: > 0 };

	private void ChoosePreviewClip()
	{
		using var dialog = new OpenFileDialog { Filter = "Vanta preview clip (*.vanta-clip.json)|*.vanta-clip.json",
			Title = "Choose an owned or licensed animation clip", CheckFileExists = true, Multiselect = false };
		long generation = previewGeneration;
		if (dialog.ShowDialog(this) != DialogResult.OK || generation != previewGeneration) return;
		try { AssociatePreviewClip(dialog.FileName); }
		catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException or ArgumentException or System.Text.Json.JsonException or System.IO.InvalidDataException)
		{ MessageBox.Show(this, Lang.T(ex.Message), Lang.T("Cannot associate clip"), MessageBoxButtons.OK, MessageBoxIcon.Warning); }
	}

	/// <summary>Used by the local clip picker after the normal model preview opens.</summary>
	public void AssociatePreviewClip(string localPath)
	{
		if (!CanAssociateClip) throw new ArgumentException("No compatible single-piece preview is open.");
		var pack = PiecePack;
		var manager = FileManager;
		var factory = ((IPreviewClipProvider)manager).ReadPreviewClip(pack.Pieces.Values.First(), localPath);
		LoadAnimatedPiecePack(pack, manager, factory);
	}

	private void ChoosePreviewClipSet()
	{
		using var dialog = new OpenFileDialog { Filter = "Vanta preview clips (*.vanta-clip.json)|*.vanta-clip.json",
			Title = "Choose owned or licensed local animation clips", CheckFileExists = true, Multiselect = true };
		long generation = previewGeneration;
		if (dialog.ShowDialog(this) != DialogResult.OK || generation != previewGeneration) return;
		try { OpenPreviewClipSet(dialog.FileNames); }
		catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException or ArgumentException or System.Text.Json.JsonException or System.IO.InvalidDataException)
		{ MessageBox.Show(this, Lang.T(ex.Message), Lang.T("Cannot open animation set"), MessageBoxButtons.OK, MessageBoxIcon.Warning); }
	}

	/// <summary>Open a local clip collection for the current preview model. Validate all before changing the view.</summary>
	public void OpenPreviewClipSet(string[] localPaths)
	{
		if (!CanAssociateClip || FileManager is not IPreviewClipSetProvider provider)
			throw new ArgumentException("No compatible skeletal preview is open.");
		if (localPaths == null || localPaths.Length is < 1 or > 32)
			throw new ArgumentException("Select 1 to 32 local clips.");
		var piece = PiecePack.Pieces.Values.First();
		var clips = localPaths.Select(path => provider.ReadPreviewClipInfo(piece, path)).ToArray();
		ClearPreviewClipSet();
		animationClips = clips;
		syncingClips = true;
		try
		{
			foreach (var clip in clips) animationClipPicker.Items.Add($"{clip.Name} ({clip.Duration:0.00} s)");
			animationClipPicker.SelectedIndex = 0;
		}
		finally { syncingClips = false; }
		SelectPreviewClip(0);
	}

	private void ClearPreviewClipSet()
	{
		animationClock?.Stop();
		animationClips = Array.Empty<PreviewClipInfo>();
		activeClipDuration = 0;
		if (animationClipPicker == null) return;
		syncingClips = true;
		try { animationClipPicker.Items.Clear(); animationClipPicker.Visible = false; }
		finally { syncingClips = false; }
		animationTimeline.Value = 0;
		animationTimelineHost.Visible = animationTime.Visible = false;
	}

	private void SelectPreviewClip(int index)
	{
		if (index < 0 || index >= animationClips.Length) return;
		var clip = animationClips[index];
		activeClipDuration = clip.Duration;
		animationTimeline.Value = 0;
		animationTime.Text = $"0.00 / {activeClipDuration:0.00} s";
		playOnLoad = true;
		LoadPiecePackCore(PiecePack, FileManager, clip.CreateAnimator);
	}

	private void SeekPreviewTimeline()
	{
		if (activeClipDuration <= 0 || !animationTimeline.Enabled) return;
		double time = animationTimeline.Value * (double)activeClipDuration / animationTimeline.Maximum;
		QueueAnimationCommand(a => { a.Playing = false; a.CurrentTime = time; a.Update(0); });
		ShowSubtitle((float)time);
		animationTime.Text = $"{time:0.00} / {activeClipDuration:0.00} s";
	}

	private void RefreshPreviewTimeline()
	{
		if (!float.IsFinite(activeClipDuration) || activeClipDuration <= 0 || animationTimeline.Capture) return;
		var animator = System.Threading.Volatile.Read(ref previewAnimator);
		if (animator == null) return;
		double current = System.Threading.Volatile.Read(ref animator.CurrentTime);
		if (!double.IsFinite(current)) return;
		double time = Math.Clamp(current, 0, activeClipDuration);
		ShowSubtitle((float)time);
		animationTimeline.Value = (int)Math.Round(time * animationTimeline.Maximum / activeClipDuration);
		animationTime.Text = $"{time:0.00} / {activeClipDuration:0.00} s";
	}

	private bool playOnLoad;
	private float facedAngle;
	private ToolStrip embeddedPlayback;

	/// <summary>Inside a viewer the main toolbar is hidden, so the playback controls get a strip of their own under the picture.</summary>
	private void ShowEmbeddedPlayback(bool available)
	{
		if (!IsEmbedded) return;
		if (embeddedPlayback == null)
		{
			if (!available) return;
			embeddedPlayback = new ToolStrip { Name = "PreviewPlayback", Dock = DockStyle.Bottom, GripStyle = ToolStripGripStyle.Hidden, Visible = false };
			embeddedPlayback.Items.AddRange(new ToolStripItem[] { animationPlay, animationPause, animationRestart, animationTimelineHost,
				animationTime, animationSpeed, animationLoop, animationBones, sceneCamera, sceneScenery, sceneSubtitles, sceneSound });
			embeddedPlayback.SizeChanged += (_, _) => FitTimeline();
			Controls.Add(embeddedPlayback);
			embeddedPlayback.SendToBack();
			Vanta.Forms.Themes.Theme.Apply(embeddedPlayback);
		}
		embeddedPlayback.Visible = available;
		FitTimeline();
	}

	/// <summary>
	/// Clips carry their model through the world (a walk, a place in a cutscene). Move the entity the other way, so the model
	/// stays where the camera looks; the small moves of a step stay visible, and a jump (loop, seek) is taken at once.
	/// </summary>
	private void KeepCentred(Animator animator)
	{
		var bones = animator?.Target?.Skeleton?.Bones;
		if (bones is not { Length: > 0 }) return;
		var bone = bones.FirstOrDefault(b => b?.Name == "SKEL_Pelvis") ?? bones[0];
		if (!Matrix4x4.Invert(bone.BindTransformInv, out var bind)) return;
		var entity = animator.Target;
		var origin = entity.Position;
		var shown = Vector3.Zero;
		bool first = true;
		void Follow(float elapsed)
		{
			var wanted = (bone.AnimTransform.Translation - bind.Translation) * entity.Scale;
			if (!float.IsFinite(wanted.LengthSquared())) return;
			shown = first || elapsed <= 0f || Vector3.DistanceSquared(wanted, shown) > 1f ? wanted : Vector3.Lerp(shown, wanted, Math.Min(1f, elapsed * 8f));
			first = false;
			entity.Position = origin - shown;
			if (boneOverlay != null) boneOverlay.Position = entity.Position;
		}
		animator.Posed = Follow;
		Follow(0f);
	}

	/// <summary>How far a model of these half sizes (width, length, height) has to be, seen from the front, for none of it to be cut off.</summary>
	private float DistanceToFit(Vector3 half)
	{
		float up = MathF.Tan(Math.Clamp(Scene.Camera.TargetFieldOfView, 0.2f, 2.5f) / 2f), across = up * Math.Clamp(Scene.Camera.AspectRatio, 0.3f, 4f);
		return half.Y + 1.08f * Math.Max(half.Z / up, half.X / across);
	}

	/// <summary>Clips turn a ped (a walk faces away, a cutscene any way): walk round to its face, and back for the next model.</summary>
	private void FaceCamera(Skeleton skeleton)
	{
		var head = skeleton?.Bones?.FirstOrDefault(b => b?.Name == "SKEL_Head");
		var forward = head == null ? Vector3.UnitY : Vector3.TransformNormal(Vector3.UnitY, head.SkinTransform);
		float turned = new Vector2(forward.X, forward.Y).Length() < 0.1f ? 0f : MathF.Atan2(-forward.X, forward.Y);
		Scene.Camera.TargetRotation.X = Vanta.Core.Numerics.FloatUtil.WrapAngle(Scene.Camera.TargetRotation.X + facedAngle - turned);
		Scene.Camera.CurrentRotation.X = Scene.Camera.TargetRotation.X;
		facedAngle = turned;
	}

	/// <summary>Where the camera looks from: turn, tilt and distance.</summary>
	[System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
	internal (Vector3 Rotation, float Distance) CameraView
	{
		get => (Scene.Camera.TargetRotation, Scene.Camera.TargetDistance);
		set
		{
			Scene.Camera.TargetRotation = Scene.Camera.CurrentRotation = value.Rotation;
			Scene.Camera.TargetDistance = Scene.Camera.CurrentDistance = value.Distance;
		}
	}

	private void SetAnimationControls(bool available)
	{
		if (animationPlay == null) return;
		ShowEmbeddedPlayback(available);
		clothToggle.Visible=available&&localPedPack!=null&&previewAnimator is ILocalClothAnimator { HasLocalCloth:true };
		clothToggle.Text=localClothEnabled?"Cloth ON":"Cloth OFF";
		animationAssociate.Visible = CanAssociateClip;
		animationPlay.Visible = animationPause.Visible = animationRestart.Visible = available;
		animationOpenSet.Visible = CanAssociateClip && FileManager is IPreviewClipSetProvider;
		bool hasSet = animationClips.Length > 0;
		animationClipPicker.Visible = hasSet;
		animationClipPicker.Enabled = available;
		animationTimelineHost.Visible = animationTime.Visible = hasSet && available;
		animationSpeed.Visible = animationLoop.Visible = available && previewAnimator is IAnimationPlaybackControl;
		animationBones.Visible = available && previewAnimator is IBoneOverlayAnimator;
		sceneCamera.Visible = available && sceneTimeline is { Shots.Count: > 0 };
		sceneScenery.Visible = available && sceneTimeline != null;
		if (sceneTimeline == null && subtitles.Count > 0) subtitles = Array.Empty<CutsceneSubtitle>();
		sceneSubtitles.Visible = available && subtitles.Count > 0;
		if (subtitle != null) subtitle.Visible = subtitles.Count > 0 && sceneSubtitles.Checked;
		if (sceneTimeline == null && available) EndSound();
		sceneSound.Visible = available && sound != null;
		FitTimeline();
		animationTimeline.Enabled = hasSet && available;
		if (hasSet && available) animationClock.Start(); else animationClock.Stop();
		RefreshPropAnimation();
	}

	private void QueueAnimationCommand(Action<Animator> command)
	{
		long generation = previewGeneration;
		Editor.Invoke(() => {
			if (generation == previewGeneration && previewAnimator != null) command(previewAnimator);
		});
	}

	/// <summary>Opens an explicitly associated animation and single piece. No archive lookup.</summary>
	public void LoadAnimatedPiecePack(PiecePack pack, FileManager manager, Func<Entity, Animator> animatorFactory)
	{
		ArgumentNullException.ThrowIfNull(animatorFactory);
		if (!PreviewMode || pack?.Pieces?.Count != 1)
			throw new ArgumentException("Animation playback requires a single-piece preview.");
		ClearPreviewClipSet();
		LoadPiecePackCore(pack, manager, animatorFactory);
	}

	private bool IsDictionaryPreview(PiecePack pack) => pack?.NamedDrawableDictionary == true && pack.Pieces?.Count > 1;
	private void ConfigureDictionaryPicker(PiecePack pack)
	{
		if (dictionaryPicker == null) return;
		syncingDictionaryPicker=true;
		try
		{
			dictionaryPicker.Items.Clear();
			dictionaryPicker.Visible=IsDictionaryPreview(pack);
			if (!dictionaryPicker.Visible) return;
			dictionaryPicker.Items.Add("All members");
			foreach(var piece in pack.Pieces.Values.Where(x=>x!=null))
				dictionaryPicker.Items.Add(piece.Name);
			dictionaryPicker.SelectedIndex=1;
		}
		finally{syncingDictionaryPicker=false;}
	}

	private void DictionaryPickerChanged(object sender, EventArgs e)
	{
		if(syncingDictionaryPicker || !IsDictionaryPreview(PiecePack) || dictionaryPicker.SelectedIndex<0)return;
		var pack=PiecePack;
		long generation=previewGeneration;
		string name=dictionaryPicker.SelectedIndex==0?null:dictionaryPicker.SelectedItem as string;
		Editor.Invoke(()=>{
			if(generation!=previewGeneration || !ReferenceEquals(loadedDictionary,pack))return;
			var member=name==null?null:Level.Entities.SingleOrDefault(x=>x.Piece?.Name==name);
			if(name!=null && member==null)return;
			ApplyDictionaryMember(member,true);
		});
	}

	private void ApplyDictionaryMember(Entity member,bool select)
	{
		if(loadedDictionary==null || (member!=null && !Level.Entities.Contains(member)))return;
		applyingDictionarySelection=true;
		try
		{
			isolatedMember=member;
			foreach(var entity in Level.Entities)
			{
				if(entity.Piece==null)continue;
				entity.SetEnabled(member==null || ReferenceEquals(entity,member));
				// An override belongs to this preview entity, never to a previous member.
				entity.PieceLodOverride=-1;
			}
			Vector3 center;
			float radius;
			if(member!=null){center=member.BoundingSphere.Center;radius=member.BoundingSphere.Radius;}
			else
			{
				var entities=Level.Entities.Where(x=>x.Piece!=null).ToArray();
				if(entities.Length==0)return;
				// Union world-space spheres without moving or changing the source pieces.
				var min=entities.Select(x=>x.BoundingSphere.Center-new Vector3(x.BoundingSphere.Radius)).Aggregate(Vector3.Min);
				var max=entities.Select(x=>x.BoundingSphere.Center+new Vector3(x.BoundingSphere.Radius)).Aggregate(Vector3.Max);
				center=(min+max)*.5f;
				radius=entities.Max(x=>Vector3.Distance(center,x.BoundingSphere.Center)+x.BoundingSphere.Radius);
			}
			Scene.Camera.FollowEntity.Position=center;
			Scene.Camera.TargetDistance=Scene.Camera.CurrentDistance=Math.Max(.05f,radius*2.5f);
			Scene.Camera.Update(0);
			if(select)
			{
				Editor.Select(member==null?default:new EditorSelectionItem(Editor.CurrentLevel,member),add:false,addUndoStage:false);
			}
			HierarchyUI?.EntityPage?.Refresh();
			var pack=loadedDictionary;
			long generation=previewGeneration;
			BeginInvoke(()=>{
				if(IsDisposed || generation!=previewGeneration || !ReferenceEquals(PiecePack,pack))return;
				syncingDictionaryPicker=true;
				try{dictionaryPicker.SelectedIndex=member==null?0:dictionaryPicker.Items.IndexOf(member.Piece.Name);}
				finally{syncingDictionaryPicker=false;}
				MainToolbar?.PreviewPieceLoaded(member?.Piece);
				if(member==null)InfoPanel.SetSelection(pack.Pieces.Values.ToArray());
			});
		}
		finally{applyingDictionarySelection=false;}
	}

	private void DictionaryEditorNotify(EditorNotifyType type,object arg)
	{
		if(type!=EditorNotifyType.SelectionChanged || applyingDictionarySelection || loadedDictionary==null || !ReferenceEquals(loadedDictionary,PiecePack))return;
		var items=Editor.CurrentSelection.Items;
		var member=items?.Length==1?items[0].ActualEntity:null;
		if(member!=null && Level.Entities.Contains(member) && member.Piece!=null && !ReferenceEquals(member,isolatedMember))
			ApplyDictionaryMember(member,false);
	}


	public override bool UseFormBorderSetting => false;

	public override bool UseMaximisedSetting => false;

	public override bool UseLocationSetting => !PreviewMode;

	public override bool UseSizeSetting => !PreviewMode;

	public override bool UseMainMenu => false;

	public override bool UseLoadingScene => false;

	public override bool UseProjectPanel => false;

	public PreviewForm(ExploreForm exploreForm, bool previewMode = true)
	{
		ExploreForm = exploreForm;
		PreviewMode = previewMode;
		InitializeComponent();
	}

	protected override void OnLoad(EventArgs e)
	{
		base.OnLoad(e);
		InitScene();
		dictionaryPicker=new ToolStripComboBox("DictionaryMemberPicker"){DropDownStyle=ComboBoxStyle.DropDownList,AutoSize=false,Width=280,Visible=false,ToolTipText="Dictionary member (or all)"};
		dictionaryPicker.SelectedIndexChanged+=DictionaryPickerChanged;
		MainToolbar.GetToolStrip().Items.Add(dictionaryPicker);
		Editor.Notify+=DictionaryEditorNotify;
		InitializeAnimationControls();
	}

	private void InitScene()
	{
		PlayerUICreateOptions uiOptions = PlayerUICreateOptions.CreateUI | PlayerUICreateOptions.Menu | PlayerUICreateOptions.Mainbar | PlayerUICreateOptions.MainbarHierarchy;
		Scene scene = Scenes.CreateEarthScene(Core.SceneMan, null, null, uiOptions);
		Level level = scene.Camera.FollowEntity.Level;
		Vector3 zero = Vector3.Zero;
		float num = 0f;
		scene.Camera.FollowEntity.Position = zero;
		scene.Camera.TargetDistance = num * 1.6f;
		scene.Camera.CurrentDistance = num * 1.6f;
		scene.Player.FirstPersonMode = false;
		Core.SceneMan.AddScene(scene);
		Core.SceneMan.MainScene = scene;
		Scene = scene;
		Level = level;
		HierarchyUI = scene.Player.UI?.Mainbar?.HierarchyPage?.Hierarchy;
		HierarchyUI?.SetTabsVisibility(entity: false, piece: true, lod: false);
	}

	protected override void SetExportSelection(EditorSelectionItem[] items)
	{
		ExportWindow?.SetSelection(PiecePack, FileManager);
	}

	private void ClearLocalWardrobe()
	{
		localClothEnabled=false;
		barePedPack = null;
		clothingVariants = Array.Empty<LocalPedClothingVariant>();
		if (clothingPicker == null) return;
		syncingClothing = true;
		try { clothingPicker.Items.Clear(); clothingPicker.Visible = false; }
		finally { syncingClothing = false; }
	}

	private void SelectLocalClothing(int index)
	{
		if (barePedPack == null || index < 0 || index > clothingVariants.Length) return;
		var pack = index == 0 ? barePedPack : clothingVariants[index - 1].Pack;
		if (ReferenceEquals(pack, localPedPack)) return;
		// All variants were validated on open. Identical skeleton, private entity per reload.
		// Keep selected clip/factory but restart paused at t=0; no stale pose/mesh.
		var factory = currentPreviewFactory;
		localPedPack = pack;
		animationTimeline.Value = 0;
		if (activeClipDuration > 0) animationTime.Text = $"0.00 / {activeClipDuration:0.00} s";
		LoadPiecePackCore(pack, FileManager, factory);
	}

	public void LoadLocalPed(PiecePack pack, FileManager manager, LocalPedClothingVariant[] variants = null)
	{
		if (!PreviewMode || pack?.Pieces?.Count != 1 || pack.Pieces.Values.First()?.Skeleton?.Bones is not { Length: > 0 })
			throw new ArgumentException("A single rigged character is required.");
		ClearPreviewClipSet();
		ClearLocalWardrobe();
		localPedPack = pack;
		if (variants is { Length: > 0 })
		{
			barePedPack = pack;
			clothingVariants = variants;
			syncingClothing = true;
			try {
				clothingPicker.Items.Add("Sleeve: None");
				foreach (var variant in variants) clothingPicker.Items.Add(variant.Name);
				clothingPicker.SelectedIndex = 0;
				clothingPicker.Visible = true;
			}
			finally { syncingClothing = false; }
		}
		LoadPiecePackCore(pack, manager, null);
	}

	public void LoadPiecePack(PiecePack pcp, FileManager fman)
	{
		ClearLocalWardrobe();
		localPedPack = null;
		ClearPreviewClipSet();
		LoadPiecePackCore(pcp, fman, null);
	}

	private void LoadPiecePackCore(PiecePack pcp, FileManager fman, Func<Entity, Animator> animatorFactory)
	{
		currentPreviewFactory = animatorFactory;
		GameArchiveFileInfo gameArchiveFileInfo = pcp?.FileInfo;
		Text = localPedPack != null && ReferenceEquals(localPedPack, pcp)
			? "Ped Viewer - " + pcp.Pieces.Values.First().Name + " - Vanta"
			: (gameArchiveFileInfo?.Name ?? (PreviewMode ? "Piece Preview" : "Piece Editor")) + " - Vanta";
		FileEntry = gameArchiveFileInfo;
		FileManager = fman;
		PiecePack = pcp;
		long generation=++previewGeneration;
		SetAnimationControls(false);
		ConfigureDictionaryPicker(pcp);
		bool play = playOnLoad;
		playOnLoad = false;
		Editor.Invoke(()=>{
		if(generation!=previewGeneration || !ReferenceEquals(PiecePack,pcp))return;
		EndScene();
		loadedDictionary=null;
		isolatedMember=null;
		previewAnimator=null;
		boneOverlay=null;
		Editor.Select(default,add:false,addUndoStage:false);
		Level.Clear();
		Level.Name = gameArchiveFileInfo?.Name ?? "Level";
		Vector3 position = Vector3.Zero, half = Vector3.Zero;
		float num = 0f;
		string selmode = "Entity";
		if (pcp?.Pieces != null)
		{
			bool flag = false;
			foreach (KeyValuePair<JenkHash, Piece> piece in pcp.Pieces)
			{
				Piece value = piece.Value;
				if (value != null)
				{
					if (value.AllModels != null)
					{
						flag = true;
					}
					Entity entity = new Entity(value);
					entity.Scale = new Vector3(value.MetersPerUnit);
					if (animatorFactory != null)
					{
						previewAnimator = animatorFactory(entity);
						entity.Animator = previewAnimator;
						if (previewAnimator is IAnimationPlaybackControl playback) { playback.Speed = playbackSpeed; playback.Loop = playbackLoop; }
						if (play && previewAnimator != null) previewAnimator.Playing = true;
						KeepCentred(previewAnimator);
						if(localPedPack!=null&&previewAnimator is ILocalClothAnimator cloth&&cloth.HasLocalCloth)
							cloth.SetLocalClothEnabled(localClothEnabled);
					}
					entity.UpdateBounds();
					Level.Add(entity);
					float num2 = value.BoundingSphere.Radius * value.MetersPerUnit;
					if (num2 > num)
					{
						position = value.BoundingSphere.Center * value.MetersPerUnit;
						num = num2;
						half = value.BoundingBox.Size * (0.5f * value.MetersPerUnit);
					}
				}
			}
			if (!flag)
			{
				foreach (KeyValuePair<JenkHash, Piece> piece2 in pcp.Pieces)
				{
					Piece value2 = piece2.Value;
					if (value2 != null)
					{
						if (value2.Collider != null)
						{
							selmode = "Physics";
							break;
						}
						if (value2.Navmesh != null)
						{
							selmode = "Navmesh";
							break;
						}
					}
				}
			}
		}
		Scene.Camera.FollowEntity.Position = position;
		float frameDistance = num * ((localPedPack != null && ReferenceEquals(localPedPack, pcp)) ? 2.8f : 1.6f);
		frameDistance = Math.Max(frameDistance, DistanceToFit(half));
		Scene.Camera.TargetDistance = frameDistance;
		Scene.Camera.CurrentDistance = frameDistance;
		FaceCamera(previewAnimator?.Target?.Skeleton);
		Scene.Player.FirstPersonMode = false;
		Editor.EnableSelectionEntityOutline = false;
		Editor.EnableEntityDefaultGizmo = false;
			if(HierarchyUI?.EntityPage?.Tree is { } memberTree) memberTree.EnableMultipleSelection=!IsDictionaryPreview(pcp);
			Editor.SetSelectionMode(selmode);
			Editor.ClearUndoHistory();
			if(IsDictionaryPreview(pcp))
			{
				loadedDictionary=pcp;
				HierarchyUI?.SetTabsVisibility(entity:true,piece:true,lod:false);
				ApplyDictionaryMember(Level.Entities.FirstOrDefault(x=>x.Piece!=null),true);
			}
			else if (Level.Entities.Count == 1)
			{
				Entity ent = Level.Entities[0];
				EditorSelectionItem item = new EditorSelectionItem(Editor.CurrentLevel, ent);
				Editor.Select(item, add: false, addUndoStage: false);
			}
			else
			{
				EditorSelectionItem[] items = Editor.CurrentSelection.Items;
				if (items != null && items.Length != 0)
				{
					Editor.Select(default, add: false, addUndoStage: false);
				}
				object shown = (object)pcp?.Pieces?.Values.ToArray() ?? pcp;
				// Never wait for the window here: while it is resized it waits for this thread.
				BeginInvoke(() =>
				{
					if (!IsDisposed && generation == previewGeneration) InfoPanel.SetSelection(shown);
				});
			}
			HierarchyUI?.SetTabsVisibility(Level.Entities.Count > 1, piece: true, lod: false);
			HierarchyUI?.EntityPage?.Refresh();
			SyncBoneOverlay();
			bool hasAnimation = previewAnimator != null;
			BeginInvoke(() => {
				if (!IsDisposed && generation == previewGeneration) SetAnimationControls(hasAnimation);
			});
		});
		MainToolbar?.PiecePackLoaded(pcp);
		ExportWindow?.SetSelection(PiecePack, FileManager);
	}

	public void LoadTexturePack(TexturePack txp)
	{
		ClearLocalWardrobe();
		currentPreviewFactory = null;
		localPedPack = null;
		ClearPreviewClipSet();
		long generation = ++previewGeneration;
		PiecePack = null;
		SetAnimationControls(false);
		Editor.Invoke(() => {
			if (generation != previewGeneration) return;
			if (previewAnimator != null) previewAnimator.Playing = false;
			if (boneOverlay != null) { Level.Remove(boneOverlay); boneOverlay = null; }
			previewAnimator = null;
		});
		GameArchiveFileInfo gameArchiveFileInfo = txp?.FileInfo;
		Text = (gameArchiveFileInfo?.Name ?? "Texture Preview") + " - Vanta";
		FileEntry = gameArchiveFileInfo;
		InfoPanel.SetSelection(txp?.Textures?.Values.ToArray());
	}

	private void PreviewForm_FormClosed(object sender, FormClosedEventArgs e)
	{
		animationClock?.Dispose();
	}

	protected override void Dispose(bool disposing)
	{
		if(disposing) { ++previewGeneration; EndSound(); if(Editor!=null) Editor.Notify-=DictionaryEditorNotify; }
		if (disposing && components != null)
		{
			components.Dispose();
		}
		base.Dispose(disposing);
	}

	private void InitializeComponent()
	{
		base.SuspendLayout();
		base.AutoScaleDimensions = new System.Drawing.SizeF(6f, 13f);
		base.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
		base.ClientSize = new System.Drawing.Size(1008, 729);
		base.Name = "PreviewForm";
		this.Text = "Selection Preview - Vanta";
		base.FormClosed += new System.Windows.Forms.FormClosedEventHandler(this.PreviewForm_FormClosed);
		base.ResumeLayout(false);
		base.PerformLayout();
	}
}
