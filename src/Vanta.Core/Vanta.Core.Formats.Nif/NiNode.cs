namespace Vanta.Core.Formats.Nif;

public class NiNode : NiAVObject
{
	public uint numChildren;

	public NiPtr<NiAVObject>[] children;

	public uint numEffects;

	public NiPtr<NiDynamicEffect>[] effects;

	public override void Read(NifReader r)
	{
		base.Read(r);
		numChildren = r.ReadUInt32();
		children = r.ReadPtrArr<NiAVObject>(numChildren);
		if (r.UserVersion <= 12 && r.UserVersion2 < 130)
		{
			numEffects = r.ReadUInt32();
			effects = r.ReadPtrArr<NiDynamicEffect>(numEffects);
		}
	}
}
