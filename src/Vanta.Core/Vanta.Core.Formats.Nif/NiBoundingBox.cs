using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.Formats.Nif;

public struct NiBoundingBox
{
	public uint unknownInt;

	public Vector3 translation;

	public Matrix3x3 rotation;

	public Vector3 radius;

	public void Read(NifReader r)
	{
		unknownInt = r.ReadUInt32();
		translation = r.ReadVector3();
		rotation = r.ReadMatrix3x3();
		radius = r.ReadVector3();
	}
}
