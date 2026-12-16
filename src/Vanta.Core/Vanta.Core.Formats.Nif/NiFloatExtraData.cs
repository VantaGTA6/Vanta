namespace Vanta.Core.Formats.Nif;

public class NiFloatExtraData : NiExtraData
{
	public float floatData;

	public override void Read(NifReader r)
	{
		base.Read(r);
		floatData = r.ReadSingle();
	}
}
