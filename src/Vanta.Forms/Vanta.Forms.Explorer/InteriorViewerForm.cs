using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Vanta.Core.Engine;
using Vanta.Forms.Themes;

namespace Vanta.Forms.Explorer;

/// <summary>
/// Interior viewer: open the interiors of a map meta file (the Explorer selection, or a location such as
/// levels.rpf@1e1c8f010), turn rooms and entity sets on and off, and see the result in a preview window with room boxes,
/// portal polygons and the entities (models where the archives name them, coloured markers otherwise).
/// </summary>
public sealed class InteriorViewerForm : Form
{
	readonly IInteriorProvider _provider;
	readonly FileManager _manager;
	readonly GameArchiveFileInfo _file;
	readonly string _location;
	InteriorSession _session;
	PreviewForm _preview;
	bool _busy, _filling;
	string _wanted, _name;
	readonly SearchList _known = new("Search interiors", ("Interior", 135), ("Position", 85), ("Rooms", 100));

	readonly ComboBox _interiors = new() { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
	readonly TextBox _where = new() { Dock = DockStyle.Fill, PlaceholderText = "levels.rpf@hexoffset" };
	readonly Button _open = new() { Text = "Open", AutoSize = true };
	readonly ListView _rooms = new() { Dock = DockStyle.Fill, View = View.Details, CheckBoxes = true, FullRowSelect = true, HideSelection = false };
	readonly ListView _sets = new() { Dock = DockStyle.Fill, View = View.Details, CheckBoxes = true, FullRowSelect = true, HideSelection = false };
	readonly ListView _portals = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HideSelection = false };
	readonly CheckBox _boxes = new() { Text = "Room boxes", Checked = true, AutoSize = true };
	readonly CheckBox _portalGuides = new() { Text = "Portals", Checked = true, AutoSize = true };
	readonly CheckBox _markers = new() { Text = "Markers", Checked = true, AutoSize = true };
	readonly CheckBox _models = new() { Text = "Models", Checked = true, AutoSize = true };
	readonly CheckBox _auto = new() { Text = "Auto view", Checked = true, AutoSize = true };
	readonly Button _allRooms = new() { Text = "All rooms", AutoSize = true };
	readonly Button _noRooms = new() { Text = "No rooms", AutoSize = true };
	readonly Button _onlyRoom = new() { Text = "Only selected", AutoSize = true };
	readonly Button _view = new() { Text = "View", AutoSize = true };
	readonly TextBox _report = new() { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Font = new Font(FontFamily.GenericMonospace, 8.5f) };
	readonly Label _status = new() { Dock = DockStyle.Bottom, AutoSize = false, Height = 20, TextAlign = ContentAlignment.MiddleLeft };

	public InteriorViewerForm(IInteriorProvider provider, FileManager manager, GameArchiveFileInfo file = null, string location = null)
	{
		_provider = provider;
		_manager = manager;
		_file = file;
		_location = location;
		Text = "Interior Viewer - Vanta";
		Width = 1150; Height = 800;
		StartPosition = FormStartPosition.CenterParent;

		var top = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 4, Padding = new Padding(2) };
		top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65));
		top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35));
		top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		top.Controls.Add(new Label { Text = "Interior", AutoSize = true, Margin = new Padding(3, 7, 3, 0) }, 0, 0);
		top.Controls.Add(_interiors, 1, 0);
		top.Controls.Add(_where, 2, 0);
		top.Controls.Add(_open, 3, 0);

		var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(2) };
		bar.Controls.AddRange(new Control[] { _allRooms, _noRooms, _onlyRoom, _boxes, _portalGuides, _markers, _models, _auto, _view });

		_rooms.Columns.Add("Room", 200);
		_rooms.Columns.Add("Entities", 60, HorizontalAlignment.Right);
		_rooms.Columns.Add("In sets", 55, HorizontalAlignment.Right);
		_rooms.Columns.Add("Details", 380);
		_sets.Columns.Add("Entity set", 220);
		_sets.Columns.Add("Entities", 60, HorizontalAlignment.Right);
		_sets.Columns.Add("Rooms", 380);
		_portals.Columns.Add("#", 40, HorizontalAlignment.Right);
		_portals.Columns.Add("From", 160);
		_portals.Columns.Add("To", 160);
		_portals.Columns.Add("Kind", 110);
		_portals.Columns.Add("Entities", 60, HorizontalAlignment.Right);

		Control Group(string title, Control c) { var g = new GroupBox { Text = title, Dock = DockStyle.Fill }; g.Controls.Add(c); return g; }
		var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
		grid.RowStyles.Add(new RowStyle(SizeType.Percent, 34));
		grid.RowStyles.Add(new RowStyle(SizeType.Percent, 22));
		grid.RowStyles.Add(new RowStyle(SizeType.Percent, 22));
		grid.RowStyles.Add(new RowStyle(SizeType.Percent, 22));
		grid.Controls.Add(Group("Rooms (tick to show; limbo = outside)", _rooms), 0, 0);
		grid.Controls.Add(Group("Entity sets (optional groups, off by default)", _sets), 0, 1);
		grid.Controls.Add(Group("Portals", _portals), 0, 2);
		grid.Controls.Add(Group("Last build", _report), 0, 3);

		Controls.Add(grid);
		Controls.Add(bar);
		Controls.Add(top);
		Controls.Add(new Splitter { Dock = DockStyle.Left, Width = 4 });
		Controls.Add(_known);
		Controls.Add(_status);
		_known.Picked += async tag =>
		{
			var (name, _, location) = ((string, string, string))tag;
			_name = name;
			_where.Text = location;
			await OpenLocation(location);
		};

		var tip = new ToolTip();
		_interiors.FormattingEnabled = true;
		_interiors.Format += (_, e) => e.Value = Lang.T(e.ListItem?.ToString() ?? "");
		tip.SetToolTip(_markers, Lang.T("A small box, coloured by room, at each entity whose model is not shown."));
		tip.SetToolTip(_models, Lang.T("Load entity models (needs archive entries with names). Off = markers only, much faster."));
		tip.SetToolTip(_where, Lang.T("Open the interiors of a map file by location, e.g. levels.rpf@1e1c8f010 (the World Editor and map tools give this form)."));

		_interiors.SelectedIndexChanged += async (_, _) => { if (!_busy && _interiors.SelectedItem is InteriorListItem i) await OpenInterior(i); };
		_open.Click += async (_, _) => await OpenLocation(_where.Text);
		_where.KeyDown += async (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await OpenLocation(_where.Text); } };
		_rooms.ItemChecked += async (_, e) => { if (!_filling && e.Item.Tag is InteriorRoomView r) { Toggle(_session?.VisibleRooms, r.Index, e.Item.Checked); await Changed(); } };
		_sets.ItemChecked += async (_, e) => { if (!_filling && e.Item.Tag is InteriorEntitySetView s) { Toggle(_session?.VisibleEntitySets, s.Index, e.Item.Checked); await Changed(); } };
		_allRooms.Click += async (_, _) => await SetRooms(_ => true);
		_noRooms.Click += async (_, _) => await SetRooms(_ => false);
		_onlyRoom.Click += async (_, _) =>
		{
			var sel = _rooms.SelectedItems.Cast<ListViewItem>().Select(i => ((InteriorRoomView)i.Tag).Index).ToHashSet();
			if (sel.Count > 0) await SetRooms(r => sel.Contains(r));
		};
		foreach (var c in new[] { _boxes, _portalGuides, _markers, _models }) c.CheckedChanged += async (_, _) => await Changed();
		_view.Click += async (_, _) => await BuildAndView();
		_portals.DoubleClick += async (_, _) =>
		{
			if (_session == null || _portals.SelectedItems.Count == 0 || _portals.SelectedItems[0].Tag is not InteriorPortalView p) return;
			await SetRooms(r => r == p.RoomFrom || r == p.RoomTo);
		};
		Lang.FollowMessages(_report, report: true);
		Theme.Apply(this);
		UpdateButtons();
	}

	static void Toggle(HashSet<int> set, int i, bool on)
	{
		if (set == null) return;
		if (on) set.Add(i); else set.Remove(i);
	}

	protected override async void OnShown(EventArgs e)
	{
		base.OnShown(e);
		if (_provider.InteriorsUnavailableReason is string why) { _status.Text = "Interiors unavailable: " + why; return; }
		await Run("Listing interiors...", () =>
		{
			var rows = _provider.KnownInteriors().Select(i => (new[] { i.Name, i.Where, "" }, (object)i)).ToList();
			return () => { _known.SetItems(rows); _status.Text = $"{rows.Count} interiors"; _ = ReadRoomNames(rows); };
		});
		if (!string.IsNullOrWhiteSpace(_location)) { _where.Text = _location; await OpenLocation(_location); return; }
		if (_file == null) { _status.Text += Lang.T(". Choose one on the left, or type a location (levels.rpf@hexoffset) and press Open."); return; }
		await Run($"Reading {_file.Name}...", () =>
		{
			var list = _provider.InteriorsIn(_file);
			return () => Fill(list, _file.Name);
		});
		if (_interiors.SelectedItem is InteriorListItem first) await OpenInterior(first);
	}

	/// <summary>The names of the rooms come after the list, so that "bank" or "kitchen" can be searched.</summary>
	async Task ReadRoomNames(IReadOnlyList<(string[] Cells, object Tag)> rows)
	{
		await Task.Run(() => Parallel.ForEach(rows, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, (row, loop) =>
		{
			if (IsDisposed) { loop.Stop(); return; }
			var (name, _, location) = ((string, string, string))row.Tag;
			row.Cells[2] = _provider.RoomWordsOf(name, location);
		}));
		if (!IsDisposed) _known.CellsChanged();
	}

	async Task OpenLocation(string location)
	{
		if (string.IsNullOrWhiteSpace(location)) return;
		if (_busy) { _wanted = location; return; } // picked while another one opens: open it next
		await Run($"Reading {location}...", () =>
		{
			var list = _provider.InteriorsAt(location.Trim());
			return () => Fill(list, location.Trim());
		});
		if (_wanted == null && _interiors.SelectedItem is InteriorListItem first) await OpenInterior(first);
		if (_wanted is { } next && !IsDisposed) { _wanted = null; await OpenLocation(next); }
	}

	void Fill(IReadOnlyList<InteriorListItem> list, string what)
	{
		_interiors.Items.Clear();
		foreach (var i in list) _interiors.Items.Add(i);
		if (list.Count == 0) { _status.Text = $"{what}: no interior (MLO archetype) in this file."; return; }
		_status.Text = $"{what}: {list.Count} interiors";
		// a map file can hold several interiors: open the one chosen in the list
		int chosen = list.ToList().FindIndex(i => i.Name == _name);
		_interiors.SelectedIndex = Math.Max(chosen, 0);
	}

	async Task OpenInterior(InteriorListItem item)
	{
		await Run($"Opening {item.Name}...", () =>
		{
			var s = _provider.OpenInterior(item);
			return () =>
			{
				_session = s;
				Text = $"{item.Name} - Interior Viewer";
				FillLists();
				_status.Text = $"{item.Name} ({item.Location})";
			};
		});
		if (_session != null) await BuildAndView();
	}

	void FillLists()
	{
		_filling = true;
		_rooms.BeginUpdate(); _sets.BeginUpdate(); _portals.BeginUpdate();
		_rooms.Items.Clear(); _sets.Items.Clear(); _portals.Items.Clear();
		if (_session != null)
		{
			foreach (var r in _session.Rooms)
				_rooms.Items.Add(new ListViewItem(new[] { $"{r.Index}: {r.Name}", r.Entities.ToString(), r.SetEntities.ToString(), Lang.T(r.Info) }) { Tag = r, Checked = _session.VisibleRooms.Contains(r.Index) });
			foreach (var s in _session.EntitySets)
				_sets.Items.Add(new ListViewItem(new[] { s.Name, s.Entities.ToString(), s.Rooms }) { Tag = s, Checked = _session.VisibleEntitySets.Contains(s.Index) });
			string RoomName(int i) => i >= 0 && i < _session.Rooms.Count ? $"{i}: {_session.Rooms[i].Name}" : i.ToString();
			foreach (var p in _session.Portals)
				_portals.Items.Add(new ListViewItem(new[] { p.Index.ToString(), RoomName(p.RoomFrom), RoomName(p.RoomTo), Lang.T(p.Kind), p.Entities.ToString() }) { Tag = p });
		}
		_rooms.EndUpdate(); _sets.EndUpdate(); _portals.EndUpdate();
		_filling = false;
	}

	async Task SetRooms(Func<int, bool> on)
	{
		if (_session == null) return;
		_session.VisibleRooms.Clear();
		foreach (var r in _session.Rooms) if (on(r.Index)) _session.VisibleRooms.Add(r.Index);
		_filling = true;
		foreach (ListViewItem i in _rooms.Items) i.Checked = _session.VisibleRooms.Contains(((InteriorRoomView)i.Tag).Index);
		_filling = false;
		await Changed();
	}

	async Task Changed()
	{
		if (_session == null) return;
		_session.ShowRoomBoxes = _boxes.Checked;
		_session.ShowPortals = _portalGuides.Checked;
		_session.ShowMarkers = _markers.Checked;
		_session.ShowModels = _models.Checked;
		if (_auto.Checked) await BuildAndView();
	}

	async Task BuildAndView()
	{
		if (_session == null || _busy) return;
		var session = _session;
		session.ShowRoomBoxes = _boxes.Checked;
		session.ShowPortals = _portalGuides.Checked;
		session.ShowMarkers = _markers.Checked;
		session.ShowModels = _models.Checked;
		await Run($"Building {session.Name}...", () =>
		{
			var (pack, report) = session.Build();
			return () =>
			{
				_report.Text = report.Replace("\r\n", "\n").Replace("\n", Environment.NewLine);
				if (pack?.Piece == null) { _status.Text = "Nothing to show."; return; }
				if (_preview == null || _preview.IsDisposed)
				{
					_preview = new PreviewForm(null) { Width = Math.Min(1500, Screen.FromControl(this).WorkingArea.Width), Height = Math.Min(850, Screen.FromControl(this).WorkingArea.Height) };
					ExploreForm.ShowModelPreview(_preview, this);
				}
				_preview.LoadPiecePack(pack, _manager);
				_preview.Text = $"{session.Name} - Interior Viewer";
				_status.Text = $"{session.Name}: {session.VisibleRooms.Count}/{session.Rooms.Count} rooms, {session.VisibleEntitySets.Count}/{session.EntitySets.Count} entity sets";
			};
		});
	}

	async Task Run(string what, Func<Action> work)
	{
		if (_busy) return;
		_busy = true; UpdateButtons();
		_status.Text = what;
		UseWaitCursor = true;
		try
		{
			var done = await Task.Run(work);
			if (await ExploreForm.WhenShown(this)) done?.Invoke();
		}
		catch (Exception ex)
		{
			_status.Text = "Failed: " + ex.Message;
			_report.Text = ex.ToString();
		}
		finally
		{
			UseWaitCursor = false;
			_busy = false; UpdateButtons();
		}
	}

	void UpdateButtons()
	{
		bool s = _session != null && !_busy;
		foreach (var b in new Control[] { _allRooms, _noRooms, _onlyRoom, _view }) b.Enabled = s;
		_open.Enabled = !_busy;
	}
}
