namespace Vanta.Core.Formats.Nif;

public class OblivionColFilter : INifReadable
{
	public OblivionLayer layer;

	public byte colFilter;

	public ushort unknownShort;

	public void Read(NifReader r)
	{
		layer = (OblivionLayer)r.ReadByte();
		colFilter = r.ReadByte();
		unknownShort = r.ReadUInt16();
	}
}
