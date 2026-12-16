using System.Collections.Generic;
using System.ComponentModel;
using System.Text;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

[TypeConverter(typeof(ExpandableObjectConverter))]
public class DataSchemaClass
{
	public DataSchema Schema;

	public uint DataSize;

	public JenkHash Name;

	public DataSchemaField[] Fields;

	public Dictionary<uint, DataSchemaField> FieldsLookup;

	public void BuildFieldsLookup(DataSchema schema)
	{
		Schema = schema;
		if (Fields == null)
		{
			FieldsLookup = null;
			return;
		}
		Dictionary<uint, DataSchemaField> dictionary = new Dictionary<uint, DataSchemaField>();
		DataSchemaField[] fields = Fields;
		foreach (DataSchemaField dataSchemaField in fields)
		{
			dictionary[dataSchemaField.Name] = dataSchemaField;
		}
		FieldsLookup = dictionary;
	}

	public DataSchemaField GetField(JenkHash name)
	{
		if (FieldsLookup.TryGetValue(name, out var value))
		{
			return value;
		}
		return null;
	}

	public string GenerateCode()
	{
		StringBuilder stringBuilder = new StringBuilder();
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder3 = stringBuilder2;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(13, 1, stringBuilder2);
		handler.AppendLiteral("public class ");
		handler.AppendFormatted(Name);
		stringBuilder3.AppendLine(ref handler);
		stringBuilder.AppendLine("{");
		stringBuilder.AppendLine("    public DataBag2 _Data;");
		DataSchemaField[] fields = Fields;
		foreach (DataSchemaField dataSchemaField in fields)
		{
			string cSharpType = DataBagValueTypes.GetCSharpType(dataSchemaField.DataType, dataSchemaField.ArrayType);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder4 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(13, 2, stringBuilder2);
			handler.AppendLiteral("    public ");
			handler.AppendFormatted(cSharpType);
			handler.AppendLiteral(" ");
			handler.AppendFormatted(dataSchemaField.Name);
			handler.AppendLiteral(";");
			stringBuilder4.AppendLine(ref handler);
		}
		stringBuilder.AppendLine();
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder5 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(26, 1, stringBuilder2);
		handler.AppendLiteral("    public ");
		handler.AppendFormatted(Name);
		handler.AppendLiteral("(DataBag2 data)");
		stringBuilder5.AppendLine(ref handler);
		stringBuilder.AppendLine("    {");
		fields = Fields;
		foreach (DataSchemaField dataSchemaField2 in fields)
		{
			string value = dataSchemaField2.DataType.ToString();
			string value2 = "";
			switch (dataSchemaField2.DataType)
			{
			case DataBagValueType.None:
				value = "";
				break;
			case DataBagValueType.Object:
			case DataBagValueType.Struct:
				value = "";
				value2 = " as DataBag2";
				break;
			case DataBagValueType.Array:
				value = "";
				value2 = "as " + DataBagValueTypes.GetCSharpType(dataSchemaField2.DataType, dataSchemaField2.ArrayType);
				break;
			case DataBagValueType.Lookup:
				value = "";
				value2 = " as DataBag2[]";
				break;
			}
			string value3 = $" //\"{dataSchemaField2.Name}\"";
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder6 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(24, 5, stringBuilder2);
			handler.AppendLiteral("        ");
			handler.AppendFormatted(dataSchemaField2.Name);
			handler.AppendLiteral(" = data.Get");
			handler.AppendFormatted(value);
			handler.AppendLiteral("(0x");
			handler.AppendFormatted(dataSchemaField2.Name.Hex);
			handler.AppendLiteral(")");
			handler.AppendFormatted(value2);
			handler.AppendLiteral(";");
			handler.AppendFormatted(value3);
			stringBuilder6.AppendLine(ref handler);
		}
		stringBuilder.AppendLine("    }");
		stringBuilder.AppendLine("}");
		return stringBuilder.ToString();
	}

	public bool CompareTo(DataSchemaClass b)
	{
		if ((uint)Name != (uint)b.Name)
		{
			return false;
		}
		if (DataSize != b.DataSize)
		{
			return false;
		}
		if (Fields != null && b.Fields != null)
		{
			if (Fields.Length != b.Fields.Length)
			{
				return false;
			}
			for (int i = 0; i < Fields.Length; i++)
			{
				DataSchemaField obj = Fields[i];
				DataSchemaField f = b.Fields[i];
				if (!obj.CompareTo(f))
				{
					return false;
				}
			}
		}
		else if (Fields == null != (b.Fields == null))
		{
			return false;
		}
		return true;
	}

	public override string ToString()
	{
		return $"{Name} ({Fields?.Length ?? 0} fields, size: {DataSize})";
	}
}
