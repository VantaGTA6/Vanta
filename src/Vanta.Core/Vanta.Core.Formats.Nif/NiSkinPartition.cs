namespace Vanta.Core.Formats.Nif;

public class NiSkinPartition : NiObject
{
	public uint numSkinPartitionBlocks;

	public SkinPartition[] skinPartitionBlocks;

	public uint vertexDataSize;

	public uint vertexSize;

	public BSVertexDesc vertexDesc;

	public byte[] vertexData;

	public override void Read(NifReader r)
	{
		base.Read(r);
		numSkinPartitionBlocks = r.ReadUInt32();
		if (r.Version == NiFileVersion.V20_2_0_7 && r.UserVersion2 == 100)
		{
			vertexDataSize = r.ReadUInt32();
			vertexSize = r.ReadUInt32();
			vertexDesc = r.ReadUInt64();
			if (vertexDataSize != 0)
			{
				vertexData = r.ReadBytes((int)vertexDataSize);
			}
		}
		skinPartitionBlocks = r.ReadNifArray<SkinPartition>(numSkinPartitionBlocks);
	}
}
