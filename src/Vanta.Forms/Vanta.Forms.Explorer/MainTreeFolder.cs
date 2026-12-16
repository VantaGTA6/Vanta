using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;
using Vanta.Core.Engine;

namespace Vanta.Forms.Explorer;

public class MainTreeFolder
{
	public string Name { get; set; }

	public string Path { get; set; }

	public string FullPath { get; set; }

	public Game Game { get; set; }

	public GameArchive Archive { get; set; }

	public GameArchiveDirectory ArchiveFolder { get; set; }

	public List<string> Files { get; set; }

	public MainTreeFolder Parent { get; set; }

	public List<MainTreeFolder> Children { get; set; }

	public List<MainListItem> ListItems { get; set; }

	public TreeNode TreeNode { get; set; }

	public bool IsSearchResults { get; set; }

	public string SearchTerm { get; set; }

	public bool IsExtraFolder { get; set; }

	public FileTypeIcon Icon { get; set; }

	public void AddFile(string file)
	{
		if (Files == null)
		{
			Files = new List<string>();
		}
		Files.Add(file);
	}

	public void AddChild(MainTreeFolder child)
	{
		if (Children == null)
		{
			Children = new List<MainTreeFolder>();
		}
		Children.Add(child);
		child.Parent = this;
	}

	public void AddChildToHierarchy(MainTreeFolder child)
	{
		string text = child.Path.Replace(Path + "\\", "");
		int num = text.IndexOf('\\');
		int num2 = 0;
		MainTreeFolder mainTreeFolder = this;
		while (num > 0)
		{
			string value = text.Substring(num2, num - num2);
			if (mainTreeFolder.Children == null)
			{
				break;
			}
			foreach (MainTreeFolder child2 in mainTreeFolder.Children)
			{
				if (child2.Name.Equals(value, StringComparison.InvariantCultureIgnoreCase))
				{
					mainTreeFolder = child2;
					break;
				}
			}
			num2 = num + 1;
			if (num2 >= text.Length)
			{
				break;
			}
			num = text.IndexOf('\\', num2);
		}
		mainTreeFolder.AddChild(child);
	}

	public void EnsureFile(string file)
	{
		if (Files == null || !Files.Contains(file))
		{
			AddFile(file);
		}
	}

	public void RemoveFile(string file)
	{
		if (Files != null)
		{
			Files.Remove(file);
		}
	}

	public List<MainListItem> GetListItems()
	{
		if (ListItems == null)
		{
			ListItems = new List<MainListItem>();
			string rootpath = Game?.GameFolder;
			string prepath = Game?.GamePathPrefix ?? "";
			if (Children != null)
			{
				foreach (MainTreeFolder child in Children)
				{
					ListItems.Add(new MainListItem(child));
				}
			}
			if (Files != null)
			{
				foreach (string file in Files)
				{
					ListItems.Add(new MainListItem(file, prepath, rootpath, this));
				}
			}
			if (ArchiveFolder != null && ArchiveFolder.Files != null)
			{
				foreach (GameArchiveFileInfo file2 in ArchiveFolder.Files)
				{
					if (!file2.IsArchive)
					{
						ListItems.Add(new MainListItem(file2, prepath, rootpath, this));
					}
				}
			}
		}
		return ListItems;
	}

	public int GetItemCount()
	{
		int num = 0;
		if (Children != null)
		{
			num += Children.Count;
		}
		if (Files != null)
		{
			num += Files.Count;
		}
		if (ArchiveFolder != null && ArchiveFolder.Files != null)
		{
			foreach (GameArchiveFileInfo file in ArchiveFolder.Files)
			{
				if (!file.IsArchive)
				{
					num++;
				}
			}
		}
		return num;
	}

	public string GetToolText()
	{
		if (string.IsNullOrEmpty(Path))
		{
			return Name;
		}
		return Path;
	}

	public int Search(string[] terms, ExploreForm form)
	{
		int num = 0;
		if (SearchMatch(Name.ToLowerInvariant(), terms))
		{
			form.AddSearchResult(new MainListItem(this));
			num++;
		}
		string gameFolder = Game.GameFolder;
		string gamePathPrefix = Game.GamePathPrefix;
		if (Files != null)
		{
			foreach (string file in Files)
			{
				if (SearchMatch(new FileInfo(file).Name.ToLowerInvariant(), terms))
				{
					form.AddSearchResult(new MainListItem(file, gamePathPrefix, gameFolder, this));
					num++;
				}
			}
		}
		if (ArchiveFolder != null && ArchiveFolder.Files != null)
		{
			foreach (GameArchiveFileInfo file2 in ArchiveFolder.Files)
			{
				if (!file2.IsArchive && SearchMatch(file2.NameLower, terms))
				{
					form.AddSearchResult(new MainListItem(file2, gamePathPrefix, gameFolder, this));
					num++;
				}
			}
		}
		if (Children != null)
		{
			foreach (MainTreeFolder child in Children)
			{
				num += child.Search(terms, form);
			}
		}
		form.AddSearchResult(null);
		return num;
	}

	public static bool SearchMatch(string test, string[] terms)
	{
		int num = 0;
		for (int i = 0; i < terms.Length; i++)
		{
			if (num >= test.Length)
			{
				return false;
			}
			string text = terms[i];
			int num2 = test.IndexOf(text, num);
			if (num2 < 0)
			{
				return false;
			}
			num = num2 + text.Length;
		}
		return true;
	}

	public void Clear()
	{
		Archive = null;
		ArchiveFolder = null;
		Files = null;
		Parent = null;
		Children = null;
		ListItems = null;
		TreeNode = null;
	}

	public MainTreeFolder TryFindSubFolder(string pathl)
	{
		if (!pathl.StartsWith(Path, StringComparison.InvariantCultureIgnoreCase))
		{
			return null;
		}
		MainTreeFolder mainTreeFolder = this;
		while (mainTreeFolder.Children != null)
		{
			MainTreeFolder mainTreeFolder2 = null;
			foreach (MainTreeFolder child in mainTreeFolder.Children)
			{
				if (pathl.StartsWith(child.Path, StringComparison.InvariantCultureIgnoreCase))
				{
					mainTreeFolder2 = child;
					break;
				}
			}
			if (mainTreeFolder2 == null)
			{
				break;
			}
			mainTreeFolder = mainTreeFolder2;
		}
		return mainTreeFolder;
	}

	public MainTreeFolder GetRoot()
	{
		MainTreeFolder mainTreeFolder = this;
		while (mainTreeFolder.Parent != null)
		{
			mainTreeFolder = mainTreeFolder.Parent;
		}
		return mainTreeFolder;
	}

	public override string ToString()
	{
		return Name;
	}
}
