using System.Collections.Generic;
using System.ComponentModel;

namespace Vanta.Core.Engine;

[TypeConverter(typeof(ExpandableObjectConverter))]
public interface GameArchiveDirectory : GameArchiveEntry
{
	List<GameArchiveDirectory> Directories { get; set; }

	List<GameArchiveFileInfo> Files { get; set; }
}
