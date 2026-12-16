using System.ComponentModel;

namespace Vanta.Core.Utilities;

[TypeConverter(typeof(ExpandableObjectConverter))]
public interface BlockBase
{
	ulong FilePosition { get; set; }

	ulong BlockLength { get; }
}
