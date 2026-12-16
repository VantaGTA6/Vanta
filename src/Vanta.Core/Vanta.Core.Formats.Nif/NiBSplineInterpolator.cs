namespace Vanta.Core.Formats.Nif;

public class NiBSplineInterpolator : NiInterpolator
{
	public float startTime;

	public float stopTime;

	public NiPtr<NiBSplineData> splineData;

	public NiPtr<NiBSplineBasisData> basisData;

	public override void Read(NifReader r)
	{
		base.Read(r);
		startTime = r.ReadSingle();
		stopTime = r.ReadSingle();
		splineData = r.ReadPtr<NiBSplineData>();
		basisData = r.ReadPtr<NiBSplineBasisData>();
	}
}
