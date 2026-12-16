namespace Vanta.Core.Formats.Nif;

public class NiPoint3InterpController : NiSingleInterpController
{
	public TargetColor targetColor;

	public NiPtr<NiPosData> data;

	public override void Read(NifReader r)
	{
		base.Read(r);
		if (r.Version >= NiFileVersion.V10_1_0_0)
		{
			targetColor = (TargetColor)r.ReadUInt16();
		}
		if (r.Version <= NiFileVersion.V10_1_0_0)
		{
			data = r.ReadPtr<NiPosData>();
		}
	}
}
