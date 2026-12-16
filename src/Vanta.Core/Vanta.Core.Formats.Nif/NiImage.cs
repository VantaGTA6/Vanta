namespace Vanta.Core.Formats.Nif;

public class NiImage : NiObject
{
	public byte useExternal;

	public string fileName;

	public NiPtr<NiRawImageData> imageData;

	public uint unknownInt;

	public float unknownFloat;

	public override void Read(NifReader r)
	{
		base.Read(r);
		useExternal = r.ReadByte();
		if (useExternal != 0)
		{
			fileName = r.ReadIndexString();
		}
		if (useExternal == 0)
		{
			imageData = r.ReadPtr<NiRawImageData>();
		}
		unknownInt = r.ReadUInt32();
		if (r.Version >= NiFileVersion.V3_1)
		{
			unknownFloat = r.ReadSingle();
		}
	}
}
