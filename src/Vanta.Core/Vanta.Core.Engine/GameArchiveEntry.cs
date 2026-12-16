using System.ComponentModel;

namespace Vanta.Core.Engine;

[TypeConverter(typeof(ExpandableObjectConverter))]
public interface GameArchiveEntry
{
	GameArchive Archive { get; set; }

	GameArchiveDirectory Parent { get; set; }

	string Name { get; set; }

	string Path { get; set; }

	string NameLower { get; }

	string PathLower { get; }

	string Attributes { get; }

	long Size { get; set; }
}
