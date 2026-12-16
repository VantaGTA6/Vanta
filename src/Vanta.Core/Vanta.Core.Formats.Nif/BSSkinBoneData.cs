namespace Vanta.Core.Formats.Nif;

public class BSSkinBoneData : NiObject
{
	public uint numBones;

	public BoneData[] boneXforms;

	public override void Read(NifReader r)
	{
		base.Read(r);
		numBones = r.ReadUInt32();
		boneXforms = r.ReadNifArray<BoneData>(numBones);
	}
}
