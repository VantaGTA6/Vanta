namespace Vanta.Core.Formats.Nif;

public class OblivionSubShape : INifReadable
{
	public OblivionLayer layer;

	public byte colFilter;

	public ushort unknownShort;

	public uint numVertices;

	public HavokMaterial material;

	public void Read(NifReader r)
	{
		layer = (OblivionLayer)r.ReadByte();
		colFilter = r.ReadByte();
		unknownShort = r.ReadUInt16();
		numVertices = r.ReadUInt32();
		material = (HavokMaterial)r.ReadUInt32();
	}
}
