namespace Vanta.Core.Formats.Nif;

public class BSKeyframeController : NiKeyframeController
{
	public NiPtr<NiKeyframeData> data2;

	public override void Read(NifReader r)
	{
		base.Read(r);
		data2 = r.ReadPtr<NiKeyframeData>();
	}
}
