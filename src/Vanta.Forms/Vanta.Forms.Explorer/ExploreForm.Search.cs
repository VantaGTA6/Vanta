using Vanta.Forms.Themes;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;
using Vanta.Forms.Utilities;

namespace Vanta.Forms.Explorer;

/// <summary>
/// Search and filter, both with the syntax of <see cref="FileSearchQuery"/>. A search runs while the text is typed, walks the
/// tree in the background, fills the list as it finds files and stops on Esc, on new text and when another folder is opened.
/// </summary>
public partial class ExploreForm
{
	private const int MaxSearchResults = 100_000;

	private const string SearchHelp = "Words must all match; * and ? are wildcards; -word excludes.\n"
		+ "type:model  type:texture  type:audio  type:script\nformat:ydr  format:bc7  name:door  path:levels\n"
		+ "size:>=1mb  width:>=2048  height:<512  mips:1  hash:0x...";

	private readonly System.Windows.Forms.Timer searchDelay = new() { Interval = 300 };

	private CancellationTokenSource searchRun;

	private MainTreeFolder folderBeforeSearch;

	private void InitSearch()
	{
		SearchTextBox.TextBox.PlaceholderText = "Search   type:model size:>1mb";
		SearchTextBox.ToolTipText = SearchHelp;
		SearchTextBox.Size = new System.Drawing.Size(250, SearchTextBox.Height);
		SearchTextBox.KeyDown += SearchTextBox_KeyDown;
		SearchGlobalButton.Text = "Search every folder";
		SearchFilterButton.Text = "Filter this folder";
		SearchButton.Text = Lang.Source(SearchGlobalButton);
		SearchButton.DropDownItems.Add(new ToolStripSeparator());
		foreach (var (text, term) in new[]
		{
			("Only models", "type:model"), ("Only textures", "type:texture"), ("Only audio", "type:audio"), ("Only animations", "type:animation"),
			("Only scripts", "type:script"), ("Only metadata", "type:metadata"), ("Larger than 1 MB", "size:>=1mb"), ("Textures 2048 or wider", "width:>=2048"),
		})
		{
			var item = new ToolStripMenuItem(text) { ShortcutKeyDisplayString = term, Name = "Search_" + term };
			item.Click += (_, _) => AddSearchTerm(term);
			SearchButton.DropDownItems.Add(item);
		}
		searchDelay.Tick += (_, _) =>
		{
			searchDelay.Stop();
			if (SearchFilterButton.Checked) FilterUpdate();
			else Search(SearchTextBox.Text);
		};
		FormClosed += (_, _) => { searchRun?.Cancel(); searchDelay.Dispose(); };
	}

	/// <summary>Adds a filter to the text, in place of one for the same thing.</summary>
	private void AddSearchTerm(string term)
	{
		string field = term[..(term.IndexOf(':') + 1)];
		var words = SearchTextBox.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => !w.StartsWith(field, StringComparison.OrdinalIgnoreCase));
		SearchTextBox.Focus();
		SearchTextBox.Text = string.Join(' ', words.Append(term));
		SearchTextBox.SelectionStart = SearchTextBox.Text.Length;
	}

	private void SearchTextBox_TextChanged(object sender, EventArgs e)
	{
		searchDelay.Stop();
		// Opening a folder of results writes its own text here.
		if (!SearchFilterButton.Checked && CurrentFolder is { IsSearchResults: true } && SearchTextBox.Text.Trim() == CurrentFolder.SearchTerm) return;
		searchDelay.Start();
	}

	private void SearchTextBox_KeyDown(object sender, KeyEventArgs e)
	{
		if (e.KeyCode == Keys.Escape)
		{
			if (searchRun != null) searchRun.Cancel();
			else SearchTextBox.Text = "";
		}
		else if (e.KeyCode == Keys.Down && MainListView.VirtualListSize > 0)
		{
			MainListView.Focus();
			if (MainListView.SelectedIndices.Count == 0) MainListView.SelectedIndices.Add(0);
		}
		else return;
		e.Handled = e.SuppressKeyPress = true;
	}

	/// <summary>Finds files in every folder.</summary>
	public async void Search(string text)
	{
		searchDelay.Stop();
		searchRun?.Cancel();
		if (!Ready) return;
		text = (text ?? "").Trim();
		FileSearchQuery query = FileSearchQuery.Parse(text);
		if (query.IsEmpty)
		{
			// Clearing the box goes back to the folder the search started from.
			if (text.Length == 0 && CurrentFolder is { IsSearchResults: true } && folderBeforeSearch != null) Navigate(folderBeforeSearch);
			return;
		}
		SearchButton.Image = SearchGlobalButton.Image;
		SearchButton.Text = Lang.Source(SearchGlobalButton);
		SearchButton.Checked = false;
		SearchGlobalButton.Checked = true;
		SearchFilterButton.Checked = false;
		var results = new List<MainListItem>();
		if (CurrentFolder is { IsSearchResults: true } && CurrentFolder == SearchResults && MainTreeView.SelectedNode?.Tag == SearchResults)
		{
			// Keep one folder of results while typing, so Back leaves the search in one step.
			SearchResults.Name = SearchResults.Path = "Search Results: " + text;
			SearchResults.SearchTerm = text;
			SearchResults.ListItems = results;
			MainTreeView.SelectedNode.Text = SearchResults.Name;
			LocationTextBox.Text = SearchResults.Path;
			RefreshMainListView();
		}
		else
		{
			if (CurrentFolder is { IsSearchResults: false }) folderBeforeSearch = CurrentFolder;
			SearchResults = new MainTreeFolder { Name = "Search Results: " + text, Path = "Search Results: " + text, IsSearchResults = true, SearchTerm = text, Icon = FileTypeIcon.Folder, ListItems = results };
			bool typing = SearchTextBox.Focused;
			int caret = SearchTextBox.SelectionStart;
			Navigate(SearchResults);
			if (typing)
			{
				SearchTextBox.Focus();
				// Entering the box selects its text a moment later, and the next key would replace it.
				BeginInvoke(() => SearchTextBox.Select(caret, 0));
			}
		}
		if (SearchTextBox.Text.Trim() != text) SearchTextBox.Text = text;
		SortDirection = SortOrder.None;
		MainListView.SetSortIcon(SortColumnIndex, SortDirection);

		var run = searchRun = new CancellationTokenSource();
		var found = new List<MainListItem>();
		MainTreeFolder[] roots = RootFolders.ToArray();
		bool full = false;
		string failed = null;
		Searching = true;
		UpdateStatus("Searching... (Esc stops)");
		Task work = Task.Run(() =>
		{
			int count = 0;
			foreach (MainListItem item in Find(roots, query, run.Token))
			{
				lock (found) found.Add(item);
				if (++count < MaxSearchResults) continue;
				full = true;
				return;
			}
		});
		bool more = true;
		while (more)
		{
			await Task.WhenAny(work, Task.Delay(150));
			more = !work.IsCompleted;
			if (IsDisposed) return;
			// The list shows something else now: another folder, a filter or a newer search.
			if (searchRun != run || CurrentFiles != results)
			{
				run.Cancel();
				break;
			}
			lock (found)
			{
				results.AddRange(found);
				found.Clear();
			}
			if (MainListView.VirtualListSize != results.Count) MainListView.VirtualListSize = results.Count;
			if (more) UpdateStatus($"Searching... {results.Count:N0} found (Esc stops)");
		}
		try { await work; }
		catch (OperationCanceledException) { }
		catch (Exception ex) when (ex is not OutOfMemoryException) { failed = ex.Message; }
		if (searchRun != run) return;
		searchRun = null;
		Searching = false;
		if (IsDisposed || CurrentFiles != results) return;
		UpdateStatus(failed != null ? $"Search stopped: {failed}"
			: run.IsCancellationRequested ? $"Search stopped. {results.Count:N0} found."
			: full ? $"Showing the first {results.Count:N0} files found. Add a word or a filter to narrow it down."
			: $"{results.Count:N0} found.");
	}

	private IEnumerable<MainListItem> Find(MainTreeFolder[] roots, FileSearchQuery query, CancellationToken token)
	{
		var pending = new Stack<MainTreeFolder>(roots.Reverse());
		while (pending.TryPop(out MainTreeFolder folder))
		{
			token.ThrowIfCancellationRequested();
			FileManager manager = GetFileManager(folder);
			string root = folder.Game?.GameFolder;
			string prefix = folder.Game?.GamePathPrefix ?? "";
			if (query.Matches(new ExplorerFile(manager, folder))) yield return Details(new MainListItem(folder), manager);
			foreach (string file in folder.Files ?? new List<string>())
				if (query.Matches(new ExplorerFile(manager, file, root))) yield return Details(new MainListItem(file, prefix, root ?? "", folder), manager);
			int n = 0;
			foreach (GameArchiveFileInfo file in folder.ArchiveFolder?.Files ?? new List<GameArchiveFileInfo>())
			{
				if ((++n & 1023) == 0) token.ThrowIfCancellationRequested();
				if (!file.IsArchive && query.Matches(new ExplorerFile(manager, file))) yield return Details(new MainListItem(file, prefix, root, folder), manager);
			}
			if (folder.Children != null)
				for (int i = folder.Children.Count - 1; i >= 0; i--) pending.Push(folder.Children[i]);
		}
	}

	private MainListItem Details(MainListItem item, FileManager manager)
	{
		if (manager != null) item.CacheDetails(this, manager);
		return item;
	}

	private void FilterUpdate()
	{
		if (CurrentFolder == null) return;
		FileSearchQuery query = FileSearchQuery.Parse(SearchTextBox.Text);
		List<MainListItem> all = CurrentFolder.GetListItems();
		CurrentFiles = SearchFilterButton.Checked && !query.IsEmpty
			? all.Where(item => query.Matches(new ExplorerFile(GetFileManager(item), item))).ToList() : all;
		SortMainListView(SortColumnIndex, SortDirection);
		if (CurrentFiles != all) UpdateStatus($"{CurrentFiles.Count:N0} of {all.Count:N0} items shown");
	}
}
