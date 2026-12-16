using System.ComponentModel;

namespace Vanta.Core.Engine;

[TypeConverter(typeof(ExpandableObjectConverter))]
public struct DataBag2ValueRef
{
	public DataSchemaField Field { get; set; }

	public object Value { get; set; }

	public DataBag2ValueRef(DataSchemaField field, object value)
	{
		Field = field;
		Value = value;
	}

	public override string ToString()
	{
		return $"{Field.Name} : {Value ?? "[null]"}";
	}
}
