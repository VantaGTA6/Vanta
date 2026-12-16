using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.Formats.Nif;

public class BSMultiBoundOBB : BSMultiBoundData
{
	public Vector3 center;

	public Vector3 size;

	public Matrix3x3 rotation;

	public override void Read(NifReader r)
	{
		base.Read(r);
		center = r.ReadVector3();
		size = r.ReadVector3();
		rotation = r.ReadMatrix3x3();
	}
}
