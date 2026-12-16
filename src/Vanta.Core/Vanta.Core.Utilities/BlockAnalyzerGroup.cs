using System.ComponentModel;

namespace Vanta.Core.Utilities;

[TypeConverter(typeof(ExpandableObjectConverter))]
public class BlockAnalyzerGroup
{
	public object Type { get; set; }

	public BlockAnalyzerItem[] Items { get; set; }

	public BlockAnalyzerGroup(object type, BlockAnalyzerItem[] items)
	{
		Type = type;
		Items = items;
	}

	public override string ToString()
	{
		return $"{Type} : {Items?.Length ?? 0} items";
	}
}
