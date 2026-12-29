using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Vanta.Core.Engine;
using Vanta.Forms.Themes;

namespace Vanta.Forms.Explorer;

/// <summary>
/// Particle viewer: lists the game's particle dictionaries and their effects, plays an effect in a 3D view (orbit
/// camera, ground grid) with play / pause / loop / speed, shows the effect's definition, and exports it as JSON or XML
/// and as a PNG sequence / flipbook sheet.
/// </summary>
public sealed class ParticleViewerForm : Form
{
	readonly IParticleProvider _provider;
	IReadOnlyList<ParticleDictionaryItem> _all = Array.Empty<ParticleDictionaryItem>();
	ParticleSession _session;
	ParticleDictionaryItem _sessionItem;
	ParticlePlayer _player;
	readonly ParticleViewOptions _view = new();
	bool _playing = true, _busy;
	CancellationTokenSource _cancel;

	readonly TextBox _search = new() { Dock = DockStyle.Top, PlaceholderText = "Search dictionaries and effects (every word must match)" };
	readonly CheckBox _packs = new() { Text = "Include content packs (slow first scan)", Dock = DockStyle.Bottom, AutoSize = false, Height = 22 };
	readonly TreeView _tree = new() { Dock = DockStyle.Fill, HideSelection = false };
	readonly ViewPanel _viewport = new() { Dock = DockStyle.Fill, BackColor = Color.FromArgb(0x2B, 0x2E, 0x33) };
	readonly Button _play = new() { Text = "Pause", AutoSize = true };
	readonly Button _restart = new() { Text = "Restart", AutoSize = true };
	readonly CheckBox _loop = new() { Text = "Loop", AutoSize = true, Checked = true };
	readonly ComboBox _speed = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 64 };
	readonly CheckBox _grid = new() { Text = "Grid", AutoSize = true, Checked = true };
	readonly ComboBox _blend = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 84 };
	readonly NumericUpDown _seed = new() { Minimum = 1, Maximum = 9999, Value = 1, Width = 55 };
	readonly Button _frame = new() { Text = "Frame", AutoSize = true };
	readonly Button _json = new() { Text = "Export JSON...", AutoSize = true };
	readonly Button _xml = new() { Text = "Export XML...", AutoSize = true };
	readonly Button _frames = new() { Text = "Export frames...", AutoSize = true };
	readonly TreeView _definition = new() { Dock = DockStyle.Fill };
	readonly TextBox _info = new() { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Font = new Font(FontFamily.GenericMonospace, 8.5f) };
	readonly Label _status = new() { Dock = DockStyle.Bottom, AutoSize = false, Height = 20, TextAlign = ContentAlignment.MiddleLeft };
	readonly Label _clock = new() { AutoSize = true, Margin = new Padding(9, 7, 3, 0) };
	readonly System.Windows.Forms.Timer _timer = new() { Interval = 33 };
	readonly Stopwatch _watch = new();
	Bitmap _bitmap;
	int[] _pixels = Array.Empty<int>();
	Point _drag;
	MouseButtons _dragButton;

	sealed class ViewPanel : Panel
	{
		public ViewPanel() { DoubleBuffered = true; SetStyle(ControlStyles.Selectable, true); TabStop = true; }
	}

	public ParticleViewerForm(IParticleProvider provider)
	{
		_provider = provider;
		Text = "Particle Viewer - Vanta";
		Width = 1400; Height = 860;
		StartPosition = FormStartPosition.CenterParent;

		foreach (var s in new[] { "0.1x", "0.25x", "0.5x", "1x", "2x", "4x" }) _speed.Items.Add(s);
		_speed.SelectedIndex = 3;
		_blend.Items.AddRange(new object[] { "Auto blend", "Alpha", "Additive" });
		_blend.SelectedIndex = 0;

		var left = new Panel { Dock = DockStyle.Fill };
		left.Controls.Add(_tree);
		left.Controls.Add(_search);
		left.Controls.Add(_packs);

		var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, Padding = new Padding(2) };
		Label L(string t) => new() { Text = t, AutoSize = true, Margin = new Padding(9, 7, 3, 0) };
		bar.Controls.AddRange(new Control[] { _play, _restart, _loop, L("Speed"), _speed, _grid, _blend, L("Seed"), _seed, _frame, _clock });
		bar.KeepPairs();
		var tip = new ToolTip();
		tip.SetToolTip(_loop, Lang.T("Keep the effect going: looping effects repeat, one-shot effects restart when their particles are gone."));
		tip.SetToolTip(_blend, Lang.T("Auto: additive for flames, sparks, glows and lights, alpha otherwise (the game's blend mode is not read yet)."));
		tip.SetToolTip(_seed, Lang.T("Random seed of the particle picks (positions, sizes, colours between their min and max)."));
		tip.SetToolTip(_frame, Lang.T("Fit the camera on the first seconds of the effect. Left drag orbits, right/middle drag pans, wheel zooms."));
		tip.SetToolTip(_frames, Lang.T("PNG per frame and/or one flipbook sheet, rendered from the effect's start."));

		var centre = new Panel { Dock = DockStyle.Fill };
		centre.Controls.Add(_viewport);
		centre.Controls.Add(bar);

		var exports = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(2) };
		exports.Controls.AddRange(new Control[] { _json, _xml, _frames });
		var rightSplit = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };
		rightSplit.Panel1.Controls.Add(_info);
		rightSplit.Panel2.Controls.Add(_definition);
		var right = new Panel { Dock = DockStyle.Fill };
		right.Controls.Add(rightSplit);
		right.Controls.Add(exports);

		var inner = new SplitContainer { Dock = DockStyle.Fill };
		inner.Panel1.Controls.Add(centre);
		inner.Panel2.Controls.Add(right);
		var outer = new SplitContainer { Dock = DockStyle.Fill };
		outer.Panel1.Controls.Add(left);
		outer.Panel2.Controls.Add(inner);
		Controls.Add(outer);
		Controls.Add(_status);
		Load += (_, _) =>
		{
			outer.SplitterDistance = 300;
			inner.SplitterDistance = Math.Max(300, inner.Width - 420);
			rightSplit.SplitterDistance = 220;
		};

		_search.TextChanged += (_, _) => FillTree();
		_packs.CheckedChanged += async (_, _) => await ListDictionaries();
		_tree.AfterSelect += async (_, e) => await Selected(e.Node);
		_play.Click += (_, _) => { _playing = !_playing; _play.Text = _playing ? "Pause" : "Play"; };
		_restart.Click += (_, _) => { _player?.Restart(); _viewport.Invalidate(); };
		_loop.CheckedChanged += (_, _) => { if (_player != null) _player.Loop = _loop.Checked; };
		_speed.SelectedIndexChanged += (_, _) => { if (_player != null) _player.Speed = Speed; };
		_grid.CheckedChanged += (_, _) => { _view.Grid = _grid.Checked; _viewport.Invalidate(); };
		_blend.SelectedIndexChanged += (_, _) => { if (_player != null) _player.BlendOverride = Blend; _viewport.Invalidate(); };
		_seed.ValueChanged += (_, _) => { if (_session != null && _player != null) StartPlayer(_player.Effect, frame: false); };
		_frame.Click += (_, _) => { if (_player != null) { _player.Frame(_view); _viewport.Invalidate(); } };
		_json.Click += (_, _) => ExportDefinition("json");
		_xml.Click += (_, _) => ExportDefinition("xml");
		_frames.Click += (_, _) => ExportFrames();
		_viewport.Paint += (_, e) => PaintView(e.Graphics);
		_viewport.Resize += (_, _) => _viewport.Invalidate();
		_viewport.MouseDown += (_, e) => { _drag = e.Location; _dragButton = e.Button; _viewport.Focus(); };
		_viewport.MouseUp += (_, _) => _dragButton = MouseButtons.None;
		_viewport.MouseMove += (_, e) => Drag(e);
		_viewport.MouseWheel += (_, e) => { _view.Distance = Math.Clamp(_view.Distance * MathF.Pow(0.9f, e.Delta / 120f), 0.3f, 500f); _viewport.Invalidate(); };
		_timer.Tick += (_, _) => Tick();
		FormClosed += (_, _) => { _timer.Stop(); _cancel?.Cancel(); _bitmap?.Dispose(); };
		Theme.Apply(this);
		UpdateButtons();
	}

	float Speed => _speed.SelectedItem is string s && float.TryParse(s.TrimEnd('x'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : 1;
	string Blend => _blend.SelectedIndex switch { 1 => "alpha", 2 => "additive", _ => null };

	protected override async void OnShown(EventArgs e)
	{
		base.OnShown(e);
		await ListDictionaries();
		_watch.Start();
		_timer.Start();
	}

	async Task ListDictionaries()
	{
		if (_busy) return;
		_cancel?.Cancel();
		_cancel = new CancellationTokenSource();
		var token = _cancel.Token;
		bool packs = _packs.Checked;
		await Run("Listing particle dictionaries...", () =>
		{
			var why = _provider.ParticlesUnavailableReason;
			if (why != null) return () => { _status.Text = "Particles unavailable: " + why; _info.Text = why; };
			var list = _provider.ListParticleDictionaries(packs, msg => BeginInvoke(() => _status.Text = msg), token);
			return () =>
			{
				_all = list;
				FillTree();
				_status.Text = $"{list.Count} particle dictionaries, {list.Sum(d => d.Effects.Count):N0} effects";
			};
		});
	}

	void FillTree()
	{
		var words = (_search.Text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
		bool Match(string s) => words.All(w => s.Contains(w, StringComparison.OrdinalIgnoreCase));
		_tree.BeginUpdate();
		_tree.Nodes.Clear();
		foreach (var d in _all)
		{
			bool dictMatch = Match(d.Name);
			var effects = d.Effects.Where(e => dictMatch || Match(e)).ToList();
			if (!dictMatch && effects.Count == 0) continue;
			var node = new TreeNode($"{d.Name} ({d.Effects.Count})") { Tag = d };
			foreach (var e in effects) node.Nodes.Add(new TreeNode(e) { Tag = (d, e) });
			if (words.Length > 0 && !dictMatch) node.Expand();
			_tree.Nodes.Add(node);
		}
		_tree.EndUpdate();
	}

	async Task Selected(TreeNode node)
	{
		if (_busy || node == null) return;
		var (item, effect) = node.Tag switch
		{
			ParticleDictionaryItem d => (d, null),
			ValueTuple<ParticleDictionaryItem, string> t => (t.Item1, t.Item2),
			_ => (null, null),
		};
		if (item == null) return;
		if (_session == null || !ReferenceEquals(_sessionItem, item))
		{
			await Run($"Opening {item.Name}...", () =>
			{
				var s = _provider.OpenParticleDictionary(item);
				return () => { _session = s; _sessionItem = item; _player = null; };
			});
			if (_session == null) return;
		}
		effect ??= _session.Effects.FirstOrDefault();
		if (effect == null) { _info.Text = $"{_session.Name}: no effects."; return; }
		await Run($"Loading {effect}...", () =>
		{
			var p = _session.CreatePlayer(effect, (int)_seed.Value);
			var json = _session.ToJson(effect);
			return () => { SetPlayer(p, frame: true); FillDefinition(json); _status.Text = $"{_session.Name} / {effect}"; };
		});
	}

	void StartPlayer(string effect, bool frame)
	{
		try { SetPlayer(_session.CreatePlayer(effect, (int)_seed.Value), frame); }
		catch (Exception ex) when (ex is ArgumentException or InvalidDataException) { _status.Text = ex.Message; }
	}

	void SetPlayer(ParticlePlayer p, bool frame)
	{
		_player = p;
		p.Loop = _loop.Checked;
		p.Speed = Speed;
		p.BlendOverride = Blend;
		if (frame) p.Frame(_view);
		var lines = new List<string>
		{
			$"{_session.Name} / {p.Effect}",
			$"loop {p.LoopDuration:0.###} s, {p.EmitterSummary.Count} emitter(s)",
			"",
		};
		lines.AddRange(p.EmitterSummary);
		if (_session.Issues.Count > 0) { lines.Add(""); lines.Add("Issues:"); lines.AddRange(_session.Issues); }
		_info.Text = string.Join(Environment.NewLine, lines);
		UpdateButtons();
		_viewport.Invalidate();
	}

	void FillDefinition(string json)
	{
		_definition.BeginUpdate();
		_definition.Nodes.Clear();
		try
		{
			using var doc = JsonDocument.Parse(json);
			AddJson(_definition.Nodes, "effect", doc.RootElement, 0);
			if (_definition.Nodes.Count > 0) _definition.Nodes[0].Expand();
		}
		catch (JsonException ex) { _definition.Nodes.Add(ex.Message); }
		_definition.EndUpdate();
	}

	static void AddJson(TreeNodeCollection nodes, string label, JsonElement e, int depth)
	{
		switch (e.ValueKind)
		{
			case JsonValueKind.Object:
			{
				string name = e.TryGetProperty("name", out var n) ? n.ToString() : e.TryGetProperty("type", out var t) ? t.ToString() : null;
				if (e.TryGetProperty("time", out var time) && e.TryGetProperty("x", out _))
				{
					nodes.Add($"t={time}: {e.GetProperty("x")}, {e.GetProperty("y")}, {e.GetProperty("z")}, {e.GetProperty("w")}");
					return;
				}
				var node = nodes.Add(name != null ? $"{label}: {name}" : label);
				foreach (var p in e.EnumerateObject())
				{
					if (p.Name is "name" or "type" && p.Value.ValueKind == JsonValueKind.String) continue;
					AddJson(node.Nodes, p.Name, p.Value, depth + 1);
				}
				break;
			}
			case JsonValueKind.Array:
			{
				if (e.GetArrayLength() == 0) return;
				var node = nodes.Add($"{label} ({e.GetArrayLength()})");
				int i = 0;
				foreach (var x in e.EnumerateArray()) AddJson(node.Nodes, $"[{i++}]", x, depth + 1);
				if (depth < 1) node.Expand();
				break;
			}
			default:
				nodes.Add($"{label} = {e}");
				break;
		}
	}

	void Tick()
	{
		float dt = (float)_watch.Elapsed.TotalSeconds;
		_watch.Restart();
		if (_player == null || !Visible || WindowState == FormWindowState.Minimized) return;
		if (_playing) _player.Advance(Math.Min(dt, 0.25f));
		_clock.Text = $"t {_player.Time:0.00} s  ·  {_player.LiveParticles} particles{(_player.Finished ? "  ·  finished" : "")}";
		_viewport.Invalidate();
	}

	void PaintView(Graphics g)
	{
		int w = Math.Max(1, _viewport.ClientSize.Width), h = Math.Max(1, _viewport.ClientSize.Height);
		if (_player == null)
		{
			g.Clear(_viewport.BackColor);
			TextRenderer.DrawText(g, Lang.T("Choose a particle dictionary or an effect on the left."), Font, new Point(12, 12), Themes.Theme.GetTheme().Fore);
			return;
		}
		if (_bitmap == null || _bitmap.Width != w || _bitmap.Height != h)
		{
			_bitmap?.Dispose();
			_bitmap = new Bitmap(w, h, PixelFormat.Format32bppArgb);
			_pixels = new int[w * h];
		}
		try { _player.Render(_view, w, h, _pixels); }
		catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { _status.Text = ex.Message; return; }
		var data = _bitmap.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
		try
		{
			for (int y = 0; y < h; y++) Marshal.Copy(_pixels, y * w, data.Scan0 + y * data.Stride, w);
		}
		finally { _bitmap.UnlockBits(data); }
		g.DrawImageUnscaled(_bitmap, 0, 0);
	}

	void Drag(MouseEventArgs e)
	{
		if (_dragButton == MouseButtons.None) return;
		int dx = e.X - _drag.X, dy = e.Y - _drag.Y;
		_drag = e.Location;
		if (_dragButton == MouseButtons.Left)
		{
			_view.Yaw -= dx * 0.4f;
			_view.Pitch = Math.Clamp(_view.Pitch + dy * 0.4f, -89, 89);
		}
		else
		{
			float yaw = _view.Yaw * MathF.PI / 180;
			var right = new Vector3(-MathF.Sin(yaw), MathF.Cos(yaw), 0);
			float k = _view.Distance * 0.0016f;
			_view.Target += right * (-dx * k) + Vector3.UnitZ * (dy * k);
		}
		_viewport.Invalidate();
	}

	void ExportDefinition(string kind)
	{
		if (_session == null || _player == null) return;
		var ask = MessageBox.Show(this, $"Export only {_player.Effect} and the rules it uses?\n\nNo = the whole dictionary {_session.Name}.",
			"Export definition", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
		if (ask == DialogResult.Cancel) return;
		string effect = ask == DialogResult.Yes ? _player.Effect : null;
		using var dialog = new SaveFileDialog
		{
			FileName = (effect ?? _session.Name) + "." + kind,
			Filter = kind == "json" ? "JSON (*.json)|*.json" : "XML (*.xml)|*.xml",
		};
		if (dialog.ShowDialog(this) != DialogResult.OK) return;
		try
		{
			File.WriteAllText(dialog.FileName, kind == "json" ? _session.ToJson(effect) : _session.ToXml(effect));
			_status.Text = "Written " + dialog.FileName;
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { MessageBox.Show(this, Lang.T(ex.Message), Lang.T("Export"), MessageBoxButtons.OK, MessageBoxIcon.Warning); }
	}

	void ExportFrames()
	{
		if (_player == null) return;
		using var opts = new FrameExportDialog(_player.LoopDuration);
		if (opts.ShowDialog(this) != DialogResult.OK) return;
		using var folder = new FolderBrowserDialog { Description = "Folder for the frames", UseDescriptionForTitle = true };
		if (folder.ShowDialog(this) != DialogResult.OK) return;
		var view = new ParticleViewOptions
		{
			Target = _view.Target, Yaw = _view.Yaw, Pitch = _view.Pitch, Distance = _view.Distance,
			Grid = opts.Grid, Transparent = opts.Transparent, Background = _view.Background,
		};
		bool wasPlaying = _playing;
		_playing = false;
		try
		{
			Cursor = Cursors.WaitCursor;
			string report = _player.ExportFrames(view, folder.SelectedPath, opts.FrameWidth, opts.FrameHeight, opts.Fps, opts.Frames, opts.Sequence, opts.Sheet);
			_status.Text = report.Split('\n')[0];
			MessageBox.Show(this, Lang.T(report), Lang.T("Export frames"), MessageBoxButtons.OK, MessageBoxIcon.Information);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
		{
			MessageBox.Show(this, Lang.T(ex.Message), Lang.T("Export frames"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
		}
		finally { Cursor = Cursors.Default; _playing = wasPlaying; }
	}

	sealed class FrameExportDialog : Form
	{
		readonly NumericUpDown _w = new() { Minimum = 16, Maximum = 4096, Value = 512, Width = 70 };
		readonly NumericUpDown _h = new() { Minimum = 16, Maximum = 4096, Value = 512, Width = 70 };
		readonly NumericUpDown _fps = new() { Minimum = 1, Maximum = 120, Value = 30, Width = 60 };
		readonly NumericUpDown _n = new() { Minimum = 1, Maximum = 2048, Value = 30, Width = 70 };
		readonly CheckBox _seq = new() { Text = "PNG per frame", AutoSize = true, Checked = true };
		readonly CheckBox _sheet = new() { Text = "Flipbook sheet (256 px cells)", AutoSize = true, Checked = true };
		readonly CheckBox _transparent = new() { Text = "Transparent background", AutoSize = true, Checked = true };
		readonly CheckBox _grid = new() { Text = "Draw the grid", AutoSize = true };
		public int FrameWidth => (int)_w.Value;
		public int FrameHeight => (int)_h.Value;
		public float Fps => (float)_fps.Value;
		public int Frames => (int)_n.Value;
		public bool Sequence => _seq.Checked;
		public bool Sheet => _sheet.Checked;
		public bool Transparent => _transparent.Checked;
		public bool Grid => _grid.Checked;

		public FrameExportDialog(float loop)
		{
			Text = "Export frames";
			FormBorderStyle = FormBorderStyle.FixedDialog;
			MaximizeBox = MinimizeBox = false;
			StartPosition = FormStartPosition.CenterParent;
			AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
			_n.Value = Math.Clamp((decimal)Math.Ceiling(Math.Max(0.5f, loop) * 30), 1, 240);
			var ok = new Button { Text = "Export", DialogResult = DialogResult.OK, AutoSize = true };
			var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
			Label L(string t) => new() { Text = t, AutoSize = true, Margin = new Padding(3, 7, 3, 0) };
			var flow = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Padding = new Padding(8), Dock = DockStyle.Fill };
			FlowLayoutPanel Row(params Control[] c) { var r = new FlowLayoutPanel { AutoSize = true, WrapContents = false }; r.Controls.AddRange(c); return r; }
			flow.Controls.Add(Row(L("Size"), _w, L("x"), _h));
			flow.Controls.Add(Row(L("FPS"), _fps, L("Frames"), _n));
			flow.Controls.Add(_seq); flow.Controls.Add(_sheet); flow.Controls.Add(_transparent); flow.Controls.Add(_grid);
			flow.Controls.Add(Row(ok, cancel));
			Controls.Add(flow);
			AcceptButton = ok; CancelButton = cancel;
			Theme.Apply(this);
		}
	}

	void UpdateButtons()
	{
		bool has = _player != null;
		foreach (var c in new Control[] { _play, _restart, _frame, _json, _xml, _frames }) c.Enabled = has && !_busy;
	}

	async Task Run(string status, Func<Action> work)
	{
		_busy = true;
		UpdateButtons();
		_status.Text = status;
		Cursor = Cursors.AppStarting;
		try
		{
			var done = await Task.Run(work);
			if (!IsDisposed) done();
		}
		catch (OperationCanceledException) { }
		catch (Exception ex) when (ex is IOException or InvalidDataException or InvalidOperationException or ArgumentException or UnauthorizedAccessException or FormatException)
		{
			if (!IsDisposed) { _status.Text = ex.Message; _info.Text = ex.ToString(); }
		}
		finally
		{
			_busy = false;
			if (!IsDisposed) { Cursor = Cursors.Default; UpdateButtons(); }
		}
	}
}
