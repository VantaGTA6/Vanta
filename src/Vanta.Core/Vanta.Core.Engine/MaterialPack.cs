using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public class MaterialPack : FilePack
{
	public Material Material;

	public override void Load(byte[] data)
	{
		XmlMetaNodeReader.Read(data, this);
	}

	public override byte[] Save()
	{
		return XmlMetaNodeWriter.GetBytes("Vanta_Material", this);
	}

	public override void Read(MetaNodeReader reader)
	{
		Material = new Material();
		Material.Read(reader);
	}

	public override void Write(MetaNodeWriter writer)
	{
		Material?.Write(writer);
	}
}
