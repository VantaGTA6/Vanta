namespace Vanta.Core.Formats.Nif;

public class NiControllerSequence : NiSequence
{
	public float weight;

	public NiPtr<NiTextKeyExtraData> textKeys2;

	public CycleType cycleType;

	public uint unknownInt0;

	public float frequency;

	public float startTime;

	public float unknownFloat2;

	public float stopTime;

	public byte unknownByte;

	public NiPtr<NiControllerManager> manager;

	public string targetName;

	public NiPtr<NiStringPalette> stringPalette;

	public NiPtr<BSAnimNotes> animNotes;

	public short unknownShort1;

	public uint unknownInt3;

	public override void Read(NifReader r)
	{
		base.Read(r);
		if (r.Version >= NiFileVersion.V10_1_0_106)
		{
			weight = r.ReadSingle();
			textKeys2 = r.ReadPtr<NiTextKeyExtraData>();
			cycleType = (CycleType)r.ReadInt32();
		}
		if (r.Version >= NiFileVersion.V10_1_0_106 && r.Version <= NiFileVersion.V10_1_0_106)
		{
			unknownInt0 = r.ReadUInt32();
		}
		if (r.Version >= NiFileVersion.V10_1_0_106)
		{
			frequency = r.ReadSingle();
			startTime = r.ReadSingle();
		}
		if (r.Version >= NiFileVersion.V10_2_0_0 && r.Version <= NiFileVersion.V10_4_0_1)
		{
			unknownFloat2 = r.ReadSingle();
		}
		if (r.Version >= NiFileVersion.V10_1_0_106)
		{
			stopTime = r.ReadSingle();
		}
		if (r.Version >= NiFileVersion.V10_1_0_106 && r.Version <= NiFileVersion.V10_1_0_106)
		{
			unknownByte = r.ReadByte();
		}
		if (r.Version >= NiFileVersion.V10_1_0_106)
		{
			manager = r.ReadPtr<NiControllerManager>();
			targetName = r.ReadIndexString();
		}
		if (r.Version >= NiFileVersion.V10_2_0_0 && r.Version <= NiFileVersion.V20_0_0_5)
		{
			stringPalette = r.ReadPtr<NiStringPalette>();
		}
		if (r.Version >= NiFileVersion.V20_2_0_7 && r.UserVersion >= 11 && r.UserVersion2 >= 24 && r.UserVersion2 <= 28)
		{
			animNotes = r.ReadPtr<BSAnimNotes>();
		}
		if (r.Version >= NiFileVersion.V20_2_0_7 && r.UserVersion >= 11 && r.UserVersion2 > 28)
		{
			unknownShort1 = r.ReadInt16();
		}
		if (r.Version >= NiFileVersion.V20_3_0_9)
		{
			unknownInt3 = r.ReadUInt32();
		}
	}
}
