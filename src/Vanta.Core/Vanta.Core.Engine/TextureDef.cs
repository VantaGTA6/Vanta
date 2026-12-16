using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public struct TextureDef : MetaNode
{
	public string Name;

	public TextureCreateFunc CreateFunc;

	public void Read(MetaNodeReader reader)
	{
		Name = reader.ReadString("@Name");
		CreateFunc = reader.ReadNode<TextureCreateFunc>("CreateFunc");
	}

	public void Write(MetaNodeWriter writer)
	{
		writer.WriteString("@Name", Name);
		writer.WriteNode("CreateFunc", CreateFunc);
	}

	public override string ToString()
	{
		return Name ?? base.ToString();
	}
}
