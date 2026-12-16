namespace Vanta.Core.Formats.Nif;

public class NiTriBasedGeomData : NiGeometryData
{
	public ushort numTriangles;

	public override void Read(NifReader r)
	{
		base.Read(r);
		numTriangles = r.ReadUInt16();
	}
}
