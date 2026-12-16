using System.ComponentModel;
using System.Text;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

[TypeConverter(typeof(ExpandableObjectConverter))]
public class DataSchemaEnum
{
	public JenkHash Name;

	public DataSchemaEnumValue[] Values;

	public bool CompareTo(DataSchemaEnum b)
	{
		if ((uint)Name != (uint)b.Name)
		{
			return false;
		}
		if (Values != null && b.Values != null)
		{
			if (Values.Length != b.Values.Length)
			{
				return false;
			}
			for (int i = 0; i < Values.Length; i++)
			{
				DataSchemaEnumValue dataSchemaEnumValue = Values[i];
				DataSchemaEnumValue dataSchemaEnumValue2 = b.Values[i];
				if ((uint)dataSchemaEnumValue.Name != (uint)dataSchemaEnumValue2.Name)
				{
					return false;
				}
				if (dataSchemaEnumValue.Value != dataSchemaEnumValue2.Value)
				{
					return false;
				}
			}
		}
		else if (Values == null != (b.Values == null))
		{
			return false;
		}
		return true;
	}

	public string GetCodeString()
	{
		StringBuilder stringBuilder = new StringBuilder();
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder3 = stringBuilder2;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(12, 1, stringBuilder2);
		handler.AppendLiteral("public enum ");
		handler.AppendFormatted(Name);
		stringBuilder3.AppendLine(ref handler);
		stringBuilder.AppendLine("{");
		if (Values != null)
		{
			DataSchemaEnumValue[] values = Values;
			foreach (DataSchemaEnumValue dataSchemaEnumValue in values)
			{
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder4 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(8, 2, stringBuilder2);
				handler.AppendLiteral("    ");
				handler.AppendFormatted(dataSchemaEnumValue.Name);
				handler.AppendLiteral(" = ");
				handler.AppendFormatted(dataSchemaEnumValue.Value);
				handler.AppendLiteral(",");
				stringBuilder4.AppendLine(ref handler);
			}
		}
		stringBuilder.AppendLine("}");
		return stringBuilder.ToString();
	}

	public override string ToString()
	{
		return $"{Name} ({Values?.Length ?? 0} values)";
	}
}
