namespace Vanta.Core.Formats.Nif;

public class BSPSysStripUpdateModifier : NiPSysModifier
{
	public float updateDeltaTime;

	public override void Read(NifReader r)
	{
		base.Read(r);
		updateDeltaTime = r.ReadSingle();
	}
}
