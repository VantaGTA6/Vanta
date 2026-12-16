using System;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public class DataBagBaseFieldEnum<T> : DataBagBaseField where T : struct, Enum
{
	public DataBagBaseFieldEnum(DataBag2 bag, JenkHash hash, DataBagValueType datatype, string name, bool isflags = false)
		: base(bag, hash, datatype, name)
	{
		Options = Enum.GetNames<T>();
		MultiChoice = isflags;
		Type = BaseFieldType.String;
	}

	public override void GetValue(out BaseValue value)
	{
		value = Bag.GetValueEnum<T>(Hash, DataType);
	}

	public override void SetValue(in BaseValue value)
	{
		Bag.SetValueEnum<T>(Hash, DataType, in value);
	}
}
