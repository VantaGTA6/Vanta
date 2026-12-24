using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Vanta.Core.Engine;
using Vanta.Forms.Themes;
using Vanta.Forms.Utilities;

namespace Vanta.Forms.Explorer;

/// <summary>Localized text tables: table list, search over hash/label/text, CSV and JSON export of what is shown.</summary>
public class TextTablesForm : Form
{
	string _allTables;
	readonly ListBox _tables = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
	readonly ListView _rows = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, VirtualMode = true, HideSelection = false };
	readonly TextBox _search = new TextBox { Width = 320 };
	readonly ToolStripStatusLabel _status = new ToolStripStatusLabel { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
	readonly Timer _debounce = new Timer { Interval = 250 };
	IReadOnlyList<StringTable> _all = Array.Empty<StringTable>();
	List<(StringTable Table, StringTableRow Row)> _shown = new List<(StringTable, StringTableRow)>();

	public TextTablesForm()
	{
		Text = "Text Tables - Vanta Explorer";
		Size = new Size(1100, 680);
		StartPosition = FormStartPosition.CenterParent;
		var tools = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden };
		tools.Items.Add(new ToolStripLabel("Search:"));
		tools.Items.Add(new ToolStripControlHost(_search) { AutoSize = false, Width = 240 });
		tools.Items.Add(new ToolStripSeparator());
		var csv = new ToolStripButton("Export CSV...");
		var json = new ToolStripButton("Export JSON...");
		var copy = new ToolStripButton("Copy text");
		tools.Items.AddRange(new ToolStripItem[] { csv, json, copy });
		_rows.Columns.Add("Table", 150);
		_rows.Columns.Add("Hash", 80);
		_rows.Columns.Add("Label", 230);
		_rows.Columns.Add("Text", 560);
		_rows.RetrieveVirtualItem += (_, e) =>
		{
			var (t, r) = _shown[e.ItemIndex];
			var it = new ListViewItem(t.Name);
			it.SubItems.Add(r.Hash.ToString("x8"));
			it.SubItems.Add(r.Label ?? "");
			it.SubItems.Add(r.Text.Replace("\r", " ").Replace("\n", " "));
			e.Item = it;
		};
		var split = new SplitContainer { Dock = DockStyle.Fill, SplitterDistance = 220 };
		split.Panel1.Controls.Add(_tables);
		split.Panel2.Controls.Add(_rows);
		var bar = new StatusStrip();
		bar.Items.Add(_status);
		Controls.Add(split);
		Controls.Add(tools);
		Controls.Add(bar);
		_tables.FormattingEnabled = true;
		_tables.Format += (_, e) => { if (e.ListItem is string s && s == _allTables) e.Value = Lang.T(s); }; // the others are names
		_tables.SelectedIndexChanged += (_, _) => Refilter();
		_search.TextChanged += (_, _) => { _debounce.Stop(); _debounce.Start(); };
		_debounce.Tick += (_, _) => { _debounce.Stop(); Refilter(); };
		csv.Click += (_, _) => Export("csv");
		json.Click += (_, _) => Export("json");
		copy.Click += (_, _) => CopySelected();
		Theme.Apply(this);
	}

	public void LoadTables(IReadOnlyList<StringTable> tables, string title)
	{
		Text = $"{title} - Text Tables - Vanta Explorer";
		_all = tables ?? Array.Empty<StringTable>();
		_tables.BeginUpdate();
		_tables.Items.Clear();
		_tables.Items.Add(_allTables = $"All tables ({_all.Count:N0})");
		foreach (var t in _all) _tables.Items.Add($"{t.Name} ({t.Rows.Count:N0})");
		_tables.EndUpdate();
		_tables.SelectedIndex = 0;
	}

	/// <summary>Loads tables on a worker thread (reading every table of the game takes a while).</summary>
	public void LoadTablesAsync(Func<Action<string, float>, IReadOnlyList<StringTable>> load, string title)
	{
		_status.Text = "Reading text tables...";
		void Progress(string msg, float _) => BeginInvoke(new Action(() => _status.Text = msg));
		Task.Run(() => load(Progress)).ContinueWith(t =>
		{
			if (IsDisposed) return;
			if (t.IsFaulted)
			{
				_status.Text = "Failed: " + t.Exception?.GetBaseException().Message;
				return;
			}
			if (t.Result == null)
			{
				_status.Text = "No text tables found: they are listed from the archive index of data.rpf. Build the game index in the setup window.";
				return;
			}
			LoadTables(t.Result, title);
		}, TaskScheduler.FromCurrentSynchronizationContext());
	}

	IEnumerable<StringTable> CurrentTables() =>
		_tables.SelectedIndex <= 0 ? _all : new[] { _all[_tables.SelectedIndex - 1] };

	void Refilter()
	{
		string q = _search.Text.Trim();
		uint h = 0;
		bool hex = q.Length is >= 6 and <= 10 && uint.TryParse(q.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? q[2..] : q,
			System.Globalization.NumberStyles.HexNumber, null, out h);
		_shown = new List<(StringTable, StringTableRow)>();
		foreach (var t in CurrentTables())
			foreach (var r in t.Rows)
				if (q.Length == 0
					|| (hex && r.Hash == h)
					|| r.Text.Contains(q, StringComparison.OrdinalIgnoreCase)
					|| (r.Label?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false))
					_shown.Add((t, r));
		_rows.VirtualListSize = _shown.Count;
		_rows.Invalidate();
		int total = CurrentTables().Sum(t => t.Rows.Count);
		_status.Text = q.Length == 0 ? $"{total:N0} strings" : $"{_shown.Count:N0} of {total:N0} strings match";
	}

	/// <summary>The rows shown (after the search), grouped back into their tables.</summary>
	List<StringTable> ShownTables() =>
		_shown.GroupBy(x => x.Table).Select(g => new StringTable { Name = g.Key.Name, Rows = g.Select(x => x.Row).ToList() }).ToList();

	void Export(string fmt)
	{
		if (_shown.Count == 0) return;
		using var dlg = new SaveFileDialog
		{
			Filter = fmt == "csv" ? "CSV (*.csv)|*.csv" : "JSON (*.json)|*.json",
			FileName = "text_tables." + fmt,
		};
		if (dlg.ShowDialog(this) != DialogResult.OK) return;
		try
		{
			var tables = ShownTables();
			File.WriteAllText(dlg.FileName, fmt == "csv" ? StringTableExport.ToCsv(tables) : StringTableExport.ToJson(tables), new UTF8Encoding(true));
			_status.Text = $"Saved {_shown.Count:N0} strings to {dlg.FileName}";
		}
		catch (Exception ex)
		{
			MessageBoxEx.Show(this, ex.Message);
		}
	}

	void CopySelected()
	{
		var sb = new StringBuilder();
		foreach (int i in _rows.SelectedIndices)
		{
			var (t, r) = _shown[i];
			sb.Append(r.Hash.ToString("x8")).Append('\t').Append(r.Label ?? "").Append('\t').Append(r.Text).AppendLine();
		}
		if (sb.Length > 0) Clipboard.SetText(sb.ToString());
	}
}
