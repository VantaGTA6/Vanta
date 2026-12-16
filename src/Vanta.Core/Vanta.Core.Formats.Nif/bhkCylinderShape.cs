using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class bhkCylinderShape : bhkConvexShape
{
	public Vector2 unknown1;

	public Vector4 firstPoint;

	public Vector4 secondPoint;

	public float radius1;

	public float length;

	public uint unknown3;

	public uint unknown4;

	public override void Read(NifReader r)
	{
		base.Read(r);
		unknown1 = r.ReadVector2();
		firstPoint = r.ReadVector4();
		secondPoint = r.ReadVector4();
		radius1 = r.ReadSingle();
		length = r.ReadSingle();
		unknown3 = r.ReadUInt32();
		unknown4 = r.ReadUInt32();
	}
}
