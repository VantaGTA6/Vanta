using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class BSMultiBoundAABB : BSMultiBoundData
{
	public Vector3 position;

	public Vector3 extent;

	public override void Read(NifReader r)
	{
		base.Read(r);
		position = r.ReadVector3();
		extent = r.ReadVector3();
	}
}
