using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class bhkMeshShape : bhkShape
{
	public uint unknown1;

	public uint unknown2;

	public float radius;

	public uint unknown3;

	public uint unknown4;

	public Vector4 scale;

	public uint numShapeProperties;

	public uint[] shapeProperties;

	public uint unknown5;

	public uint unknown6;

	public uint unknown7;

	public uint numStripsData;

	public NiPtr<NiTriStripsData>[] stripsData;

	public override void Read(NifReader r)
	{
		base.Read(r);
		unknown1 = r.ReadUInt32();
		radius = r.ReadSingle();
		unknown3 = r.ReadUInt32();
		unknown4 = r.ReadUInt32();
		scale = r.ReadVector4();
		numShapeProperties = r.ReadUInt32();
		shapeProperties = r.ReadUints(numShapeProperties * 3);
		unknown5 = r.ReadUInt32();
		unknown6 = r.ReadUInt32();
		unknown7 = r.ReadUInt32();
		if (r.Version <= NiFileVersion.V10_0_1_0)
		{
			numStripsData = r.ReadUInt32();
		}
	}
}
