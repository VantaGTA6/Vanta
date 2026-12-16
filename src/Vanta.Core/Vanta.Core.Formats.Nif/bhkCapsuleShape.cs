using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class bhkCapsuleShape : bhkConvexShape
{
	public byte[] unknown8Bytes;

	public Vector3 firstPoint;

	public float radius1;

	public Vector3 secondPoint;

	public float radius2;

	public override void Read(NifReader r)
	{
		base.Read(r);
		unknown8Bytes = r.ReadBytes(8);
		firstPoint = r.ReadVector3();
		radius1 = r.ReadSingle();
		secondPoint = r.ReadVector3();
		radius2 = r.ReadSingle();
	}
}
