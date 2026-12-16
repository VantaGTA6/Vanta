namespace Vanta.Core.Formats.Nif;

public class NiPSysCylinderEmitter : NiPSysVolumeEmitter
{
	public float radius;

	public float height;

	public override void Read(NifReader r)
	{
		base.Read(r);
		radius = r.ReadSingle();
		height = r.ReadSingle();
	}
}
