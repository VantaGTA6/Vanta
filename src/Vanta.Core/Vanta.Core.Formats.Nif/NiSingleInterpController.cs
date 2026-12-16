namespace Vanta.Core.Formats.Nif;

public class NiSingleInterpController : NiInterpController
{
	public NiPtr<NiInterpolator> interpolator;

	public override void Read(NifReader r)
	{
		base.Read(r);
		if (r.Version >= NiFileVersion.V10_1_0_104)
		{
			interpolator = r.ReadPtr<NiInterpolator>();
		}
	}
}
