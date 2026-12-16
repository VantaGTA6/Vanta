using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public struct BaseFieldDef : MetaNode
{
	public BaseField Field;

	public BaseValue Value;

	public void Read(MetaNodeReader reader)
	{
		Field = new BaseField();
		Field.Read(reader);
		Value.Read(reader);
	}

	public void Write(MetaNodeWriter writer)
	{
		if (Field != null)
		{
			Field.Write(writer);
			Value.Write(writer, writeType: false);
		}
	}

	public override string ToString()
	{
		return $"{Field?.Name} : {Value}";
	}
}
