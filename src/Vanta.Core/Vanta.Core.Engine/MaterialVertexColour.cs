using Vanta.Core.Numerics;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public struct MaterialVertexColour : MetaNode
{
	public string Name;

	public int Index;

	public Colour DefaultValue;

	public bool Optional;

	public void Read(MetaNodeReader reader)
	{
		Name = reader.ReadString("@Name");
		Index = reader.ReadInt32("@Index");
		DefaultValue = Colour.FromAbgr(reader.ReadUInt32("@DefaultValue", uint.MaxValue));
		Optional = reader.ReadBool("@Optional");
	}

	public void Write(MetaNodeWriter writer)
	{
		writer.WriteString("@Name", Name);
		writer.WriteInt32("@Index", Index);
		writer.WriteString("@DefaultValue", "0x" + DefaultValue.ToHexString());
		writer.WriteBool("@Optional", Optional);
	}

	public override string ToString()
	{
		return $"{Name} : {Index} : {DefaultValue}";
	}
}
