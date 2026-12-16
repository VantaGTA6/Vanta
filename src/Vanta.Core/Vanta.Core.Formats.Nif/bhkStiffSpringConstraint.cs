using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class bhkStiffSpringConstraint : bhkConstraint
{
	public Vector4 pivotA;

	public Vector4 pivotB;

	public float length;

	public override void Read(NifReader r)
	{
		base.Read(r);
		pivotA = r.ReadVector4();
		pivotB = r.ReadVector4();
		length = r.ReadSingle();
	}
}
