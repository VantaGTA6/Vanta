namespace Vanta.Core.Formats.Nif;

public class NiFloatData : NiObject
{
	public KeyGroup<float> data;

	public override void Read(NifReader r)
	{
		base.Read(r);
		data = new KeyGroup<float>(r, (NifReader rdr) => rdr.ReadSingle());
	}
}
