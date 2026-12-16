namespace Vanta.Core.Formats.Nif;

public class NiUnknown : NiObject
{
	public byte[] Data;

	public NiUnknown(uint size)
	{
		BlockSize = size;
	}

	public override void Read(NifReader r)
	{
		base.Read(r);
		Data = r.ReadBytes((int)BlockSize);
	}
}
