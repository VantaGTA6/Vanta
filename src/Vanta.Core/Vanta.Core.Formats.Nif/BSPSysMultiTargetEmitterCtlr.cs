namespace Vanta.Core.Formats.Nif;

public class BSPSysMultiTargetEmitterCtlr : NiPSysModifierCtlr
{
	public NiPtr<NiPSysEmitterCtlrData> data;

	public NiPtr<NiInterpolator> visibilityInterpolator;

	public short unknownShort1;

	public int unknownInt1;

	public override void Read(NifReader r)
	{
		base.Read(r);
		if (r.Version <= NiFileVersion.V10_1_0_0)
		{
			data = r.ReadPtr<NiPSysEmitterCtlrData>();
		}
		if (r.Version >= NiFileVersion.V10_2_0_0)
		{
			visibilityInterpolator = r.ReadPtr<NiInterpolator>();
		}
		unknownShort1 = r.ReadInt16();
		unknownInt1 = r.ReadInt32();
	}
}
