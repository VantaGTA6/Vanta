using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class NiPoint3Interpolator : NiKeyBasedInterpolator
{
	public Vector3 point3Value;

	public NiPtr<NiPosData> data;

	public override void Read(NifReader r)
	{
		base.Read(r);
		point3Value = r.ReadVector3();
		data = r.ReadPtr<NiPosData>();
	}
}
