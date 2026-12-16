using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class bhkMultiSphereShape : bhkSphereRepShape
{
	public float unknownFloat1;

	public float unknownFloat2;

	public uint numSpheres;

	public Vector4[] spheres;

	public override void Read(NifReader r)
	{
		base.Read(r);
		unknownFloat1 = r.ReadSingle();
		unknownFloat2 = r.ReadSingle();
		numSpheres = r.ReadUInt32();
		spheres = r.ReadVector4s(numSpheres);
	}
}
