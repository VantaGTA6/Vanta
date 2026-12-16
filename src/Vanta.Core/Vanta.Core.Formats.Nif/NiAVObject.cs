using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.Formats.Nif;

public class NiAVObject : NiObjectNET
{
	public ushort flags;

	public ushort unknownShort1;

	public Vector3 translation;

	public Matrix3x3 rotation;

	public float scale;

	public Vector3 velocity;

	public uint numProperties;

	public NiPtr<NiProperty>[] properties;

	public uint[] unknown1;

	public byte unknown2;

	public bool hasBoundingBox;

	public NiBoundingBox boundingBox;

	public NiPtr<NiCollisionObject> collisionObject;

	public Matrix4x4 LocalMatrix
	{
		get
		{
			Matrix4x4 m = default;
			m.Row1(new Vector4(rotation.Row1, 0f));
			m.Row2(new Vector4(rotation.Row2, 0f));
			m.Row3(new Vector4(rotation.Row3, 0f));
			m.Row4(new Vector4(translation, 1f));
			return Matrix4x4.CreateScale(scale) * m;
		}
	}

	public override void Read(NifReader r)
	{
		base.Read(r);
		if (r.Version >= NiFileVersion.V3_0)
		{
			flags = r.ReadUInt16();
		}
		if (r.Version >= NiFileVersion.V20_2_0_7 && r.UserVersion >= 11 && r.UserVersion2 > 26)
		{
			unknownShort1 = r.ReadUInt16();
		}
		translation = r.ReadVector3();
		rotation = r.ReadMatrix3x3();
		scale = r.ReadSingle();
		if (r.Version <= NiFileVersion.V4_2_2_0)
		{
			velocity = r.ReadVector3();
		}
		if (r.Version < NiFileVersion.V20_2_0_7 || r.UserVersion <= 11)
		{
			numProperties = r.ReadUInt32();
			properties = r.ReadPtrArr<NiProperty>(numProperties);
		}
		if (r.Version <= NiFileVersion.V2_3)
		{
			unknown1 = r.ReadUints(4u);
			unknown2 = r.ReadByte();
		}
		if (r.Version >= NiFileVersion.V3_0 && r.Version <= NiFileVersion.V4_2_2_0)
		{
			hasBoundingBox = r.ReadBoolNi();
			if (hasBoundingBox)
			{
				boundingBox.Read(r);
			}
		}
		if (r.Version >= NiFileVersion.V10_0_1_0)
		{
			collisionObject = r.ReadPtr<NiCollisionObject>();
		}
	}
}
