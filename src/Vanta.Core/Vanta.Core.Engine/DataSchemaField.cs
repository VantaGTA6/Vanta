using System.ComponentModel;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

[TypeConverter(typeof(ExpandableObjectConverter))]
public class DataSchemaField
{
	public int Offset;

	public JenkHash Name;

	public JenkHash TypeName;

	public DataBagValueType DataType;

	public DataBagValueType ArrayType;

	public uint ArraySize;

	public bool IsAttribute;

	public bool IsLink;

	public bool CompareTo(DataSchemaField f)
	{
		if (Offset != f.Offset)
		{
			return false;
		}
		if ((uint)Name != (uint)f.Name)
		{
			return false;
		}
		if ((uint)TypeName != (uint)f.TypeName)
		{
			return false;
		}
		if (DataType != f.DataType)
		{
			return false;
		}
		if (ArrayType != f.ArrayType)
		{
			return false;
		}
		if (ArraySize != f.ArraySize)
		{
			return false;
		}
		if (IsAttribute != f.IsAttribute)
		{
			return false;
		}
		if (IsLink != f.IsLink)
		{
			return false;
		}
		return true;
	}

	public override string ToString()
	{
		string value = (((uint)TypeName != 0) ? $" {TypeName}" : "");
		string value2 = ((ArrayType != DataBagValueType.None) ? $" {ArrayType}" : "");
		return $"{Offset}: {DataType}{value2}{value} {Name}";
	}
}
