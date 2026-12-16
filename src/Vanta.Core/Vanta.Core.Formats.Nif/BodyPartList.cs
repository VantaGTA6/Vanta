namespace Vanta.Core.Formats.Nif;

public class BodyPartList : INifReadable
{
	public BSPartFlag partFlag;

	public BSDismemberBodyPartType bodyPart;

	public void Read(NifReader r)
	{
		partFlag = (BSPartFlag)r.ReadUInt16();
		bodyPart = (BSDismemberBodyPartType)r.ReadUInt16();
	}
}
