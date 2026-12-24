using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using Vanta.Core.Engine;
using Vanta.Forms.Themes;
using Vanta.Forms.Utilities;

namespace Vanta.Forms.Explorer;

/// <summary>
/// The names the game plugin learned from the user's own files (never from third-party lists): search, CSV/JSON export,
/// and learning from the files selected in the Explorer.
/// </summary>
public class LearnedNamesForm : Form
{
	readonly LearnedNameStore _store;
	readonly Func<int> _learnFromSelection;
	readonly ListView _rows = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, VirtualMode = true };
	readonly TextBox _search = new TextBox { Width = 280 };
	readonly ToolStripStatusLabel _status = new ToolStripStatusLabel { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
	List<LearnedName> _shown = new List<LearnedName>();

	public LearnedNamesForm(LearnedNameStore store, Func<int> learnFromSelection)
	{
		_store = store;
		_learnFromSelection = learnFromSelection;
		Text = "Learned Names - Vanta Explorer";
		Size = new Size(860, 600);
		StartPosition = FormStartPosition.CenterParent;
		var tools = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden };
		tools.Items.Add(new ToolStripLabel("Search:"));
		tools.Items.Add(new ToolStripControlHost(_search));
		tools.Items.Add(new ToolStripSeparator());
		var learn = new ToolStripButton("Learn from selected files") { ToolTipText = "Read the files selected in the Explorer and learn the names they prove" };
		var csv = new ToolStripButton("Export CSV...");
		var json = new ToolStripButton("Export JSON...");
		var folder = new ToolStripButton("Open cache folder");
		tools.Items.AddRange(new ToolStripItem[] { learn, new ToolStripSeparator(), csv, json, folder });
		_rows.Columns.Add("Hash", 90);
		_rows.Columns.Add("Name", 380);
		_rows.Columns.Add("Source", 90);
		_rows.Columns.Add("Evidence", 100);
		_rows.RetrieveVirtualItem += (_, e) =>
		{
			var n = _shown[e.ItemIndex];
			var it = new ListViewItem(n.Hash.ToString("x8"));
			it.SubItems.Add(n.Name);
			it.SubItems.Add(n.Source);
			it.SubItems.Add(n.Evidence);
			e.Item = it;
		};
		var note = new Label
		{
			Dock = DockStyle.Top,
			AutoSize = false,
			Height = 34,
			Padding = new Padding(6, 4, 6, 4),
			Text = "Names come only from this computer's game files, through Vanta's own decoders. They are kept locally and merged with the names of Vanta's own index. Do not commit or share the cache.",
		};
		var bar = new StatusStrip();
		bar.Items.Add(_status);
		Controls.Add(_rows);
		Controls.Add(note);
		Controls.Add(tools);
		Controls.Add(bar);
		_search.TextChanged += (_, _) => Refilter();
		learn.Click += (_, _) => Learn();
		csv.Click += (_, _) => Export("csv");
		json.Click += (_, _) => Export("json");
		folder.Click += (_, _) => OpenFolder();
		learn.Enabled = learnFromSelection != null;
		Theme.Apply(this);
		Refilter();
	}

	void Refilter()
	{
		string q = _search.Text.Trim();
		_shown = _store.Names.Where(n => q.Length == 0 || n.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
			|| n.Hash.ToString("x8").Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
		_rows.VirtualListSize = _shown.Count;
		_rows.Invalidate();
		_status.Text = $"{_store.Status}. Cache: {_store.FilePath}";
	}

	void Learn()
	{
		try
		{
			Cursor = Cursors.WaitCursor;
			int n = _learnFromSelection();
			_store.Save();
			Refilter();
			_status.Text = Lang.T($"Learned {n} new name(s).") + " " + _status.Text;
		}
		catch (Exception ex)
		{
			MessageBoxEx.Show(this, ex.Message);
		}
		finally
		{
			Cursor = Cursors.Default;
		}
	}

	void Export(string fmt)
	{
		if (_shown.Count == 0) return;
		using var dlg = new SaveFileDialog { Filter = fmt == "csv" ? "CSV (*.csv)|*.csv" : "JSON (*.json)|*.json", FileName = "learned_names." + fmt };
		if (dlg.ShowDialog(this) != DialogResult.OK) return;
		try
		{
			if (fmt == "csv")
			{
				var sb = new StringBuilder("hash,name,source,evidence\r\n");
				foreach (var n in _shown) sb.Append(n.Hash.ToString("x8")).Append(',').Append(n.Name).Append(',').Append(n.Source).Append(',').Append(n.Evidence).Append("\r\n");
				File.WriteAllText(dlg.FileName, sb.ToString(), new UTF8Encoding(false));
			}
			else
			{
				var rows = _shown.Select(n => new Dictionary<string, string> { ["hash"] = n.Hash.ToString("x8"), ["name"] = n.Name, ["source"] = n.Source, ["evidence"] = n.Evidence });
				File.WriteAllText(dlg.FileName, System.Text.Json.JsonSerializer.Serialize(new { names = rows }, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
			}
			_status.Text = $"Saved {_shown.Count:N0} names to {dlg.FileName}";
		}
		catch (Exception ex)
		{
			MessageBoxEx.Show(this, ex.Message);
		}
	}

	void OpenFolder()
	{
		var dir = Path.GetDirectoryName(_store.FilePath);
		if (string.IsNullOrEmpty(dir)) return;
		Directory.CreateDirectory(dir);
		Process.Start(new ProcessStartInfo("explorer.exe", "\"" + dir + "\"") { UseShellExecute = true });
	}
}
