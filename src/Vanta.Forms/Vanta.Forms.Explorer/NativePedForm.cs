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
/// swap parts for other variations and add props, pick the hair colour, view the assembled ped in a preview window
/// (clothes hide the body under them, strand hair drawn), play a native clip on it, and export it to GLB (+ .hair.glb),
/// with the clip baked in when one is chosen.
/// Every part shows how its identity was established (Confirmed / Provisional / UserChosen / Ambiguous / Unresolved).
/// </summary>
public sealed class NativePedForm : Form
{
    readonly INativePedProvider _provider;
    readonly FileManager _manager;
    IReadOnlyList<NativePedListItem> _all = Array.Empty<NativePedListItem>();
    List<string> _groups = new();
    NativePedSession _session;
    PreviewForm _preview;
    bool _busy, _filling, _rebuildPending;
    string _failed;
    (GameArchiveFileInfo Dictionary, int Clip, string Label)? _clip;

    readonly ComboBox _group = new() { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList };
    readonly TextBox _search = new() { Dock = DockStyle.Top, PlaceholderText = "Search peds (every word must match: name or group)" };
    readonly ListView _list = new ThemeListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false };
    readonly ComboBox _outfit = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 330 };
    readonly NumericUpDown _lod = new() { Minimum = 0, Maximum = 2, Width = 45 };
    readonly CheckBox _strict = new() { Text = "Strict identity", AutoSize = true };
    readonly CheckBox _hide = new() { Text = "Hide covered", AutoSize = true, Checked = true };
    readonly CheckBox _hair = new() { Text = "Hair", AutoSize = true, Checked = true };
    readonly CheckBox _live = new() { Text = "Live", AutoSize = true, Checked = true };
    readonly ComboBox _hairColour = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 230, DrawMode = DrawMode.OwnerDrawFixed };
    readonly Button _view = new() { Text = "View", AutoSize = true };
    readonly Button _export = new() { Text = "Export GLB...", AutoSize = true };
    readonly Button _change = new() { Text = "Change...", AutoSize = true };
    readonly Button _previous = new() { Text = "<", AutoSize = true, MinimumSize = new Size(28, 0), AutoSizeMode = AutoSizeMode.GrowAndShrink, AccessibleName = "Previous part" };
    readonly Button _next = new() { Text = ">", AutoSize = true, MinimumSize = new Size(28, 0), AutoSizeMode = AutoSizeMode.GrowAndShrink, AccessibleName = "Next part" };
    readonly ComboBox _variant = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170, DrawMode = DrawMode.OwnerDrawFixed, DropDownWidth = 460, AccessibleName = "Variant" };
    readonly Button _dye = new() { Text = "Colour...", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
    readonly Button _undye = new() { Text = "Reset", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
    readonly Button _saveLook = new() { Text = "Save look...", AutoSize = true };
    readonly Button _openLook = new() { Text = "Open look...", AutoSize = true };
    readonly Button _add = new() { Text = "Add...", AutoSize = true };
    readonly ContextMenuStrip _slots = new();
    (int Part, string Drawable, List<string> List) _browse = (-1, null, null);
    readonly Button _remove = new() { Text = "Remove", AutoSize = true };
    readonly Button _clipButton = new() { Text = "Clip...", AutoSize = true };
    readonly Button _stopClip = new() { Text = "Bind pose", AutoSize = true };
    readonly Label _clipLabel = new() { AutoSize = true, Margin = new Padding(6, 7, 3, 0), Text = "no clip" };
    readonly DataGridView _parts = new() { Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false, RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None };
    readonly TextBox _report = new() { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Font = new Font(FontFamily.GenericMonospace, 8.5f) };
    readonly Label _status = new() { Dock = DockStyle.Bottom, AutoSize = false, Height = 20, TextAlign = ContentAlignment.MiddleLeft };
    readonly Timer _liveTimer = new() { Interval = 350 };

    public NativePedForm(INativePedProvider provider, FileManager manager)
    {
        _provider = provider;
        _manager = manager;
        Text = "Native Ped Viewer - Vanta";
        Width = 1320; Height = 820;
        StartPosition = FormStartPosition.CenterParent;

        _list.Columns.Add("Model", 170);
        _list.Columns.Add("Group", 110);
        _list.Columns.Add("Outfits", 55, HorizontalAlignment.Right);
        _list.Columns.Add("Parts", 50, HorizontalAlignment.Right);
        var left = new Panel { Dock = DockStyle.Fill };
        left.Controls.Add(_list);
        left.Controls.Add(_search);
        left.Controls.Add(_group);

        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, Padding = new Padding(2) };
        bar.Controls.AddRange(new Control[]
        {
            new Label { Text = "Outfit", AutoSize = true, Margin = new Padding(3, 7, 3, 0) }, _outfit,
            new Label { Text = "LOD", AutoSize = true, Margin = new Padding(9, 7, 3, 0) }, _lod, _strict, _hide, _hair,
            new Label { Text = "Hair colour", AutoSize = true, Margin = new Padding(9, 7, 3, 0) }, _hairColour,
        });
        bar.KeepPairs();
        var bar2 = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, Padding = new Padding(2) };
        bar2.Controls.AddRange(new Control[] { _view, _live, _openLook, _saveLook, _clipButton, _stopClip, _clipLabel, _export });
        var bar3 = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, Padding = new Padding(2) };
        bar3.Controls.AddRange(new Control[]
        {
            new Label { Text = "Part", AutoSize = true, Margin = new Padding(3, 7, 3, 0) }, _previous, _next, _change, _add, _remove,
            new Label { Text = "Variant", AutoSize = true, Margin = new Padding(9, 7, 3, 0) }, _variant, _dye, _undye,
        });
        bar3.KeepPairs();
        var tip = new ToolTip();
        tip.SetToolTip(_strict, Lang.T("Never load a part whose archive entry was chosen by a ranking (same-name entries). Ambiguous parts stay out until you pick an entry."));
        tip.SetToolTip(_lod, Lang.T("0 = highest detail. Parts with several same-name entries are ranked by vertex count."));
        tip.SetToolTip(_hide, Lang.T("Hide the body and garments that other worn parts cover (the wardrobe's hide masks over the vertex regions)."));
        tip.SetToolTip(_hair, Lang.T("Grow the strand hair (grooms) and draw it as thin ribbons in the preview. The export always writes .hair.glb when grooms are linked."));
        tip.SetToolTip(_hairColour, Lang.T("Hair colour preset of the game's appearance library. 'Outfit colours' uses each outfit's own presets."));
        tip.SetToolTip(_live, Lang.T("Rebuild the preview after every change."));
        tip.SetToolTip(_change, Lang.T("Replace the selected part with another drawable of the same slot and body fit (variations, other garments)."));
        tip.SetToolTip(_add, Lang.T("Add something of the same body fit: pick the slot (top, shoes, hat, glasses ...), then the drawable."));
        tip.SetToolTip(_previous, Lang.T("Wear the previous drawable of this slot."));
        tip.SetToolTip(_next, Lang.T("Wear the next drawable of this slot."));
        tip.SetToolTip(_variant, Lang.T("The ways the game's own outfits colour the selected part."));
        tip.SetToolTip(_dye, Lang.T("Give the selected part a colour of your own. Hair takes its colour from Hair colour."));
        tip.SetToolTip(_undye, Lang.T("Back to the game's colour."));
        tip.SetToolTip(_saveLook, Lang.T("Save the character as it is now (parts, colours, hair) to open it again later. The game is not changed."));
        tip.SetToolTip(_clipButton, Lang.T("Pick a native clip to play on the ped (the Animation Viewer can also target the preview window)."));
        tip.SetToolTip(_export, Lang.T("Write <model>/<model>.glb (+ .hair.glb) with the parts, hiding and hair colour shown here; with a clip chosen, also <model>__<clip>.glb with the animation."));

        _parts.Columns.Add(new DataGridViewCheckBoxColumn { Name = "on", HeaderText = "Show", Width = 45 });
        _parts.Columns.Add(new DataGridViewTextBoxColumn { Name = "slot", HeaderText = "Slot", Width = 80, ReadOnly = true });
        _parts.Columns.Add(new DataGridViewTextBoxColumn { Name = "drawable", HeaderText = "Drawable", Width = 270, ReadOnly = true });
        _parts.Columns.Add(new DataGridViewTextBoxColumn { Name = "evidence", HeaderText = "Identity", Width = 85, ReadOnly = true });
        _parts.Columns.Add(new DataGridViewComboBoxColumn { Name = "entry", HeaderText = "Archive entry", Width = 190, FlatStyle = FlatStyle.Flat });
        _parts.Columns.Add(new DataGridViewTextBoxColumn { Name = "tint", HeaderText = "Tint row", Width = 60 });
        _parts.Columns.Add(new DataGridViewTextBoxColumn { Name = "hidden", HeaderText = "Hidden", Width = 55, ReadOnly = true });
        _parts.Columns.Add(new DataGridViewTextBoxColumn { Name = "notes", HeaderText = "Why / notes", Width = 600, ReadOnly = true });

        var rightSplit = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };
        rightSplit.Panel1.Controls.Add(_parts);
        rightSplit.Panel2.Controls.Add(_report);
        var right = new Panel { Dock = DockStyle.Fill };
        right.Controls.Add(rightSplit);
        right.Controls.Add(bar3);
        right.Controls.Add(bar2);
        right.Controls.Add(bar);

        var split = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1 };
        Load += (_, _) => { split.SplitterDistance = 300; rightSplit.SplitterDistance = Math.Max(100, rightSplit.Height * 3 / 5); };
        split.Panel1.Controls.Add(left);
        split.Panel2.Controls.Add(right);
        Controls.Add(split);
        Controls.Add(_status);

        Lang.FollowMessages(_report, report: true);
        _search.TextChanged += (_, _) => FillList();
        _group.SelectedIndexChanged += (_, _) => FillList();
        _list.SelectedIndexChanged += async (_, _) => await OpenSelected();
        _outfit.SelectedIndexChanged += (_, _) => { if (!_filling && _session != null && _outfit.SelectedIndex >= 0) { _session.Outfit = _outfit.SelectedIndex; FillParts(); Changed(); } };
        _parts.CurrentCellDirtyStateChanged += (_, _) => { if (_parts.IsCurrentCellDirty && _parts.CurrentCell is DataGridViewCheckBoxCell or DataGridViewComboBoxCell) _parts.CommitEdit(DataGridViewDataErrorContexts.Commit); };
        _parts.CellValueChanged += (_, e) => PartEdited(e.RowIndex, e.ColumnIndex);
        _parts.DataError += (_, e) => e.ThrowException = false;
        _parts.CurrentCellChanged += (_, _) => { if (!_filling) FillVariants(); UpdateButtons(); };
        _parts.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0 && _parts.Columns[e.ColumnIndex].Name is "drawable" or "slot") ChangePart(); };
        _hide.CheckedChanged += (_, _) => { if (!_filling) Changed(); };
        _hair.CheckedChanged += (_, _) => { if (!_filling) Changed(); };
        _lod.ValueChanged += (_, _) => { if (!_filling) Changed(); };
        _strict.CheckedChanged += (_, _) => { if (!_filling) Changed(); };
        _hairColour.SelectedIndexChanged += (_, _) => { if (!_filling && _session != null) { _session.HairColour = _hairColour.SelectedIndex - 1; Changed(); } };
        _hairColour.DrawItem += DrawHairColour;
        _view.Click += async (_, _) => await BuildAndView();
        _export.Click += async (_, _) => await ExportNow();
        _change.Click += (_, _) => ChangePart();
        _add.Click += (_, _) => PickSlot();
        _previous.Click += (_, _) => Browse(-1);
        _next.Click += (_, _) => Browse(1);
        _variant.DrawItem += DrawHairColour;
        _variant.SelectedIndexChanged += (_, _) => { if (!_filling && _variant.SelectedItem is NativePedVariant) Edit(i => _session.SetVariant(i, _variant.SelectedIndex), "variant " + (_variant.SelectedIndex + 1)); };
        _dye.Click += (_, _) => Dye();
        _undye.Click += (_, _) => Edit(i => _session.SetDye(i, null), "the game's colour");
        _saveLook.Click += (_, _) => SaveLook();
        _openLook.Click += async (_, _) => await OpenLook();
        _remove.Click += (_, _) => RemovePart();
        _clipButton.Click += (_, _) => PickClip();
        _stopClip.Click += (_, _) => { _clip = null; _clipLabel.Text = "no clip"; Changed(force: true); };
        _liveTimer.Tick += async (_, _) => { _liveTimer.Stop(); if (_busy) { _liveTimer.Start(); return; } if (_rebuildPending) await BuildAndView(); };
        Lang.FollowCells(_parts, "slot", Lang.Slot);
        Lang.FollowCells(_parts, "evidence", Lang.T);
        Lang.FollowCells(_parts, "drawable", s => s.EndsWith(')') && s.LastIndexOf(" (") is > 0 and var at ? $"{s[..at]} ({Lang.T(s[(at + 2)..^1])})" : s);
        Lang.FollowCells(_parts, "notes", s => string.Join(" | ", s.Split(" | ").Select(Lang.Report)));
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
            return () => { _all = list; FillGroups(); _status.Text = $"{list.Count} native peds"; };
        });
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _liveTimer.Dispose();
        base.OnFormClosed(e);
    }

    /// <summary>The kinds of character of the list, each with how many there are; the first entry is all of them.</summary>
    void FillGroups()
    {
        _groups = _all.Select(p => p.Group).Distinct().ToList();
        _group.Items.Clear();
        _group.Items.Add($"{Lang.T("All characters")} ({_all.Count})");
        foreach (string group in _groups) _group.Items.Add($"{Lang.T(group)} ({_all.Count(p => p.Group == group)})");
        _group.SelectedIndex = 0;
    }

    void FillList()
    {
        string only = _group.SelectedIndex > 0 ? _groups[_group.SelectedIndex - 1] : null;
        var words = (_search.Text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var hits = _all.Where(p => (only == null || p.Group == only) && words.All(w => p.Model.Contains(w, StringComparison.OrdinalIgnoreCase)
            || p.Group.Contains(w, StringComparison.OrdinalIgnoreCase) || Lang.T(p.Group).Contains(w, StringComparison.OrdinalIgnoreCase)));
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var p in hits)
        {
            _list.Items.Add(new ListViewItem(new[] { p.Model, Lang.T(p.Group), p.Outfits > 0 ? p.Outfits.ToString() : p.Source switch { NativePedSource.SharedWardrobe => Lang.T("shared"), NativePedSource.OwnParts => Lang.T("own parts"), _ => Lang.T("head only") }, p.Drawables.ToString() }) { Tag = p });
        }
        _list.EndUpdate();
    }

    async Task OpenSelected()
    {
        if (_busy || _list.SelectedItems.Count == 0 || _list.SelectedItems[0].Tag is not NativePedListItem item) return;
        await Run($"Opening {item.Model}...", () =>
        {
            var s = _provider.OpenNativePed(item.Model);
            var colours = s.HairColours; // reads the appearance library once (a few seconds the first time)
            s.Variants(0); // and the wardrobe table, built once per installation
            return () => { _session = s; FillSession(colours); _status.Text = $"{s.Model}: {s.Outfits.Count} outfit(s)."; if (_live.Checked) Changed(force: true); };
        });
    }

    void FillSession(IReadOnlyList<NativePedHairColour> colours)
    {
        _filling = true;
        _outfit.Items.Clear();
        foreach (var o in _session.Outfits) _outfit.Items.Add(o);
        if (_outfit.Items.Count > 0) _outfit.SelectedIndex = _session.Outfit;
        _lod.Value = _session.Lod; _strict.Checked = _session.Strict;
        _hide.Checked = _session.HideCovered; _hair.Checked = _session.ShowHair;
        _hairColour.Items.Clear();
        _hairColour.Items.Add(colours.Count > 0 ? "Outfit colours" : "Outfit colours (presets not found)");
        foreach (var c in colours) _hairColour.Items.Add(c);
        _hairColour.SelectedIndex = Math.Clamp(_session.HairColour + 1, 0, _hairColour.Items.Count - 1);
        _filling = false;
        FillParts();
    }

    void DrawHairColour(object sender, DrawItemEventArgs e)
    {
        e.DrawBackground();
        if (e.Index < 0) return;
        var item = ((ComboBox)sender).Items[e.Index];
        var r = e.Bounds;
        using var text = new SolidBrush(e.ForeColor);
        var (label, swatch) = item switch
        {
            NativePedHairColour c => (c.Label, Color.FromArgb(c.R, c.G, c.B)),
            NativePedVariant v => (v.Label, v.Swatch is { Length: >= 3 } s ? Color.FromArgb(s[0], s[1], s[2]) : Color.Empty),
            _ => (null, Color.Empty),
        };
        if (label != null)
        {
            using var sw = new SolidBrush(swatch);
            if (!swatch.IsEmpty) e.Graphics.FillRectangle(sw, r.X + 2, r.Y + 2, 18, r.Height - 4);
            e.Graphics.DrawString(label, e.Font ?? Font, text, r.X + 24, r.Y + 1);
        }
        else e.Graphics.DrawString(Lang.T(item?.ToString() ?? ""), e.Font ?? Font, text, r.X + 2, r.Y + 1);
        e.DrawFocusRectangle();
    }

    void FillParts()
    {
        _filling = true;
        int keep = _parts.CurrentCell?.RowIndex ?? -1;
        _parts.Rows.Clear();
        if (_session != null)
            foreach (var v in _session.Parts)
            {
                int r = _parts.Rows.Add();
                var row = _parts.Rows[r];
                row.Tag = v;
                row.Cells["on"].Value = v.Enabled;
                row.Cells["slot"].Value = v.Slot;
                row.Cells["drawable"].Value = v.Origin == "outfit" ? v.Drawable : $"{v.Drawable} ({v.Origin})";
                var dyeText = Color.Empty;
                if (v.Dye is { Length: >= 3 } dye) (row.Cells["slot"].Style.BackColor, dyeText) = (Color.FromArgb(dye[0], dye[1], dye[2]), dye[0] * 3 + dye[1] * 6 + dye[2] > 1280 ? Color.Black : Color.White);
                row.Cells["evidence"].Value = v.Evidence;
                var cell = (DataGridViewComboBoxCell)row.Cells["entry"];
                cell.Items.Add(Lang.T("(automatic)"));
                foreach (var c in v.Candidates) cell.Items.Add(c.Label);
                cell.Value = v.ChosenCandidate >= 0 ? v.Candidates[v.ChosenCandidate].Label : Lang.T("(automatic)");
                row.Cells["tint"].Value = v.TintRows > 0 ? (v.TintRow < 0 ? $"0/{v.TintRows}" : $"{v.TintRow}/{v.TintRows}") : (v.TintRow < 0 ? "" : v.TintRow.ToString());
                row.Cells["hidden"].Value = v.HiddenTriangles > 0 ? v.HiddenTriangles.ToString() : "";
                row.Cells["notes"].Value = string.Join(" | ", new[] { v.EvidenceText, v.Strands ? "strand hair: drawn from its groom (Show = strands on/off)" : null, v.Notes }.Where(x => !string.IsNullOrEmpty(x)));
                row.DefaultCellStyle.ForeColor = v.Evidence switch
                {
                    "Confirmed" => Color.SeaGreen,
                    "UserChosen" => Color.SteelBlue,
                    "Provisional" => Color.DarkGoldenrod,
                    _ => Color.IndianRed,
                };
                if (!dyeText.IsEmpty) row.Cells["slot"].Style.ForeColor = dyeText;
            }
        if (keep >= 0 && keep < _parts.Rows.Count) _parts.CurrentCell = _parts.Rows[keep].Cells["slot"];
        _report.Text = _session?.LookNotes ?? "";
        _filling = false;
        FillVariants();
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
            default: return;
        }
        Changed();
    }

    int SelectedPart => _parts.CurrentCell?.RowIndex ?? -1;

    /// <summary>Something that changes the look: rebuild the preview soon when it is open and Live is on.</summary>
    void Changed(bool force = false)
    {
        if (_session == null) return;
        if (!force && (!_live.Checked || _preview == null || _preview.IsDisposed)) return;
        _rebuildPending = true;
        _liveTimer.Stop();
        _liveTimer.Start();
    }

    void ChangePart()
    {
        if (_session == null || _busy) return;
        int i = SelectedPart;
        if (i < 0 || i >= _session.Parts.Count) { _status.Text = "Select a part to change."; return; }
        var p = _session.Parts[i];
        var alts = _session.Alternatives(i);
        if (alts.Count == 0) { _status.Text = $"No other {Lang.Slot(p.Slot)} drawable of this body fit."; return; }
        var pick = PickDialog.Pick(this, $"Replace {Lang.Slot(p.Slot)}: {p.Drawable}", $"{alts.Count} drawables of the same slot and body fit (same item first). Double-click to choose.", alts);
        if (pick == null) return;
        try { _session.ReplacePart(i, pick); }
        catch (Exception ex) { _status.Text = "Cannot replace: " + ex.Message; return; }
        FillParts();
        _status.Text = $"{Lang.Slot(p.Slot)}: {pick}";
        Changed(force: _preview != null && !_preview.IsDisposed);
    }

    /// <summary>The variants of the selected part, with the one it wears chosen.</summary>
    void FillVariants()
    {
        bool was = _filling;
        _filling = true;
        _variant.Items.Clear();
        int i = SelectedPart;
        if (_session != null && i >= 0 && i < _session.Parts.Count)
        {
            foreach (var v in _session.Variants(i)) _variant.Items.Add(v);
            int worn = _session.VariantOf(i);
            if (worn >= 0 && worn < _variant.Items.Count) _variant.SelectedIndex = worn;
        }
        _filling = was;
    }

    /// <summary>One change to the selected part, then the panel and the preview follow.</summary>
    void Edit(Action<int> change, string what)
    {
        int i = SelectedPart;
        if (_session == null || _busy || i < 0 || i >= _session.Parts.Count) return;
        try { change(i); }
        catch (Exception ex) { _status.Text = "Not changed: " + ex.Message; return; }
        // not from inside the event of the list that is refilled
        BeginInvoke(() => { FillParts(); _status.Text = $"{Lang.Slot(_session.Parts[Math.Min(i, _session.Parts.Count - 1)].Slot)}: {Lang.T(what)}"; });
        Changed();
    }

    /// <summary>Wear the neighbouring drawable of the slot; the order stays while the same part is browsed.</summary>
    void Browse(int step)
    {
        int i = SelectedPart;
        if (_session == null || _busy || i < 0 || i >= _session.Parts.Count) return;
        var now = _session.Parts[i].Drawable;
        if (_browse.Part != i || _browse.Drawable != now)
        {
            var list = _session.Alternatives(i).ToList();
            list.Insert(0, now);
            _browse = (i, now, list);
        }
        if (_browse.List.Count < 2) { _status.Text = $"No other {Lang.Slot(_session.Parts[i].Slot)} drawable of this body fit."; return; }
        int n = _browse.List.Count, at = (_browse.List.IndexOf(now) + step + n) % n;
        var pick = _browse.List[at];
        _browse.Drawable = pick;
        Edit(k => _session.ReplacePart(k, pick), $"{pick} ({at + 1} of {n})");
    }

    void Dye()
    {
        int i = SelectedPart;
        if (_session == null || _busy || i < 0 || i >= _session.Parts.Count) return;
        using var dialog = new ColorDialog { FullOpen = true, AnyColor = true };
        if (_session.Parts[i].Dye is { Length: >= 3 } d) dialog.Color = Color.FromArgb(d[0], d[1], d[2]);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        var c = dialog.Color;
        Edit(k => _session.SetDye(k, new[] { c.R, c.G, c.B }), $"#{c.R:x2}{c.G:x2}{c.B:x2}");
    }

    const string LookFilter = "Vanta look|*.vantalook";

    static string LookFolder()
    {
        var folder = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Vanta", "Looks");
        System.IO.Directory.CreateDirectory(folder);
        return folder;
    }

    void SaveLook()
    {
        if (_session == null || _busy) return;
        using var dialog = new SaveFileDialog { Filter = LookFilter, InitialDirectory = LookFolder(), FileName = _session.Model + ".vantalook" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try { ReadSettings(); _session.SaveLook(dialog.FileName); _status.Text = "Saved " + dialog.FileName; }
        catch (Exception ex) { _status.Text = "Not saved: " + ex.Message; }
    }

    async Task OpenLook()
    {
        if (_busy) return;
        using var dialog = new OpenFileDialog { Filter = LookFilter, InitialDirectory = LookFolder() };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        var path = dialog.FileName;
        await Run("Opening the look...", () =>
        {
            var s = _provider.OpenNativeLook(path);
            var colours = s.HairColours;
            s.Variants(0);
            return () =>
            {
                _list.SelectedItems.Clear(); // the list opens a character when one is chosen
                _session = s;
                FillSession(colours);
                _status.Text = $"{s.Model}: {System.IO.Path.GetFileNameWithoutExtension(path)}";
                Changed(force: true);
            };
        });
    }

    void PickSlot()
    {
        if (_session == null || _busy) return;
        _slots.Items.Clear();
        foreach (var slot in _session.Slots()) _slots.Items.Add(Lang.Slot(slot), null, (_, _) => AddTo(slot));
        if (_slots.Items.Count == 0) { _status.Text = "Nothing of this body fit was found."; return; }
        _slots.Show(_add, new Point(0, _add.Height));
    }

    void AddTo(string slot)
    {
        if (_session == null || _busy) return;
        var acc = _session.DrawablesOf(slot);
        if (acc.Count == 0) { _status.Text = $"No {Lang.Slot(slot)} of this body fit was found."; return; }
        var pick = PickDialog.Pick(this, "Add: " + Lang.Slot(slot), $"{acc.Count} drawables; those the game's outfits wear come first. Double-click to add.", acc);
        if (pick == null) return;
        try { _session.AddPart(pick); }
        catch (Exception ex) { _status.Text = "Cannot add: " + ex.Message; return; }
        FillParts();
        _status.Text = $"added {pick}";
        Changed(force: _preview != null && !_preview.IsDisposed);
    }

    void RemovePart()
    {
        if (_session == null || _busy) return;
        int i = SelectedPart;
        if (i < 0 || i >= _session.Parts.Count) return;
        var d = _session.Parts[i].Drawable;
        _session.RemovePart(i);
        FillParts();
        _status.Text = $"removed {d} (choose the outfit again to restore it)";
        Changed(force: _preview != null && !_preview.IsDisposed);
    }

    void PickClip()
    {
        if (_manager is not INativeClipProvider clips) { _status.Text = "This game has no native clips."; return; }
        var r = ClipPickDialog.Pick(this, clips);
        if (r == null) return;
        _clip = r;
        _clipLabel.Text = "clip: " + r.Value.Label;
        Changed(force: true);
    }

    void ReadSettings()
    {
        _session.Lod = (int)_lod.Value;
        _session.Strict = _strict.Checked;
        _session.HideCovered = _hide.Checked;
        _session.ShowHair = _hair.Checked;
        _session.HairColour = _hairColour.SelectedIndex - 1;
    }

    async Task BuildAndView()
    {
        if (_session == null || _busy) return;
        _rebuildPending = false;
        _parts.EndEdit();
        ReadSettings();
        var session = _session;
        var clip = _clip;
        await Run($"Assembling {session.Model}...", () =>
        {
            var (pack, report) = session.Build();
            return () =>
            {
                FillParts();
                _report.Text = session.LookNotes + Environment.NewLine + report.Replace("\r\n", "\n").Replace("\n", Environment.NewLine);
                if (pack?.Pieces == null || pack.Pieces.Count == 0) { _status.Text = "Nothing to show: no part could be assembled."; return; }
                if (_preview == null || _preview.IsDisposed)
                {
                    _preview = new PreviewForm(null) { Width = Math.Min(1500, Screen.FromControl(this).WorkingArea.Width), Height = Math.Min(850, Screen.FromControl(this).WorkingArea.Height) };
                    ExploreForm.ShowModelPreview(_preview, this);
                }
                string played = null, unplayed = null;
                if (clip is { } c && _manager is INativeClipProvider clips && pack.Pieces.Count == 1)
                {
                    try
                    {
                        var piece = pack.Pieces.Values.First();
                        var native = clips.CreateNativePreview(c.Dictionary, c.Clip, pack, piece);
                        _preview.PlayNativeClip(native, _manager);
                        played = c.Label;
                        _report.AppendText(Environment.NewLine + "clip: " + c.Label + Environment.NewLine + native.Report.Replace("\r\n", "\n").Replace("\n", Environment.NewLine));
                    }
                    catch (Exception ex) { unplayed = ex.Message; _report.AppendText(Environment.NewLine + "clip not played: " + ex.Message); }
                }
                if (played == null)
                {
                    // Pose hook: an animation player can set NativePedSession.PoseFactory; without it the ped stays in bind pose.
                    var pose = NativePedSession.PoseFactory;
                    if (pose != null && pack.Pieces.Count == 1) _preview.LoadAnimatedPiecePack(pack, _manager, e => pose(session, e));
                    else _preview.LoadPiecePack(pack, _manager);
                }
                _preview.Text = $"{session.Model} - Native Ped Preview";
                _preview.Activate();
                _status.Text = $"{session.Model}: assembled{(played != null ? $", playing {played}" : unplayed != null ? $"; the clip was not played: {unplayed}" : "")}.";
            };
        });
        if (_rebuildPending) Changed(force: true);
    }

    async Task ExportNow()
    {
        if (_session == null || _busy) return;
        _parts.EndEdit();
        using var dialog = new FolderBrowserDialog { Description = "Folder for <model>/<model>.glb (+ .hair.glb)", UseDescriptionForTitle = true };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        ReadSettings();
        var session = _session; var folder = dialog.SelectedPath; var clip = _clip;
        await Run($"Exporting {session.Model}...", () =>
        {
            var report = session.Export(folder);
            if (clip is { } c)
            {
                try { report += Environment.NewLine + "with clip " + c.Label + ":" + Environment.NewLine + session.Export(folder, c.Dictionary, c.Clip); }
                catch (Exception ex) { report += Environment.NewLine + "clip not exported: " + ex.Message; }
            }
            return () => { FillParts(); _report.Text = report.Replace("\r\n", "\n").Replace("\n", Environment.NewLine); _status.Text = $"{session.Model}: exported to {folder}"; };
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
            _failed = (_list.SelectedItems.Count > 0 ? _list.SelectedItems[0].Tag as NativePedListItem : null)?.Model;
        }
        finally
        {
            UseWaitCursor = false;
            _busy = false;
            FillVariants(); // the grid has no current row while it is disabled
            UpdateButtons();
            // another ped was chosen while this one was opening
            if (!IsDisposed && _session != null && _list.SelectedItems.Count > 0 && _list.SelectedItems[0].Tag is NativePedListItem next && next.Model != _session.Model && next.Model != _failed) BeginInvoke(async () => await OpenSelected());
        }
    }

    void UpdateButtons()
    {
        bool open = _session != null && !_busy;
        _view.Enabled = _export.Enabled = _outfit.Enabled = _parts.Enabled = _add.Enabled = _clipButton.Enabled = _hairColour.Enabled = _saveLook.Enabled = open;
        int i = SelectedPart;
        bool part = open && i >= 0 && i < _session.Parts.Count;
        _change.Enabled = _remove.Enabled = _previous.Enabled = _next.Enabled = part;
        _variant.Enabled = part && _variant.Items.Count > 0;
        _dye.Enabled = part && !_session.Parts[i].Strands;
        _undye.Enabled = part && _session.Parts[i].Dye != null;
        _openLook.Enabled = !_busy;
        _stopClip.Enabled = open && _clip != null;
        _list.Enabled = !_busy;
    }

    /// <summary>A searchable list to pick one name from.</summary>
    sealed class PickDialog : Form
    {
        readonly IReadOnlyList<string> _items;
        readonly TextBox _filter = new() { Dock = DockStyle.Top, PlaceholderText = "Filter (every word must match)" };
        readonly ListBox _box = new() { Dock = DockStyle.Fill, IntegralHeight = false };
        public string Chosen { get; private set; }

        PickDialog(string title, string hint, IReadOnlyList<string> items)
        {
            _items = items;
            Text = title; Width = 560; Height = 620; StartPosition = FormStartPosition.CenterParent; MinimizeBox = false; ShowInTaskbar = false;
            var ok = new Button { Text = "Choose", DialogResult = DialogResult.OK, Dock = DockStyle.Right, Width = 90 };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Dock = DockStyle.Right, Width = 90 };
            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 30 };
            bottom.Controls.Add(new Label { Text = hint, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true });
            bottom.Controls.Add(ok); bottom.Controls.Add(cancel);
            Controls.Add(_box); Controls.Add(_filter); Controls.Add(bottom);
            AcceptButton = ok; CancelButton = cancel;
            _filter.TextChanged += (_, _) => Fill();
            _box.DoubleClick += (_, _) => { if (_box.SelectedItem != null) { DialogResult = DialogResult.OK; Close(); } };
            FormClosing += (_, _) => Chosen = DialogResult == DialogResult.OK ? _box.SelectedItem as string : null;
            Theme.Apply(this);
            Fill();
        }

        void Fill()
        {
            var words = (_filter.Text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
            _box.BeginUpdate();
            _box.Items.Clear();
            _box.Items.AddRange(_items.Where(n => words.All(w => n.Contains(w, StringComparison.OrdinalIgnoreCase))).Take(5000).Cast<object>().ToArray());
            if (_box.Items.Count > 0) _box.SelectedIndex = 0;
            _box.EndUpdate();
        }

        public static string Pick(IWin32Window owner, string title, string hint, IReadOnlyList<string> items)
        {
            using var d = new PickDialog(title, hint, items);
            return d.ShowDialog(owner) == DialogResult.OK ? d.Chosen : null;
        }
    }

    /// <summary>Pick a native clip: a clip dictionary (search by name), then one of its clips.</summary>
    sealed class ClipPickDialog : Form
    {
        readonly INativeClipProvider _clips;
        readonly IReadOnlyList<GameArchiveFileInfo> _dicts;
        readonly TextBox _filter = new() { Dock = DockStyle.Top, PlaceholderText = "Search clip dictionaries (every word must match)" };
        readonly ListBox _dictBox = new() { Dock = DockStyle.Fill, IntegralHeight = false };
        readonly ListBox _clipBox = new() { Dock = DockStyle.Fill, IntegralHeight = false };
        readonly Label _note = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
        NativeClipDictionaryInfo _info;

        ClipPickDialog(INativeClipProvider clips)
        {
            _clips = clips;
            _dicts = clips.ListClipDictionaries();
            Text = "Play a native clip on the ped"; Width = 900; Height = 620; StartPosition = FormStartPosition.CenterParent; MinimizeBox = false; ShowInTaskbar = false;
            var split = new SplitContainer { Dock = DockStyle.Fill, SplitterDistance = 430 };
            var leftPanel = new Panel { Dock = DockStyle.Fill };
            leftPanel.Controls.Add(_dictBox); leftPanel.Controls.Add(_filter);
            split.Panel1.Controls.Add(leftPanel);
            split.Panel2.Controls.Add(_clipBox);
            var ok = new Button { Text = "Play", DialogResult = DialogResult.OK, Dock = DockStyle.Right, Width = 90 };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Dock = DockStyle.Right, Width = 90 };
            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 30 };
            bottom.Controls.Add(_note); bottom.Controls.Add(ok); bottom.Controls.Add(cancel);
            Controls.Add(split); Controls.Add(bottom);
            AcceptButton = ok; CancelButton = cancel;
            _filter.TextChanged += (_, _) => FillDicts();
            _dictBox.SelectedIndexChanged += (_, _) => OpenDict();
            _clipBox.DoubleClick += (_, _) => { if (_clipBox.SelectedItem != null) { DialogResult = DialogResult.OK; Close(); } };
            Theme.Apply(this);
            FillDicts();
            _note.Text = _dicts.Count == 0
                ? "No clip dictionaries are listed: they come from the game index (build it in the setup window)."
                : $"{_dicts.Count} clip dictionaries. Bone tracks bind by bone name; bones without a track keep the bind pose.";
        }

        sealed record DictItem(GameArchiveFileInfo Entry) { public override string ToString() => System.IO.Path.GetFileNameWithoutExtension(Entry.Name); }
        sealed record ClipItem(NativeClipSummary Clip) { public override string ToString() => $"{Clip.Name}  ({Clip.Duration:0.##} s, {Clip.Bones} bones{(Clip.Complete ? "" : ", partial")})"; }

        void FillDicts()
        {
            var words = (_filter.Text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
            _dictBox.BeginUpdate();
            _dictBox.Items.Clear();
            _dictBox.Items.AddRange(_dicts.Where(d => words.All(w => (d.Name ?? "").Contains(w, StringComparison.OrdinalIgnoreCase))).Take(5000).Select(d => (object)new DictItem(d)).ToArray());
            _dictBox.EndUpdate();
        }

        void OpenDict()
        {
            _clipBox.Items.Clear();
            _info = null;
            if (_dictBox.SelectedItem is not DictItem d) return;
            try
            {
                Cursor = Cursors.WaitCursor;
                _info = _clips.ReadClipDictionary(d.Entry);
                _clipBox.Items.AddRange(_info.Clips.Select(c => (object)new ClipItem(c)).ToArray());
                if (_clipBox.Items.Count > 0) _clipBox.SelectedIndex = 0;
                _note.Text = $"{_info.Name}: {_info.Clips.Count} clips ({_info.Source})";
            }
            catch (Exception ex) { _note.Text = "Cannot read: " + ex.Message; }
            finally { Cursor = Cursors.Default; }
        }

        public static (GameArchiveFileInfo Dictionary, int Clip, string Label)? Pick(IWin32Window owner, INativeClipProvider clips)
        {
            using var d = new ClipPickDialog(clips);
            if (d.ShowDialog(owner) != DialogResult.OK || d._dictBox.SelectedItem is not DictItem di || d._clipBox.SelectedItem is not ClipItem ci) return null;
            return (di.Entry, ci.Clip.Index, $"{di} / {ci.Clip.Name}");
        }
    }
}
