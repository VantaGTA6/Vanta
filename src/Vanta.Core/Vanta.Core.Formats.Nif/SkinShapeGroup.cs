namespace Vanta.Core.Formats.Nif;

public class SkinShapeGroup : INifReadable
{
	public uint numLinkPairs;

	public SkinShape[] linkPairs;

	public void Read(NifReader r)
	{
		numLinkPairs = r.ReadUInt32();
		linkPairs = r.ReadNifArray<SkinShape>(numLinkPairs);
	}
}
