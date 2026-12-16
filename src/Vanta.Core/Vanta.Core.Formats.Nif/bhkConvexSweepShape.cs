using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class bhkConvexSweepShape : bhkConvexShape
{
	public NiPtr<NiObject> shape;

	public Vector3 Unknown;

	public override void Read(NifReader r)
	{
		shape = r.ReadPtr<NiObject>();
		base.Read(r);
		Unknown = r.ReadVector3();
	}
}
