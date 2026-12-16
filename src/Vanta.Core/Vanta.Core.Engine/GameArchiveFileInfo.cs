using System.ComponentModel;

namespace Vanta.Core.Engine;

[TypeConverter(typeof(ExpandableObjectConverter))]
public interface GameArchiveFileInfo : GameArchiveEntry
{
	bool IsArchive { get; }
}
