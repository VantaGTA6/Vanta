using System;
using System.ComponentModel;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

[TypeConverter(typeof(ExpandableObjectConverter))]
public abstract class FilePack : MetaNode
{
	public string FilePath { get; set; }

	public GameArchiveFileInfo FileInfo { get; set; }

	public BaseObject EditorObject { get; set; }

	public Exception LoadException { get; set; }

	public Exception SaveException { get; set; }

	public FilePack()
	{
	}

	public FilePack(GameArchiveFileInfo info, string path = null)
	{
		FileInfo = info;
		FilePath = path;
	}

	public abstract void Load(byte[] data);

	public abstract byte[] Save();

	public abstract void Read(MetaNodeReader reader);

	public abstract void Write(MetaNodeWriter writer);

	public override string ToString()
	{
		return FileInfo?.Path ?? FilePath ?? "(unnamed)";
	}
}
