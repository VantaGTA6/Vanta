using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class bhkTransformShape : bhkShape
{
	public NiPtr<NiObject> shape;

	public HavokMaterial material;

	public SkyrimHavokMaterial skyrimMaterial;

	public float unknownFloat1;

	public byte[] unknown8Bytes;

	public Matrix4x4 transform;

	public override void Read(NifReader r)
	{
		base.Read(r);
		shape = r.ReadPtr<NiObject>();
		if (r.UserVersion < 12)
		{
			material = (HavokMaterial)r.ReadUInt32();
		}
		if (r.UserVersion >= 12)
		{
			skyrimMaterial = (SkyrimHavokMaterial)r.ReadUInt32();
		}
		unknownFloat1 = r.ReadSingle();
		unknown8Bytes = r.ReadBytes(8);
		transform = r.ReadMatrix4x4();
	}
}
