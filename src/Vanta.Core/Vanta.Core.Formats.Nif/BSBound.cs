using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class BSBound : NiExtraData
{
	public Vector3 center;

	public Vector3 dimensions;

	public override void Read(NifReader r)
	{
		base.Read(r);
		center = r.ReadVector3();
		dimensions = r.ReadVector3();
	}
}
