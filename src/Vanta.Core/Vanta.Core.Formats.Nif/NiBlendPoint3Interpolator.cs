using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class NiBlendPoint3Interpolator : NiBlendInterpolator
{
	public Vector3 pointValue;

	public override void Read(NifReader r)
	{
		base.Read(r);
		pointValue = r.ReadVector3();
	}
}
