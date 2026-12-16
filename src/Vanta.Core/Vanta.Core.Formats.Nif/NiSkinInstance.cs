namespace Vanta.Core.Formats.Nif;

public class NiSkinInstance : NiObject
{
	public NiPtr<NiSkinData> data;

	public NiPtr<NiSkinPartition> skinPartition;

	public NiPtr<NiNode> skeletonRoot;

	public uint numBones;

	public NiPtr<NiNode>[] bones;

	public override void Read(NifReader r)
	{
		base.Read(r);
		data = r.ReadPtr<NiSkinData>();
		if (r.Version >= NiFileVersion.V10_1_0_101)
		{
			skinPartition = r.ReadPtr<NiSkinPartition>();
		}
		skeletonRoot = r.ReadPtr<NiNode>();
		numBones = r.ReadUInt32();
		bones = r.ReadPtrArr<NiNode>(numBones);
	}
}
