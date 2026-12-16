namespace Vanta.Core.Formats.Nif;

public class BSPackedGeomDataLOD : INifReadable
{
	public uint triangleCount;

	public uint triangleOffset;

	public void Read(NifReader r)
	{
		triangleCount = r.ReadUInt32();
		triangleOffset = r.ReadUInt32();
	}
}
