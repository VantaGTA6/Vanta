namespace Vanta.Core.Formats.Nif;

public class NiSkinData : NiObject
{
	public SkinTransform skinTransform;

	public uint numBones;

	public NiPtr<NiSkinPartition> skinPartition;

	public byte hasVertexWeights;

	public SkinData[] boneList;

	public override void Read(NifReader r)
	{
		base.Read(r);
		skinTransform = r.ReadNif<SkinTransform>();
		numBones = r.ReadUInt32();
		if (r.Version >= NiFileVersion.V4_0_0_2 && r.Version <= NiFileVersion.V10_1_0_0)
		{
			skinPartition = r.ReadPtr<NiSkinPartition>();
		}
		if (r.Version >= NiFileVersion.V4_2_1_0)
		{
			hasVertexWeights = r.ReadByte();
		}
		boneList = new SkinData[numBones];
		for (int i = 0; i < numBones; i++)
		{
			SkinData skinData = new SkinData();
			skinData.Read(r, hasVertexWeights);
			boneList[i] = skinData;
		}
	}
}
