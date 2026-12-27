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
/// Weapon panel: search the game's weapons, choose LOD, pick the part on each socket (barrel, magazine, stock, optic,
/// suppressor, grip, light ...), view the assembled weapon in a preview window, play a clip on it and export it to GLB
/// rigged to the merged skeleton (with the clip as a glTF animation when one is chosen).
/// </summary>
public sealed class WeaponViewerForm : Form
{
    readonly IWeaponProvider _provider;
    readonly FileManager _manager;
    readonly INativeClipProvider _clips;
    IReadOnlyList<WeaponListItem> _all = Array.Empty<WeaponListItem>();
    IReadOnlyList<GameArchiveFileInfo> _dicts;
    WeaponSession _session;
    PiecePack _pack;
    PreviewForm _preview;
    bool _busy, _filling;
    (GameArchiveFileInfo Dict, int Clip, string Label)? _clip;

    readonly TextBox _search = new() { Dock = DockStyle.Top, PlaceholderText = "Search weapons (every word must match)" };
    readonly ListView _list = new ThemeListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false };
    readonly NumericUpDown _lod = new() { Minimum = 0, Maximum = 2, Width = 45 };
    readonly CheckBox _shell = new() { Text = "Keep shell", AutoSize = true };
    readonly CheckBox _auto = new() { Text = "Auto view", AutoSize = true, Checked = true };
    readonly Button _view = new() { Text = "View", AutoSize = true };
    readonly Button _reset = new() { Text = "Default parts", AutoSize = true };
    readonly Button _export = new() { Text = "Export GLB...", AutoSize = true };
    readonly DataGridView _sockets = new() { Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false, RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect };
    readonly TextBox _report = new() { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Font = new Font(FontFamily.GenericMonospace, 8.5f) };
    readonly TextBox _clipFilter = new() { Dock = DockStyle.Top, PlaceholderText = "Search clip dictionaries" };
    readonly ListBox _dictBox = new() { Dock = DockStyle.Fill, IntegralHeight = false };
    readonly ListBox _clipBox = new() { Dock = DockStyle.Fill, IntegralHeight = false };
    readonly Button _play = new() { Text = "Play clip", AutoSize = true };
    readonly Button _stop = new() { Text = "Stop", AutoSize = true };
    readonly Label _status = new() { Dock = DockStyle.Bottom, AutoSize = false, Height = 20, TextAlign = ContentAlignment.MiddleLeft };

    sealed record DictItem(GameArchiveFileInfo Entry) { public override string ToString()
        {
            // Every weapon dictionary starts the same way; show what tells them apart.
            string name = System.IO.Path.GetFileNameWithoutExtension(Entry.Name);
            return name.StartsWith("gameplay@combat@weapon@", StringComparison.OrdinalIgnoreCase) ? name["gameplay@combat@weapon@".Length..] : name;
        }
    }
    sealed record ClipItem(NativeClipSummary Clip, string Match) { public override string ToString() => $"{Clip.Name}  ({Clip.Duration:0.##} s, {Match})"; }

    public WeaponViewerForm(IWeaponProvider provider, FileManager manager)
    {
        _provider = provider;
        _manager = manager;
        _clips = manager as INativeClipProvider;
        Text = "Weapon Viewer - Vanta";
        Width = 1300; Height = 820;
        StartPosition = FormStartPosition.CenterParent;

        _list.Columns.Add("Model", 190);
        _list.Columns.Add("Class", 95);
        _list.Columns.Add("Parts", 45, HorizontalAlignment.Right);
        _list.Columns.Add("LODs", 40, HorizontalAlignment.Right);
        var left = new Panel { Dock = DockStyle.Fill };
        left.Controls.Add(_list);
        left.Controls.Add(_search);

        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, Padding = new Padding(2) };
        Label L(string t) => new() { Text = t, AutoSize = true, Margin = new Padding(9, 7, 3, 0) };
        bar.Controls.AddRange(new Control[] { L("LOD"), _lod, _shell, _auto, _view, _reset, _export });
        bar.KeepPairs();
        var tip = new ToolTip();
        tip.SetToolTip(_lod, Lang.T("0 = <name>_hi (highest detail), 1 = _mid, 2 = the bare model. Every part uses the same level."));
        tip.SetToolTip(_shell, Lang.T("The base model carries a rough copy of the whole gun; it is hidden once parts are mounted."));
        tip.SetToolTip(_reset, Lang.T("Each socket back to the weapon's own first part that fits it; attachments off."));

        _sockets.Columns.Add(new DataGridViewTextBoxColumn { Name = "socket", HeaderText = "Socket", Width = 170, ReadOnly = true });
        _sockets.Columns.Add(new DataGridViewTextBoxColumn { Name = "owner", HeaderText = "On", Width = 200, ReadOnly = true });
        _sockets.Columns.Add(new DataGridViewComboBoxColumn { Name = "part", HeaderText = "Part", Width = 260, FlatStyle = FlatStyle.Flat });
        _sockets.Columns.Add(new DataGridViewTextBoxColumn { Name = "notes", HeaderText = "Last build", Width = 330, ReadOnly = true });

        var clipButtons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true };
        clipButtons.Controls.AddRange(new Control[] { _play, _stop });
        var clipSplit = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };
        var dictPanel = new Panel { Dock = DockStyle.Fill };
        dictPanel.Controls.Add(_dictBox); dictPanel.Controls.Add(_clipFilter);
        clipSplit.Panel1.Controls.Add(dictPanel);
        clipSplit.Panel2.Controls.Add(_clipBox);
        var clipGroup = new GroupBox { Text = "Clip (bone tracks bind by bone name)", Dock = DockStyle.Fill };
        clipGroup.Controls.Add(clipSplit); clipGroup.Controls.Add(clipButtons);

        var bottom = new SplitContainer { Dock = DockStyle.Fill, Width = 900, SplitterDistance = 330 };
        bottom.Panel1.Controls.Add(_report);
        bottom.Panel2.Controls.Add(clipGroup);
        var rightSplit = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterDistance = 400 };
        rightSplit.Panel1.Controls.Add(_sockets);
        rightSplit.Panel2.Controls.Add(bottom);
        var right = new Panel { Dock = DockStyle.Fill };
        right.Controls.Add(rightSplit);
        right.Controls.Add(bar);

        var split = new SplitContainer { Dock = DockStyle.Fill, SplitterDistance = 390 };
        split.Panel1.Controls.Add(left);
        split.Panel2.Controls.Add(right);
        Controls.Add(split);
        Controls.Add(_status);

        _search.TextChanged += (_, _) => FillList();
        _list.SelectedIndexChanged += async (_, _) => await OpenSelected();
        _lod.ValueChanged += async (_, _) => await Changed();
        _shell.CheckedChanged += async (_, _) => await Changed();
        _sockets.CurrentCellDirtyStateChanged += (_, _) => { if (_sockets.IsCurrentCellDirty && _sockets.CurrentCell is DataGridViewComboBoxCell) _sockets.CommitEdit(DataGridViewDataErrorContexts.Commit); };
        _sockets.CellValueChanged += async (_, e) => { if (SocketEdited(e.RowIndex, e.ColumnIndex)) await Changed(); };
        _sockets.DataError += (_, e) => e.ThrowException = false;
        _view.Click += async (_, _) => await BuildAndView();
        _reset.Click += async (_, _) => { if (_session == null) return; _session.ResetChoices(); await BuildAndView(); };
        _export.Click += async (_, _) => await ExportNow();
        _clipFilter.TextChanged += (_, _) => FillDicts();
        _dictBox.SelectedIndexChanged += async (_, _) => await OpenDict();
        _clipBox.DoubleClick += async (_, _) => await PlayClip();
        _play.Click += async (_, _) => await PlayClip();
        _stop.Click += async (_, _) => { _clip = null; await BuildAndView(); };
        Lang.FollowMessages(_report, report: true);
        Lang.FollowCells(_sockets, "notes", Lang.Report);
        Theme.Apply(this);
        UpdateButtons();
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        await Run("Listing weapons...", () =>
        {
            var why = _provider.WeaponsUnavailableReason;
            if (why != null) return (Action)(() => { _status.Text = "Weapons unavailable: " + why; _report.Text = why; });
            var list = _provider.ListWeapons();
            IReadOnlyList<GameArchiveFileInfo> dicts = null;
            try { dicts = _clips?.ListClipDictionaries(); } catch { }
            return () => { _all = list; _dicts = dicts ?? Array.Empty<GameArchiveFileInfo>(); FillList(); FillDicts(); _status.Text = $"{list.Count} weapons, {_dicts.Count} clip dictionaries"; };
        });
    }

    void FillList()
    {
        var words = (_search.Text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var w in _all.Where(w => words.All(x => w.Model.Contains(x, StringComparison.OrdinalIgnoreCase) || w.Class.Contains(x, StringComparison.OrdinalIgnoreCase))))
            _list.Items.Add(new ListViewItem(new[] { w.Model, Lang.T(w.Class), w.Parts.ToString(), w.Lods.ToString() }) { Tag = w });
        _list.EndUpdate();
    }

    async Task OpenSelected()
    {
        if (_busy || _list.SelectedItems.Count == 0 || _list.SelectedItems[0].Tag is not WeaponListItem item) return;
        _clip = null;
        await Run($"Opening {item.Model}...", () =>
        {
            var s = _provider.OpenWeapon(item.Model);
            return () =>
            {
                _session = s;
                _filling = true;
                _lod.Maximum = Math.Max(0, s.Lods - 1);
                _lod.Value = 0;
                _shell.Checked = false;
                _filling = false;
                _clipFilter.Text = s.ClipHints.FirstOrDefault() ?? "";
                _status.Text = $"{s.Model} ({s.Class})";
            };
        });
        if (_session != null) await BuildAndView();
    }

    void FillSockets()
    {
        _filling = true;
        _sockets.Rows.Clear();
        if (_session != null)
            foreach (var s in _session.Sockets)
            {
                int r = _sockets.Rows.Add();
                var row = _sockets.Rows[r];
                row.Tag = s;
                row.Cells["socket"].Value = s.Key;
                row.Cells["owner"].Value = s.Owner;
                var cell = (DataGridViewComboBoxCell)row.Cells["part"];
                cell.Items.Add("(none)");
                foreach (var c in s.Candidates) cell.Items.Add(c);
                cell.Items.Add("(other part...)");
                cell.Value = s.Chosen.Length == 0 ? "(none)" : s.Chosen;
                row.Cells["notes"].Value = s.Notes;
            }
        _filling = false;
        UpdateButtons();
    }

    bool SocketEdited(int rowIndex, int col)
    {
        if (_filling || _session == null || rowIndex < 0 || _sockets.Columns[col].Name != "part" || _sockets.Rows[rowIndex].Tag is not WeaponSocketView s) return false;
        var v = _sockets.Rows[rowIndex].Cells[col].Value as string;
        if (v == "(other part...)")
        {
            v = PickPart();
            if (v == null) { BeginInvoke(FillSockets); return false; }
        }
        _session.Choose(s.Key, v is null or "(none)" ? "" : v);
        return true;
    }

    /// <summary>Mount any part of the weapon or any attachment on a socket, whatever its root bone says.</summary>
    string PickPart()
    {
        using var d = new Form { Text = "Mount a part (forced)", Width = 420, Height = 560, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, ShowInTaskbar = false };
        var filter = new TextBox { Dock = DockStyle.Top, PlaceholderText = "Filter" };
        var box = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
        var ok = new Button { Text = "Mount", DialogResult = DialogResult.OK, Dock = DockStyle.Bottom };
        void Fill() { box.Items.Clear(); box.Items.AddRange(_session.AllParts.Where(p => p.Contains(filter.Text ?? "", StringComparison.OrdinalIgnoreCase)).Cast<object>().ToArray()); }
        filter.TextChanged += (_, _) => Fill();
        box.DoubleClick += (_, _) => { d.DialogResult = DialogResult.OK; d.Close(); };
        d.Controls.Add(box); d.Controls.Add(filter); d.Controls.Add(ok);
        d.AcceptButton = ok;
        Theme.Apply(d);
        Fill();
        return d.ShowDialog(this) == DialogResult.OK ? box.SelectedItem as string : null;
    }

    async Task Changed()
    {
        if (_filling || _session == null) return;
        if (_auto.Checked) await BuildAndView();
    }

    async Task BuildAndView()
    {
        if (_session == null || _busy) return;
        _sockets.EndEdit();
        _session.Lod = (int)_lod.Value;
        _session.KeepShell = _shell.Checked;
        var session = _session;
        var clip = _clip;
        await Run($"Assembling {session.Model}...", () =>
        {
            var (pack, report) = session.Build();
            return () =>
            {
                FillSockets();
                _report.Text = report.Replace("\r\n", "\n").Replace("\n", Environment.NewLine);
                _pack = pack;
                if (pack?.Piece == null) { _status.Text = "Nothing to show."; return; }
                if (_preview == null || _preview.IsDisposed)
                {
                    _preview = new PreviewForm(null) { Width = Math.Min(1500, Screen.FromControl(this).WorkingArea.Width), Height = Math.Min(850, Screen.FromControl(this).WorkingArea.Height) };
                    ExploreForm.ShowModelPreview(_preview, this);
                }
                string played = null, unplayed = null;
                if (clip is { } c && _clips != null)
                {
                    try
                    {
                        var native = _clips.CreateNativePreview(c.Dict, c.Clip, pack, pack.Piece);
                        _preview.PlayNativeClip(native, _manager);
                        played = c.Label + (native.MovesBones ? "" : " (it moves no bone: weapon controls are not drawn yet)");
                        _report.AppendText(Environment.NewLine + "clip: " + c.Label + Environment.NewLine + native.Report.Replace("\r\n", "\n").Replace("\n", Environment.NewLine));
                    }
                    catch (Exception ex) { unplayed = ex.Message; _report.AppendText(Environment.NewLine + "clip not played: " + ex.Message); }
                }
                if (played == null) _preview.LoadPiecePack(pack, _manager);
                _preview.Text = $"{session.Model} - Weapon Viewer";
                _status.Text = $"{session.Model}: assembled (LOD {session.Lod}){(played != null ? $", playing {played}" : unplayed != null ? $"; the clip was not played: {unplayed}" : "")}.";
            };
        });
    }

    void FillDicts()
    {
        if (_dicts == null) return;
        var words = (_clipFilter.Text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        _dictBox.BeginUpdate();
        _dictBox.Items.Clear();
        _dictBox.Items.AddRange(_dicts.Where(d => words.All(w => (d.Name ?? "").Contains(w, StringComparison.OrdinalIgnoreCase))).Take(3000).Select(d => (object)new DictItem(d)).ToArray());
        _dictBox.EndUpdate();
    }

    async Task OpenDict()
    {
        if (_busy || _clips == null || _dictBox.SelectedItem is not DictItem d) return;
        var pack = _pack;
        await Run($"Reading {d}...", () =>
        {
            var info = _clips.ReadClipDictionary(d.Entry);
            var items = info.Clips.Select(c =>
            {
                int matched = 0;
                string match = $"{c.Bones} bones";
                if (pack?.Piece != null)
                    try { var m = _clips.MatchClip(d.Entry, c.Index, pack.Piece); matched = m.MatchedBones; match = $"{m.MatchedBones}/{m.ClipBones} bones on the weapon"; }
                    catch { }
                return (Item: new ClipItem(c, match), Matched: matched);
            }).OrderByDescending(x => x.Matched).ToList();
            return () =>
            {
                _clipBox.Items.Clear();
                _clipBox.Items.AddRange(items.Select(x => (object)x.Item).ToArray());
                if (items.Count > 0 && items[0].Matched > 0) _clipBox.SelectedIndex = 0;
            };
        });
    }

    async Task PlayClip()
    {
        if (_dictBox.SelectedItem is not DictItem d || _clipBox.SelectedItem is not ClipItem c) return;
        _clip = (d.Entry, c.Clip.Index, $"{d}/{c.Clip.Name}");
        await BuildAndView();
    }

    async Task ExportNow()
    {
        if (_session == null || _busy) return;
        _sockets.EndEdit();
        using var dialog = new FolderBrowserDialog { Description = "Folder for <model>/<model>.glb (+ textures)", UseDescriptionForTitle = true };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        var session = _session; var folder = dialog.SelectedPath; var clip = _clip; var pack = _pack;
        await Run($"Exporting {session.Model}...", () =>
        {
            var report = session.Export(folder);
            if (clip is { } c && _clips != null && pack?.Piece != null)
            {
                try { report += Environment.NewLine + "with clip " + c.Label + ":" + Environment.NewLine + _clips.ExportAnimatedGlb(c.Dict, c.Clip, pack, pack.Piece, System.IO.Path.Combine(folder, session.Model)); }
                catch (Exception ex) { report += Environment.NewLine + "clip not exported: " + ex.Message; }
            }
            return () => { FillSockets(); _report.Text = report.Replace("\r\n", "\n").Replace("\n", Environment.NewLine); _status.Text = $"{session.Model}: exported to {folder}"; };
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
        bool open = _session != null && !_busy;
        _view.Enabled = _export.Enabled = _reset.Enabled = _sockets.Enabled = _lod.Enabled = _shell.Enabled = open;
        _play.Enabled = open && _clips != null;
        _stop.Enabled = open && _clip != null;
        _list.Enabled = !_busy;
    }
}
