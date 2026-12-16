using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class NiPSysBoxEmitter : NiPSysVolumeEmitter
{
	public Vector3 size;

	public override void Read(NifReader r)
	{
		base.Read(r);
		size = r.ReadVector3();
	}
}
