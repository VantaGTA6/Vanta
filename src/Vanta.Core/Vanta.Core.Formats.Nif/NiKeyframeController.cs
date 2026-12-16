namespace Vanta.Core.Formats.Nif;

public class NiKeyframeController : NiSingleInterpController
{
	public NiPtr<NiKeyframeData> data;

	public override void Read(NifReader r)
	{
		base.Read(r);
		if (r.Version <= NiFileVersion.V10_1_0_0)
		{
			data = r.ReadPtr<NiKeyframeData>();
		}
	}
}
