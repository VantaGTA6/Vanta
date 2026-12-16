namespace Vanta.Core.Formats.Nif;

public class MorphWeight : INifReadable
{
	public NiPtr<NiInterpolator> interpolator;

	public float weight_;

	public void Read(NifReader r)
	{
		interpolator = r.ReadPtr<NiInterpolator>();
		weight_ = r.ReadSingle();
	}
}
