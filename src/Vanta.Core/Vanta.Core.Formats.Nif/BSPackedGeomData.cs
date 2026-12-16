namespace Vanta.Core.Formats.Nif;

public class BSPackedGeomData : INifReadable
{
	public uint numVerts;

	public uint lodLevels;

	public BSPackedGeomDataLOD[] lod;

	public uint numCombined;

	public BSPackedGeomDataCombined[] combined;

	public uint unkInt1;

	public uint unkInt2;

	public void Read(NifReader r)
	{
		numVerts = r.ReadUInt32();
		lodLevels = r.ReadUInt32();
		lod = r.ReadNifArray<BSPackedGeomDataLOD>(lodLevels);
		numCombined = r.ReadUInt32();
		combined = r.ReadNifArray<BSPackedGeomDataCombined>(numCombined);
		unkInt1 = r.ReadUInt32();
		unkInt2 = r.ReadUInt32();
	}
}
