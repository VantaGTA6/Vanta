using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Vanta.Core.Engine;
using Vanta.Forms.Themes;

namespace Vanta.Forms.Explorer;

/// <summary>The game's videos: what each one is, and saving them as Bink files.</summary>
public sealed class VideoForm : Form
{
	readonly IVideoProvider _provider;
	readonly ListView _list = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HideSelection = false };
	readonly Button _save = new() { Text = "Save selected...", AutoSize = true };
	readonly Button _saveAll = new() { Text = "Save all...", AutoSize = true };
	readonly Button _stop = new() { Text = "Stop", AutoSize = true };
	readonly ProgressBar _bar = new() { Width = 220, Maximum = 1000, Visible = false };
	readonly Label _note = new() { AutoSize = true, Margin = new Padding(12, 7, 3, 0), Text = "Vanta saves the videos as they are (Bink 2) and does not play them." };
	readonly Label _status = new() { Dock = DockStyle.Bottom, AutoSize = false, Height = 20, TextAlign = ContentAlignment.MiddleLeft };
	CancellationTokenSource _cancel;
	int _sort = 3;
	bool _down = true;

	public VideoForm(IVideoProvider provider)
	{
		_provider = provider;
		Text = "Videos - Vanta";
		Width = 1000; Height = 650;
		StartPosition = FormStartPosition.CenterParent;
		foreach (var (title, width, right) in new[] { ("Name", 270, false), ("Size", 100, false), ("Frames/s", 75, true), ("Length", 80, true), ("MB", 80, true), ("Sound", 260, false), ("Format", 70, false) })
			_list.Columns.Add(title, width, right ? HorizontalAlignment.Right : HorizontalAlignment.Left);
		var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(2) };
		bar.Controls.AddRange(new Control[] { _save, _saveAll, _stop, _bar, _note });
		Controls.Add(_list);
		Controls.Add(bar);
		Controls.Add(_status);
		_list.SelectedIndexChanged += (_, _) => UpdateButtons();
		_list.ColumnClick += (_, e) => { _down = _sort == e.Column ? !_down : e.Column is 1 or 3 or 4; _sort = e.Column; Sort(); };
		_list.DoubleClick += async (_, _) => await Save(Selected());
		_save.Click += async (_, _) => await Save(Selected());
		_saveAll.Click += async (_, _) => await Save(_list.Items.Cast<ListViewItem>().Select(i => (VideoItem)i.Tag).ToList());
		_stop.Click += (_, _) => _cancel?.Cancel();
		FormClosing += (_, _) => _cancel?.Cancel();
		Theme.Apply(this);
		UpdateButtons();
	}

	List<VideoItem> Selected() => _list.SelectedItems.Cast<ListViewItem>().Select(i => (VideoItem)i.Tag).ToList();

	protected override async void OnShown(EventArgs e)
	{
		base.OnShown(e);
		if (_provider.VideosUnavailableReason is string why) { _status.Text = "Unavailable: " + why; return; }
		_status.Text = "Listing videos...";
		try
		{
			var videos = await Task.Run(() => _provider.Videos());
			if (IsDisposed) return;
			foreach (var v in videos)
				_list.Items.Add(new ListViewItem(new[]
				{
					v.Name, $"{v.Width} x {v.Height}", v.FrameRate.ToString("0.##", CultureInfo.InvariantCulture), v.Length.ToString(v.Length.TotalHours >= 1 ? @"h\:mm\:ss" : @"m\:ss"),
					(v.Size / 1048576.0).ToString("0.0", CultureInfo.InvariantCulture),
					Lang.T(v.Sound.Count == 0 ? "no sound" : $"{v.Sound.Count} {(v.Sound.Count == 1 ? "track" : "tracks")}, {v.Sound[0].SampleRate} Hz{(v.Sound.All(s => s.Stereo) ? ", stereo" : v.Sound.Any(s => s.Stereo) ? ", stereo and mono" : ", mono")}"), v.Format,
				}) { Tag = v });
			Sort();
			_status.Text = $"{videos.Count} videos, {TimeSpan.FromSeconds(videos.Sum(v => v.Length.TotalSeconds)):h\\:mm\\:ss} in all, {videos.Sum(v => v.Size) / 1073741824.0:0.0} GB";
		}
		catch (Exception ex) { if (!IsDisposed) _status.Text = "Failed: " + ex.Message; }
		UpdateButtons();
	}

	void Sort()
	{
		IComparable Key(VideoItem v) => _sort switch { 1 => (long)v.Width * v.Height, 2 => v.FrameRate, 3 => v.Length, 4 => v.Size, 5 => v.Sound.Count, 6 => v.Format, _ => v.Offset };
		var items = _list.Items.Cast<ListViewItem>();
		var sorted = (_down ? items.OrderByDescending(i => Key((VideoItem)i.Tag)) : items.OrderBy(i => Key((VideoItem)i.Tag))).ToArray();
		_list.BeginUpdate();
		_list.Items.Clear();
		_list.Items.AddRange(sorted);
		_list.EndUpdate();
	}

	async Task Save(List<VideoItem> videos)
	{
		if (videos.Count == 0 || _cancel != null) return;
		Func<VideoItem, string> path;
		if (videos.Count == 1)
		{
			using var dialog = new SaveFileDialog { Filter = "Bink video|*.bk2;*.bik", FileName = videos[0].Name };
			if (dialog.ShowDialog(this) != DialogResult.OK) return;
			string file = dialog.FileName;
			path = _ => file;
		}
		else
		{
			using var dialog = new FolderBrowserDialog { Description = $"Folder for {videos.Count} videos ({videos.Sum(v => v.Size) / 1073741824.0:0.0} GB)", UseDescriptionForTitle = true };
			if (dialog.ShowDialog(this) != DialogResult.OK) return;
			string folder = dialog.SelectedPath;
			path = v => Path.Combine(folder, v.Name);
		}
		_cancel = new CancellationTokenSource();
		UpdateButtons();
		long total = videos.Sum(v => v.Size), before = 0;
		int done = 0;
		var clock = System.Diagnostics.Stopwatch.StartNew();
		try
		{
			foreach (var v in videos)
			{
				_status.Text = $"Saving {v.Name} ({done + 1} of {videos.Count})...";
				var token = _cancel.Token;
				await Task.Run(() => _provider.SaveVideo(v, path(v), (n, _) =>
				{
					if (clock.ElapsedMilliseconds < 100 || !IsHandleCreated) return;
					clock.Restart();
					int permille = (int)((before + n) * 1000 / total);
					BeginInvoke(() => { if (!IsDisposed) _bar.Value = permille; });
				}, token), token);
				before += v.Size;
				done++;
			}
			_status.Text = videos.Count == 1 ? "Saved " + path(videos[0]) : $"{done} videos saved in {Path.GetDirectoryName(path(videos[0]))}";
		}
		catch (OperationCanceledException) { if (!IsDisposed) _status.Text = $"Stopped: {done} of {videos.Count} saved"; }
		catch (Exception ex) { if (!IsDisposed) _status.Text = $"Failed after {done} of {videos.Count}: {ex.Message}"; }
		_cancel.Dispose();
		_cancel = null;
		if (IsDisposed) return;
		_bar.Value = 0;
		UpdateButtons();
	}

	void UpdateButtons()
	{
		_bar.Visible = _cancel != null;
		_save.Enabled = _cancel == null && _list.SelectedItems.Count > 0;
		_saveAll.Enabled = _cancel == null && _list.Items.Count > 0;
		_stop.Enabled = _cancel != null;
	}
}
