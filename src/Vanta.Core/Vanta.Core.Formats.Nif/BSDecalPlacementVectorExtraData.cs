using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class BSDecalPlacementVectorExtraData : NiExtraData
{
	public class DecalVectorArray : INifReadable
	{
		public ushort numVectors;

		public Vector3[] points;

		public Vector3[] normals;

		public void Read(NifReader r)
		{
			numVectors = r.ReadUInt16();
			points = r.ReadVector3s(numVectors);
			normals = r.ReadVector3s(numVectors);
		}
	}

	public float unknownFloat1;

	public ushort numVectorBlocks;

	public DecalVectorArray[] vectorBlocks;

	public override void Read(NifReader r)
	{
		base.Read(r);
		unknownFloat1 = r.ReadSingle();
		numVectorBlocks = r.ReadUInt16();
		vectorBlocks = r.ReadNifArray<DecalVectorArray>(numVectorBlocks);
	}
}
