using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class FurniturePosition : INifReadable
{
	public Vector3 offset;

	public ushort orientation;

	public byte positionRef1;

	public byte positionRef2;

	public float heading;

	public AnimationType animationType;

	public FurnitureEntryPoints entryProperties;

	public void Read(NifReader r)
	{
		offset = r.ReadVector3();
		if (r.UserVersion <= 11)
		{
			orientation = r.ReadUInt16();
			positionRef1 = r.ReadByte();
			positionRef2 = r.ReadByte();
		}
		if (r.Version >= NiFileVersion.V20_2_0_7 && r.UserVersion >= 12)
		{
			heading = r.ReadSingle();
			animationType = (AnimationType)r.ReadUInt16();
			entryProperties = (FurnitureEntryPoints)r.ReadUInt16();
		}
	}
}
