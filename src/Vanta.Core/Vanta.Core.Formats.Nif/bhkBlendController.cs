namespace Vanta.Core.Formats.Nif;

public class bhkBlendController : NiTimeController
{
	public uint unknownInt;

	public override void Read(NifReader r)
	{
		base.Read(r);
		unknownInt = r.ReadUInt32();
	}
}
