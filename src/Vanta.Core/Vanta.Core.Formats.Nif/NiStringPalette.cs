namespace Vanta.Core.Formats.Nif;

public class NiStringPalette : NiObject
{
	public string palette;

	public uint length;

	public override void Read(NifReader r)
	{
		base.Read(r);
		palette = r.ReadString4bLen();
		length = r.ReadUInt32();
	}
}
