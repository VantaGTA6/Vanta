namespace Vanta.Core.Formats.Nif;

public class NiPSysVolumeEmitter : NiPSysEmitter
{
	public NiPtr<NiNode> emitterObject;

	public override void Read(NifReader r)
	{
		base.Read(r);
		if (r.Version >= NiFileVersion.V10_1_0_0)
		{
			emitterObject = r.ReadPtr<NiNode>();
		}
	}
}
