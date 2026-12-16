namespace Vanta.Core.Formats.Nif;

public class SkinWeight : INifReadable
{
	public ushort index;

	public float weight;

	public void Read(NifReader r)
	{
		index = r.ReadUInt16();
		weight = r.ReadSingle();
	}
}
