using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class bhkBoxShape : bhkConvexShape
{
	public uint unknownInt1;

	public uint unknownInt2;

	public Vector3 dimensions;

	public float minimumSize;

	public override void Read(NifReader r)
	{
		base.Read(r);
		unknownInt1 = r.ReadUInt32();
		unknownInt2 = r.ReadUInt32();
		dimensions = r.ReadVector3();
		minimumSize = r.ReadSingle();
	}
}
