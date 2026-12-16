using System;

namespace Vanta.Core.Engine;

public class ContentFileTypeInfo
{
	public string Name;

	public string Extension;

	public ContentType Type;

	public Func<FilePack> Create;
}
