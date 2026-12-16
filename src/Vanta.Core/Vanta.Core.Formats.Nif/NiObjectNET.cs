namespace Vanta.Core.Formats.Nif;

public class NiObjectNET : NiObject
{
	public string name;

	public bool hasOldExtraData;

	public string oldExtraPropName;

	public uint oldExtraInternalId;

	public string oldExtraString;

	public byte unknownByte;

	public NiPtr<NiExtraData> extraData;

	public uint numExtraDataList;

	public NiPtr<NiExtraData>[] extraDataList;

	public NiPtr<NiTimeController> controller;

	public override void Read(NifReader r)
	{
		base.Read(r);
		name = r.ReadIndexString();
		if (r.Version <= NiFileVersion.V2_3)
		{
			hasOldExtraData = r.ReadBoolNi();
			if (hasOldExtraData)
			{
				oldExtraPropName = r.ReadIndexString();
				oldExtraInternalId = r.ReadUInt32();
				oldExtraString = r.ReadIndexString();
			}
			unknownByte = r.ReadByte();
		}
		if (r.Version >= NiFileVersion.V3_0 && r.Version <= NiFileVersion.V4_2_2_0)
		{
			extraData = r.ReadPtr<NiExtraData>();
		}
		if (r.Version >= NiFileVersion.V10_0_1_0)
		{
			numExtraDataList = r.ReadUInt32();
			extraDataList = r.ReadPtrArr<NiExtraData>(numExtraDataList);
		}
		if (r.Version >= NiFileVersion.V3_0)
		{
			controller = r.ReadPtr<NiTimeController>();
		}
	}

	public override string ToString()
	{
		return GetType().Name + " : " + (name ?? "(no name)");
	}
}
