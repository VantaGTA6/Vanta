using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class bhkPrismaticConstraint : bhkConstraint
{
	public Vector4 pivotA;

	public Matrix4x4 rotationMatrixA;

	public Vector4 pivotB;

	public Vector4 slidingB;

	public Vector4 planeB;

	public Vector4 slidingA;

	public Vector4 rotationA;

	public Vector4 planeA;

	public Vector4 rotationB;

	public float minDistance;

	public float maxDistance;

	public float friction;

	public byte unknownByte1;

	public override void Read(NifReader r)
	{
		base.Read(r);
		if (r.Version <= NiFileVersion.V20_0_0_5)
		{
			pivotA = r.ReadVector4();
			rotationMatrixA = r.ReadMatrix4x4();
			pivotB = r.ReadVector4();
			slidingB = r.ReadVector4();
			planeB = r.ReadVector4();
		}
		if (r.Version >= NiFileVersion.V20_2_0_7)
		{
			slidingA = r.ReadVector4();
			rotationA = r.ReadVector4();
			planeA = r.ReadVector4();
			pivotA = r.ReadVector4();
			slidingB = r.ReadVector4();
			rotationB = r.ReadVector4();
			planeB = r.ReadVector4();
			pivotB = r.ReadVector4();
		}
		minDistance = r.ReadSingle();
		maxDistance = r.ReadSingle();
		friction = r.ReadSingle();
		if (r.Version >= NiFileVersion.V20_2_0_7)
		{
			unknownByte1 = r.ReadByte();
		}
	}
}
