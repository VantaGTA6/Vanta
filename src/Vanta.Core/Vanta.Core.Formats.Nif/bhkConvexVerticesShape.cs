using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class bhkConvexVerticesShape : bhkConvexShape
{
	public float[] unknown6Floats;

	public uint numVertices;

	public Vector4[] vertices;

	public uint numNormals;

	public Vector4[] normals;

	public override void Read(NifReader r)
	{
		base.Read(r);
		unknown6Floats = r.ReadFloats(6u);
		numVertices = r.ReadUInt32();
		vertices = r.ReadVector4s(numVertices);
		numNormals = r.ReadUInt32();
		normals = r.ReadVector4s(numNormals);
	}
}
