using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;

namespace Vanta.Core.Engine;

[TypeConverter(typeof(ExpandableObjectConverter))]
public abstract class GameArchive
{
	public string Name { get; set; }

	public string Path { get; set; }

	public string FilePath { get; set; }

	public string Attributes { get; set; }

	public long Size { get; set; }

	public GameArchiveDirectory Root { get; set; }

	public GameArchive Parent { get; set; }

	public GameArchiveFileInfo ParentFileInfo { get; set; }

	public List<GameArchiveEntry> AllEntries { get; set; }

	public List<GameArchive> Children { get; set; }

	public void ReadStructure()
	{
		using BinaryReader binaryReader = new BinaryReader(File.OpenRead(FilePath));
		if (binaryReader.BaseStream.Length > 0)
		{
			ReadStructure(binaryReader);
		}
	}

	public abstract void ReadStructure(BinaryReader br);

	public abstract bool EnsureEditable(Func<string, string, bool> confirm);

	public abstract byte[] ExtractFile(GameArchiveFileInfo f, bool compressed = false);

	public virtual long GetDefragmentedSize(bool recursive = true)
	{
		return Size;
	}

	public GameArchive FindChildArchive(GameArchiveEntry f)
	{
		GameArchive result = null;
		if (Children != null)
		{
			foreach (GameArchive child in Children)
			{
				if (child.ParentFileInfo == f)
				{
					result = child;
					break;
				}
			}
		}
		return result;
	}

	public GameArchive GetTopParent()
	{
		GameArchive gameArchive = this;
		while (gameArchive.Parent != null)
		{
			gameArchive = gameArchive.Parent;
		}
		return gameArchive;
	}

	public string GetPhysicalFilePath()
	{
		return GetTopParent().FilePath;
	}

	public bool IsInModsFolder()
	{
		return GetTopParent().Path.StartsWith("mods\\");
	}

	public string CopyToModsFolder(out string status)
	{
		GameArchive topParent = GetTopParent();
		string path = topParent.Path;
		string filePath = topParent.FilePath;
		if (path.StartsWith("mods\\"))
		{
			status = "already in mods folder";
			return null;
		}
		if (!filePath.EndsWith(path))
		{
			throw new DirectoryNotFoundException("Expected full parent path to end with relative path");
		}
		string text = filePath.Replace(path, "mods\\") + path;
		try
		{
			File.Copy(filePath, text);
			status = $"copied \"{topParent.Name}\" from \"{filePath}\" to \"{text}\"";
			return text;
		}
		catch (IOException ex)
		{
			status = $"unable to copy \"{topParent.Name}\" from \"{filePath}\" to \"{text}\": {ex.Message}";
			return null;
		}
	}

	public override string ToString()
	{
		return Path;
	}
}
