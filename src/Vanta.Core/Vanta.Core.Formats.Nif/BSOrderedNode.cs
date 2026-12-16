using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class BSOrderedNode : NiNode
{
	public Vector4 alphaSortBound;

	public byte isStaticBound;

	public override void Read(NifReader r)
	{
		base.Read(r);
		alphaSortBound = r.ReadVector4();
		isStaticBound = r.ReadByte();
	}
}
