using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Media;
using System.Threading.Tasks;
using System.Windows.Forms;
using Vanta.Core.Engine;
using Vanta.Forms.Themes;
using Vanta.Forms.Utilities;

namespace Vanta.Forms.Explorer;

/// <summary>
/// Audio panel: the sounds of an audio pack with codec, length and whether Vanta can decode them; play/stop, a waveform,
/// and export (WAV, Ogg Opus, or the lossless/raw formats the game plugin offers for sounds it cannot decode).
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
	readonly ToolStripStatusLabel _status = new ToolStripStatusLabel { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
	readonly Timer _timer = new Timer { Interval = 40 };
	readonly Stopwatch _clock = new Stopwatch();
	List<Audio> _audios = new List<Audio>();
	AudioSamples _samples;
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
		Controls.Add(new Splitter { Dock = DockStyle.Left, Width = 4 });
		Controls.Add(list);
		Theme.Apply(this);
		_status.Text = banks.Count > 0 ? $"{banks.Count} audio banks. Choose one on the left." : "No audio banks in the index. Open an audio bank (.awc).";
	}

	public AudioForm(Func<string, AudioPack> openFile = null)
	{
		_openFile = openFile;
		Text = "Audio - Vanta Explorer";
		Size = new Size(980, 620);
		StartPosition = FormStartPosition.CenterParent;
		var tools = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden };
		if (openFile != null)
		{
			var open = new ToolStripButton("Open...");
			open.Click += (_, _) => OpenFile();
			tools.Items.Add(open);
			tools.Items.Add(new ToolStripSeparator());
		}
		tools.Items.AddRange(new ToolStripItem[] { _play, _stop, new ToolStripSeparator(), _exportWav, _exportOgg, _exportOther, _exportAll });
		_list.Columns.Add("Name", 300);
		_list.Columns.Add("Codec", 130);
		_list.Columns.Add("Ch", 40);
		_list.Columns.Add("Rate", 60);
		_list.Columns.Add("Length", 70);
		_list.Columns.Add("Status", 340);
		_list.SelectedIndexChanged += (_, _) => SelectionChanged();
		_list.DoubleClick += (_, _) => Play();
		var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterDistance = 380 };
		split.Panel1.Controls.Add(_list);
		split.Panel2.Controls.Add(_wave);
		var bar = new StatusStrip();
		bar.Items.Add(_status);
		Controls.Add(split);
		Controls.Add(tools);
		Controls.Add(bar);
		_play.Click += (_, _) => Play();
		_stop.Click += (_, _) => StopPlayback();
		_exportWav.Click += (_, _) => ExportSelected("wav");
		_exportOgg.Click += (_, _) => ExportSelected("ogg");
		_exportOther.Click += (_, _) => ExportSelected(null);
		_exportAll.Click += (_, _) => ExportAll();
		_timer.Tick += (_, _) => TickPlayhead();
		FormClosed += (_, _) => StopPlayback();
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
		_exportAll.Enabled = _audios.Count > 0;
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
		var sel = Selected();
		var a = sel.Count == 1 ? sel[0] : null;
		_play.Enabled = a?.CanPlay == true;
		_exportWav.Enabled = sel.Any(x => x.ExportFormats.Contains("wav"));
		_exportOgg.Enabled = sel.Any(x => x.ExportFormats.Contains("ogg"));
		_exportOther.Enabled = sel.Any(x => x.ExportFormats.Any(f => f != "wav" && f != "ogg"));
		_samples = null;
		_wave.SetSamples(null, a?.Unsupported ?? (a == null ? "" : a.CanPlay ? "Decoding..." : "Not decoded"));
		if (a == null || !a.CanPlay) return;
		int id = ++_decodeId;
		Task.Run(() =>
		{
			try { return (a.Decode(), (string)null); }
			catch (Exception ex) { return ((AudioSamples)null, ex.Message); }
		}).ContinueWith(t =>
		{
			if (IsDisposed || id != _decodeId) return;
			var (s, err) = t.Result;
			_samples = s;
			_wave.SetSamples(s, err ?? (s == null ? "Could not decode" : null));
			if (err != null) _status.Text = "Decode failed: " + err;
		}, TaskScheduler.FromCurrentSynchronizationContext());
	}

	void Play()
	{
		var sel = Selected();
		if (sel.Count != 1 || !sel[0].CanPlay) return;
		var s = _samples ?? sel[0].Decode();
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
		var sel = Selected().Where(a => format == null ? a.ExportFormats.Any(f => f != "wav" && f != "ogg") : a.ExportFormats.Contains(format)).ToList();
		if (sel.Count == 0) return;
		if (sel.Count == 1)
		{
			string fmt = format ?? sel[0].ExportFormats.First(f => f != "wav" && f != "ogg");
			using var dlg = new SaveFileDialog { Filter = Filter(fmt), FileName = SafeName(sel[0].Name) + "." + fmt };
			if (dlg.ShowDialog(this) != DialogResult.OK) return;
			WriteOne(sel[0], fmt, dlg.FileName);
			return;
		}
		ExportTo(sel, format);
	}

	void ExportAll() => ExportTo(_audios, null, preferOgg: true);

	void ExportTo(List<Audio> audios, string format, bool preferOgg = false)
	{
		using var dlg = new FolderBrowserDialog { Description = "Export to folder" };
		if (dlg.ShowDialog(this) != DialogResult.OK) return;
		int ok = 0, failed = 0;
		foreach (var a in audios)
		{
			string fmt = format
				?? (preferOgg && a.ExportFormats.Contains("ogg") ? "ogg" : a.ExportFormats.FirstOrDefault(f => preferOgg || (f != "wav" && f != "ogg")));
			if (fmt == null) continue;
			if (WriteOne(a, fmt, Path.Combine(dlg.SelectedPath, SafeName(a.Name) + "." + fmt), quiet: true)) ok++;
			else failed++;
		}
		_status.Text = $"Exported {ok} file(s) to {dlg.SelectedPath}" + (failed > 0 ? $", {failed} failed" : "");
	}

	bool WriteOne(Audio a, string fmt, string path, bool quiet = false)
	{
		try
		{
			var bytes = a.Export(fmt);
			if (bytes == null)
			{
				if (!quiet) MessageBoxEx.Show(this, $"{a.Name}: cannot export as {fmt}.");
				return false;
			}
			File.WriteAllBytes(path, bytes);
			if (!quiet) _status.Text = "Saved " + path;
			return true;
		}
		catch (Exception ex)
		{
			if (!quiet) MessageBoxEx.Show(this, ex.Message);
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
