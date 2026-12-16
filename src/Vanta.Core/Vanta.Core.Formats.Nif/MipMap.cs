namespace Vanta.Core.Formats.Nif;

public class MipMap : INifReadable
{
	public uint width;

	public uint height;

	public uint offset;

	public void Read(NifReader r)
	{
		width = r.ReadUInt32();
		height = r.ReadUInt32();
		offset = r.ReadUInt32();
	}
}
