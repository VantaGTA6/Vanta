using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class bhkBallSocketConstraintChain : bhkSerializable
{
	public uint numFloats;

	public Vector4[] floats1;

	public float unknownFloat1;

	public float unknownFloat2;

	public float unknownFloat3;

	public float unknownFloat4;

	public uint numLinks;

	public NiPtr<NiObject>[] links;

	public uint numLinks2;

	public NiPtr<NiObject>[] links2;

	public uint unknownInt3;

	public override void Read(NifReader r)
	{
		base.Read(r);
		numFloats = r.ReadUInt32();
		floats1 = r.ReadVector4s(numFloats);
		unknownFloat1 = r.ReadSingle();
		unknownFloat2 = r.ReadSingle();
		unknownFloat3 = r.ReadSingle();
		unknownFloat4 = r.ReadSingle();
		numLinks = r.ReadUInt32();
		links = r.ReadPtrArr<NiObject>(numLinks);
		numLinks2 = r.ReadUInt32();
		links2 = r.ReadPtrArr<NiObject>(numLinks2);
		unknownInt3 = r.ReadUInt32();
	}
}
