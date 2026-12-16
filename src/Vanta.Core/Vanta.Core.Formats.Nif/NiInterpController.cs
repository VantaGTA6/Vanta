namespace Vanta.Core.Formats.Nif;

public class NiInterpController : NiTimeController
{
	public bool managerControlled;

	public override void Read(NifReader r)
	{
		base.Read(r);
		if (r.Version >= NiFileVersion.V10_1_0_104 && r.Version <= NiFileVersion.V10_1_0_108)
		{
			managerControlled = r.ReadBoolNi();
		}
	}
}
