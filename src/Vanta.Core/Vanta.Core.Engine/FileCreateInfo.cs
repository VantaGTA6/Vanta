using System;

namespace Vanta.Core.Engine;

public class FileCreateInfo
{
	public string TypeName;

	public FileTypeInfo FileType;

	public Func<string, byte[]> Create;

	public override string ToString()
	{
		if (FileType == null)
		{
			return TypeName;
		}
		return FileType.Name + " (*" + FileType.Extension + ")";
	}
}
