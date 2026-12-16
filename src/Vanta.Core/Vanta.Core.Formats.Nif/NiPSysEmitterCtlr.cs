namespace Vanta.Core.Formats.Nif;

public class NiPSysEmitterCtlr : NiPSysModifierCtlr
{
	public NiPtr<NiPSysEmitterCtlrData> data;

	public NiPtr<NiInterpolator> visibilityInterpolator;

	public override void Read(NifReader r)
	{
		base.Read(r);
		if (r.Version <= NiFileVersion.V10_1_0_103)
		{
			data = r.ReadPtr<NiPSysEmitterCtlrData>();
		}
		if (r.Version >= NiFileVersion.V10_1_0_104)
		{
			visibilityInterpolator = r.ReadPtr<NiInterpolator>();
		}
	}
}
