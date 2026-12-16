namespace Vanta.Core.Formats.Nif;

public class BSDistantObjectLargeRefExtraData : NiExtraData
{
	public bool largeRef;

	public override void Read(NifReader r)
	{
		base.Read(r);
		largeRef = r.ReadBoolNi();
	}
}
