using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public struct TextureGenOutputDef : MetaNode
{
	public string Name;

	public TextureGenOutputType Type;

	public void Read(MetaNodeReader reader)
	{
		Name = reader.ReadString("Name");
		Type = reader.ReadEnum("Type", TextureGenOutputType.RGBA8);
	}

	public void Write(MetaNodeWriter writer)
	{
		writer.WriteString("Name", Name);
		writer.WriteEnum("Type", in Type);
	}
}
