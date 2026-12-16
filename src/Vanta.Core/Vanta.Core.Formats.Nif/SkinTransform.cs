using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.Formats.Nif;

public class SkinTransform : INifReadable
{
	public Matrix3x3 rotation;

	public Vector3 translation;

	public float scale;

	public void Read(NifReader r)
	{
		rotation = r.ReadMatrix3x3();
		translation = r.ReadVector3();
		scale = r.ReadSingle();
	}
}
