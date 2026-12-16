namespace Vanta.Core.Formats.Nif;

public abstract class NiPtrBase
{
	public uint Ptr;

	public void Read(NifReader r)
	{
		Ptr = r.ReadUInt32();
	}

	public abstract void Set(object obj);
}
