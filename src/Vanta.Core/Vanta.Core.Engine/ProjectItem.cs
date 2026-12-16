using System;
using System.ComponentModel;

namespace Vanta.Core.Engine;

[TypeConverter(typeof(ExpandableObjectConverter))]
public class ProjectItem
{
	public GameArchiveFileInfo FileInfo;

	public GameArchiveFileInfo OrigFile;

	public FilePack FilePack;

	public bool ChangesPending;

	public byte[] FileData;

	public DateTime SuppressFileSystemWatchersUntil;

	public string Name { get; internal set; }

	public string FilePath { get; internal set; }

	public string GamePath { get; internal set; }

	public string Message { get; internal set; }

	public BaseObject EditorObject => FilePack?.EditorObject;

	public void PrePack(string filePath)
	{
	}

	public void PreSave(string filePath)
	{
		SuppressFileSystemWatchersUntil = DateTime.Now + new TimeSpan(0, 0, 0, 0, 1000);
	}

	public void PostSave(string filePath)
	{
		FilePath = filePath;
		ChangesPending = false;
	}

	public void SaveError(string message)
	{
		Message = message;
	}

	public override string ToString()
	{
		return Name;
	}
}
