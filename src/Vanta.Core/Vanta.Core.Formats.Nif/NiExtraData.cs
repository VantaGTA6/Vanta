namespace Vanta.Core.Formats.Nif;

public class NiExtraData : NiObject
{
	public string name;

	public NiPtr<NiExtraData> nextExtraData;

	public override void Read(NifReader r)
	{
		base.Read(r);
		if (r.Version >= NiFileVersion.V10_0_1_0)
		{
			name = r.ReadIndexString();
		}
		if (r.Version <= NiFileVersion.V4_2_2_0)
		{
			nextExtraData = r.ReadPtr<NiExtraData>();
		}
	}

	public override string ToString()
	{
		return name ?? base.ToString();
	}
}
