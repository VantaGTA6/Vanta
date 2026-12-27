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
/// Vehicle panel: search the game's vehicles, choose LOD, rim and tyre, turn the body, wheels and tuning parts on and off
/// (each part's mount bone automatic or chosen), view the assembled vehicle in a preview window (orbit camera) and export
/// it to GLB rigged to the vehicle skeleton. With the game's vehicle data: configurations (rims, tyres, parts and their
/// mounts), paint, plates, liveries, lights, sirens and moving parts.
/// </summary>
public sealed class VehicleViewerForm : Form
{
    readonly IVehicleProvider _provider;
    readonly FileManager _manager;
    IReadOnlyList<VehicleListItem> _all = Array.Empty<VehicleListItem>();
    VehicleSession _session;
    PreviewForm _preview;
    bool _busy, _filling;

    readonly TextBox _search = new() { Dock = DockStyle.Top, PlaceholderText = "Search vehicles (every word must match)" };
    readonly ListView _list = new ThemeListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false };
    readonly NumericUpDown _lod = new() { Minimum = 0, Maximum = 2, Width = 45 };
    readonly CheckBox _body = new() { Text = "Body", AutoSize = true, Checked = true };
    readonly CheckBox _wheels = new() { Text = "Wheels", AutoSize = true, Checked = true };
    readonly CheckBox _auto = new() { Text = "Auto view", AutoSize = true, Checked = true };
    readonly ComboBox _rim = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 210 };
    readonly ComboBox _tyre = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170 };
    readonly Button _view = new() { Text = "View", AutoSize = true };
    readonly Button _export = new() { Text = "Export GLB...", AutoSize = true };
    readonly DataGridView _parts = new() { Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false, RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect };
    readonly TextBox _report = new() { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Font = new Font(FontFamily.GenericMonospace, 8.5f) };
    readonly Label _status = new() { Dock = DockStyle.Bottom, AutoSize = false, Height = 20, TextAlign = ContentAlignment.MiddleLeft };
    readonly ComboBox _config = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 230 };
    // paint
    readonly ComboBox _preset = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 230 };
    readonly PaintRow[] _paintRows = new PaintRow[4];
    // plate and livery
    readonly ComboBox _livery = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
    readonly ComboBox _plateDesign = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
    readonly TextBox _plate = new() { Width = 120, MaxLength = 8, CharacterCasing = CharacterCasing.Upper, PlaceholderText = "sample text" };
    // lights and motion
    readonly CheckBox _lights = new() { Text = "Head and tail lights", AutoSize = true };
    readonly CheckBox _brakes = new() { Text = "Brake lights", AutoSize = true };
    readonly CheckBox _indicators = new() { Text = "Hazard indicators", AutoSize = true };
    readonly CheckBox _sirens = new() { Text = "Sirens", AutoSize = true };
    readonly CheckBox _doors = new() { Text = "Doors open", AutoSize = true };
    readonly CheckBox _bonnet = new() { Text = "Bonnet open", AutoSize = true };
    readonly CheckBox _boot = new() { Text = "Boot open", AutoSize = true };
    readonly CheckBox _spin = new() { Text = "Wheels turn", AutoSize = true };
    readonly TrackBar _steer = new() { Minimum = -10, Maximum = 10, Value = 0, TickFrequency = 5, Width = 160, AutoSize = false, Height = 30 };
    readonly Button _sirenSound = new() { Text = "Play siren", AutoSize = true };
    System.Media.SoundPlayer _player;
    System.IO.MemoryStream _playerStream;

    /// <summary>One paint channel: name, swatch, colour list and a picker.</summary>
    sealed class PaintRow
    {
        public string Name;
        public Label Swatch;
        public ComboBox Choice;
        public Button Pick;
        public uint? Value;
    }

    public VehicleViewerForm(IVehicleProvider provider, FileManager manager)
    {
        _provider = provider;
        _manager = manager;
        Text = "Vehicle Viewer - Vanta";
        Width = 1250; Height = 780;
        StartPosition = FormStartPosition.CenterParent;

        _list.Columns.Add("Model", 180);
        _list.Columns.Add("Parts", 50, HorizontalAlignment.Right);
        _list.Columns.Add("LODs", 45, HorizontalAlignment.Right);
        var left = new Panel { Dock = DockStyle.Fill };
        left.Controls.Add(_list);
        left.Controls.Add(_search);

        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, Padding = new Padding(2) };
        Label L(string t) => new() { Text = t, AutoSize = true, Margin = new Padding(9, 7, 3, 0) };
        bar.Controls.AddRange(new Control[] { L("Configuration"), _config, L("LOD"), _lod, _body, _wheels, L("Rim"), _rim, L("Tyre"), _tyre, _auto, _view, _export });
        bar.SetFlowBreak(_wheels, true);
        bar.KeepPairs();
        var tip = new ToolTip();
        tip.SetToolTip(_lod, Lang.T("0 = <name>_hi (highest detail), 1 = _mid, 2 = the bare model. Parts, rims and tyres use the same level."));
        tip.SetToolTip(_auto, Lang.T("Rebuild the preview after every change."));
        tip.SetToolTip(_rim, Lang.T("The configuration's rim; any other can be chosen."));
        tip.SetToolTip(_config, Lang.T("The vehicle's configurations from the game data: each fits its own rims, tyres and parts on their bones."));
        tip.SetToolTip(_plate, Lang.T("Plate text: A-Z, 0-9 and spaces, up to 8 characters. Empty = the plate's own sample text."));
        tip.SetToolTip(_plateDesign, Lang.T("Plate design from the game's plate table."));
        tip.SetToolTip(_sirenSound, Lang.T("Play the siren loop (again to stop)."));

        _parts.Columns.Add(new DataGridViewCheckBoxColumn { Name = "on", HeaderText = "Fit", Width = 40 });
        _parts.Columns.Add(new DataGridViewTextBoxColumn { Name = "kind", HeaderText = "Kind", Width = 60, ReadOnly = true });
        _parts.Columns.Add(new DataGridViewTextBoxColumn { Name = "name", HeaderText = "Part", Width = 190, ReadOnly = true });
        _parts.Columns.Add(new DataGridViewComboBoxColumn { Name = "mount", HeaderText = "Mount bone", Width = 170, FlatStyle = FlatStyle.Flat });
        _parts.Columns.Add(new DataGridViewTextBoxColumn { Name = "notes", HeaderText = "Last build", Width = 420, ReadOnly = true });

        var tabs = new TabControl { Dock = DockStyle.Fill };
        var partsTab = new TabPage("Parts");
        partsTab.Controls.Add(_parts);
        tabs.TabPages.Add(partsTab);
        tabs.TabPages.Add(PaintPage());
        tabs.TabPages.Add(PlatePage());
        tabs.TabPages.Add(MotionPage());
        var rightSplit = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterDistance = 380 };
        rightSplit.Panel1.Controls.Add(tabs);
        rightSplit.Panel2.Controls.Add(_report);
        var right = new Panel { Dock = DockStyle.Fill };
        right.Controls.Add(rightSplit);
        right.Controls.Add(bar);

        var split = new SplitContainer { Dock = DockStyle.Fill, SplitterDistance = 300 };
        split.Panel1.Controls.Add(left);
        split.Panel2.Controls.Add(right);
        Controls.Add(split);
        Controls.Add(_status);

        _search.TextChanged += (_, _) => FillList();
        _list.SelectedIndexChanged += async (_, _) => await OpenSelected();
        _lod.ValueChanged += async (_, _) => await Changed();
        _body.CheckedChanged += async (_, _) => await Changed();
        _wheels.CheckedChanged += async (_, _) => await Changed();
        _rim.SelectedIndexChanged += async (_, _) => await Changed();
        _tyre.SelectedIndexChanged += async (_, _) => await Changed();
        _config.SelectedIndexChanged += async (_, _) => await ConfigChanged();
        _preset.SelectedIndexChanged += async (_, _) => await PresetChanged();
        _livery.SelectedIndexChanged += async (_, _) => { if (_filling || _session == null) return; _session.Livery = _livery.SelectedIndex - 1; await Changed(); };
        _plateDesign.SelectedIndexChanged += async (_, _) => { if (_filling || _session == null) return; _session.Plate = _plateDesign.SelectedIndex - 1; await Changed(); };
        _plate.Leave += async (_, _) => await PlateChanged();
        _plate.KeyDown += async (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await PlateChanged(); } };
        foreach (var c in new[] { _lights, _brakes, _indicators, _sirens, _doors, _bonnet, _boot, _spin }) c.CheckedChanged += (_, _) => EffectsChanged();
        _steer.ValueChanged += (_, _) => EffectsChanged();
        _sirenSound.Click += (_, _) => ToggleSirenSound();
        FormClosed += (_, _) => StopSirenSound();
        _parts.CurrentCellDirtyStateChanged += (_, _) => { if (_parts.IsCurrentCellDirty && _parts.CurrentCell is DataGridViewCheckBoxCell or DataGridViewComboBoxCell) _parts.CommitEdit(DataGridViewDataErrorContexts.Commit); };
        _parts.CellValueChanged += async (_, e) => { if (PartEdited(e.RowIndex, e.ColumnIndex)) await Changed(); };
        _parts.DataError += (_, e) => e.ThrowException = false;
        _view.Click += async (_, _) => await BuildAndView();
        _export.Click += async (_, _) => await ExportNow();
        Lang.FollowMessages(_report, report: true);
        Lang.FollowCells(_parts, "notes", Lang.Report);
        Theme.Apply(this);
        UpdateButtons();
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        await Run("Listing vehicles (reading the model index)...", () =>
        {
            var why = _provider.VehiclesUnavailableReason;
            if (why != null) return (Action)(() => { _status.Text = "Vehicles unavailable: " + why; _report.Text = why; });
            var list = _provider.ListVehicles();
            return () => { _all = list; FillList(); _status.Text = $"{list.Count} vehicles"; };
        });
    }

    void FillList()
    {
        var words = (_search.Text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var v in _all.Where(v => words.All(w => v.Model.Contains(w, StringComparison.OrdinalIgnoreCase))))
            _list.Items.Add(new ListViewItem(new[] { v.Model, v.Parts.ToString(), v.Lods.ToString() }) { Tag = v });
        _list.EndUpdate();
    }

    async Task OpenSelected()
    {
        if (_busy || _list.SelectedItems.Count == 0 || _list.SelectedItems[0].Tag is not VehicleListItem item) return;
        await Run($"Opening {item.Model}...", () =>
        {
            var s = _provider.OpenVehicle(item.Model);
            return () => { StopSirenSound(); _session = s; FillSession(); _status.Text = $"{s.Model}: {s.Parts.Count} part(s), {s.Configurations.Count} configuration(s)."; };
        });
        if (_session != null && _auto.Checked) await BuildAndView();
    }

    void FillSession()
    {
        _filling = true;
        _lod.Maximum = Math.Max(0, _session.Lods - 1);
        _lod.Value = Math.Min(_session.Lod, _lod.Maximum);
        _body.Checked = _session.ShowBody;
        _wheels.Checked = _session.ShowWheels;
        _rim.Items.Clear(); _rim.Items.Add("(none)"); foreach (var r in _session.Rims) _rim.Items.Add(r);
        _tyre.Items.Clear(); _tyre.Items.Add("(none)"); foreach (var t in _session.Tyres) _tyre.Items.Add(t);
        _rim.SelectedIndex = _session.Rim + 1;
        _tyre.SelectedIndex = _session.Tyre + 1;
        _config.Items.Clear();
        _config.Items.Add(_session.Configurations.Count == 0 ? "(no game data)" : "(none: heuristic)");
        foreach (var c in _session.Configurations) _config.Items.Add(c);
        _config.SelectedIndex = _session.Configuration + 1;
        _livery.Items.Clear(); _livery.Items.Add("(none)");
        foreach (var l in _session.Liveries) _livery.Items.Add(l);
        _livery.SelectedIndex = Math.Clamp(_session.Livery + 1, 0, _livery.Items.Count - 1);
        _plateDesign.Items.Clear(); _plateDesign.Items.Add("(model's own)");
        foreach (var p in _session.Plates) _plateDesign.Items.Add(p);
        _plateDesign.SelectedIndex = Math.Clamp(_session.Plate + 1, 0, _plateDesign.Items.Count - 1);
        _plate.Text = _session.PlateText;
        var e = _session.Effects;
        _lights.Checked = e.Lights; _brakes.Checked = e.Brakes; _indicators.Checked = e.Indicators; _sirens.Checked = e.Sirens;
        _doors.Checked = e.DoorsOpen; _bonnet.Checked = e.BonnetOpen; _boot.Checked = e.BootOpen; _spin.Checked = e.WheelsSpin;
        _steer.Value = Math.Clamp((int)MathF.Round(e.Steer * 10), -10, 10);
        _filling = false;
        FillPaint();
        FillParts();
    }

    void FillParts()
    {
        _filling = true;
        _parts.Rows.Clear();
        if (_session != null)
            foreach (var p in _session.Parts)
            {
                int r = _parts.Rows.Add();
                var row = _parts.Rows[r];
                row.Tag = p;
                row.Cells["on"].Value = p.Enabled;
                row.Cells["kind"].Value = p.Kind;
                row.Cells["name"].Value = p.Name;
                var cell = (DataGridViewComboBoxCell)row.Cells["mount"];
                cell.Items.Add(Lang.T("(automatic)"));
                foreach (var b in _session.MountBones) cell.Items.Add(b);
                if (!string.IsNullOrEmpty(p.MountBone) && !cell.Items.Contains(p.MountBone)) cell.Items.Add(p.MountBone);
                cell.Value = string.IsNullOrEmpty(p.MountBone) ? Lang.T("(automatic)") : p.MountBone;
                row.Cells["notes"].Value = p.Notes;
            }
        _filling = false;
        UpdateButtons();
    }

    /// <summary>Apply a grid edit to its part; true when the vehicle must be rebuilt.</summary>
    bool PartEdited(int rowIndex, int col)
    {
        if (_filling || _session == null || rowIndex < 0 || _parts.Rows[rowIndex].Tag is not VehiclePartView p) return false;
        var cell = _parts.Rows[rowIndex].Cells[col];
        switch (_parts.Columns[col].Name)
        {
            case "on": p.Enabled = cell.Value is true; return true;
            case "mount":
                var v = cell.Value as string;
                p.MountBone = v == null || v == "(automatic)" || v == Lang.T("(automatic)") ? "" : v;
                return p.Enabled;
        }
        return false;
    }

    void ReadSettings()
    {
        _session.Lod = (int)_lod.Value;
        _session.ShowBody = _body.Checked;
        _session.ShowWheels = _wheels.Checked;
        _session.Rim = _rim.SelectedIndex - 1;
        _session.Tyre = _tyre.SelectedIndex - 1;
    }

    async Task Changed()
    {
        if (_filling || _session == null) return;
        ReadSettings();
        if (_auto.Checked) await BuildAndView();
    }

    async Task BuildAndView()
    {
        if (_session == null || _busy) return;
        _parts.EndEdit();
        ReadSettings();
        var session = _session;
        await Run($"Assembling {session.Model}...", () =>
        {
            var (pack, report) = session.Build();
            return () =>
            {
                bool hadBones = _parts.Rows.Count > 0 && ((DataGridViewComboBoxCell)_parts.Rows[0].Cells["mount"]).Items.Count > 1;
                if (hadBones) RefreshNotes(); else FillParts();
                _report.Text = report;
                if (pack?.Piece == null) { _status.Text = "Nothing to show."; return; }
                if (_preview == null || _preview.IsDisposed)
                {
                    _preview = new PreviewForm(null) { Width = Math.Min(1500, Screen.FromControl(this).WorkingArea.Width), Height = Math.Min(850, Screen.FromControl(this).WorkingArea.Height) };
                    ExploreForm.ShowModelPreview(_preview, this);
                    _preview.Scene.Camera.TargetRotation = _preview.Scene.Camera.CurrentRotation = new System.Numerics.Vector3(MathF.PI - 0.6f, 0.25f, 0); // three quarters, from the front
                }
                var animated = session.CanAnimate;
                if (animated) _preview.LoadAnimatedPiecePack(pack, _manager, e => session.CreateAnimator(e));
                else _preview.LoadPiecePack(pack, _manager);
                _preview.Text = $"{session.Model} - Vehicle Viewer";
                _status.Text = $"{session.Model}: assembled (LOD {session.Lod}).";
            };
        });
    }

    void RefreshNotes()
    {
        foreach (DataGridViewRow row in _parts.Rows)
            if (row.Tag is VehiclePartView p) row.Cells["notes"].Value = p.Notes;
    }

    async Task ExportNow()
    {
        if (_session == null || _busy) return;
        _parts.EndEdit();
        using var dialog = new FolderBrowserDialog { Description = "Folder for <model>/<model>.glb (+ textures)", UseDescriptionForTitle = true };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        ReadSettings();
        var session = _session; var folder = dialog.SelectedPath;
        await Run($"Exporting {session.Model}...", () =>
        {
            var report = session.Export(folder);
            return () => { RefreshNotes(); _report.Text = report; _status.Text = $"{session.Model}: exported to {folder}"; };
        });
    }

    static Label L2(string t) => new() { Text = t, AutoSize = true, Margin = new Padding(6, 7, 3, 0) };

    static FlowLayoutPanel Line() => new() { AutoSize = true, WrapContents = false, Margin = new Padding(0, 2, 0, 2) };

    TabPage PaintPage()
    {
        var page = new TabPage("Paint");
        var col = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(4) };
        var top = Line();
        top.Controls.AddRange(new Control[] { L2("Preset"), _preset });
        col.Controls.Add(top);
        string[] names = { "Primary (body)", "Secondary (trim paint)", "Pearl", "Wheels" };
        for (int i = 0; i < 4; i++)
        {
            int k = i;
            var row = new PaintRow { Name = names[i] };
            row.Swatch = new Label { Width = 40, Height = 22, Margin = new Padding(6, 3, 3, 0), BorderStyle = BorderStyle.FixedSingle };
            row.Swatch.Paint += (_, e) => PaintSwatch(e.Graphics, row.Swatch.ClientRectangle, row.Value);
            row.Choice = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 230 };
            row.Pick = new Button { Text = "Pick...", AutoSize = true };
            row.Choice.SelectedIndexChanged += async (_, _) => await PaintChosen(k);
            row.Pick.Click += async (_, _) => await PaintPicked(k);
            _paintRows[i] = row;
            var line = Line();
            line.Controls.AddRange(new Control[] { new Label { Text = names[i], AutoSize = false, Width = 150, Margin = new Padding(6, 7, 3, 0) }, row.Swatch, row.Choice, row.Pick });
            col.Controls.Add(line);
        }
        col.Controls.Add(new Label { AutoSize = true, Margin = new Padding(6, 8, 3, 0), MaximumSize = new Size(560, 0),
            Text = "Every part takes the colour the game data gives its part id. The body paint is the configuration's colour unless one is chosen here; secondary recolours the other painted parts, pearl mixes into the body paint, wheels recolours the painted parts of the rims." });
        page.Controls.Add(col);
        return page;
    }

    TabPage PlatePage()
    {
        var page = new TabPage("Plate & livery");
        var col = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(4) };
        var a = Line(); a.Controls.AddRange(new Control[] { new Label { Text = "Livery", AutoSize = false, Width = 90, Margin = new Padding(6, 7, 3, 0) }, _livery });
        var c = Line(); c.Controls.AddRange(new Control[] { new Label { Text = "Plate", AutoSize = false, Width = 90, Margin = new Padding(6, 7, 3, 0) }, _plateDesign });
        var b = Line(); b.Controls.AddRange(new Control[] { new Label { Text = "Plate text", AutoSize = false, Width = 90, Margin = new Padding(6, 7, 3, 0) }, _plate });
        col.Controls.Add(a); col.Controls.Add(c); col.Controls.Add(b);
        page.Controls.Add(col);
        return page;
    }

    TabPage MotionPage()
    {
        var page = new TabPage("Lights & motion");
        var col = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(4) };
        var a = Line(); a.Controls.AddRange(new Control[] { _lights, _brakes, _indicators, _sirens, _sirenSound });
        var b = Line(); b.Controls.AddRange(new Control[] { _doors, _bonnet, _boot, _spin, L2("Steer"), _steer });
        col.Controls.Add(a); col.Controls.Add(b);
        col.Controls.Add(new Label { AutoSize = true, Margin = new Padding(6, 8, 3, 0), MaximumSize = new Size(560, 0),
            Text = "Changes here show in the open preview without a rebuild. The export carries the lamps, the siren pattern and an open/close and wheel animation." });
        page.Controls.Add(col);
        return page;
    }

    static void PaintSwatch(Graphics g, Rectangle r, uint? argb)
    {
        if (argb is { } c)
        {
            using var b = new SolidBrush(Color.FromArgb(255, Color.FromArgb((int)c)));
            g.FillRectangle(b, r);
        }
        else
        {
            using var h = new System.Drawing.Drawing2D.HatchBrush(System.Drawing.Drawing2D.HatchStyle.ForwardDiagonal, Color.Gray, Color.Transparent);
            g.FillRectangle(h, r);
        }
    }

    uint? GetPaint(int k) => k switch { 0 => _session.Paint.Primary, 1 => _session.Paint.Secondary, 2 => _session.Paint.Pearl, _ => _session.Paint.Wheel };

    void SetPaint(int k, uint? v)
    {
        switch (k) { case 0: _session.Paint.Primary = v; break; case 1: _session.Paint.Secondary = v; break; case 2: _session.Paint.Pearl = v; break; default: _session.Paint.Wheel = v; break; }
    }

    void FillPaint()
    {
        _filling = true;
        _preset.Items.Clear();
        _preset.Items.Add("(configuration)");
        foreach (var p in _session.PaintPresets) _preset.Items.Add(p.Name);
        _preset.SelectedIndex = 0;
        for (int k = 0; k < 4; k++)
        {
            var row = _paintRows[k];
            row.Choice.Items.Clear();
            row.Choice.Items.Add("(vehicle's own)");
            row.Choice.Items.Add("(custom)");
            foreach (var c in _session.Colours) row.Choice.Items.Add(c.Name);
            ShowPaint(k);
        }
        _filling = false;
    }

    void ShowPaint(int k)
    {
        var row = _paintRows[k];
        row.Value = GetPaint(k);
        int i = row.Value is { } v ? _session.Colours.ToList().FindIndex(c => c.Argb == v) : -1;
        bool was = _filling; _filling = true;
        row.Choice.SelectedIndex = row.Value == null ? 0 : i >= 0 ? i + 2 : 1;
        _filling = was;
        row.Swatch.Invalidate();
    }

    async Task PaintChosen(int k)
    {
        if (_filling || _session == null) return;
        int i = _paintRows[k].Choice.SelectedIndex;
        if (i == 1) return; // custom: set by the picker
        SetPaint(k, i <= 0 ? null : _session.Colours[i - 2].Argb);
        ShowPaint(k);
        await Changed();
    }

    async Task PaintPicked(int k)
    {
        if (_session == null) return;
        using var dialog = new ColorDialog { FullOpen = true, AnyColor = true };
        if (GetPaint(k) is { } v) dialog.Color = Color.FromArgb((int)v);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        SetPaint(k, 0xff000000u | (uint)(dialog.Color.ToArgb() & 0xffffff));
        ShowPaint(k);
        await Changed();
    }

    async Task PresetChanged()
    {
        if (_filling || _session == null) return;
        int i = _preset.SelectedIndex;
        if (i <= 0) _session.Paint.Clear();
        else
        {
            var p = _session.PaintPresets[i - 1];
            _session.Paint.Primary = p.Primary; _session.Paint.Secondary = p.Secondary; _session.Paint.Pearl = p.Pearl; _session.Paint.Wheel = p.Wheel;
        }
        for (int k = 0; k < 4; k++) ShowPaint(k);
        await Changed();
    }

    async Task ConfigChanged()
    {
        if (_filling || _session == null) return;
        var session = _session;
        int i = _config.SelectedIndex - 1;
        await Run("Applying the configuration...", () =>
        {
            session.Configuration = i;
            return () => { FillSession(); };
        });
        if (_auto.Checked) await BuildAndView();
    }

    async Task PlateChanged()
    {
        if (_filling || _session == null) return;
        var t = new string((_plate.Text ?? "").ToUpperInvariant().Where(c => c is >= 'A' and <= 'Z' or >= '0' and <= '9' or ' ').ToArray());
        if (t == _session.PlateText) return;
        _session.PlateText = t;
        await Changed();
    }

    void EffectsChanged()
    {
        if (_filling || _session == null) return;
        var e = _session.Effects;
        e.Lights = _lights.Checked; e.Brakes = _brakes.Checked; e.Indicators = _indicators.Checked; e.Sirens = _sirens.Checked;
        e.DoorsOpen = _doors.Checked; e.BonnetOpen = _bonnet.Checked; e.BootOpen = _boot.Checked; e.WheelsSpin = _spin.Checked;
        e.Steer = _steer.Value / 10f;
    }

    void ToggleSirenSound()
    {
        if (_player != null) { StopSirenSound(); return; }
        if (_session == null) return;
        byte[] wav;
        try { wav = _session.SirenSound(); }
        catch (Exception ex) when (ex is System.IO.IOException or System.IO.InvalidDataException or InvalidOperationException) { _status.Text = "Siren: " + ex.Message; return; }
        if (wav == null) { _status.Text = "No siren sound found for this vehicle."; return; }
        _playerStream = new System.IO.MemoryStream(wav);
        _player = new System.Media.SoundPlayer(_playerStream);
        try { _player.PlayLooping(); _sirenSound.Text = "Stop siren"; }
        catch (InvalidOperationException ex) { _status.Text = "Siren: " + ex.Message; StopSirenSound(); }
    }

    void StopSirenSound()
    {
        _player?.Stop();
        _player?.Dispose();
        _playerStream?.Dispose();
        _player = null; _playerStream = null;
        _sirenSound.Text = "Play siren";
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
        bool open = _session != null && !_busy;
        _view.Enabled = _export.Enabled = _parts.Enabled = _rim.Enabled = _tyre.Enabled = _lod.Enabled = _body.Enabled = _wheels.Enabled = open;
        _config.Enabled = open && _session.Configurations.Count > 0;
        _preset.Enabled = _livery.Enabled = _plate.Enabled = open;
        foreach (var r in _paintRows) if (r != null) r.Choice.Enabled = r.Pick.Enabled = open;
        _livery.Enabled = open && _session.Liveries.Count > 0;
        _plate.Enabled = _plateDesign.Enabled = open && _session.HasPlates;
        _sirens.Enabled = _sirenSound.Enabled = open && _session.HasSirens;
        _list.Enabled = !_busy;
    }
}
