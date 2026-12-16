using System;
using System.ComponentModel;

namespace Vanta.Core.Utilities;

[TypeConverter(typeof(ExpandableObjectConverter))]
public class BlockAnalyzerItem
{
	public ulong Position { get; set; }

	public ulong Length { get; set; }

	public ulong Offset { get; set; }

	public bool Overlapping { get; set; }

	public BlockBase Block { get; set; }

	public Array Array { get; set; }

	public string String { get; set; }

	public byte[] Data { get; set; }

	public override string ToString()
	{
		string value = "########## ??? ##########";
		string value2 = "";
		if (Block != null)
		{
			value = Block.GetType().Name;
		}
		else if (Array != null)
		{
			value = Array.GetType().Name + " (" + Array.Length + ")";
		}
		else if (String != null)
		{
			value = "";
			value2 = "\"" + String + "\"";
		}
		string value3 = ((1 != 0) ? Offset.ToString("X").PadLeft(4, '0') : Offset.ToString());
		string value4 = ((1 != 0) ? Length.ToString("X") : Length.ToString());
		string value5 = (Overlapping ? "   (overlapping)" : "");
		return $"{value3} - {value4} - {value}{value2}{value5}";
	}
}
