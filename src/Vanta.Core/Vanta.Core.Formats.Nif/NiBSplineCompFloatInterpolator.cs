namespace Vanta.Core.Formats.Nif;

public class NiBSplineCompFloatInterpolator : NiBSplineFloatInterpolator
{
	public float offset;

	public float halfRange;

	public override void Read(NifReader r)
	{
		base.Read(r);
		offset = r.ReadSingle();
		halfRange = r.ReadSingle();
	}
}
