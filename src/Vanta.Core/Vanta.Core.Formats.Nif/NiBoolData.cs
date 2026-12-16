namespace Vanta.Core.Formats.Nif;

public class NiBoolData : NiObject
{
	public KeyGroup<byte> data;

	public override void Read(NifReader r)
	{
		base.Read(r);
		data = new KeyGroup<byte>(r, (NifReader rdr) => rdr.ReadByte());
	}
}
