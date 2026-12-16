namespace Vanta.Core.Formats.Nif;

public class BSClothExtraData : BSExtraData
{
	public uint numData;

	public byte[] data;

	public override void Read(NifReader r)
	{
		base.Read(r);
		numData = r.ReadUInt32();
		data = r.ReadBytes((int)numData);
	}
}
