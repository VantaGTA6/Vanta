namespace Vanta.Core.Formats.Nif;

public class DistantObjectInstancedModel : INifReadable
{
	public uint unknown1;

	public string extension;

	public uint unknown2;

	public int numGeometries;

	public uint unknown3;

	public DistantObjectInstancedGeometry[] geometries;

	public void Read(NifReader r)
	{
		unknown1 = r.ReadUInt32();
		extension = r.ReadStringSizeOf(4);
		unknown2 = r.ReadUInt32();
		numGeometries = r.ReadInt32();
		unknown3 = r.ReadUInt32();
		geometries = new DistantObjectInstancedGeometry[numGeometries];
		for (int i = 0; i < numGeometries; i++)
		{
			geometries[i] = r.ReadNif<DistantObjectInstancedGeometry>();
		}
	}
}
