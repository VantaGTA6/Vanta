using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class NiColorData : NiObject
{
	public KeyGroup<Vector4> data;

	public override void Read(NifReader r)
	{
		base.Read(r);
		data = new KeyGroup<Vector4>(r, (NifReader rdr) => rdr.ReadVector4());
	}
}
