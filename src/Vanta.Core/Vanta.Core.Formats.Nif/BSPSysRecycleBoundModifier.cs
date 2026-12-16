using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class BSPSysRecycleBoundModifier : NiPSysModifier
{
	public Vector3 unkMin;

	public Vector3 unkMax;

	public uint unknownInt1;

	public override void Read(NifReader r)
	{
		base.Read(r);
		unkMin = r.ReadVector3();
		unkMax = r.ReadVector3();
		unknownInt1 = r.ReadUInt32();
	}
}
