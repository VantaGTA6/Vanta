namespace Vanta.Core.Formats.Nif;

public class BSTreeNode : NiNode
{
	public uint numBones1;

	public NiPtr<NiNode>[] bones1;

	public uint numBones2;

	public NiPtr<NiNode>[] bones;

	public override void Read(NifReader r)
	{
		base.Read(r);
		numBones1 = r.ReadUInt32();
		bones1 = r.ReadPtrArr<NiNode>(numBones1);
		numBones2 = r.ReadUInt32();
		bones = r.ReadPtrArr<NiNode>(numBones2);
	}
}
