using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class bhkCompressedMeshShapeData : bhkRefObject
{
	public struct bhkCMSDMaterial
	{
		public SkyrimHavokMaterial skyrimMaterial;

		public uint skyrimLayer;
	}

	public struct bhkCMSDTransform
	{
		public Vector4 translation;

		public Vector4 rotation;
	}

	public struct bhkCMSDBigTris
	{
		public ushort triangle1;

		public ushort triangle2;

		public ushort triangle3;

		public ushort unknownShort1;

		public ushort unknownShort2;

		public ushort unknownShort3;
	}

	public class bhkCMSDChunk : INifReadable
	{
		public Vector4 translation;

		public uint materialIndex;

		public ushort unknownShort1;

		public ushort transformIndex;

		public uint numVertices;

		public ushort[] vertices;

		public uint numIndices;

		public ushort[] indices;

		public uint numStrips;

		public ushort[] strips;

		public uint numIndices2;

		public ushort[] indices2;

		public void Read(NifReader r)
		{
			translation = r.ReadVector4();
			materialIndex = r.ReadUInt32();
			unknownShort1 = r.ReadUInt16();
			transformIndex = r.ReadUInt16();
			numVertices = r.ReadUInt32();
			vertices = r.ReadUshorts(numVertices);
			numIndices = r.ReadUInt32();
			indices = r.ReadUshorts(numIndices);
			numStrips = r.ReadUInt32();
			strips = r.ReadUshorts(numStrips);
			numIndices2 = r.ReadUInt32();
			indices2 = r.ReadUshorts(numIndices2);
		}
	}

	public uint bitsPerIndex;

	public uint bitsPerWIndex;

	public uint maskWIndex;

	public uint maskIndex;

	public float error;

	public Vector4 boundsMin;

	public Vector4 boundsMax;

	public byte unknownByte1;

	public uint unknownInt3;

	public uint unknownInt4;

	public uint unknownInt5;

	public byte unknownByte2;

	public uint numMaterials;

	public bhkCMSDMaterial[] chunkMaterials;

	public uint unknownInt6;

	public uint numTransforms;

	public bhkCMSDTransform[] chunkTransforms;

	public uint numBigVerts;

	public Vector4[] bigVerts;

	public uint numBigTris;

	public bhkCMSDBigTris[] bigTris;

	public uint numChunks;

	public bhkCMSDChunk[] chunks;

	public uint unknownInt12;

	public override void Read(NifReader r)
	{
		base.Read(r);
		bitsPerIndex = r.ReadUInt32();
		bitsPerWIndex = r.ReadUInt32();
		maskWIndex = r.ReadUInt32();
		maskIndex = r.ReadUInt32();
		error = r.ReadSingle();
		boundsMin = r.ReadVector4();
		boundsMax = r.ReadVector4();
		unknownByte1 = r.ReadByte();
		unknownInt3 = r.ReadUInt32();
		unknownInt4 = r.ReadUInt32();
		unknownInt5 = r.ReadUInt32();
		unknownByte2 = r.ReadByte();
		numMaterials = r.ReadUInt32();
		chunkMaterials = new bhkCMSDMaterial[numMaterials];
		for (int i = 0; i < chunkMaterials.Length; i++)
		{
			chunkMaterials[i].skyrimMaterial = (SkyrimHavokMaterial)r.ReadUInt32();
			chunkMaterials[i].skyrimLayer = r.ReadUInt32();
		}
		unknownInt6 = r.ReadUInt32();
		numTransforms = r.ReadUInt32();
		chunkTransforms = new bhkCMSDTransform[numTransforms];
		for (int j = 0; j < chunkTransforms.Length; j++)
		{
			chunkTransforms[j].translation = r.ReadVector4();
			chunkTransforms[j].rotation = r.ReadVector4();
		}
		numBigVerts = r.ReadUInt32();
		bigVerts = r.ReadVector4s(numBigVerts);
		numBigTris = r.ReadUInt32();
		bigTris = new bhkCMSDBigTris[numBigTris];
		for (int k = 0; k < bigTris.Length; k++)
		{
			bigTris[k].triangle1 = r.ReadUInt16();
			bigTris[k].triangle2 = r.ReadUInt16();
			bigTris[k].triangle3 = r.ReadUInt16();
			bigTris[k].unknownShort1 = r.ReadUInt16();
			bigTris[k].unknownShort2 = r.ReadUInt16();
			bigTris[k].unknownShort3 = r.ReadUInt16();
		}
		numChunks = r.ReadUInt32();
		chunks = r.ReadNifArray<bhkCMSDChunk>(numChunks);
		unknownInt12 = r.ReadUInt32();
	}
}
