using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public class DataBagBaseField : BaseField
{
	public DataBag2 Bag;

	public JenkHash Hash;

	public DataBagValueType DataType;

	public DataBagBaseField(DataBag2 bag, JenkHash hash, DataBagValueType datatype, string name)
	{
		Bag = bag;
		Hash = hash;
		DataType = datatype;
		Name = name;
		Type = DataBagValueTypes.GetBaseFieldType(datatype);
		DecimalPlaces = DataBagValueTypes.GetBaseFieldDecimalPlaces(datatype);
		DataBagValueTypes.GetBaseFieldMinMax(datatype, out MinValue, out MaxValue);
	}

	public virtual void GetValue(out BaseValue value)
	{
		value = Bag.GetValue(Hash, DataType);
	}

	public virtual void SetValue(in BaseValue value)
	{
		Bag.SetValue(Hash, DataType, in value);
	}
}
