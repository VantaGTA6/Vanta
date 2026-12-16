namespace Vanta.Core.Formats.Nif;

public class DistantObjectInstancedGeometry : INifReadable
{
	public uint unknown1;

	public ushort unknown2;

	public ushort unknown3;

	public int numPolygons;

	public DistantObjectInstancedPolygon[] polygons;

	public void Read(NifReader r)
	{
		unknown1 = r.ReadUInt32();
		unknown2 = r.ReadUInt16();
		unknown3 = r.ReadUInt16();
		numPolygons = r.ReadInt32();
		polygons = r.ReadStructs<DistantObjectInstancedPolygon>(numPolygons);
	}
}
