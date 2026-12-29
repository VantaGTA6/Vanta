using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Vanta.Core.Engine;
using Vanta.Forms.Themes;

namespace Vanta.Forms.Explorer;

/// <summary>
/// Cutscene Viewer: the story cutscenes (searchable) and the actors of the chosen one (cast, faces, props, camera cuts).
/// Play opens the actor's own model beside the list and plays its clip, sections joined; another open model can be chosen
/// instead. Export writes the model + clip as an animated GLB, or a camera cut as an animated glTF camera.
/// </summary>
public class CutsceneViewerForm : Form
{
	private sealed record SceneItem(ICutsceneProvider Provider, FileManager Manager, CutsceneSummary Scene)
	{
		public override string ToString() => Lang.T($"{Scene.Name}   ({Scene.Clips} clips, {Scene.Sections} sections)");
	}

	private sealed record TargetItem(PreviewForm Form, PiecePack Pack, Piece Piece)
	{
		public override string ToString() => $"{Piece.Name}  [{Piece.Skeleton?.Bones?.Length ?? 0} bones]  - {Form.Text}";
	}

	private readonly Func<IEnumerable<FileManager>> managers;
	private readonly Dictionary<string, (PiecePack Pack, Piece Piece, float Scale)> models = new(StringComparer.OrdinalIgnoreCase);
	private PreviewForm preview;
	private bool busy;
	private const string OwnModel = "The actor's own model";
	private readonly TextBox sceneSearch, report;
	private readonly ListBox sceneList;
	private readonly ListView actorList;
	private readonly Label sceneCount;
	private readonly ComboBox targetPicker;
	private readonly Button sceneButton, playButton, exportButton, cameraButton, catalogButton;
	private readonly System.Windows.Forms.Timer searchDelay;
	private List<SceneItem> allScenes = new();
	private SceneItem currentScene;
	private CutsceneDetails currentDetails;
	private int loadToken;
	private CancellationTokenSource sceneryLoad, soundLoad;
	private string playNote = "", soundNote = "", sceneryNote = "";

	public CutsceneViewerForm(Func<IEnumerable<FileManager>> fileManagers)
	{
		managers = fileManagers;
		Text = "Cutscene Viewer - Vanta";
		Width = 1150;
		Height = 740;
		StartPosition = FormStartPosition.CenterParent;

		var split = new SplitContainer { Dock = DockStyle.Fill, SplitterDistance = 400 };
		sceneSearch = new TextBox { Dock = DockStyle.Top, PlaceholderText = "Search cutscenes..." };
		sceneCount = new Label { Dock = DockStyle.Bottom, Height = 20, TextAlign = ContentAlignment.MiddleLeft };
		catalogButton = new Button { Text = "Open catalog...", Dock = DockStyle.Bottom, Height = 26 };
		sceneList = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, HorizontalScrollbar = true };
		split.Panel1.Controls.Add(sceneList);
		split.Panel1.Controls.Add(sceneCount);
		split.Panel1.Controls.Add(catalogButton);
		split.Panel1.Controls.Add(sceneSearch);

		actorList = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false };
		actorList.Columns.Add("Clip", 260);
		actorList.Columns.Add("Kind", 80);
		actorList.Columns.Add("Model", 220);
		actorList.Columns.Add("Duration (s)", 85, HorizontalAlignment.Right);
		actorList.Columns.Add("Bones", 55, HorizontalAlignment.Right);
		actorList.Columns.Add("Complete", 70);
		var bottom = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 220, ColumnCount = 3, RowCount = 3 };
		bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
		bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		bottom.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
		bottom.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
		bottom.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
		targetPicker = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
		var refreshTargets = new Button { Text = "Refresh", AutoSize = true };
		sceneButton = new Button { Text = "Play scene", AutoSize = true, Enabled = false };
		playButton = new Button { Text = "Play actor", AutoSize = true, Enabled = false };
		exportButton = new Button { Text = "Export animated GLB...", AutoSize = true, Enabled = false };
		cameraButton = new Button { Text = "Export camera glTF...", AutoSize = true, Enabled = false };
		report = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false };
		var actions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
		actions.Controls.AddRange(new Control[] { sceneButton, playButton, exportButton, cameraButton });
		bottom.Controls.Add(new Label { Text = "Play on:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
		bottom.Controls.Add(targetPicker, 1, 0);
		bottom.Controls.Add(refreshTargets, 2, 0);
		bottom.Controls.Add(actions, 0, 1);
		bottom.SetColumnSpan(actions, 3);
		bottom.Controls.Add(report, 0, 2);
		bottom.SetColumnSpan(report, 3);
		split.Panel2.Controls.Add(actorList);
		split.Panel2.Controls.Add(bottom);
		Controls.Add(split);

		searchDelay = new System.Windows.Forms.Timer { Interval = 250 };
		searchDelay.Tick += (_, _) => { searchDelay.Stop(); FilterScenes(); };
		sceneSearch.TextChanged += (_, _) => { searchDelay.Stop(); searchDelay.Start(); };
		sceneList.SelectedIndexChanged += (_, _) => { if (sceneList.SelectedItem is SceneItem s) OpenScene(s); };
		actorList.SelectedIndexChanged += (_, _) => UpdateButtons();
		actorList.DoubleClick += (_, _) => Play();
		targetPicker.SelectedIndexChanged += (_, _) => UpdateButtons();
		refreshTargets.Click += (_, _) => RefreshTargets();
		sceneButton.Click += (_, _) => PlayScene();
		sceneList.DoubleClick += (_, _) => PlayScene();
		playButton.Click += (_, _) => Play();
		exportButton.Click += (_, _) => Export();
		cameraButton.Click += (_, _) => ExportCamera();
		catalogButton.Click += (_, _) => ChooseCatalog();
		Activated += (_, _) => RefreshTargets(keepSelection: true);
		Lang.FollowMessages(report);
		Theme.Apply(this);
		Load += (_, _) => { ReloadScenes(); RefreshTargets(); };
	}

	private IEnumerable<(ICutsceneProvider Provider, FileManager Manager)> Providers() =>
		(managers?.Invoke() ?? Enumerable.Empty<FileManager>()).OfType<ICutsceneProvider>().Select(p => (p, (FileManager)p));

	public void ReloadScenes()
	{
		allScenes = new List<SceneItem>();
		var status = new List<string>();
		foreach (var (p, fm) in Providers())
		{
			try
			{
				allScenes.AddRange(p.ListCutscenes().Select(s => new SceneItem(p, fm, s)));
				status.Add(p.CutsceneCatalogStatus);
			}
			catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { status.Add(ex.Message); }
		}
		FilterScenes();
		report.Text = status.Count == 0 ? "No game archives with cutscenes are loaded." : string.Join("\r\n", status);
	}

	private void ChooseCatalog()
	{
		var provider = Providers().Select(x => x.Provider).FirstOrDefault();
		if (provider == null) { report.Text = "Load the game archives first."; return; }
		using var dialog = new OpenFileDialog { Filter = "Cutscene catalog (*.cutscenes.json)|*.cutscenes.json|JSON (*.json)|*.json",
			Title = "Choose a cutscene catalog", CheckFileExists = true };
		if (dialog.ShowDialog(this) != DialogResult.OK) return;
		provider.CutsceneCatalogPath = dialog.FileName;
		currentScene = null;
		currentDetails = null;
		actorList.Items.Clear();
		ReloadScenes();
	}

	private void FilterScenes()
	{
		string q = sceneSearch.Text.Trim();
		var shown = q.Length == 0 ? allScenes : allScenes.Where(s => s.Scene.Name.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
		sceneList.BeginUpdate();
		try
		{
			sceneList.Items.Clear();
			sceneList.Items.AddRange(shown.Cast<object>().ToArray());
			if (currentScene != null && shown.Contains(currentScene)) sceneList.SelectedItem = currentScene;
		}
		finally { sceneList.EndUpdate(); }
		sceneCount.Text = $"{shown.Count} of {allScenes.Count} cutscenes";
	}

	private void OpenScene(SceneItem s)
	{
		if (ReferenceEquals(s, currentScene) && currentDetails != null) return;
		currentScene = s;
		currentDetails = null;
		actorList.Items.Clear();
		models.Clear();
		UpdateButtons();
		report.Text = $"Reading {s.Scene.Name} and its {s.Scene.Sections} sections...";
		int token = ++loadToken;
		// the scene one picks is likely to be played
		Task.Run(s.Provider.PrepareCutsceneScenery);
		Task.Run(() => s.Provider.ReadCutscene(s.Scene.Name)).ContinueWith(t =>
		{
			if (IsDisposed || token != loadToken) return;
			BeginInvoke(() =>
			{
				if (IsDisposed || token != loadToken) return;
				if (t.IsFaulted) { report.Text = "Cannot read the cutscene: " + t.Exception?.GetBaseException().Message; return; }
				currentDetails = t.Result;
				var kinds = currentDetails.Actors.GroupBy(a => a.Kind).Select(g => $"{g.Count()} {Lang.T(g.Key).ToLowerInvariant()}");
				report.Text = $"{currentDetails.Name}: {currentDetails.Actors.Count} clips ({string.Join(", ", kinds)}); {Lang.T(currentDetails.Note)}.\r\n"
					+ "Play scene shows all of them together; double click a person, vehicle or prop to see it alone.";
				FillActors();
			});
		});
	}

	private void FillActors()
	{
		actorList.BeginUpdate();
		try
		{
			actorList.Items.Clear();
			foreach (var a in currentDetails?.Actors ?? Array.Empty<CutsceneActorSummary>())
			{
				var it = new ListViewItem(a.Clip) { Tag = a };
				it.SubItems.Add(Lang.T(a.Kind) + (a.Face ? $" ({Lang.T("face")})" : ""));
				it.SubItems.Add(a.Model ?? "");
				it.SubItems.Add(a.Duration.ToString("0.00"));
				it.SubItems.Add(a.Bones.ToString());
				it.SubItems.Add(Lang.T(a.Complete ? "yes" : "partial"));
				actorList.Items.Add(it);
			}
		}
		finally { actorList.EndUpdate(); }
		UpdateButtons();
	}

	private CutsceneActorSummary SelectedActor => actorList.SelectedItems.Count > 0 ? actorList.SelectedItems[0].Tag as CutsceneActorSummary : null;

	private void RefreshTargets(bool keepSelection = false)
	{
		var previous = targetPicker.SelectedItem as TargetItem;
		var items = Application.OpenForms.OfType<PreviewForm>().Where(f => !f.IsDisposed && f != preview && f.PiecePack?.Pieces != null)
			.SelectMany(f => f.PiecePack.Pieces.Values.Where(p => p?.Skeleton?.Bones?.Length > 0).Select(p => new TargetItem(f, f.PiecePack, p)))
			.ToList();
		if (keepSelection && previous != null && targetPicker.Items.Count == items.Count + 1
			&& items.Any(i => i.Form == previous.Form && i.Pack == previous.Pack && i.Piece == previous.Piece)) return;
		targetPicker.BeginUpdate();
		try
		{
			targetPicker.Items.Clear();
			targetPicker.Items.Add(OwnModel);
			targetPicker.Items.AddRange(items.Cast<object>().ToArray());
			var keep = previous == null ? null : items.FirstOrDefault(i => i.Form == previous.Form && i.Piece.Name == previous.Piece.Name);
			if (keep != null) targetPicker.SelectedItem = keep;
			else targetPicker.SelectedIndex = 0;
		}
		finally { targetPicker.EndUpdate(); }
		UpdateButtons();
	}

	private void UpdateButtons()
	{
		var a = SelectedActor;
		bool camera = a?.Kind == "Camera";
		sceneButton.Enabled = !busy && currentScene != null && currentDetails != null;
		playButton.Enabled = exportButton.Enabled = a != null && !camera && !busy && currentScene != null;
		cameraButton.Enabled = camera && !busy && currentScene != null;
	}

	/// <summary>The model an actor plays on: its ped, or its vehicle or prop from the archives. Slow; not for the UI thread.</summary>
	private (PiecePack Pack, Piece Piece, string Note, float Scale) LoadOwnModel(SceneItem scene, CutsceneActorSummary a, bool needsBones = true)
	{
		string model = a.Model ?? "", note = "";
		bool standIn = false;
		bool person = a.Kind is "Man" or "Woman";
		if (person)
		{
			var peds = scene.Manager as INativePedProvider ?? throw new InvalidDataException("People need the ped index of the game archives.");
			if (peds.NativePedsUnavailableReason is { } why) throw new InvalidDataException(why);
			var cast = CutsceneCast.Find(model, a.Kind == "Woman", peds.ListNativePeds().Where(p => p.Source != NativePedSource.HeadOnly).Select(p => p.Model).ToList())
				?? throw new InvalidDataException($"No ped found for {model}.");
			note = cast.StandIn ? $"No ped to assemble for {model}: {cast.Model} stands in." : $"{model}: {cast.Model}.";
			model = cast.Model;
			standIn = cast.StandIn; // the size of the missing character is not known
		}
		if (models.TryGetValue(model, out var known)) return (known.Pack, known.Piece, note, standIn ? 1f : known.Scale);
		PiecePack pack;
		float scale = 1f;
		if (person)
		{
			var ped = ((INativePedProvider)scene.Manager).OpenNativePed(model);
			scale = ped.BodyScale;
			pack = ped.Build().Pack;
		}
		else if (a.Kind == "Creature" && scene.Manager is INativePedProvider { NativePedsUnavailableReason: null } animals)
		{
			// its bones, body and fur are put together from several files, as a person is; its clip is stored in its own size, not in a shared one
			pack = animals.OpenNativePed(model).Build().Pack;
		}
		else if (a.Kind == "Vehicle" && scene.Manager is IVehicleProvider { VehiclesUnavailableReason: null } vehicles
			&& vehicles.ListVehicles().Any(v => v.Model.Equals(model, StringComparison.OrdinalIgnoreCase)))
			pack = vehicles.OpenVehicle(model).Build().Pack;
		else
		{
			var entry = scene.Provider.FindModelEntry(model) ?? throw new InvalidDataException($"{model} is not among the named models of the loaded archives.");
			pack = scene.Manager.LoadPiecePack(entry, entry.Archive.ExtractFile(entry), loadDependencies: true);
		}
		var piece = pack?.Pieces?.Values.FirstOrDefault(p => p?.Skeleton?.Bones?.Length > 0)
			?? (needsBones ? null : pack?.Pieces?.Values.FirstOrDefault(p => p != null))
			?? throw new InvalidDataException($"{model} has no skeleton to animate.");
		if (IsPlaceholder(piece)) throw new InvalidDataException($"{model} has no body in its file, only a marker.");
		if (piece.Skeleton?.Bones?.Length > 0) models[model] = (pack, piece, scale);
		return (pack, piece, note, standIn ? 1f : scale);
	}

	/// <summary>An animal's own file has its bones and a flat sheet of 25 m; its body is in other files.</summary>
	public static bool IsPlaceholder(Piece piece)
	{
		var size = piece.BoundingBox.Maximum - piece.BoundingBox.Minimum;
		return piece.Skeleton?.Bones?.Length > 1 && size.Z < 0.001f && size.X > 5f && size.Y > 5f;
	}

	/// <summary>Loads the chosen target away from the window, then hands it to <paramref name="then"/> on the window's thread.</summary>
	private async Task WithTarget(string doing, Action<SceneItem, CutsceneActorSummary, TargetItem, string> then)
	{
		var a = SelectedActor;
		var scene = currentScene;
		if (busy || a == null || scene == null || a.Kind == "Camera") return;
		var chosen = targetPicker.SelectedItem as TargetItem;
		if (chosen?.Form.IsDisposed == true) { RefreshTargets(); return; }
		busy = true;
		UpdateButtons();
		UseWaitCursor = true;
		report.Text = doing;
		try
		{
			string note = "";
			if (chosen == null)
			{
				var own = await Task.Run(() => LoadOwnModel(scene, a));
				if (IsDisposed || scene != currentScene) return;
				chosen = new TargetItem(null, own.Pack, own.Piece);
				note = own.Note;
			}
			if (!await ExploreForm.WhenShown(this) || scene != currentScene) return;
			then(scene, a, chosen, note);
		}
		catch (Exception ex) when (ex is not OutOfMemoryException)
		{
			if (!IsDisposed) report.Text = "Cannot play: " + Lang.T(ex.Message);
		}
		finally
		{
			busy = false;
			if (!IsDisposed) { UseWaitCursor = false; UpdateButtons(); }
		}
	}

	private PreviewForm OwnPreview()
	{
		if (preview == null || preview.IsDisposed)
		{
			preview = new PreviewForm(null) { Width = 1200, Height = 800 };
			ExploreForm.ShowModelPreview(preview, this);
		}
		return preview;
	}

	/// <summary>One actor of the whole scene: posed by its clip when it can be, otherwise moved as one piece.</summary>
	private CutscenePlayer LoadPlayer(SceneItem scene, CutsceneActorSummary a, List<string> notes)
	{
		var own = LoadOwnModel(scene, a, needsBones: false);
		if (own.Note.Contains("stands in")) notes.Add(own.Note);
		var placement = scene.Provider.GetCutscenePlacement(scene.Scene.Name, a.Index);
		try
		{
			var clip = scene.Provider.CreateCutscenePreview(scene.Scene.Name, a.Index, own.Pack, own.Piece);
			if (clip.FaceNote != null) notes.Add($"{a.Clip}: {Lang.T(clip.FaceNote)}");
			return new CutscenePlayer(a.Clip, clip.Pack, clip.Pack.Pieces.Values.First(), clip.Clip.CreateAnimator, placement, own.Scale);
		}
		catch (Exception ex) when (placement != null && ex is (ArgumentException or InvalidDataException or NotSupportedException or InvalidOperationException))
		{
			return new CutscenePlayer(a.Clip, own.Pack, own.Piece, null, placement, own.Scale);
		}
	}

	private async void PlayScene()
	{
		var scene = currentScene;
		var details = currentDetails;
		if (busy || scene == null || details == null) return;
		// people first: the free camera turns round the first actor
		var cast = details.Actors.Where(a => !a.Face && a.Kind != "Camera" && !string.IsNullOrEmpty(a.Model))
			.OrderBy(a => a.Kind is "Man" or "Woman" ? 0 : 1).ToList();
		busy = true;
		UpdateButtons();
		var players = new List<CutscenePlayer>();
		var notes = new List<string>();
		try
		{
			var timeline = await Task.Run(() => scene.Provider.ReadCutsceneTimeline(scene.Scene.Name));
			for (int i = 0; i < cast.Count; i++)
			{
				if (IsDisposed || scene != currentScene) return;
				var a = cast[i];
				report.Text = $"Opening {scene.Scene.Name}: {i + 1} of {cast.Count}, {a.Clip}...";
				try { players.Add(await Task.Run(() => LoadPlayer(scene, a, notes))); }
				catch (Exception ex) when (ex is not OutOfMemoryException) { notes.Add($"{a.Clip} is not shown: {Lang.T(ex.Message)}"); }
			}
			if (!await ExploreForm.WhenShown(this) || scene != currentScene) return;
			var form = OwnPreview();
			form.PlayScene(scene.Scene.Name, timeline, players, scene.Manager, problem =>
				BeginInvoke(() => { if (scene == currentScene) { playNote += "\r\n" + problem; ShowNotes(); } }));
			form.Text = scene.Scene.Name;
			playNote = $"Playing {scene.Scene.Name}: {players.Count} of {cast.Count} actors, {Lang.T(timeline.Note)}, {timeline.Duration:0.0} s.\r\n"
				+ string.Join("\r\n", notes.Distinct());
			soundNote = sceneryNote = "";
			ShowNotes();
			LoadSubtitles(scene, form);
			LoadSound(scene, form);
			LoadScenery(scene, form);
		}
		catch (Exception ex) when (ex is not OutOfMemoryException)
		{
			if (!IsDisposed) report.Text = "Cannot play the scene: " + Lang.T(ex.Message);
		}
		finally
		{
			busy = false;
			if (!IsDisposed) UpdateButtons();
		}
	}

	/// <summary>What was opened, then how the sound and the scenery are going.</summary>
	private void ShowNotes() => report.Text = string.Join("\r\n", new[] { playNote.TrimEnd(), soundNote, sceneryNote }.Where(x => !string.IsNullOrEmpty(x)));

	/// <summary>The lines come on their own: reading them for the first time takes some seconds.</summary>
	private async void LoadSubtitles(SceneItem scene, PreviewForm form)
	{
		long token = form.SceneToken;
		try
		{
			var lines = await Task.Run(() => scene.Provider.ReadCutsceneLines(scene.Scene.Name));
			if (!IsDisposed && !form.IsDisposed) form.SetSubtitles(token, lines);
		}
		catch (Exception ex) when (ex is not OutOfMemoryException) { if (!IsDisposed && scene == currentScene) { playNote += "\r\nNo subtitles: " + Lang.T(ex.Message); ShowNotes(); } }
	}

	/// <summary>The sound joins the picture when it is ready; finding it for the first time takes about a minute.</summary>
	private async void LoadSound(SceneItem scene, PreviewForm form)
	{
		soundLoad?.Cancel();
		var load = soundLoad = new CancellationTokenSource();
		long token = form.SceneToken;
		void Tell(string line) { if (!IsDisposed && !load.IsCancellationRequested && scene == currentScene) { soundNote = line; ShowNotes(); } }
		Tell("Loading the sound (the first time takes a minute or two)...");
		try
		{
			var sound = await Task.Run(() => scene.Provider.ReadCutsceneSound(scene.Scene.Name, load.Token));
			if (IsDisposed || form.IsDisposed || load.IsCancellationRequested) return;
			form.SetSound(token, sound.Samples);
			Tell(sound.Note);
		}
		catch (OperationCanceledException) { }
		catch (Exception ex) when (ex is not OutOfMemoryException) { Tell("No sound: " + ex.Message); }
	}

	/// <summary>Fills the playing scene with the map around it, in the background.</summary>
	private async void LoadScenery(SceneItem scene, PreviewForm form)
	{
		sceneryLoad?.Cancel();
		var load = sceneryLoad = new CancellationTokenSource();
		var cancel = load.Token;
		long token = form.SceneToken;
		void Show(string line) { if (!IsDisposed && !cancel.IsCancellationRequested && scene == currentScene && form.SceneToken == token) { sceneryNote = line; ShowNotes(); } }
		Show("Loading the scenery...");
		try
		{
			await Task.Run(() => form.SetRooms(token, scene.Provider.ReadCutsceneRooms(scene.Scene.Name)));
			string note = await Task.Run(() => scene.Provider.LoadCutsceneScenery(scene.Scene.Name, (entities, done, total) =>
			{
				if (form.IsDisposed || form.SceneToken != token) load.Cancel();
				cancel.ThrowIfCancellationRequested();
				form.AddScenery(token, entities);
				BeginInvoke(() => Show($"Loading the scenery: {done} of {total}..."));
			}, cancel));
			Show(note);
		}
		catch (OperationCanceledException) { }
		catch (Exception ex) when (ex is not OutOfMemoryException) { Show("No scenery: " + ex.Message); }
	}

	private async void Play() => await WithTarget($"Opening {SelectedActor?.Model}...", (scene, a, target, note) =>
	{
		var clip = scene.Provider.CreateCutscenePreview(scene.Scene.Name, a.Index, target.Pack, target.Piece);
		var form = target.Form ?? OwnPreview();
		form.PlayNativeClip(clip, form.FileManager ?? scene.Manager);
		form.Text = $"{a.Clip} - {scene.Scene.Name}";
		report.Text = $"Playing {a.Clip} of {scene.Scene.Name} on {target.Piece.Name}.\r\n" + (string.IsNullOrEmpty(note) ? "" : note + "\r\n") + clip.Report.Replace("\n", "\r\n").Replace("\r\r", "\r");
		if (target.Form != null) form.Activate();
	});

	private string ChooseFolder(string description)
	{
		using var dialog = new FolderBrowserDialog { Description = description, UseDescriptionForTitle = true };
		return dialog.ShowDialog(this) == DialogResult.OK ? dialog.SelectedPath : null;
	}

	private async void Export()
	{
		if (SelectedActor == null || currentScene == null) return;
		string folder = ChooseFolder("Folder for the animated GLB");
		if (folder == null) return;
		await WithTarget("Exporting...", (scene, a, target, _) =>
			RunReport(() => scene.Provider.ExportCutsceneGlb(scene.Scene.Name, a.Index, target.Pack, target.Piece, folder), "Cannot export: "));
	}

	private void ExportCamera()
	{
		var a = SelectedActor;
		if (a == null || currentScene == null) return;
		string folder = ChooseFolder("Folder for the camera glTF");
		if (folder == null) return;
		RunReport(() => currentScene.Provider.ExportCutsceneCamera(currentScene.Scene.Name, a.Index, folder), "Cannot export the camera: ");
	}

	private void RunReport(Func<string> action, string failure)
	{
		try
		{
			Cursor = Cursors.WaitCursor;
			report.Text = action().Replace("\n", "\r\n").Replace("\r\r", "\r");
		}
		catch (Exception ex) when (ex is ArgumentException or InvalidDataException or IOException or NotSupportedException or UnauthorizedAccessException or InvalidOperationException)
		{
			report.Text = failure + Lang.T(ex.Message);
		}
		finally { Cursor = Cursors.Default; }
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing) { ++loadToken; sceneryLoad?.Cancel(); soundLoad?.Cancel(); searchDelay?.Dispose(); }
		base.Dispose(disposing);
	}
}
