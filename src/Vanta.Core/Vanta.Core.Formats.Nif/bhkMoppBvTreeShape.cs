using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class bhkMoppBvTreeShape : bhkBvTreeShape
{
	public NiPtr<bhkShape> shape;

	public HavokMaterial material;

	public SkyrimHavokMaterial skyrimMaterial;

	public byte[] unknown8Bytes;

	public float unknownFloat;

	public uint moppDataSize;

	public Vector3 origin;

	public float scale;

	public byte[] oldMoppData;

	public MoppDataBuildType buildType;

	public byte[] moppData;

	public override void Read(NifReader r)
	{
		base.Read(r);
		shape = r.ReadPtr<bhkShape>();
		if (r.UserVersion < 12)
		{
			material = (HavokMaterial)r.ReadUInt32();
		}
		if (r.UserVersion >= 12)
		{
			skyrimMaterial = (SkyrimHavokMaterial)r.ReadUInt32();
		}
		unknown8Bytes = r.ReadBytes(8);
		unknownFloat = r.ReadSingle();
		moppDataSize = r.ReadUInt32();
		origin = r.ReadVector3();
		scale = r.ReadSingle();
		if (r.UserVersion2 > 34)
		{
			buildType = (MoppDataBuildType)r.ReadByte();
		}
		if (r.Version >= NiFileVersion.V10_1_0_0)
		{
			moppData = r.ReadBytes((int)moppDataSize);
		}
		else
		{
			moppData = r.ReadBytes((int)(moppDataSize - 16));
		}
	}
}
