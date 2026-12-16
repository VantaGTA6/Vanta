namespace Vanta.Core.Formats.Nif;

public class NiTriShapeData : NiTriBasedGeomData
{
	public uint numTrianglePoints;

	public bool hasTriangles;

	public ushort[] triangles;

	public ushort numMatchGroups;

	public MatchGroup[] matchGroups;

	public override void Read(NifReader r)
	{
		base.Read(r);
		numTrianglePoints = r.ReadUInt32();
		if (r.Version >= NiFileVersion.V10_1_0_0)
		{
			hasTriangles = r.ReadBoolNi();
		}
		if (r.Version <= NiFileVersion.V10_0_1_2)
		{
			triangles = r.ReadUshorts((uint)(numTriangles * 3));
			hasTriangles = triangles.Length != 0;
		}
		if (r.Version >= NiFileVersion.V10_0_1_3 && hasTriangles)
		{
			triangles = r.ReadUshorts((uint)(numTriangles * 3));
		}
		if (r.Version >= NiFileVersion.V3_1)
		{
			numMatchGroups = r.ReadUInt16();
			matchGroups = r.ReadNifArray<MatchGroup>(numMatchGroups);
		}
	}
}
