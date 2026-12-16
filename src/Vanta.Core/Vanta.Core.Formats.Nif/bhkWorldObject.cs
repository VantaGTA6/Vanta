namespace Vanta.Core.Formats.Nif;

public class bhkWorldObject : bhkSerializable
{
	public NiPtr<NiObject> shape;

	public uint unknownInt;

	public OblivionLayer layer;

	public SkyrimLayer skyrimLayer;

	public byte colFilter;

	public byte flagsAndPartNumber;

	public ushort unknownShort;

	public uint unknownInt1;

	public uint unknownInt2;

	public uint[] unknown3Ints;

	public override void Read(NifReader r)
	{
		base.Read(r);
		shape = r.ReadPtr<NiObject>();
		if (r.Version <= NiFileVersion.V10_0_1_2)
		{
			_ = r.Version;
			_ = 167772416;
			_ = r.UserVersion2;
			_ = 16;
		}
		if (r.Version < NiFileVersion.V20_2_0_7)
		{
			layer = (OblivionLayer)r.ReadByte();
			colFilter = r.ReadByte();
		}
		else
		{
			skyrimLayer = (SkyrimLayer)r.ReadByte();
			flagsAndPartNumber = r.ReadByte();
		}
		unknownShort = r.ReadUInt16();
		unknownInt1 = r.ReadUInt32();
		unknownInt2 = r.ReadUInt32();
		unknown3Ints = r.ReadUints(3u);
	}
}
