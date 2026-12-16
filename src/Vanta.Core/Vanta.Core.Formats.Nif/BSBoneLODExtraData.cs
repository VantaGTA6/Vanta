namespace Vanta.Core.Formats.Nif;

public class BSBoneLODExtraData : NiExtraData
{
	public class BoneLOD : INifReadable
	{
		public uint distance;

		public string boneName;

		public void Read(NifReader r)
		{
			distance = r.ReadUInt32();
			boneName = r.ReadIndexString();
		}
	}

	public uint bonelodCount;

	public BoneLOD[] bonelodInfo;

	public override void Read(NifReader r)
	{
		base.Read(r);
		bonelodCount = r.ReadUInt32();
		bonelodInfo = r.ReadNifArray<BoneLOD>(bonelodCount);
	}
}
