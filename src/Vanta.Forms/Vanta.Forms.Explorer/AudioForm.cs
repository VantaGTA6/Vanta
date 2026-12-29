using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Media;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Vanta.Core.Engine;
using Vanta.Forms.Themes;
using Vanta.Forms.Utilities;

namespace Vanta.Forms.Explorer;

/// <summary>
/// Audio panel: the sounds of an audio pack with codec, length and whether Vanta can decode them; play/stop, a waveform,
/// and export (WAV, Ogg Opus, or the lossless/raw formats the game plugin offers for sounds it cannot decode).
/// With <see cref="ShowSpeech"/> it also has what is said in the missions, to be found by its text.
/// </summary>
public class AudioForm : Form
{
	readonly Func<string, AudioPack> _openFile;
	readonly ListView _list = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HideSelection = false, MultiSelect = true };
	readonly WaveformPanel _wave = new WaveformPanel { Dock = DockStyle.Fill };
	readonly ToolStripButton _play = new ToolStripButton("Play") { Enabled = false };
	readonly ToolStripButton _stop = new ToolStripButton("Stop") { Enabled = false };
	readonly ToolStripButton _exportWav = new ToolStripButton("Export WAV...") { Enabled = false };
	readonly ToolStripButton _exportOgg = new ToolStripButton("Export Ogg...") { Enabled = false };
	readonly ToolStripButton _exportOther = new ToolStripButton("Export other...") { Enabled = false };
	readonly ToolStripButton _exportAll = new ToolStripButton("Export all...") { Enabled = false };
	readonly ToolStripButton _cancel = new ToolStripButton("Cancel") { Visible = false };
	readonly ToolStripButton _speechMode = new ToolStripButton("Speech") { ToolTipText = "What is said in the missions, with its text" };
	readonly ToolStripButton _bankMode = new ToolStripButton("Banks") { ToolTipText = "Every sound of the game, by audio bank" };
	readonly ToolStrip _tools = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden };
	readonly SplitContainer _split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, FixedPanel = FixedPanel.Panel2 };
	readonly ToolStripStatusLabel _status = new ToolStripStatusLabel { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
	readonly System.Windows.Forms.Timer _timer = new System.Windows.Forms.Timer { Interval = 40 };
	readonly Stopwatch _clock = new Stopwatch();
	List<Audio> _audios = new List<Audio>();
	AudioSamples _samples;
	Audio _sound;
	bool _playWhenReady;
	ISpeechProvider _speech;
	SpeechPanel _lines;
	Splitter _bankSplitter;
	SearchList _bankList;
	string _bankStatus = "", _speechStatus = "";
	CancellationTokenSource _reading, _exporting;
	SoundPlayer _player;
	MemoryStream _playing;
	int _decodeId, _loadId;

	/// <summary>Shows a list of the game's banks at the left; choosing one loads it in the background.</summary>
	public void ShowBanks(IReadOnlyList<GameArchiveFileInfo> banks, Func<GameArchiveFileInfo, AudioPack> load)
	{
		var list = new SearchList("Search audio banks", ("Bank", 210), ("Size", 80));
		list.SetItems(banks.Select(b => (new[] { b.Name, $"{b.Size / 1024.0:N0} KB" }, (object)b)).ToList());
		list.Picked += async tag =>
		{
			var bank = (GameArchiveFileInfo)tag;
			int id = ++_loadId;
			_status.Text = $"Reading {bank.Name}...";
			try
			{
				var pack = await Task.Run(() => load(bank));
				if (id != _loadId || IsDisposed) return;
				if (pack == null) _status.Text = $"{bank.Name}: not an audio bank Vanta can read.";
				else LoadPack(pack, bank.Name);
			}
			catch (Exception ex) when (ex is not OutOfMemoryException)
			{
				if (id == _loadId && !IsDisposed) _status.Text = $"{bank.Name}: {ex.Message}";
			}
		};
		Controls.Add(_bankSplitter = new Splitter { Dock = DockStyle.Left, Width = 4 });
		Controls.Add(_bankList = list);
		Theme.Apply(this);
		_status.Text = banks.Count > 0 ? $"{banks.Count} audio banks. Choose one on the left." : "No audio banks in the index. Open an audio bank (.awc).";
	}

	/// <summary>Adds the lines of the missions beside the banks, and opens on them.</summary>
	public void ShowSpeech(ISpeechProvider provider)
	{
		_speech = provider;
		_lines = new SpeechPanel { Visible = false };
		_lines.SelectionChanged += SpeechChosen;
		_lines.Activated += () => { if (_sound != null) Play(); else _playWhenReady = _lines.Selected is [{ HasSound: true }]; };
		_lines.Filtered += () => { if (_lines.Total > 0) SetSpeechStatus($"{_lines.Shown.Count:N0} of {_lines.Total:N0} lines"); UpdateExports(); };
		_split.Panel1.Controls.Add(_lines);
		_tools.Items.Insert(0, _speechMode);
		_tools.Items.Insert(1, _bankMode);
		_tools.Items.Insert(2, new ToolStripSeparator());
		_speechMode.Click += (_, _) => SetMode(true);
		_bankMode.Click += (_, _) => SetMode(false);
		Theme.Apply(this);
		SetMode(true);
	}

	bool SpeechShown => _speechMode.Checked;

	void SetMode(bool speech)
	{
		if (speech && !SpeechShown) _bankStatus = _status.Text;
		_speechMode.Checked = speech;
		_bankMode.Checked = !speech;
		_lines.Visible = speech;
		_list.Visible = !speech;
		if (_bankList != null) _bankList.Visible = _bankSplitter.Visible = !speech;
		_status.Text = speech ? _speechStatus : _bankStatus;
		StopPlayback();
		if (speech) { SpeechChosen(); ReadSpeech(); }
		else SelectionChanged();
	}

	void SetSpeechStatus(string text)
	{
		_speechStatus = text;
		if (SpeechShown) _status.Text = text;
	}

	async void ReadSpeech()
	{
		if (_reading != null || _lines.Total > 0) return;
		_reading = new CancellationTokenSource();
		var token = _reading.Token;
		SetSpeechStatus("Reading what is said in the missions...");
		string doing = null;
		int percent = -1;
		void Progress(string what, float part)
		{
			int now = (int)(part * 100f);
			if (token.IsCancellationRequested || (what == doing && now == percent)) return;
			(doing, percent) = (what, now);
			try { BeginInvoke(() => { if (!IsDisposed && _lines.Total == 0) SetSpeechStatus($"{what} {now}%"); }); }
			catch (InvalidOperationException) { } // the window is gone
		}
		try
		{
			var lines = await Task.Run(() => _speech.ReadSpeech(Progress, token), token);
			if (!IsDisposed) _lines.SetLines(lines);
		}
		catch (OperationCanceledException) { }
		catch (Exception ex) when (ex is not OutOfMemoryException) { if (!IsDisposed) SetSpeechStatus("Failed: " + ex.Message); }
		_reading = null;
	}

	/// <summary>Reads the sound of the chosen line, away from the window.</summary>
	async void SpeechChosen()
	{
		if (!SpeechShown) return;
		var chosen = _lines.Selected;
		var line = chosen.Count == 1 ? chosen[0] : null;
		_playWhenReady = false;
		ShowSound(null, line == null ? "" : line.HasSound ? "Decoding..." : "The files have no sound of its own for this line. What is said in a cutscene plays in Cutscenes.");
		UpdateExports();
		if (line is not { HasSound: true }) return;
		int id = _decodeId;
		try
		{
			var sound = await Task.Run(() => _speech.LoadSpeech(line));
			if (IsDisposed || id != _decodeId) return;
			bool play = _playWhenReady;
			ShowSound(sound, sound == null ? "Could not decode" : null);
			if (play) Play();
		}
		catch (Exception ex) when (ex is not OutOfMemoryException)
		{
			if (!IsDisposed && id == _decodeId) ShowSound(null, ex.Message);
		}
	}

	public AudioForm(Func<string, AudioPack> openFile = null)
	{
		_openFile = openFile;
		Text = "Audio - Vanta Explorer";
		Size = new Size(980, 620);
		StartPosition = FormStartPosition.CenterParent;
		var tools = _tools;
		if (openFile != null)
		{
			var open = new ToolStripButton("Open...");
			open.Click += (_, _) => OpenFile();
			tools.Items.Add(open);
			tools.Items.Add(new ToolStripSeparator());
		}
		tools.Items.AddRange(new ToolStripItem[] { _play, _stop, new ToolStripSeparator(), _exportWav, _exportOgg, _exportOther, _exportAll, _cancel });
		_list.Columns.Add("Name", 300);
		_list.Columns.Add("Codec", 130);
		_list.Columns.Add("Ch", 40);
		_list.Columns.Add("Rate", 60);
		_list.Columns.Add("Length", 70);
		_list.Columns.Add("Status", 340);
		_list.SelectedIndexChanged += (_, _) => SelectionChanged();
		_list.DoubleClick += (_, _) => Play();
		var split = _split;
		split.Panel1.Controls.Add(_list);
		split.Panel2.Controls.Add(_wave);
		var bar = new StatusStrip();
		bar.Items.Add(_status);
		Controls.Add(split);
		split.SplitterDistance = Math.Max(split.Panel1MinSize, split.Height - 150); // the drawing keeps its height, the list gets the rest
		Controls.Add(tools);
		Controls.Add(bar);
		_play.Click += (_, _) => Play();
		_stop.Click += (_, _) => StopPlayback();
		_exportWav.Click += (_, _) => ExportSelected("wav");
		_exportOgg.Click += (_, _) => ExportSelected("ogg");
		_exportOther.Click += (_, _) => ExportSelected(null);
		_exportAll.Click += (_, _) => ExportAll();
		_timer.Tick += (_, _) => TickPlayhead();
		_cancel.Click += (_, _) => _exporting?.Cancel();
		FormClosed += (_, _) => { StopPlayback(); _reading?.Cancel(); _exporting?.Cancel(); };
		Theme.Apply(this);
		_status.Text = openFile != null ? "Open an audio bank (.awc) or double-click one in the Explorer." : "";
	}

	public void LoadPack(AudioPack pack, string title)
	{
		StopPlayback();
		Text = $"{title} - Audio - Vanta Explorer";
		_audios = pack?.Audios.Values.ToList() ?? new List<Audio>();
		_list.BeginUpdate();
		_list.Items.Clear();
		foreach (var a in _audios)
		{
			var it = new ListViewItem(a.Name ?? "");
			it.SubItems.Add(a.Codec);
			it.SubItems.Add(a.Channels > 0 ? a.Channels.ToString() : "");
			it.SubItems.Add(a.SampleRate > 0 ? a.SampleRate.ToString() : "");
			it.SubItems.Add(a.Duration > 0 ? TimeSpan.FromSeconds(a.Duration).ToString(@"m\:ss\.ff") : "");
			it.SubItems.Add(a.Unsupported ?? (a.CanPlay ? "playable" : "not decoded"));
			if (a.Unsupported != null) it.ForeColor = Color.DarkOrange;
			it.Tag = a;
			_list.Items.Add(it);
		}
		_list.EndUpdate();
		int playable = _audios.Count(a => a.CanPlay);
		_status.Text = $"{_audios.Count} sound(s), {playable} playable, {_audios.Count - playable} not decodable by Vanta (exportable raw or lossless).";
		UpdateExports();
		if (_list.Items.Count > 0) _list.Items[0].Selected = true;
	}

	void OpenFile()
	{
		using var dlg = new OpenFileDialog { Filter = "Audio banks (*.awc)|*.awc|All files (*.*)|*.*" };
		if (dlg.ShowDialog(this) != DialogResult.OK) return;
		try
		{
			var pack = _openFile(dlg.FileName);
			if (pack == null)
			{
				MessageBoxEx.Show(this, "Not an audio bank this game plugin can read.");
				return;
			}
			LoadPack(pack, Path.GetFileName(dlg.FileName));
		}
		catch (Exception ex)
		{
			MessageBoxEx.Show(this, ex.Message);
		}
	}

	List<Audio> Selected() => _list.SelectedItems.Cast<ListViewItem>().Select(i => (Audio)i.Tag).ToList();

	void SelectionChanged()
	{
		if (SpeechShown) return;
		var sel = Selected();
		UpdateExports();
		ShowSound(sel.Count == 1 ? sel[0] : null, "");
	}

	void UpdateExports()
	{
		bool free = _exporting == null;
		if (SpeechShown)
		{
			_exportWav.Enabled = _exportOgg.Enabled = free && _lines.Selected.Any(l => l.HasSound);
			_exportOther.Enabled = false;
			_exportAll.Enabled = free && _lines.Shown.Any(l => l.HasSound);
			return;
		}
		var sel = Selected();
		_exportWav.Enabled = free && sel.Any(x => x.ExportFormats.Contains("wav"));
		_exportOgg.Enabled = free && sel.Any(x => x.ExportFormats.Contains("ogg"));
		_exportOther.Enabled = free && sel.Any(x => x.ExportFormats.Any(f => f != "wav" && f != "ogg"));
		_exportAll.Enabled = free && _audios.Count > 0;
	}

	/// <summary>Makes a sound the one to play, and decodes it for the drawing; <paramref name="message"/> says why there is none.</summary>
	void ShowSound(Audio a, string message)
	{
		int id = ++_decodeId;
		_sound = a;
		_samples = null;
		_play.Enabled = a?.CanPlay == true;
		_wave.SetSamples(null, Lang.T(a == null ? message : a.Unsupported ?? (a.CanPlay ? "Decoding..." : "Not decoded")));
		if (a == null || !a.CanPlay) return;
		Task.Run(() =>
		{
			try { return (a.Decode(), (string)null); }
			catch (Exception ex) { return ((AudioSamples)null, ex.Message); }
		}).ContinueWith(t =>
		{
			if (IsDisposed || id != _decodeId) return;
			var (s, err) = t.Result;
			_samples = s;
			_wave.SetSamples(s, err ?? (s == null ? Lang.T("Could not decode") : null));
			if (err != null) _status.Text = "Decode failed: " + err;
		}, TaskScheduler.FromCurrentSynchronizationContext());
	}

	void Play()
	{
		if (_sound?.CanPlay != true) return;
		var s = _samples ?? _sound.Decode();
		if (s == null || s.Samples.Length == 0) return;
		_samples = s;
		StopPlayback();
		_playing = new MemoryStream(s.ToWav());
		_player = new SoundPlayer(_playing);
		_player.Play();
		_clock.Restart();
		_timer.Start();
		_stop.Enabled = true;
	}

	internal void StopPlayback()
	{
		_timer.Stop();
		_clock.Reset();
		_player?.Stop();
		_player?.Dispose();
		_player = null;
		_playing?.Dispose();
		_playing = null;
		_stop.Enabled = false;
		_wave.Playhead = -1;
	}

	void TickPlayhead()
	{
		if (_samples == null || _samples.SampleRate == 0) return;
		double len = (double)_samples.Frames / _samples.SampleRate;
		double t = _clock.Elapsed.TotalSeconds;
		if (t >= len)
		{
			StopPlayback();
			return;
		}
		_wave.Playhead = (float)(t / len);
	}

	static string Filter(string fmt) => fmt switch
	{
		"wav" => "WAV audio (*.wav)|*.wav",
		"ogg" => "Ogg Opus (*.ogg)|*.ogg",
		"xma" => "XMA2 in RIFF (*.xma)|*.xma",
		_ => $"{fmt.ToUpperInvariant()} file (*.{fmt})|*.{fmt}",
	};

	static string SafeName(string name)
	{
		foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
		return name.Replace(' ', '_');
	}

	/// <summary>Exports the selection in <paramref name="format"/>, or (null) in each sound's first format other than wav/ogg.</summary>
	void ExportSelected(string format)
	{
		if (SpeechShown)
		{
			var lines = _lines.Selected.Where(l => l.HasSound).ToList();
			if (lines.Count > 1) { ExportTo(lines.Select(l => (Func<Audio>)(() => _speech.LoadSpeech(l))).ToList(), format); return; }
			if (_sound != null) ExportOne(_sound, format);
			return;
		}
		var sel = Selected().Where(a => format == null ? a.ExportFormats.Any(f => f != "wav" && f != "ogg") : a.ExportFormats.Contains(format)).ToList();
		if (sel.Count == 0) return;
		if (sel.Count == 1) ExportOne(sel[0], format);
		else ExportTo(sel.Select(a => (Func<Audio>)(() => a)).ToList(), format);
	}

	void ExportOne(Audio a, string format)
	{
		string fmt = format ?? a.ExportFormats.First(f => f != "wav" && f != "ogg");
		using var dlg = new SaveFileDialog { Filter = Filter(fmt), FileName = SafeName(a.Name) + "." + fmt };
		if (dlg.ShowDialog(this) == DialogResult.OK) WriteOne(a, fmt, dlg.FileName);
	}

	void ExportAll() => ExportTo(SpeechShown ? _lines.Shown.Where(l => l.HasSound).Select(l => (Func<Audio>)(() => _speech.LoadSpeech(l))).ToList()
		: _audios.Select(a => (Func<Audio>)(() => a)).ToList(), null, preferOgg: true);

	/// <summary>Writes the sounds to a folder, away from the window.</summary>
	async void ExportTo(List<Func<Audio>> audios, string format, bool preferOgg = false)
	{
		if (_exporting != null) return;
		using var dlg = new FolderBrowserDialog { Description = Lang.T($"Export {audios.Count:N0} sounds to a folder"), UseDescriptionForTitle = true };
		if (dlg.ShowDialog(this) != DialogResult.OK) return;
		string folder = dlg.SelectedPath;
		int ok = 0, failed = 0;
		_exporting = new CancellationTokenSource();
		var token = _exporting.Token;
		_cancel.Visible = true;
		UpdateExports();
		var clock = Stopwatch.StartNew();
		try
		{
			await Task.Run(() =>
			{
				foreach (var load in audios)
				{
					token.ThrowIfCancellationRequested();
					try
					{
						var a = load();
						string fmt = a == null ? null : format
							?? (preferOgg && a.ExportFormats.Contains("ogg") ? "ogg" : a.ExportFormats.FirstOrDefault(f => preferOgg || (f != "wav" && f != "ogg")));
						if (a != null && fmt == null) continue;
						if (a?.Export(fmt) is not { } bytes) { failed++; continue; }
						File.WriteAllBytes(Path.Combine(folder, SafeName(a.Name) + "." + fmt), bytes);
						ok++;
					}
					catch (Exception ex) when (ex is not OutOfMemoryException) { failed++; }
					if (clock.ElapsedMilliseconds < 200) continue;
					clock.Restart();
					string now = $"Exporting: {ok + failed:N0} of {audios.Count:N0}";
					BeginInvoke(() => { if (_exporting != null && !IsDisposed) _status.Text = now; });
				}
			}, token);
		}
		catch (Exception ex) when (ex is OperationCanceledException or InvalidOperationException) { }
		_exporting = null;
		if (IsDisposed) return;
		_cancel.Visible = false;
		UpdateExports();
		_status.Text = $"Exported {ok} file(s) to {folder}" + (failed > 0 ? $", {failed} failed" : "");
	}

	bool WriteOne(Audio a, string fmt, string path)
	{
		try
		{
			var bytes = a.Export(fmt);
			if (bytes == null)
			{
				MessageBoxEx.Show(this, $"{a.Name}: cannot export as {fmt}.");
				return false;
			}
			File.WriteAllBytes(path, bytes);
			_status.Text = "Saved " + path;
			return true;
		}
		catch (Exception ex)
		{
			MessageBoxEx.Show(this, ex.Message);
			return false;
		}
	}

	/// <summary>Min/max waveform with a playhead.</summary>
	sealed class WaveformPanel : Panel
	{
		(float Min, float Max)[] _peaks = Array.Empty<(float, float)>();
		AudioSamples _samples;
		string _message = "";
		float _playhead = -1;

		public WaveformPanel()
		{
			DoubleBuffered = true;
			ResizeRedraw = true;
		}

		[System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
		public float Playhead
		{
			get => _playhead;
			set { _playhead = value; Invalidate(); }
		}

		public void SetSamples(AudioSamples s, string message)
		{
			_samples = s;
			_message = message ?? "";
			_peaks = s?.Peaks(Math.Max(1, ClientSize.Width)) ?? Array.Empty<(float, float)>();
			Invalidate();
		}

		protected override void OnResize(EventArgs e)
		{
			base.OnResize(e);
			if (_samples != null) _peaks = _samples.Peaks(Math.Max(1, ClientSize.Width));
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			base.OnPaint(e);
			var g = e.Graphics;
			int h = ClientSize.Height, mid = h / 2;
			using var axis = new Pen(Color.FromArgb(80, ForeColor));
			g.DrawLine(axis, 0, mid, ClientSize.Width, mid);
			using var wave = new Pen(Color.FromArgb(70, 160, 230));
			for (int x = 0; x < _peaks.Length; x++)
			{
				int y0 = mid - (int)(_peaks[x].Max * (mid - 2)), y1 = mid - (int)(_peaks[x].Min * (mid - 2));
				g.DrawLine(wave, x, y0, x, Math.Max(y0 + 1, y1));
			}
			if (_playhead >= 0)
			{
				int px = (int)(_playhead * ClientSize.Width);
				g.DrawLine(Pens.OrangeRed, px, 0, px, h);
			}
			if (_message.Length > 0)
				TextRenderer.DrawText(g, _message, Font, new Point(8, 8), ForeColor);
		}
	}
}
