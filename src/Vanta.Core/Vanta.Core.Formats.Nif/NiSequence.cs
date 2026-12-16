namespace Vanta.Core.Formats.Nif;

public class NiSequence : NiObject
{
	public string name;

	public string textKeysName;

	public NiPtr<NiTextKeyExtraData> textKeys;

	public int unknownInt4;

	public int unknownInt5;

	public uint numControlledBlocks;

	public uint unknownInt1;

	public ControllerLink[] controlledBlocks;

	public override void Read(NifReader r)
	{
		base.Read(r);
		name = r.ReadIndexString();
		if (r.Version <= NiFileVersion.V10_1_0_0)
		{
			textKeysName = r.ReadIndexString();
			textKeys = r.ReadPtr<NiTextKeyExtraData>();
		}
		if (r.Version >= NiFileVersion.V20_3_0_9 && r.Version <= NiFileVersion.V20_3_0_9 && r.UserVersion == 131072)
		{
			unknownInt4 = r.ReadInt32();
			unknownInt5 = r.ReadInt32();
		}
		numControlledBlocks = r.ReadUInt32();
		if (r.Version >= NiFileVersion.V10_1_0_106)
		{
			unknownInt1 = r.ReadUInt32();
		}
		controlledBlocks = r.ReadNifArray<ControllerLink>(numControlledBlocks);
	}

	public override string ToString()
	{
		return GetType().Name + " : " + (name ?? "(no name)");
	}
}
