namespace Vanta.Core.Formats.Nif;

public class ShaderTexDesc : INifReadable
{
	public bool isUsed;

	public TexDesc textureData;

	public uint mapIndex;

	public void Read(NifReader r)
	{
		isUsed = r.ReadBoolNi();
		if (isUsed)
		{
			textureData = r.ReadNif<TexDesc>();
			mapIndex = r.ReadUInt32();
		}
	}
}
