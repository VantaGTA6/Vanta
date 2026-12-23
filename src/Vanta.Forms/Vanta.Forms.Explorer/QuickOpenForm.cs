using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;
using Vanta.Forms.Themes;

namespace Vanta.Forms.Explorer;

/// <summary>Ctrl+K: type a few letters and press Enter to open a section, a favourite, a recent file or any file of the game.</summary>
public sealed class QuickOpenForm : Form
{
	/// <summary>One line of the list. Places are known before typing; files come from the search.</summary>
	public sealed record Entry(string Name, string Kind, string Path, FileTypeIcon Icon, Action Open, Action Show = null);

	private readonly IReadOnlyList<Entry> places;

	private readonly Func<FileSearchQuery, CancellationToken, IEnumerable<Entry>> find;

	private readonly TextBox box = new() { Dock = DockStyle.Top, PlaceholderText = "Open a file, folder or section", Name = "QuickOpenBox", AccessibleName = "Quick open" };

	private readonly ThemeListView list = new()
	{
		Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false, HeaderStyle = ColumnHeaderStyle.None, ShowItemToolTips = true, Name = "QuickOpenList",
	};

	private readonly Label hint = new() { Dock = DockStyle.Bottom, Height = 22, TextAlign = ContentAlignment.MiddleLeft, Text = "Enter opens   Ctrl+Enter shows it in its folder   Esc closes   Filters work here too: type:model" };

	private readonly System.Windows.Forms.Timer delay = new() { Interval = 200 };

	private CancellationTokenSource run;

	/// <summary>What to do after the window has closed.</summary>
	public Action Chosen { get; private set; }

	public QuickOpenForm(IReadOnlyList<Entry> places, ImageList icons, Func<FileSearchQuery, CancellationToken, IEnumerable<Entry>> find)
	{
		this.places = places;
		this.find = find;
		Text = "Quick open";
		FormBorderStyle = FormBorderStyle.SizableToolWindow;
		StartPosition = FormStartPosition.CenterParent;
		ShowInTaskbar = false;
		ClientSize = new Size(720, 420);
		Padding = new Padding(8);
		box.Font = new Font(Font.FontFamily, 11f);
		list.SmallImageList = icons;
		list.Columns.Add("Name", 300);
		list.Columns.Add("Kind", 110);
		list.Columns.Add("Path", 280);
		Controls.Add(list);
		Controls.Add(box);
		Controls.Add(hint);
		Theme.SetRole(hint, ThemeRole.Muted);
		box.TextChanged += (_, _) =>
		{
			run?.Cancel();
			Show(MatchPlaces(FileSearchQuery.Parse(box.Text)));
			delay.Stop();
			delay.Start();
		};
		delay.Tick += (_, _) => { delay.Stop(); FindFiles(); };
		box.KeyDown += BoxKeyDown;
		list.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { Choose(e.Control); e.Handled = true; } };
		list.DoubleClick += (_, _) => Choose(false);
		list.Resize += (_, _) => { if (list.ClientSize.Width > 460) list.Columns[2].Width = list.ClientSize.Width - 410; };
		FormClosed += (_, _) => { run?.Cancel(); delay.Dispose(); };
		Show(places);
		Theme.Apply(this);
	}

	private IReadOnlyList<Entry> MatchPlaces(FileSearchQuery query) => query.IsEmpty ? places : places.Where(p => query.Matches(new Place(p))).ToArray();

	private sealed record Place(Entry Entry) : ISearchableFile
	{
		public string Name => Entry.Name + " " + Entry.Path;

		public string Path => Entry.Path;

		public string Kind => "place";

		public string Format => System.IO.Path.GetExtension(Entry.Name).TrimStart('.');

		public string Hash => null;

		public long? Size => null;

		public int? Width => null;

		public int? Height => null;

		public int? Mips => null;
	}

	private void Show(IEnumerable<Entry> entries)
	{
		list.BeginUpdate();
		list.Items.Clear();
		foreach (Entry entry in entries) list.Items.Add(new ListViewItem(new[] { entry.Name, entry.Kind, entry.Path ?? "" }, (int)entry.Icon) { Tag = entry, ToolTipText = entry.Path });
		if (list.Items.Count > 0) Select(0);
		list.EndUpdate();
	}

	private void Select(int index)
	{
		ListViewItem item = list.Items[index];
		item.Selected = item.Focused = true;
		item.EnsureVisible();
	}

	private async void FindFiles()
	{
		string text = box.Text.Trim();
		FileSearchQuery query = FileSearchQuery.Parse(text);
		if (query.IsEmpty || text.Length < 2) return;
		var current = run = new CancellationTokenSource();
		try
		{
			// Names that start with the text first, then the short ones, which are closer to what was typed.
			var found = await Task.Run(() => find(query, current.Token).Take(400)
				.OrderBy(e => !e.Name.StartsWith(text, StringComparison.OrdinalIgnoreCase)).ThenBy(e => e.Name.Length).ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase).Take(100).ToArray());
			if (current.IsCancellationRequested || IsDisposed) return;
			var known = MatchPlaces(query);
			string selected = (list.SelectedItems.Count > 0 ? list.SelectedItems[0].Tag as Entry : null)?.Path;
			Show(known.Concat(found.Where(f => !known.Any(k => string.Equals(k.Path, f.Path, StringComparison.OrdinalIgnoreCase)))));
			int at = selected == null ? -1 : list.Items.Cast<ListViewItem>().ToList().FindIndex(i => ((Entry)i.Tag).Path == selected);
			if (at > 0) Select(at);
		}
		catch (OperationCanceledException) { }
	}

	private void BoxKeyDown(object sender, KeyEventArgs e)
	{
		int at = list.SelectedIndices.Count > 0 ? list.SelectedIndices[0] : -1;
		switch (e.KeyCode)
		{
		case Keys.Down when list.Items.Count > 0:
			Select(Math.Min(at + 1, list.Items.Count - 1));
			break;
		case Keys.Up when list.Items.Count > 0:
			Select(Math.Max(at - 1, 0));
			break;
		case Keys.Enter:
			Choose(e.Control);
			break;
		default:
			return;
		}
		e.Handled = e.SuppressKeyPress = true;
	}

	private void Choose(bool show)
	{
		if (list.SelectedItems.Count == 0 || list.SelectedItems[0].Tag is not Entry entry) return;
		Chosen = show && entry.Show != null ? entry.Show : entry.Open;
		DialogResult = DialogResult.OK;
	}

	protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
	{
		if (keyData != Keys.Escape) return base.ProcessCmdKey(ref msg, keyData);
		DialogResult = DialogResult.Cancel;
		return true;
	}
}
