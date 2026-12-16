using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class NiBSplinePoint3Interpolator : NiBSplineInterpolator
{
	public Vector3 value;

	public uint handle;

	public override void Read(NifReader r)
	{
		base.Read(r);
		value = r.ReadVector3();
		handle = r.ReadUInt32();
	}
}
