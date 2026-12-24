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
/// Animation Viewer: every clip dictionary of the loaded archives (searchable), the clips of the chosen one
/// (searchable), and an explicit target model taken from an open preview window. Play sends the clip to that
/// preview (play/pause/scrub/speed/loop/bones live there); Export writes the model + clip as an animated GLB.
/// </summary>
public class AnimationViewerForm : Form
{
	private sealed record DictItem(INativeClipProvider Provider, FileManager Manager, GameArchiveFileInfo Entry)
	{
		public override string ToString() => $"{Path.GetFileNameWithoutExtension(Entry.Name)}   ({Entry.Archive?.Name})";
	}

	private sealed record TargetItem(PreviewForm Form, PiecePack Pack, Piece Piece)
	{
		public override string ToString() => $"{Piece.Name}  [{Piece.Skeleton?.Bones?.Length ?? 0} bones]  - {Form.Text}";
	}

	private readonly Func<IEnumerable<FileManager>> managers;
	private readonly TextBox dictSearch, clipSearch, report;
	private readonly ListBox dictList;
	private readonly ListView clipList;
	private readonly Label dictCount, matchLabel;
	private readonly ComboBox targetPicker;
	private readonly Button playButton, exportButton, refreshTargets;
	private readonly Timer searchDelay;
	private List<DictItem> allDicts = new();
	private DictItem currentDict;
	private NativeClipDictionaryInfo currentInfo;
	private int loadToken;

	public AnimationViewerForm(Func<IEnumerable<FileManager>> fileManagers)
	{
		managers = fileManagers;
		Text = "Animation Viewer - Vanta";
		Width = 1100;
		Height = 720;
		StartPosition = FormStartPosition.CenterParent;

		var split = new SplitContainer { Dock = DockStyle.Fill, SplitterDistance = 380 };
		// left: dictionaries
		dictSearch = new TextBox { Dock = DockStyle.Top, PlaceholderText = "Search clip dictionaries..." };
		dictCount = new Label { Dock = DockStyle.Bottom, Height = 20, TextAlign = ContentAlignment.MiddleLeft };
		dictList = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, HorizontalScrollbar = true };
		split.Panel1.Controls.Add(dictList);
		split.Panel1.Controls.Add(dictCount);
		split.Panel1.Controls.Add(dictSearch);

		// right: clips, target, actions, report
		clipSearch = new TextBox { Dock = DockStyle.Top, PlaceholderText = "Search clips..." };
		clipList = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false };
		clipList.Columns.Add("Clip", 300);
		clipList.Columns.Add("Duration (s)", 90, HorizontalAlignment.Right);
		clipList.Columns.Add("Bones", 60, HorizontalAlignment.Right);
		clipList.Columns.Add("Tracks", 60, HorizontalAlignment.Right);
		clipList.Columns.Add("Complete", 70);
		var bottom = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 210, ColumnCount = 4, RowCount = 3 };
		bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
		bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		bottom.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
		bottom.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
		bottom.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
		targetPicker = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
		refreshTargets = new Button { Text = "Refresh", AutoSize = true };
		playButton = new Button { Text = "Play on target", AutoSize = true, Enabled = false };
		exportButton = new Button { Text = "Export animated GLB...", AutoSize = true, Enabled = false };
		matchLabel = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
		report = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false };
		var actions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
		actions.Controls.AddRange(new Control[] { refreshTargets, playButton, exportButton });
		bottom.Controls.Add(new Label { Text = "Target model:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
		bottom.Controls.Add(targetPicker, 1, 0);
		bottom.Controls.Add(actions, 2, 0);
		bottom.SetColumnSpan(actions, 2);
		bottom.Controls.Add(matchLabel, 0, 1);
		bottom.SetColumnSpan(matchLabel, 4);
		bottom.Controls.Add(report, 0, 2);
		bottom.SetColumnSpan(report, 4);
		split.Panel2.Controls.Add(clipList);
		split.Panel2.Controls.Add(clipSearch);
		split.Panel2.Controls.Add(bottom);
		Controls.Add(split);

		searchDelay = new Timer { Interval = 250 };
		searchDelay.Tick += (_, _) => { searchDelay.Stop(); FilterDictionaries(); };
		dictSearch.TextChanged += (_, _) => { searchDelay.Stop(); searchDelay.Start(); };
		dictList.SelectedIndexChanged += (_, _) => { if (dictList.SelectedItem is DictItem d) OpenDictionary(d); };
		clipSearch.TextChanged += (_, _) => FillClips();
		clipList.SelectedIndexChanged += (_, _) => UpdateMatch();
		clipList.DoubleClick += (_, _) => Play();
		targetPicker.SelectedIndexChanged += (_, _) => UpdateMatch();
		refreshTargets.Click += (_, _) => RefreshTargets();
		playButton.Click += (_, _) => Play();
		exportButton.Click += (_, _) => Export();
		Activated += (_, _) => RefreshTargets(keepSelection: true);
		Lang.FollowMessages(report);
		Theme.Apply(this);
		Load += (_, _) => { ReloadDictionaries(); RefreshTargets(); };
	}

	/// <summary>Re-read the dictionary list from the loaded archives.</summary>
	public void ReloadDictionaries()
	{
		allDicts = new List<DictItem>();
		foreach (var fm in managers?.Invoke() ?? Enumerable.Empty<FileManager>())
			if (fm is INativeClipProvider p)
			{
				try { allDicts.AddRange(p.ListClipDictionaries().Select(e => new DictItem(p, fm, e))); }
				catch (Exception ex) { report.Text = ex.Message; }
			}
		FilterDictionaries();
		if (allDicts.Count == 0)
			report.Text = "No clip dictionaries are listed. They come from the game index (the clip dictionary table of anim.rpf); "
				+ "build the game index in the setup window to list the .ycd9 entries.";
	}

	/// <summary>Select and open one dictionary entry (from the Explorer list).</summary>
	public void ShowDictionary(FileManager manager, GameArchiveFileInfo entry)
	{
		if (manager is not INativeClipProvider p) return;
		var item = allDicts.FirstOrDefault(d => ReferenceEquals(d.Entry, entry)) ?? new DictItem(p, manager, entry);
		if (!allDicts.Contains(item)) allDicts.Insert(0, item);
		dictSearch.Text = "";
		FilterDictionaries();
		dictList.SelectedItem = item;
		if (!ReferenceEquals(dictList.SelectedItem, item)) OpenDictionary(item);
	}

	private void FilterDictionaries()
	{
		string q = dictSearch.Text.Trim();
		var shown = string.IsNullOrEmpty(q) ? allDicts
			: allDicts.Where(d => d.Entry.Name.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
		dictList.BeginUpdate();
		try
		{
			dictList.Items.Clear();
			dictList.Items.AddRange(shown.Cast<object>().ToArray());
			if (currentDict != null && shown.Contains(currentDict)) dictList.SelectedItem = currentDict;
		}
		finally { dictList.EndUpdate(); }
		dictCount.Text = $"{shown.Count} of {allDicts.Count} dictionaries";
	}

	private void OpenDictionary(DictItem d)
	{
		if (ReferenceEquals(d, currentDict) && currentInfo != null) return;
		currentDict = d;
		currentInfo = null;
		clipList.Items.Clear();
		report.Text = $"Reading {d.Entry.Name}...";
		int token = ++loadToken;
		Task.Run(() => d.Provider.ReadClipDictionary(d.Entry)).ContinueWith(t =>
		{
			if (IsDisposed || token != loadToken) return;
			BeginInvoke(() =>
			{
				if (IsDisposed || token != loadToken) return;
				if (t.IsFaulted) { report.Text = "Cannot read the dictionary: " + t.Exception?.GetBaseException().Message; return; }
				currentInfo = t.Result;
				int incomplete = currentInfo.Clips.Count(c => !c.Complete);
				report.Text = $"{currentInfo.Name}: {currentInfo.Clips.Count} clips ({currentInfo.Source})"
					+ (incomplete > 0 ? $"\r\n{incomplete} clips have windows in other section dictionaries (only the loaded part plays)" : "");
				FillClips();
			});
		});
	}

	private void FillClips()
	{
		clipList.BeginUpdate();
		try
		{
			clipList.Items.Clear();
			if (currentInfo == null) return;
			string q = clipSearch.Text.Trim();
			foreach (var c in currentInfo.Clips)
			{
				if (q.Length > 0 && !c.Name.Contains(q, StringComparison.OrdinalIgnoreCase) && !$"{c.Hash:x8}".Contains(q, StringComparison.OrdinalIgnoreCase)) continue;
				var it = new ListViewItem(c.Name.Length > 0 ? c.Name : $"0x{c.Hash:x8}") { Tag = c };
				it.SubItems.Add(c.Duration.ToString("0.00"));
				it.SubItems.Add(c.Bones.ToString());
				it.SubItems.Add(c.Tracks.ToString());
				it.SubItems.Add(Lang.T(c.Complete ? "yes" : "partial"));
				clipList.Items.Add(it);
			}
		}
		finally { clipList.EndUpdate(); }
		UpdateMatch();
	}

	private NativeClipSummary SelectedClip => clipList.SelectedItems.Count > 0 ? clipList.SelectedItems[0].Tag as NativeClipSummary : null;

	private void RefreshTargets(bool keepSelection = false)
	{
		var previous = targetPicker.SelectedItem as TargetItem;
		var items = Application.OpenForms.OfType<PreviewForm>().Where(f => !f.IsDisposed && f.PiecePack?.Pieces != null)
			.SelectMany(f => f.PiecePack.Pieces.Values.Where(p => p?.Skeleton?.Bones?.Length > 0).Select(p => new TargetItem(f, f.PiecePack, p)))
			.ToList();
		if (keepSelection && previous != null && items.Any(i => i.Form == previous.Form && i.Pack == previous.Pack && i.Piece == previous.Piece)
			&& targetPicker.Items.Count == items.Count) return;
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
		UpdateMatch();
	}

	private void UpdateMatch()
	{
		var clip = SelectedClip;
		var target = targetPicker.SelectedItem as TargetItem;
		playButton.Enabled = exportButton.Enabled = clip != null && target != null && currentDict != null;
		if (targetPicker.Items.Count == 0) { matchLabel.Text = "Open a model with a skeleton (Explorer preview), then press Refresh."; return; }
		if (clip == null || target == null || currentDict == null) { matchLabel.Text = ""; return; }
		try
		{
			var m = currentDict.Provider.MatchClip(currentDict.Entry, clip.Index, target.Piece);
			matchLabel.Text = $"{m.MatchedBones}/{m.ClipBones} animated bones found in {target.Piece.Name} ({m.SkeletonBones} bones): {m.Note}";
		}
		catch (Exception ex) { matchLabel.Text = ex.Message; }
	}

	private void Play()
	{
		var clip = SelectedClip;
		if (clip == null || currentDict == null || targetPicker.SelectedItem is not TargetItem target) return;
		if (target.Form.IsDisposed) { RefreshTargets(); return; }
		try
		{
			Cursor = Cursors.WaitCursor;
			var preview = currentDict.Provider.CreateNativePreview(currentDict.Entry, clip.Index, target.Pack, target.Piece);
			target.Form.PlayNativeClip(preview, target.Form.FileManager ?? currentDict.Manager);
			report.Text = $"Playing {clip.Name} on {target.Piece.Name}.\r\n" + preview.Report.Replace("\n", "\r\n").Replace("\r\r", "\r");
			target.Form.Activate();
			RefreshTargets(keepSelection: false);
		}
		catch (Exception ex) when (ex is ArgumentException or InvalidDataException or IOException or NotSupportedException or InvalidOperationException)
		{
			report.Text = "Cannot play: " + Lang.T(ex.Message);
		}
		finally { Cursor = Cursors.Default; }
	}

	private void Export()
	{
		var clip = SelectedClip;
		if (clip == null || currentDict == null || targetPicker.SelectedItem is not TargetItem target) return;
		using var dialog = new FolderBrowserDialog { Description = "Folder for the animated GLB", UseDescriptionForTitle = true };
		if (dialog.ShowDialog(this) != DialogResult.OK) return;
		try
		{
			Cursor = Cursors.WaitCursor;
			report.Text = currentDict.Provider.ExportAnimatedGlb(currentDict.Entry, clip.Index, target.Pack, target.Piece, dialog.SelectedPath)
				.Replace("\n", "\r\n").Replace("\r\r", "\r");
		}
		catch (Exception ex) when (ex is ArgumentException or InvalidDataException or IOException or NotSupportedException or UnauthorizedAccessException or InvalidOperationException)
		{
			report.Text = "Cannot export: " + Lang.T(ex.Message);
		}
		finally { Cursor = Cursors.Default; }
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing) { ++loadToken; searchDelay?.Dispose(); }
		base.Dispose(disposing);
	}
}
