using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public class TextureGenFile : TexturePack
{
	public TextureGen TexGen;

	public Texture[] TexArray;

	public TextureGenFile()
	{
	}

	public TextureGenFile(string xml)
	{
		XmlMetaNodeReader.Read(xml, this);
	}

	public override void Load(byte[] data)
	{
		XmlMetaNodeReader.Read(data, this);
	}

	public override byte[] Save()
	{
		return XmlMetaNodeWriter.GetBytes("Vanta_TextureGen", this);
	}

	public override void Read(MetaNodeReader reader)
	{
		TexGen = new TextureGen(reader);
		TexArray = TexGen.Generate();
		BuildDict(TexArray);
	}

	public override void Write(MetaNodeWriter writer)
	{
		TexGen?.Write(writer);
	}
}
