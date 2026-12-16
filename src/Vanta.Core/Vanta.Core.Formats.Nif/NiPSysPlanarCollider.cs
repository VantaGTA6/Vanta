using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class NiPSysPlanarCollider : NiPSysCollider
{
	public float width;

	public float height;

	public Vector3 xAxis;

	public Vector3 yAxis;

	public override void Read(NifReader r)
	{
		base.Read(r);
		width = r.ReadSingle();
		height = r.ReadSingle();
		xAxis = r.ReadVector3();
		yAxis = r.ReadVector3();
	}
}
