using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class hkPackedNiTriStripsData : bhkShapeCollection
{
	public uint numTriangles;

	public hkTriangle[] triangles;

	public uint numVertices;

	public byte unknownByte1;

	public Vector3[] vertices;

	public ushort numSubShapes;

	public OblivionSubShape[] subShapes;

	public override void Read(NifReader r)
	{
		base.Read(r);
		numTriangles = r.ReadUInt32();
		triangles = r.ReadNifArray<hkTriangle>(numTriangles);
		numVertices = r.ReadUInt32();
		if (r.Version >= NiFileVersion.V20_2_0_7)
		{
			unknownByte1 = r.ReadByte();
		}
		vertices = r.ReadVector3s(numVertices);
		if (r.Version >= NiFileVersion.V20_2_0_7)
		{
			numSubShapes = r.ReadUInt16();
			subShapes = r.ReadNifArray<OblivionSubShape>(numSubShapes);
		}
	}
}
