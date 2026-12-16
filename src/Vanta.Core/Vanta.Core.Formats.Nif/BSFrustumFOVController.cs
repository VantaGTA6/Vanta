namespace Vanta.Core.Formats.Nif;

public class BSFrustumFOVController : NiTimeController
{
	public NiPtr<NiFloatInterpolator> interpolator;

	public override void Read(NifReader r)
	{
		base.Read(r);
		interpolator = r.ReadPtr<NiFloatInterpolator>();
	}
}
