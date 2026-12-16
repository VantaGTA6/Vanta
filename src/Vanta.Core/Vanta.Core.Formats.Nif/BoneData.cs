using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.Formats.Nif;

public class BoneData : INifReadable
{
	public Vector3 center;

	public float radius;

	public Vector3 translation;

	public Matrix3x3 rotation;

	public float scale;

	public void Read(NifReader r)
	{
		center = r.ReadVector3();
		radius = r.ReadSingle();
		translation = r.ReadVector3();
		rotation = r.ReadMatrix3x3();
		scale = r.ReadSingle();
	}
}
