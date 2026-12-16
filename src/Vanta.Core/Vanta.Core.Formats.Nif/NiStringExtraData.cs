namespace Vanta.Core.Formats.Nif;

public class NiStringExtraData : NiExtraData
{
	public uint bytesRemaining;

	public string stringData;

	public override void Read(NifReader r)
	{
		base.Read(r);
		if (r.Version <= NiFileVersion.V4_2_2_0)
		{
			bytesRemaining = r.ReadUInt32();
		}
		stringData = r.ReadIndexString();
	}

	public override string ToString()
	{
		return base.ToString() + " : " + stringData;
	}
}
