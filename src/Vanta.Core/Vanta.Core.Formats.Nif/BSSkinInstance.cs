using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class BSSkinInstance : NiObject
{
	public NiPtr<NiAVObject> target;

	public NiPtr<BSSkinBoneData> data;

	public uint numBones;

	public NiPtr<NiNode>[] bones;

	public uint numScales;

	public Vector3[] scales;

	public override void Read(NifReader r)
	{
		base.Read(r);
		target = r.ReadPtr<NiAVObject>();
		data = r.ReadPtr<BSSkinBoneData>();
		numBones = r.ReadUInt32();
		bones = r.ReadPtrArr<NiNode>(numBones);
		numScales = r.ReadUInt32();
		scales = r.ReadVector3s(numScales);
	}
}
