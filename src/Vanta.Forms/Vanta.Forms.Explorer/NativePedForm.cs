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
/// Native ped panel: search the game's peds, pick an outfit, review and change its parts (entry, enabled, tint row),
/// view the assembled ped in a preview window and export it to GLB (+ .hair.glb).
/// Every part shows how its identity was established (Confirmed / Provisional / UserChosen / Ambiguous / Unresolved).
/// </summary>
public sealed class NativePedForm : Form
{
    readonly INativePedProvider _provider;
    readonly FileManager _manager;
    IReadOnlyList<NativePedListItem> _all = Array.Empty<NativePedListItem>();
    NativePedSession _session;
    PreviewForm _preview;
    bool _busy, _filling;

    readonly TextBox _search = new() { Dock = DockStyle.Top, PlaceholderText = "Search peds (every word must match: name or group)" };
    readonly ListView _list = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false, ShowGroups = true };
    readonly ComboBox _outfit = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 360 };
    readonly NumericUpDown _lod = new() { Minimum = 0, Maximum = 2, Width = 45 };
    readonly CheckBox _strict = new() { Text = "Strict identity", AutoSize = true };
    readonly Button _view = new() { Text = "View", AutoSize = true };
    readonly Button _export = new() { Text = "Export GLB...", AutoSize = true };
    readonly DataGridView _parts = new() { Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false, RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None };
    readonly TextBox _report = new() { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Font = new Font(FontFamily.GenericMonospace, 8.5f) };
    readonly Label _status = new() { Dock = DockStyle.Bottom, AutoSize = false, Height = 20, TextAlign = ContentAlignment.MiddleLeft };

    public NativePedForm(INativePedProvider provider, FileManager manager)
    {
        _provider = provider;
        _manager = manager;
        Text = "Native Ped Viewer - Vanta";
        Width = 1250; Height = 780;
        StartPosition = FormStartPosition.CenterParent;

        _list.Columns.Add("Model", 200);
        _list.Columns.Add("Outfits", 55, HorizontalAlignment.Right);
        _list.Columns.Add("Parts", 50, HorizontalAlignment.Right);
        var left = new Panel { Dock = DockStyle.Fill };
        left.Controls.Add(_list);
        left.Controls.Add(_search);

        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, Padding = new Padding(2) };
        bar.Controls.AddRange(new Control[]
        {
            new Label { Text = "Outfit", AutoSize = true, Margin = new Padding(3, 7, 3, 0) }, _outfit,
            new Label { Text = "LOD", AutoSize = true, Margin = new Padding(9, 7, 3, 0) }, _lod, _strict, _view, _export,
        });
        new ToolTip().SetToolTip(_strict, "Never load a part whose archive entry was chosen by a ranking (same-name entries). Ambiguous parts stay out until you pick an entry.");
        new ToolTip().SetToolTip(_lod, "0 = highest detail. Parts with several same-name entries are ranked by vertex count.");

        _parts.Columns.Add(new DataGridViewCheckBoxColumn { Name = "on", HeaderText = "Show", Width = 45 });
        _parts.Columns.Add(new DataGridViewTextBoxColumn { Name = "slot", HeaderText = "Slot", Width = 80, ReadOnly = true });
        _parts.Columns.Add(new DataGridViewTextBoxColumn { Name = "drawable", HeaderText = "Drawable", Width = 270, ReadOnly = true });
        _parts.Columns.Add(new DataGridViewTextBoxColumn { Name = "evidence", HeaderText = "Identity", Width = 85, ReadOnly = true });
        _parts.Columns.Add(new DataGridViewComboBoxColumn { Name = "entry", HeaderText = "Archive entry", Width = 190, FlatStyle = FlatStyle.Flat });
        _parts.Columns.Add(new DataGridViewTextBoxColumn { Name = "tint", HeaderText = "Tint row", Width = 60 });
        _parts.Columns.Add(new DataGridViewTextBoxColumn { Name = "notes", HeaderText = "Why / notes", Width = 600, ReadOnly = true });

        var rightSplit = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterDistance = 330 };
        rightSplit.Panel1.Controls.Add(_parts);
        rightSplit.Panel2.Controls.Add(_report);
        var right = new Panel { Dock = DockStyle.Fill };
        right.Controls.Add(rightSplit);
        right.Controls.Add(bar);

        var split = new SplitContainer { Dock = DockStyle.Fill, SplitterDistance = 320 };
        split.Panel1.Controls.Add(left);
        split.Panel2.Controls.Add(right);
        Controls.Add(split);
        Controls.Add(_status);

        _search.TextChanged += (_, _) => FillList();
        _list.SelectedIndexChanged += async (_, _) => await OpenSelected();
        _outfit.SelectedIndexChanged += (_, _) => { if (!_filling && _session != null && _outfit.SelectedIndex >= 0) { _session.Outfit = _outfit.SelectedIndex; FillParts(); } };
        _parts.CurrentCellDirtyStateChanged += (_, _) => { if (_parts.IsCurrentCellDirty && _parts.CurrentCell is DataGridViewCheckBoxCell or DataGridViewComboBoxCell) _parts.CommitEdit(DataGridViewDataErrorContexts.Commit); };
        _parts.CellValueChanged += (_, e) => PartEdited(e.RowIndex, e.ColumnIndex);
        _parts.DataError += (_, e) => e.ThrowException = false;
        _view.Click += async (_, _) => await BuildAndView();
        _export.Click += async (_, _) => await ExportNow();
        Theme.Apply(this);
        UpdateButtons();
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        await Run("Listing native peds...", () =>
        {
            var why = _provider.NativePedsUnavailableReason;
            if (why != null) return (Action)(() => { _status.Text = "Native peds unavailable: " + why; _report.Text = why; });
            var list = _provider.ListNativePeds();
            return () => { _all = list; FillList(); _status.Text = $"{list.Count} native peds"; };
        });
    }

    void FillList()
    {
        var words = (_search.Text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var hits = _all.Where(p => words.All(w => p.Model.Contains(w, StringComparison.OrdinalIgnoreCase) || p.Group.Contains(w, StringComparison.OrdinalIgnoreCase)));
        _list.BeginUpdate();
        _list.Items.Clear(); _list.Groups.Clear();
        var groups = new Dictionary<string, ListViewGroup>();
        foreach (var p in hits)
        {
            if (!groups.TryGetValue(p.Group, out var g)) _list.Groups.Add(g = groups[p.Group] = new ListViewGroup(p.Group, p.Group));
            _list.Items.Add(new ListViewItem(new[] { p.Model, p.Outfits > 0 ? p.Outfits.ToString() : "-", p.Drawables.ToString() }, g) { Tag = p });
        }
        _list.EndUpdate();
    }

    async Task OpenSelected()
    {
        if (_busy || _list.SelectedItems.Count == 0 || _list.SelectedItems[0].Tag is not NativePedListItem item) return;
        await Run($"Opening {item.Model}...", () =>
        {
            var s = _provider.OpenNativePed(item.Model);
            return () => { _session = s; FillSession(); _status.Text = $"{s.Model}: {s.Outfits.Count} outfit(s). Press View to assemble."; };
        });
    }

    void FillSession()
    {
        _filling = true;
        _outfit.Items.Clear();
        foreach (var o in _session.Outfits) _outfit.Items.Add(o);
        if (_outfit.Items.Count > 0) _outfit.SelectedIndex = _session.Outfit;
        _lod.Value = _session.Lod; _strict.Checked = _session.Strict;
        _filling = false;
        FillParts();
    }

    void FillParts()
    {
        _filling = true;
        _parts.Rows.Clear();
        if (_session != null)
            foreach (var v in _session.Parts)
            {
                int r = _parts.Rows.Add();
                var row = _parts.Rows[r];
                row.Tag = v;
                row.Cells["on"].Value = v.Enabled;
                row.Cells["slot"].Value = v.Slot;
                row.Cells["drawable"].Value = v.Drawable;
                row.Cells["evidence"].Value = v.Evidence;
                var cell = (DataGridViewComboBoxCell)row.Cells["entry"];
                cell.Items.Add("(automatic)");
                foreach (var c in v.Candidates) cell.Items.Add(c.Label);
                cell.Value = v.ChosenCandidate >= 0 ? v.Candidates[v.ChosenCandidate].Label : "(automatic)";
                row.Cells["tint"].Value = v.TintRows > 0 ? (v.TintRow < 0 ? $"0/{v.TintRows}" : $"{v.TintRow}/{v.TintRows}") : (v.TintRow < 0 ? "" : v.TintRow.ToString());
                row.Cells["notes"].Value = string.Join(" | ", new[] { v.EvidenceText, v.Strands ? "strand hair: exported to .hair.glb, not drawn here" : null, v.Notes }.Where(x => !string.IsNullOrEmpty(x)));
                row.DefaultCellStyle.ForeColor = v.Evidence switch
                {
                    "Confirmed" => row.DefaultCellStyle.ForeColor,
                    "UserChosen" => Color.SteelBlue,
                    "Provisional" => Color.DarkGoldenrod,
                    _ => Color.IndianRed,
                };
            }
        _report.Text = _session?.LookNotes ?? "";
        _filling = false;
        UpdateButtons();
    }

    void PartEdited(int rowIndex, int col)
    {
        if (_filling || _session == null || rowIndex < 0 || _parts.Rows[rowIndex].Tag is not NativePedPartView v) return;
        var cell = _parts.Rows[rowIndex].Cells[col];
        switch (_parts.Columns[col].Name)
        {
            case "on": v.Enabled = cell.Value is true; break;
            case "entry":
                var label = cell.Value as string;
                int k = v.Candidates.ToList().FindIndex(c => c.Label == label);
                if (k >= 0) v.ChosenCandidate = k; // "(automatic)" keeps the current choice until LOD/strict change
                break;
            case "tint":
                var t = (cell.Value as string ?? "").Split('/')[0].Trim();
                v.TintRow = int.TryParse(t, out int row) && row >= 0 ? (v.TintRows > 0 ? Math.Min(row, v.TintRows - 1) : row) : -1;
                break;
        }
    }

    void ReadSettings()
    {
        _session.Lod = (int)_lod.Value;
        _session.Strict = _strict.Checked;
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
                FillParts();
                _report.Text = session.LookNotes + Environment.NewLine + report;
                if (pack?.Pieces == null || pack.Pieces.Count == 0) { _status.Text = "Nothing to show: no part could be assembled."; return; }
                if (_preview == null || _preview.IsDisposed)
                {
                    _preview = new PreviewForm(null) { Width = Math.Min(1500, Screen.FromControl(this).WorkingArea.Width), Height = Math.Min(850, Screen.FromControl(this).WorkingArea.Height) };
                    _preview.Show(this);
                }
                // Pose hook: an animation player can set NativePedSession.PoseFactory; without it the ped stays in bind pose.
                var pose = NativePedSession.PoseFactory;
                if (pose != null && pack.Pieces.Count == 1) _preview.LoadAnimatedPiecePack(pack, _manager, e => pose(session, e));
                else _preview.LoadPiecePack(pack, _manager);
                _preview.Activate();
                _status.Text = $"{session.Model}: assembled.";
            };
        });
    }

    async Task ExportNow()
    {
        if (_session == null || _busy) return;
        _parts.EndEdit();
        using var dialog = new FolderBrowserDialog { Description = "Folder for <model>/<model>.glb (+ .hair.glb)", UseDescriptionForTitle = true };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        ReadSettings();
        var session = _session; var folder = dialog.SelectedPath;
        await Run($"Exporting {session.Model}...", () =>
        {
            var report = session.Export(folder);
            return () => { FillParts(); _report.Text = report; _status.Text = $"{session.Model}: exported to {folder}"; };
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
        _view.Enabled = _export.Enabled = _outfit.Enabled = _parts.Enabled = open;
        _list.Enabled = !_busy;
    }
}
