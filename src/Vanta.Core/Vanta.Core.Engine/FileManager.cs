using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Xml;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public abstract class FileManager
{
	public Game Game;

	public string Folder;

	public Dictionary<string, FileTypeInfo> FileTypes;

	public Dictionary<string, FileCreateInfo> CreateInfos;

	public Dictionary<string, GameArchive> ArchiveDict;

	public Dictionary<string, GameArchiveEntry> EntryDict;

	public Dictionary<string, GameArchiveFileInfo> ProjectDict;

	public List<GameArchive> AllArchives;

	public List<GameArchive> RootArchives;

	public Dictionary<string, GameArchive> StartupCache;

	public bool StartupCacheDirty;

	private object ProjectSyncRoot;

	public abstract string ArchiveTypeName { get; }

	public abstract string ArchiveExtension { get; }

	public FileManager(Game game)
	{
		Game = game;
		Folder = Game.GameFolder;
		FileTypes = new Dictionary<string, FileTypeInfo>();
		CreateInfos = new Dictionary<string, FileCreateInfo>();
		Clear();
		InitFileTypes();
		InitCreateInfos();
	}

	public virtual void Clear()
	{
		ArchiveDict = new Dictionary<string, GameArchive>();
		EntryDict = new Dictionary<string, GameArchiveEntry>();
		AllArchives = new List<GameArchive>();
		RootArchives = new List<GameArchive>();
	}

	public abstract void InitFileTypes();

	protected void InitGenericFileTypes()
	{
		InitFileType("", "File", FileTypeIcon.File);
		InitFileType(".dat", "Data File", FileTypeIcon.File);
		InitFileType(".cab", "CAB File", FileTypeIcon.File);
		InitFileType(".txt", "Text File", FileTypeIcon.TextFile, FileTypeAction.ViewText);
		InitFileType(".log", "LOG File", FileTypeIcon.TextFile, FileTypeAction.ViewText);
		InitFileType(".ini", "Config Text", FileTypeIcon.TextFile, FileTypeAction.ViewText);
		InitFileType(".vdf", "Steam Script File", FileTypeIcon.TextFile, FileTypeAction.ViewText);
		InitFileType(".xml", "XML File", FileTypeIcon.XmlFile, FileTypeAction.ViewXml);
		InitFileType(".asi", "ASI Plugin", FileTypeIcon.SystemFile);
		InitFileType(".dll", "Dynamic Link Library", FileTypeIcon.SystemFile);
		InitFileType(".exe", "Executable", FileTypeIcon.Application);
		InitFileType(".bik", "Bink Video", FileTypeIcon.Movie);
		InitFileType(".jpg", "JPEG Image", FileTypeIcon.Image);
		InitFileType(".jpeg", "JPEG Image", FileTypeIcon.Image);
		InitFileType(".gif", "GIF Image", FileTypeIcon.Image);
		InitFileType(".png", "Portable Network Graphics", FileTypeIcon.Image);
		InitFileType(".dds", "DirectDraw Surface", FileTypeIcon.Image);
	}

	protected void InitFileType(string ext, string name, FileTypeIcon icon, FileTypeAction defaultAction = FileTypeAction.ViewHex, bool xmlConvertible = false, bool xmlNeedsFolder = false, bool canAnalyze = false)
	{
		FileTypeInfo value = new FileTypeInfo(ext, name, icon, defaultAction, xmlConvertible, xmlNeedsFolder, canAnalyze);
		FileTypes[ext] = value;
	}

	protected void InitSubFileType(string ext, string subext, string name, FileTypeIcon icon, FileTypeAction defaultAction = FileTypeAction.ViewHex, bool xmlConvertible = false, bool xmlNeedsFolder = false, bool canAnalyze = false)
	{
		FileTypeInfo value = null;
		if (FileTypes.TryGetValue(ext, out value))
		{
			FileTypeInfo t = new FileTypeInfo(subext, name, icon, defaultAction, xmlConvertible, xmlNeedsFolder, canAnalyze);
			value.AddSubType(t);
		}
	}

	public FileTypeInfo GetFileType(string fn)
	{
		string text = Path.GetExtension(fn)?.ToLowerInvariant();
		if (string.IsNullOrEmpty(text))
		{
			return FileTypes[""];
		}
		// Search and preview ask from background threads, and an unknown extension adds an entry.
		lock (FileTypes)
		{
			if (FileTypes.TryGetValue(text, out var value))
			{
				if (value.SubTypes != null)
				{
					string text2 = fn.ToLowerInvariant();
					foreach (FileTypeInfo subType in value.SubTypes)
					{
						if (text2.EndsWith(subType.Extension))
						{
							return subType;
						}
					}
				}
				return value;
			}
			value = new FileTypeInfo(text, text.Substring(1).ToUpperInvariant() + " File", FileTypeIcon.File, FileTypeAction.ViewHex, xmlConvertible: false, xmlNeedsFolder: false, canAnalyze: false);
			FileTypes[value.Extension] = value;
			return value;
		}
	}

	public abstract void InitCreateInfos();

	protected void InitCreateInfo(string ext, string name, Func<string, byte[]> create)
	{
		FileCreateInfo fileCreateInfo = new FileCreateInfo();
		FileTypes.TryGetValue(ext, out fileCreateInfo.FileType);
		fileCreateInfo.TypeName = name;
		fileCreateInfo.Create = create;
		CreateInfos[name] = fileCreateInfo;
	}

	public abstract bool Init();

	public abstract void InitArchives(string[] files);

	public abstract void InitArchivesComplete();

	public string[] InitArchives()
	{
		string[] files = (string.IsNullOrWhiteSpace(Folder) || !Directory.Exists(Folder))
			? System.Array.Empty<string>()
			: Directory.GetFiles(Folder, "*", SearchOption.AllDirectories);
		if (files.Length == 0 && Game != null && Game.RequiresGameFolder)
		{
			Console.Write("FileManager", "Game folder not set or not found for " + Game.Name + ": \"" + Folder + "\". No archives loaded.");
		}
		InitArchives(files);
		InitArchivesComplete();
		return files;
	}

	public abstract void SaveStartupCache();

	public abstract void LoadStartupCache();

	public abstract bool IsArchive(string filename);

	public abstract GameArchive GetArchive(string path, string relpath);

	public abstract GameArchive CreateArchive(string gamefolder, string relpath);

	public abstract GameArchive CreateArchive(GameArchiveDirectory dir, string name);

	public abstract GameArchiveFileInfo CreateFile(GameArchiveDirectory dir, string name, byte[] data, bool overwrite = true);

	public abstract GameArchiveDirectory CreateDirectory(GameArchiveDirectory dir, string name);

	public abstract GameArchiveFileInfo CreateFileEntry(string name, string path, ref byte[] data);

	public abstract void RenameArchive(GameArchive file, string newname);

	public abstract void RenameEntry(GameArchiveEntry entry, string newname);

	public abstract void DeleteEntry(GameArchiveEntry entry);

	public abstract void Defragment(GameArchive file, Action<string, float> progress = null, bool recursive = true);

	public abstract string ConvertToXml(GameArchiveFileInfo file, byte[] data, out string newfilename, out object infoObject, string folder = "");

	public abstract byte[] ConvertFromXml(string xml, string filename, string folder = "");

	public abstract string GetXmlFormatName(string filename, out int trimlength);

	public abstract string ConvertToText(GameArchiveFileInfo file, byte[] data, out string newfilename);

	public abstract byte[] ConvertFromText(string text, string filename);

	public abstract T LoadMetaNode<T>(GameArchiveFileInfo file, byte[] data = null) where T : MetaNode, new();

	public abstract DataBagPack LoadDataBagPack(GameArchiveFileInfo file, byte[] data = null);

	public abstract TexturePack LoadTexturePack(GameArchiveFileInfo file, byte[] data = null);

	public virtual TexturePack LoadTexturePackForViewer(GameArchiveFileInfo file, byte[] data = null)
		=> LoadTexturePack(file, data);

	public abstract PiecePack LoadPiecePack(GameArchiveFileInfo file, byte[] data = null, bool loadDependencies = false);

	public abstract AudioPack LoadAudioPack(GameArchiveFileInfo file, byte[] data = null);

	/// <summary>Localized string tables in <paramref name="file"/>, or null when it holds none.</summary>
	public virtual IReadOnlyList<StringTable> LoadStringTables(GameArchiveFileInfo file, byte[] data = null) => null;

	/// <summary>Every localized string table the game plugin can find in the installed game, or null when it cannot list them.</summary>
	public virtual IReadOnlyList<StringTable> LoadGameStringTables(Action<string, float> progress = null) => null;

	/// <summary>Names learned from the user's own files, or null when the game plugin keeps none.</summary>
	public virtual LearnedNameStore NameStore => null;

	/// <summary>The compiled game script in <paramref name="file"/>, or null when it is not one this plugin reads.
	/// Throws <see cref="System.IO.InvalidDataException"/> with a reason when it is a script that cannot be read.</summary>
	public virtual ScriptDocument LoadScript(GameArchiveFileInfo file, byte[] data = null) => null;

	/// <summary>Where the plugin looks for the user's own script name tables (natives, built-in methods), or null.</summary>
	public virtual string ScriptTablesFolder => null;

	/// <summary>Adds a natives catalog file of the user's (JSON or TSV) to the script name sources; returns how many natives it named.</summary>
	public virtual int AddScriptNativesSource(string path) => 0;

	public virtual bool CanInspectMaterials(GameArchiveFileInfo file) => false;

	public virtual MaterialInspectionRow[] InspectMaterials(GameArchiveFileInfo file) => Array.Empty<MaterialInspectionRow>();

	public virtual object AnalyzeFile(GameArchiveFileInfo file, byte[] data = null)
	{
		return null;
	}

	/// <summary>
	/// Game-specific "Export to Blender": the menu labels of the exports available for <paramref name="file"/>
	/// (empty = none). The index of a label is the <c>option</c> passed to <see cref="ExportForBlender"/>.
	/// </summary>
	public virtual string[] GetBlenderExports(GameArchiveFileInfo file)
	{
		return Array.Empty<string>();
	}

	/// <summary>
	/// Run export <paramref name="option"/> of <see cref="GetBlenderExports"/> into <paramref name="folder"/>.
	/// Returns a short report (files written, counts, warnings).
	/// </summary>
	public virtual string ExportForBlender(GameArchiveFileInfo file, int option, string folder)
	{
		throw new NotSupportedException("Export to Blender is not supported for this game.");
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	protected GameArchiveFileInfo TryGetProjectEntry(GameArchiveFileInfo file)
	{
		if (ProjectSyncRoot == null)
		{
			return file;
		}
		lock (ProjectSyncRoot)
		{
			if (ProjectDict.TryGetValue(file.PathLower, out var value))
			{
				return value;
			}
			return file;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	protected GameArchiveFileInfo TryGetProjectEntry(string path)
	{
		if (ProjectSyncRoot == null)
		{
			return null;
		}
		lock (ProjectSyncRoot)
		{
			ProjectDict.TryGetValue(path, out var value);
			return value;
		}
	}

	public virtual GameArchiveFileInfo CreateProjectFileEntry(string path)
	{
		if (!File.Exists(path))
		{
			return null;
		}
		byte[] data = File.ReadAllBytes(path);
		string fileName = Path.GetFileName(path);
		return CreateFileEntry(fileName, path, ref data);
	}

	public virtual string GetProjectFileGamePath(string fullpath)
	{
		string result = Path.GetFileName(fullpath).ToLowerInvariant();
		_ = EntryDict;
		return result;
	}

	public virtual void UpdateProjectItem(ProjectItem item, ProjectItemAction action)
	{
		if (action == ProjectItemAction.LoadFile)
		{
			if (string.IsNullOrEmpty(item.GamePath))
			{
				item.GamePath = GetProjectFileGamePath(item.FilePath);
			}
			if (item.FileInfo == null)
			{
				item.FileInfo = CreateProjectFileEntry(item.FilePath);
			}
			if (ProjectSyncRoot == null)
			{
				ProjectDict = new Dictionary<string, GameArchiveFileInfo>();
				ProjectSyncRoot = new object();
			}
			lock (ProjectSyncRoot)
			{
				ProjectDict[item.GamePath] = item.FileInfo;
			}
		}
		if (action != ProjectItemAction.UnloadFile || ProjectSyncRoot == null)
		{
			return;
		}
		lock (ProjectSyncRoot)
		{
			ProjectDict.Remove(item.GamePath);
			if (ProjectDict.Count == 0)
			{
				ProjectSyncRoot = null;
				ProjectDict = null;
			}
		}
	}

	public byte[] EnsureFileData(GameArchiveFileInfo file, byte[] data)
	{
		if (file == null)
		{
			return data;
		}
		if (data != null)
		{
			return data;
		}
		file = TryGetProjectEntry(file);
		if (file.Archive != null)
		{
			data = file.Archive.ExtractFile(file);
		}
		else if (File.Exists(file.Path))
		{
			data = File.ReadAllBytes(file.Path);
			CreateFileEntry(file.Name, file.Path, ref data);
		}
		return data;
	}

	public T LoadFilePack<T>(GameArchiveFileInfo file, byte[] data = null) where T : FilePack, new()
	{
		if (file == null)
		{
			return null;
		}
		data = EnsureFileData(file, data);
		if (data == null)
		{
			return null;
		}
		T val = new T();
		val.FileInfo = file;
		val.Load(data);
		return val;
	}

	public string ConvertToXml<T>(GameArchiveFileInfo file, byte[] data, out string newfilename, string elementName, string folder = "") where T : FilePack, new()
	{
		T n = LoadFilePack<T>(file, data);
		newfilename = file.Name + ".xml";
		return XmlMetaNodeWriter.GetXml(elementName, n, folder);
	}

	public byte[] ConvertFromXml<T>(string xml, string folder = "") where T : FilePack, new()
	{
		return XmlMetaNodeReader.GetMetaNode<T>(xml, null, folder).Save();
	}

	public string GetXmlFileFolder(GameArchiveFileInfo file, string folder)
	{
		if (!string.IsNullOrEmpty(folder))
		{
			return Path.Combine(folder, Path.GetFileNameWithoutExtension(file?.Name ?? ""));
		}
		return "";
	}

	public GameArchiveEntry GetEntry(string path)
	{
		string text = path.ToLowerInvariant();
		GameArchiveFileInfo gameArchiveFileInfo = TryGetProjectEntry(text);
		if (gameArchiveFileInfo != null)
		{
			return gameArchiveFileInfo;
		}
		if (EntryDict != null && EntryDict.TryGetValue(text, out var value))
		{
			return value;
		}
		text = text.Replace("/", "\\");
		gameArchiveFileInfo = TryGetProjectEntry(text);
		if (gameArchiveFileInfo != null)
		{
			return gameArchiveFileInfo;
		}
		if (EntryDict != null && EntryDict.TryGetValue(text, out var value2))
		{
			return value2;
		}
		return null;
	}

	public byte[] GetFileData(string path)
	{
		GameArchiveFileInfo file = GetEntry(path) as GameArchiveFileInfo;
		return EnsureFileData(file, null);
	}

	public string GetFileUTF8Text(string path)
	{
		return TextUtil.GetUTF8Text(GetFileData(path));
	}

	public XmlDocument GetFileXml(string path)
	{
		XmlDocument xmlDocument = new XmlDocument();
		string fileUTF8Text = GetFileUTF8Text(path);
		if (!string.IsNullOrEmpty(fileUTF8Text))
		{
			xmlDocument.LoadXml(fileUTF8Text);
		}
		return xmlDocument;
	}

	public DataBag2 GetFileDataBag(string path)
	{
		if (GetEntry(path) is GameArchiveFileInfo file)
		{
			return LoadDataBagPack(file)?.Bag;
		}
		return null;
	}

	public virtual GameArchiveFileInfo[] GetDependencyList(PiecePack piecePack)
	{
		return null;
	}

	public virtual string GetFileEditWarning(GameArchiveFileInfo file)
	{
		return null;
	}

	protected bool TestFilePack<T>(bool enabled, string extension, GameArchiveFileInfo file, Action<T> successaction, bool savetest, bool xmltest, string xmlname = "") where T : FilePack, new()
	{
		if (!enabled)
		{
			return false;
		}
		if (file == null)
		{
			return false;
		}
		if (!file.NameLower.EndsWith(extension))
		{
			return false;
		}
		Console.Write("TestFilePack", file.Path);
		T val = LoadFilePack<T>(file);
		if (val == null)
		{
			throw new Exception("Unable to load file.");
		}
		if (savetest)
		{
			if (xmltest)
			{
				string text = (string.IsNullOrEmpty(xmlname) ? "XmlTest" : xmlname);
				string text2 = ConvertToXml<T>(file, null, out var _, text);
				if (string.IsNullOrEmpty(text2))
				{
					return false;
				}
				byte[] data = ConvertFromXml<T>(text2);
				if (data == null)
				{
					return false;
				}
				T val2 = new T();
				val2.FileInfo = CreateFileEntry(file.Name, file.Path, ref data);
				val2.Load(data);
				string xml = XmlMetaNodeWriter.GetXml(text, val2);
				if (string.IsNullOrEmpty(xml))
				{
					return false;
				}
				if (text2 != xml)
				{
					return false;
				}
			}
			else
			{
				byte[] data2 = val.Save();
				if (data2 == null)
				{
					return false;
				}
				T val3 = new T();
				val3.FileInfo = CreateFileEntry(file.Name, file.Path, ref data2);
				val3.Load(data2);
			}
		}
		else if (xmltest)
		{
			string elementName = (string.IsNullOrEmpty(xmlname) ? "XmlTest" : xmlname);
			if (string.IsNullOrEmpty(ConvertToXml<T>(file, null, out var _, elementName)))
			{
				return false;
			}
		}
		successaction?.Invoke(val);
		return true;
	}
}
