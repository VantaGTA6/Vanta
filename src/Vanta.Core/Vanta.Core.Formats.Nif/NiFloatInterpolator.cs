namespace Vanta.Core.Formats.Nif;

public class NiFloatInterpolator : NiKeyBasedInterpolator
{
	public float floatValue;

	public NiPtr<NiFloatData> data;

	public override void Read(NifReader r)
	{
		base.Read(r);
		floatValue = r.ReadSingle();
		data = r.ReadPtr<NiFloatData>();
	}
}
