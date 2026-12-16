namespace Vanta.Core.Formats.Nif;

public class SkinPartition : INifReadable
{
	public ushort numVertices;

	public ushort numTriangles;

	public ushort numBones;

	public ushort numStrips;

	public ushort numWeightsPerVertex;

	public ushort[] bones;

	public bool hasVertexMap;

	public ushort[] vertexMap;

	public bool hasVertexWeights;

	public float[] vertexWeights;

	public ushort[] stripLengths;

	public bool hasFaces;

	public ushort[][] strips;

	public ushort[] triangles;

	public bool hasBoneIndices;

	public byte[] boneIndices;

	public ushort unknownShort;

	public ushort unknown83C3;

	public ushort unknown00001;

	public ushort numVertices2;

	public ushort unknown00002;

	public ushort unknown00003;

	public ushort unknown00004;

	public SkinPartitionUnknownItem1[] unknownArr1;

	public byte lodLevel;

	public bool globalVB;

	public BSVertexDesc vertexDesc;

	public ushort[] trianglesCopy;

	public void Read(NifReader r)
	{
		numVertices = r.ReadUInt16();
		numTriangles = r.ReadUInt16();
		numBones = r.ReadUInt16();
		numStrips = r.ReadUInt16();
		numWeightsPerVertex = r.ReadUInt16();
		bones = r.ReadUshorts(numBones);
		if (r.Version >= NiFileVersion.V10_1_0_0)
		{
			hasVertexMap = r.ReadBoolNi();
		}
		if (r.Version <= NiFileVersion.V10_0_1_2)
		{
			vertexMap = r.ReadUshorts(numVertices);
		}
		if (r.Version >= NiFileVersion.V10_1_0_0)
		{
			if (hasVertexMap)
			{
				vertexMap = r.ReadUshorts(numVertices);
			}
			hasVertexWeights = r.ReadBoolNi();
		}
		if (r.Version <= NiFileVersion.V10_0_1_2)
		{
			vertexWeights = r.ReadFloats((uint)(numVertices * numWeightsPerVertex));
		}
		if (r.Version >= NiFileVersion.V10_1_0_0 && hasVertexWeights)
		{
			vertexWeights = r.ReadFloats((uint)(numVertices * numWeightsPerVertex));
		}
		stripLengths = r.ReadUshorts(numStrips);
		if (r.Version >= NiFileVersion.V10_1_0_0)
		{
			hasFaces = r.ReadBoolNi();
		}
		if (r.Version <= NiFileVersion.V10_0_1_2 && numStrips != 0)
		{
			strips = new ushort[numStrips][];
			for (uint num = 0u; num < numStrips; num++)
			{
				strips[num] = r.ReadUshorts(stripLengths[num]);
			}
		}
		if (r.Version >= NiFileVersion.V10_1_0_0 && hasFaces && numStrips != 0)
		{
			strips = new ushort[numStrips][];
			for (uint num2 = 0u; num2 < numStrips; num2++)
			{
				strips[num2] = r.ReadUshorts(stripLengths[num2]);
			}
		}
		if (r.Version <= NiFileVersion.V10_0_1_2 && numStrips == 0)
		{
			triangles = r.ReadUshorts((uint)(numTriangles * 3));
		}
		if (r.Version >= NiFileVersion.V10_1_0_0 && hasFaces && numStrips == 0)
		{
			triangles = r.ReadUshorts((uint)(numTriangles * 3));
		}
		hasBoneIndices = r.ReadBoolNi();
		if (hasBoneIndices)
		{
			boneIndices = r.ReadBytes(numVertices * numWeightsPerVertex);
		}
		_ = r.UserVersion;
		_ = 12;
		if (r.Version >= NiFileVersion.V10_2_0_0 && r.Version <= NiFileVersion.V10_2_0_0 && r.UserVersion == 1)
		{
			unknown83C3 = r.ReadUInt16();
			unknown00001 = r.ReadUInt16();
			numVertices2 = r.ReadUInt16();
			unknown00002 = r.ReadUInt16();
			unknown00003 = r.ReadUInt16();
			unknown00004 = r.ReadUInt16();
			unknownArr1 = r.ReadNifArray<SkinPartitionUnknownItem1>(numVertices2);
		}
		if (r.Version != NiFileVersion.V20_2_0_7)
		{
			return;
		}
		if (r.UserVersion2 > 34)
		{
			lodLevel = r.ReadByte();
			globalVB = r.ReadBoolNi();
		}
		if (r.UserVersion2 != 100)
		{
			return;
		}
		vertexDesc = r.ReadUInt64();
		ulong num3 = vertexDesc;
		if (num3 <= 1847181229424649L)
		{
			switch (num3)
			{
			}
		}
		else if (num3 <= 19597696060948550L)
		{
			switch (num3)
			{
			}
		}
		else if (num3 != 19738433295482949L && num3 != 20160646333136967L)
		{
			_ = 24101708005179463L;
		}
		trianglesCopy = r.ReadUshorts((uint)(numTriangles * 3));
	}
}
