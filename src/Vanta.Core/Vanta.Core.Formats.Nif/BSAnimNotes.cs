namespace Vanta.Core.Formats.Nif;

public class BSAnimNotes : NiObject
{
	public short unknownShort1;

	public override void Read(NifReader r)
	{
		base.Read(r);
		unknownShort1 = r.ReadInt16();
	}
}
