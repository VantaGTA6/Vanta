using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public struct MaterialTextureCoord : MetaNode
{
	public string Name;

	public int Index;

	public float ScaleFactor;

	public bool Optional;

	public void Read(MetaNodeReader reader)
	{
		Name = reader.ReadString("@Name");
		Index = reader.ReadInt32("@Index");
		ScaleFactor = reader.ReadSingle("@ScaleFactor");
		Optional = reader.ReadBool("@Optional");
	}

	public void Write(MetaNodeWriter writer)
	{
		writer.WriteString("@Name", Name);
		writer.WriteInt32("@Index", Index);
		writer.WriteSingle("@ScaleFactor", ScaleFactor);
		writer.WriteBool("@Optional", Optional);
	}

	public override string ToString()
	{
		return $"{Name} : {Index}";
	}
}
