using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public class BaseField : MetaNode
{
	public BaseFieldType Type;

	public string Name;

	public string[] Options;

	public bool MultiChoice;

	public decimal MinValue;

	public decimal MaxValue;

	public string UnitsText;

	public int DecimalPlaces;

	public BaseField()
	{
	}

	public BaseField(string name, BaseFieldType type)
	{
		Type = type;
		Name = name;
	}

	public BaseField(string name, string[] options = null, bool multiChoice = false)
	{
		Type = BaseFieldType.String;
		Name = name;
		Options = options;
		MultiChoice = multiChoice;
	}

	public BaseField(string name, long minVal, long maxVal)
	{
		Type = BaseFieldType.Integer;
		Name = name;
		MinValue = minVal;
		MaxValue = maxVal;
	}

	public BaseField(string name, float minVal, float maxVal, int decimalPlaces = 5)
	{
		Type = BaseFieldType.Float;
		Name = name;
		MinValue = (decimal)minVal;
		MaxValue = (decimal)maxVal;
		DecimalPlaces = decimalPlaces;
	}

	public virtual void Read(MetaNodeReader reader)
	{
		Name = reader.ReadString("@Name");
		Type = reader.ReadEnum("@Type", BaseFieldType.None);
		MultiChoice = reader.ReadBool("@MultiChoice");
		MinValue = (decimal)reader.ReadDouble("@MinValue");
		MaxValue = (decimal)reader.ReadDouble("@MaxValue");
		UnitsText = reader.ReadString("@UnitsText");
		DecimalPlaces = reader.ReadInt32("@DecimalPlaces", 5);
		Options = reader.ReadStringArray("Options");
	}

	public virtual void Write(MetaNodeWriter writer)
	{
		writer.WriteString("@Name", Name);
		writer.WriteEnum("@Type", in Type);
		writer.WriteBool("@MultiChoice", MultiChoice);
		writer.WriteDouble("@MinValue", (double)MinValue);
		writer.WriteDouble("@MaxValue", (double)MaxValue);
		writer.WriteString("@UnitsText", UnitsText);
		writer.WriteInt32("@DecimalPlaces", DecimalPlaces);
		writer.WriteStringArray("Options", Options);
	}

	public override string ToString()
	{
		return $"{Type} : {Name}";
	}
}
