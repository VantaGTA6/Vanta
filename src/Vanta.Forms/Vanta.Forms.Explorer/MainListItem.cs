using System.IO;
using System.Windows.Forms;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;

namespace Vanta.Forms.Explorer;

public class MainListItem
{
	public string Name { get; set; }

	public MainTreeFolder Parent { get; set; }

	public MainTreeFolder Folder { get; set; }

	public GameArchiveFileInfo File { get; set; }

	public string Path { get; set; }

	public string FullPath { get; set; }

	public FileTypeInfo FileType { get; set; }

	public string FileTypeText { get; set; }

	public long FileSize { get; set; }

	public string FileSizeText { get; set; }

	public string Attributes { get; set; }

	public FileTypeIcon Icon { get; set; }

	public MainListItem(MainTreeFolder f)
	{
		Parent = f?.Parent;
		Folder = f;
		Name = f.Name;
		Path = f.Path;
		FullPath = f.FullPath;
	}

	public MainListItem(string file, string prepath, string rootpath, MainTreeFolder parent)
	{
		Parent = parent;
		Name = new FileInfo(file).Name;
		Path = prepath + file.Replace(rootpath, "").Substring(1);
		FullPath = file;
	}

	public MainListItem(GameArchiveFileInfo file, string prepath, string rootpath, MainTreeFolder parent)
	{
		Parent = parent;
		File = file;
		Name = file.Name;
		Path = prepath + file.Path;
		FullPath = rootpath + "\\" + file.Path;
	}

	public override string ToString()
	{
		return Name;
	}

	public void CacheDetails(ExploreForm form, FileManager fman)
	{
		MainTreeFolder folder = Folder;
		FileType = fman.GetFileType(Name);
		FileTypeText = FileType.Name;
		FileSizeText = "";
		Attributes = "";
		Icon = FileType.Icon;
		if (File != null)
		{
			FileSize = File.Size;
			FileSizeText = TextUtil.GetBytesReadable(FileSize);
			Attributes = File.Attributes;
			if (string.IsNullOrEmpty(Attributes) && (fman as ITextureLibrary)?.DescribeTexture(File) is { } texture)
			{
				Attributes = $"{texture.Width} x {texture.Height}  {texture.Format}";
			}
		}
		else if (folder != null)
		{
			if (folder.Archive != null)
			{
				FileSize = folder.Archive.Size;
				FileSizeText = TextUtil.GetBytesReadable(FileSize);
				Attributes += folder.Archive.Attributes;
			}
			else
			{
				FileTypeText = "Folder";
				Icon = FileTypeIcon.Folder;
				int itemCount = folder.GetItemCount();
				FileSize = itemCount;
				FileSizeText = itemCount + " item" + ((itemCount != 1) ? "s" : "");
			}
		}
		else
		{
			FileInfo fileInfo = new FileInfo(FullPath);
			if (fileInfo.Exists)
			{
				FileSize = fileInfo.Length;
				FileSizeText = TextUtil.GetBytesReadable(fileInfo.Length);
			}
		}
	}

	public int SortCompare(MainListItem i, int col, SortOrder dir)
	{
		bool flag = dir == SortOrder.Descending;
		if (Folder != null)
		{
			if (i.Folder == null)
			{
				if (!flag)
				{
					return -1;
				}
				return 1;
			}
		}
		else if (i.Folder != null)
		{
			if (!flag)
			{
				return 1;
			}
			return -1;
		}
		MainListItem mainListItem = this;
		MainListItem mainListItem2 = i;
		if (flag)
		{
			mainListItem = i;
			mainListItem2 = this;
		}
		switch (col)
		{
		default:
			return mainListItem.Name.CompareTo(mainListItem2.Name);
		case 1:
		{
			int num2 = mainListItem.FileTypeText.CompareTo(mainListItem2.FileTypeText);
			if (num2 == 0)
			{
				return mainListItem.Name.CompareTo(mainListItem2.Name);
			}
			return num2;
		}
		case 2:
			return mainListItem.FileSize.CompareTo(mainListItem2.FileSize);
		case 3:
		{
			int num = mainListItem.Attributes.CompareTo(mainListItem2.Attributes);
			if (num == 0)
			{
				return mainListItem.Name.CompareTo(mainListItem2.Name);
			}
			return num;
		}
		case 4:
			return mainListItem.Path.CompareTo(mainListItem2.Path);
		}
	}

	public GameArchiveEntry GetGameArchiveEntry()
	{
		GameArchive gameArchive = Folder?.Archive;
		GameArchiveDirectory gameArchiveDirectory = Folder?.ArchiveFolder;
		GameArchiveEntry gameArchiveEntry = File;
		if (gameArchiveEntry == null)
		{
			if (gameArchive != null)
			{
				gameArchiveEntry = gameArchive.ParentFileInfo;
			}
			else if (gameArchiveDirectory != null)
			{
				gameArchiveEntry = gameArchiveDirectory;
			}
		}
		return gameArchiveEntry;
	}
}
