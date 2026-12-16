namespace Vanta.Core.Formats.Nif;

public class NiDynamicEffect : NiAVObject
{
	public bool switchState;

	public uint numAffectedNodeListPointers;

	public uint numAffectedNodes;

	public uint[] affectedNodeListPointers;

	public NiPtr<NiAVObject>[] affectedNodes;

	public override void Read(NifReader r)
	{
		base.Read(r);
		if (r.UserVersion2 < 130)
		{
			if (r.Version >= NiFileVersion.V10_1_0_106)
			{
				switchState = r.ReadBoolNi();
			}
			if (r.Version <= NiFileVersion.V4_0_0_2)
			{
				numAffectedNodeListPointers = r.ReadUInt32();
			}
			if (r.Version >= NiFileVersion.V10_1_0_0)
			{
				numAffectedNodes = r.ReadUInt32();
			}
			if (r.Version <= NiFileVersion.V4_0_0_2)
			{
				affectedNodeListPointers = r.ReadUints(numAffectedNodeListPointers);
			}
			if (r.Version >= NiFileVersion.V10_1_0_0)
			{
				affectedNodes = r.ReadPtrArr<NiAVObject>(numAffectedNodes);
			}
		}
	}
}
