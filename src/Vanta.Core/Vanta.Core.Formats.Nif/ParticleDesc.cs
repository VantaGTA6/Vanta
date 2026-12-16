using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class ParticleDesc : INifReadable
{
	public Vector3 translation;

	public Vector3 unknownFloats1;

	public float unknownFloat1;

	public float unknownFloat2;

	public float unknownFloat3;

	public int unknownInt1;

	public void Read(NifReader r)
	{
		translation = r.ReadVector3();
		if (r.Version <= NiFileVersion.V10_4_0_1)
		{
			unknownFloats1 = r.ReadVector3();
		}
		unknownFloat1 = r.ReadSingle();
		unknownFloat2 = r.ReadSingle();
		unknownFloat3 = r.ReadSingle();
		unknownInt1 = r.ReadInt32();
	}
}
