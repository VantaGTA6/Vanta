namespace Vanta.Core.Formats.Nif;

public class NiBoolInterpolator : NiKeyBasedInterpolator
{
	public bool boolValue;

	public NiPtr<NiBoolData> data;

	public override void Read(NifReader r)
	{
		base.Read(r);
		boolValue = r.ReadBoolNi();
		data = r.ReadPtr<NiBoolData>();
	}
}
