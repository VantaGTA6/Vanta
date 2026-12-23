using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;
using Vanta.Forms.Utilities;

namespace Vanta.Forms.Explorer;

/// <summary>Favourites, recent files, quick open and files dropped from Windows.</summary>
public partial class ExploreForm
{
	public static Setting FavouritesSetting = Settings.Register("Explorer.Favourites", SettingType.String, "");

	public static Setting RecentSetting = Settings.Register("Explorer.Recent", SettingType.String, "");

	private const int MaxDroppedFiles = 10;

	private readonly PathList favourites = new(FavouritesSetting, 100);

	private readonly PathList recent = new(RecentSetting, 20);

	private readonly ToolStripMenuItem goMenu = new("&Go") { Name = "GoMenu" };

	private readonly ToolStripMenuItem favouriteMenu = new("Add to favourites") { Name = "GoFavouriteMenu", ShortcutKeys = Keys.Control | Keys.D };

	private int fixedGoItems;

	private void InitPlaces()
	{
		var quick = new ToolStripMenuItem("Quick open...", null, (_, _) => BeginInvoke(QuickOpen)) { Name = "GoQuickOpenMenu", ShortcutKeys = Keys.Control | Keys.K };
		var search = new ToolStripMenuItem("Search", null, (_, _) => SearchTextBox.Focus()) { Name = "GoSearchMenu", ShortcutKeys = Keys.Control | Keys.F };
		var address = new ToolStripMenuItem("Address", null, (_, _) => { LocationTextBox.Focus(); LocationTextBox.SelectAll(); }) { Name = "GoAddressMenu", ShortcutKeys = Keys.Control | Keys.L };
		favouriteMenu.Click += (_, _) => ToggleFavourite(PlaceToMark());
		goMenu.DropDownItems.AddRange(new ToolStripItem[] { quick, search, address, new ToolStripSeparator(), favouriteMenu });
		fixedGoItems = goMenu.DropDownItems.Count;
		goMenu.DropDownOpening += (_, _) => FillGoMenu();
		MainMenu.Items.Insert(MainMenu.Items.IndexOf(ViewMenu) + 1, goMenu);

		var preview = new ToolStripMenuItem("Preview pane", null, (_, _) => ToggleSelectionPreview()) { Name = "ViewPreviewMenu", ShortcutKeys = Keys.F3 };
		ViewMenu.DropDownItems.Add(preview);
		ViewMenu.DropDownOpening += (_, _) => preview.Checked = !previewSplit.Panel2Collapsed;

		var mark = new ToolStripMenuItem("Add to favourites") { Name = "ListContextFavouriteMenu", ShortcutKeyDisplayString = "Ctrl+D" };
		mark.Click += (_, _) => ToggleFavourite(PlaceToMark());
		ListContextMenu.Items.Insert(ListContextMenu.Items.IndexOf(ListContextCopyMenu), mark);
		ListContextMenu.Opening += (_, _) => mark.Text = FavouriteText(PlaceToMark());
		var markFolder = new ToolStripMenuItem("Add to favourites") { Name = "TreeContextFavouriteMenu" };
		markFolder.Click += (_, _) => ToggleFavourite(CurrentFolder?.Path);
		TreeContextMenu.Items.Insert(0, markFolder);
		TreeContextMenu.Opening += (_, _) => markFolder.Text = FavouriteText(CurrentFolder?.Path);

		// Windows gives a drop to the closest control that takes them, so this covers everything but the list.
		AllowDrop = true;
		DragEnter += (_, e) => { if (DroppedPaths(e) != null) e.Effect = DragDropEffects.Copy; };
		DragDrop += (_, e) => OpenDropped(DroppedPaths(e));
	}

	private string FavouriteText(string path) => path != null && favourites.Contains(path) ? "Remove from favourites" : "Add to favourites";

	/// <summary>The selected entry, or the open folder when nothing is selected.</summary>
	private string PlaceToMark() => SelectedItem()?.Path?.Replace('/', '\\') ?? (CurrentFolder is { IsSearchResults: false } folder ? folder.Path : null);

	private void ToggleFavourite(string path)
	{
		if (string.IsNullOrEmpty(path)) return;
		bool had = favourites.Contains(path);
		if (had) favourites.Remove(path);
		else favourites.Add(path);
		UpdateStatus((had ? "Removed from favourites: " : "Added to favourites: ") + path);
	}

	private void FillGoMenu()
	{
		while (goMenu.DropDownItems.Count > fixedGoItems)
		{
			ToolStripItem last = goMenu.DropDownItems[^1];
			goMenu.DropDownItems.Remove(last);
			last.Dispose();
		}
		favouriteMenu.Text = FavouriteText(PlaceToMark());
		foreach (string path in favourites.Items.Take(30)) goMenu.DropDownItems.Add(PlaceItem(path));
		goMenu.DropDownItems.Add(new ToolStripSeparator());
		var files = new ToolStripMenuItem("Recent files") { Name = "GoRecentMenu", Enabled = recent.Items.Count > 0 };
		foreach (string path in recent.Items) files.DropDownItems.Add(PlaceItem(path));
		if (files.Enabled)
		{
			files.DropDownItems.Add(new ToolStripSeparator());
			files.DropDownItems.Add("Clear", null, (_, _) => recent.Clear());
		}
		goMenu.DropDownItems.Add(files);
	}

	private ToolStripMenuItem PlaceItem(string path)
	{
		string name = Path.GetFileName(path.TrimEnd('\\'));
		var item = new ToolStripMenuItem((name.Length > 0 ? name : path).Replace("&", "&&")) { ToolTipText = path };
		item.Click += (_, _) => OpenPlace(path, open: true);
		return item;
	}

	private void Remember(MainListItem item)
	{
		if (!string.IsNullOrEmpty(item?.Path)) recent.Add(item.Path.Replace('/', '\\'));
	}

	/// <summary>Goes to a folder, or to a file's folder with the file selected and, if asked, opened.</summary>
	private void OpenPlace(string path, bool open, GameArchiveFileInfo file = null)
	{
		if (FindFolder(path) is { } folder)
		{
			SelectSection(FilesSection);
			Navigate(folder);
			return;
		}
		int cut = path.LastIndexOf('\\');
		if (cut > 0 && FindFolder(path[..cut]) is { } parent)
		{
			SelectSection(FilesSection);
			Navigate(parent);
			int index = CurrentFiles?.FindIndex(i => file != null ? i.File == file : string.Equals(i.Path.Replace('/', '\\'), path, StringComparison.OrdinalIgnoreCase)) ?? -1;
			if (index >= 0 && index < MainListView.VirtualListSize)
			{
				MainListView.SelectedIndices.Clear();
				MainListView.SelectedIndices.Add(index);
				MainListView.EnsureVisible(index);
				MainListView.Focus();
				if (open) View(CurrentFiles[index]);
				return;
			}
		}
		if (Path.IsPathFullyQualified(path) && File.Exists(path)) OpenDropped(new[] { path });
		else UpdateStatus("Not found: " + path);
	}

	private MainTreeFolder FindFolder(string path)
	{
		path = path.TrimEnd('\\');
		foreach (MainTreeFolder root in RootFolders.Concat(ExtraRootFolders))
		{
			MainTreeFolder folder = root;
			string at = (root.Path ?? "").TrimEnd('\\');
			if (string.Equals(at, path, StringComparison.OrdinalIgnoreCase)) return root;
			if (!path.StartsWith(at + "\\", StringComparison.OrdinalIgnoreCase)) continue;
			foreach (string name in path[(at.Length + 1)..].Split('\\'))
			{
				folder = folder.Children?.FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
				if (folder == null) break;
			}
			if (folder != null) return folder;
		}
		return null;
	}

	private void QuickOpen()
	{
		if (!Ready) return;
		var places = new List<QuickOpenForm.Entry>();
		foreach (string path in favourites.Items) places.Add(PlaceEntry(path, "Favourite"));
		foreach (string path in recent.Items.Where(p => !favourites.Contains(p))) places.Add(PlaceEntry(path, "Recent"));
		foreach (Section section in SectionGroups.SelectMany(g => g)) places.Add(new(section.Name, "Section", section.Hint, FileTypeIcon.Application, () => SelectSection(section)));
		MainTreeFolder[] roots = RootFolders.ToArray();
		using var form = new QuickOpenForm(places, FileIcons16.Icons, (query, token) => Find(roots, query, token).Select(FileEntry));
		if (form.ShowDialog(this) == DialogResult.OK) form.Chosen?.Invoke();
	}

	private QuickOpenForm.Entry PlaceEntry(string path, string kind)
	{
		string name = Path.GetFileName(path.TrimEnd('\\'));
		FileTypeIcon icon = FindFolder(path) != null ? FileTypeIcon.Folder : GetFileManager(RootFolders.FirstOrDefault()?.Game)?.GetFileType(name).Icon ?? FileTypeIcon.File;
		return new(name.Length > 0 ? name : path, kind, path, icon, () => OpenPlace(path, open: true), () => OpenPlace(path, open: false));
	}

	private QuickOpenForm.Entry FileEntry(MainListItem item)
	{
		string path = item.Path.Replace('/', '\\');
		return new(item.Name, item.FileTypeText, path, item.Icon, () => OpenPlace(path, true, item.File), () => OpenPlace(path, false, item.File));
	}

	/// <summary>Files dragged from Windows; null for anything else and for files dragged out of this window.</summary>
	private string[] DroppedPaths(DragEventArgs e) =>
		Ready && e.Data.GetDataPresent(DataFormats.FileDrop) && e.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } paths
			&& !paths[0].StartsWith(GetDropFolder(), StringComparison.OrdinalIgnoreCase) ? paths : null;

	/// <summary>Opens loose files in their viewers and adds folders to the tree. Nothing is imported or changed.</summary>
	private void OpenDropped(string[] paths)
	{
		if (paths == null) return;
		MainTreeFolder root = RootFolders.FirstOrDefault(r => r.Game != null && r.Game == GetCurrentGame()) ?? RootFolders.FirstOrDefault(r => r.Game != null);
		if (GetFileManager(root?.Game) is not { } manager) return;
		foreach (string path in paths.Take(MaxDroppedFiles))
		{
			if (Directory.Exists(path)) OpenFolder(path);
			else if (path.EndsWith(manager.ArchiveExtension, StringComparison.OrdinalIgnoreCase)) UpdateStatus("To browse " + Path.GetFileName(path) + ", drop the folder it is in.");
			else if (File.Exists(path))
			{
				var item = new MainListItem(path, "", Path.GetDirectoryName(path), root) { Path = path };
				item.CacheDetails(this, manager);
				View(item);
			}
		}
		if (paths.Length > MaxDroppedFiles) UpdateStatus($"Opened the first {MaxDroppedFiles} of {paths.Length} files.");
	}
}
