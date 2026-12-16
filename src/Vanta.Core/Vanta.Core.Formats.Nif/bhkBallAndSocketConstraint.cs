using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class bhkBallAndSocketConstraint : bhkConstraint
{
	public byte[] unknown4Bytes;

	public Vector3 unknownFloats1;

	public Vector3 unknownFloats2;

	public uint unknownInt1;

	public override void Read(NifReader r)
	{
		base.Read(r);
		unknown4Bytes = r.ReadBytes(4);
		unknownFloats1 = r.ReadVector3();
		unknownFloats2 = r.ReadVector3();
		unknownInt1 = r.ReadUInt32();
	}
}
