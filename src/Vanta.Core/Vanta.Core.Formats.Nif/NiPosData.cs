using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class NiPosData : NiObject
{
	public KeyGroup<Vector3> data;

	public override void Read(NifReader r)
	{
		base.Read(r);
		data = new KeyGroup<Vector3>(r, (NifReader rdr) => rdr.ReadVector3());
	}
}
