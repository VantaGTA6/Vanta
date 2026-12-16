namespace Vanta.Core.Formats.Nif;

public class NiStringsExtraData : NiExtraData
{
	private uint numStrings;

	private string[] stringsData;

	public override void Read(NifReader r)
	{
		base.Read(r);
		numStrings = r.ReadUInt32();
		stringsData = r.ReadString4bArr(numStrings);
	}
}
