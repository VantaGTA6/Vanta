namespace Vanta.Core.Formats.Nif;

public class BSPackedCombinedSharedGeomDataExtra : NiExtraData
{
	public BSVertexDesc vertexDesc;

	public uint numVertices;

	public uint numTriangles;

	public uint unkFlags1;

	public uint unkFlags2;

	public uint numData;

	public BSPackedGeomObject[] objects;

	public BSPackedGeomData[] data;

	public override void Read(NifReader r)
	{
		base.Read(r);
		vertexDesc = r.ReadUInt64();
		numVertices = r.ReadUInt32();
		numTriangles = r.ReadUInt32();
		unkFlags1 = r.ReadUInt32();
		unkFlags2 = r.ReadUInt32();
		numData = r.ReadUInt32();
		objects = r.ReadNifArray<BSPackedGeomObject>(numData);
		data = r.ReadNifArray<BSPackedGeomData>(numData);
	}
}
