namespace Vanta.Core.Formats.Nif;

public class NiBinaryExtraData : NiExtraData
{
	public uint dataSize;

	public byte[] data;

	public override void Read(NifReader r)
	{
		base.Read(r);
		dataSize = r.ReadUInt32();
		data = r.ReadBytes((int)dataSize);
	}

	public override string ToString()
	{
		return base.ToString() + " : Size: " + dataSize;
	}
}
