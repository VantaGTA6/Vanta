using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class bhkCompressedMeshShape : bhkShape
{
	public NiPtr<NiAVObject> target;

	public SkyrimHavokMaterial skyrimMaterial;

	public float unknownFloat1;

	public byte[] unknown4Bytes;

	public Vector4 unknownFloats1;

	public float radius;

	public float scale;

	public float unknownFloat3;

	public float unknownFloat4;

	public float unknownFloat5;

	public NiPtr<bhkCompressedMeshShapeData> data;

	public override void Read(NifReader r)
	{
		base.Read(r);
		target = r.ReadPtr<NiAVObject>();
		skyrimMaterial = (SkyrimHavokMaterial)r.ReadUInt32();
		unknownFloat1 = r.ReadSingle();
		unknown4Bytes = r.ReadBytes(4);
		unknownFloats1 = r.ReadVector4();
		radius = r.ReadSingle();
		scale = r.ReadSingle();
		unknownFloat3 = r.ReadSingle();
		unknownFloat4 = r.ReadSingle();
		unknownFloat5 = r.ReadSingle();
		data = r.ReadPtr<bhkCompressedMeshShapeData>();
	}
}
