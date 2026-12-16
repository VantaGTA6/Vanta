using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class NiRotatingParticlesData : NiParticlesData
{
	public bool hasRotations2;

	public Vector4[] rotations2;

	public override void Read(NifReader r)
	{
		base.Read(r);
		if (r.Version <= NiFileVersion.V4_2_2_0)
		{
			hasRotations2 = r.ReadBoolNi();
			if (hasRotations2)
			{
				rotations2 = r.ReadVector4s(numVertices);
			}
		}
	}
}
