namespace Vanta.Core.Formats.Nif;

public class NiPSysColorModifier : NiPSysModifier
{
	public NiPtr<NiColorData> data;

	public override void Read(NifReader r)
	{
		base.Read(r);
		data = r.ReadPtr<NiColorData>();
	}
}
