using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Vanta.Core.Engine;
using Vanta.Forms.Themes;

namespace Vanta.Forms.Explorer;

/// <summary>
/// Cutscene Viewer: the story cutscenes (searchable), the actors of the chosen one (cast, faces, props, camera cuts),
/// and an explicit target model from an open preview. Play sends the actor's clip, sections joined, to that preview;
/// Export writes the model + clip as an animated GLB, or a camera cut as an animated glTF camera. A prop actor can
/// be opened from the archives by its name.
/// </summary>
public class CutsceneViewerForm : Form
{
	private sealed record SceneItem(ICutsceneProvider Provider, FileManager Manager, CutsceneSummary Scene)
	{
		public override string ToString() => $"{Scene.Name}   ({Scene.Clips} clips, {Scene.Sections} sections)";
	}

	private sealed record TargetItem(PreviewForm Form, PiecePack Pack, Piece Piece)
	{
		public override string ToString() => $"{Piece.Name}  [{Piece.Skeleton?.Bones?.Length ?? 0} bones]  - {Form.Text}";
	}

	private readonly Func<IEnumerable<FileManager>> managers;
	private readonly Func<FileManager, GameArchiveFileInfo, PreviewForm> openModel;
	private readonly TextBox sceneSearch, report;
	private readonly ListBox sceneList;
	private readonly ListView actorList;
	private readonly Label sceneCount;
	private readonly ComboBox targetPicker;
	private readonly Button playButton, exportButton, cameraButton, openModelButton, catalogButton;
	private readonly Timer searchDelay;
	private List<SceneItem> allScenes = new();
	private SceneItem currentScene;
	private CutsceneDetails currentDetails;
	private int loadToken;

	public CutsceneViewerForm(Func<IEnumerable<FileManager>> fileManagers, Func<FileManager, GameArchiveFileInfo, PreviewForm> openModelPreview)
	{
		managers = fileManagers;
		openModel = openModelPreview;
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
		playButton = new Button { Text = "Play on target", AutoSize = true, Enabled = false };
		exportButton = new Button { Text = "Export animated GLB...", AutoSize = true, Enabled = false };
		cameraButton = new Button { Text = "Export camera glTF...", AutoSize = true, Enabled = false };
		openModelButton = new Button { Text = "Open actor model", AutoSize = true, Enabled = false };
		report = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false };
		var actions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
		actions.Controls.AddRange(new Control[] { openModelButton, playButton, exportButton, cameraButton });
		bottom.Controls.Add(new Label { Text = "Target model:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
		bottom.Controls.Add(targetPicker, 1, 0);
		bottom.Controls.Add(refreshTargets, 2, 0);
		bottom.Controls.Add(actions, 0, 1);
		bottom.SetColumnSpan(actions, 3);
		bottom.Controls.Add(report, 0, 2);
		bottom.SetColumnSpan(report, 3);
		split.Panel2.Controls.Add(actorList);
		split.Panel2.Controls.Add(bottom);
		Controls.Add(split);

		searchDelay = new Timer { Interval = 250 };
		searchDelay.Tick += (_, _) => { searchDelay.Stop(); FilterScenes(); };
		sceneSearch.TextChanged += (_, _) => { searchDelay.Stop(); searchDelay.Start(); };
		sceneList.SelectedIndexChanged += (_, _) => { if (sceneList.SelectedItem is SceneItem s) OpenScene(s); };
		actorList.SelectedIndexChanged += (_, _) => UpdateButtons();
		actorList.DoubleClick += (_, _) => Play();
		targetPicker.SelectedIndexChanged += (_, _) => UpdateButtons();
		refreshTargets.Click += (_, _) => RefreshTargets();
		playButton.Click += (_, _) => Play();
		exportButton.Click += (_, _) => Export();
		cameraButton.Click += (_, _) => ExportCamera();
		openModelButton.Click += (_, _) => OpenActorModel();
		catalogButton.Click += (_, _) => ChooseCatalog();
		Activated += (_, _) => RefreshTargets(keepSelection: true);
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
		using var dialog = new OpenFileDialog { Filter = "SixNG cutscene catalog (*.cutscenes.json)|*.cutscenes.json|JSON (*.json)|*.json",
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
		UpdateButtons();
		report.Text = $"Reading {s.Scene.Name} and its {s.Scene.Sections} sections...";
		int token = ++loadToken;
		Task.Run(() => s.Provider.ReadCutscene(s.Scene.Name)).ContinueWith(t =>
		{
			if (IsDisposed || token != loadToken) return;
			BeginInvoke(() =>
			{
				if (IsDisposed || token != loadToken) return;
				if (t.IsFaulted) { report.Text = "Cannot read the cutscene: " + t.Exception?.GetBaseException().Message; return; }
				currentDetails = t.Result;
				var kinds = currentDetails.Actors.GroupBy(a => a.Kind).Select(g => $"{g.Count()} {g.Key.ToLowerInvariant()}");
				report.Text = $"{currentDetails.Name}: {currentDetails.Actors.Count} clips ({string.Join(", ", kinds)}); {currentDetails.Note}.\r\n"
					+ "People play on a ped preview with the body skeleton (Native Peds); props and vehicles on their own model (Open actor model).";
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
				it.SubItems.Add(a.Face ? a.Kind + " face" : a.Kind);
				it.SubItems.Add(a.Model ?? "");
				it.SubItems.Add(a.Duration.ToString("0.00"));
				it.SubItems.Add(a.Bones.ToString());
				it.SubItems.Add(a.Complete ? "yes" : "partial");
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
		var items = Application.OpenForms.OfType<PreviewForm>().Where(f => !f.IsDisposed && f.PiecePack?.Pieces != null)
			.SelectMany(f => f.PiecePack.Pieces.Values.Where(p => p?.Skeleton?.Bones?.Length > 0).Select(p => new TargetItem(f, f.PiecePack, p)))
			.ToList();
		if (keepSelection && previous != null && targetPicker.Items.Count == items.Count
			&& items.Any(i => i.Form == previous.Form && i.Pack == previous.Pack && i.Piece == previous.Piece)) return;
		targetPicker.BeginUpdate();
		try
		{
			targetPicker.Items.Clear();
			targetPicker.Items.AddRange(items.Cast<object>().ToArray());
			var keep = previous == null ? null : items.FirstOrDefault(i => i.Form == previous.Form && i.Piece.Name == previous.Piece.Name);
			if (keep != null) targetPicker.SelectedItem = keep;
			else if (items.Count > 0) targetPicker.SelectedIndex = 0;
		}
		finally { targetPicker.EndUpdate(); }
		UpdateButtons();
	}

	private void UpdateButtons()
	{
		var a = SelectedActor;
		bool target = targetPicker.SelectedItem is TargetItem;
		bool camera = a?.Kind == "Camera";
		playButton.Enabled = exportButton.Enabled = a != null && !camera && target && currentScene != null;
		cameraButton.Enabled = camera && currentScene != null;
		openModelButton.Enabled = a != null && !camera && !string.IsNullOrEmpty(a.Model);
	}

	private void Play()
	{
		var a = SelectedActor;
		if (a == null || currentScene == null || a.Kind == "Camera" || targetPicker.SelectedItem is not TargetItem target) return;
		if (target.Form.IsDisposed) { RefreshTargets(); return; }
		try
		{
			Cursor = Cursors.WaitCursor;
			var preview = currentScene.Provider.CreateCutscenePreview(currentScene.Scene.Name, a.Index, target.Pack, target.Piece);
			target.Form.PlayNativeClip(preview, target.Form.FileManager ?? currentScene.Manager);
			report.Text = $"Playing {a.Clip} of {currentScene.Scene.Name} on {target.Piece.Name}.\r\n" + preview.Report.Replace("\n", "\r\n").Replace("\r\r", "\r");
			target.Form.Activate();
			RefreshTargets(keepSelection: false);
		}
		catch (Exception ex) when (ex is ArgumentException or InvalidDataException or IOException or NotSupportedException or InvalidOperationException)
		{
			report.Text = "Cannot play: " + ex.Message;
		}
		finally { Cursor = Cursors.Default; }
	}

	private string ChooseFolder(string description)
	{
		using var dialog = new FolderBrowserDialog { Description = description, UseDescriptionForTitle = true };
		return dialog.ShowDialog(this) == DialogResult.OK ? dialog.SelectedPath : null;
	}

	private void Export()
	{
		var a = SelectedActor;
		if (a == null || currentScene == null || targetPicker.SelectedItem is not TargetItem target) return;
		string folder = ChooseFolder("Folder for the animated GLB");
		if (folder == null) return;
		RunReport(() => currentScene.Provider.ExportCutsceneGlb(currentScene.Scene.Name, a.Index, target.Pack, target.Piece, folder), "Cannot export: ");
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
			report.Text = failure + ex.Message;
		}
		finally { Cursor = Cursors.Default; }
	}

	private void OpenActorModel()
	{
		var a = SelectedActor;
		if (a == null || currentScene == null || string.IsNullOrEmpty(a.Model)) return;
		var entry = currentScene.Provider.FindModelEntry(a.Model);
		if (entry == null)
		{
			report.Text = $"{a.Model} is not among the named models of the loaded archives. People play on a ped opened in Native Peds.";
			return;
		}
		try
		{
			Cursor = Cursors.WaitCursor;
			var form = openModel?.Invoke(currentScene.Manager, entry);
			if (form == null) { report.Text = $"{a.Model} could not be opened."; return; }
			RefreshTargets();
			var item = targetPicker.Items.OfType<TargetItem>().FirstOrDefault(t => t.Form == form);
			if (item != null) { targetPicker.SelectedItem = item; report.Text = $"{a.Model} opened; press Play on target."; }
			else report.Text = $"{a.Model} opened, but it has no skeleton of its own to animate.";
		}
		catch (Exception ex) when (ex is ArgumentException or InvalidDataException or IOException or NotSupportedException or InvalidOperationException)
		{
			report.Text = "Cannot open the model: " + ex.Message;
		}
		finally { Cursor = Cursors.Default; }
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing) { ++loadToken; searchDelay?.Dispose(); }
		base.Dispose(disposing);
	}
}
