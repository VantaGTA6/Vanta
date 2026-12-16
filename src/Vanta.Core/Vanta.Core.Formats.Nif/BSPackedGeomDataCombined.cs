using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.Formats.Nif;

public class BSPackedGeomDataCombined : INifReadable
{
	public float grayscaleToPaletteScale;

	public Matrix3x3 rotation;

	public Vector3 translation;

	public float scale;

	public Vector3 center;

	public float radius;

	public void Read(NifReader r)
	{
		grayscaleToPaletteScale = r.ReadSingle();
		rotation = r.ReadMatrix3x3();
		translation = r.ReadVector3();
		scale = r.ReadSingle();
		center = r.ReadVector3();
		radius = r.ReadSingle();
	}
}
