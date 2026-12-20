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
/// it to GLB rigged to the vehicle skeleton.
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
    readonly ListView _list = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false };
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
        bar.Controls.AddRange(new Control[] { L("LOD"), _lod, _body, _wheels, L("Rim"), _rim, L("Tyre"), _tyre, _auto, _view, _export });
        var tip = new ToolTip();
        tip.SetToolTip(_lod, "0 = <name>_hi (highest detail), 1 = _mid, 2 = the bare model. Parts, rims and tyres use the same level.");
        tip.SetToolTip(_auto, "Rebuild the preview after every change.");
        tip.SetToolTip(_rim, "The game's own rim for each configuration is not read yet: a street rim is the default.");

        _parts.Columns.Add(new DataGridViewCheckBoxColumn { Name = "on", HeaderText = "Fit", Width = 40 });
        _parts.Columns.Add(new DataGridViewTextBoxColumn { Name = "kind", HeaderText = "Kind", Width = 70, ReadOnly = true });
        _parts.Columns.Add(new DataGridViewTextBoxColumn { Name = "name", HeaderText = "Part", Width = 260, ReadOnly = true });
        _parts.Columns.Add(new DataGridViewComboBoxColumn { Name = "mount", HeaderText = "Mount bone", Width = 170, FlatStyle = FlatStyle.Flat });
        _parts.Columns.Add(new DataGridViewTextBoxColumn { Name = "notes", HeaderText = "Last build", Width = 420, ReadOnly = true });

        var rightSplit = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterDistance = 380 };
        rightSplit.Panel1.Controls.Add(_parts);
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
        _parts.CurrentCellDirtyStateChanged += (_, _) => { if (_parts.IsCurrentCellDirty && _parts.CurrentCell is DataGridViewCheckBoxCell or DataGridViewComboBoxCell) _parts.CommitEdit(DataGridViewDataErrorContexts.Commit); };
        _parts.CellValueChanged += async (_, e) => { if (PartEdited(e.RowIndex, e.ColumnIndex)) await Changed(); };
        _parts.DataError += (_, e) => e.ThrowException = false;
        _view.Click += async (_, _) => await BuildAndView();
        _export.Click += async (_, _) => await ExportNow();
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
            return () => { _session = s; FillSession(); _status.Text = $"{s.Model}: {s.Parts.Count} tuning part(s)."; };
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
        _filling = false;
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
                cell.Items.Add("(automatic)");
                foreach (var b in _session.MountBones) cell.Items.Add(b);
                if (!string.IsNullOrEmpty(p.MountBone) && !cell.Items.Contains(p.MountBone)) cell.Items.Add(p.MountBone);
                cell.Value = string.IsNullOrEmpty(p.MountBone) ? "(automatic)" : p.MountBone;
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
                p.MountBone = v is null or "(automatic)" ? "" : v;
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
                    _preview.Show(this);
                }
                _preview.LoadPiecePack(pack, _manager);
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

    async Task Run(string what, Func<Action> work)
    {
        if (_busy) return;
        _busy = true; UpdateButtons();
        _status.Text = what;
        UseWaitCursor = true;
        try
        {
            var done = await Task.Run(work);
            done?.Invoke();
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
        _list.Enabled = !_busy;
    }
}
