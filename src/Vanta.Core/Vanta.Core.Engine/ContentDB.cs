using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Resources;
using Vanta.Core.Formats.DDS;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public class ContentDB
{
	public class IndexSource
	{
		public string Name;

		public string Path;

		public FileManager FileMan;

		public ResourceManager ResourceMan;

		public IndexItem[] Items;

		public List<IndexItem> ItemsList = new List<IndexItem>();

		public Dictionary<string, IndexItem> ItemsDict = new Dictionary<string, IndexItem>();
	}

	public struct IndexItem
	{
		public string Source;

		public string Name;

		public string Path;

		public ContentFileTypeInfo TypeInfo;

		public ContentType Type;
	}

	public static Setting ContentPathSetting;

	public static Dictionary<string, ContentFileTypeInfo> DefaultFileTypes;

	public static Dictionary<string, ContentFileTypeInfo> DefaultFileTypesDisplay;

	private Dictionary<string, IndexSource> SourceDict = new Dictionary<string, IndexSource>();

	public IndexSource[] SourceArr;

	static ContentDB()
	{
		ContentPathSetting = Settings.Register("ContentDB.Path", SettingType.String, "\\ContentDB", requireRestart: true);
		DefaultFileTypes = new Dictionary<string, ContentFileTypeInfo>();
		DefaultFileTypesDisplay = new Dictionary<string, ContentFileTypeInfo>();
		ContentFileTypeInfo[] array = new ContentFileTypeInfo[3]
		{
			new ContentFileTypeInfo
			{
				Name = "Texture Generator",
				Extension = ".cxtg",
				Type = ContentType.TexturePack,
				Create = () => new TextureGenFile()
			},
			new ContentFileTypeInfo
			{
				Name = "Texture Pack",
				Extension = ".cxtp",
				Type = ContentType.TexturePack,
				Create = () => new TexturePackFile()
			},
			new ContentFileTypeInfo
			{
				Name = "DDS File",
				Extension = ".dds",
				Type = ContentType.TexturePack,
				Create = () => new DDSFile()
			}
		};
		foreach (ContentFileTypeInfo contentFileTypeInfo in array)
		{
			DefaultFileTypes[contentFileTypeInfo.Extension] = contentFileTypeInfo;
			DefaultFileTypesDisplay[contentFileTypeInfo.Name + " (" + contentFileTypeInfo.Extension + ")"] = contentFileTypeInfo;
		}
	}

	public ContentDB(bool addDefaultSource = true)
	{
		if (addDefaultSource)
		{
			AddDefaultSource();
		}
	}

	public void AddDefaultSource()
	{
		string text = ContentPathSetting.GetString();
		if (!string.IsNullOrEmpty(text))
		{
			if (text.StartsWith("\\") || text.StartsWith("/"))
			{
				text = Path.Combine(StartupUtil.GetFolder(), text);
			}
			AddSource(text, "");
		}
	}

	public void AddSource(string path, string name = null)
	{
		if (path == null)
		{
			path = "";
		}
		if (name == null)
		{
			name = Path.GetFileName(path);
		}
		IndexSource indexSource = new IndexSource
		{
			Name = name,
			Path = path
		};
		if (Directory.Exists(path))
		{
			string[] files = Directory.GetFiles(path, "*", SearchOption.AllDirectories);
			if (files != null)
			{
				string[] array = files;
				foreach (string text in array)
				{
					string text2 = Path.GetExtension(text)?.ToLowerInvariant();
					if (text2 != null)
					{
						DefaultFileTypes.TryGetValue(text2, out var value);
						IndexItem indexItem = new IndexItem
						{
							Source = name,
							Name = Path.GetFileName(text),
							Path = text.Substring(path.Length),
							TypeInfo = value,
							Type = (value?.Type ?? ContentType.None)
						};
						indexSource.ItemsList.Add(indexItem);
						indexSource.ItemsDict[indexItem.Name] = indexItem;
					}
				}
			}
		}
		indexSource.Items = indexSource.ItemsList.ToArray();
		AddSource(indexSource);
	}

	public void AddSource(ResourceManager rman)
	{
		_ = rman?.BaseName;
		ResourceSet resourceSet = rman?.GetResourceSet(CultureInfo.InvariantCulture, createIfNotExists: true, tryParents: false);
		if (resourceSet == null)
		{
			return;
		}
		foreach (DictionaryEntry item in resourceSet)
		{
			item.Key?.ToString();
			_ = item.Value;
		}
	}

	public void AddSource(FileManager fman)
	{
		if (fman == null)
		{
			return;
		}
		string value = fman.Game?.ShortName;
		if (string.IsNullOrEmpty(value))
		{
			value = Path.GetFileName(fman.Folder);
		}
		if (string.IsNullOrEmpty(value))
		{
			return;
		}
		Dictionary<string, GameArchiveEntry> entryDict = fman.EntryDict;
		if (entryDict == null)
		{
			return;
		}
		foreach (KeyValuePair<string, GameArchiveEntry> item in entryDict)
		{
			_ = item;
		}
	}

	private void AddSource(IndexSource s)
	{
		if (s != null)
		{
			SourceDict[s.Name] = s;
			SourceArr = SourceDict.Values.ToArray();
		}
	}

	public FilePack LoadItem(string name, string source = null)
	{
		if (string.IsNullOrEmpty(name))
		{
			return null;
		}
		if (source == null)
		{
			source = "";
		}
		SourceDict.TryGetValue(source, out var value);
		if (value == null)
		{
			return null;
		}
		if (value.FileMan != null)
		{
			return LoadItem(name, value, value.FileMan);
		}
		if (value.ResourceMan != null)
		{
			return LoadItem(name, value, value.ResourceMan);
		}
		return LoadItem(name, value);
	}

	private FilePack LoadItem(string name, IndexSource s, FileManager fileMan)
	{
		return null;
	}

	private FilePack LoadItem(string name, IndexSource s, ResourceManager resMan)
	{
		return null;
	}

	private FilePack LoadItem(string name, IndexSource s)
	{
		if (s == null)
		{
			return null;
		}
		if (!s.ItemsDict.TryGetValue(name, out var value))
		{
			return null;
		}
		Func<FilePack> func = value.TypeInfo?.Create;
		if (func == null)
		{
			return null;
		}
		FilePack filePack = func();
		if (filePack == null)
		{
			return null;
		}
		string path = Path.Combine(s.Path, value.Path);
		if (!File.Exists(path))
		{
			return filePack;
		}
		byte[] array = File.ReadAllBytes(path);
		if (array != null)
		{
			filePack.Load(array);
		}
		return filePack;
	}

	public bool SaveItem(string path, FilePack file)
	{
		if (file == null)
		{
			return false;
		}
		string text = Path.GetExtension(path)?.ToLowerInvariant();
		if (string.IsNullOrEmpty(text))
		{
			return false;
		}
		if (!DefaultFileTypes.TryGetValue(text, out var value))
		{
			value = new ContentFileTypeInfo
			{
				Name = text + " File",
				Extension = text,
				Type = ContentType.None,
				Create = () => Activator.CreateInstance(file.GetType()) as FilePack
			};
		}
		IndexItem item = new IndexItem
		{
			Source = "",
			Name = Path.GetFileName(path),
			Path = path,
			TypeInfo = value,
			Type = value.Type
		};
		return SaveItem(item, file);
	}

	public bool SaveItem(IndexItem item, FilePack file)
	{
		if (file == null)
		{
			return false;
		}
		SourceDict.TryGetValue(item.Source, out var value);
		if (value == null)
		{
			return false;
		}
		if (value.FileMan != null)
		{
			return SaveItem(item, file, value, value.FileMan);
		}
		if (value.ResourceMan != null)
		{
			return SaveItem(item, file, value, value.ResourceMan);
		}
		return SaveItem(item, file, value);
	}

	private bool SaveItem(IndexItem item, FilePack file, IndexSource s, FileManager fileMan)
	{
		return false;
	}

	private bool SaveItem(IndexItem item, FilePack file, IndexSource s, ResourceManager resMan)
	{
		return false;
	}

	private bool SaveItem(IndexItem item, FilePack file, IndexSource s)
	{
		if (s == null)
		{
			return false;
		}
		if (file == null)
		{
			return false;
		}
		byte[] array = file.Save();
		if (array == null)
		{
			return false;
		}
		if (string.IsNullOrEmpty(s.Path))
		{
			return false;
		}
		if (!Directory.Exists(s.Path))
		{
			Directory.CreateDirectory(s.Path);
		}
		File.WriteAllBytes(Path.Combine(s.Path, item.Path), array);
		if (!s.ItemsDict.ContainsKey(item.Name))
		{
			s.ItemsDict[item.Name] = item;
			s.ItemsList.Add(item);
			s.Items = s.ItemsList.ToArray();
		}
		return true;
	}
}
