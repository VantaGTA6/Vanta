using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class bhkPlaneShape : bhkHeightFieldShape
{
	public Vector3 unknown1;

	public Vector4 plane;

	public Vector4 aabbHalfExtents;

	public Vector4 aabbCenter;

	public override void Read(NifReader r)
	{
		base.Read(r);
		unknown1 = r.ReadVector3();
		plane = r.ReadVector4();
		aabbHalfExtents = r.ReadVector4();
		aabbCenter = r.ReadVector4();
	}
}
