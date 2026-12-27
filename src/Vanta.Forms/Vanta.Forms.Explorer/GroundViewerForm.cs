using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using Vanta.Core.Engine;
using Vanta.Forms.Themes;

namespace Vanta.Forms.Explorer;

/// <summary>
/// Collision meshes and navigation tiles of the map: found by place, shown in a preview coloured by surface, saved as GLB.
/// </summary>
public sealed class GroundViewerForm : Form
{
	readonly IGroundProvider _provider;
	readonly FileManager _manager;
	readonly TextBox _place = new() { Width = 170, PlaceholderText = "Place: x, y or x, y, z" };
	readonly ComboBox _kind = new() { Width = 170, DropDownStyle = ComboBoxStyle.DropDownList };
	readonly Button _go = new() { Text = "Find", AutoSize = true };
	readonly NumericUpDown _radius = new() { Minimum = 5, Maximum = 500, Value = 60, Increment = 10, Width = 60 };
	readonly Button _area = new() { Text = "Show the area", AutoSize = true };
	readonly ListView _list = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HideSelection = false, VirtualMode = true };
	readonly ListView _surfaces = new() { Dock = DockStyle.Fill, View = View.Details, CheckBoxes = true, FullRowSelect = true, HideSelection = false };
	readonly Button _all = new() { Text = "All surfaces", AutoSize = true };
	readonly Button _none = new() { Text = "No surfaces", AutoSize = true };
	readonly Button _only = new() { Text = "Only selected", AutoSize = true };
	readonly Button _save = new() { Text = "Save GLB...", AutoSize = true };
	readonly Label _status = new() { Dock = DockStyle.Bottom, AutoSize = false, Height = 20, TextAlign = ContentAlignment.MiddleLeft };
	readonly HashSet<uint> _hidden = new();

	IReadOnlyList<GroundItem> _items = Array.Empty<GroundItem>();
	List<(GroundItem Item, float Distance)> _shown = new();
	GroundView _open;
	PreviewForm _preview;
	bool _busy, _filling;
	GroundView _wanted;

	public GroundViewerForm(IGroundProvider provider, FileManager manager)
	{
		_provider = provider;
		_manager = manager;
		Text = "Collision and navigation - Vanta";
		Width = 1150; Height = 800;
		StartPosition = FormStartPosition.CenterParent;
		_kind.Items.AddRange(new object[] { "Collision and navigation", "Collision", "Navigation", "Of props and interiors" });
		_kind.SelectedIndex = 0;

		var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(2) };
		top.Controls.AddRange(new Control[] { _place, _kind, _go, Caption("Area, m"), _radius, _area });
		_list.Columns.Add("Kind", 80);
		_list.Columns.Add("Centre", 170);
		_list.Columns.Add("Size, m", 120);
		_list.Columns.Add("Distance", 75, HorizontalAlignment.Right);
		_list.Columns.Add("KB", 70, HorizontalAlignment.Right);
		_list.Columns.Add("Location", 170);
		_surfaces.Columns.Add("Surface", 330);
		_surfaces.Columns.Add("Triangles", 90, HorizontalAlignment.Right);
		var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(2) };
		bar.Controls.AddRange(new Control[] { _all, _none, _only, _save });

		var found = new GroupBox { Text = "Found, nearest first", Dock = DockStyle.Fill };
		found.Controls.Add(_list);
		var shown = new GroupBox { Text = "Surfaces shown", Dock = DockStyle.Fill };
		shown.Controls.Add(_surfaces);
		shown.Controls.Add(bar);
		var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
		grid.RowStyles.Add(new RowStyle(SizeType.Percent, 60));
		grid.RowStyles.Add(new RowStyle(SizeType.Percent, 40));
		grid.Controls.Add(found, 0, 0);
		grid.Controls.Add(shown, 0, 1);
		Controls.Add(grid);
		Controls.Add(top);
		Controls.Add(_status);

		var tip = new ToolTip();
		tip.SetToolTip(_place, Lang.T("Coordinates on the map, as the World Editor shows them. Empty = the middle of the map."));
		tip.SetToolTip(_area, Lang.T("Everything of the chosen kind around the place, together."));

		_list.RetrieveVirtualItem += (_, e) => e.Item = Row(_shown[e.ItemIndex]);
		_list.SelectedIndexChanged += async (_, _) =>
		{
			if (!_filling && _list.SelectedIndices.Count == 1) await Open(Alone(_shown[_list.SelectedIndices[0]].Item));
		};
		_go.Click += (_, _) => Find();
		_kind.SelectedIndexChanged += (_, _) => Find();
		_place.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Find(); } };
		_area.Click += async (_, _) => await ShowArea();
		_surfaces.ItemChecked += async (_, e) =>
		{
			if (_filling || e.Item.Tag is not GroundSurface s) return;
			if (e.Item.Checked) _hidden.Remove(s.Id); else _hidden.Add(s.Id);
			await Open(_open);
		};
		_all.Click += async (_, _) => await Hide(_ => false);
		_none.Click += async (_, _) => await Hide(_ => true);
		_only.Click += async (_, _) =>
		{
			var keep = _surfaces.SelectedItems.Cast<ListViewItem>().Select(i => ((GroundSurface)i.Tag).Id).ToHashSet();
			if (keep.Count > 0) await Hide(id => !keep.Contains(id));
		};
		_save.Click += async (_, _) => await Save();
		Theme.Apply(this);
		UpdateButtons();
	}

	static GroundView Alone(GroundItem item) => new(new[] { item }, item.Centre);

	static Label Caption(string text) => new() { Text = text, AutoSize = true, Margin = new Padding(12, 7, 3, 0) };

	static string Place(Vector3 v) => string.Create(CultureInfo.InvariantCulture, $"{(int)MathF.Round(v.X)}, {(int)MathF.Round(v.Y)}, {(int)MathF.Round(v.Z)}");

	static ListViewItem Row((GroundItem Item, float Distance) r)
	{
		var i = r.Item;
		var size = i.Max - i.Min;
		return new ListViewItem(new[]
		{
			Lang.T(i.Kind.ToString()), Place(i.Centre),
			FormattableString.Invariant($"{size.X:0.#} x {size.Y:0.#} x {size.Z:0.#}"),
			i.OnMap ? r.Distance.ToString("0", CultureInfo.InvariantCulture) + " m" : "", (i.Size / 1024).ToString(CultureInfo.InvariantCulture), i.Location,
		});
	}

	protected override async void OnShown(EventArgs e)
	{
		base.OnShown(e);
		if (_provider.GroundUnavailableReason is string why) { _status.Text = "Unavailable: " + why; return; }
		await Run("Listing collision and navigation (the first time takes some seconds)...", () =>
		{
			var items = _provider.GroundItems((what, done, total) => Progress($"Looking through {what}: {100 * done / Math.Max(total, 1)}%"));
			return () => _items = items;
		});
		Find();
	}

	void Progress(string text)
	{
		if (IsHandleCreated && !IsDisposed) BeginInvoke(() => { if (_busy) _status.Text = text; });
	}

	/// <summary>The point typed, or null when there is none. Two numbers search from above.</summary>
	(Vector3 At, bool Height)? Typed()
	{
		var n = Regex.Matches(_place.Text, @"-?\d+(\.\d+)?").Select(m => float.Parse(m.Value, CultureInfo.InvariantCulture)).ToArray();
		return n.Length < 2 ? null : (new Vector3(n[0], n[1], n.Length > 2 ? n[2] : 0), n.Length > 2);
	}

	bool Wanted(GroundItem i) => _kind.SelectedIndex switch
	{
		1 => i.Kind == GroundKind.Collision && i.OnMap,
		2 => i.Kind == GroundKind.Navigation && i.OnMap,
		3 => !i.OnMap,
		_ => i.OnMap,
	};

	static float Distance(GroundItem i, Vector3 at, bool height)
	{
		var d = at - Vector3.Clamp(at, i.Min, i.Max);
		if (!height) d.Z = 0;
		return d.Length();
	}

	void Find()
	{
		var (at, height) = Typed() ?? (Vector3.Zero, false);
		// boxes that hold the place are all at distance 0: the smallest first
		_shown = _items.Where(Wanted).Select(i => (i, Distance(i, at, height))).OrderBy(i => i.Item2)
			.ThenBy(i => (i.i.Max.X - i.i.Min.X) * (i.i.Max.Y - i.i.Min.Y)).ToList();
		_filling = true;
		_list.SelectedIndices.Clear();
		_list.VirtualListSize = _shown.Count;
		_list.Invalidate();
		if (_shown.Count > 0) _list.EnsureVisible(0);
		_filling = false;
		if (!_busy && _items.Count > 0) _status.Text = $"{_shown.Count} found. Choose one, or show the whole area around the place.";
		UpdateButtons();
	}

	async Task ShowArea()
	{
		Find();
		var near = _shown.Where(i => i.Distance <= (float)_radius.Value && i.Item.OnMap).Select(i => i.Item).ToList();
		if (near.Count == 0) { _status.Text = "Nothing around this place."; return; }
		var (at, height) = Typed() ?? (Vector3.Zero, false);
		if (!height) at.Z = near[0].Centre.Z;
		await Open(new GroundView(near, at, (float)_radius.Value));
	}

	async Task Hide(Func<uint, bool> hide)
	{
		foreach (ListViewItem i in _surfaces.Items)
			if (i.Tag is GroundSurface s) { if (hide(s.Id)) _hidden.Add(s.Id); else _hidden.Remove(s.Id); }
		await Open(_open);
	}

	async Task Open(GroundView view)
	{
		if (view == null) return;
		if (_busy) { _wanted = view; return; } // chosen while another one opens: open it next
		view = view with { Hidden = _hidden.ToHashSet() };
		var items = view.Items;
		await Run(items.Count == 1 ? $"Opening {items[0].Location}..." : $"Opening {items.Count} meshes...", () =>
		{
			var (pack, surfaces) = _provider.OpenGround(view);
			return () =>
			{
				bool again = _open != null && ReferenceEquals(_open.Items, view.Items);
				_open = view;
				FillSurfaces(surfaces);
				string what = items.Count == 1 ? $"{items[0].Kind} at {Place(items[0].Centre)}" : $"{items.Count} meshes within {view.Radius:0} m of {Place(view.Centre)}";
				_status.Text = $"{what}: {surfaces.Sum(s => (long)s.Triangles):N0} triangles, {surfaces.Count} surfaces";
				if (pack?.Piece == null) { _status.Text += Lang.T(". Nothing to show: every surface is off."); return; }
				if (_preview == null || _preview.IsDisposed)
				{
					_preview = new PreviewForm(null) { Width = Math.Min(1500, Screen.FromControl(this).WorkingArea.Width), Height = Math.Min(850, Screen.FromControl(this).WorkingArea.Height) };
					ExploreForm.ShowModelPreview(_preview, this);
				}
				// the same place with other surfaces keeps the camera; another one is seen from above
				var camera = _preview.CameraView;
				_preview.LoadPiecePack(pack, _manager);
				_preview.CameraView = again ? camera : (new Vector3(camera.Rotation.X, 0.7f, 0), _preview.CameraView.Distance);
				_preview.Text = what;
			};
		});
		if (_wanted is { } next && !IsDisposed) { _wanted = null; await Open(next); }
	}

	void FillSurfaces(IReadOnlyList<GroundSurface> surfaces)
	{
		_filling = true;
		_surfaces.BeginUpdate();
		int top = _surfaces.TopItem?.Index ?? 0;
		_surfaces.Items.Clear();
		foreach (var s in surfaces)
			_surfaces.Items.Add(new ListViewItem(new[] { s.Name, s.Triangles.ToString("N0") }) { Tag = s, Checked = !_hidden.Contains(s.Id), ForeColor = Readable(s.Colour) });
		_surfaces.EndUpdate();
		if (top > 0 && top < _surfaces.Items.Count) _surfaces.TopItem = _surfaces.Items[top];
		_filling = false;
	}

	/// <summary>The surface's colour, moved away from the background so that its name can be read.</summary>
	Color Readable(uint rgb)
	{
		var c = Color.FromArgb(unchecked((int)(0xFF000000 | rgb)));
		bool dark = _surfaces.BackColor.GetBrightness() < 0.5f;
		int Mix(int v) => dark ? v + (255 - v) * 35 / 100 : v * 65 / 100;
		return Color.FromArgb(Mix(c.R), Mix(c.G), Mix(c.B));
	}

	async Task Save()
	{
		if (_open == null) return;
		using var dialog = new SaveFileDialog { Filter = "GLB model|*.glb", FileName = $"{(_open.Items.Count == 1 ? _open.Items[0].Kind.ToString().ToLowerInvariant() : "ground")}_{Place(_open.Centre).Replace(", ", "_")}.glb" };
		if (dialog.ShowDialog(this) != DialogResult.OK) return;
		var (view, path) = (_open, dialog.FileName);
		await Run("Saving...", () =>
		{
			_provider.SaveGroundGlb(view, path);
			return () => _status.Text = "Saved " + path;
		});
	}

	async Task Run(string what, Func<Action> work)
	{
		if (_busy) return;
		_busy = true; UpdateButtons();
		_status.Text = what;
		UseWaitCursor = true;
		try { var done = await Task.Run(work); if (await ExploreForm.WhenShown(this)) done?.Invoke(); }
		catch (Exception ex) { if (!IsDisposed) _status.Text = "Failed: " + ex.Message; }
		finally
		{
			UseWaitCursor = false;
			_busy = false; UpdateButtons();
		}
	}

	void UpdateButtons()
	{
		foreach (var b in new Control[] { _all, _none, _only, _save }) b.Enabled = !_busy && _open != null;
		_area.Enabled = !_busy && _items.Count > 0;
	}
}
