namespace Vanta.Core.Formats.Nif;

public class SkinPartitionUnknownItem1 : INifReadable
{
	public uint unknownFlags;

	public float f1;

	public float f2;

	public float f3;

	public float f4;

	public float f5;

	public void Read(NifReader r)
	{
		unknownFlags = r.ReadUInt32();
		f1 = r.ReadSingle();
		f2 = r.ReadSingle();
		f3 = r.ReadSingle();
		f4 = r.ReadSingle();
		f5 = r.ReadSingle();
	}
}
