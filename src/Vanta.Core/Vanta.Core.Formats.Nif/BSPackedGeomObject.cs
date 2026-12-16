namespace Vanta.Core.Formats.Nif;

public class BSPackedGeomObject : INifReadable
{
	public uint unkInt1;

	public uint objectHash;

	public void Read(NifReader r)
	{
		unkInt1 = r.ReadUInt32();
		objectHash = r.ReadUInt32();
	}
}
