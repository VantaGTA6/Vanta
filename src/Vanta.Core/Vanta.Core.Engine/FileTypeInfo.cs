using System.Collections.Generic;

namespace Vanta.Core.Engine;

public class FileTypeInfo
{
	public bool CanAnalyze;

	public string Extension { get; set; }

	public string Name { get; set; }

	public FileTypeIcon Icon { get; set; }

	public FileTypeAction DefaultAction { get; set; }

	public List<FileTypeInfo> SubTypes { get; set; }

	public bool XmlConvertible { get; set; }

	public bool XmlExportNeedsFolder { get; set; }

	public FileTypeInfo(string extension, string name, FileTypeIcon icon, FileTypeAction defaultAction, bool xmlConvertible, bool xmlNeedsFolder, bool canAnalyze)
	{
		Extension = extension;
		Name = name;
		Icon = icon;
		DefaultAction = defaultAction;
		XmlConvertible = xmlConvertible;
		XmlExportNeedsFolder = xmlNeedsFolder;
		CanAnalyze = canAnalyze;
	}

	public void AddSubType(FileTypeInfo t)
	{
		if (SubTypes == null)
		{
			SubTypes = new List<FileTypeInfo>();
		}
		SubTypes.Add(t);
	}
}
