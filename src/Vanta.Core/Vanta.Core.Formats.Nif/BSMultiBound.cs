namespace Vanta.Core.Formats.Nif;

public class BSMultiBound : NiObject
{
	public NiPtr<BSMultiBoundData> data;

	public override void Read(NifReader r)
	{
		base.Read(r);
		data = r.ReadPtr<BSMultiBoundData>();
	}
}
